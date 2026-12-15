using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using UnityEngine;

// Build 54's accessibility block from SellableDeckProductPage, moved into its own class beside the game object. The code is build 54's;
// the game's private members it used are read through the properties at the top.
namespace Accessibility
{
    internal class AccessibleSellableDeckProductPage : AccessibleProductPage
    {
        private SellableDeckProductPage Page => (SellableDeckProductPage)m_target;

        private ShopCardList m_cardList => Page.Field<ShopCardList>("m_cardList");
        private UIBScrollable m_scrollbar => Page.Field<UIBScrollable>("m_scrollbar");


	private AccessibleListOfItems<AccessibleCollectibleCard> m_accessibleCards;

	protected override void SetupVariantMenuOptions()
	{
		var variant = m_productSelection.Variant;

		m_readingVariantMenu.AddOption(LocalizationUtils.Get(LocalizationKey.UI_SHOP_ITEM_READ_DESCRIPTION), () => ReadVariantDescription(variant));
		m_readingVariantMenu.AddOption(LocalizationUtils.Get(LocalizationKey.UI_SHOP_READ_CARDS), () => ReadCards());
		SetupPriceMenuOptions(variant);
	}

	private void ReadCards()
	{
		var cardTiles = m_cardList.Field<Hearthstone.DataModels.MiniSetDetailsDataModel>("m_dataModel").CardTiles;

		var accessibleCards = new List<AccessibleCollectibleCard>(cardTiles.Count);

		foreach (var card in cardTiles)
        {
			var cardId = card.CardId;
			var cardQty = card.Count;
			var entityDef = DefLoader.Get().GetEntityDef(cardId);
			var cardRecord = GameUtils.GetCardRecord(cardId);
			var collectibleCard = CardVariants.NewCard(cardRecord, entityDef, TAG_PREMIUM.NORMAL);
			if (collectibleCard == null)
			{
				continue;
			}
			collectibleCard.OwnedCount = cardQty;
			var accessibleCollectibleCard = new AccessibleCollectibleCard(m_container, collectibleCard, true, true);

			accessibleCards.Add(accessibleCollectibleCard);
        }

		m_accessibleCards = new AccessibleListOfItems<AccessibleCollectibleCard>(m_container, accessibleCards);
		m_accessibleCards.StartReading();
		m_curState = State.READING_CARDS;
	}

	public override void HandleAccessibleInput()
	{
		if (m_curState == State.READING_CARDS)
		{
			if (AccessibleKey.BACK.IsPressed())
			{
				ReadVariantMenu();
			}
			else
			{
				var curTile = m_scrollbar.Field<List<UIBScrollableItem>>("m_scrollableItems")[m_accessibleCards.GetItemBeingReadIndex()];
				if (m_accessibleCards.HandleAccessibleInput())
				{
					AccessibilityUtils.CenterScrollbarAroundObject(m_scrollbar, curTile.gameObject);
				}
				AccessibleInputMgr.MoveMouseTo(curTile);
			}
		}
		else
		{
			base.HandleAccessibleInput();
		}
	}

	public override string GetAccessibleHelp()
	{
		if (m_curState == State.READING_CARDS)
		{
			return LocalizationUtils.Get(LocalizationKey.UI_SHOP_READ_CARDS_HELP);
		}
		else
		{
			return base.GetAccessibleHelp();
		}
	}

	
    }
}
