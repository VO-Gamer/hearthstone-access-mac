using System;
using System.Collections.Generic;

namespace Accessibility
{
    public class AccessibleHorizontalMenu<T> : AccessibleElement where T : AccessibleItem
    {
        private class MenuOption
        {
            internal T m_option;
            internal Action m_onClickAction;
            internal Action m_onReadAction;

            internal MenuOption(T option, Action onClickAction)
            {
                m_option = option;
                m_onClickAction = onClickAction;
            }

            internal MenuOption(T option, Action onClickAction, Action onReadAction)
            {
                m_option = option;
                m_onClickAction = onClickAction;
                m_onReadAction = onReadAction;
            }
        }

        private string m_menuName;

        private List<MenuOption> m_options;

        private int m_curOptionIdx;

        private Action m_goBackAction;

        private bool m_isReading;

        public AccessibleHorizontalMenu(AccessibleComponent parent, string menuName, Action goBackAction) : base(parent)
        {
            m_menuName = menuName;
            m_options = new List<MenuOption>();
            m_goBackAction = goBackAction;
        }

        public void AddOption(T option, Action onClickAction)
        {
            m_options.Add(new MenuOption(option, onClickAction));
        }

        public void AddOption(T option, Action onClickAction, Action onReadAction)
        {
            m_options.Add(new MenuOption(option, onClickAction, onReadAction));
        }

        public bool HandleAccessibleInput()
        {
            try
            {
                if (AccessibleKey.READ_NEXT_ITEM.IsPressed())
                {
                    return ReadNextOption(1);
                }
                else if (AccessibleKey.READ_PREV_ITEM.IsPressed())
                {
                    return ReadNextOption(-1);
                }
                else if (AccessibleKey.READ_FIRST_ITEM.IsPressed())
				{
                    return ReadOption(0);
				}
                else if (AccessibleKey.READ_LAST_ITEM.IsPressed())
				{
                    return ReadOption(m_options.Count - 1);
				}
                else if (AccessibleKey.CONFIRM.IsPressed())
                {
                    return SelectOption();
                }
                else if (AccessibleKey.BACK.IsPressed())
                {
                    return GoBack();
                }
                else if (m_isReading)
                {
                    m_options[m_curOptionIdx].m_option.HandleAccessibleInput();
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }

            return false;
        }

        private bool ReadNextOption(int inc)
        {
            return ReadOption(m_curOptionIdx + inc);
        }

        private bool ReadOption(int optionIdx)
        {
            if (optionIdx < 0 || optionIdx >= m_options.Count)
            {
                HearthstoneAccess.SilentKeys.AtEdge();
                return false;
            }

            m_curOptionIdx = optionIdx;
            var curOption = m_options[m_curOptionIdx];
            curOption.m_option.Reset();

            var firstLine = curOption.m_option.GetLine(0);
            var speech = AccessibleSpeech.MENU_OPTION(firstLine, m_curOptionIdx + 1, m_options.Count);
            Output(speech);

            if (curOption.m_onReadAction != null)
            {
                try {
                    curOption.m_onReadAction();
                } catch(Exception e) {
                                    AccessibilityUtils.LogFatalError(e);
                }
            }

            return true;
        }

        private bool SelectOption()
        {
            if (!m_isReading || m_options.Count == 0)
            {
                return false;
            }
            m_options[m_curOptionIdx].m_onClickAction();

            return true;
        }

        private bool GoBack()
        {
            if (m_goBackAction == null) {
                return false;
            }

            m_goBackAction();

            return true;
        }

        public void StartReading()
        {
            Output(m_menuName);

            if (m_options.Count == 0)
            {
                Output(LocalizedText.MENU_NO_ITEMS);
            }
            else
            {
                ReadNextOption(0);
                m_isReading = true;
            }
        }

        public void SetIndex(int index)
        {
            m_curOptionIdx = index;
        }

        public int GetIndex()
        {
            return m_curOptionIdx;
        }

        // Rewrite addition (6 December 2026, the Mercenaries lists): as AccessibleMenu's, for a menu rebuilt in place while
        // it's being used: arrows and Return work on it without reading it out
        public void ContinueSilently()
        {
            m_isReading = m_options.Count > 0;
        }

        public string GetHelp()
        {
            if (m_options.Count == 0)
            {
                return AccessibleSpeech.MENU_NO_ITEMS_HELP;
            }
            else
            {
                return AccessibleSpeech.MENU_HORIZONTAL_HELP(m_goBackAction != null);
            }
        }

        public void ReadCurrentOption()
        {
            if (m_options.Count == 0)
            {
                Output(LocalizedText.MENU_NO_ITEMS);
            }
            else
            {
                ReadNextOption(0);
                m_isReading = true;
            }
        }

        public int GetNumItems()
        {
            return m_options.Count;
        }

        public T GetOptionBeingRead()
        {
            return m_options[m_curOptionIdx].m_option;
        }
    }
}
