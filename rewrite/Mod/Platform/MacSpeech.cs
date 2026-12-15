// Ported from the Mac port's MacSpeech (build 54), which the player has tuned by ear. Changes: it no longer loads
// add-ons or creates its own pump object (AccessBehaviour calls Update), and logs go to ModLog.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

namespace HearthstoneAccess.Platform
{
    // macOS replacement for Tolk (unofficial macOS port). In game: Shift+F9 switches between VoiceOver and the
    // system voice. Shift+F11/F12 change how speech waits for VoiceOver, or the system voice's speed in that mode.
    //
    // Backends:
    // - VoiceOver: posts accessibility announcements, which VoiceOver speaks in the user's own voice and settings.
    //   VoiceOver cuts off whatever it's saying when a new announcement arrives and can't say when it's finished,
    //   so messages wait for as long as the text takes to say in VoiceOver's voice and speed (see Timing).
    // - VoiceOver via AppleScript: "tell application VoiceOver to output". Needs "Allow VoiceOver to be controlled
    //   with AppleScript" turned on in VoiceOver Utility. Use it if announcements turn out to be unreliable.
    // - System voice: NSSpeechSynthesizer, used when VoiceOver isn't running (like Tolk's SAPI fallback). When
    //   VoiceOver is running it uses VoiceOver's voice when apps can use it. Its speed is its own (Shift+F11/F12,
    //   saved in macos-voice-rate.txt): copying VoiceOver's rate made it about three times too fast. It queues
    //   messages properly, so nothing is ever cut off, but braille displays don't show it. Each line it speaks is
    //   also posted as a distributed notification (com.hearthstoneaccess.speech), so a speech history tool such
    //   as VoiceOver History can keep it alongside what VoiceOver says.
    //
    // Everything goes through the Objective-C runtime with P/Invoke, so no native plugin is needed.
    // The backend can be forced by writing one word (auto, voiceover, applescript, voice) into
    // <Hearthstone folder>/Accessibility/macos-speech.txt (Shift+F9 writes it too).
    internal static class MacSpeech
    {
        internal enum Backend
        {
            Auto,
            VoiceOver,
            VoiceOverAppleScript,
            SystemVoice,
        }

        private const string LibObjC = "/usr/lib/libobjc.A.dylib";
        private const string AppKitPath = "/System/Library/Frameworks/AppKit.framework/AppKit";
        private const string LibSystem = "/usr/lib/libSystem.B.dylib";
        private const int RTLD_LAZY = 1;

        // Shown in the game log, to tell which build of the Mac port is running
        internal static string PortVersion => Entry.Version;

        private const long PriorityMedium = 50; // NSAccessibilityPriorityMedium (in practice VoiceOver still cuts off current speech)
        private const long PriorityHigh = 90; // NSAccessibilityPriorityHigh: interrupts current speech

        [DllImport(LibObjC)]
        private static extern IntPtr objc_getClass(string name);

        [DllImport(LibObjC)]
        private static extern IntPtr sel_registerName(string name);

        [DllImport(LibObjC, EntryPoint = "objc_msgSend")]
        private static extern IntPtr Msg(IntPtr receiver, IntPtr selector);

        [DllImport(LibObjC, EntryPoint = "objc_msgSend")]
        private static extern IntPtr Msg(IntPtr receiver, IntPtr selector, IntPtr arg1);

        [DllImport(LibObjC, EntryPoint = "objc_msgSend")]
        private static extern IntPtr Msg(IntPtr receiver, IntPtr selector, IntPtr arg1, IntPtr arg2);

        [DllImport(LibObjC, EntryPoint = "objc_msgSend")]
        private static extern IntPtr MsgUtf8(IntPtr receiver, IntPtr selector, byte[] utf8);

        [DllImport(LibObjC, EntryPoint = "objc_msgSend")]
        private static extern IntPtr MsgLong(IntPtr receiver, IntPtr selector, long value);

        [DllImport(LibObjC, EntryPoint = "objc_msgSend")]
        private static extern double MsgDouble(IntPtr receiver, IntPtr selector);

        [DllImport(LibObjC, EntryPoint = "objc_msgSend")]
        private static extern void MsgFloat(IntPtr receiver, IntPtr selector, float value);

        [DllImport(LibObjC, EntryPoint = "objc_msgSend")]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool MsgBool(IntPtr receiver, IntPtr selector);

        [DllImport(LibObjC, EntryPoint = "objc_msgSend")]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool MsgBool(IntPtr receiver, IntPtr selector, IntPtr arg1);

        [DllImport(LibObjC, EntryPoint = "objc_msgSend")]
        private static extern float MsgFloatResult(IntPtr receiver, IntPtr selector);

        [DllImport(LibObjC, EntryPoint = "objc_msgSend")]
        private static extern void MsgPost(IntPtr receiver, IntPtr selector, IntPtr name, IntPtr obj, IntPtr userInfo,
            [MarshalAs(UnmanagedType.I1)] bool deliverImmediately);

        private const string CoreFoundationPath = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

        [DllImport(CoreFoundationPath)]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool CFPreferencesAppSynchronize(IntPtr applicationId);

        [DllImport(CoreFoundationPath)]
        private static extern IntPtr CFPreferencesCopyAppValue(IntPtr key, IntPtr applicationId);

        [DllImport(CoreFoundationPath)]
        private static extern void CFRelease(IntPtr cf);

        [DllImport(AppKitPath)]
        private static extern void NSAccessibilityPostNotificationWithUserInfo(IntPtr element, IntPtr notification, IntPtr userInfo);

        [DllImport(LibSystem)]
        private static extern IntPtr dlopen(string path, int mode);

        [DllImport(LibSystem)]
        private static extern IntPtr dlsym(IntPtr handle, string symbol);

        [DllImport(LibSystem)]
        private static extern int posix_spawn(out int pid, string path, IntPtr fileActions, IntPtr attributes, string[] argv, string[] envp);

        [DllImport(LibSystem)]
        private static extern int waitpid(int pid, out int status, int options);

        private const int WNOHANG = 1;

        private static readonly Dictionary<string, IntPtr> s_selectors = new Dictionary<string, IntPtr>();
        private static readonly Dictionary<string, IntPtr> s_classes = new Dictionary<string, IntPtr>();
        private static readonly Queue<string> s_systemVoiceQueue = new Queue<string>();
        private static readonly List<int> s_childProcesses = new List<int>();

        // VoiceOver drops whatever it was saying when a new announcement arrives, while Tolk/NVDA queue
        // non-interrupting messages. A message is spoken straight away when VoiceOver is free; messages that
        // arrive while it's still speaking wait, and are joined into one announcement when it finishes.
        private static readonly List<string> s_voiceOverPending = new List<string>();
        private static readonly List<int> s_voiceOverPendingFrames = new List<int>();

