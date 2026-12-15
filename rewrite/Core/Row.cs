using System;
using System.Collections.Generic;

namespace HearthstoneAccess.Core
{
    // One thing the player can land on. Composed by the mod from a snapshot; never holds a widget.
    // See ARCHITECTURE.md section 4.
    public sealed class NavRow
    {
        // Spoken when the cursor lands here (position is added by the navigator)
        public string Label;

        // Extra lines read with Up/Down after the label (card text, stats...). Built lazily, once per row.
        public Func<IList<string>> Lines;

        // Spoken on demand (the info key)
        public Func<string> Detail;

        // Enter: calls a game method; verification is the PendingActions' job
        public Action Commit;

        // Secondary action (Space in the old interface, e.g. mulligan mark)
        public Action Secondary;

        // Null when Commit can run, otherwise the reason. An empty custom phrase silences only the speech.
        public Func<string> Unavailable;

        // Cursor identity across rebuilds (an entity id, a menu key...). Must be stable and comparable with Equals.
        public object Tag;

        // A key that runs Commit wherever the cursor is, in KeyPress.Parse form ("R", "Shift+B"): build 54's menu
        // hotkeys (the main menu's). The cursor doesn't move.
        public string Hotkey;

        // Runs each time the navigator says this row as the cursor's (moving onto it, re-reading it): build 54's
        // "on read" actions (pointing the game at the item, a filter that previews). Not when a rebuild restores it.
        public Action Focused;

        private IList<string> m_lines;

        public IList<string> GetLines()
        {
            if (m_lines == null)
            {
                try
                {
                    m_lines = Lines != null ? Lines() : null;
                }
                catch (Exception)
                {
                    m_lines = null;
                }
                if (m_lines == null)
                {
                    m_lines = new List<string>();
                }
            }
            return m_lines;
        }

        public string GetUnavailable()
        {
            try
            {
                return Unavailable?.Invoke();
            }
            catch (Exception)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_ACTION_AVAILABILITY_UNKNOWN", "This action's availability couldn't be checked");
            }
        }
    }

    // A named group of rows (a zone: hand, minions...). The name is spoken when the cursor enters it.
    public sealed class NavGroup
    {
        public string Id;          // stable key, e.g. "hand"
        public string Name;        // spoken, e.g. "Hand"
        public string EmptyText;   // spoken when the group has no rows, e.g. "Your hand is empty"
        public List<NavRow> Rows = new List<NavRow>();
        // Spoken instead of the first row when the group is entered and summarises it (e.g. "Opponent's hand. 4 cards").
        // Null: the group name is said before the first row.
        public Func<string> Summary;
        // A group that is a single thing (your hero, your weapon): its row is spoken without "1 of 1" or the group name
        public bool Compact;
    }
}
