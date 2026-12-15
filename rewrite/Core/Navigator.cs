using System;
using System.Collections.Generic;

namespace HearthstoneAccess.Core
{
    // The windowless screen model: groups of rows built from a snapshot, a cursor restored by identity, and the
    // navigation keys of the old mod. Two layouts:
    //  - Zones (gameplay): zone keys jump to a group, Left/Right move between rows, Up/Down read the current row's
    //    lines (card text), Home/End first/last row, Tab/Shift+Tab next/previous row that can act (wrapping).
    //  - Menu: Up/Down move between rows, Home/End first/last, Tab/Shift+Tab next/previous available row (wrapping).
    // Edges don't wrap with the arrows (as in the old mod); the current row is repeated so the key is never silent.
    public sealed class Navigator
    {
        public enum Layout { Zones, Menu }

        private readonly ISpeech m_speech;
        private readonly Func<List<NavGroup>> m_build;
        private List<NavGroup> m_groups = new List<NavGroup>();

        private int m_group;
        private int m_row = -1;
        private int m_line;
        private string m_groupId;
        private object m_tag;

        public Layout Mode = Layout.Menu;
        // Say why a row can't act while moving onto it (menus); gameplay only says it on Enter.
        public bool SpeakUnavailableOnMove = true;
        // "{0} {1} of {2}"
        public Func<string, int, int, string> PositionFormat = (label, n, count) =>
            Text.Get("ACCESSIBILITY_MENU_OPTION_FORMAT", "{0} {1} of {2}", label, n, count);

        public Navigator(ISpeech speech, Func<List<NavGroup>> build)
        {
            m_speech = speech;
            m_build = build;
        }

        public IList<NavGroup> Groups => m_groups;
        public NavGroup CurrentGroup => m_group >= 0 && m_group < m_groups.Count ? m_groups[m_group] : null;
        public NavRow Current
        {
            get
            {
                var g = CurrentGroup;
                return g != null && m_row >= 0 && m_row < g.Rows.Count ? g.Rows[m_row] : null;
            }
        }

        // Rebuilds rows from a fresh snapshot and puts the cursor back on the same thing (by tag), or the nearest
        // row in the same group. Returns true if the cursor had to move to something else.
        public bool Rebuild()
        {
            m_groups = m_build() ?? new List<NavGroup>();
            return Restore();
        }

        private bool Restore()
        {
            int gi = m_groupId == null ? -1 : m_groups.FindIndex(g => g.Id == m_groupId);
            if (gi < 0)
            {
                bool hadCursor = m_groupId != null;
                m_group = 0;
                m_row = CurrentGroup != null && CurrentGroup.Rows.Count > 0 ? 0 : -1;
                m_line = 0;
                Remember();
                return hadCursor;
            }
            m_group = gi;
            var rows = m_groups[gi].Rows;
            if (m_tag != null)
            {
                int ri = rows.FindIndex(r => Equals(r.Tag, m_tag));
                if (ri >= 0)
                {
                    m_row = ri;
                    return false;
                }
            }
            // Gone: stay at the same position in the group, or its new end
            int oldRow = m_row;
            m_row = rows.Count == 0 ? -1 : Math.Min(Math.Max(oldRow, 0), rows.Count - 1);
            m_line = 0;
            bool moved = m_tag != null;
            Remember();
            return moved;
        }

        private void Remember()
        {
            var g = CurrentGroup;
            m_groupId = g?.Id;
            m_tag = Current?.Tag;
        }

        public void Say(string text, bool interrupt = true) => m_speech.Say(text, interrupt);

        // Moves to a group by id and reads it (zone keys)
        public bool FocusGroup(string id, bool speak = true)
        {
            int gi = m_groups.FindIndex(g => g.Id == id);
            if (gi < 0)
            {
                return false;
            }
            m_group = gi;
            m_row = m_groups[gi].Rows.Count > 0 ? 0 : -1;
            m_line = 0;
            Remember();
            if (speak)
            {
                SpeakGroupEntry();
            }
            return true;
        }

