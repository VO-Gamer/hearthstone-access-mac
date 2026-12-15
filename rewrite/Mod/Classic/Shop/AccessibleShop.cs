using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using UnityEngine;

// Build 54's accessibility block from Shop, moved into its own class beside the game object. The code is build 54's;
// the game's private members it used are read through the properties at the top.
namespace Accessibility
{
    internal class AccessibleShop : AccessibleUI
    {
        private static readonly AccessibleShop s_instance = new AccessibleShop();

        internal static AccessibleShop Get() => s_instance;

        private Shop m_target;

        internal AccessibleShop Attach(Shop target)
        {
            if (target != null && target != m_target)
            {
                if (m_target != null)
                {
                    m_target.OnClosed -= OnGameShopClosed;
                }
                // A new shop object: whatever was being read in the old one is over (so this one is read when it opens)
                m_readingShop = false;
                m_shopSession++;
                ClassicGame.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        private ShopBrowser m_browser => m_target.Field<ShopBrowser>("m_browser");
        private ProductPageController m_productPageController => m_target.Field<ProductPageController>("m_productPageController");
        private Hearthstone.DataModels.ShopDataModel m_shopData => m_target.Field<Hearthstone.DataModels.ShopDataModel>("m_shopData");
        private ShopTabController m_shopTabController => m_target.Field<ShopTabController>("m_shopTabController");

	private enum AccessibleState
	{
		LOADING,
		MAIN_MENU,
		SUB_TAB_MENU,
		PRODUCT_MENU
	}

	private AccessibleState m_curState;
	private AccessibleMenu m_mainMenu;
	private AccessibleMenu m_subTabMenu;
	private AccessibleMenu m_productMenu;

	private int m_curTabIdx, m_curSubTabIdx;
	private bool m_readingShop;
	private int m_shopSession;
	private int m_tabChange;
	internal bool m_productPageOpened;

	internal IEnumerator OnShopOpened()
	{
		if (m_readingShop)
		{
			yield break;
		}
		var shop = m_target;
		int session = ++m_shopSession;
		m_readingShop = true;
		shop.OnClosed += OnGameShopClosed;
		AccessibilityMgr.ShowUI(this);
		m_wasFocused = true;
		AccessibilityMgr.Output(this, LocalizedText.GLOBAL_LOADING);
		AccessibilityMgr.Output(this, LocalizedText.GLOBAL_PLEASE_WAIT);
		m_curState = AccessibleState.LOADING;
		m_readAgainAt = -1f;
		yield return WaitForBrowser(shop, session);

		if (IsCurrentShop(shop, session))
		{
			m_curTabIdx = m_shopTabController.ActiveTabIndex;
			m_curSubTabIdx = m_shopTabController.ActiveSubTabIndex;
			ReadShop();
		}
	}

	private bool IsCurrentShop(Shop shop, int session)
	{
		return shop != null && shop == m_target && shop.IsOpen() && m_shopSession == session;
	}

	private IEnumerator WaitForBrowser(Shop shop, int session)
	{
		while (IsCurrentShop(shop, session) && (!shop.IsBrowserReady || shop.IsBrowserDirty))
		{
			yield return null;
		}
	}

	private void ReadShop()
    {
        m_mainMenu = new AccessibleMenu(this, "", () => m_target.Close(true));
        m_mainMenu.AddOption(LocalizationUtils.Get(LocalizationKey.UI_SHOP_READ_GOLD), () => AccessibleShopUtils.ReadGold(this));
        m_mainMenu.AddOption(LocalizationUtils.Get(LocalizationKey.UI_SHOP_READ_RUNESTONES), () => AccessibleShopUtils.ReadRunestones(this));
		if (ShopUtils.GetVirtualCurrencyMode() == VirtualCurrencyMode.China)
		{
			m_mainMenu.AddOption(LocalizationUtils.Get(LocalizationKey.UI_SHOP_READ_ARCANE_ORBS), () => AccessibleShopUtils.ReadArcaneOrbs(this));
		}

        foreach (var tab in m_shopTabController.Field<List<ShopTab>>("m_tabs"))
        {
			if (tab == null || tab.CurrentData == null)
			{
				continue;
			}

            if (tab.CurrentData.Id != ShopGameExtensions.GetVcTabId())
            {
                m_mainMenu.AddOption(GameStrings.Get(tab.CurrentData.Name), () => TryActivateTab(tab));
            }
        }

		if (ShopUtils.GetVirtualCurrencyMode() == VirtualCurrencyMode.China)
		{
			m_mainMenu.AddOption(GameStrings.Get("GLUE_SHOP_CONVERT_TO_ARCANE_ORBS_HEADER"), OpenArcaneOrbConversionPage);
		}

        ReadMainMenu();
    }

    private void ReadMainMenu()
    {
        m_curState = AccessibleState.MAIN_MENU;
        m_readAgainAt = -1f;
        m_mainMenu.StartReading();
    }

    private void TryActivateTab(ShopTab tab)
	{
		if (tab.CurrentData.Id == m_shopData.CurrentTab.Id)
		{
			ReadCurrentTab();
		}
		else if (tab.CurrentData.Locked)
		{
			tab.GetBlockedReasonText(out var title, out var body);
			AccessibilityMgr.Output(this, body);
		}
		else
        {
            ActivateTab(tab);
        }
    }

	private void TryActivateSubTab(ShopSubTab tab)
	{
		if (tab.CurrentData.Id == m_shopData.CurrentSubTab.Id)
		{
			ReadProducts();
		}
		else
		{
			ActivateTab(tab);
		}
	}

    private static void ActivateTab(ShopTabBase tab)
    {
        Clickable clickable = tab.GetComponentInChildren<Clickable>();
        clickable.PegUIElement().TriggerPress();
        clickable.PegUIElement().TriggerRelease();
    }

	private void OpenArcaneOrbConversionPage()
	{
		if (AccessibleShopUtils.GetRunestoneBalance() == 0)
		{
			AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_SHOP_NOT_ENOUGH_RUNESTONES));
			return;
		}
		m_productPageController.OpenBoosterCurrencyPurchase();
	}