        // Timing: VoiceOver can't tell us when it has finished speaking, so the time is estimated from the text and
        // VoiceOver's speed, read live from its settings (through cfprefsd, so a rate change while playing is picked
        // up within a few seconds). Timing a copy in the same voice through NSSpeechSynthesizer, played silently or
        // recorded to a file, was tried and dropped: at VoiceOver's rate it speaks about three times faster than
        // VoiceOver itself does.
        // Shift+F11/F12 make the waits shorter or longer (automatic, minus 20% up to plus 100%), or turn them off.
        // Messages that arrive while VoiceOver is still speaking wait (and are joined) instead of cutting it off.
        // Pressing any key drops what's waiting, the way screen readers stop speaking when you type.
        private const int WaitOff = int.MinValue;
        private const int WaitAuto = 0; // automatic with no adjustment; other values are a percentage to add
        private const int FallbackWordsPerMinute = 250;
        // VoiceOver takes a moment to start each announcement, but it takes the same moment before the next one cuts
        // in, so that mostly cancels out. This covers the difference plus a little so the last word isn't clipped.
        private const float OverheadSeconds = 0.15f;
        private static readonly int[] WaitSettings = { WaitOff, -50, -40, -30, -20, -10, WaitAuto, 10, 20, 30, 50, 75, 100 };
        private static int s_waitSetting = WaitAuto;
        private static int s_voiceOverWordsPerMinute; // 0 = not known
        private static string s_voiceOverVoiceId;     // null = not known
        private static float s_nextVoiceOverRateCheck;
        private static float s_voiceOverBusyUntil;

        // The system voice, set up to match VoiceOver's voice and speed when VoiceOver is running
        private static string s_synthesizerVoiceId;
        private static int s_synthesizerRate;

        // The system voice's speed in words per minute (0 = the voice's own default), Shift+F11/F12 in that mode
        private static readonly int[] VoiceRates = { 100, 125, 150, 175, 200, 225, 250, 275, 300, 325, 350, 400, 450, 500, 550, 600, 700, 800, 900 };
        private static int s_voiceRate;
        private const string SpeechNotificationName = "com.hearthstoneaccess.speech";
        private static IntPtr s_speechNotificationName;
        private static bool s_speechNotificationBroken;
        private static bool s_voiceOverPendingInterrupt;
        private static Backend s_voiceOverPendingBackend;
        private static bool s_pumpRunning;


        private static bool s_loaded;
        private static Backend s_configuredBackend = Backend.Auto;
        private static Backend s_lastLoggedBackend = Backend.Auto;
        private static bool s_announcementsBroken;

        private static IntPtr s_announcementNotification;
        private static IntPtr s_announcementKey;
        private static IntPtr s_priorityKey;
        private static IntPtr s_synthesizer;

        internal static void Load()
        {
            if (OS.IsWindows)
            {
                WindowsSpeech.Load();
                return;
            }
            if (s_loaded)
            {
                return;
            }

            s_loaded = true;

            s_configuredBackend = ReadConfiguredBackend();
            s_waitSetting = ReadWaitRateSetting();
            s_voiceRate = ReadVoiceRateSetting();

            try
            {
                s_announcementNotification = ReadAppKitString("NSAccessibilityAnnouncementRequestedNotification", "AXAnnouncementRequested");
                s_announcementKey = ReadAppKitString("NSAccessibilityAnnouncementKey", "AXAnnouncementKey");
                s_priorityKey = ReadAppKitString("NSAccessibilityPriorityKey", "AXPriorityKey");
            }
            catch (Exception e)
            {
                s_announcementsBroken = true;
                LogError($"MacSpeech: could not set up VoiceOver announcements, falling back to the system voice. {e}");
            }

            LogInfo($"MacSpeech loaded (Hearthstone Access rewrite {PortVersion}). Configured backend: {s_configuredBackend}. VoiceOver running: {SafeIsVoiceOverRunning()}. Hearthstone folder: {GetHearthstoneRoot()}");

        }

        internal static void Unload()
        {
            if (OS.IsWindows)
            {
                WindowsSpeech.Unload();
                return;
            }
            Interrupt();
        }

        private static float s_keepThroughKeyUntil;

        // The next key press (within 10 seconds) doesn't drop what's waiting to be said (AccessibilityMgr.KeepSpeechThroughNextKey)
        internal static void KeepThroughNextKey()
        {
            s_keepThroughKeyUntil = Time.realtimeSinceStartup + 10f;
        }

        // When the mod last said something (DateTime ticks; any thread): SilentKeys tells keys that get no answer apart
        private static long s_lastOutputTicks;
        internal static long LastOutputTicks => System.Threading.Interlocked.Read(ref s_lastOutputTicks);

        internal static bool Output(string text, bool interrupt)
        {
            if (!string.IsNullOrEmpty(text))
            {
                System.Threading.Interlocked.Exchange(ref s_lastOutputTicks, DateTime.UtcNow.Ticks);
            }
            if (OS.IsWindows)
            {
                return WindowsSpeech.Output(text, interrupt);
            }
            if (!s_loaded)
            {
                Load();
            }

            text = Phrases.ApplySwaps(text); // the player's word swaps (Change what the mod says)
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            var backend = ResolveBackend();

            try
            {
                switch (backend)
                {
                    case Backend.VoiceOver:
                    case Backend.VoiceOverAppleScript:
                        QueueForVoiceOver(text, interrupt, backend);
                        return true;
                    default:
                        SpeakWithSystemVoice(text, interrupt);
                        return true;
                }
            }
            catch (Exception e)
            {
                LogError($"MacSpeech: {backend} failed: {e}");

                if (backend == Backend.VoiceOver)
                {
                    s_announcementsBroken = true;
                }

                if (backend != Backend.SystemVoice)
                {
                    try
                    {
                        SpeakWithSystemVoice(text, interrupt);
                        return true;
                    }
                    catch (Exception e2)
                    {
                        LogError($"MacSpeech: system voice fallback failed too: {e2}");
                    }
                }

                return false;
            }
        }

        internal static void Interrupt()
        {
            if (OS.IsWindows)
            {
                WindowsSpeech.Interrupt();
                return;
            }
            try
            {
                s_voiceOverPending.Clear();
                s_voiceOverPendingFrames.Clear();
                s_voiceOverPendingInterrupt = false;
                s_voiceOverBusyUntil = 0f;
                s_systemVoiceQueue.Clear();
                // The next message may arrive in the same frame. Don't join it to
                // the interrupted text or let the watchdog try that text again.
                s_speakText = null;
                s_lastStartText = null;
                if (s_synthesizer != IntPtr.Zero)
                {
                    Msg(s_synthesizer, Sel("stopSpeaking"));
                }
            }
            catch (Exception e)
            {
                LogError($"MacSpeech: interrupt failed: {e}");
            }
        }

        // Tolk's IsUsingSAPI equivalent: true when no screen reader is doing the talking
        internal static bool IsUsingSystemVoice()
        {
            if (OS.IsWindows)
            {
                return WindowsSpeech.IsUsingSystemVoice();
            }
            return ResolveBackend() == Backend.SystemVoice;
        }

