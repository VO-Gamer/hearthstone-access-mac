using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Hearthstone;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    static class AccessibilityMgr
    {
        private static AccessibleKey s_forcedKey; // Override everything else e.g. sometimes we need to press enter before anything is possible but we don't necessarily want a screen or UI
        private static Action s_forcedAction;

        private static List<AccessibleUI> s_curUIs = new List<AccessibleUI>();

        private static AccessibleScreen s_curScreen;

        private static PegUIElement s_curNotificationDismissButton;

        private static string s_helpOverride;

        // Our sound game object
        private static GameObject s_soundGameObject;

        private static bool s_enabled;

        private static bool s_textInputAllowed;

        // Frames the keys have been with a text box that isn't there any more (see Update)
        private static int s_framesWithoutTextBox;

        private static bool s_transitioningUIs;

        internal static void Initialize(GameObject rootGameObject)
        {
            try
            {
                AccLog.Print("Accessibility initialized");

                // The rewrite has loaded speech already; the simulated mouse is added by ClassicHooks

                s_enabled = true;

                // Init sound stuff for narration
                s_soundGameObject = InitSoundGameObject();
                s_soundGameObject.transform.parent = rootGameObject.transform;
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        internal static void Shutdown()
        {
            AccLog.Print("Accessibility shutdown");
            ScreenReader.Unload();
        }

        // Rewrite: the driver (ClassicHooks, AccessBehaviour) asks which screen the old code has, and clears one
        // that belongs to a scene that has gone
        internal static AccessibleScreen CurrentScreen => s_curScreen;

        internal static bool HasFocusedUI => s_curUIs.Count > 0;

        // Rewrite (6 December 2026), for the log when keys get no answer (SilentKeys): the screen and its popups, top last
        internal static string FocusDescription()
        {
            var text = s_curScreen?.GetType().Name ?? "no screen";
            if (s_curUIs.Count == 0)
            {
                return text;
            }
            var uis = new List<string>();
            foreach (var ui in s_curUIs)
            {
                uis.Add(ui?.GetType().Name ?? "null");
            }
            return text + ", popups " + string.Join(" > ", uis.ToArray());
        }

        internal static void ClearScreen(AccessibleScreen screen)
        {
            if (s_curScreen == screen)
            {
                HearthstoneAccess.ModLog.Info("classic screen: none (was " + screen?.GetType().Name + ")");
                s_curScreen = null;
            }
        }

        internal static void ClearUIs()
        {
            s_curUIs.Clear();
            s_curNotificationDismissButton = null;
            s_forcedKey = null;
        }

        internal static void IncreaseSpeechRate() => GetSpeechMgr()?.IncreaseSpeechRate();

        internal static void DecreaseSpeechRate() => GetSpeechMgr()?.DecreaseSpeechRate();

        internal static bool IsCurrentScreen(AccessibleScreen screen)
        {
            return s_curScreen == screen;
        }

        internal static void SetScreen(AccessibleScreen screen)
        {
            AccLog.Print($"Setting screen {screen}");
            if (screen != s_curScreen)
            {
                HearthstoneAccess.ModLog.Info("classic screen: " + (screen?.GetType().Name ?? "none"));
            }
            var prevScreen = s_curScreen;
            s_curScreen = screen;

            if (s_curScreen != prevScreen && s_curUIs.Count == 0 && DialogManager.Get().GetNumQueuedDialogs() == 0)
            {
                NotifyScreenFocused();
            }
        }

        private static void NotifyScreenFocused()
        {
            try
            {
                s_curScreen.OnGainedFocus();
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        internal static void TransitioningScreens()
        {
            AccLog.Print($"Transitioning screens");
            s_curScreen = null;
        }

        internal static void SetNotification(PegUIElement dismissButton)
        {
            if (s_curNotificationDismissButton != null)
            {
                // Remove any pending listeners
                s_curNotificationDismissButton.RemoveEventListener(UIEventType.RELEASE, OnNotificationDismissButtonReleased);
            }

            s_curNotificationDismissButton = dismissButton;

            s_curNotificationDismissButton.AddEventListener(UIEventType.RELEASE, OnNotificationDismissButtonReleased);
        }

        private static void OnNotificationDismissButtonReleased(UIEvent uiEvent)
        {
            s_curNotificationDismissButton = null;
        }

        public static void ShowUI(AccessibleUI ui)
        {
            try
            {
                AccLog.Print($"ShowUI({ui})");
                HearthstoneAccess.ModLog.Info("classic popup shown: " + ui?.GetType().Name);

                if (GetFocusedUI() != ui)
                {
                    s_curUIs.Add(ui);
                    s_transitioningUIs = false;
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        public static void HideUI(AccessibleUI ui)
        {
            if (ui == null)
            {
                return;
            }

            try
            {
				AccLog.Print($"HideUI({ui})");

				var curUI = GetFocusedUI();
                var numRemovedUIs = s_curUIs.RemoveAll(obj => obj == ui);

                if (numRemovedUIs > 0)
                {
                    OnUIPopped(ui, curUI);
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        private static void OnUIPopped(AccessibleUI ui, AccessibleUI focusedUIWhenPopped)
        {
            var curUI = GetFocusedUI();

            if (curUI == null)
            {
                if (s_curScreen != null)
                {
                    if (focusedUIWhenPopped != ui || DialogManager.Get().GetNumQueuedDialogs() > 0 || s_transitioningUIs)
					{
                        return;
					}

                    NotifyScreenFocused();
                }
            }
            // Rewrite (7 December 2026): the popup that had the keys closed and another is underneath; it reads itself
            // again if it can (AccessibleRefocusableUI), with the same conditions as a screen above
            else if (curUI is AccessibleRefocusableUI popup && focusedUIWhenPopped == ui && !s_transitioningUIs
                && (DialogManager.Get()?.GetNumQueuedDialogs() ?? 0) == 0)
            {
                popup.OnGainedFocus();
            }
        }

        private static AccessibleUI GetFocusedUI()
        {
            if (s_curUIs.Count == 0)
            {
                return null;
            }

            return s_curUIs[s_curUIs.Count - 1];
        }

        internal static void OutputAndWait(string text, Action onStart, Action onEnd)
        {
                if(HearthstoneApplication.Get().HasFocus()||HsaOptions.GetBool("ACCESSIBILITY_BACKGROUND_SPEECH", false))             GetSpeechMgr().OutputTextAndWait(text, onStart, onEnd);
                else {
                    if(onStart!=null) onStart();
                    if(onEnd!=null) onEnd();
                }
        }

        public static void OutputNotification(string text, bool interrupt=false)
        {
            Output(text, interrupt);
        }

        private static float s_keepSpeechUntil;

        // Rewrite safety net: a bug that throws on every key press used to leave the screen stuck until you left it
        // (a Battlegrounds placement threw 116 times in a row). Three failures within 10 seconds cancel what you were
        // doing in a match (as Escape does), or say the screen had a problem.
        private static int s_keyErrors;
        private static float s_firstKeyErrorAt;

        private static void NoteKeyHandlingFailed()
        {
            float now = Time.realtimeSinceStartup;
            if (s_keyErrors == 0 || now - s_firstKeyErrorAt > 10f)
            {
                s_keyErrors = 0;
                s_firstKeyErrorAt = now;
            }
            if (++s_keyErrors < 3)
            {
                return;
            }
            s_keyErrors = 0;
            try
            {
                var ui = GetFocusedUI();
                if (ui == null && s_curScreen is AccessibleGameplay gameplay)
                {
                    AccLog.PrintError("repeated errors in the match: cancelling the current action");
                    gameplay.RecoverAfterErrors();
                    Output(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_PROBLEM_CANCELLED", "Hearthstone Access had a problem, so it cancelled what you were doing"), true);
                }
                else if (ui != null && !(ui is AccessibleDialog) && SilentPopupWatch.GamePopupUp())
                {
                    // A popup reader that fails key after key while the game shows a popup (2 December 2026): it steps
                    // aside, and the general popup reader reads the popup from what it shows (SilentPopupWatch). Not for
                    // the mod's big screens (shop, journal, options), which the general reader couldn't stand in for.
                    // Dialog readers hand themselves over on their own (AccessibleDialog).
                    AccLog.PrintError("repeated errors on " + ui.GetType().Name + ": its reader steps aside for the general popup reader");
                    HideUI(ui);
                    SilentPopupWatch.ReadSoon();
                    Output(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_PROBLEM_POPUP", "Hearthstone Access had a problem reading this popup, so it stopped reading it"), true);
                }
                else
                {
                    AccLog.PrintError("repeated errors on " + (ui?.GetType().Name ?? s_curScreen?.GetType().Name ?? "no screen"));
                    Output(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_PROBLEM_SCREEN", "Hearthstone Access had a problem with this screen. If it's stuck, go back and open it again"), true);
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        // Rewrite fix (27 November 2026): with the system voice any key press stops the speech (as build 54 did with
        // SAPI). After a ranked game, "You've earned 1 star" sounds finished, so Enter cut off the rank and star count
        // that follow it. Messages said just before this keep going through the next key press (within 10 seconds).
        internal static void KeepSpeechThroughNextKey()
        {
            s_keepSpeechUntil = Time.realtimeSinceStartup + 10f;
            HearthstoneAccess.Platform.MacSpeech.KeepThroughNextKey();
        }

        public static void Output(AccessibleComponent speaker, string text, bool interrupt=false)
        {
            try
            {
                var curUI = GetFocusedUI();

                if (speaker == null)
                {
                    // Something we haven't made accessible yet so read anyways in case it helps
                    // Note: this is also useful for tests in some places where a UI doesn't necessarily exist
                    Output(text, interrupt);
                }
                else if (curUI != null && speaker == curUI)
                {
                    Output(text, interrupt);
                }
                else if (curUI == null)
                {
                    if (s_curScreen != null && s_curScreen == speaker)
                    {
                        Output(text, interrupt);
                    }
                }
                // Ignore text from non-focused screens
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        private static void Output(string text, bool interrupt=false)
        {
            try
            {
                HearthstoneAccess.Beside.Heard(text);
                if(HearthstoneApplication.Get().HasFocus()||HsaOptions.GetBool("ACCESSIBILITY_BACKGROUND_SPEECH", false)) {
                if (interrupt)
                {
                    GetSpeechMgr().OutputTextImmediately(text);
                }
                else
                {
                    Output(text);
                }
            }
                else
                {
                    NoteMissed(text, interrupt);
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        private static void Output(string text)
        {
            GetSpeechMgr().OutputText(text);
        }

        // Rewrite safety net (testers, 12 December 2026: "it says it can't read the screen if you stay on a menu too
        // long"). After 30 minutes without a key the game disconnects you and shows its reconnect dialog; when
        // Hearthstone wasn't the front window, what the mod said about it was thrown away, so you came back to a
        // dialog nobody had read. What the mod would have said while Hearthstone was in the background is now said
        // when you come back to it: the newest lines only, from the last time something cut in.
        private static readonly List<string> s_missed = new List<string>();
        private static bool s_hadFocus = true;

        private static void NoteMissed(string text, bool interrupt)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            if (interrupt)
            {
                s_missed.Clear();
            }
            s_missed.Add(text);
            if (s_missed.Count > 6)
            {
                s_missed.RemoveAt(0);
            }
        }

        internal static void SayMissedOnReturn()
        {
            bool focus = HearthstoneApplication.Get().HasFocus();
            if (focus && !s_hadFocus && s_missed.Count > 0)
            {
                AccessibilityUtils.LogDebug($"back in Hearthstone: saying the {s_missed.Count} lines missed while it was in the background");
                for (int i = 0; i < s_missed.Count; i++)
                {
                    if (i == 0) GetSpeechMgr().OutputTextImmediately(s_missed[i]);
                    else GetSpeechMgr().OutputText(s_missed[i]);
                }
            }
            if (focus)
            {
                s_missed.Clear();
            }
            s_hadFocus = focus;
        }

        // Timing: frames that took long right around a key press (the delay between a key and its speech)
        private static float s_lastKeyTime = -10f;
        private static float s_lastFreezeLog = -10f;

        private static void LogSlowFrames()
        {
            float now = Time.realtimeSinceStartup;
            if (Input.anyKeyDown)
            {
                s_lastKeyTime = now;
            }
            float frame = Time.unscaledDeltaTime;
            if (frame > 0.08f && now - s_lastKeyTime < 1.5f)
            {
                AccessibilityUtils.LogDebug($"[timing] a frame took {Mathf.RoundToInt(frame * 1000)} ms, {Mathf.RoundToInt((now - s_lastKeyTime) * 1000)} ms after a key ({Mathf.RoundToInt(1f / Mathf.Max(Time.smoothDeltaTime, 0.001f))} frames per second lately)");
            }
            // In a match, a freeze of a quarter of a second or more with no key near it is logged too, with what the game
            // was doing (player, 12 December 2026: "the game lags when ending turn"), at most once a second
            else if (frame >= 0.25f && now - s_lastFreezeLog > 1f && SceneMgr.Get()?.GetMode() == SceneMgr.Mode.GAMEPLAY)
            {
                s_lastFreezeLog = now;
                var state = GameState.Get();
                string doing = state == null ? "no game" : $"step {state.GetGameEntity()?.GetTag<TAG_STEP>(GAME_TAG.STEP)}, {(state.IsFriendlySidePlayerTurn() ? "your turn" : "not your turn")}, {(state.IsBusy() ? "busy" : "not busy")}";
                AccessibilityUtils.LogDebug($"[timing] the game froze for {Mathf.RoundToInt(frame * 1000)} ms ({doing})");
            }
        }

        public static void HandleKeyboardInput()
        {
            try
            {
                LogSlowFrames();
            }
            catch (Exception)
            {
            }
            if (HandleTextBoxFrame())
            {
                return;
            }
            if (IsTextInputAllowed())
            {
                var input = UniversalInputManager.Get();
                // Safety net: a text box that closed without giving the keys back would leave the mod deaf
                if (input != null && !input.IsTextInputActive())
                {
                    if (++s_framesWithoutTextBox > 60)
                    {
                        AccessibilityUtils.LogDebug("AccessibilityMgr: keys were left with a text box that closed; taking them back");
                        s_framesWithoutTextBox = 0;
                        DisallowTextInput();
                    }
                }
                else
                {
                    s_framesWithoutTextBox = 0;
                }
                return;
            }
            s_framesWithoutTextBox = 0;

            try
            {
                if (Input.anyKeyDown && Time.realtimeSinceStartup < s_keepSpeechUntil)
                {
                    // Rewrite fix: the first key after KeepSpeechThroughNextKey doesn't cut the speech off
                    s_keepSpeechUntil = 0f;
                }
                else if (Input.anyKeyDown)
                {
                    InterruptHelpSpeeches();

                    if (ScreenReader.IsUsingSAPI())
                    {
                        InterruptTexts();

                        ScreenReader.Interrupt();
                    }
                }

                HandleGlobalInput();

                var curUI = GetFocusedUI();

                if (AccessibleKey.HELP.IsPressed())
                {
                    if (s_helpOverride != null)
                    {
                        Output(s_helpOverride);
                    }
                    else if (s_forcedKey != null)
                    {
                        Output(LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_CONTINUE, s_forcedKey));
                    }
                    else if (s_curNotificationDismissButton != null)
                    {
                        Output(AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
                    }
                    else if (curUI != null)
                    {
                        Output(curUI.GetAccessibleHelp());
                    }
                    else if (s_curScreen != null)
                    {
                        Output(s_curScreen.GetHelp());
                    }
                    else
                    {
                        Output(LocalizedText.GLOBAL_LOADING);
                        Output(LocalizedText.GLOBAL_PLEASE_WAIT);
                    }

                    return;
                }

                if (s_forcedKey != null)
                {
                    if (s_forcedKey.IsPressed())
                    {
                        s_forcedKey = null;
                        s_forcedAction();
                    }
                }
                else if (s_curNotificationDismissButton != null)
                {
                    if (AccessibleKey.CONFIRM.IsPressed())
                    {
                        s_curNotificationDismissButton.TriggerRelease();
                    }
                }
                else if (curUI is AccessibleDialog dialogUI)
                {
                    dialogUI.HandleInputSafely();
                }
                else if (curUI != null)
                {
                    curUI.HandleAccessibleInput();
                }
                else if (s_curScreen != null)
                {
                    s_curScreen.HandleInput();
                }
                if (Input.anyKeyDown)
                {
                    s_keyErrors = 0; // a key went through fine
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
                NoteKeyHandlingFailed();
            }
        }

        // A key that comes before everything else (s_forcedKey), and what it does; Clear only takes away the same action
        internal static void SetForcedKey(AccessibleKey key, Action action)
        {
            s_forcedKey = key;
            s_forcedAction = action;
        }

        internal static void ClearForcedKey(Action action)
        {
            if (s_forcedAction == action)
            {
                s_forcedKey = null;
                s_forcedAction = null;
            }
        }

        internal static void AllowTextInput()
        {
            s_textInputAllowed = true;
        }

        internal static void DisallowTextInput()
        {
            s_textInputAllowed = false;
        }

        internal static bool IsTextInputAllowed()
        {
            return s_textInputAllowed;
        }

        private static void InterruptHelpSpeeches()
        {
            GetSpeechMgr().InterruptNarrations();
        }

        private static void InterruptTextSpeeches()
        {
            GetSpeechMgr().InterruptNarrations();
        }

        // Rewrite: runs every frame, also while a game text box has focus (ClassicMenus.OnUpdateInput, where the game
        // keeps the keys and HandleKeyboardInput doesn't run): speaks the text box, reads keys macOS keeps from the game,
        // and lets F4 leave a text box for the social menu. True when F4 was handled.
        internal static bool HandleTextBoxFrame()
        {
            TextBoxEcho.Frame();
            NativeKeys.Frame();
            if (!InputCollection.GetKeyDown(KeyCode.F4))
            {
                return false;
            }
            var input = UniversalInputManager.Get();
            bool boxActive = input?.IsTextInputActive() ?? false;
            // Logged so a press that opens nothing still shows up in the log
            HearthstoneAccess.ModLog.Info($"F4 down (text box has the keys: {IsTextInputAllowed()}, game text box active: {boxActive})");
            if (!(IsTextInputAllowed() || boxActive) || BnetBarFriendButton.Get() == null || (input?.IsTextInputPassword() ?? false))
            {
                return false;
            }
            // F4 still opens or closes the social menu while a text box has the keys (it leaves the text box, as
            // clicking the social button does)
            if (boxActive)
            {
                input.CancelTextInput(null, true);
            }
            DisallowTextInput();
            HandleGlobalInput();
            return true;
        }

        private static void HandleGlobalInput()
        {
            BnetBar bnetBar = BnetBar.Get();
            BnetBarFriendButton bnetBarFriendButton = BnetBarFriendButton.Get();

            if (MacAddOns.Any("HandleGlobalInput", a => a.HandleGlobalInput()))
            {
                // An add-on used it (Escape in its window, say)
            }
            else if (AccessibleModOptions.IsOpen && AccessibleKey.OPEN_GAME_MENU.IsPressed())
            {
                // Escape in the mod options goes back, like Backspace, instead of closing the game menu under it
                AccessibleModOptions.Get().GoBack();
            }
            else if (!AccessibleModOptions.IsOpen && InputCollection.GetKeyDown(KeyCode.F3) && !HearthstoneAccessConstants.DEV_MODE)
            {
                // F3: the mod options from anywhere
                AccessibleModOptions.Open(null);
            }
            else if (bnetBar != null && AccessibleKey.OPEN_GAME_MENU.IsPressed())
            {
                if (ChatMgr.Get().IsFriendListShowing())
                {
                    bnetBar.HideFriendList();
                }
                else if (IsSomeOptionsMenuShown())
                {
                    bnetBar.HandleEscapeKey();
                }
                else
				{
					bnetBar.ToggleGameMenu();
				}
			}
            else if (bnetBarFriendButton != null && AccessibleKey.OPEN_SOCIAL_MENU.IsPressed() && !IsSomeOptionsMenuShown())
            {
                // Rewrite addition: the game turns its social button off at times (while finding an opponent, say);
                // build 54 was silent then
                if (!bnetBarFriendButton.IsEnabled() && !(ChatMgr.Get()?.IsFriendListShowing() ?? false))
                {
                    HearthstoneAccess.ModLog.Info("social menu: the game's button is turned off");
                    Output(null, Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_SOCIAL_MENU_UNAVAILABLE", "The social menu isn't available right now."));
                }
                else
                {
                    bnetBarFriendButton.TriggerRelease();
                }
            }
            else if (AccessibleKey.INCREASE_GAME_SPEED.IsPressed())
            {
                GetSpeechMgr().IncreaseSpeechRate();
            }
            else if (AccessibleKey.DECREASE_GAME_SPEED.IsPressed())
            {
                GetSpeechMgr().DecreaseSpeechRate();
            }
        }

        private static bool IsSomeOptionsMenuShown()
        {
            if (BnetBar.Get()?.IsGameMenuShown() ?? false)
            {
                return true;
            }
            else if (OptionsMenu.Get()?.IsShown() ?? false)
            {
                return true;
            }
            else if (MiscellaneousMenu.Get()?.IsShown() ?? false)
            {
                return true;
            }
            else if (SoundOptionsMenu.Get()?.IsShown() ?? false)
            {
                return true;
            }

            return false;
        }

        public static void WaitForForcedKey(AccessibleKey key, Action action)
        {
            s_forcedKey = key;
            s_forcedAction = action;
        }

        public static void BlockAllInput(bool blockGlobalInput=false, bool blockHelpSpeech=false)
        {
            foreach (var key in AccessibleKey.GetAllKeys())
            {
                key.Enable();
            }

            foreach (var key in AccessibleKey.GetAllKeys(blockGlobalInput))
            {
                key.Disable();
            }

            if (!blockGlobalInput && blockHelpSpeech)
            {
                AccessibleKey.HELP.Disable();
            }
        }

        public static void UnblockAllInput()
        {
            m_isInWhitelistMode = false;

            foreach (var key in AccessibleKey.GetAllKeys())
            {
                key.Enable();
            }

            s_helpOverride = null;
        }

        public static void OverrideHelpSpeech(string helpSpeech)
        {
            s_helpOverride = helpSpeech;
            AccessibleKey.HELP.Enable();
        }

        public static void BlockHelpSpeech()
        {
            AccessibleKey.HELP.Disable();
        }

        public static void ResetHelpSpeech()
        {
            s_helpOverride = null;
            AccessibleKey.HELP.Enable();
        }

        private static bool m_isInWhitelistMode;

        public static void WhitelistKeys(HSASpeech helpSpeech, params AccessibleKey[] keys)
        {
            if (keys == null || keys.Length == 0)
            {
                return;
            }

            foreach (var key in keys)
            {
                key.Enable();
            }

            OverrideHelpSpeech(helpSpeech.GetLocalizedText());
            m_isInWhitelistMode = true;
        }

        public static void BlacklistKeys(params AccessibleKey[] keys)
        {
            if (!m_isInWhitelistMode)
            {
                // e.g. it's useful to be able to disable end turn on Tutorial01, but we don't always want to block input after that
                return;
            }

            if (keys == null || keys.Length == 0)
            {
                return;
            }

            foreach (var key in keys)
            {
                key.Disable();
            }

            s_helpOverride = null;
            AccessibleKey.HELP.Disable();
        }

        private static GameObject InitSoundGameObject()
        {
            var ret = new GameObject();

            ret.AddComponent<AudioSource>();
            ret.AddComponent<AccessibleSpeechMgr>();
            // Build 54's sound cues (Battlegrounds pair/triple hover sounds, duos pings), from Accessibility/Sounds
            ret.AddComponent<HSASoundMgr>();

            return ret;
        }

        public static IEnumerator Narrate(HSASpeech speech)
        {
            // The tutorial's recorded narration (HSASoundMgr) isn't ported yet
            yield break;
        }

        public static void NarrateAndWait(HSASpeech speech, Action onFinish=null)
        {
            try
            {
                NarrateSpeeches(false, onFinish, speech);
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        private static void NarrateSpeeches(bool interruptable, Action onFinish=null, params HSASpeech[] speeches)
        {
            try
            {
                if (speeches == null || speeches.Length == 0)
                {
                    return;
                }

                GetSpeechMgr().Narrate(interruptable, onFinish, speeches);
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        private static AccessibleSpeechMgr GetSpeechMgr()
        {
            return s_soundGameObject != null ? s_soundGameObject.GetComponent<AccessibleSpeechMgr>() : null;
        }

        internal static int GetCPS()
        {
            return GetSpeechMgr()?.GetCPS() ?? 15;
        }

        public static void InterruptTexts()
        {
            try
            {
                GetSpeechMgr().InterruptTexts();
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        public static bool IsAccessibilityEnabled()
        {
            return s_enabled;
        }

        internal static void ToggleEnabled()
        {
            s_enabled = !s_enabled;

            if (s_enabled)
            {
                Output(LocalizationUtils.Get(LocalizationKey.GLOBAL_ACCESSIBILITY_ON));
            }
            else
            {
                Output(LocalizationUtils.Get(LocalizationKey.GLOBAL_ACCESSIBILITY_OFF));
            }
        }

        internal static void SetEnabled() // Enable with no announcement
        {
            s_enabled = true;
        }

        internal static void SetDisabled() // Disable with no announcement
        {
            s_enabled = false;
        }

        internal static bool IsCurrentlyFocused(AccessibleComponent component)
        {
            var curUI = GetFocusedUI();

            if (curUI != null && curUI == component)
            {
                return true;
            }
            else if (curUI == null)
            {
                return s_curScreen == component;
            }

            return false;
        }

		internal static void TransitioningUIs()
		{
            AccessibilityUtils.LogDebug("Transitioning UIs");
            s_transitioningUIs = true;
		}
	}
}
