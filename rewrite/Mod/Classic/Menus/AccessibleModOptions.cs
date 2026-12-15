using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // Mod options (Hearthstone Access for Mac): in the game menu (Escape), after Options, and on F3 anywhere.
    //   Change what the mod says: opens the Hearthstone Access app's message editor
    //   Speech: VoiceOver or the system voice, and faster or slower
    //   Zone names: whether jumping to a zone with its key says the zone's name again
    //   Tips and hints: whether the game's tip bubbles and the innkeeper's hints are read
    //   Add-ons can add their own sections (see ExtraSections)
    //   Send a bug report with your log: the log on the clipboard and GitHub's new-issue page in the browser
    //   Debug logging: on or off for this session
    // Backspace or Escape goes back (to the game menu, if that's where it was opened from).
    class AccessibleModOptions : AccessibleUI
    {
        private static readonly AccessibleModOptions s_instance = new AccessibleModOptions();

        // Other parts of the mod can add a section: its name (read each time the menu is shown) and what it opens
        internal static readonly List<KeyValuePair<Func<string>, Action<AccessibleModOptions>>> ExtraSections =
            new List<KeyValuePair<Func<string>, Action<AccessibleModOptions>>>();

        private AccessibleMenu m_mainMenu;
        private AccessibleMenu m_subMenu;
        private Action m_onClose;
        private bool m_isOpen;

        internal static AccessibleModOptions Get()
        {
            return s_instance;
        }

        internal static bool IsOpen => s_instance.m_isOpen;

        // Saved in Accessibility/macos-zone-names.txt: "skip" or "say"
        private static bool? s_skipZoneNames;

        internal static bool SkipZoneNames
        {
            get
            {
                if (!s_skipZoneNames.HasValue)
                {
                    try
                    {
                        var path = ZoneNamesPath();
                        s_skipZoneNames = File.Exists(path) && File.ReadAllText(path).Trim().ToLowerInvariant() == "skip";
                    }
                    catch (Exception)
                    {
                        s_skipZoneNames = false;
                    }
                }
                return s_skipZoneNames.Value;
            }
            set
            {
                s_skipZoneNames = value;
                try
                {
                    File.WriteAllText(ZoneNamesPath(), value ? "skip" : "say");
                }
                catch (Exception e)
                {
                    AccessibilityUtils.LogDebug($"AccessibleModOptions: couldn't save the zone names setting: {e.Message}");
                }
            }
        }

        // Saved in Accessibility/macos-tips.txt: "skip" or "say". The game's tip bubbles and the innkeeper's hints
        // (popups and quotes without a voice line), which are often noise.
        private static bool? s_skipTips;

        internal static bool SkipTips
        {
            get
            {
                if (!s_skipTips.HasValue)
                {
                    try
                    {
                        var path = TipsPath();
                        s_skipTips = File.Exists(path) && File.ReadAllText(path).Trim().ToLowerInvariant() == "skip";
                    }
                    catch (Exception)
                    {
                        s_skipTips = false;
                    }
                }
                return s_skipTips.Value;
            }
            set
            {
                s_skipTips = value;
                try
                {
                    File.WriteAllText(TipsPath(), value ? "skip" : "say");
                }
                catch (Exception e)
                {
                    AccessibilityUtils.LogDebug($"AccessibleModOptions: couldn't save the tips setting: {e.Message}");
                }
            }
        }

        // Saved in Accessibility/macos-friends-order.txt: "game", "name" or "recent" (14 December 2026, player request).
        // Game: the game's own order, friends in Hearthstone first, then other games, then online, then offline (the
        // default, as before). Name: alphabetical. Recent: the friends you last played with, spectated or chatted with
        // first, then alphabetical.
        internal enum FriendsOrderKind { Game, Name, Recent }

        private static FriendsOrderKind? s_friendsOrder;

        internal static FriendsOrderKind FriendsOrder
        {
            get
            {
                if (!s_friendsOrder.HasValue)
                {
                    s_friendsOrder = FriendsOrderKind.Game;
                    try
                    {
                        var path = FriendsOrderPath();
                        var saved = File.Exists(path) ? File.ReadAllText(path).Trim().ToLowerInvariant() : "";
                        if (saved == "name") s_friendsOrder = FriendsOrderKind.Name;
                        else if (saved == "recent") s_friendsOrder = FriendsOrderKind.Recent;
                    }
                    catch (Exception)
                    {
                    }
                }
                return s_friendsOrder.Value;
            }
            set
            {
                s_friendsOrder = value;
                try
                {
                    File.WriteAllText(FriendsOrderPath(), value == FriendsOrderKind.Name ? "name" : value == FriendsOrderKind.Recent ? "recent" : "game");
                }
                catch (Exception e)
                {
                    AccessibilityUtils.LogDebug($"AccessibleModOptions: couldn't save the friends order setting: {e.Message}");
                }
            }
        }

        private static string FriendsOrderLabel()
        {
            switch (FriendsOrder)
            {
                case FriendsOrderKind.Name:
                    return Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_FRIENDS_BY_NAME", "Friends list order: alphabetical");
                case FriendsOrderKind.Recent:
                    return Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_FRIENDS_BY_RECENT", "Friends list order: recently played or chatted with first");
                default:
                    return Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_FRIENDS_BY_GAME", "Friends list order: in Hearthstone first");
            }
        }

        private static string FriendsOrderPath()
        {
            return Path.Combine(MacSpeech.GetHearthstoneRoot(), "Accessibility", "macos-friends-order.txt");
        }

        private static string TipsPath()
        {
            return Path.Combine(MacSpeech.GetHearthstoneRoot(), "Accessibility", "macos-tips.txt");
        }

        private static string ZoneNamesPath()
        {
            return Path.Combine(MacSpeech.GetHearthstoneRoot(), "Accessibility", "macos-zone-names.txt");
        }

        private static readonly KeyCode[] s_navigationKeys =
        {
            KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.Home, KeyCode.End,
            KeyCode.Tab, KeyCode.Return, KeyCode.KeypadEnter, KeyCode.Space, KeyCode.Backspace, KeyCode.Escape,
        };

        // True when a key other than the navigation keys was pressed this frame: a zone's own key
        internal static bool ZoneKeyPressedThisFrame()
        {
            if (!Input.anyKeyDown)
            {
                return false;
            }
            foreach (var key in s_navigationKeys)
            {
                if (Input.GetKeyDown(key))
                {
                    return false;
                }
            }
            return true;
        }

        // onClose: what to do after going back (for example, read the game menu again)
        internal static void Open(Action onClose)
        {
            s_instance.DoOpen(onClose);
        }

        private void DoOpen(Action onClose)
        {
            m_onClose = onClose;
            m_subMenu = null;
            BuildMainMenu();
            if (!m_isOpen)
            {
                m_isOpen = true;
                AccessibilityMgr.ShowUI(this);
            }
            m_mainMenu.StartReading();
        }

        internal void Close()
        {
            if (!m_isOpen)
            {
                return;
            }
            m_isOpen = false;
            m_subMenu = null;
            AccessibilityMgr.HideUI(this);
            var onClose = m_onClose;
            m_onClose = null;
            onClose?.Invoke();
        }

        // Backspace or Escape: out of a section, or out of the menu
        internal void GoBack()
        {
            if (m_subMenu != null)
            {
                m_subMenu = null;
                m_mainMenu.StartReading();
            }
            else
            {
                Close();
            }
        }

        private void BuildMainMenu()
        {
            m_mainMenu = new AccessibleMenu(this, Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_MOD_OPTIONS", "Mod options"), GoBack, true);
            // Windows: the screen reader sets its own speed. The message editor and the update check are in the Windows
            // app too (30 November 2026), opened from the Accessibility folder like the Mac app.
            bool windows = HearthstoneAccess.Platform.OS.IsWindows;
            m_mainMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_CHANGE_MESSAGES", "Change what the mod says"), OpenPhraseEditor);
            m_mainMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_CHECK_FOR_UPDATE", "Check for a newer version of Hearthstone Access"), CheckForUpdate);
            m_mainMenu.AddOption(() => MacSpeech.DescribeSpeech(), () =>
            {
                MacSpeech.SwitchVoice();
            });
            if (!windows)
            {
                m_mainMenu.AddOption(() => MacSpeech.SpeedChangesSystemVoice() ? Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SPEAK_FASTER", "Speak faster") : Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_WAIT_LESS", "Wait less for VoiceOver (shorter pauses)"),
                    () => MacSpeech.ChangeSpeechSpeed(1));
                m_mainMenu.AddOption(() => MacSpeech.SpeedChangesSystemVoice() ? Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SPEAK_SLOWER", "Speak slower") : Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_WAIT_MORE", "Wait more for VoiceOver (fewer cut-offs)"),
                    () => MacSpeech.ChangeSpeechSpeed(-1));
            }
            m_mainMenu.AddOption(() => SkipZoneNames ? Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_ZONE_NAMES_SKIPPED", "Zone names when you jump to a zone: skipped") : Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_ZONE_NAMES_SAID", "Zone names when you jump to a zone: said"), () =>
            {
                SkipZoneNames = !SkipZoneNames;
                AccessibilityMgr.Output(this, SkipZoneNames
                    ? Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_ZONE_NAMES_NOW_SKIPPED", "Zone names skipped when you jump to a zone with its key, and when you switch boards in Duos. Moving into a zone with the arrows still says it.")
                    : Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_ZONE_NAMES_NOW_SAID", "Zone names said, and the board when you switch boards in Duos"));
            });
            m_mainMenu.AddOption(() => SkipTips ? Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_TIPS_SKIPPED", "Tips and hints: skipped") : Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_TIPS_SAID", "Tips and hints: said"), () =>
            {
                SkipTips = !SkipTips;
                AccessibilityMgr.Output(this, SkipTips
                    ? Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_TIPS_NOW_SKIPPED", "Tips and hints skipped: the game's tip bubbles and the innkeeper's hints aren't read.")
                    : Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_TIPS_NOW_SAID", "Tips and hints said"));
            });
            // Enter goes to the next order: in Hearthstone first, alphabetical, recently played or chatted with first
            m_mainMenu.AddOption(FriendsOrderLabel, () =>
            {
                FriendsOrder = FriendsOrder == FriendsOrderKind.Game ? FriendsOrderKind.Name
                    : FriendsOrder == FriendsOrderKind.Name ? FriendsOrderKind.Recent : FriendsOrderKind.Game;
                AccessibilityMgr.Output(this, FriendsOrderLabel());
            });
            foreach (var section in ExtraSections)
            {
                var open = section.Value;
                m_mainMenu.AddOption(() => section.Key(), () => open(this));
            }
            m_mainMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SEND_LOG", "Send a bug report with your log"), OfferLogReport);
            m_mainMenu.AddOption(() => AccessibilityUtils.GetDebugLoggingState() ? Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_DEBUG_LOGGING_ON", "Debug logging: on") : Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_DEBUG_LOGGING_OFF", "Debug logging: off"), () =>
            {
                AccessibilityUtils.DebugLoggingToggle();
                AccessibilityMgr.Output(this, AccessibilityUtils.GetDebugLoggingState()
                    ? Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_DEBUG_LOGGING_NOW_ON", "Debug logging on for this session") : Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_DEBUG_LOGGING_NOW_OFF", "Debug logging off for this session"));
            });
            m_mainMenu.AddOption(GameStrings.Get("GLOBAL_BACK"), GoBack);
        }

        // For a section's own menu (Backspace goes back to the mod options)
        internal AccessibleMenu CreateSubMenu(string name)
        {
            return new AccessibleMenu(this, name, GoBack, true);
        }

        internal void ShowSubMenu(AccessibleMenu menu)
        {
            m_subMenu = menu;
            m_subMenu.StartReading();
        }

        // Change what the mod says: the Hearthstone Access app's message editor, the same one as in the app
        private void OpenPhraseEditor()
        {
            if (AccessibilityUtils.IsInPvPGame() || SceneMgr.Get()?.GetMode() == SceneMgr.Mode.GAMEPLAY)
            {
                var confirm = CreateSubMenu(Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_EDITOR_IN_MATCH", "You're in a match, and your turn clock keeps running while the editor is open"));
                confirm.AddOption(Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_OPEN_EDITOR_ANYWAY", "Open the editor anyway"), LaunchPhraseEditor);
                confirm.AddOption(GameStrings.Get("GLOBAL_CANCEL"), GoBack);
                ShowSubMenu(confirm);
                return;
            }
            LaunchPhraseEditor();
        }

        // Rewrite addition (23 November 2026, player request): the app checks the project's release page; if there's a
        // newer version and the player chooses Update, it downloads it, quits Hearthstone, installs it and starts
        // Hearthstone again. Otherwise it says so and goes back to the game.
        private void CheckForUpdate()
        {
            if (AccessibilityUtils.IsInPvPGame() || SceneMgr.Get()?.GetMode() == SceneMgr.Mode.GAMEPLAY)
            {
                var confirm = CreateSubMenu(Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_UPDATE_IN_MATCH", "You're in a match. If there's a newer version and you choose to update, Hearthstone restarts, and you may lose the match"));
                confirm.AddOption(Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_CHECK_ANYWAY", "Check anyway"), LaunchUpdateCheck);
                confirm.AddOption(GameStrings.Get("GLOBAL_CANCEL"), GoBack);
                ShowSubMenu(confirm);
                return;
            }
            LaunchUpdateCheck();
        }

        // Windows: the app kept in the Accessibility folder by the installer. It asks for administrator rights (Windows
        // shows its prompt over the game).
        private static string WindowsApp() =>
            Path.Combine(Path.Combine(Path.Combine(HearthstoneAccess.Paths.GameRoot, "Accessibility"), "Hearthstone Access app"), "Hearthstone Access.exe");

        private bool LaunchWindowsApp(string argument, string opening, string missing)
        {
            var exe = WindowsApp();
            if (!File.Exists(exe))
            {
                AccessibilityMgr.Output(this, missing);
                return false;
            }
            // Windows' own ShellExecute, as Explorer does on a double-click: it brings up the administrator prompt the app
            // asks for. (Process.Start through the game's trimmed .NET didn't open it: player, 30 November 2026, "says can
            // not open app".) The game waits while Windows shows the prompt.
            try
            {
                var result = ShellExecuteW(IntPtr.Zero, "open", exe, argument, Path.GetDirectoryName(exe), 1).ToInt64();
                if (result > 32)
                {
                    AccessibilityMgr.Output(this, opening);
                    m_subMenu = null;
                    return true;
                }
                HearthstoneAccess.ModLog.Error($"couldn't open the Hearthstone Access app {exe}: ShellExecute returned {result}");
                AccessibilityMgr.Output(this, result == 5
                    ? Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_APP_NO_ADMIN", "The Hearthstone Access app didn't open: Windows didn't give it administrator rights")
                    : Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_APP_WINDOWS_ERROR", "Couldn't open the Hearthstone Access app (Windows error {0})", result));
                return false;
            }
            catch (Exception e)
            {
                HearthstoneAccess.ModLog.Error("couldn't open the Hearthstone Access app: " + e);
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_APP_DIDNT_OPEN", "Couldn't open the Hearthstone Access app"));
                return false;
            }
        }

        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern IntPtr ShellExecuteW(IntPtr window, string verb, string file, string parameters, string directory, int show);

        private void LaunchUpdateCheck()
        {
            if (HearthstoneAccess.Platform.OS.IsWindows)
            {
                LaunchWindowsApp("check-from-game", Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_CHECKING_WINDOWS", "Checking for a newer version of Hearthstone Access. Windows asks for administrator rights first."),
                    Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_APP_MISSING_CHECK_WINDOWS", "The Hearthstone Access app isn't in the Accessibility folder inside the Hearthstone folder. Open Hearthstone Access.exe from the folder you unzipped and choose Check for a newer version."));
                return;
            }
            var app = Path.Combine(Path.Combine(MacSpeech.GetHearthstoneRoot(), "Accessibility"), "Hearthstone Access.app");
            if (!Directory.Exists(app))
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_APP_MISSING_CHECK", "The Hearthstone Access app isn't in the Accessibility folder inside the Hearthstone folder. Open it from wherever you keep it to check for a newer version."));
                return;
            }
            if (MacSpeech.Spawn("/usr/bin/open", "-n", "-a", app, "--args", "check-from-game"))
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_CHECKING", "Checking for a newer version of Hearthstone Access."));
                m_subMenu = null;
            }
            else
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_APP_DIDNT_OPEN", "Couldn't open the Hearthstone Access app"));
            }
        }

        // Rewrite addition (6 December 2026, player request: "an option to upload your game logs to the github"): the end
        // of the log goes on the clipboard, with other people's names, chat and typed text left out (LogPrivacy), and the
        // project's page for a new issue opens in the browser. The player writes what happened, pastes the log and
        // submits it with their own GitHub account; the mod sends nothing itself (LogReport).
        private void OfferLogReport()
        {
            var about = HearthstoneAccess.Platform.OS.IsWindows
                ? Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SEND_LOG_ABOUT_WINDOWS", "Your log is copied, without other people's names, chat or what you typed, and a new bug report opens on GitHub in your browser. You need a GitHub account. Write what happened, paste the log after it with Control+V, and submit it.")
                : Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SEND_LOG_ABOUT", "Your log is copied, without other people's names, chat or what you typed, and a new bug report opens on GitHub in your browser. You need a GitHub account. Write what happened, paste the log after it with Command+V, and submit it.");
            if (AccessibilityUtils.IsInPvPGame() || SceneMgr.Get()?.GetMode() == SceneMgr.Mode.GAMEPLAY)
            {
                about = AccessibleSpeechUtils.CombineSentences(Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SEND_LOG_IN_MATCH", "You're in a match, and your turn clock keeps running while you're in the browser"), about);
            }
            var menu = CreateSubMenu(about);
            menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SEND_LOG_GO", "Copy the log and open GitHub"), SendLogReport);
            menu.AddOption(GameStrings.Get("GLOBAL_CANCEL"), GoBack);
            ShowSubMenu(menu);
        }

        private void SendLogReport()
        {
            int lines;
            try
            {
                var report = HearthstoneAccess.LogReport.Build(out lines);
                ClipboardUtils.CopyToClipboard(report);
                HearthstoneAccess.ModLog.Info($"bug report: the last {lines} lines of the log copied ({report.Length} characters)");
            }
            catch (Exception e)
            {
                HearthstoneAccess.ModLog.Error("bug report: couldn't copy the log: " + e);
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SEND_LOG_FAILED", "Couldn't copy the log"));
                return;
            }
            if (OpenInBrowser(HearthstoneAccess.LogReport.NewIssueAddress))
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SEND_LOG_OPENING", "Log copied. Opening GitHub."));
                m_subMenu = null;
            }
            else
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_SEND_LOG_NO_BROWSER", "Log copied, but the browser didn't open. Go to {0} and choose New issue.", HearthstoneAccess.LogReport.IssuesPage));
            }
        }

        // The default browser: Windows' own ShellExecute (as for the app), the Mac's open
        private static bool OpenInBrowser(string address)
        {
            if (HearthstoneAccess.Platform.OS.IsWindows)
            {
                try
                {
                    var result = ShellExecuteW(IntPtr.Zero, "open", address, null, null, 1).ToInt64();
                    if (result > 32)
                    {
                        return true;
                    }
                    HearthstoneAccess.ModLog.Error($"bug report: couldn't open the browser: ShellExecute returned {result}");
                    return false;
                }
                catch (Exception e)
                {
                    HearthstoneAccess.ModLog.Error("bug report: couldn't open the browser: " + e);
                    return false;
                }
            }
            return MacSpeech.Spawn("/usr/bin/open", address);
        }

        private void LaunchPhraseEditor()
        {
            if (HearthstoneAccess.Platform.OS.IsWindows)
            {
                LaunchWindowsApp("phrases", Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_OPENING_EDITOR_WINDOWS", "Opening the message editor. Windows asks for administrator rights first. Your changes apply in the game as you save them."),
                    Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_APP_MISSING_EDITOR_WINDOWS", "The Hearthstone Access app isn't in the Accessibility folder inside the Hearthstone folder. Open Hearthstone Access.exe from the folder you unzipped and choose Change what the mod says."));
                return;
            }
            var app = Path.Combine(Path.Combine(MacSpeech.GetHearthstoneRoot(), "Accessibility"), "Hearthstone Access.app");
            if (!Directory.Exists(app))
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_APP_MISSING_EDITOR", "The Hearthstone Access app isn't in the Accessibility folder inside the Hearthstone folder. Open it from wherever you keep it and choose Change what the mod says."));
                return;
            }
            if (MacSpeech.Spawn("/usr/bin/open", "-n", "-a", app, "--args", "phrases"))
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_OPENING_EDITOR", "Opening the message editor. Your changes apply in the game as you save them."));
                m_subMenu = null;
            }
            else
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_OPTIONS_APP_DIDNT_OPEN", "Couldn't open the Hearthstone Access app"));
            }
        }

        public void HandleAccessibleInput()
        {
            if (m_subMenu != null)
            {
                m_subMenu.HandleAccessibleInput();
            }
            else
            {
                m_mainMenu?.HandleAccessibleInput();
            }
        }

        public string GetAccessibleHelp()
        {
            return (m_subMenu ?? m_mainMenu)?.GetHelp();
        }
    }
}