        // Called every frame by MacSpeechPump to feed queued system voice messages
        internal static void Update()
        {
            if (OS.IsWindows)
            {
                return; // the screen reader keeps its own queue
            }
            s_pumpRunning = true;

            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (shift && Input.GetKeyDown(KeyCode.F9))
            {
                ToggleVoice();
            }

            // Shift+F10: start a fresh system voice, for when it has stopped speaking
            if (shift && Input.GetKeyDown(KeyCode.F10) && ResolveBackend() == Backend.SystemVoice)
            {
                s_lastVoiceRestart = 0f;
                RestartSystemVoice("Shift+F10");
                s_systemVoiceQueue.Clear();
                StartSpeaking(Text.Get("ACCESSIBILITY_REWRITE_SPEECH_RESTARTED", "Speech restarted"));
            }

            if (shift && (Input.GetKeyDown(KeyCode.F11) || Input.GetKeyDown(KeyCode.F12)))
            {
                int direction = Input.GetKeyDown(KeyCode.F12) ? 1 : -1;
                if (ResolveBackend() == Backend.SystemVoice)
                {
                    ChangeVoiceRate(direction);
                }
                else
                {
                    ChangeWaitRate(direction);
                }
            }

            if (Input.anyKeyDown && Time.realtimeSinceStartup < s_keepThroughKeyUntil)
            {
                s_keepThroughKeyUntil = 0f; // KeepThroughNextKey: this key leaves the waiting speech alone
            }
            else if (Input.anyKeyDown)
            {
                // A key press stops waiting speech, like typing does in a screen reader. Keep anything the key
                // itself produced this frame, and let it speak right away.
                int dropped = 0;
                for (int i = s_voiceOverPendingFrames.Count - 1; i >= 0; i--)
                {
                    if (s_voiceOverPendingFrames[i] < Time.frameCount)
                    {
                        s_voiceOverPending.RemoveAt(i);
                        s_voiceOverPendingFrames.RemoveAt(i);
                        dropped++;
                    }
                }
                if (dropped > 0)
                {
                    LogInfo($"[speech] key pressed: dropped {dropped} waiting message(s)");
                }
                s_voiceOverBusyUntil = 0f;
            }

            if (s_voiceOverPending.Count > 0)
            {
                var now = Time.realtimeSinceStartup;
                bool ready = true;
                if (!s_voiceOverPendingInterrupt && now < s_voiceOverBusyUntil)
                {
                    ready = false; // VoiceOver should still be speaking the previous message
                }
                if (ready)
                {
                    FlushVoiceOver();
                }
            }

            if (s_childProcesses.Count > 0)
            {
                ReapChildProcesses();
            }

            try
            {
                WatchSystemVoice();
            }
            catch (Exception e)
            {
                LogError($"MacSpeech: watching the voice failed: {e.Message}");
            }

            if (s_systemVoiceQueue.Count == 0 || s_synthesizer == IntPtr.Zero)
            {
                return;
            }

            try
            {
                if (!MsgBool(s_synthesizer, Sel("isSpeaking")))
                {
                    // Everything that's waiting goes in one go: the voice pauses each time it starts a new message
                    float waited = Time.realtimeSinceStartup - s_queueSince;
                    if (waited > 2f)
                    {
                        LogInfo($"[speech] {s_systemVoiceQueue.Count} message(s) waited {waited:0.0} seconds for the system voice");
                    }
                    var parts = new List<string>();
                    while (s_systemVoiceQueue.Count > 0)
                    {
                        parts.Add(s_systemVoiceQueue.Dequeue());
                    }
                    foreach (var part in parts)
                    {
                        PostSpeechNotification(part); // history tools get each message on its own
                    }
                    StartSpeaking(JoinMessages(parts), notify: false);
                }
            }
            catch (Exception e)
            {
                s_systemVoiceQueue.Clear();
                LogError($"MacSpeech: queue update failed: {e}");
            }
        }

        // The Hearthstone install folder, i.e. the folder containing Hearthstone.app.
        // On Windows the game runs with this as its working directory; on macOS we can't rely on that.
        internal static string GetHearthstoneRoot() => Paths.GameRoot;

        private static Backend ResolveBackend()
        {
            Backend backend;

            if (s_configuredBackend != Backend.Auto)
            {
                backend = s_configuredBackend;
            }
            else
            {
                backend = SafeIsVoiceOverRunning() ? Backend.VoiceOver : Backend.SystemVoice;
            }

            if (backend == Backend.VoiceOver && s_announcementsBroken)
            {
                backend = Backend.SystemVoice;
            }

            if (backend != s_lastLoggedBackend)
            {
                s_lastLoggedBackend = backend;
                LogInfo($"MacSpeech: speaking through {backend}");
            }

            return backend;
        }

