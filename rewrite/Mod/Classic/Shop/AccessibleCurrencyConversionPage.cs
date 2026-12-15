using System;
using System.Linq;
using Hearthstone.DataModels;

// Build 54's accessibility block from CurrencyConversionPage (the shop page that turns Runestones into Arcane Orbs, the
// booster currency in China), moved into its own class (2 December 2026, the last of build 54's code to port). The page
// has no product container, so the rewrite's shop reader never saw it. Build 54's keys: Left and Right change the amount
// (said each time), Home and End go to the least and the most you can afford, Enter buys, Backspace closes. Enter only
// buys with a currency you own and only what you can afford (never real money), as in the rest of the shop.
// ClassicMenus.Frame runs Frame.
namespace Accessibility
{
    internal class AccessibleCurrencyConversionPage : AccessibleUI
    {
        private static readonly AccessibleCurrencyConversionPage s_instance = new AccessibleCurrencyConversionPage();

        private CurrencyConversionPage m_target;

        internal static void Frame()
        {
            var page = Shop.Get()?.ProductPageController?.CurrentProductPage as CurrencyConversionPage;
            if (page == null || !page.IsOpen)
            {
                if (s_instance.m_target != null)
                {
                    AccessibilityMgr.HideUI(s_instance);
                    s_instance.m_target = null;
                }
                return;
            }
            if (page != s_instance.m_target)
            {
                s_instance.m_target = page;
                s_instance.Read();
            }
        }

        private int MaxAffordable => m_target.Field<int>("m_maxAffordable");

        private int Selected => m_target.Field<int>("m_selectedQuantity");

        private void Read()
        {
            AccessibilityMgr.ShowUI(this);
            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.UI_SHOP_CURRENCY_CONVERSION_PAGE_MAX_AMOUNT, MaxAffordable));
            AccessibilityMgr.Output(this, GetAccessibleHelp());
        }

        private void Increment(int delta)
        {
            MenuGameExtensions.Call(m_target, "IncrementQuantity", delta);
            AccessibilityMgr.Output(this, Selected.ToString());
        }

        private void Buy()
        {
            // Rewrite fix (2 December 2026): checked the product's first price, while the game charges the selected
            // variant's; the same for this page today, but the check is now on what's actually charged
            if (!AccessibleShopUtils.ChargesOwnedCurrency(m_target, 0, null, this))
            {
                return;
            }
            if (MaxAffordable <= 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_SHOP_NOT_ENOUGH_RUNESTONES));
                return;
            }
            MenuGameExtensions.Call(m_target, "TryBuy", 0);
        }

        private void Close()
        {
            AccessibilityMgr.HideUI(this);
            m_target.Close();
        }

        public void HandleAccessibleInput()
        {
            if (m_target == null)
            {
                return;
            }
            if (AccessibleKey.GLOBAL_LEFT.IsPressed())
            {
                Increment(-1);
            }
            else if (AccessibleKey.GLOBAL_RIGHT.IsPressed())
            {
                Increment(1);
            }
            else if (AccessibleKey.READ_FIRST_ITEM.IsPressed())
            {
                Increment(-Selected);
            }
            else if (AccessibleKey.READ_LAST_ITEM.IsPressed())
            {
                Increment(MaxAffordable);
            }
            else if (AccessibleKey.GLOBAL_BACK.IsPressed())
            {
                Close();
            }
            else if (AccessibleKey.GLOBAL_CONFIRM.IsPressed())
            {
                Buy();
            }
        }

        public string GetAccessibleHelp()
        {
            return AccessibleSpeechUtils.CombineSentences(LocalizationUtils.Get(LocalizationKey.UI_SHOP_CURRENCY_CONVERSION_PAGE_HELP), LocalizedText.GLOBAL_PRESS_ENTER_TO_CONFIRM_OR_BACKSPACE_TO_CANCEL);
        }
    }
}
