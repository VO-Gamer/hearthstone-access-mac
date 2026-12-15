using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;
using HearthstoneAccess.Game;
using UnityEngine;

namespace HearthstoneAccess.Screens
{
    // F5 (2 December 2026, player request): what's on the screen right now, read from the screen itself
    // (Game/PopupContent): its texts, cards and buttons, top to bottom and left to right, whether or not Hearthstone
    // Access has a reader for that screen. When a dialog or popup is up, just that. Up and Down move; Enter presses a
    // button (or a card picked by clicking it) and closes the list, so what the game does next is read as usual (F5 again
    // reads the screen again); F5, Backspace or Escape close it. It closes by itself when the screen changes under it.
    // When keys get no answer, what's on the screen goes in the log the same way, but the list doesn't open: only F5
    // opens it (LogScreen; the player's decision, 6 December 2026).
    internal sealed class ScreenReview : IScreen
    {
        private readonly ISpeech m_speech;
        private readonly Navigator m_nav;
        private readonly UnityEngine.SceneManagement.Scene m_keptScene;
        private List<PopupContent.Item> m_items = new List<PopupContent.Item>();
        private bool m_open;
        private bool m_popup;            // reading a dialog or popup (m_root), not the whole screen
        private GameObject m_root;
        private Camera m_camera;         // the popup's camera (null: each thing's own)
        private string m_scene;
        private bool m_hinted;

        // keptScene: the scene of the objects kept between scenes (the mod's own object is one of them)
        internal ScreenReview(ISpeech speech, UnityEngine.SceneManagement.Scene keptScene)
        {
            m_speech = speech;
            m_keptScene = keptScene;
            m_nav = new Navigator(speech, BuildGroups) { Mode = Navigator.Layout.Menu };
        }

        public string Name => "screen review";

        internal bool IsOpen => m_open;

        // F5: opens the list (the driver then gives it the keys), or closes it
        internal void Toggle()
        {
            if (m_open)
            {
                m_open = false;
                m_speech.Say(Text.Get("ACCESSIBILITY_REWRITE_REVIEW_CLOSED", "Closed"), true);
                return;
            }
            if (!Open())
            {
                m_speech.Say(Text.Get("ACCESSIBILITY_REWRITE_REVIEW_EMPTY", "Nothing to read on the screen"), true);
            }
        }

        // Keys got no answer (AccessBehaviour.Unanswered): what's on the screen goes in the log, the same lines as when
        // the list opens, without opening it
        internal void LogScreen()
        {
            if (!m_open)
            {
                Read(out _, out _);
            }
        }

        private bool Open()
        {
            var items = Read(out var root, out var camera);
            Fallbacks.Used("F5 screen review", (root != null ? "popup " + root.name : "whole screen") + " in " + GameBinding.SceneName(),
                items.Count + " things");
            if (items.Count == 0)
            {
                return false;
            }
            m_items = items;
            m_root = root;
            m_camera = camera;
            m_popup = root != null;
            m_scene = GameBinding.SceneName();
            m_open = true;
            return true;
        }

        // What's on the screen, or in the popup on top (root, with its camera), logged with what a click would reach
        private List<PopupContent.Item> Read(out GameObject root, out Camera camera)
        {
            root = Top(out camera);
            List<PopupContent.Item> items;
            try
            {
                items = root != null ? PopupContent.Collect(root, camera) : PopupContent.CollectScreen(m_keptScene);
            }
            catch (Exception e)
            {
                ModLog.Error("reading the screen failed: " + e);
                items = new List<PopupContent.Item>();
            }
            ModLog.Info($"screen review: {items.Count} things ({(root != null ? "popup " + root.name : "whole screen")}): {PopupContent.Signature(items)}");
            LogClicks(items, camera);
            return items;
        }

        // Which of the buttons a click would reach now (Game/HitTest), for the log only so far
        private static void LogClicks(List<PopupContent.Item> items, Camera camera)
        {
            try
            {
                ModLog.Info("screen review: " + HitTest.Summary(items, camera));
            }
            catch (Exception e)
            {
                ModLog.Info("screen review: couldn't check what a click would reach: " + e.Message);
            }
        }

        // What's on top: the game's dialog, else the newest popup on its popup stack, else nothing (the whole screen)
        private static GameObject Top(out Camera camera)
        {
            camera = null;
            try
            {
                var dialog = GameBinding.CurrentDialog();
                if (dialog?.Key is DialogBase target && !GameBinding.IsClosing(target) && dialog.Root != null && dialog.Root.activeInHierarchy)
                {
                    return dialog.Root;
                }
                var popup = Accessibility.SilentPopupWatch.TopPopup(out camera);
                if (popup != null)
                {
                    return popup;
                }
            }
            catch (Exception e)
            {
                ModLog.Debug("screen review: finding the popup on top failed: " + e.Message);
            }
            camera = null;
            return null;
        }

