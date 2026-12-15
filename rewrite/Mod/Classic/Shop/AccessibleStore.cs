using System;
using Hearthstone.DataModels;
using Hearthstone.Store;
using Hearthstone.UI;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

// Build 54's accessibility block from Store (the older purchase popup: an adventure's wings or its whole book), moved
// into its own class (2 December 2026, the last of build 54's code to port). Hearthstone 37.2 no longer opens the Arena's
// (ArenaStore): Arena runs take Tavern Tickets, bought on the shop's ticket page, which the shop reader reads. Build 54
// read the product's title and description as the popup opened, then a menu of the buy buttons you can use. The
// rewrite offers gold, and Runestones for a wing or the whole adventure when you already have enough (StoreRunestones),
// each after a confirmation; real money never (build 54 listed every enabled button, the money one included). Backspace
// goes back. The Tavern Brawl entry (TavernBrawlStore) has its own reader. ClassicMenus.Frame runs Frame.
namespace Accessibility
{
    internal class AccessibleStore : AccessibleUI
    {
        private static readonly AccessibleStore s_instance = new AccessibleStore();

        private Store m_target;
        private AccessibleMenu m_menu;
        private string m_signature;

        internal static void Frame()
        {
            Store store = null;
            try
            {
                store = StoreManager.Get()?.GetCurrentStore() as Store;
            }
            catch (Exception)
            {
                // No store manager yet
            }
            // Build 54 read it once it was shown with no dialog over it
            bool open = store != null && !(store is TavernBrawlStore) && store.IsOpen() && DialogManager.Get()?.ShowingDialog() != true;
            if (!open)
            {
                if (s_instance.m_target != null)
                {
                    AccessibilityMgr.HideUI(s_instance);
                    s_instance.m_target = null;
                    s_instance.m_signature = null;
                }
                return;
            }
            s_instance.Watch(store);
        }

        private string GoldState() => MenuGameExtensions.Call(m_target, "GetGoldButtonState")?.ToString();

        private UIBButton GoldButton => m_target.m_buyWithGoldButton;

        private bool GoldShown => GoldButton != null && GoldButton.gameObject.activeInHierarchy;

        // Rewrite addition: Runestones for an adventure's wing (the game's Runestones button) and for the whole adventure
        // (its Full Adventure button, when that's priced in Runestones rather than money)
        private AdventureStore Adventure => m_target as AdventureStore;

        private ProductInfo WingBundle() => Adventure != null ? m_target.Field<ProductInfo>("m_bundle") : null;

        private ProductInfo FullBundle() => Adventure != null ? m_target.Field<ProductInfo>("m_fullAdventureBundle") : null;

        private string RunestonesState() => MenuGameExtensions.Call(m_target, "GetVCButtonState")?.ToString();

        private UIBButton RunestonesButton => m_target.m_buyWithVCButton;

        private bool RunestonesShown => RunestonesButton != null && RunestonesButton.gameObject.activeInHierarchy;

        private UIBButton FullButton => Adventure?.m_BuyDungeonButton;

        private bool FullShown => FullButton != null && FullButton.gameObject.activeInHierarchy && FullButton.IsEnabled();

        // The wing's Runestones price while the game offers it (enabled, or short of Runestones), else null
        private PriceDataModel WingRunestones()
        {
            if (Adventure == null || !RunestonesShown)
            {
                return null;
            }
            var state = RunestonesState();
            return state == "ENABLED" || state == "DISABLED_NOT_ENOUGH_VC" ? StoreRunestones.Price(WingBundle()) : null;
        }

        private PriceDataModel FullRunestones() => Adventure != null && FullShown ? StoreRunestones.Price(FullBundle()) : null;

        private string Signature() => $"{GoldState()}|{GoldShown}|{(GoldShown ? GoldButton.GetText() : "")}" +
            (Adventure != null ? $"|{RunestonesShown}|{RunestonesState()}|{StoreRunestones.Key(WingBundle())}|{FullShown}|{StoreRunestones.Key(FullBundle())}" : "");

        // Read as it opens, and again when what can be bought changes (the popup fills in after it opens)
        private void Watch(Store store)
        {
            bool first = store != m_target;
            if (first)
            {
                m_target = store;
                m_signature = null;
            }
            var signature = Signature();
            if (signature == m_signature)
            {
                return;
            }
            m_signature = signature;
            AccessibilityMgr.ShowUI(this);
            if (first)
            {
                var product = m_target.GetComponentInParent<WidgetTemplate>()?.GetDataModel<ProductDataModel>();
                if (product != null)
                {
                    AccessibilityMgr.Output(this, product.DescriptionHeader);
                    AccessibilityMgr.Output(this, product.FlavorText);
                }
            }
            BuildMenu();
        }