        private static bool SafeIsVoiceOverRunning()
        {
            try
            {
                var workspace = Msg(Class("NSWorkspace"), Sel("sharedWorkspace"));
                return workspace != IntPtr.Zero && MsgBool(workspace, Sel("isVoiceOverEnabled"));
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void QueueForVoiceOver(string text, bool interrupt, Backend backend)
        {
            var now = Time.realtimeSinceStartup;

            if (interrupt || s_voiceOverPending.Count == 0)
            {
                s_voiceOverPending.Clear();
                s_voiceOverPendingFrames.Clear();
                s_voiceOverPendingInterrupt = interrupt;
            }

            s_voiceOverPending.Add(text.Trim());
            s_voiceOverPendingFrames.Add(Time.frameCount);
            s_voiceOverPendingBackend = backend;

            bool waiting = s_waitSetting != WaitOff && !interrupt && now < s_voiceOverBusyUntil;
            if (!s_pumpRunning || !waiting)
            {
                FlushVoiceOver(); // Speak right away (no per-frame updates yet, or nothing to wait for)
            }
        }

        private static void FlushVoiceOver()
        {
            if (s_voiceOverPending.Count == 0)
            {
                return;
            }

            var builder = new StringBuilder();
            foreach (var part in s_voiceOverPending)
            {
                if (part.Length == 0)
                {
                    continue;
                }

                if (builder.Length > 0)
                {
                    var last = builder[builder.Length - 1];
                    builder.Append(char.IsPunctuation(last) ? " " : ". ");
                }

                builder.Append(part);
            }

            var text = builder.ToString();
            var interrupt = s_voiceOverPendingInterrupt;
            var backend = s_voiceOverPendingBackend;
            s_voiceOverPending.Clear();
            s_voiceOverPendingFrames.Clear();
            s_voiceOverPendingInterrupt = false;

            if (text.Length == 0)
            {
                return;
            }

            try
            {
                if (backend == Backend.VoiceOverAppleScript)
                {
                    SpeakWithAppleScript(text);
                }
                else
                {
                    Announce(text, interrupt);
                }
                StartTiming(text, interrupt);
            }
            catch (Exception e)
            {
                LogError($"MacSpeech: {backend} failed: {e}");
                s_voiceOverBusyUntil = 0f;
                if (backend == Backend.VoiceOver)
                {
                    s_announcementsBroken = true;
                }

                try
                {
                    SpeakWithSystemVoice(text, interrupt);
                }
                catch (Exception e2)
                {
                    LogError($"MacSpeech: system voice fallback failed too: {e2}");
                }
            }
        }

        // Works out how long VoiceOver will be busy with the announcement that was just posted
        private static void StartTiming(string text, bool interrupt)
        {
            var now = Time.realtimeSinceStartup;
            var label = interrupt ? "[speech] interrupting: " : "[speech] ";

            if (s_waitSetting == WaitOff)
            {
                s_voiceOverBusyUntil = 0f;
                LogInfo($"{label}{text}");
                return;
            }

            var estimate = EstimateSpeakingSeconds(text);
            s_voiceOverBusyUntil = now + Adjusted(estimate);
            LogInfo($"{label}{text} (estimated {estimate:0.00}s, waiting {Adjusted(estimate):0.00}s)");
        }

        // How long to wait: speaking time plus the small overhead, with the user's adjustment (Shift+F11/F12)
        // applied to the whole wait, so it makes a difference to short messages too
        private static float Adjusted(float seconds)
        {
            var percent = s_waitSetting == WaitOff ? 0 : s_waitSetting;
            return (seconds + OverheadSeconds) * (100 + percent) / 100f;
        }

        // An NSSpeechSynthesizer in the given voice, or in the system voice if voiceId is null.
        // Zero if that voice isn't available to apps (some VoiceOver voices are only for VoiceOver).
        private static IntPtr CreateSynthesizer(string voiceId)
        {
            var allocated = Msg(Class("NSSpeechSynthesizer"), Sel("alloc"));
            if (string.IsNullOrEmpty(voiceId))
            {
                return Msg(allocated, Sel("init"));
            }

            var voice = NewString(voiceId);
            try
            {
                return Msg(allocated, Sel("initWithVoice:"), voice);
            }
            finally
            {
                Release(voice);
            }
        }

        private static void ReleaseSynthesizer(ref IntPtr synthesizer)
        {
            if (synthesizer == IntPtr.Zero)
            {
                return;
            }
            try
            {
                Msg(synthesizer, Sel("stopSpeaking"));
            }
            catch (Exception)
            {
                // Being thrown away anyway
            }
            Release(synthesizer);
            synthesizer = IntPtr.Zero;
        }

        private static void Announce(string text, bool interrupt)
        {
            var app = Msg(Class("NSApplication"), Sel("sharedApplication"));
            var element = Msg(app, Sel("mainWindow"));
            if (element == IntPtr.Zero)
            {
                element = Msg(app, Sel("keyWindow"));
            }
            if (element == IntPtr.Zero)
            {
                element = app;
            }

            var message = NewString(text);
            var priority = MsgLong(Msg(Class("NSNumber"), Sel("alloc")), Sel("initWithLong:"), interrupt ? PriorityHigh : PriorityMedium);
            var userInfo = Msg(Msg(Class("NSMutableDictionary"), Sel("alloc")), Sel("init"));

            try
            {
                Msg(userInfo, Sel("setObject:forKey:"), message, s_announcementKey);
                Msg(userInfo, Sel("setObject:forKey:"), priority, s_priorityKey);

                NSAccessibilityPostNotificationWithUserInfo(element, s_announcementNotification, userInfo);
            }
            finally
            {
                Release(userInfo);
                Release(priority);
                Release(message);
            }
        }

        // Starts a program and doesn't wait for it (posix_spawn, as below). Returns false if it couldn't start.
        internal static bool Spawn(string path, params string[] args)
        {
            if (OS.IsWindows)
            {
                LogError($"MacSpeech: starting {path} isn't supported on Windows");
                return false;
            }
            try
            {
                var argv = new string[args.Length + 2];
                argv[0] = path;
                Array.Copy(args, 0, argv, 1, args.Length);
                var env = new List<string>();
                foreach (var name in new[] { "HOME", "USER", "LOGNAME", "PATH", "TMPDIR", "LANG" })
                {
                    var value = Environment.GetEnvironmentVariable(name);
                    if (!string.IsNullOrEmpty(value))
                    {
                        env.Add($"{name}={value}");
                    }
                }
                env.Add(null);
                int result = posix_spawn(out int pid, path, IntPtr.Zero, IntPtr.Zero, argv, env.ToArray());
                if (result != 0)
                {
                    LogError($"MacSpeech: couldn't start {path} (error {result})");
                    return false;
                }
                s_childProcesses.Add(pid);
                return true;
            }
            catch (Exception e)
            {
                LogError($"MacSpeech: couldn't start {path}: {e}");
                return false;
            }
        }

        // For the mod options menu
        internal static string DescribeSpeech()
        {
            if (OS.IsWindows)
            {
                return WindowsSpeech.DescribeSpeech();
            }
            bool voiceOver = SafeIsVoiceOverRunning();
            if (ResolveBackend() == Backend.SystemVoice)
            {
                return voiceOver ? Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SPEECH_SYSTEM_VOICE_PREFERRED", "Speech: system voice (Return switches to VoiceOver)") : Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SPEECH_SYSTEM_VOICE_NO_VOICEOVER", "Speech: system voice (VoiceOver isn't running)");
            }
            return Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SPEECH_VOICEOVER", "Speech: VoiceOver (Return switches to the system voice)");
        }

        internal static bool SpeedChangesSystemVoice()
        {
            if (OS.IsWindows)
            {
                return false;
            }
            return ResolveBackend() == Backend.SystemVoice;
        }

        internal static void SwitchVoice()
        {
            if (OS.IsWindows)
            {
                WindowsSpeech.SwitchVoice();
                return;
            }
            ToggleVoice();
        }

        internal static void ChangeSpeechSpeed(int direction)
        {
            if (OS.IsWindows)
            {
                return; // the screen reader's own speed keys apply
            }
            if (ResolveBackend() == Backend.SystemVoice)
            {
                ChangeVoiceRate(direction);
            }
            else
            {
                ChangeWaitRate(direction);
            }
        }

        // Runs osascript directly with posix_spawn: the game's trimmed System.dll may not have what Process needs
        private static void SpeakWithAppleScript(string text)
        {
            var escaped = text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
            var script = $"tell application \"VoiceOver\" to output \"{escaped}\"";
            var argv = new string[] { "/usr/bin/osascript", "-e", script, null };
            var envp = new string[] { null };

            int result = posix_spawn(out int pid, "/usr/bin/osascript", IntPtr.Zero, IntPtr.Zero, argv, envp);
            if (result != 0)
            {
                throw new InvalidOperationException($"posix_spawn failed with error {result}");
            }

            s_childProcesses.Add(pid);
        }

        private static void ReapChildProcesses()
        {
            for (int i = s_childProcesses.Count - 1; i >= 0; i--)
            {
                if (waitpid(s_childProcesses[i], out int _, WNOHANG) != 0)
                {
                    s_childProcesses.RemoveAt(i);
                }
            }
        }

        private static void SpeakWithSystemVoice(string text, bool interrupt)
        {
            ConfigureSystemVoice();

            if (interrupt)
            {
                s_systemVoiceQueue.Clear();
                var watch = System.Diagnostics.Stopwatch.StartNew();
                // Stopping takes time even when nothing is being said, so only stop real speech
                if (MsgBool(s_synthesizer, Sel("isSpeaking")))
                {
                    Msg(s_synthesizer, Sel("stopSpeaking"));
                }
                long stopped = watch.ElapsedMilliseconds;
                StartSpeaking(text);
                long started = watch.ElapsedMilliseconds;
                if (started > 40)
                {
                    LogInfo($"[speech timing] interrupting took {stopped} ms, starting the new message {started - stopped} ms");
                }
            }
            else if (s_lastStartFrame == Time.frameCount && s_lastStartText != null && s_systemVoiceQueue.Count == 0)
            {
                // Said in the same frame as the message just started (like "Hand" and then the card): nothing has been
                // heard yet, so start again with both as one, instead of waiting for the first to finish and the voice
                // to start up a second time
                Msg(s_synthesizer, Sel("stopSpeaking"));
                // A comma between them, not a full stop: a shorter pause before the second part
                var both = s_lastStartText.Trim().TrimEnd('.') + ", " + text.Trim();
                StartSpeaking(both, notify: false);
                PostSpeechNotification(text);
            }
            else if (s_systemVoiceQueue.Count == 0 && !MsgBool(s_synthesizer, Sel("isSpeaking")))
            {
                StartSpeaking(text);
            }
            else
            {
                if (s_systemVoiceQueue.Count == 0)
                {
                    s_queueSince = Time.realtimeSinceStartup;
                }
                s_systemVoiceQueue.Enqueue(text);
            }
        }

        private static float s_queueSince; // when the oldest waiting message was queued

        // While VoiceOver is running, the system voice uses VoiceOver's voice and speed so it sounds the same.
        // Otherwise it uses the Mac's own system voice settings.
        private static void ConfigureSystemVoice()
        {
            string voiceId = null;
            if (SafeIsVoiceOverRunning())
            {
                RefreshVoiceOverRateIfNeeded();
                voiceId = s_voiceOverVoiceId;
            }

            // Going back to the voice's own default speed needs a fresh synthesizer
            bool resetRate = s_voiceRate == 0 && s_synthesizerRate != 0;
            if (s_synthesizer == IntPtr.Zero || voiceId != s_synthesizerVoiceId || resetRate)
            {
                if (s_synthesizer != IntPtr.Zero && MsgBool(s_synthesizer, Sel("isSpeaking")))
                {
                    return; // change voices between messages, not in the middle of one
                }

                ReleaseSynthesizer(ref s_synthesizer);
                s_synthesizer = CreateSynthesizer(voiceId);
                if (s_synthesizer == IntPtr.Zero && voiceId != null)
                {
                    LogInfo($"[speech] VoiceOver's voice ({voiceId}) isn't available to apps, so the system voice is used");
                    s_synthesizer = CreateSynthesizer(null);
                }
                if (s_synthesizer == IntPtr.Zero)
                {
                    throw new InvalidOperationException("Could not create NSSpeechSynthesizer");
                }
                s_synthesizerVoiceId = voiceId;
                s_synthesizerRate = 0;
            }

            if (s_voiceRate > 0 && s_voiceRate != s_synthesizerRate)
            {
                MsgFloat(s_synthesizer, Sel("setRate:"), s_voiceRate);
                s_synthesizerRate = s_voiceRate;
            }
        }

        private static string VoiceRateSettingPath()
        {
            return Path.Combine(GetHearthstoneRoot(), "Accessibility", "macos-voice-rate.txt");
        }

        // macos-voice-rate.txt: words per minute, or "default" for the voice's own speed
        private static int ReadVoiceRateSetting()
        {
            try
            {
                var path = VoiceRateSettingPath();
                if (File.Exists(path) && int.TryParse(File.ReadAllText(path).Trim(), out int wpm))
                {
                    return Math.Max(50, Math.Min(1200, wpm));
                }
            }
            catch (Exception)
            {
                // Use the default
            }
            return 0;
        }

        // Shift+F11/F12 in system voice mode: slower or faster
        private static void ChangeVoiceRate(int direction)
        {
            int current = s_voiceRate;
            if (current == 0)
            {
                // Start from the speed the voice has now
                try
                {
                    ConfigureSystemVoice();
                    current = (int)Math.Round(MsgFloatResult(s_synthesizer, Sel("rate")));
                }
                catch (Exception)
                {
                    current = 200;
                }
            }

            int next;
            if (direction > 0)
            {
                next = VoiceRates[VoiceRates.Length - 1];
                foreach (var rate in VoiceRates)
                {
                    if (rate > current)
                    {
                        next = rate;
                        break;
                    }
                }
            }
            else
            {
                next = VoiceRates[0];
                for (int i = VoiceRates.Length - 1; i >= 0; i--)
                {
                    if (VoiceRates[i] < current)
                    {
                        next = VoiceRates[i];
                        break;
                    }
                }
            }
            s_voiceRate = next;

            try
            {
                File.WriteAllText(VoiceRateSettingPath(), next.ToString());
            }
            catch (Exception e)
            {
                LogError($"MacSpeech: could not save the system voice speed: {e}");
            }

            string message = next == VoiceRates[VoiceRates.Length - 1] && direction > 0 && current >= next
                ? Text.Get("ACCESSIBILITY_REWRITE_SPEECH_FASTEST", "Fastest, {0}", next)
                : next == VoiceRates[0] && direction < 0 && current <= next ? Text.Get("ACCESSIBILITY_REWRITE_SPEECH_SLOWEST", "Slowest, {0}", next) : Text.Get("ACCESSIBILITY_REWRITE_SPEECH_SPEED", "Speed {0}", next);
            LogInfo($"MacSpeech: system voice speed {next} words per minute");
            Interrupt();
            Output(message, true);
        }

        // Lets a speech history tool (such as VoiceOver History) keep what the system voice says, since that never
        // goes through VoiceOver
        private static void PostSpeechNotification(string text)
        {
            if (s_speechNotificationBroken)
            {
                return;
            }
            try
            {
                if (s_speechNotificationName == IntPtr.Zero)
                {
                    s_speechNotificationName = NewString(SpeechNotificationName); // kept for the whole session
                }
                var center = Msg(Class("NSDistributedNotificationCenter"), Sel("defaultCenter"));
                if (center == IntPtr.Zero)
                {
                    return;
                }
                var message = NewString(text);
                try
                {
                    MsgPost(center, Sel("postNotificationName:object:userInfo:deliverImmediately:"), s_speechNotificationName, message, IntPtr.Zero, true);
                }
                finally
                {
                    Release(message);
                }
            }
            catch (Exception e)
            {
                s_speechNotificationBroken = true;
                LogError($"MacSpeech: could not share speech with history tools: {e}");
            }
        }

        // Shift+F9: switch between VoiceOver and the system voice (in VoiceOver's voice and speed while VoiceOver is
        // running). The system voice queues messages properly, so nothing is cut off, but braille doesn't show it.
        private static void ToggleVoice()
        {
            var current = ResolveBackend();
            Interrupt();

            s_configuredBackend = current == Backend.SystemVoice ? Backend.Auto : Backend.SystemVoice;
            try
            {
                File.WriteAllText(Path.Combine(GetHearthstoneRoot(), "Accessibility", "macos-speech.txt"),
                    s_configuredBackend == Backend.SystemVoice ? "voice" : "auto");
            }
            catch (Exception e)
            {
                LogError($"MacSpeech: could not save the speech setting: {e}");
            }

            bool voiceOver = SafeIsVoiceOverRunning();
            string message;
            if (s_configuredBackend == Backend.SystemVoice)
            {
                message = voiceOver
                    ? Text.Get("ACCESSIBILITY_REWRITE_SPEECH_SWITCHED_SYSTEM_VOICE", "System voice. Nothing gets cut off, but braille displays won't show game speech. Shift+F11 and Shift+F12 change its speed.")
                    : Text.Get("ACCESSIBILITY_REWRITE_SPEECH_SWITCHED_SYSTEM_VOICE_NO_VOICEOVER", "System voice. Shift+F11 and Shift+F12 change its speed.");
            }
            else
            {
                message = voiceOver ? Text.Get("ACCESSIBILITY_REWRITE_SPEECH_SWITCHED_VOICEOVER", "VoiceOver speech.") : Text.Get("ACCESSIBILITY_REWRITE_SPEECH_SWITCHED_NO_VOICEOVER", "VoiceOver isn't running, so the system voice speaks.");
            }
            LogInfo($"MacSpeech: switched to {s_configuredBackend}");
            Output(message, true);
        }

        private static int s_lastStartFrame = -1;
        private static string s_lastStartText;

        // The system voice sometimes stops working mid-game: it refuses messages, or says it's speaking forever, or
        // never starts. WatchSystemVoice notices that and starts a fresh voice (at most every 3 seconds).
        private static float s_speakStartedAt;
        private static float s_speakExpected;   // seconds the current message should take
        private static bool s_speakSeenRunning;
        private static string s_speakText;      // the message being watched, until it's seen to finish
        private static int s_voiceRestarts;
        private static float s_lastVoiceRestart;

        private static void StartSpeaking(string text, bool notify = true)
        {
            s_lastStartFrame = Time.frameCount;
            s_lastStartText = text;
            bool started = SpeakNow(text);
            if (!started && RestartSystemVoice("it refused a message"))
            {
                started = SpeakNow(text);
            }

            // About 5 characters a word, at the voice's words per minute
            float wordsPerMinute = s_synthesizerRate > 0 ? s_synthesizerRate : 200f;
            s_speakStartedAt = Time.realtimeSinceStartup;
            s_speakExpected = text.Length / (wordsPerMinute * 5f / 60f);
            s_speakSeenRunning = false;
            s_speakText = text;
            if (notify)
            {
                PostSpeechNotification(text);
            }
        }

        private static bool SpeakNow(string text)
        {
            var message = NewString(SoftenPauses(text));
            try
            {
                return MsgBool(s_synthesizer, Sel("startSpeakingString:"), message);
            }
            finally
            {
                Release(message);
            }
        }

        private static bool RestartSystemVoice(string why)
        {
            float now = Time.realtimeSinceStartup;
            if (now - s_lastVoiceRestart < 3f)
            {
                return false;
            }
            s_lastVoiceRestart = now;
            s_voiceRestarts++;
            LogInfo($"[speech] the system voice stopped working ({why}); starting a fresh one (restart {s_voiceRestarts})");
            try
            {
                if (s_synthesizer != IntPtr.Zero)
                {
                    Msg(s_synthesizer, Sel("stopSpeaking"));
                }
            }
            catch (Exception)
            {
            }
            ReleaseSynthesizer(ref s_synthesizer);
            s_synthesizer = IntPtr.Zero;
            s_synthesizerVoiceId = "(restarting)";
            try
            {
                ConfigureSystemVoice();
                return s_synthesizer != IntPtr.Zero;
            }
            catch (Exception e)
            {
                LogError($"MacSpeech: couldn't restart the system voice: {e.Message}");
                return false;
            }
        }

        // RestartSystemVoice allows one restart every 3 seconds. The watchdog waits for that instead of dropping the
        // message it was watching (it used to stop watching, and a voice still stuck then stayed silent)
        private static bool CanRestartVoiceNow => Time.realtimeSinceStartup - s_lastVoiceRestart >= 3f;

        private static void WatchSystemVoice()
        {
            if (s_synthesizer == IntPtr.Zero || s_speakText == null)
            {
                return;
            }
            bool speaking = MsgBool(s_synthesizer, Sel("isSpeaking"));
            float elapsed = Time.realtimeSinceStartup - s_speakStartedAt;
            if (speaking)
            {
                s_speakSeenRunning = true;
                // With messages waiting behind it, a short message that is still "speaking" long after it should have
                // ended has stalled the queue (seen while Hearthstone loads: "Connecting to Hearthstone" and the main
                // menu went unsaid). Start a fresh voice sooner then, and say the stuck message again with the rest.
                if (s_systemVoiceQueue.Count > 0 && elapsed > s_speakExpected * 2f + 3f)
                {
                    if (!CanRestartVoiceNow)
                    {
                        return; // restarted moments ago: try again when allowed, keeping the stuck message
                    }
                    var stuck = s_speakText;
                    s_speakText = null;
                    if (RestartSystemVoice($"still 'speaking' after {elapsed:0.0} seconds with {s_systemVoiceQueue.Count} message(s) waiting"))
                    {
                        var parts = new List<string> { stuck };
                        while (s_systemVoiceQueue.Count > 0)
                        {
                            parts.Add(s_systemVoiceQueue.Dequeue());
                        }
                        StartSpeaking(JoinMessages(parts), notify: false);
                    }
                    return;
                }
                if (elapsed > s_speakExpected * 3f + 5f)
                {
                    if (!CanRestartVoiceNow)
                    {
                        return;
                    }
                    var text = s_speakText;
                    s_speakText = null;
                    if (RestartSystemVoice($"still 'speaking' after {elapsed:0} seconds"))
                    {
                        StartSpeaking(text, notify: false);
                    }
                }
                return;
            }
            // A long frame (loading) may have hidden a short message that started and finished
            if (Time.unscaledDeltaTime > 0.3f)
            {
                s_speakSeenRunning = true;
            }
            if (!s_speakSeenRunning && s_speakExpected >= 1.2f && elapsed > 2f)
            {
                if (!CanRestartVoiceNow)
                {
                    return;
                }
                var text = s_speakText;
                s_speakText = null;
                if (RestartSystemVoice("a message never started"))
                {
                    StartSpeaking(text, notify: false);
                }
            }
            else if (elapsed > 2f)
            {
                s_speakText = null;
            }
        }

        private static string JoinMessages(List<string> parts)
        {
            var builder = new StringBuilder();
            foreach (var raw in parts)
            {
                var part = raw.Trim();
                if (part.Length == 0)
                {
                    continue;
                }
                if (builder.Length > 0)
                {
                    builder.Append(char.IsPunctuation(builder[builder.Length - 1]) ? " " : ". ");
                }
                builder.Append(part);
            }
            return builder.ToString();
        }

        private static readonly System.Text.RegularExpressions.Regex s_colonOrSemicolon =
            new System.Text.RegularExpressions.Regex(@"\s*[:;]\s+");
        private static readonly System.Text.RegularExpressions.Regex s_brackets =
            new System.Text.RegularExpressions.Regex(@"[()\[\]]");
        private static readonly System.Text.RegularExpressions.Regex s_repeatedPunctuation =
            new System.Text.RegularExpressions.Regex(@"([,.!?])(\s*[,.]+)+");

        // The Mac's voices pause for a long time at colons, semicolons and brackets ("Battlecry: ...",
        // "summoned Raid Leader; 2 2", "(Deciphers in 2 turns.)"). Commas give a short pause instead.
        // Only for the system voice; VoiceOver and history tools get the text as it was.
        private static string SoftenPauses(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }
            try
            {
                var softened = text.Replace("\r", " ").Replace("\n", " ").Replace("...", ".").Replace("\u2026", ".");
                softened = s_colonOrSemicolon.Replace(softened, ", ");
                softened = s_brackets.Replace(softened, "");
                softened = s_repeatedPunctuation.Replace(softened, "$1");
                softened = System.Text.RegularExpressions.Regex.Replace(softened, @" {2,}", " ");
                return softened.Trim();
            }
            catch (Exception)
            {
                return text;
            }
        }

