using System;
using System.Linq;
using Blizzard.T5.Services;
using Hearthstone.DataModels;
using Hearthstone.Store;

// Rewrite addition (2 December 2026, player request: "Add it, and to any other screen that has this left out"): paying
// with Runestones on the older purchase popups built on Store, the ones with a Runestones button of their own: the
// Tavern Brawl entry (TavernBrawlStore) and an adventure's wing or whole adventure (AdventureStore). The shop, the
// Treasures and the collection's hero skins already took Runestones; the Black Market takes only its own currency, and
// the Arena's ticket popup (ArenaStore) no longer opens.
//
// Why the mod checks the balance itself: the game keeps its Runestones button on when the balance is short
// (Store.DetermineBuyButtonState says ENABLED while Runestones can be bought; TavernBrawlStore always enables it). Pressed
// then, PurchaseManager plans a purchase of Runestones first (TryGetPrerequisitePurchase), which asks "Not enough
// Runestones! Get more?" and opens the shop page that sells them for money. As in the shop, the mod offers Runestones only
// when the balance already covers the price the game will charge, by the game's own test for that plan
// (ShopUtils.GetDeficit), checks again just before pressing the game's button, and never offers real money.
namespace Accessibility
{
    internal static class StoreRunestones
    {
        internal static bool IsRunestones(CurrencyType currency) => currency == CurrencyType.ROW_RUNESTONES || currency == CurrencyType.CN_RUNESTONES;

        // The price Store.FireBuyWithVirtualCurrencyEvent charges for this bundle (its first currency other than gold,
        // found in the product's prices the same way), when that currency is Runestones; null otherwise or when it
        // can't be known
        internal static PriceDataModel Price(ProductInfo bundle)
        {
            try
            {
                if (bundle == null)
                {
                    return null;
                }
                var currency = bundle.GetFirstNonGoldVirtualCurrencyPriceType();
                if (!IsRunestones(currency) || !ShopUtils.IsVirtualCurrencyEnabled() || !ShopUtils.IsVirtualCurrencyTypeEnabled(currency))
                {
                    return null;
                }
                if (!ServiceManager.TryGet<IProductDataService>(out var service))
                {
                    return null;
                }
                var product = service.GetProductDataModel(bundle.Id.Value);
                var price = product?.Prices?.FirstOrDefault(p => p.Currency == currency);
                return price != null && price.Amount > 0f ? price : null;
            }
            catch (Exception e)
            {
                HearthstoneAccess.ModLog.Error("store: couldn't read the Runestones price: " + e.Message);
                return null;
            }
        }

        // What you have covers the price, so the game would plan no purchase of Runestones first
        internal static bool Covered(PriceDataModel price)
        {
            try
            {
                return price != null && IsRunestones(price.Currency) && ShopUtils.GetDeficit(price) <= 0;
            }
            catch (Exception e)
            {
                HearthstoneAccess.ModLog.Error("store: couldn't check the Runestones balance: " + e.Message);
                return false;
            }
        }

        internal static long Amount(PriceDataModel price) => price != null ? (long)Math.Round(price.Amount) : 0;

        // For noticing a change of price or balance while the popup is open
        internal static string Key(ProductInfo bundle)
        {
            var price = Price(bundle);
            return price == null ? "" : $"{price.Currency}:{Amount(price)}:{Covered(price)}";
        }

        // Checked again as the game's button is about to be pressed: the price offered, in the same currency, and still
        // covered. Says why not when it isn't.
        internal static bool StillCovered(ProductInfo bundle, PriceDataModel offered, AccessibleComponent speaker)
        {
            var now = Price(bundle);
            if (now == null || offered == null || now.Currency != offered.Currency || Amount(now) != Amount(offered))
            {
                HearthstoneAccess.ModLog.Info($"store: not buying with Runestones: the price changed or can't be read ({(now == null ? "none" : now.Currency + " " + Amount(now))})");
                AccessibilityMgr.Output(speaker, HearthstoneAccess.Core.Text.Get("ACCESSIBILITY_REWRITE_SHOP_PRICE_UNSURE", "Not bought: Hearthstone Access couldn't confirm the price is in gold, Runestones or Arcane Orbs"));
                return false;
            }
            if (!Covered(now))
            {
                AccessibilityMgr.Output(speaker, GameStrings.Get("GLUE_STORE_FAIL_NOT_ENOUGH_RUNESTONES"));
                return false;
            }
            return true;
        }
    }
}
