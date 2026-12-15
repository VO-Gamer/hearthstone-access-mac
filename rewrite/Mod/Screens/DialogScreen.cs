using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;
using HearthstoneAccess.Game;
using HearthstoneAccess.Platform;

namespace HearthstoneAccess.Screens
{
    // Whatever dialog the game shows (DialogManager's current dialog) takes over until it closes. Alert popups are
    // read from their own data (header, text, button labels) and their buttons pressed through the popup's handler.
    // Any other dialog, and any other popup that holds the menus with nothing reading it (SilentPopupWatch), is read
    // from what it shows (Game/PopupContent: its texts, cards and buttons, in screen order), and read again as it
    // changes. Up/Down move, Enter presses, Backspace closes it with its own button when it has one.
    internal sealed class DialogScreen : IScreen
    {
        private readonly ISpeech m_speech;
        private readonly Navigator m_nav;
        private readonly PendingActions m_pending;
        private GameBinding.DialogInfo m_info;
        private List<PopupContent.Item> m_items = new List<PopupContent.Item>();
        private string m_signature = "";
        private readonly HashSet<string> m_spoken = new HashSet<string>();
        private string m_changedTo;
        private float m_nextRefresh;

        internal DialogScreen(ISpeech speech)
        {
            m_speech = speech;
            m_nav = new Navigator(speech, BuildGroups) { Mode = Navigator.Layout.Menu };
            m_pending = new PendingActions(speech, UnityClock.Instance)
            {
                Logged = (name, state, message) => ModLog.Info($"verify {name}: {state} {message}")
            };
        }

        public string Name => "dialog";

        // Reading a game popup outside the dialog manager (not a dialog): the game's own shortcuts are kept off then
        internal bool ReadingPopup => m_active && m_info != null && !m_info.IsDialog;

        // Polled by the driver: is there a dialog (or an unread popup) right now?
        internal bool Wanted()
        {
            try
            {
                var info = GameBinding.CurrentDialog();
                if (GameBinding.IsClosing(info?.Key as DialogBase))
                {
                    return false;
                }
                if (info != null && ClassicMenus.Ready && Accessibility.AccessibleDialog.IsPorted(info.Key as DialogBase))
                {
                    return false; // build 54's code reads it (not announced here first)
                }
                info = info ?? GameBinding.CurrentUnreadPopup();
                if (info == null)
                {
                    return false;
                }
                if (m_info == null || !ReferenceEquals(info.Key, m_info.Key) || AlertChanged(m_info, info))
                {
                    m_info = info;
                    if (m_active)
                    {
                        Announce();
                    }
                }
                return true;
            }
            catch (Exception e)
            {
                ModLog.Debug("dialog check failed: " + e.Message);
                return false;
            }
        }

        // Why this reader has the dialog rather than one of its own (for the fallback log)
        private string WhyHere()
        {
            if (!m_info.IsDialog)
            {
                return "a popup outside the dialog manager";
            }
            if (Accessibility.AccessibleDialog.HasFailed(m_info.Key as DialogBase))
            {
                return "its own reader failed";
            }
            if (!ClassicMenus.Ready)
            {
                return "build 54's menus aren't running";
            }
            return m_info.IsAlert ? "an alert with no reader of its own" : "no reader of its own";
        }

