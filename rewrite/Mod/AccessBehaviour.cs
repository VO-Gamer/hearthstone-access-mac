using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;
using HearthstoneAccess.Game;
using HearthstoneAccess.Platform;
using HearthstoneAccess.Screens;
using UnityEngine;

namespace HearthstoneAccess
{
    // The per-frame driver: speech pump, key routing, and choosing the active screen from game state.
    // Global keys: F1 help, F2 self-test, F5 reads what's on the screen (Screens/ScreenReview), Shift+F9..F12 speech
    // settings (MacSpeech, as in the old mod).
    internal sealed class AccessBehaviour : MonoBehaviour
    {
        private readonly List<KeyPress> m_keys = new List<KeyPress>();
        private readonly Speech m_speech = Speech.Instance;
        private MatchScreen m_match;
        private PlayScreen m_play;
        private DialogScreen m_dialogScreen;
        private ScreenReview m_review;
        private Func<bool> m_silentKeysApply;
        private IScreen m_active;
        private string m_lastScene;
        private bool m_dialog;
        private bool m_greeted;
        private float m_nextScreenCheck;

        private void Awake()
        {
            try
            {
                MacSpeech.Load();
            }
            catch (Exception e)
            {
                ModLog.Error("speech load failed: " + e);
            }
            m_match = new MatchScreen(m_speech);
            m_play = new PlayScreen(m_speech);
            m_dialogScreen = new DialogScreen(m_speech);
            m_review = new ScreenReview(m_speech, gameObject.scene);
            m_silentKeysApply = SilentKeysApply;
            // Each step on its own: one that fails (logged) doesn't stop the ones after it
            Step("self-test", SelfTest.LogAll);
            Step("hook handlers", () => Hooks.RegisterAll(m_speech));
            Step("hooks", Hooks.Connect);
            Step("classic code", StartClassic);
            Step("personal add-on", () => PersonalAddOn.Load(gameObject));
        }

        private static void Step(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                ModLog.Error("start: " + what + " failed: " + e);
            }
        }

        // Build 54's code runs even when a game update has removed some of the names it uses (2 December 2026: before,
        // one missing name turned all of its menus, or its whole match code, off for the much simpler fallback
        // screens). A missing name now costs only what uses it: reading it gives nothing, and it's logged and said.
        private void StartClassic()
        {
            if (!SelfTest.FeatureOk("classic", out var missingNames))
            {
                ModLog.Error("classic: game names missing (what uses them won't work): " + missingNames);
                GameCheck.NoteMissingBindings();
            }
            if (!ClassicHooks.AllInstalled(out var missingClassic))
            {
                ModLog.Info("classic match code not available (hooks missing: " + missingClassic + "); the rewrite's own match screen is used");
                GameCheck.NoteMissingBindings();
                return;
            }
            ClassicHooks.Initialize(gameObject);
            Step("add-on hooks", ClassicAddOns.Register);
            if (!SelfTest.FeatureOk("menus", out var missingMenuNames))
            {
                ModLog.Error("build 54's menus: game names missing (what uses them won't work): " + missingMenuNames);
                GameCheck.NoteMissingBindings();
            }
            if (ClassicMenus.AllInstalled(out var missingMenus))
            {
                ClassicMenus.Initialize();
            }
            else
            {
                ModLog.Info("build 54's menus not available (hooks missing: " + missingMenus + "); the rewrite's deck list is used");
                GameCheck.NoteMissingBindings();
            }
        }

        private void Update()
        {
            try
            {
                MacSpeech.Update();
            }
            catch (Exception e)
            {
                LogLimited("speech update", e);
            }
            try
            {
                Frame();
            }
            catch (Exception e)
            {
                LogLimited("frame", e);
            }
            ModLog.Tick();
        }

        private void OnApplicationQuit()
        {
            try
            {
                Fallbacks.LogSummary();
                ShadowNarration.Flush();
                Beside.LogSummary();
                MacSpeech.Unload();
            }
            catch (Exception)
            {
                // Quitting
            }
            ModLog.Tick(true);
        }

        // Every failure is logged (ModLog counts repeats of the same one)
        private void LogLimited(string what, Exception e)
        {
            ModLog.Error(what + " failed: " + e);
        }