        // Speaking time only; VoiceOver's delay in starting is added separately
        private static float EstimateSpeakingSeconds(string text)
        {
            // About 6 characters per word, the rule of thumb Hearthstone Access uses for its game speed. Numbers take
            // longer to say than to write ("1650" is "one thousand six hundred fifty"), and VoiceOver pauses briefly
            // at the end of each sentence or clause.
            float characters = 0;
            int digits = 0;
            foreach (var c in text)
            {
                if (char.IsDigit(c))
                {
                    digits++;
                    continue;
                }
                if (digits > 0)
                {
                    characters += 4 + 9 * (digits - 1);
                    digits = 0;
                }
                characters += 1;
                if (c == '.' || c == '!' || c == '?' || c == ';' || c == ':')
                {
                    characters += 4;
                }
                else if (c == ',')
                {
                    characters += 2;
                }
            }
            if (digits > 0)
            {
                characters += 4 + 9 * (digits - 1);
            }
            float charactersPerSecond = GetWaitWordsPerMinute() * 6f / 60f;
            return characters / charactersPerSecond;
        }

        private static int GetWaitWordsPerMinute()
        {
            RefreshVoiceOverRateIfNeeded();
            return s_voiceOverWordsPerMinute > 0 ? s_voiceOverWordsPerMinute : FallbackWordsPerMinute;
        }