        private static bool AlertChanged(GameBinding.DialogInfo current, GameBinding.DialogInfo next)
        {
            if (current.IsAlert != next.IsAlert || current.Header != next.Header || current.Body != next.Body
                || current.Buttons.Count != next.Buttons.Count)
            {
                return true;
            }
            for (int i = 0; i < current.Buttons.Count; i++)
            {
                if (!current.Buttons[i].Equals(next.Buttons[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private bool m_active;
        private object m_loggedKey; // the last dialog the fallback log has

        public void Enter()
        {
            m_active = true;
            Announce();
        }

        private void Announce()
        {
            ModLog.Info($"dialog: {m_info.TypeName} \"{m_info.Header}\" \"{m_info.Body}\"");
            if (!ReferenceEquals(m_info.Key, m_loggedKey))
            {
                // Once per dialog (an alert whose text changes is announced again)
                m_loggedKey = m_info.Key;
                var request = PopupData.For(m_info.Key as DialogBase);
                Fallbacks.Used("general dialog reader", m_info.TypeName + (request != null ? " (" + request.Type + ")" : ""), WhyHere());
            }
            m_items = new List<PopupContent.Item>();
            m_spoken.Clear();
            m_changedTo = null;
            if (!m_info.IsAlert)
            {
                m_items = Collect();
                ModLog.Info($"dialog content: {m_items.Count} things: {PopupContent.Signature(m_items)}");
                // Roadmap Phase 3: the texts it shows beside the words in the dialog's data (log only)
                var shown = m_items.FindAll(item => item.Kind == PopupContent.Kind.Text).ConvertAll(item => item.Label);
                var info = m_info;
                Beside.CompareSets("general dialog reader", info.TypeName, shown, () =>
                {
                    var found = DialogData.GeneralWords(info);
                    if (found != null && found.Unspoken.Count > 0)
                    {
                        ModLog.Info($"popup data not said ({info.TypeName}): " + string.Join(", ", found.Unspoken.GetRange(0, Math.Min(found.Unspoken.Count, 24)).ToArray()));
                    }
                    return found?.Words;
                });
            }
            m_signature = PopupContent.Signature(m_items);
            m_nextRefresh = UnityEngine.Time.realtimeSinceStartup + 0.5f;
            m_nav.Rebuild();
            m_nav.FocusGroup("dialog", speak: false);
            var parts = new List<string>();
            if (!m_info.IsAlert)
            {
                // A dialog nobody has made accessible: whatever it shows, and always a way out
                parts.Add(m_info.IsDialog
                    ? Text.Get("ACCESSIBILITY_UI_UNKNOWN_DIALOG", "This dialog hasn't been made accessible yet. Please get help from someone sighted")
                    : Text.Get("ACCESSIBILITY_UI_POPUP", "Popup"));
                var texts = TextsToSay(m_items);
                if (texts.Count > 0)
                {
                    parts.Add(string.Join(". ", texts.ToArray()));
                }
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_DIALOG_BACK_CLOSES", "Backspace closes it"));
            }
            else
            {
                if (!string.IsNullOrEmpty(m_info.Header)) parts.Add(m_info.Header);
                if (!string.IsNullOrEmpty(m_info.Body)) parts.Add(m_info.Body);
                if (m_info.Buttons.Count > 0)
                {
                    m_nav.FocusTag("button:" + m_info.Buttons[0].Value, speak: false);
                    var row = m_nav.Current;
                    var rows = m_nav.CurrentGroup.Rows;
                    parts.Add(Text.Get("ACCESSIBILITY_MENU_OPTION_FORMAT", "{0} {1} of {2}", row.Label, rows.IndexOf(row) + 1, rows.Count));
                }
            }
            m_speech.Say(string.Join(". ", parts.ToArray()), true);
        }

        private List<PopupContent.Item> Collect()
        {
            try
            {
                return PopupContent.Collect(m_info.Root, m_info.Camera);
            }
            catch (Exception e)
            {
                ModLog.Error("reading the popup failed: " + e);
                return new List<PopupContent.Item>();
            }
        }

        // The texts (not the cards or buttons: those are in the list) not said yet
        private List<string> TextsToSay(List<PopupContent.Item> items)
        {
            var texts = new List<string>();
            foreach (var item in items)
            {
                if (item.Kind == PopupContent.Kind.Text && m_spoken.Add(item.Label))
                {
                    texts.Add(item.Label);
                }
            }
            return texts;
        }

        public void Leave()
        {
            m_active = false;
            m_info = null;
            m_items = new List<PopupContent.Item>();
            m_pending.Clear();
        }

        public void Tick(float now)
        {
            m_pending.Tick();
            if (m_info == null || m_info.IsAlert || now < m_nextRefresh)
            {
                return;
            }
            m_nextRefresh = now + 0.5f;
            // Popups fill in and change as they animate: the list follows what's on screen, and new text is said once
            // it has settled (the same for half a second), so a counting number isn't read at every step
            var items = Collect();
            var signature = PopupContent.Signature(items);
            if (signature == m_signature)
            {
                m_changedTo = null;
                // The popup can replace a button while keeping its label. Update the action's reference.
                for (int i = 0; i < items.Count; i++)
                {
                    if (i >= m_items.Count || items[i].Element != m_items[i].Element)
                    {
                        m_items = items;
                        m_nav.Rebuild();
                        break;
                    }
                }
                return;
            }
            if (signature != m_changedTo)
            {
                m_changedTo = signature;
                return;
            }
            m_changedTo = null;
            m_signature = signature;
            m_items = items;
            ModLog.Info($"dialog content changed: {items.Count} things: {signature}");
            m_nav.Rebuild();
            var texts = TextsToSay(items);
            if (texts.Count > 0)
            {
                m_speech.Say(string.Join(". ", texts.ToArray()), false);
            }
        }

        private List<NavGroup> BuildGroups()
        {
            var g = new NavGroup { Id = "dialog", Name = m_info?.Header ?? "" };
            if (m_info == null)
            {
                return new List<NavGroup> { g };
            }
            if (m_info.IsAlert && !string.IsNullOrEmpty(m_info.Body))
            {
                g.Rows.Add(new NavRow { Tag = "text", Label = m_info.Body });
            }
            if (!m_info.IsAlert)
            {
                // Tagged by what they say (and which one of the same), so the cursor stays on the same thing when the
                // popup changes around it
                var counts = new Dictionary<string, int>();
                foreach (var item in m_items)
                {
                    var it = item;
                    var key = (int)it.Kind + ":" + it.Label;
                    counts.TryGetValue(key, out var n);
                    counts[key] = ++n;
                    var row = new NavRow { Tag = "item:" + key + ":" + n, Label = it.Label };
                    if (it.Element != null)
                    {
                        row.Commit = () => PressItem(it); // a button, or a card picked by clicking it
                    }
                    g.Rows.Add(row);
                }
                g.Rows.Add(new NavRow { Tag = "close", Label = Text.Get("ACCESSIBILITY_REWRITE_DIALOG_CLOSE", "Close"), Commit = () => Handle(new KeyPress("Backspace")) });
            }
            foreach (var button in m_info.Buttons)
            {
                var b = button;
                g.Rows.Add(new NavRow { Tag = "button:" + b.Value, Label = b.Key, Commit = () => Press(b.Value, b.Key) });
            }
            return new List<NavGroup> { g };
        }

        private void PressItem(PopupContent.Item item)
        {
            if (PopupContent.IsBuying(item))
            {
                m_speech.Say(Text.Get("ACCESSIBILITY_REWRITE_NO_BUYING", "Hearthstone Access doesn't press buttons that buy things from this list"), true);
                return;
            }
            bool ok;
            try
            {
                ok = PopupContent.Press(item);
            }
            catch (Exception e)
            {
                ModLog.Error("popup button threw: " + e);
                ok = false;
            }
            if (!ok)
            {
                m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_ACTION_FAILED", "That didn't work"), true);
            }
            // What the button did shows on screen: the refresh reads any new text
            m_nextRefresh = 0f;
        }

        private void Press(int response, string label)
        {
            var key = m_info.Key;
            bool ok;
            try
            {
                ok = GameBinding.PressAlertButton(key, response);
            }
            catch (Exception e)
            {
                ModLog.Error("dialog button threw: " + e);
                ok = false;
            }
            ModLog.Info($"commit dialog button {label}: {ok}");
            if (!ok)
            {
                m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_ACTION_FAILED", "That didn't work"), true);
                return;
            }
            m_pending.Add("dialog", () => GameBinding.IsDialogStillOpen(key) ? PendingActions.Result.Pending : PendingActions.Result.Confirmed(null),
                4f, Text.Get("ACCESSIBILITY_REWRITE_DIALOG_STILL_OPEN", "The dialog is still open"));
        }

        public bool Handle(KeyPress key)
        {
            // A key can arrive between screen polls. Do not apply it to a popup that closed or replaced the one read.
            var previous = m_info;
            if (!Wanted() || !ReferenceEquals(previous, m_info))
            {
                return true;
            }
            if (!m_info.IsDialog)
            {
                var top = Accessibility.SilentPopupWatch.TopPopup(out _);
                if (top != null && top != m_info.Root)
                {
                    return true;
                }
            }
            if (key.Is("Backspace") || key.Is("Escape"))
            {
                if (m_info != null && m_info.IsAlert && m_info.Buttons.Count > 0)
                {
                    // Cancel if there is one, otherwise the only button (OK)
                    var last = m_info.Buttons[m_info.Buttons.Count - 1];
                    Press(last.Value, last.Key);
                    return true;
                }
                Close();
                return true;
            }
            return m_nav.Handle(key);
        }

        // The way out of a dialog or popup with no reader: its own close (or only) button, so whatever waits for it
        // hears about it; then the game's own "go back" for a dialog, or a click in the middle of the screen for
        // anything else (unless that could land on a button, a card or something that buys: then the player chooses)
        private void Close()
        {
            var k = m_info?.Key;
            if (k == null)
            {
                return;
            }
            var wayOut = PopupContent.FindWayOut(m_items);
            if (wayOut != null && PopupContent.Press(wayOut))
            {
                ModLog.Info("commit popup close with its button " + wayOut.Label);
            }
            else if (m_info.IsDialog)
            {
                GameBinding.DialogGoBack();
                ModLog.Info("commit dialog go back");
            }
            else if (PopupContent.ChoiceNearCenter(m_items))
            {
                ModLog.Info("popup close: no close button, and a button or card is near the middle; not clicking");
                m_speech.Say(Text.Get("ACCESSIBILITY_REWRITE_POPUP_CHOOSE_BUTTON", "This popup has no close button. Choose one of its buttons"), true);
                return;
            }
            else
            {
                ModLog.Info("commit popup close: click in the middle of the screen");
                Accessibility.AccessibleInputMgr.SimulatedClickCenterOfScreen();
            }
            m_pending.Add("dialogback", () => GameBinding.IsDialogStillOpen(k) ? PendingActions.Result.Pending : PendingActions.Result.Confirmed(null),
                4f, Text.Get("ACCESSIBILITY_REWRITE_DIALOG_STILL_OPEN", "The dialog is still open"));
        }

        public string Help()
        {
            return Text.Get("ACCESSIBILITY_MENU_HELP_WITH_BACK_BUTTON", "Use the up and down arrow keys to navigate the menu. Press {0} to select an option. Press {1} to go back", "Enter", "Backspace");
        }
    }
}
