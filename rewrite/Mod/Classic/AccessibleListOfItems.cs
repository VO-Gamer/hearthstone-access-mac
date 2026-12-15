using System;
using System.Collections.Generic;

namespace Accessibility
{
    class AccessibleListOfItems<T> : AccessibleElement where T : AccessibleItem
    {
        private List<T> m_items;

        private int m_curItemIdx;

        private T m_curItem;

        private string m_noItemsTextOverride; // Useful for e.g. no results when searching collection where the message may be dynamic

        private int m_countOverride = -1; // For scrolling lists where not all items might be available at a given moment.

        internal int Count => m_countOverride == -1 ? m_items.Count : m_countOverride;

        internal List<T> Items => m_items;

        public Action TabAction;

        public Action ShiftTabAction;

        public Action HomeAction;

        public Action EndAction;

        public delegate void OnReadItemDelegate(T item);

        public OnReadItemDelegate onReadItem;

        public delegate int GetItemIndexDelegate(T item);

        public GetItemIndexDelegate getItemIndex;

        private Action m_goBackAction = null;

        internal AccessibleListOfItems(AccessibleComponent parent, List<T> items, string noItemsTextOverride = null) : base(parent)
        {
            m_items = items;
            m_noItemsTextOverride = noItemsTextOverride;
        }

        internal void SetGoBackAction(Action a)
        {
            m_goBackAction = a;
        }

        internal void SetCountOverride(int countOverride)
        {
            m_countOverride = countOverride;
        }

        internal bool HandleAccessibleInput()
        {
            if (AccessibleKey.BACK.IsPressed() && m_goBackAction != null)
            {
                m_goBackAction();
            }
            else if (AccessibleKey.READ_NEXT_VALID_ITEM.IsPressed())
            {
                if (TabAction != null) TabAction();
            }
            else if (AccessibleKey.READ_PREV_VALID_ITEM.IsPressed())
            {
                if (ShiftTabAction != null) ShiftTabAction();
            }
            if (m_items.Count == 0 && m_noItemsTextOverride != null)
            {
                // TODO: Refactor this list to do this properly
                return HandleAccessibleInputForEmptyList();
            }

            if (!IsReading())
            {
                return false;
            }

            if (AccessibleKey.READ_NEXT_ITEM.IsPressed())
            {
                return ReadNextItem(1);
            }
            else if (AccessibleKey.READ_PREV_ITEM.IsPressed())
            {
                return ReadNextItem(-1);
            }
            else if (AccessibleKey.READ_FIRST_ITEM.IsPressed())
            {
                if (HomeAction != null)
                {
                    HomeAction();
                }
                else
                {
                    ReadFromTop();
                }
                return true;
            }
            else if (AccessibleKey.READ_LAST_ITEM.IsPressed())
            {
                if (EndAction != null)
                {
                    EndAction();
                }
                else
                {
                    ReadFromBottom();
                }
                return true;
            }
            else if (m_curItem != null && m_curItem.HandleAccessibleInput())
            {
                return true;
            }
            else if (AccessibleKey.READ_NEXT_VALID_ITEM.IsPressed())
            {
                if (TabAction == null) return ReadNextItem(1, true);
            }
            else if (AccessibleKey.READ_PREV_VALID_ITEM.IsPressed())
            {
                if (ShiftTabAction == null) return ReadNextItem(-1, true);
            }
            return false;
        }

        private bool HandleAccessibleInputForEmptyList()
        {
            if (AccessibleKey.READ_PREV_ITEM.IsPressed() || AccessibleKey.READ_NEXT_ITEM.IsPressed() ||
                AccessibleKey.READ_PREV_VALID_ITEM.IsPressed() || AccessibleKey.READ_NEXT_VALID_ITEM.IsPressed() ||
                AccessibleKey.READ_FIRST_ITEM.IsPressed() || AccessibleKey.READ_LAST_ITEM.IsPressed() ||
                AccessibleKey.READ_PREV_LINE.IsPressed() || AccessibleKey.READ_NEXT_LINE.IsPressed() ||
                AccessibleKey.READ_CUR_LINE.IsPressed() || AccessibleKey.READ_TO_END.IsPressed())
            {
                OutputNoItems();
            }

            return false;
        }