        public void FocusTag(object tag, bool speak = true)
        {
            for (int gi = 0; gi < m_groups.Count; gi++)
            {
                int ri = m_groups[gi].Rows.FindIndex(r => Equals(r.Tag, tag));
                if (ri >= 0)
                {
                    m_group = gi;
                    m_row = ri;
                    m_line = 0;
                    Remember();
                    if (speak)
                    {
                        SpeakCurrent();
                    }
                    return;
                }
            }
        }

        public void SpeakGroupEntry()
        {
            var g = CurrentGroup;
            if (g == null)
            {
                Say(Text.Get("ACCESSIBILITY_LIST_NO_ITEMS", "No items"));
                return;
            }
            string summary = null;
            try
            {
                summary = g.Summary?.Invoke();
            }
            catch (Exception)
            {
                summary = null;
            }
            if (g.Rows.Count == 0)
            {
                Say(summary ?? g.EmptyText ?? Text.Get("ACCESSIBILITY_LIST_NO_ITEMS", "No items"));
                return;
            }
            if (g.Compact && summary == null)
            {
                Say(RowUtterance());
                return;
            }
            var head = summary ?? g.Name;
            Say(string.IsNullOrEmpty(head) ? RowUtterance() : head + ". " + RowUtterance());
        }

        public void SpeakCurrent()
        {
            if (Current == null)
            {
                SpeakGroupEntry();
                return;
            }
            Say(RowUtterance());
        }

        private string RowUtterance()
        {
            var g = CurrentGroup;
            var row = Current;
            if (row == null)
            {
                return g?.EmptyText ?? Text.Get("ACCESSIBILITY_LIST_NO_ITEMS", "No items");
            }
            var text = g.Compact && g.Rows.Count == 1 ? row.Label : PositionFormat(row.Label, m_row + 1, g.Rows.Count);
            if (SpeakUnavailableOnMove && row.Commit != null)
            {
                var why = row.GetUnavailable();
                if (!string.IsNullOrEmpty(why))
                {
                    text += ". " + why;
                }
            }
            return text;
        }

        private void MoveRow(int delta)
        {
            var g = CurrentGroup;
            if (g == null || g.Rows.Count == 0)
            {
                SpeakGroupEntry();
                return;
            }
            int next = m_row + delta;
            if (next < 0 || next >= g.Rows.Count)
            {
                // Edge: no wrap. Repeat where we are so the key isn't silent.
                SpeakCurrent();
                return;
            }
            m_row = next;
            m_line = 0;
            Remember();
            SpeakCurrent();
        }

        private void MoveTo(int index)
        {
            var g = CurrentGroup;
            if (g == null || g.Rows.Count == 0)
            {
                SpeakGroupEntry();
                return;
            }
            m_row = Math.Max(0, Math.Min(index, g.Rows.Count - 1));
            m_line = 0;
            Remember();
            SpeakCurrent();
        }

        // Next row (in any group, wrapping) whose action is available
        private void MoveToNextActionable(int direction)
        {
            var all = new List<KeyValuePair<int, int>>();
            for (int gi = 0; gi < m_groups.Count; gi++)
            {
                for (int ri = 0; ri < m_groups[gi].Rows.Count; ri++)
                {
                    all.Add(new KeyValuePair<int, int>(gi, ri));
                }
            }
            if (all.Count == 0)
            {
                SpeakGroupEntry();
                return;
            }
            int start = all.FindIndex(p => p.Key == m_group && p.Value == m_row);
            for (int step = 1; step <= all.Count; step++)
            {
                int i = ((start < 0 ? (direction > 0 ? -1 : 0) : start) + direction * step) % all.Count;
                if (i < 0)
                {
                    i += all.Count;
                }
                var row = m_groups[all[i].Key].Rows[all[i].Value];
                if (row.Commit != null && row.GetUnavailable() == null)
                {
                    bool groupChanged = all[i].Key != m_group;
                    m_group = all[i].Key;
                    m_row = all[i].Value;
                    m_line = 0;
                    Remember();
                    var name = CurrentGroup.Name;
                    Say(groupChanged && !string.IsNullOrEmpty(name) ? name + ". " + RowUtterance() : RowUtterance());
                    return;
                }
            }
            Say(NoActionableText ?? Text.Get("ACCESSIBILITY_GAMEPLAY_NO_VALID_PLAYS", "You have no valid plays"));
        }

