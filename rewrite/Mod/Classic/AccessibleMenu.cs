using System;
using System.Collections.Generic;

namespace Accessibility
{
    public class AccessibleMenu : AccessibleElement
    {
            public delegate string GetTextDelegate();

        private class MenuOption
        {
            internal string m_text;
            internal GetTextDelegate m_getText;
            internal Action m_onClickAction;
            internal Action m_onReadAction;

            internal MenuOption(string text, Action onClickAction)
            {
                m_text = text;
                m_onClickAction = onClickAction;
            }

            internal MenuOption(string text, Action onClickAction, Action onReadAction)
            {
                m_text = text;
                m_onClickAction = onClickAction;
                m_onReadAction = onReadAction;
            }

            internal MenuOption(GetTextDelegate getText, Action onClickAction)
            {
                m_getText = getText;
                m_onClickAction = onClickAction;
            }
        }

        private string m_menuName;

        private List<MenuOption> m_options;

        private int m_curOptionIdx;

        private Action m_goBackAction;

        private bool m_isReading;

        private bool m_isGlobalMenu;

        private bool m_canConfirmWithSpace; // Only for local menus (e.g. emotes)

        private Dictionary<AccessibleKey, MenuOption> m_hotkeys;

        public AccessibleMenu(AccessibleComponent parent, string menuName, Action goBackAction, bool globalMenu=false, bool canConfirmWithSpace=false) : base(parent)
        {
            m_menuName = menuName;
            m_options = new List<MenuOption>();
            m_goBackAction = goBackAction;
            m_isGlobalMenu = globalMenu;
            m_canConfirmWithSpace = canConfirmWithSpace;
            m_hotkeys = new Dictionary<AccessibleKey, MenuOption>();
        }

        public void AddOption(AccessibleKey hotkey, string option, Action onClickAction)
        {
            var newOption = new MenuOption(option, onClickAction);
            m_options.Add(newOption);
            m_hotkeys.Add(hotkey, newOption);
        }

        public void AddOption(AccessibleKey hotkey, string option, Action onClickAction, Action onReadAction)
        {
            var newOption = new MenuOption(option, onClickAction, onReadAction);
            m_options.Add(newOption);
            m_hotkeys.Add(hotkey, newOption);
        }

        public void AddOption(string option, Action onClickAction)
        {
            m_options.Add(new MenuOption(option, onClickAction));
        }

        public void AddOption(GetTextDelegate option, Action onClickAction)
        {
            m_options.Add(new MenuOption(option, onClickAction));
        }

        public void AddOption(string option, Action onClickAction, Action onReadAction)
        {
            m_options.Add(new MenuOption(option, onClickAction, onReadAction));
        }

        public bool HandleAccessibleInput()
        {
            try
            {
                if (ReadNextIsPressed())
                {
                    return ReadNextOption(1);
                }
                else if (ReadPrevIsPressed())
                {
                    return ReadNextOption(-1);
                }
                else if (ReadCurIsPressed())
				{
                    return ReadNextOption(0);
				}
                else if (ReadFirstIsPressed())
				{
                    return ReadFirstOption();
				}
                else if (ReadLastIsPressed())
				{
                    return ReadLastOption();
				}
                else if (ConfirmIsPressed())
                {
                    return SelectOption();
                }
                else if (BackIsPressed())
                {
                    return GoBack();
                }
                else
				{
                    return HandleHotkeys();
				}
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }

            return false;
        }

		private bool HandleHotkeys()
		{
			foreach (var hotkey in m_hotkeys)
			{
                if (hotkey.Key.IsPressed())
				{
                    hotkey.Value.m_onClickAction();
                    return true;
				}
			}

            return false;
		}

		private bool BackIsPressed()
        {
            if (m_isGlobalMenu)
            {
                return GlobalAccessibleMenuUtils.BackIsPressed();
            }
            else
            {
                return AccessibleKey.BACK.IsPressed();
            }
        }

        private bool ConfirmIsPressed()
        {
            if (m_isGlobalMenu)
            {
                return GlobalAccessibleMenuUtils.ConfirmIsPressed();
            }
            else
            {
                if (m_canConfirmWithSpace && AccessibleKey.SPACE.IsPressed())
				{
                    return true;
				}

                return AccessibleKey.CONFIRM.IsPressed();
            }
        }

        private bool ReadPrevIsPressed()
        {
            if (m_isGlobalMenu)
            {
                return GlobalAccessibleMenuUtils.ReadPrevIsPressed();
            }
            else
            {
                return AccessibleKey.READ_PREV_MENU_OPTION.IsPressed() || AccessibleKey.READ_PREV_VALID_MENU_OPTION.IsPressed();
            }
        }

        private bool ReadCurIsPressed()
        {
            if (m_isGlobalMenu)
            {
                return AccessibleKey.READ_CUR_GLOBAL_MENU_OPTION.IsPressed();
            }
            else
            {
                return AccessibleKey.READ_CUR_MENU_OPTION.IsPressed();
            }
        }

        private bool ReadFirstIsPressed()
        {
            if (m_isGlobalMenu)
            {
                return AccessibleKey.READ_FIRST_ITEM_GLOBAL.IsPressed();
            }
            else
            {
                return AccessibleKey.READ_FIRST_ITEM.IsPressed();
            }
        }

        private bool ReadLastIsPressed()
        {
            if (m_isGlobalMenu)
            {
                return AccessibleKey.READ_LAST_ITEM_GLOBAL.IsPressed();
            }
            else
            {
                return AccessibleKey.READ_LAST_ITEM.IsPressed();
            }
        }

        private bool ReadNextIsPressed()
        {
            if (m_isGlobalMenu)
            {
                return GlobalAccessibleMenuUtils.ReadNextIsPressed();
            }
            else
            {
                return AccessibleKey.READ_NEXT_MENU_OPTION.IsPressed() || AccessibleKey.READ_NEXT_VALID_MENU_OPTION.IsPressed();
            }
        }

        private bool ReadFirstOption()
        {
            return ReadOption(0);
        }

        private bool ReadLastOption()
        {
            return ReadOption(m_options.Count - 1);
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

            var curOptionText = curOption.m_text != null ? curOption.m_text : curOption.m_getText();
            var speech = AccessibleSpeech.MENU_OPTION(curOptionText, m_curOptionIdx + 1, m_options.Count);
            Output(speech);

            if (curOption.m_onReadAction != null)
            {
                curOption.m_onReadAction();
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

        public bool GoBack()
        {
            if (m_goBackAction == null)
            {
                return false;
            }

            m_goBackAction();

            return true;
        }

		public void StartReading(bool readMenuName = true)
		{
			if (readMenuName)
			{
				Output(m_menuName);
			}

			ReadCurrentOption();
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

        // For a menu rebuilt in place while it's being used: arrows and Return work on it without reading it out
        public void ContinueSilently()
        {
            m_isReading = m_options.Count > 0;
        }

        public void SetIndex(int index)
        {
            m_curOptionIdx = index;
        }

        public int GetIndex()
        {
            return m_curOptionIdx;
        }

        internal string GetHelp()
        {
            if (m_options.Count == 0)
            {
                return AccessibleSpeech.MENU_NO_ITEMS_HELP;
            }
            else
            {
                return AccessibleSpeech.MENU_HELP(m_goBackAction != null);
            }
        }

        public int GetNumItems()
        {
            return m_options.Count;
        }

        public void Clear()
        {
            m_options.Clear();
            m_curOptionIdx = 0;
        }
    }
}
