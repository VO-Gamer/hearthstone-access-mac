using System;
using System.Collections.Generic;
using System.Reflection;
using HearthstoneAccess;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // Rewrite safety net (player, 1 December 2026: the menus stopped responding twice, with no sound, because the game
    // had a popup up that the mod didn't know about; the game's log said "Cannot open legacy Journal while another
    // popup is showing"). The game blocks its menus while PopupDisplayManager.IsShowing is true. When that stays true
    // for 3 seconds outside a match while the mod has no popup of its own open, the mod says so once and logs what
    // the game is showing, so the player isn't left pressing keys that do nothing, and the popup can be ported.
    internal static class SilentPopupWatch
    {
        private static DateTime s_blockedSince = DateTime.MinValue;
        private static bool s_reported;

        // The popup being read by the general popup reader (Game/PopupContent, Screens/DialogScreen; 2 December 2026):
        // found on the game's own popup stack, so a popup nobody has written a reader for is still read from what it
        // shows (its texts, cards and buttons), and can be closed with its own button
        private static UnityEngine.GameObject s_unread;
        private static string s_unreadName; // for the log, once it's gone
        private static UnityEngine.Camera s_unreadCamera;
        private static float s_nextTopCheck;
        // Popups come in chains (at login: rewards, quests, news): once the general reader is done with one, the next
        // is picked up sooner
        private static bool s_quickNext;

        // The unread popup, while it's still up and still holding the menus (checked each time: this watch doesn't
        // run while the general reader has the keys)
        internal static UnityEngine.GameObject Unread(out UnityEngine.Camera camera)
        {
            camera = s_unreadCamera;
            var root = s_unread;
            if (ReferenceEquals(root, null))
            {
                return null;
            }
            var popups = PopupDisplayManager.Get();
            // Gone (destroyed: Unity's == null), hidden, or no longer holding the menus. Then the watch looks again, so
            // the next popup of a chain is read too.
            if (root == null || !root.activeInHierarchy || AccessibilityMgr.HasFocusedUI || popups == null || !popups.IsShowing
                || SceneMgr.Get() == null || SceneMgr.Get().GetMode() == SceneMgr.Mode.GAMEPLAY)
            {
                ModLog.Info("[MacDiag] the general popup reader is done with " + s_unreadName);
                s_quickNext = true;
                s_unread = null;
                s_unreadName = null;
                s_unreadCamera = null;
                s_blockedSince = DateTime.MinValue;
                s_reported = false;
                return null;
            }
            // A popup opened on top of this one (one that opens another): the one on top is read
            float now = UnityEngine.Time.realtimeSinceStartup;
            if (now >= s_nextTopCheck)
            {
                s_nextTopCheck = now + 0.5f;
                var top = LatestPopup(out var topCamera);
                if (top != null && top != root)
                {
                    ModLog.Info("[MacDiag] the general popup reader moves to the popup on top: " + top.name);
                    s_unread = top;
                    s_unreadName = top.name;
                    s_unreadCamera = topCamera;
                    camera = topCamera;
                    return top;
                }
            }
            return root;
        }

        // Whether the game has a popup up that the general popup reader could read (a popup reader that fails key
        // after key steps aside for it: AccessibilityMgr.NoteKeyHandlingFailed)
        internal static bool GamePopupUp()
        {
            var popups = PopupDisplayManager.Get();
            return popups != null && popups.IsShowing && FindPopupRoot(out _) != null;
        }

        // The newest popup on the game's widget popup stack, if one is up (F5 reads it rather than the whole screen)
        internal static UnityEngine.GameObject TopPopup(out UnityEngine.Camera camera) => LatestPopup(out camera);

        // The general reader takes the popup up soon (after a reader stepped aside)
        internal static void ReadSoon()
        {
            s_quickNext = true;
        }

        internal static bool IsUnread(UnityEngine.GameObject root) => root != null && Unread(out _) == root;

        private static readonly Action s_clickAway = ClickAway;
        private static int s_clicks;

        internal static void Frame()
        {
            var scenes = SceneMgr.Get();
            var popups = PopupDisplayManager.Get();
            bool blocked = popups != null && scenes != null && !scenes.IsTransitioning() && scenes.GetMode() != SceneMgr.Mode.GAMEPLAY
                && scenes.GetMode() != SceneMgr.Mode.STARTUP
                && !AccessibilityMgr.HasFocusedUI && popups.IsShowing;
            // A game dialog: one with no reader of its own is read by the general dialog reader (not blocked); one whose
            // reader isn't showing is handed to the general reader (1 December 2026: future-proofing after 37.2)
            var dialog = blocked ? DialogManager.Get()?.Field<DialogBase>("m_currentDialog") : null;
            if (dialog != null && dialog.IsShown())
            {
                if (AccessibleDialog.IsPorted(dialog) && s_blockedSince != DateTime.MinValue && DateTime.UtcNow - s_blockedSince > TimeSpan.FromSeconds(3))
                {
                    AccessibleDialog.Fail(dialog, new Exception("its reader isn't showing"));
                }
                if (!AccessibleDialog.IsPorted(dialog))
                {
                    blocked = false;
                }
            }
            if (!blocked)
            {
                if (s_reported)
                {
                    ModLog.Info("[MacDiag] the game's popup closed");
                }
                AccessibilityMgr.ClearForcedKey(s_clickAway);
                s_blockedSince = DateTime.MinValue;
                s_reported = false;
                s_clicks = 0;
                s_unread = null;
                s_unreadName = null;
                s_unreadCamera = null;
                s_quickNext = false;
                return;
            }
            if (s_blockedSince == DateTime.MinValue)
            {
                s_blockedSince = DateTime.UtcNow;
                return;
            }
            // At login the game's own popup sequence runs between popups, so wait longer there (1 December 2026: after
            // the 37.2 update the "cards changed" popup at login wasn't read and the menus never opened)
            var wait = TimeSpan.FromSeconds(s_quickNext ? 1.5 : scenes.GetMode() == SceneMgr.Mode.LOGIN ? 8 : 3);
            if (s_reported || DateTime.UtcNow - s_blockedSince < wait)
            {
                return;
            }
            s_reported = true;
            var what = Describe(popups, out var name);
            var root = FindPopupRoot(out var camera);
            ModLog.Info("[MacDiag] the game is showing a popup the mod isn't reading: " + what + (root != null ? " (popup " + root.name + ")" : ""));
            if (root != null && s_clicks == 0 && SelfTest.FeatureOk("dialogs", out _))
            {
                // Read by the general popup reader from what it shows (the driver gives it the keys)
                s_unread = root;
                s_unreadName = root.name;
                s_unreadCamera = camera;
                s_nextTopCheck = UnityEngine.Time.realtimeSinceStartup + 0.5f;
                return;
            }
            // Enter clicks in the middle of the screen, as a sighted player clicks a popup away
            AccessibilityMgr.SetForcedKey(AccessibleKey.CONFIRM, s_clickAway);
            var text = name != null
                ? Text.Get("ACCESSIBILITY_REWRITE_POPUP_UNREADABLE_NAMED", "Hearthstone is showing a popup that Hearthstone Access can't read: {0}", name)
                : Text.Get("ACCESSIBILITY_REWRITE_POPUP_UNREADABLE", "Hearthstone is showing a popup that Hearthstone Access can't read");
            AccessibilityMgr.Output(null, s_clicks == 0 ? Text.Get("ACCESSIBILITY_REWRITE_POPUP_PRESS_ENTER_TO_CLICK_AWAY", "{0}. Press Enter to click it away", text) : text);
        }

        // Enter while an unread popup blocks the menus: a click in the middle of the screen; if the popup is still
        // there 3 seconds later, the watch says so again (and Enter clicks again)
        private static void ClickAway()
        {
            s_clicks++;
            ModLog.Info($"[MacDiag] clicking the unread popup away (click {s_clicks})");
            AccessibleInputMgr.SimulatedClickCenterOfScreen();
            s_reported = false;
            s_blockedSince = DateTime.UtcNow;
        }

        // The popup on top: the newest one on the game's widget popup stack (UIContext, where its newer popups go), or
        // any other popup root that's showing
        private static UnityEngine.GameObject FindPopupRoot(out UnityEngine.Camera camera)
        {
            var latest = LatestPopup(out camera);
            if (latest != null)
            {
                return latest;
            }
            try
            {
                foreach (var popupRoot in UnityEngine.Object.FindObjectsByType<Hearthstone.UI.PopupRoot>(UnityEngine.FindObjectsSortMode.InstanceID))
                {
                    if (popupRoot != null && popupRoot.isActiveAndEnabled)
                    {
                        camera = popupRoot.PopupCamera;
                        return popupRoot.gameObject;
                    }
                }
            }
            catch (Exception e)
            {
                ModLog.Info("[MacDiag] popup roots couldn't be listed: " + e.Message);
            }
            return null;
        }

        private static UnityEngine.GameObject LatestPopup(out UnityEngine.Camera camera)
        {
            camera = null;
            try
            {
                var record = Hearthstone.UI.UIContext.GetRoot()?.GetLatestPopup();
                var go = record?.PopupInstance;
                if (go != null && go.activeInHierarchy)
                {
                    camera = record.RenderCamera;
                    return go;
                }
            }
            catch (Exception e)
            {
                ModLog.Info("[MacDiag] the game's popup stack couldn't be read: " + e.Message);
            }
            return null;
        }

        // What PopupDisplayManager.IsShowing is made of, for the log; name: the most specific one, for speech
        private static string Describe(PopupDisplayManager popups, out string name)
        {
            name = null;
            var parts = new List<string>();
            void Try(string label, Func<object> value)
            {
                try
                {
                    var v = value();
                    if (v is bool b) { if (b) parts.Add(label); }
                    else if (v != null) parts.Add($"{label}={v}");
                }
                catch (Exception e)
                {
                    parts.Add($"{label}=? ({e.GetType().Name})");
                }
            }
            Try("popup sequence", () => typeof(PopupDisplayManager).GetField("s_isShowing", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(null));
            var dialog = DialogManager.Get()?.Field<DialogBase>("m_currentDialog");
            if (dialog != null)
            {
                parts.Add("dialog=" + dialog.GetType().Name);
                name = dialog.GetType().Name;
            }
            Try("banner", () => BannerManager.Get()?.IsShowing);
            Try("xp gains", () => Hearthstone.Progression.RewardXpNotificationManager.Get()?.IsShowingXpGains);
            Try("welcome quests", () => WelcomeQuests.Get() != null);
            Try("narrative", () => NarrativeManager.Get()?.IsShowingBlockingDialog());
            Try("initial download", () => InitialDownloadDialog.IsVisible);
            // The reward presenters the popup manager owns (rewards to claim, track level-ups)
            foreach (var field in typeof(PopupDisplayManager).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
            {
                if (field.FieldType.Name == "RewardPresenter")
                {
                    var presenter = field.GetValue(popups);
                    var showing = presenter?.GetType().GetMethod("IsShowingReward")?.Invoke(presenter, null);
                    if (showing is bool b && b)
                    {
                        parts.Add("reward (" + field.Name + ")");
                        name = name ?? Text.Get("ACCESSIBILITY_REWRITE_POPUP_A_REWARD", "a reward");
                    }
                }
            }
            return parts.Count > 0 ? string.Join(", ", parts) : "nothing named";
        }
    }
}
