using Blizzard.T5.Services;
using Hearthstone.DataModels;
using Hearthstone.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Accessibility
{
	class AccessibleShopUtils
	{
		internal static bool IsAccessibleCurrency(CurrencyType currency)
		{
			return currency == CurrencyType.GOLD || currency == CurrencyType.ROW_RUNESTONES || currency == CurrencyType.CN_RUNESTONES || currency == CurrencyType.CN_ARCANE_ORBS;
		}

		// Rewrite addition (2 December 2026): the price ProductPage.TryBuy(priceOption) will actually charge on this page,
		// found the way TryBuy finds it (the selected variant's own unchanged copy, GetImmutableVariant, at that index).
		// The mod's menus offer prices from the selected variant as it's shown, so a buy goes ahead only when this
		// price is in the same currency, and one bought with what the player owns. Null when it can't be known, which
		// includes a page that buys its own way (a TryBuy of its own: ChainOfferPage charges the offer showing).
		internal static PriceDataModel PriceTryBuyCharges(ProductPage page, int priceOption)
		{
			try
			{
				if (page == null || priceOption < 0)
				{
					return null;
				}
				var tryBuy = ClassicGame.FindMethod(page.GetType(), "TryBuy", 1);
				if (tryBuy == null || tryBuy.DeclaringType != typeof(ProductPage))
				{
					return null;
				}
				var selected = page.GetSelectedVariant();
				if (selected == null)
				{
					return null;
				}
				var prices = (MenuGameExtensions.Call(page, "GetImmutableVariant", selected) as ProductDataModel)?.Prices;
				return prices != null && priceOption < prices.Count ? prices[priceOption] : null;
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogDebug("Finding the price a purchase charges failed: " + e.Message);
				return null;
			}
		}

		// Whether TryBuy(priceOption) would charge in a currency the player owns (the one offered, when given); says why
		// not when it wouldn't
		internal static bool ChargesOwnedCurrency(ProductPage page, int priceOption, CurrencyType? offered, AccessibleComponent speaker)
		{
			var charged = PriceTryBuyCharges(page, priceOption);
			if (charged != null && (offered == null || charged.Currency == offered.Value) && IsAccessibleCurrency(charged.Currency))
			{
				return true;
			}
			HearthstoneAccess.ModLog.Info($"shop: not buying on {page?.GetType().Name}: offered {(offered?.ToString() ?? "any owned currency")} at {priceOption}, the game would charge {(charged != null ? charged.Currency.ToString() : "an unknown price")}");
			AccessibilityMgr.Output(speaker, HearthstoneAccess.Core.Text.Get("ACCESSIBILITY_REWRITE_SHOP_PRICE_UNSURE", "Not bought: Hearthstone Access couldn't confirm the price is in gold, Runestones or Arcane Orbs"));
			return false;
		}

		internal static bool CanProductOrVariantsBeBoughtAccessibly(ProductDataModel dataModel)
		{
			var prices = dataModel.Prices;
			var variants = dataModel.Variants;

			if (HasAccessiblePrice(prices))
			{
				return true;
			}

			if (variants != null)
			{
				foreach (var variant in variants)
				{
					if (HasAccessiblePrice(variant.Prices))
					{
						return true;
					}
				}
			}

			return false;
		}

		internal static bool CanVariantBeBoughtAccessibly(ProductDataModel dataModel)
		{
			var prices = dataModel.Prices;

			return HasAccessiblePrice(prices);
		}

		internal static bool CanBeBoughtAccessibly(ShopSlot slot)
		{
			if (!IsAvailable(slot))
			{
				return false;
			}

			var dataModel = slot.BrowserButtonDataModel?.DisplayProduct;

			if (dataModel == null)
			{
				return false;
			}

			return CanProductOrVariantsBeBoughtAccessibly(dataModel);
		}

		internal static List<ShopSlot> FilterSlotsWhichCanBeBoughtAccessibly(List<ShopSlot> slots)
		{
			var ret = new List<ShopSlot>();

			foreach (var slot in slots)
			{
				if (CanBeBoughtAccessibly(slot))
				{
					ret.Add(slot);
				}
			}

			return ret;
		}

		internal static string GetBuyText(PriceDataModel price)
		{
			var cost = Mathf.RoundToInt(price.Amount);
			if (cost == 0)
			{
				return LocalizationUtils.Get(LocalizationKey.UI_SHOP_ITEM_GET_FOR_FREE);
			}
			else if (price.Currency == CurrencyType.GOLD)
			{
				return LocalizationUtils.Format(LocalizationKey.UI_SHOP_ITEM_BUY_FOR_N_GOLD, cost);
			}
			else if (price.Currency == CurrencyType.ROW_RUNESTONES || price.Currency == CurrencyType.CN_RUNESTONES)
			{
				return LocalizationUtils.Format(LocalizationKey.UI_SHOP_ITEM_BUY_FOR_N_RUNESTONES, cost);
			}
			else if (price.Currency == CurrencyType.CN_ARCANE_ORBS)
			{
				return LocalizationUtils.Format(LocalizationKey.UI_SHOP_ITEM_BUY_FOR_N_ARCANE_ORBS, cost);
			}
			else
			{
				return "";
			}
		}

		internal static bool IsAvailable(ShopSlot slot)
		{
			return IsAvailable(slot.BrowserButtonDataModel.DisplayProduct);
		}

		internal static bool IsAvailable(ProductDataModel dataModel)
		{
			return dataModel?.Availability == ProductAvailability.CAN_PURCHASE;
		}

	private static bool HasAccessiblePrice(DataModelList<PriceDataModel> prices)
	{
		foreach (var price in prices)
		{
			if (IsAccessibleCurrency(price.Currency))
			{
				return true;
			}
		}
		return false;
	}

		internal static List<ProductDataModel> GetVariantsWhichCanBeBoughtAccessibly(ProductDataModel product)
		{
			var ret = new List<ProductDataModel>();

			foreach (var variant in product.Variants)
			{
				if (IsAvailable(variant) && CanVariantBeBoughtAccessibly(variant))
				{
					ret.Add(variant);
				}
			}

			return ret;
		}

		internal static List<string> CreateMultilineDescriptionForVariant(ProductDataModel variant)
		{
			var ret = new List<string>();

			AccessibleCardUtils.AddLineIfExists(variant.DescriptionHeader, ret);

			if (variant.Description != null)
			{
				var descLines = variant.Description.Split('•');

				if (descLines != null)
				{
					foreach (var line in descLines)
					{
						if (line.Length > 0)
						{
							ret.Add(line);
						}
					}
				}
			}

			return ret;
		}

		internal static long GetGoldBalance()
		{
			return ServiceManager.Get<CurrencyManager>().GetBalance(CurrencyType.GOLD);
		}

		internal static long GetRunestoneBalance()
		{
			var currency = ShopUtils.GetVirtualCurrencyMode() == VirtualCurrencyMode.China ? CurrencyType.CN_RUNESTONES : CurrencyType.ROW_RUNESTONES;
			return ServiceManager.Get<CurrencyManager>().GetBalance(currency);
		}

		internal static long GetArcaneOrbBalance()
		{
			return ServiceManager.Get<CurrencyManager>().GetBalance(CurrencyType.CN_ARCANE_ORBS);
		}

		internal static bool HasEnoughToBuyVariant(PriceDataModel price)
		{
			return ShopUtils.GetDeficit(price) == 0;
		}

		internal static void ReadGold(AccessibleComponent speaker)
		{
			var gold = GetGoldBalance();
			AccessibilityMgr.Output(speaker, LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_GOLD, gold));
		}

		internal static void ReadRunestones(AccessibleComponent speaker)
		{
			var runestones = GetRunestoneBalance();
			AccessibilityMgr.Output(speaker, LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_RUNESTONES, runestones));
		}

				internal static void ReadArcaneOrbs(AccessibleComponent speaker)
		{
			var orbs = GetArcaneOrbBalance();
			AccessibilityMgr.Output(speaker, LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_ARCANE_ORBS, orbs));
		}


		internal static void ReadRemainingGold(AccessibleComponent speaker)
		{
			var gold = GetGoldBalance();
			AccessibilityMgr.Output(speaker, LocalizationUtils.Format(LocalizationKey.UI_SHOP_PURCHASE_COMPLETE_GOLD_REMAINING, gold));
		}

		internal static void ReadRemainingRunestones(AccessibleComponent speaker)
		{
			var runestones = GetRunestoneBalance();
			AccessibilityMgr.Output(speaker, LocalizationUtils.Format(LocalizationKey.UI_SHOP_PURCHASE_COMPLETE_RUNESTONES_REMAINING, runestones));
		}

		internal static void ReadRemainingArcaneOrbs(AccessibleComponent speaker)
		{
			var orbs = GetArcaneOrbBalance();
			AccessibilityMgr.Output(speaker, LocalizationUtils.Format(LocalizationKey.UI_SHOP_PURCHASE_COMPLETE_ARCANE_ORBS_REMAINING, orbs));
		}
	}
}