        // Each part of the frame on its own (2 December 2026): one part failing, say the screen choice after a game
        // update, used to skip everything after it in the frame, keys included, so the whole mod went silent
        private void Frame()
        {
            float now = Time.realtimeSinceStartup;
            try
            {
                // First: the names to leave out of the log, and whether a text box is being typed in
                LogPrivacy.Frame(now);
            }
            catch (Exception e)
            {
                LogLimited("log privacy", e);
            }
            try
            {
                Greeting(now);
            }
            catch (Exception e)
            {
                LogLimited("greeting", e);
            }

            if (now >= m_nextScreenCheck)
            {
                m_nextScreenCheck = now + 0.25f;
                try
                {
                    ChooseScreen();
                }
                catch (Exception e)
                {
                    LogLimited("choosing the screen", e);
                }
            }
            if (m_active != null)
            {
                try
                {
                    m_active.Tick(now);
                }
                catch (Exception e)
                {
                    LogLimited(m_active.Name + " screen tick", e);
                }
            }
            RouteAfterReviewCloses();
            // The old mod's match code reads its own keys (AccessibleKey) every frame, unless a dialog has the focus
            // (the old mod also put dialogs above the match)
            UpdateKeyRouting();
            if (m_active == null)
            {
                try
                {
                    ClassicHooks.Frame();
                }
                catch (Exception e)
                {
                    LogLimited("classic frame", e);
                }
            }

            UnityKeys.Collect(m_keys);
            try
            {
                var warning = SilentKeys.Frame(m_silentKeysApply);
                if (warning != null)
                {
                    Unanswered(warning);
                }
            }
            catch (Exception e)
            {
                LogLimited("silent keys", e);
            }
            if (m_keys.Count == 0)
            {
                return;
            }
            if (GameBinding.IsTextInputActive())
            {
                return; // typing in a game text field: keys belong to it
            }
            foreach (var key in m_keys)
            {
                ModLog.Debug("key " + key);
                try
                {
                    SilentKeys.Pressed(key);
                    if (HandleGlobal(key))
                    {
                        continue;
                    }
                    if (m_active != null)
                    {
                        m_active.Handle(key);
                        RouteAfterReviewCloses();
                    }
                }
                catch (Exception e)
                {
                    LogLimited("key " + key, e);
                }
            }
        }

        private void RouteAfterReviewCloses()
        {
            // F5 review can close during Tick (screen transition) or Handle (activation or Back).
            if (m_active == m_review && !m_review.IsOpen)
            {
                try
                {
                    ChooseScreen();
                }
                catch (Exception e)
                {
                    LogLimited("choosing the screen", e);
                }
            }
        }

        private void UpdateKeyRouting()
        {
            ClassicHooks.KeysToClassic = ClassicKeys;
            ClassicHooks.SwallowGameKeys = m_active == m_review
                || (m_active == m_dialogScreen && m_dialogScreen.ReadingPopup);
        }

        // Keys got no answer (SilentKeys; 6 December 2026, player request). What was on the screen goes in the log, so a
        // bug report shows which screen it was and why nothing read it: the scene, which reader had the keys, the game's
        // dialog and popup, and then everything on the screen (the F5 list's own log lines, without opening it). The
        // player hears the warning as before; the F5 list opens only with F5 (the player's decision, 6 December 2026).
        private void Unanswered(string warning)
        {
            m_speech.Say(warning, false);
            try
            {
                var dialog = GameBinding.CurrentDialog()?.Key;
                var popup = Accessibility.SilentPopupWatch.TopPopup(out _);
                ModLog.Info("silent keys: scene " + GameBinding.SceneName() + ", screen " + (m_active?.Name ?? "build 54's")
                    + " (build 54: " + Accessibility.AccessibilityMgr.FocusDescription() + "), dialog " + (dialog?.GetType().Name ?? "none")
                    + ", popup on top " + (popup != null ? popup.name : "none"));
            }
            catch (Exception e)
            {
                LogLimited("silent keys snapshot", e);
            }
            try
            {
                m_review.LogScreen();
            }
            catch (Exception e)
            {
                LogLimited("logging the screen", e);
            }
        }

