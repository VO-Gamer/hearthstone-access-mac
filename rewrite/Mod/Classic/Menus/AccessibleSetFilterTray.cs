using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using UnityEngine;

// Build 54's accessibility block from SetFilterTray, moved into its own class beside the game object. The code is build 54's;
// the game's private members it used are read through the properties at the top.
namespace Accessibility
{
    internal class AccessibleSetFilterTray : AccessibleUI
    {
        private static readonly AccessibleSetFilterTray s_instance = new AccessibleSetFilterTray();

        internal static AccessibleSetFilterTray Get() => s_instance;

        private SetFilterTray m_target;

        internal AccessibleSetFilterTray Attach(SetFilterTray target)
        {
            if (target != null && target != m_target)
            {
                ClassicGame.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        private PegUIElement m_hideArea => m_target.Field<PegUIElement>("m_hideArea");
        private List<SetFilterItem> m_items => m_target.Field<List<SetFilterItem>>("m_items");
        private UIBScrollable m_scroller => m_target.Field<UIBScrollable>("m_scroller");
        private bool m_shown => m_target.Field<bool>("m_shown");


	private enum State
	{
		LOADING,
		MAIN_MENU,
		READING_GROUP_ITEMS
	}

	private AccessibleMenu m_accessibleMenu;

	private AccessibleMenu m_groupedItemsMenu;

	private State m_curState;

	internal void ReadFilterTray()
	{
		if (!m_shown)
		{
			AccessibilityMgr.HideUI(this);
			return;
		}

		AccessibilityMgr.ShowUI(this);

		m_accessibleMenu = new AccessibleMenu(this, "", m_hideArea.TriggerPress);

		var rootItems = GetRootItems();
		var groupedItems = GetGroupedItems();

		// Root items (standard, wild, classic) first
		foreach (var item in rootItems)
		{
			AddItemToMenu(m_accessibleMenu, item);
		}

		// Grouped items second
		foreach (var group in groupedItems)
		{
			var groupName = group.Key;
			var groupItems = group.Value;

			m_accessibleMenu.AddOption(groupName, () => ReadGroupItems(groupItems));
		}

		ReadMainMenu();
	}

	private void AddItemToMenu(AccessibleMenu menu, SetFilterItem item)
	{
		menu.AddOption(item.Text, () => SelectItem(item), () => ReadItem(item));
	}

	private void ReadItem(SetFilterItem item)
	{
		AccessibilityUtils.CenterScrollbarAroundObject(m_scroller, item.gameObject);
	}

	private void SelectItem(SetFilterItem item)
	{
		item.TriggerRelease();
		AccessibleCollectionManager.Get().OnSelectFilterItem();
		m_hideArea.TriggerPress();
	}

	private void ReadMainMenu()
	{
		m_accessibleMenu.StartReading();
		m_curState = State.MAIN_MENU;
	}

	private void ReadGroupItems(List<SetFilterItem> groupItems)
	{
		m_groupedItemsMenu = new AccessibleMenu(this, "", ReadMainMenu);

		foreach (var item in groupItems)
		{
			AddItemToMenu(m_groupedItemsMenu, item);
		}

		m_groupedItemsMenu.StartReading();
		m_curState = State.READING_GROUP_ITEMS;
	}

	private List<SetFilterItem> GetRootItems()
	{
		var ret = new List<SetFilterItem>();

		foreach (var item in m_items)
		{
			if (item.IsHeader)
			{
				return ret;
			}
			else if (!IsActiveSetFilterItem(item))
			{
				continue;
			}

			ret.Add(item);
		}

		return ret;
	}

	private Dictionary<string, List<SetFilterItem>> GetGroupedItems()
	{
		var ret = new Dictionary<string, List<SetFilterItem>>();

		string curGroupName = null;
		var curGroupItems = new List<SetFilterItem>();

		foreach (var item in m_items)
		{
			if (!IsActiveSetFilterItem(item))
			{
				continue;
			}

			if (item.IsHeader)
			{
				// Skip root items
				if (curGroupItems.Count > 0 && curGroupName != null)
				{
					ret.Add(curGroupName, curGroupItems);
				}

				curGroupItems = new List<SetFilterItem>();
				curGroupName = item.Text;
			}
			else
			{
				curGroupItems.Add(item);
			}
		}

		if (curGroupItems.Count > 0 && curGroupName != null)
		{
			ret.Add(curGroupName, curGroupItems);
		}

		return ret;
	}

	private bool IsActiveSetFilterItem(SetFilterItem item)
	{
		UIBScrollableItem component = item.GetComponent<UIBScrollableItem>();
		if (component == null || component.m_active == UIBScrollableItem.ActiveState.Inactive ||
			(component.m_active == UIBScrollableItem.ActiveState.UseHierarchy && !item.gameObject.activeInHierarchy))
		{
			return false;
		}

		return true;
	}

	public void HandleAccessibleInput()
	{
		if (m_curState == State.MAIN_MENU)
		{
			m_accessibleMenu?.HandleAccessibleInput();
		}
		else if (m_curState == State.READING_GROUP_ITEMS)
		{
			m_groupedItemsMenu?.HandleAccessibleInput();
		}
	}

	public string GetAccessibleHelp()
	{
		if (m_curState == State.MAIN_MENU)
		{
			return m_accessibleMenu?.GetHelp();
		}
		else if (m_curState == State.READING_GROUP_ITEMS)
		{
			return m_groupedItemsMenu?.GetHelp();
		}

		return "";
	}

    }
}
