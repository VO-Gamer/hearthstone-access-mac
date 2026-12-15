using System;
using System.IO;
using System.Runtime.InteropServices;
using Text = HearthstoneAccess.Core.Text;

namespace HearthstoneAccess.Platform
{
    // Windows speech (24 November 2026): the running screen reader (NVDA, JAWS and others) through Tolk, or the
    // Windows voice (SAPI) when none is running. Tolk.dll and its helpers (nvdaControllerClient64.dll, SAAPI64.dll)
    // are installed with the mod in Accessibility\HearthstoneAccess, outside the game's own folders, so a game update
    // or a Battle.net repair never removes them. MacSpeech hands every call here on Windows.
    internal static class WindowsSpeech
    {
        private const string Tolk = "Tolk.dll";

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetDllDirectoryW(string path);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string path);

        [DllImport(Tolk)]
        private static extern void Tolk_Load();

        [DllImport(Tolk)]
        private static extern void Tolk_Unload();

        [DllImport(Tolk)]
        private static extern void Tolk_TrySAPI([MarshalAs(UnmanagedType.I1)] bool trySapi);

        [DllImport(Tolk)]
        private static extern void Tolk_PreferSAPI([MarshalAs(UnmanagedType.I1)] bool preferSapi);

        [DllImport(Tolk)]
        private static extern IntPtr Tolk_DetectScreenReader();

        [DllImport(Tolk, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool Tolk_Output(string text, [MarshalAs(UnmanagedType.I1)] bool interrupt);

        [DllImport(Tolk)]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool Tolk_Silence();

        // NVDA's own check, for the log (0: running)
        [DllImport("nvdaControllerClient64.dll")]
        private static extern int nvdaController_testIfRunning();

        private static bool s_loaded, s_failed, s_preferSapi;
        private static DateTime s_nextLookAgain = DateTime.MinValue;

        private static string PreferSapiSetting => Paths.Setting("windows-use-windows-voice.txt");

        internal static void Load()
        {
            if (s_loaded || s_failed)
            {
                return;
            }
            try
            {
                // Tolk loads the screen readers' helper DLLs by name: let Windows look in the mod's folder first
                SetDllDirectoryW(Paths.ModFolder);
                if (LoadLibraryW(Path.Combine(Paths.ModFolder, Tolk)) == IntPtr.Zero)
                {
                    throw new DllNotFoundException($"{Tolk} isn't in {Paths.ModFolder} (error {Marshal.GetLastWin32Error()})");
                }
                Tolk_Load();
                Tolk_TrySAPI(true);
                s_preferSapi = File.Exists(PreferSapiSetting);
                Tolk_PreferSAPI(s_preferSapi);
                s_loaded = true;
                ModLog.Info($"WindowsSpeech loaded (Hearthstone Access {Entry.Version}). Speaking with: {ScreenReaderName() ?? "nothing"}. {NvdaCheck()}. Hearthstone folder: {Paths.GameRoot}");
            }
            catch (Exception e)
            {
                s_failed = true;
                ModLog.Error("WindowsSpeech: couldn't load Tolk, so the mod can't speak: " + e);
            }
        }

        internal static void Unload()
        {
            if (!s_loaded)
            {
                return;
            }
            try
            {
                Tolk_Unload();
            }
            catch (Exception)
            {
                // Shutting down anyway
            }
            s_loaded = false;
        }

        private static string NvdaCheck()
        {
            try
            {
                int result = nvdaController_testIfRunning();
                return result == 0 ? "NVDA answers" : $"NVDA doesn't answer (error {result})";
            }
            catch (Exception e)
            {
                return "NVDA's helper couldn't be used: " + e.GetType().Name;
            }
        }

        // Tolk keeps the first voice it finds, and the Windows voice is always there: if the screen reader wasn't
        // answering then (started after the game, or busy while it started), the mod stayed on the Windows voice. While
        // it's on the Windows voice and the player hasn't chosen it, Tolk looks again every 5 seconds (player, 30
        // November 2026: "it uses SAPI by default").
        private static void LookForScreenReaderAgain()
        {
            if (s_preferSapi || DateTime.UtcNow < s_nextLookAgain || !IsUsingSystemVoice())
            {
                return;
            }
            s_nextLookAgain = DateTime.UtcNow.AddSeconds(5);
            try
            {
                Tolk_Unload();
                Tolk_Load();
                Tolk_TrySAPI(true);
                Tolk_PreferSAPI(false);
                var now = ScreenReaderName();
                if (now != null && now != "SAPI")
                {
                    ModLog.Info($"WindowsSpeech: now speaking with {now}");
                }
            }
            catch (Exception e)
            {
                ModLog.Error("WindowsSpeech: looking for the screen reader again failed: " + e.Message);
            }
        }

        internal static bool Output(string text, bool interrupt)
        {
            Load();
            if (!s_loaded)
            {
                return false;
            }
            LookForScreenReaderAgain();
            text = Phrases.ApplySwaps(text); // the player's word swaps (Change what the mod says)
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            try
            {
                return Tolk_Output(text, interrupt);
            }
            catch (Exception e)
            {
                ModLog.Error("WindowsSpeech: speaking failed: " + e.Message);
                return false;
            }
        }

        internal static void Interrupt()
        {
            if (!s_loaded)
            {
                return;
            }
            try
            {
                Tolk_Silence();
            }
            catch (Exception e)
            {
                ModLog.Error("WindowsSpeech: interrupt failed: " + e.Message);
            }
        }

        // The screen reader Tolk is talking to ("NVDA", "JAWS", "SAPI"), or null
        internal static string ScreenReaderName()
        {
            if (!s_loaded)
            {
                return null;
            }
            try
            {
                var name = Tolk_DetectScreenReader();
                return name == IntPtr.Zero ? null : Marshal.PtrToStringUni(name);
            }
            catch (Exception)
            {
                return null;
            }
        }

        // Tolk's IsUsingSAPI: true when no screen reader is doing the talking
        internal static bool IsUsingSystemVoice()
        {
            var name = ScreenReaderName();
            return name == null || name == "SAPI";
        }

        // For the mod options menu
        internal static string DescribeSpeech()
        {
            Load();
            if (!s_loaded)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SPEECH_NOT_WORKING_WINDOWS", "Speech: not working (Tolk.dll couldn't be loaded)");
            }
            if (IsUsingSystemVoice())
            {
                return s_preferSapi ? Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SPEECH_WINDOWS_VOICE_PREFERRED", "Speech: Windows voice (Enter switches to your screen reader)") : Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SPEECH_WINDOWS_VOICE_NO_READER", "Speech: Windows voice (no screen reader is running)");
            }
            return Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SPEECH_SCREEN_READER", "Speech: {0} (Enter switches to the Windows voice)", ScreenReaderName());
        }

        internal static void SwitchVoice()
        {
            Load();
            if (!s_loaded)
            {
                return;
            }
            s_preferSapi = !s_preferSapi;
            try
            {
                if (s_preferSapi)
                {
                    File.WriteAllText(PreferSapiSetting, "1\n");
                }
                else if (File.Exists(PreferSapiSetting))
                {
                    File.Delete(PreferSapiSetting);
                }
            }
            catch (Exception e)
            {
                ModLog.Error("WindowsSpeech: couldn't save the voice setting: " + e.Message);
            }
            Tolk_PreferSAPI(s_preferSapi);
            Output(IsUsingSystemVoice() ? Text.Get("ACCESSIBILITY_REWRITE_SPEECH_WINDOWS_VOICE", "Windows voice") : ScreenReaderName(), true);
        }
    }
}
