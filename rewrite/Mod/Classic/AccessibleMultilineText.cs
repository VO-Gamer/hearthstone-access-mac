using System;
using System.Collections.Generic;

namespace Accessibility
{
    class AccessibleMultilineText : AccessibleItem
    {
        private List<string> m_lines;

        internal AccessibleMultilineText(AccessibleComponent parent, List<string> lines) : base(parent)
        {
            m_lines = lines;
        }

        internal AccessibleMultilineText(AccessibleComponent parent, List<string> lines, int startReadingFromLine) : base(parent, startReadingFromLine)
        {
            m_lines = lines;
        }

        internal AccessibleMultilineText(AccessibleComponent parent, params string[] lines) : base(parent)
        {
            m_lines = new List<string>();
            m_lines.AddRange(lines);
        }

        internal AccessibleMultilineText(AccessibleComponent parent, params UberText[] texts) : base(parent)
        {
            m_lines = new List<string>();
            foreach (var text in texts)
            {
                // Rewrite fix: what the game shows (a text holding a game string's name is looked up, as it's drawn)
                if (text != null && text.isActiveAndEnabled && !text.isHidden() && !string.IsNullOrEmpty(text.Text))
                {
                    m_lines.Add(HearthstoneAccess.Game.GameBinding.ShownText(text));
                }
            }
        }

        internal void AddLine(string line)
        {
            m_lines.Add(line);
        }

        internal override List<string> GetLines()
        {
            return m_lines;
        }
	}
}