    private void ReadCurrentTab()
	{
		if (m_shopTabController.GetNumberOfActiveSubTabs() > 1)
		{
			ReadSubTabs();
		}
		else
		{
			ReadProducts();
		}
	}

	private void ReadSubTabs()
    {
        m_subTabMenu = new AccessibleMenu(this, "", ReadMainMenu);
        for (int i = 0; i < m_shopTabController.GetNumberOfActiveSubTabs(); i++)
        {
            var tab = m_shopTabController.Field<List<ShopSubTab>>("m_subTabs")[i];
			if (tab == null)
			{
				continue;
			}

            m_subTabMenu.AddOption(tab.CurrentData.Name, () => TryActivateSubTab(tab));
        }
        ReadSubTabMenu();
    }

    private void ReadSubTabMenu()
    {
        m_curState = AccessibleState.SUB_TAB_MENU;
        m_readAgainAt = -1f;
        m_subTabMenu.StartReading();
    }

	private void ReadProducts()
	{
		var slots = new List<ShopSlot>();
		foreach (var section in m_browser.GetActiveSections())
		{
			if (section.ProductSectionData.IsChainOfferSection)
			{
				// Not supported RN.
				continue;
			}
			slots.AddRange(section.GetActiveSlots());
		}
		slots = AccessibleShopUtils.FilterSlotsWhichCanBeBoughtAccessibly(slots);

		m_productMenu = new AccessibleMenu(this, "", BackFromProductMenu);
		foreach (var slot in slots)
		{
			m_productMenu.AddOption(slot.BrowserButtonDataModel.DisplayText, slot.ClickOpen);
		}
		m_curState = AccessibleState.PRODUCT_MENU;
		m_readAgainAt = -1f;
		m_productMenu.StartReading();
	}

	private void BackFromProductMenu()
	{
		if (m_shopTabController.GetNumberOfActiveSubTabs() <= 1)
		{
			ReadMainMenu();
		}
		else
		{
			ReadSubTabMenu();
		}
	}

	internal IEnumerator A11yOnTabChanged(int tabIdx, int subTabIdx)
	{
		if (!m_readingShop || m_mainMenu == null || !AccessibilityMgr.IsCurrentlyFocused(this)
			|| (m_curState != AccessibleState.LOADING && m_curTabIdx == tabIdx && m_curSubTabIdx == subTabIdx))
		{
			yield break;
		}
		var shop = m_target;
		int session = m_shopSession;
		int change = ++m_tabChange;
		if (m_curState != AccessibleState.LOADING)
		{
			m_stateBeforeTabChange = m_curState;
		}
		m_curState = AccessibleState.LOADING;
		m_readAgainAt = -1f;
		yield return WaitForBrowser(shop, session);
		if (!IsCurrentShop(shop, session) || change != m_tabChange)
		{
			yield break;
		}
		if (m_curTabIdx != tabIdx)
		{
			ReadCurrentTab();
		}
		else if (m_curSubTabIdx != subTabIdx)
		{
			ReadProducts();
		}
		else
		{
			m_curState = m_stateBeforeTabChange;
		}
		m_curTabIdx = tabIdx;
		m_curSubTabIdx = subTabIdx;
	}

