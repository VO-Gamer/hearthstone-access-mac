using System;
using System.Collections.Generic;

namespace Accessibility
{
    public abstract class AccessibleItem : AccessibleElement
    {
        // TODO: consider having short vs long descriptions in the future?
        private string[] m_lines;

        private int m_curLine;

        protected int m_pageTwoIndex; // Used for quickly jumping to related cards (e.g. colossal)

        private Action m_finishReadAction;

        public AccessibleItem(AccessibleComponent parent) : this(parent, 0) { }

        public AccessibleItem(AccessibleComponent parent, int startReadingFromLine) : base(parent)
        {
            m_curLine = startReadingFromLine;
        }

        private void SetupLines()
        {
            var lines = GetLines();
            m_lines = lines.ToArray();
        }

        internal abstract List<string> GetLines();

        internal void ReadLine()
        {
            SetupLines();
            ReadLineImpl();
        }

        internal void ReadLine(int line)
        {
            SetupLines();
            ReadLineImpl(line);
        }

        internal string GetLine(int line)
        {
            SetupLines();

            if (line >= m_lines.Length)
            {
                return "";
            }

            return m_lines[line];
        }

        private void ReadLineImpl()
        {
            ReadLineImpl(m_curLine);
        }

        private void ReadLineImpl(int line)
        {
            if (line >= m_lines.Length)
            {
                return;
            }

            Output(m_lines[line]);
        }

        internal void ReadNextLine()
        {
            SetupLines();

            if (IncLine(1))
            {
                ReadLineImpl();
            }
        }

        internal void ReadPrevLine()
        {
            SetupLines();
            if (IncLine(-1))
            {
                ReadLineImpl();
            }
        }

        internal void Reset()
        {
            m_curLine = 0;
        }

        private bool IncLine(int inc)
        {
            m_curLine += inc;

            if (m_curLine < 0)
            {
                m_curLine = 0;
                HearthstoneAccess.SilentKeys.AtEdge();
                return false;
            }
            else if (m_curLine >= m_lines.Length)
            {
                m_curLine = m_lines.Length - 1;
                HearthstoneAccess.SilentKeys.AtEdge();
                return false;
            }

            if (m_curLine == m_lines.Length - 1)
            {
                OnFinishReading();
            }

            return true; // new line
        }

        private void OnFinishReading()
        {
            if (m_finishReadAction != null)
            {
                m_finishReadAction();
                m_finishReadAction = null;
            }
        }

        internal void RegisterFinishReadListener(Action action)
        {
            m_finishReadAction = action;
        }

        internal void ReadAllLines()
        {
            if (m_curLine == 0)
            {
                SetupLines();
            }

            while (m_curLine < m_lines.Length - 1)
            {
                ReadLineImpl();
                IncLine(1); // This has a guard so we need to read after as well
            }

            ReadLineImpl();
        }

        internal virtual bool HandleAccessibleInput()
        {
            if (AccessibleKey.READ_NEXT_LINE.IsPressed())
            {
                ReadNextLine();
                return true;
            }
            else if (AccessibleKey.READ_PREV_LINE.IsPressed())
            {
                ReadPrevLine();
                return true;
            }
            else if (AccessibleKey.READ_CUR_LINE.IsPressed())
            {
                ReadLineImpl();
                return true;
            }
            else if (AccessibleKey.READ_TO_END.IsPressed())
            {
                ReadAllLines();
                return true;
            }
            else if (m_pageTwoIndex > 0)
			{
                if (AccessibleKey.READ_NEXT_PAGE.IsPressed())
				{
                    m_curLine = m_pageTwoIndex;
                    ReadLine();
				}
                else if (AccessibleKey.READ_PREV_PAGE.IsPressed())
				{
                    m_curLine = 0;
                    ReadLine();
				}
			}

            return false;
        }
    }
}
