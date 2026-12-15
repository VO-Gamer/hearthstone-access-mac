using System;
using Accessibility;
using Hearthstone.Store;

namespace HearthstoneAccess
{
    // Roadmap Phase 5: the shop from the game's data, beside build 54's readers, read only: nothing here presses or
    // buys anything (ARCHITECTURE.md section 21, rule 6 still decides every purchase). The main shop's pages already
    // read ProductDataModel, PriceDataModel and the shop's own models; what build 54 still reads from drawn text is the
    // adventure store's two price labels, compared here with the prices AdventureStore draws them from (Beside.Value).
    // The purchase popup's texts (StorePurchaseAuth) are game strings the game sets directly, left as they are.
    internal static class ShopData
    {
        // AdventureStore.SetUpBuyButtons: the wing's gold price, or "N/A"
        internal static string AdventureGoldPrice(Store store)
        {
            if (!(store is AdventureStore))
            {
                return null;
            }
            var bundle = store.Field<ProductInfo>("m_bundle");
            return bundle != null && bundle.TryGetVCPrice(CurrencyType.GOLD, out var price)
                ? price.ToString()
                : GameStrings.Get("GLUE_STORE_PRODUCT_PRICE_NA");
        }

        // AdventureStore.RefreshBuyFullAdventureButton: "Buy the whole adventure" and its price in runestones, arcane
        // orbs or real money, cleaned as build 54's reader cleans the button's text
        internal static string AdventureFullPrice(Store store)
        {
            if (!(store is AdventureStore adventure))
            {
                return null;
            }
            var bundle = adventure.Field<ProductInfo>("m_fullAdventureBundle");
            if (bundle != null && !StoreManager.Get().CanBuyBundle(bundle))
            {
                bundle = null;
            }
            string price = null;
            if (bundle != null)
            {
                var currency = bundle.GetFirstNonGoldVirtualCurrencyPriceType();
                if (currency != CurrencyType.NONE && bundle.TryGetVCPrice(currency, out var amount))
                {
                    switch (currency)
                    {
                        case CurrencyType.CN_RUNESTONES:
                        case CurrencyType.ROW_RUNESTONES:
                            price = GameStrings.Format("GLUE_SHOP_PRICE_RUNESTONES", amount);
                            break;
                        case CurrencyType.CN_ARCANE_ORBS:
                            price = GameStrings.Format("GLUE_SHOP_PRICE_ARCANE_ORBS", amount);
                            break;
                    }
                }
                else if (bundle.TryGetRMPriceInfo(out var real))
                {
                    price = real.CurrentPrice.DisplayPrice;
                }
            }
            if (price == null)
            {
                return "";
            }
            var text = GameStrings.Get("GLUE_STORE_DUNGEON_BUTTON_TEXT") + "\n" + GameStrings.Format("GLUE_STORE_DUNGEON_BUTTON_COST_TEXT", bundle.Items?.Count, price);
            return Game.GameBinding.CleanText(text);
        }
    }
}
