using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using UnityEngine;

// Build 54's accessibility block from ProductPage, moved into its own class beside the game object. The code is build 54's;
// the game's private members it used are read through the properties at the top.
namespace Accessibility
{
    // One per game product page; the page types build 54 extended get their own subclass. The container
    // (AccessibleProductPageContainer) is the popup that has the focus and speaks; it hands keys to the current page.
    internal class AccessibleProductPage
    {
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ProductPage, AccessibleProductPage> s_pages = new System.Runtime.CompilerServices.ConditionalWeakTable<ProductPage, AccessibleProductPage>();

        internal static AccessibleProductPage For(ProductPage page)
        {
            if (page == null)
            {
                return null;
            }
            if (!s_pages.TryGetValue(page, out var accessible))
            {
                if (page is SellableDeckProductPage)
                {
                    accessible = new AccessibleSellableDeckProductPage();
                }
                else if (page is MiniSetProductPage)
                {
                    accessible = new AccessibleMiniSetProductPage();
                }
                else
                {
                    accessible = new AccessibleProductPage();
                }
                accessible.m_target = page;
                s_pages.Add(page, accessible);
            }
            return accessible;
        }

        protected ProductPage m_target;

        protected AccessibleProductPageContainer m_container => AccessibleProductPageContainer.For(m_target.Field<ProductPageContainer>("m_container"));
        // ProductPage members build 54's code called directly
        protected ProductDataModel GetSelectedVariant() => m_target.GetSelectedVariant();
        // Rewrite fix (2 December 2026): only when the game would charge the same currency the player chose, one they own
        protected void TryBuy(int priceOption, CurrencyType offered)
        {
            if (AccessibleShopUtils.ChargesOwnedCurrency(m_target, priceOption, offered, m_container))
            {
                MenuGameExtensions.Call(m_target, "TryBuy", priceOption);
            }
        }
        protected void SelectVariant(ProductDataModel product) => m_target.SelectVariant(product);
        protected bool ShowQuantityPromptForVariant(int variantIndex) => m_target.ShowQuantityPromptForVariant(variantIndex);
        // Build 54's Open(isAccessible): only the Runestones purchase pages were opened as not accessible
        // Rewrite fix (2 December 2026): nor a chain offer's page, which build 54's shop never listed either: it buys the
        // offer showing, not the variant this reader offers prices from
        protected bool m_isAccessible => !(m_target is VirtualCurrencyMenuProductPage) && !(m_target is VirtualCurrencyPurchasePage) && !(m_target is ChainOfferPage);

        protected Hearthstone.DataModels.ProductSelectionDataModel m_productSelection => m_target.Field<Hearthstone.DataModels.ProductSelectionDataModel>("m_productSelection");

	protected enum State
	{
		LOADING,
		CHOOSING_VARIANT,
		READING_VARIANT_MENU,
		READING_VARIANT_DESCRIPTION,

		// Mini-set
		READING_CARDS,
	}

	protected State m_curState;

	private AccessibleMenu m_accessibleMenu;

	protected AccessibleMenu m_readingVariantMenu;

	private AccessibleMultilineText m_variantDescription;

	protected void BuyVariant(PriceDataModel price)
	{
		var hasEnough = AccessibleShopUtils.HasEnoughToBuyVariant(price);

		if (price.Currency == CurrencyType.GOLD)
		{
			if (!hasEnough)
			{
				AccessibilityMgr.Output(m_container, GameStrings.Get("GAMEPLAY_PlayErrors_REQ_ENOUGH_COIN"));
			}
			else
			{
				TryBuy(GetSelectedVariant().Prices.IndexOf(price), price.Currency);
			}
		}
		else if (price.Currency == CurrencyType.ROW_RUNESTONES || price.Currency == CurrencyType.CN_RUNESTONES)
		{
			if (!hasEnough)
			{
				AccessibilityMgr.Output(m_container, LocalizationUtils.Get(LocalizationKey.UI_SHOP_NOT_ENOUGH_RUNESTONES));
			}
			else
			{
				TryBuy(GetSelectedVariant().Prices.IndexOf(price), price.Currency);
			}
		}

		if (price.Currency == CurrencyType.CN_ARCANE_ORBS)
		{
			if (!hasEnough)
			{
				AccessibilityMgr.Output(m_container, LocalizationUtils.Get(LocalizationKey.UI_SHOP_NOT_ENOUGH_ARCANE_ORBS));
			}
			else
			{
				TryBuy(GetSelectedVariant().Prices.IndexOf(price), price.Currency);
			}
		}

	}

	public virtual void ReadProductPage()
	{
		if (!m_isAccessible)
		{
			return;
		}

		m_curState = State.LOADING; // Make products with no gold variants stay "loading" forever so we don't read them

		var product = m_container.Product;

		if (product.Variants.Count > 1)
		{
			ReadProductPageWithVariants(product);
			return;
		}

		if (AccessibleShopUtils.IsAvailable(product) && AccessibleShopUtils.CanVariantBeBoughtAccessibly(product))
		{
			ChooseVariant(product, false);
		}
	}

	private void ReadProductPageWithVariants(ProductDataModel product)
	{
		var availableVariants = AccessibleShopUtils.GetVariantsWhichCanBeBoughtAccessibly(product);

		if (availableVariants.Count == 0)
		{
			return;
		}

		var productName = product.Name;
		m_accessibleMenu = new AccessibleMenu(m_container, productName, () => m_container.Close());

		foreach (var variant in availableVariants)
		{
			m_accessibleMenu.AddOption(variant.VariantName, () => ChooseVariant(variant));
		}

		ReadChoosingVariantMenu();
	}

