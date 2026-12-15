using System;
using System.Collections.Generic;
using Hearthstone.BlackMarket;
using Hearthstone.DataModels;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // The Black Market (new in the rewrite; build 54's game didn't have it): the event, your event currency, and its
    // items. Buying sends what the item popup's confirmation sends, and only with the event currency, which is earned by
    // playing: nothing here opens the shop or spends money. Haggling isn't offered.
    internal class AccessibleBlackMarket : AccessibleScreen
    {
        private static readonly AccessibleBlackMarket s_instance = new AccessibleBlackMarket();

        internal static AccessibleBlackMarket Get() => s_instance;

        private BlackMarketDisplay m_display;
        private AccessibleMenu m_menu;
        private BlackMarketItemDataModel m_pending;
        private string m_signature;
        private float m_nextPoll;

        // An item bought, said when its count goes up
        private int m_boughtId;
        private int m_boughtCountBefore;

        private static BlackMarketDisplay s_shown;

        // Each frame: the market becomes the screen once its page is up
        internal static void Frame()
        {
            var scenes = SceneMgr.Get();
            if (scenes == null || scenes.GetMode() != SceneMgr.Mode.BLACK_MARKET)
            {
                s_shown = null;
                return;
            }
            if (s_shown != null || scenes.IsTransitioning())
            {
                return;
            }
            var display = UnityEngine.Object.FindFirstObjectByType<BlackMarketDisplay>();
            if (display != null && display.Field<bool>("m_mainPageInitialized"))
            {
                s_shown = display;
                AccessibilityMgr.SetScreen(s_instance.Attach(display));
            }
        }

        private AccessibleBlackMarket Attach(BlackMarketDisplay display)
        {
            m_display = display;
            m_menu = null;
            m_pending = null;
            m_boughtId = 0;
            return this;
        }

        private static BlackMarketDataModel Data => BlackMarketEventManager.Get()?.MainPageDataModel;

        private static long Balance()
        {
            Blizzard.T5.Services.ServiceManager.TryGet<CurrencyManager>(out var currencies);
            return currencies != null && currencies.IsBalanceAvailable(CurrencyType.BMEC) ? currencies.GetBalance(CurrencyType.BMEC) : 0;
        }

        private string Signature()
        {
            var data = Data;
            if (data?.Items == null)
            {
                return "";
            }
            var parts = new List<string> { data.IsClosed.ToString(), Balance().ToString() };
            foreach (var item in data.Items)
            {
                parts.Add($"{item.ItemAssetId}{item.SinglePrice?.Amount}{item.ItemStock}{item.PurchasedCount}{item.IsLocked}");
            }
            return string.Join("|", parts);
        }

        private void BuildMenu()
        {
            m_pending = null;
            var data = Data;
            m_menu = new AccessibleMenu(this, string.IsNullOrEmpty(data?.Name) ? GameStrings.Get("GLUE_TOOLTIP_BUTTON_BLACK_MARKET_HEADLINE") : data.Name, Close);
            m_signature = Signature();
            if (data == null)
            {
                m_menu.AddOption(LocalizedText.GLOBAL_LOADING, () => { });
                return;
            }
            var info = new List<string> { Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_BALANCE", "You have {0} to spend", Balance()) };
            if (!string.IsNullOrEmpty(data.TimeRemainingText)) info.Add(data.TimeRemainingText);
            if (!string.IsNullOrEmpty(data.TotalPurchaseText)) info.Add(data.TotalPurchaseText);
            if (!string.IsNullOrEmpty(data.DailyEarnCapText)) info.Add(data.DailyEarnCapText);
            m_menu.AddOption(AccessibleSpeechUtils.CombineLines(info), () => { });
            if (data.IsClosed)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_CLOSED", "The market is closed"), () => { });
            }
            else if (data.Items != null)
            {
                foreach (var item in data.Items)
                {
                    var it = item;
                    m_menu.AddOption(Describe(it), () => Buy(it));
                }
            }
            if (!string.IsNullOrEmpty(data.NextItemRefreshText)) m_menu.AddOption(data.NextItemRefreshText, () => { });
            if (!string.IsNullOrEmpty(data.NextPriceRefreshText)) m_menu.AddOption(data.NextPriceRefreshText, () => { });
            m_menu.AddOption(GameStrings.Get("GLOBAL_BUTTON_CLOSE"), Close);
        }

        private string Describe(BlackMarketItemDataModel item)
        {
            var parts = new List<string> { string.IsNullOrEmpty(item.DisplayName) ? item.RewardList?.Description ?? Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_ITEM", "Item") : item.DisplayName };
            if (item.SinglePrice != null)
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_COSTS", "costs {0}", (int)item.SinglePrice.Amount));
            }
            if (!string.IsNullOrEmpty(item.PriceAdjustmentText)) parts.Add(item.PriceAdjustmentText);
            if (!string.IsNullOrEmpty(item.ItemStockText)) parts.Add(item.ItemStockText);
            if (item.IsLocked) parts.Add(Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_LOCKED", "locked"));
            if (!string.IsNullOrEmpty(item.Description)) parts.Add(item.Description);
            if (item.RewardList?.Items != null)
            {
                var rewards = new List<string>();
                foreach (var reward in item.RewardList.Items)
                {
                    var line = new AccessibleRewardItemDataModel(this, reward).GetLine(0);
                    if (!string.IsNullOrEmpty(line)) rewards.Add(line);
                }
                if (rewards.Count > 0) parts.Add(Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_CONTAINS", "contains {0}", string.Join(", ", rewards)));
            }
            return AccessibleSpeechUtils.CombineLines(parts);
        }

        private void Buy(BlackMarketItemDataModel item)
        {
            var manager = BlackMarketEventManager.Get();
            int price = (int)(item.SinglePrice?.Amount ?? -1f);
            // The item popup's checks, and only ever the event currency
            if (manager == null || item.ItemAssetId <= 0 || price < 0 || item.IsLocked || manager.IsRewardPopupPending ||
                (item.SinglePrice != null && item.SinglePrice.Currency != CurrencyType.BMEC))
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_CANT_BUY", "You can't buy this right now"));
                return;
            }
            if (item.ItemStock != BlackMarketEventManager.UnlimitedItemStock && item.ItemStock < 1)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_SOLD_OUT", "Sold out"));
                return;
            }
            if (Balance() < price)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_NEEDS", "Needs {0}, you have {1}", price, Balance()));
                return;
            }
            if (m_pending != item)
            {
                m_pending = item;
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_CONFIRM_BUY", "Buy {0} for {1}? Press Enter again to confirm.", item.DisplayName, price));
                return;
            }
            m_pending = null;
            AccessibilityUtils.LogDebug($"[MacDiag] Black Market buy {item.ItemAssetId} for {price}");
            m_boughtId = item.ItemAssetId;
            m_boughtCountBefore = item.PurchasedCount;
            manager.RequestPurchaseItem(item.ItemAssetId, BlackMarketEventManager.DefaultPurchaseQuantity, price * BlackMarketEventManager.DefaultPurchaseQuantity);
            AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_BUYING", "Buying"));
        }

        private void Close() => ClassicGame.PressOnce(this, () => MenuGameExtensions.Call(m_display, "OnCloseRequested"));

        public void HandleInput()
        {
            if (m_display == null)
            {
                return;
            }
            if (m_menu == null)
            {
                BuildMenu();
                m_menu.StartReading();
            }
            else if (Time.realtimeSinceStartup >= m_nextPoll)
            {
                m_nextPoll = Time.realtimeSinceStartup + 0.5f;
                CheckBought();
                if (Signature() != m_signature)
                {
                    // Rebuilt in place: keep the place and keep Enter working
                    int keep = m_menu.GetIndex();
                    BuildMenu();
                    m_menu.SetIndex(Math.Max(0, Math.Min(keep, m_menu.GetNumItems() - 1)));
                    m_menu.ContinueSilently();
                }
            }
            m_menu?.HandleAccessibleInput();
        }

        private void CheckBought()
        {
            if (m_boughtId == 0 || Data?.Items == null)
            {
                return;
            }
            foreach (var item in Data.Items)
            {
                if (item.ItemAssetId == m_boughtId && item.PurchasedCount > m_boughtCountBefore)
                {
                    AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BLACKMARKET_BOUGHT", "Bought {0}", item.DisplayName));
                    m_boughtId = 0;
                }
            }
        }

        public string GetHelp() => m_menu?.GetHelp() ?? "";

        public void OnGainedFocus()
        {
            if (m_display == null)
            {
                return;
            }
            BuildMenu();
            m_menu.StartReading();
        }
    }
}