        private void BuildMenu()
        {
            m_menu = new AccessibleMenu(this, "", Back);
            if (GoldShown && GoldState() == "ENABLED")
            {
                // Build 54's words: the button's headline ("Buy with Gold") and what it says (the price)
                var price = GoldButton.GetText();
                var store = m_target;
                HearthstoneAccess.Beside.Value("adventure store", "gold price", price, () => HearthstoneAccess.ShopData.AdventureGoldPrice(store)); // roadmap Phase 5, log only
                string label = GameStrings.Get("GLUE_STORE_GOLD_BUTTON_TOOLTIP_HEADLINE") + " " + price;
                m_menu.AddOption(label, () => ConfirmGold(label));
            }
            else if (GoldShown && GoldState() == "DISABLED_NOT_ENOUGH_GOLD")
            {
                m_menu.AddOption(GameStrings.Get("GLUE_STORE_FAIL_NOT_ENOUGH_GOLD"), () => { });
            }
            var wing = WingRunestones();
            if (wing != null)
            {
                string label = LocalizationUtils.Format(LocalizationKey.UI_SHOP_ITEM_BUY_FOR_N_RUNESTONES, StoreRunestones.Amount(wing));
                AddRunestones(label, wing, WingBundle, () => RunestonesShown && RunestonesState() == "ENABLED", () => RunestonesButton.TriggerRelease());
            }
            var full = FullRunestones();
            if (full != null)
            {
                // The game's own words on the button ("Full Adventure (4 wings 2,000 Runestones)")
                string label = HearthstoneAccess.Game.GameBinding.CleanText(FullButton.GetText());
                var adventure = m_target;
                HearthstoneAccess.Beside.Value("adventure store", "full adventure price", label, () => HearthstoneAccess.ShopData.AdventureFullPrice(adventure)); // roadmap Phase 5, log only
                if (string.IsNullOrWhiteSpace(label))
                {
                    label = GameStrings.Get("GLUE_STORE_DUNGEON_BUTTON_TEXT") + " " + LocalizationUtils.Format(LocalizationKey.UI_SHOP_ITEM_BUY_FOR_N_RUNESTONES, StoreRunestones.Amount(full));
                }
                AddRunestones(label, full, FullBundle, () => FullShown, () => FullButton.TriggerRelease());
            }
            m_menu.AddOption(LocalizedText.SCREEN_GO_BACK, Back);
            m_menu.StartReading();
        }

        private void ConfirmGold(string label)
        {
            var confirm = new AccessibleMenu(this, Text.Get("ACCESSIBILITY_REWRITE_SHOP_CONFIRM_PURCHASE", "{0}?", label), BuildMenu);
            confirm.AddOption(Text.Get("ACCESSIBILITY_REWRITE_SHOP_YES_SPEND_GOLD", "Yes, spend the gold"), () =>
            {
                if (GoldShown && GoldState() == "ENABLED")
                {
                    GoldButton.TriggerRelease();
                }
            });
            confirm.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_NO", "No"), BuildMenu);
            m_menu = confirm;
            m_menu.StartReading();
        }

        // A Runestones option: offered to buy (after a confirmation) only when what you have covers the price; otherwise
        // it says you don't have enough, and nothing is pressed
        private void AddRunestones(string label, PriceDataModel price, Func<ProductInfo> bundle, Func<bool> buttonReady, Action press)
        {
            if (StoreRunestones.Covered(price) && buttonReady())
            {
                m_menu.AddOption(label, () => ConfirmRunestones(label, price, bundle, buttonReady, press));
            }
            else
            {
                m_menu.AddOption(label, () => AccessibilityMgr.Output(this, GameStrings.Get("GLUE_STORE_FAIL_NOT_ENOUGH_RUNESTONES")));
            }
        }

        private void ConfirmRunestones(string label, PriceDataModel offered, Func<ProductInfo> bundle, Func<bool> buttonReady, Action press)
        {
            var confirm = new AccessibleMenu(this, Text.Get("ACCESSIBILITY_REWRITE_SHOP_CONFIRM_PURCHASE", "{0}?", label), BuildMenu);
            confirm.AddOption(Text.Get("ACCESSIBILITY_REWRITE_SHOP_YES_SPEND_RUNESTONES", "Yes, spend the Runestones"), () =>
            {
                // Checked again the moment before the game's button: the same price, still covered by what you have
                if (buttonReady() && StoreRunestones.StillCovered(bundle(), offered, this))
                {
                    press();
                }
            });
            confirm.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_NO", "No"), BuildMenu);
            m_menu = confirm;
            m_menu.StartReading();
        }

        // Build 54's back (the store's own back handler, which the adventure and Arena stores put on the game's
        // navigation); the test purchase screen has none, so it's closed directly
        private void Back()
        {
            if (m_target is AdventurePurchaseScreen)
            {
                m_target.Close();
                return;
            }
            Navigation.GoBack();
        }

        public void HandleAccessibleInput()
        {
            if (m_target == null)
            {
                return;
            }
            m_menu?.HandleAccessibleInput();
        }

        public string GetAccessibleHelp() => m_menu?.GetHelp() ?? "";
    }
}