        // VoiceOver keeps its voice and rate in the com.apple.SpeakSelection preferences:
        // VoiceOverDefaultVoiceSelections = [ language, { voiceId, rate = 0...1, voiceSettings = { minRate, maxRate } }, ... ]
        // where minRate/maxRate are the voice's words per minute at 0% and 100%. Read through cfprefsd every few
        // seconds rather than from the file, which macOS can write out much later than the change.
        private static void RefreshVoiceOverRateIfNeeded()
        {
            var now = Time.realtimeSinceStartup;
            if (now < s_nextVoiceOverRateCheck)
            {
                return;
            }
            s_nextVoiceOverRateCheck = now + 3f;

            try
            {
                int wpm = ReadVoiceOverSettingsLive(out string voiceId, out string source);
                if (wpm <= 0)
                {
                    var path = SpeakSelectionPath();
                    if (path != null && File.Exists(path))
                    {
                        wpm = ReadVoiceOverSettingsFromFile(path, out voiceId);
                        source = "settings file";
                    }
                }
                if (wpm <= 0)
                {
                    return;
                }
                if (wpm != s_voiceOverWordsPerMinute || voiceId != s_voiceOverVoiceId)
                {
                    LogInfo($"MacSpeech: VoiceOver voice is {voiceId ?? "unknown"}, at about {wpm} words per minute (from {source})");
                }
                s_voiceOverWordsPerMinute = wpm;
                s_voiceOverVoiceId = voiceId;
            }
            catch (Exception e)
            {
                LogError($"MacSpeech: could not read the VoiceOver rate: {e}");
            }
        }