        private int GetDisplayIndex()
        {
            if (getItemIndex != null)
            {
                return getItemIndex(m_curItem);
            }
            return m_curItemIdx + 1;
        }

        internal bool ReadNextItem(int inc, bool wrapAround = false)
        {
            int nextItemIdx = m_curItemIdx + inc;

            if (nextItemIdx < 0 || nextItemIdx >= m_items.Count)
            {
                if (wrapAround && m_items.Count > 0)
                {
                    nextItemIdx = inc < 0 ? m_items.Count - 1 : 0;
                }
                else
                {
                    HearthstoneAccess.SilentKeys.AtEdge();
                    return false;
                }
            }

            m_curItemIdx = nextItemIdx;
            m_curItem = m_items[m_curItemIdx];
            m_curItem.Reset();
            var line = m_curItem.GetLine(0);
            if (line.Length > 0)
            {
                Output(AccessibleSpeech.MENU_OPTION(line, GetDisplayIndex(), Count));
            }

            if (onReadItem != null)
            {
                onReadItem(m_curItem);
            }

            return true;
        }

        internal bool IsReading()
        {
            return m_curItem != null;
        }

        internal void StartReading()
        {
            if (m_items.Count == 0)
            {
                OutputNoItems();
            }
            else
            {
                ReadNextItem(0);
            }
        }

        private void OutputNoItems()
        {
            if (m_noItemsTextOverride != null)
            {
                Output(m_noItemsTextOverride);
            }
            else
            {
                Output(LocalizedText.MENU_NO_ITEMS);
            }
        }

        private void ReadFromTop()
        {
            m_curItemIdx = 0;
            StartReading();
        }

        private void ReadFromBottom()
        {
            StartReadingFromIndex(m_items.Count - 1);
        }

        internal void StartReadingFromIndex(int startingIndex)
        {
            m_curItemIdx = Math.Max(0, Math.Min(startingIndex, m_items.Count - 1));
            StartReading();
        }

        internal void StartReadingReverse()
        {
            ReadFromBottom();
        }

        internal T GetItemBeingRead()
        {
            return m_curItemIdx >= 0 && m_curItemIdx < m_items.Count ? m_items[m_curItemIdx] : null;
        }

        internal int GetItemBeingReadIndex()
        {
            return m_curItemIdx;
        }

        internal string GetHelp(bool hasBackButton)
        {
            if (m_items.Count == 0)
            {
                return AccessibleSpeech.MENU_NO_ITEMS_HELP;
            }
            else
            {
                return AccessibleSpeech.MENU_HORIZONTAL_HELP(hasBackButton);
            }
        }

        internal void UpdateItems(List<T> items, bool preserveFocus = false)
        {
            var lastItemBeingRead = m_curItem;
            m_items = items;

            if (items.Count == 0)
            {
                m_curItemIdx = 0;
                m_curItem = null;
                return;
            }
            m_curItemIdx = Math.Max(0, Math.Min(m_curItemIdx, items.Count - 1));

            if (lastItemBeingRead != null)
            {
                if (preserveFocus)
                {
                    var newIdx = m_items.IndexOf(lastItemBeingRead);
                    m_curItemIdx = newIdx >= 0 ? newIdx : 0;
                }
                m_curItem = m_items[m_curItemIdx];
            }
        }

        internal void RemoveItem(T item)
        {
            var newItems = new List<T>();

            foreach (var i in m_items)
            {
                if (i != item)
                {
                    newItems.Add(i);
                }
            }

            UpdateItems(newItems);
        }
    }
}