        // Whether keys that get no answer are worth a word (SilentKeys): outside a match, not loading or typing, not
        // finding an opponent (nothing there answers keys; 7 December 2026, a wrong warning in the player's log), with the
        // mod switched on and the F5 list closed
        private bool SilentKeysApply()
        {
            try
            {
                return !m_review.IsOpen && GameBinding.CurrentScene() != GameBinding.Scene.Gameplay && !GameBinding.IsTransitioning()
                    && !GameBinding.IsTextInputActive() && !Accessibility.ClassicGame.FindingGame()
                    && Accessibility.AccessibilityMgr.IsAccessibilityEnabled();
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void Greeting(float now)
        {
            if (!m_greeted && now > 2f)
            {
                m_greeted = true;
                m_speech.Say(Text.Get("ACCESSIBILITY_REWRITE_LOADED", "Hearthstone Access {0} loaded", Entry.Version), false);
                var mismatch = GameCheck.Check(atStart: true);
                if (mismatch != null)
                {
                    m_speech.Say(mismatch, false);
                }
            }
            else if (m_greeted)
            {
                var mismatch = GameCheck.Check(atStart: false);
                if (mismatch != null)
                {
                    m_speech.Say(mismatch, false);
                }
            }
        }

        // Build 54's code has the keys: in a match, and everywhere once its menus run (unless a rewrite screen is up)
        private bool ClassicKeys => m_active == null && (ClassicHooks.Active || ClassicMenus.Ready);

        private bool HandleGlobal(KeyPress key)
        {
            if (key.Is("F5"))
            {
                // Everything on the screen, read from the screen itself (in build 54's screens too: F5 isn't one of its keys)
                m_review.Toggle();
                ChooseScreen();
                return true;
            }
            if (ClassicKeys && !key.Is("F2"))
            {
                return true; // build 54's code handles every other key itself (F1 included)
            }
            if (key.Is("F1"))
            {
                m_speech.Say(Help(), true);
                return true;
            }
            if (key.Is("F2"))
            {
                m_speech.Say(SelfTest.Verdict(), true);
                return true;
            }
            if (key.Code == "F9" || key.Code == "F10" || key.Code == "F11" || key.Code == "F12")
            {
                return key.Shift; // MacSpeech handles the Shift ones itself
            }
            return false;
        }

        private string Help()
        {
            if (m_active != null)
            {
                return m_active.Help() + ". " + Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_HELP", "F2 runs the self-test. F5 reads what's on the screen");
            }
            // No build 54 in the public release to point to
            return Text.Get("ACCESSIBILITY_REWRITE_UNSUPPORTED", "Hearthstone Access can't read this screen yet ({0})", GameBinding.SceneName())
                + ". " + Text.Get("ACCESSIBILITY_REWRITE_UNSUPPORTED_F5", "F5 reads what's on it");
        }

        private void ChooseScreen()
        {
            var scene = GameBinding.CurrentScene();
            var sceneName = GameBinding.SceneName();
            if (sceneName != m_lastScene)
            {
                ModLog.Info($"scene {m_lastScene ?? "none"} -> {sceneName}");
                m_lastScene = sceneName;
            }

            // The rewrite's own dialog reader, for the dialogs build 54's code doesn't read (all of them without its menus)
            bool dialog = SelfTest.FeatureOk("dialogs", out _) && m_dialogScreen.Wanted()
                && !(ClassicMenus.Ready && Accessibility.AccessibleDialog.IsPorted(GameBinding.CurrentDialog()?.Key as DialogBase));
            if (dialog != m_dialog)
            {
                m_dialog = dialog;
                ModLog.Info("dialog showing: " + dialog);
            }

            IScreen wanted = null;
            if (scene != GameBinding.Scene.Gameplay && ClassicHooks.Active)
            {
                ClassicHooks.Leave();
            }
            if ((ClassicHooks.Active || ClassicHooks.HasScreen) && !dialog)
            {
                wanted = null; // build 54's code has the screen
            }
            else if (dialog)
            {
                wanted = m_dialogScreen;
            }
            else if (scene == GameBinding.Scene.Gameplay && GameBinding.InMatch())
            {
                if (SelfTest.FeatureOk("match", out var missing))
                {
                    wanted = m_match;
                }
                else if (m_active != m_match && m_lastMissing != missing)
                {
                    m_lastMissing = missing;
                    m_speech.Say(Text.Get("ACCESSIBILITY_REWRITE_MATCH_UNAVAILABLE", "Match support is unavailable in this game version. Missing: {0}", missing), false);
                }
            }
            else if ((scene == GameBinding.Scene.Hub || scene == GameBinding.Scene.DeckPicker) && !GameBinding.IsTransitioning() && !ClassicMenus.Ready)
            {
                wanted = SelfTest.FeatureOk("play", out _) ? m_play : null;
            }

            // The F5 list is above everything while it's open (it closes by itself when the screen changes)
            if (m_review.IsOpen)
            {
                wanted = m_review;
            }

            if (wanted != m_active)
            {
                ModLog.Info($"screen {m_active?.Name ?? "none"} -> {wanted?.Name ?? "none"}");
                if (wanted == m_match)
                {
                    Fallbacks.Used("rewrite match screen", "match", "build 54's match code isn't running");
                }
                else if (wanted == m_play)
                {
                    Fallbacks.Used("rewrite play screen", sceneName, "build 54's menus aren't running");
                }
                m_active?.Leave();
                m_active = wanted;
                UpdateKeyRouting();
                m_active?.Enter();
            }
        }

        private string m_lastMissing;
    }
}