        private static string SpeakSelectionPath()
        {
            var home = Environment.GetEnvironmentVariable("HOME");
            return string.IsNullOrEmpty(home) ? null : Path.Combine(home, "Library", "Preferences", "com.apple.SpeakSelection.plist");
        }

        private static int ReadVoiceOverSettingsLive(out string voiceId, out string source)
        {
            voiceId = null;
            source = "VoiceOver settings";
            var domain = NewString("com.apple.SpeakSelection");
            var key = NewString("VoiceOverDefaultVoiceSelections");
            try
            {
                CFPreferencesAppSynchronize(domain);
                var selections = CFPreferencesCopyAppValue(key, domain);
                if (selections == IntPtr.Zero)
                {
                    return 0;
                }
                try
                {
                    return ReadVoiceOverSelections(selections, out voiceId);
                }
                finally
                {
                    CFRelease(selections);
                }
            }
            finally
            {
                Release(key);
                Release(domain);
            }
        }

        private static int ReadVoiceOverSettingsFromFile(string path, out string voiceId)
        {
            voiceId = null;
            var nsPath = NewString(path);
            try
            {
                var plist = Msg(Class("NSDictionary"), Sel("dictionaryWithContentsOfFile:"), nsPath);
                if (plist == IntPtr.Zero)
                {
                    return 0;
                }
                return ReadVoiceOverSelections(ObjectForKey(plist, "VoiceOverDefaultVoiceSelections"), out voiceId);
            }
            finally
            {
                Release(nsPath);
            }
        }

        // VoiceOver's default voice (e.g. com.apple.speech.synthesis.voice.Alex) and its speed in words per minute
        private static int ReadVoiceOverSelections(IntPtr selections, out string voiceId)
        {
            voiceId = null;
            if (selections == IntPtr.Zero || !IsKindOf(selections, "NSArray"))
            {
                return 0;
            }

            long count = (long)Msg(selections, Sel("count"));
            for (long i = 0; i < count; i++)
            {
                var selection = Msg(selections, Sel("objectAtIndex:"), (IntPtr)i);
                if (selection == IntPtr.Zero || !IsKindOf(selection, "NSDictionary"))
                {
                    continue;
                }
                voiceId = StringForKey(selection, "voiceId") ?? StringForKey(selection, "voiceIdentifier");
                double rate = NumberForKey(selection, "rate", 0.5);
                double minRate = 175, maxRate = 900; // used by Apple's voices when a voice doesn't say
                var settings = ObjectForKey(selection, "voiceSettings");
                if (settings != IntPtr.Zero && IsKindOf(settings, "NSDictionary"))
                {
                    minRate = NumberForKey(settings, "minRate", minRate);
                    maxRate = NumberForKey(settings, "maxRate", maxRate);
                }
                rate = Math.Max(0, Math.Min(1, rate));
                return (int)Math.Round(minRate + rate * (maxRate - minRate));
            }
            return 0;
        }