        public void Enter()
        {
            m_nav.Rebuild();
            m_nav.FocusGroup("review", speak: false);
            var parts = new List<string>
            {
                m_popup
                    ? Text.Get("ACCESSIBILITY_REWRITE_REVIEW_POPUP_COUNT", "{0} things in the popup", m_items.Count)
                    : Text.Get("ACCESSIBILITY_REWRITE_REVIEW_COUNT", "{0} things on the screen", m_items.Count)
            };
            if (!m_hinted)
            {
                m_hinted = true;
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_REVIEW_HINT", "Up and Down read them, Enter presses a button, F5 closes the list"));
            }
            var row = m_nav.Current;
            if (row != null)
            {
                parts.Add(Text.Get("ACCESSIBILITY_MENU_OPTION_FORMAT", "{0} {1} of {2}", row.Label, 1, m_nav.CurrentGroup.Rows.Count));
            }
            m_speech.Say(string.Join(". ", parts.ToArray()), true);
        }

        public void Leave()
        {
            m_open = false;
            m_root = null;
            m_camera = null;
            m_items = new List<PopupContent.Item>();
        }

        public void Tick(float now)
        {
            CheckStillOpen();
        }

        private bool CheckStillOpen()
        {
            if (!m_open)
            {
                return false;
            }
            // The screen changed under the list: it's out of date, so it closes and the game's own readers take over
            string changed;
            try
            {
                changed = GameBinding.SceneName() != m_scene ? "another scene"
                    : GameBinding.IsTransitioning() ? "loading"
                    : m_popup && (m_root == null || !m_root.activeInHierarchy) ? "the popup closed"
                    : Top(out _) != m_root ? "another popup"
                    : null;
            }
            catch (Exception)
            {
                changed = "couldn't check";
            }
            if (changed != null)
            {
                ModLog.Info("screen review: the screen changed (" + changed + "); closing");
                m_open = false;
            }
            return m_open;
        }

        private List<NavGroup> BuildGroups()
        {
            var g = new NavGroup { Id = "review", Name = "" };
            // Tagged by what they say (and which one of the same), like the popup reader's rows
            var counts = new Dictionary<string, int>();
            foreach (var item in m_items)
            {
                var it = item;
                var key = (int)it.Kind + ":" + it.Label;
                counts.TryGetValue(key, out var n);
                counts[key] = ++n;
                var label = it.Kind == PopupContent.Kind.Button
                    ? Text.Get("ACCESSIBILITY_REWRITE_REVIEW_BUTTON", "{0}, button", it.Label)
                    : it.Label;
                var row = new NavRow { Tag = "item:" + key + ":" + n, Label = label };
                if (it.Element != null)
                {
                    row.Commit = () => Press(it);
                }
                g.Rows.Add(row);
            }
            return new List<NavGroup> { g };
        }

        private void Press(PopupContent.Item item)
        {
            if (PopupContent.IsBuying(item))
            {
                m_speech.Say(Text.Get("ACCESSIBILITY_REWRITE_NO_BUYING", "Hearthstone Access doesn't press buttons that buy things from this list"), true);
                return;
            }
            try
            {
                // For the log, to learn whether the general readers can tell what's in front (Game/HitTest)
                var reach = HitTest.Check(item.Element, m_camera, out var hit);
                ModLog.Info("screen review: a click on " + item.Label + " would " + (reach == HitTest.Result.Clickable ? "reach it"
                    : reach == HitTest.Result.Covered ? "land on " + hit.name + " in front of it" : "reach nothing known"));
            }
            catch (Exception e)
            {
                ModLog.Info("screen review: couldn't check what a click would reach: " + e.Message);
            }
            bool ok;
            try
            {
                ok = PopupContent.Press(item);
            }
            catch (Exception e)
            {
                ModLog.Error("screen review button threw: " + e);
                ok = false;
            }
            if (!ok)
            {
                m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_ACTION_FAILED", "That didn't work"), true);
                return;
            }
            // The game answers: its reader (or F5 again) reads what happened
            m_open = false;
        }

        public bool Handle(KeyPress key)
        {
            if (!CheckStillOpen())
            {
                return true;
            }
            if (key.Is("Backspace") || key.Is("Escape"))
            {
                m_open = false;
                m_speech.Say(Text.Get("ACCESSIBILITY_REWRITE_REVIEW_CLOSED", "Closed"), true);
                return true;
            }
            return m_nav.Handle(key);
        }

        public string Help()
        {
            return Text.Get("ACCESSIBILITY_REWRITE_REVIEW_HELP", "Up and Down read what's on the screen. Enter presses a button. F5 or Backspace closes the list");
        }
    }
}