	// Rewrite fix (5 December 2026, player report: "Mod froze when buying from shop"): after a purchase, the reward
	// popups (the hero set, then its card back) close back onto the shop's product list, which build 54 didn't read
	// again. With one product left, Up and Down said nothing at the list's ends, so the shop seemed frozen. When the
	// shop gets the keys back from another reader, the option you're on is read again, a moment later so that a
	// popup coming straight after (the second reward) isn't talked over.
	private bool m_wasFocused;
	private float m_readAgainAt = -1f;
	private AccessibleState m_stateBeforeTabChange;

	internal static void Frame() => s_instance.WatchFocus();

	private void WatchFocus()
	{
		if (m_target == null || !m_target.IsOpen())
		{
			OnGameShopClosed(null);
			return;
		}
		bool focused = AccessibilityMgr.IsCurrentlyFocused(this) && AccessibilityMgr.HasFocusedUI;
		if (!focused)
		{
			m_readAgainAt = -1f;
		}
		else if (!m_wasFocused)
		{
			m_readAgainAt = Time.realtimeSinceStartup + 0.4f;
		}
		else if (m_readAgainAt > 0f && Time.realtimeSinceStartup >= m_readAgainAt)
		{
			m_readAgainAt = -1f;
			ReadWhereYouAre();
		}
		m_wasFocused = focused;
	}

	private void OnGameShopClosed(StoreClosedArgs args)
	{
		if (!m_readingShop)
		{
			return;
		}
		if (m_target != null)
		{
			m_target.OnClosed -= OnGameShopClosed;
		}
		m_readingShop = false;
		m_shopSession++;
		m_mainMenu = null;
		m_productPageOpened = false;
		m_wasFocused = false;
		m_readAgainAt = -1f;
		AccessibilityMgr.HideUI(this);
	}

	private void ReadWhereYouAre()
	{
		HearthstoneAccess.ModLog.Info($"shop: keys back from another reader, reading {m_curState} again");
		switch (m_curState)
		{
			case AccessibleState.MAIN_MENU:
				m_mainMenu?.StartReading();
				break;
			case AccessibleState.SUB_TAB_MENU:
				m_subTabMenu?.StartReading();
				break;
			case AccessibleState.PRODUCT_MENU:
				m_productMenu?.StartReading();
				break;
		}
	}

	internal void OnProductPageClosed(bool regenerateMenu)
	{
		if (!m_productPageOpened)
		{
			return;
		}
		m_productPageOpened = false;
		if (!m_readingShop || m_target == null || !m_target.IsOpen())
		{
			return;
		}
		// Read here already: no second reading when the shop gets the keys back
		m_wasFocused = true;
		m_readAgainAt = -1f;
		if (regenerateMenu)
		{
			ReadProducts();
		}
		else
		{
			m_productMenu?.StartReading();
		}
	}

    public void HandleAccessibleInput()
    {
        switch (m_curState)
		{
			case AccessibleState.MAIN_MENU:
			m_mainMenu.HandleAccessibleInput();
			break;
			case AccessibleState.SUB_TAB_MENU:
			m_subTabMenu.HandleAccessibleInput();
			break;
			case AccessibleState.PRODUCT_MENU:
			m_productMenu.HandleAccessibleInput();
			break;
			default:
			return;
		}
    }

    public string GetAccessibleHelp()
    {
        // Rewrite fix (2 December 2026): build 54 threw NotImplementedException here, so F1 in the shop's menus said
        // nothing; the help of the menu that's showing is given instead (as on the Tavern Brawl screen)
        switch (m_curState)
        {
            case AccessibleState.MAIN_MENU:
                return m_mainMenu?.GetHelp() ?? "";
            case AccessibleState.SUB_TAB_MENU:
                return m_subTabMenu?.GetHelp() ?? "";
            case AccessibleState.PRODUCT_MENU:
                return m_productMenu?.GetHelp() ?? "";
            default:
                return LocalizedText.GLOBAL_PLEASE_WAIT;
        }
    }
	
    }
}