        private static IntPtr ObjectForKey(IntPtr dictionary, string key)
        {
            var nsKey = NewString(key);
            try
            {
                return Msg(dictionary, Sel("objectForKey:"), nsKey);
            }
            finally
            {
                Release(nsKey);
            }
        }

        private static double NumberForKey(IntPtr dictionary, string key, double fallback)
        {
            var value = ObjectForKey(dictionary, key);
            if (value == IntPtr.Zero || !MsgBool(value, Sel("respondsToSelector:"), Sel("doubleValue")))
            {
                return fallback;
            }
            return MsgDouble(value, Sel("doubleValue"));
        }

        private static string StringForKey(IntPtr dictionary, string key)
        {
            var value = ObjectForKey(dictionary, key);
            if (value == IntPtr.Zero || !IsKindOf(value, "NSString"))
            {
                return null;
            }
            var utf8 = Msg(value, Sel("UTF8String"));
            if (utf8 == IntPtr.Zero)
            {
                return null;
            }
            var bytes = new List<byte>();
            for (int i = 0; i < 4096; i++)
            {
                var b = Marshal.ReadByte(utf8, i);
                if (b == 0)
                {
                    break;
                }
                bytes.Add(b);
            }
            var text = Encoding.UTF8.GetString(bytes.ToArray());
            return text.Length > 0 ? text : null;
        }

        private static bool IsKindOf(IntPtr obj, string className)
        {
            return MsgBool(obj, Sel("isKindOfClass:"), Class(className));
        }

        private static string WaitRateSettingPath()
        {
            return Path.Combine(GetHearthstoneRoot(), "Accessibility", "macos-speech-rate.txt");
        }

        // macos-speech-rate.txt: "off", "auto", or "auto+20" / "auto-10" (a percentage added to the waits)
        private static int ReadWaitRateSetting()
        {
            try
            {
                var path = WaitRateSettingPath();
                if (File.Exists(path))
                {
                    var value = File.ReadAllText(path).Trim().ToLowerInvariant().Replace(" ", "").Replace("%", "");
                    if (value == "off")
                    {
                        return WaitOff;
                    }
                    if (value.StartsWith("auto") && int.TryParse(value.Substring(4), out int percent))
                    {
                        return Math.Max(-50, Math.Min(300, percent));
                    }
                }
            }
            catch (Exception)
            {
                // Use the default
            }
            return WaitAuto; // includes the fixed rates earlier builds wrote
        }

        private static void ChangeWaitRate(int direction)
        {
            int index = Array.IndexOf(WaitSettings, s_waitSetting);
            if (index < 0)
            {
                // A custom value from the settings file: start from the nearest preset
                index = 1;
                while (index < WaitSettings.Length - 1 && WaitSettings[index] < s_waitSetting)
                {
                    index++;
                }
            }
            index = Math.Max(0, Math.Min(WaitSettings.Length - 1, index + direction));
            s_waitSetting = WaitSettings[index];
            s_voiceOverBusyUntil = 0f;

            string saved = s_waitSetting == WaitOff ? "off" : s_waitSetting == WaitAuto ? "auto" : $"auto{s_waitSetting:+0;-0}";
            try
            {
                File.WriteAllText(WaitRateSettingPath(), saved);
            }
            catch (Exception e)
            {
                LogError($"MacSpeech: could not save the speech rate: {e}");
            }

            string message;
            if (s_waitSetting == WaitOff)
            {
                message = Text.Get("ACCESSIBILITY_REWRITE_SPEECH_WAIT_OFF", "Waiting for speech off. New messages cut off VoiceOver.");
            }
            else
            {
                s_nextVoiceOverRateCheck = 0f;
                RefreshVoiceOverRateIfNeeded();
                string speed = s_voiceOverWordsPerMinute > 0
                    ? Text.Get("ACCESSIBILITY_REWRITE_SPEECH_VOICEOVER_SPEED", "VoiceOver at about {0} words per minute", s_voiceOverWordsPerMinute)
                    : Text.Get("ACCESSIBILITY_REWRITE_SPEECH_VOICEOVER_SPEED_UNKNOWN", "couldn't read the VoiceOver speed");
                message = s_waitSetting == WaitAuto ? Text.Get("ACCESSIBILITY_REWRITE_SPEECH_WAIT", "Waiting for speech. {0}.", speed)
                    : s_waitSetting > 0 ? Text.Get("ACCESSIBILITY_REWRITE_SPEECH_WAIT_PLUS", "Waiting for speech, plus {0} percent. {1}.", s_waitSetting, speed)
                    : Text.Get("ACCESSIBILITY_REWRITE_SPEECH_WAIT_MINUS", "Waiting for speech, minus {0} percent. {1}.", -s_waitSetting, speed);
            }
            LogInfo($"MacSpeech: {message} (setting {saved})");
            Output(message, true);
        }

        private static Backend ReadConfiguredBackend()
        {
            try
            {
                var path = Path.Combine(GetHearthstoneRoot(), "Accessibility", "macos-speech.txt");
                if (!File.Exists(path))
                {
                    return Backend.Auto;
                }

                switch (File.ReadAllText(path).Trim().ToLowerInvariant())
                {
                    case "voiceover":
                        return Backend.VoiceOver;
                    case "applescript":
                        return Backend.VoiceOverAppleScript;
                    case "voice":
                    case "system":
                        return Backend.SystemVoice;
                    default:
                        return Backend.Auto;
                }
            }
            catch (Exception)
            {
                return Backend.Auto;
            }
        }

        // Reads an exported NSString constant from AppKit, or builds it from its known value
        private static IntPtr ReadAppKitString(string symbol, string knownValue)
        {
            var handle = dlopen(AppKitPath, RTLD_LAZY);
            if (handle != IntPtr.Zero)
            {
                var address = dlsym(handle, symbol);
                if (address != IntPtr.Zero)
                {
                    var value = Marshal.ReadIntPtr(address);
                    if (value != IntPtr.Zero)
                    {
                        return value;
                    }
                }
            }

            // Kept alive for the whole session on purpose
            return NewString(knownValue);
        }

        private static IntPtr NewString(string text)
        {
            var utf8 = Encoding.UTF8.GetBytes(text + "\0");
            return MsgUtf8(Msg(Class("NSString"), Sel("alloc")), Sel("initWithUTF8String:"), utf8);
        }

        private static void Release(IntPtr obj)
        {
            if (obj != IntPtr.Zero)
            {
                Msg(obj, Sel("release"));
            }
        }

        private static IntPtr Sel(string name)
        {
            if (!s_selectors.TryGetValue(name, out var selector))
            {
                selector = sel_registerName(name);
                s_selectors[name] = selector;
            }

            return selector;
        }

        private static IntPtr Class(string name)
        {
            if (!s_classes.TryGetValue(name, out var cls))
            {
                cls = objc_getClass(name);
                if (cls == IntPtr.Zero)
                {
                    throw new InvalidOperationException($"Objective-C class {name} not found");
                }
                s_classes[name] = cls;
            }

            return cls;
        }

        private static void LogInfo(string message)
        {
            ModLog.Info(message);
        }

        private static void LogError(string message)
        {
            ModLog.Error(message);
        }
    }
}
