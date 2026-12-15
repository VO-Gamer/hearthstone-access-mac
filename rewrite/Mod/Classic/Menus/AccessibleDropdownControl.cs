using System;
using System.Collections.Generic;
using Hearthstone.DataModels;

namespace Accessibility
{
    class AccessibleDropdownControl : AccessibleElement
    {
        private readonly DropdownControl m_dropdown;

        private Action m_onDone;

        private AccessibleMenu m_menu;

        private string m_label;

        internal AccessibleDropdownControl(AccessibleComponent parent, string label, DropdownControl dropdown, Action onDone) : base(parent)
        {
            m_dropdown = dropdown;
            m_onDone = onDone;
            m_label = label;

            SetupMenu();
        }

        private void SetupMenu()
        {
            m_menu = new AccessibleMenu(m_parent, "", OnBackPressed, true);

            var dropdown = m_dropdown;
            var labels = new List<string>();
            var items = m_dropdown.Field<List<DropdownMenuItem>>("m_items");
            foreach(var item in items)
            {
                labels.Add(item.m_text.Text);
                m_menu.AddOption(item.m_text.Text, () => SelectItem(item));
            }
            // DropdownControl.addItem: each item's text is the dropdown's text function of its value (roadmap Phase 6, log only)
            HearthstoneAccess.Beside.Compare("options", "dropdown " + m_label, labels, () => HearthstoneAccess.MenuData.DropdownItems(dropdown, items));
        }

        private void OnBackPressed()
        {
            m_dropdown.m_cancelCatcher.TriggerRelease();
            m_onDone();
        }

        private void SelectItem(DropdownMenuItem item)
        {
            item.TriggerRelease();
            m_onDone();
        }

        public void HandleInput()
        {
            m_menu?.HandleAccessibleInput();
            /*if (GlobalAccessibleMenuUtils.ReadNextIsPressed())
            {
                ReadNextItem(1);
            }
            else if (GlobalAccessibleMenuUtils.ReadPrevIsPressed())
            {
                ReadNextItem(-1);
            }
            else if (GlobalAccessibleMenuUtils.BackIsPressed() || GlobalAccessibleMenuUtils.ConfirmIsPressed())
            {
                m_onDone();
            }*/
        }

        private void ReadNextItem(int inc)
        {
            var selectedItem = GetSelectedItem();
            var curIndex = FindItemIndex(selectedItem);
            var targetIndex = curIndex + inc;
            var numItems = m_dropdown.Field<List<DropdownMenuItem>>("m_items").Count;

            if (targetIndex >= numItems)
            {
                targetIndex = curIndex;
            }
            else if (targetIndex < 0)
            {
                targetIndex = 0;
            }

            var newItem = m_dropdown.Field<List<DropdownMenuItem>>("m_items")[targetIndex];
            newItem.TriggerRelease();

            StartReading();
        }

        public void StartReading()
        {
            /*var selectedItem = GetSelectedItem();

            var curItemName = selectedItem?.m_text?.Text;
            var curItemNumber = FindItemIndex(selectedItem) + 1;
            var numItems = m_dropdown.Field<List<DropdownMenuItem>>("m_items").Count;

            AccessibilityMgr.Output(AccessibleSpeech.MENU_OPTION(curItemName, curItemNumber, numItems));*/

            var selectedItem = GetSelectedItem();
            var curItemIndex = FindItemIndex(selectedItem);
            m_menu.SetIndex(curItemIndex);
            m_menu.StartReading();
            m_dropdown.m_button.TriggerRelease();
        }

        private DropdownMenuItem GetSelectedItem()
        {
            return m_dropdown.m_selectedItem;
        }

        private int FindItemIndex(DropdownMenuItem item)
        {
            for (int i = 0; i < m_dropdown.Field<List<DropdownMenuItem>>("m_items").Count; i++)
            {
                if (m_dropdown.Field<List<DropdownMenuItem>>("m_items")[i].GetValue().Equals(item.GetValue()))
                {
                    return i;
                }
            }

            return 0;
        }

        internal string GetText()
        {
            return $"{m_label} {GetSelectedItem().m_text.Text}";
        }
    }
}
