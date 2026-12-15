using System;
using System.Collections.Generic;
using System.Linq;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // The menus of the Mercenaries screens (rewrite, 6 December 2026, testers' report: Mercenaries used "a different
    // navigation style than the rest of the game"). Build 54's Mercenaries screens (a Mac port addition) made every list a
    // menu you move through with up and down. The rest of the game does that for places and commands only; choosing one
    // of several things (a deck, a chapter, a treasure, a quest) is a list you move through with left and right, where up
    // and down read the thing's details a line at a time. Mercenaries now does the same: new MercenariesMenu(...) is a
    // menu of places and commands (up and down, as before), MercenariesMenu.Choice(...) a choice (left and right; each
    // thing says its name first and its details on the lines after it, in the same words as before).
    internal class MercenariesMenu
    {
        private readonly AccessibleComponent m_parent;

        private readonly AccessibleMenu m_upDown;

        private readonly AccessibleHorizontalMenu<AccessibleMultilineText> m_leftRight;

        private readonly ByRoleList m_byRole;

        internal MercenariesMenu(AccessibleComponent parent, string name, Action goBack)
        {
            m_parent = parent;
            m_upDown = new AccessibleMenu(parent, name, goBack);
        }

        private MercenariesMenu(AccessibleComponent parent, AccessibleHorizontalMenu<AccessibleMultilineText> leftRight)
        {
            m_parent = parent;
            m_leftRight = leftRight;
        }

        internal static MercenariesMenu Choice(AccessibleComponent parent, string name, Action goBack)
        {
            return new MercenariesMenu(parent, new AccessibleHorizontalMenu<AccessibleMultilineText>(parent, name, goBack));
        }

        private MercenariesMenu(AccessibleComponent parent, ByRoleList byRole)
        {
            m_parent = parent;
            m_byRole = byRole;
        }

        // A list of mercenaries by role (testers, 12 December 2026: "the old way"): each mercenary is said whole, in one
        // line, as before 6 December; Left and Right move between mercenaries, Up and Down go through the roles (Protector,
        // Fighter, Caster: the game's own grouping; no "All roles", the player's choice, 12 December 2026). Enter and Backspace as in every list.
        internal static MercenariesMenu ByRole(AccessibleComponent parent, string name, Action goBack)
        {
            return new MercenariesMenu(parent, new ByRoleList(parent, name, goBack, true));
        }

        // The same for bounties and teams (the player's choice, 12 December 2026): each one said whole, in one line;
        // Left and Right between them, Up and Down say the one you're on again
        internal static MercenariesMenu Whole(AccessibleComponent parent, string name, Action goBack)
        {
            return new MercenariesMenu(parent, new ByRoleList(parent, name, goBack, false));
        }

        // A mercenary in a list by role: its lines are said together
        internal void AddMercenary(string role, List<string> lines, Action onClick)
        {
            var text = AccessibleSpeechUtils.CombineLines(lines.FindAll(line => !string.IsNullOrEmpty(line)));
            if (m_byRole != null)
            {
                m_byRole.Add(role, text, onClick);
            }
            else
            {
                AddOption(lines, onClick);
            }
        }

        // A command, or a thing said in one line
        internal void AddOption(string text, Action onClick)
        {
            if (m_upDown != null)
            {
                m_upDown.AddOption(text, onClick);
            }
            else if (m_byRole != null)
            {
                m_byRole.Add(null, text, onClick);
            }
            else
            {
                AddOption(new List<string> { text }, onClick);
            }
        }

        // A thing: its name, then its details (in a menu of commands, all of it in one line, as before)
        internal void AddOption(List<string> lines, Action onClick)
        {
            var shown = lines.FindAll(line => !string.IsNullOrEmpty(line));
            if (m_byRole != null)
            {
                m_byRole.Add(null, AccessibleSpeechUtils.CombineLines(shown), onClick);
                return;
            }
            if (m_upDown != null)
            {
                m_upDown.AddOption(AccessibleSpeechUtils.CombineLines(shown), onClick);
                return;
            }
            if (shown.Count == 0)
            {
                shown.Add("");
            }
            m_leftRight.AddOption(new AccessibleMultilineText(m_parent, shown), onClick);
        }

        internal bool HandleAccessibleInput()
        {
            if (m_byRole != null) return m_byRole.HandleAccessibleInput();
            return m_upDown != null ? m_upDown.HandleAccessibleInput() : m_leftRight.HandleAccessibleInput();
        }

        internal void StartReading()
        {
            if (m_byRole != null)
            {
                m_byRole.StartReading();
            }
            else if (m_upDown != null)
            {
                m_upDown.StartReading();
            }
            else
            {
                m_leftRight.StartReading();
            }
        }

        internal int GetIndex()
        {
            if (m_byRole != null) return m_byRole.GetIndex();
            return m_upDown != null ? m_upDown.GetIndex() : m_leftRight.GetIndex();
        }

        internal void SetIndex(int index)
        {
            if (m_byRole != null)
            {
                m_byRole.SetIndex(index);
                return;
            }
            index = Math.Max(0, Math.Min(index, GetNumItems() - 1));
            if (m_upDown != null)
            {
                m_upDown.SetIndex(index);
            }
            else
            {
                m_leftRight.SetIndex(index);
            }
        }

        // For a menu rebuilt in place while it's being used: the keys work on it without reading it out
        internal void ContinueSilently()
        {
            if (m_byRole != null)
            {
                m_byRole.ContinueSilently();
            }
            else if (m_upDown != null)
            {
                m_upDown.ContinueSilently();
            }
            else
            {
                m_leftRight.ContinueSilently();
            }
        }

        internal int GetNumItems()
        {
            if (m_byRole != null) return m_byRole.Count;
            return m_upDown != null ? m_upDown.GetNumItems() : m_leftRight.GetNumItems();
        }

        internal string GetHelp()
        {
            if (m_byRole != null) return m_byRole.GetHelp();
            return m_upDown != null ? m_upDown.GetHelp() : m_leftRight.GetHelp();
        }

        // The list by role. Its place (GetIndex) is the role and the mercenary together, so a list rebuilt in place
        // (something on screen changed) stays on the same role.
        private class ByRoleList : AccessibleElement
        {
            private class Item
            {
                internal string Role;
                internal string Text;
                internal Action OnClick;
            }

            private class Group
            {
                internal string Name;
                internal readonly List<Item> Items = new List<Item>();
            }

            private readonly string m_name;
            private readonly Action m_goBack;
            private readonly bool m_roles;
            private readonly List<Item> m_all = new List<Item>();
            private readonly List<Group> m_groups = new List<Group>();
            private int m_group;
            private int m_item;
            private bool m_reading;

            internal ByRoleList(AccessibleComponent parent, string name, Action goBack, bool roles) : base(parent)
            {
                m_name = name;
                m_goBack = goBack;
                m_roles = roles;
                m_groups.Add(new Group());
            }

            internal int Count => m_all.Count;

            // role: null or empty for an item with no role (a tutorial line, a mercenary with no role), which is in
            // every role's list, in its place. With no roles at all, one list of everything.
            internal void Add(string role, string text, Action onClick)
            {
                m_all.Add(new Item { Role = role, Text = text, OnClick = onClick });
                m_groups.Clear();
                var roles = m_roles ? m_all.Select(i => i.Role).Where(r => !string.IsNullOrEmpty(r)).Distinct()
                    .OrderBy(RoleOrder).ToList() : new List<string>(); // the game's order, whatever order they come in
                if (roles.Count == 0)
                {
                    var all = new Group();
                    all.Items.AddRange(m_all);
                    m_groups.Add(all);
                    return;
                }
                foreach (var r in roles)
                {
                    var group = new Group { Name = r };
                    group.Items.AddRange(m_all.Where(i => i.Role == r || string.IsNullOrEmpty(i.Role)));
                    m_groups.Add(group);
                }
            }

            private static int RoleOrder(string name)
            {
                if (name == MercenariesAccessibilityUtils.GetRoleName(TAG_ROLE.TANK)) return 0;
                if (name == MercenariesAccessibilityUtils.GetRoleName(TAG_ROLE.FIGHTER)) return 1;
                if (name == MercenariesAccessibilityUtils.GetRoleName(TAG_ROLE.CASTER)) return 2;
                return 3;
            }

            private List<Item> Items => m_groups[m_group].Items;

            internal bool HandleAccessibleInput()
            {
                if (AccessibleKey.READ_NEXT_ITEM.IsPressed())
                {
                    return ReadItem(m_item + 1);
                }
                if (AccessibleKey.READ_PREV_ITEM.IsPressed())
                {
                    return ReadItem(m_item - 1);
                }
                if (AccessibleKey.READ_FIRST_ITEM.IsPressed())
                {
                    return ReadItem(0);
                }
                if (AccessibleKey.READ_LAST_ITEM.IsPressed())
                {
                    return ReadItem(Items.Count - 1);
                }
                if (AccessibleKey.READ_NEXT_LINE.IsPressed())
                {
                    return ChangeGroup(1);
                }
                if (AccessibleKey.READ_PREV_LINE.IsPressed())
                {
                    return ChangeGroup(-1);
                }
                if (AccessibleKey.CONFIRM.IsPressed())
                {
                    if (!m_reading || m_item < 0 || m_item >= Items.Count)
                    {
                        return false;
                    }
                    Items[m_item].OnClick?.Invoke();
                    return true;
                }
                if (AccessibleKey.BACK.IsPressed() && m_goBack != null)
                {
                    m_goBack();
                    return true;
                }
                return false;
            }

            private bool ReadItem(int index)
            {
                if (index < 0 || index >= Items.Count)
                {
                    HearthstoneAccess.SilentKeys.AtEdge();
                    return false;
                }
                m_item = index;
                Output(AccessibleSpeech.MENU_OPTION(Items[m_item].Text, m_item + 1, Items.Count));
                return true;
            }

            // Round and round the roles; a role with no mercenaries in this list isn't there
            private bool ChangeGroup(int step)
            {
                if (m_groups.Count < 2)
                {
                    // Nothing to switch to (a list of bounties or teams, or mercenaries all of one role): the one
                    // you're on again
                    return m_reading && ReadItem(Math.Max(0, m_item));
                }
                m_group = (m_group + step + m_groups.Count) % m_groups.Count;
                Output(m_groups[m_group].Name);
                m_item = -1;
                ReadItem(0);
                return true;
            }

            internal void StartReading()
            {
                Output(m_name);
                if (Count == 0)
                {
                    Output(LocalizedText.MENU_NO_ITEMS);
                    return;
                }
                m_group = 0;
                m_item = -1;
                if (m_groups[0].Name != null)
                {
                    Output(m_groups[0].Name); // the list starts on the first role, so you know which you're hearing
                }
                ReadItem(0);
                m_reading = true;
            }

            internal int GetIndex() => m_group * 10000 + Math.Max(0, m_item);

            internal void SetIndex(int index)
            {
                m_group = Math.Min(index / 10000, m_groups.Count - 1);
                m_item = Math.Max(0, Math.Min(index % 10000, Items.Count - 1));
            }

            internal void ContinueSilently()
            {
                m_reading = Count > 0;
            }

            internal string GetHelp()
            {
                if (Count == 0)
                {
                    return AccessibleSpeech.MENU_NO_ITEMS_HELP;
                }
                if (!m_roles)
                {
                    return AccessibleSpeech.MENU_HORIZONTAL_HELP(m_goBack != null);
                }
                return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BY_ROLE_HELP", "Use the left and right arrow keys to move between mercenaries. Use the up and down arrow keys to change the role. Press {0} to select. Press {1} to go back", AccessibleKey.CONFIRM, AccessibleKey.BACK);
            }
        }
    }
}