        public string NoActionableText;

        private void ReadLine(int delta)
        {
            var row = Current;
            if (row == null)
            {
                SpeakGroupEntry();
                return;
            }
            var lines = row.GetLines();
            int count = lines.Count + 1; // line 0 is the label
            // A refreshed row can have fewer details even though it kept the same tag.
            m_line = Math.Min(m_line, count - 1);
            int next = m_line + delta;
            if (next < 0 || next >= count)
            {
                next = m_line; // stay, repeat
            }
            m_line = next;
            Say(m_line == 0 ? row.Label : lines[m_line - 1]);
        }

        private void ReadToEnd()
        {
            var row = Current;
            if (row == null)
            {
                SpeakGroupEntry();
                return;
            }
            var lines = row.GetLines();
            m_line = Math.Min(m_line, lines.Count);
            var parts = new List<string>();
            for (int i = Math.Max(m_line, 1); i <= lines.Count; i++)
            {
                parts.Add(lines[i - 1]);
            }
            if (m_line == 0)
            {
                parts.Insert(0, row.Label);
            }
            Say(string.Join(". ", parts.ToArray()));
            m_line = lines.Count;
        }

        public void Activate()
        {
            var row = Current;
            if (row == null)
            {
                SpeakGroupEntry();
                return;
            }
            if (row.Commit == null)
            {
                SpeakCurrent();
                return;
            }
            var why = row.GetUnavailable();
            if (why != null)
            {
                if (why.Length > 0)
                {
                    Say(why);
                }
                return;
            }
            row.Commit();
        }

        public void Secondary()
        {
            var row = Current;
            if (row?.Secondary == null)
            {
                return;
            }
            row.Secondary();
        }

        public void Info()
        {
            var row = Current;
            if (row == null)
            {
                SpeakGroupEntry();
                return;
            }
            string detail = null;
            try
            {
                detail = row.Detail?.Invoke();
            }
            catch (Exception)
            {
                detail = null;
            }
            Say(string.IsNullOrEmpty(detail) ? row.Label : detail);
        }

        // The navigation keys. Returns true if the key was used.
        public bool Handle(KeyPress key)
        {
            if (Mode == Layout.Zones)
            {
                if (key.Is("Left")) { MoveRow(-1); return true; }
                if (key.Is("Right")) { MoveRow(1); return true; }
                if (key.Is("Down")) { ReadLine(1); return true; }
                if (key.Is("Up")) { ReadLine(-1); return true; }
                if (key.IsShift("Up")) { ReadLine(0); return true; }
                if (key.IsShift("Down")) { ReadToEnd(); return true; }
            }
            else
            {
                if (key.Is("Up")) { MoveRow(-1); return true; }
                if (key.Is("Down")) { MoveRow(1); return true; }
                if (key.IsShift("Up")) { SpeakCurrent(); return true; }
                if (key.Is("Right") || key.Is("Left"))
                {
                    if (Current != null && Current.GetLines().Count > 0)
                    {
                        ReadLine(key.Code == "Right" ? 1 : -1);
                        return true;
                    }
                    return false;
                }
            }
            if (key.Is("Home")) { MoveTo(0); return true; }
            if (key.Is("End")) { MoveTo(int.MaxValue); return true; }
            if (key.Is("Tab")) { MoveToNextActionable(1); return true; }
            if (key.IsShift("Tab")) { MoveToNextActionable(-1); return true; }
            if (key.Is("Enter")) { Activate(); return true; }
            return false;
        }
    }
}