	private void ReadChoosingVariantMenu()
	{
		m_accessibleMenu.StartReading();
		m_curState = State.CHOOSING_VARIANT;
	}

	private void ChooseVariant(ProductDataModel variant, bool hasOtherVariants=true)
	{
		SelectVariant(variant);

		SetupVariantMenu(hasOtherVariants);

		ReadVariantMenu();
	}

	private void SetupVariantMenu(bool hasOtherVariants)
	{
		var variant = GetSelectedVariant();
		if (hasOtherVariants)
		{
			m_readingVariantMenu = new AccessibleMenu(m_container, "", ReadChoosingVariantMenu);
		}
		else
		{
			m_readingVariantMenu = new AccessibleMenu(m_container, variant.Name, () => m_container.Close());
		}

		SetupVariantMenuOptions();
	}

	protected virtual void SetupVariantMenuOptions()
	{
		var variant = GetSelectedVariant();

		m_readingVariantMenu.Clear();
		m_readingVariantMenu.AddOption(LocalizationUtils.Get(LocalizationKey.UI_SHOP_ITEM_READ_DESCRIPTION), () => ReadVariantDescription(variant));
		SetupPriceMenuOptions(variant);

		if (variant.ProductSupportsQuantitySelect())
		{
			m_readingVariantMenu.AddOption(GameStrings.Get("GLUE_STORE_QUANTITY_HEADLINE"), () => ShowQuantityPromptForVariant(m_productSelection.VariantIndex));
		}
	}

	protected void SetupPriceMenuOptions(ProductDataModel variant)
	{
		foreach (var price in variant.Prices)
		{
			if (AccessibleShopUtils.IsAccessibleCurrency(price.Currency))
			{
				m_readingVariantMenu.AddOption(AccessibleShopUtils.GetBuyText(price), () => BuyVariant(price));
				if (price.Amount == 0f)
				{
					break;
				}
			}
		}
	}

	protected void ReadVariantMenu()
	{
		m_readingVariantMenu.StartReading();
		m_curState = State.READING_VARIANT_MENU;
	}

	protected void ReadVariantDescription(ProductDataModel variant)
	{
		var descriptionLines = AccessibleShopUtils.CreateMultilineDescriptionForVariant(variant);

		m_variantDescription = new AccessibleMultilineText(m_container, descriptionLines);
		m_variantDescription.ReadAllLines();
		m_curState = State.READING_VARIANT_DESCRIPTION;
	}

	internal virtual void OnStorePurchaseAuthClosed(bool purchaseSuccess)
	{
		if (!m_isAccessible)
		{
			return;
		}

		if (purchaseSuccess)
		{
			ReadRemainingGold();
			ReadRemainingRunestones();
			if (ShopUtils.GetVirtualCurrencyMode() == VirtualCurrencyMode.China)
			{
				AccessibleShopUtils.ReadRemainingArcaneOrbs(m_container);
			}
		}

		if (m_curState == State.READING_VARIANT_MENU)
		{
			if (!CanBuy())
			{
				// Close container if we bought a product that we can only buy once
				m_container.Close(true);
			}
			else
			{
				ReadVariantMenu();
			}
		}
	}

	protected bool CanBuy()
	{
		return AccessibleShopUtils.IsAvailable(m_container.Product);
	}

	public virtual void HandleAccessibleInput()
	{
		if (!m_isAccessible)
		{
			return;
		}

		if (m_curState == State.CHOOSING_VARIANT)
		{
			m_accessibleMenu?.HandleAccessibleInput();
		}
		else if (m_curState == State.READING_VARIANT_MENU)
		{
			m_readingVariantMenu?.HandleAccessibleInput();
		}
		else if (m_curState == State.READING_VARIANT_DESCRIPTION)
		{
			if (AccessibleKey.BACK.IsPressed())
			{
				ReadVariantMenu();
			}
			else
			{
				m_variantDescription?.HandleAccessibleInput();
			}
		}
	}

	public virtual string GetAccessibleHelp()
	{
		if (!m_isAccessible)
		{
			return "";
		}

		if (m_curState == State.CHOOSING_VARIANT)
		{
			return m_accessibleMenu?.GetHelp();
		}
		else if (m_curState == State.READING_VARIANT_MENU)
		{
			return m_readingVariantMenu?.GetHelp();
		}
		else if (m_curState == State.READING_VARIANT_DESCRIPTION)
		{
			return AccessibleSpeech.PRESS_BACK_TO_GO_BACK;
		}

		return "";
	}

	protected void ReadRemainingGold()
	{
		AccessibleShopUtils.ReadRemainingGold(m_container);
	}

	protected void ReadRemainingRunestones()
	{
		AccessibleShopUtils.ReadRemainingRunestones(m_container);
	}

	

        // ProductPage.ShowQuantityPromptForVariant's callbacks (build 54 re-read the menu after the quantity prompt)
        internal void RereadVariantMenu()
        {
            if (m_readingVariantMenu == null)
            {
                return;
            }
            SetupVariantMenuOptions();
            m_readingVariantMenu.StartReading(false);
        }
    }
}
