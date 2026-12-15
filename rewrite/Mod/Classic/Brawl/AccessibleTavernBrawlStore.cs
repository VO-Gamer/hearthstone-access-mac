using System;
using Hearthstone.DataModels;
using Hearthstone.Store;
using Text = HearthstoneAccess.Core.Text;

// Rewrite addition (22 November 2026): the entry screen of a brawl you have to sign up for (Heroic Brawl, Brawliseum
// and other session brawls; TavernBrawlStore). Build 54 refused Heroic Brawl ("doesn't yet support the current
// tavern brawl") and was silent on this screen for the others. A menu: the brawl's description, Continue (the first
// time "I understand!"; then a free run, or tickets you already have), entry with gold or Runestones after a
// confirmation, and Back. Runestones only when you already have enough (StoreRunestones: the game's own Runestones
// button would otherwise ask to get more and open the page that sells them); real money is never offered.
// ClassicBrawl.Frame runs it each frame; the menu is rebuilt when the screen's buttons change.
// The gold and money buttons are on the back of the sign-up card until "I understand!" turns it over
// (ShowPaidRunIntro), so gold is offered only after that, as on screen. The description is read from the game's texts
// when Enter is pressed: the screen counts as shown (IsShown) a moment before its texts are switched on, and a
// description taken then was empty (2 December 2026: Enter on it said nothing and the keys went silent).
namespace Accessibility
{
    internal class AccessibleTavernBrawlStore : AccessibleScreen
    {
        private static readonly AccessibleTavernBrawlStore s_instance = new AccessibleTavernBrawlStore();

        internal static AccessibleTavernBrawlStore Get() => s_instance;

        private TavernBrawlStore m_target;
        private AccessibleMenu m_menu;
        private AccessibleMultilineText m_description;
        private string m_signature;
        private bool m_readingDescription;
        // "I understand!" had been pressed when the menu was last built
        private bool m_wasUnderstood;
        // Entry with gold or Runestones has been asked for: the purchase's own popups say how it goes ("Are you
        // sure", "Working on it", "Purchase Complete!"), so the store isn't read between them
        private bool m_purchasing;
        // When to read the store again after one of those popups closed (-1: not waiting)
        private float m_readAt = -1f;

        // How long after a popup of the purchase closes the store waits before it's read again: the next popup comes
        // within a frame or two
        private const float PURCHASE_POPUP_GAP = 0.5f;

        internal static void Frame()
        {
            var store = TavernBrawlStore.Get();
            if (store == null || !store.IsShown())
            {
                if (s_instance.m_target != null)
                {
                    s_instance.Forget();
                }
                // Back to the brawl screen (it reads itself once the brawl is active). Rewrite fix, 5 December 2026
                // (the player paid to enter Heroic Brawl, then heard "Spend 1000 Runestones to enter?" again each
                // time a popup closed, and the brawl screen was never read): the store closes while the purchase's
                // popups are still over it, and this used to check that the store had the focus, so the store stayed
                // the screen. Now it's whether the store is the screen at all; the brawl screen reads itself once
                // the popups have closed.
                if (AccessibilityMgr.IsCurrentScreen(s_instance) && TavernBrawlDisplay.Get() != null)
                {
                    AccessibilityMgr.SetScreen(AccessibleTavernBrawlDisplay.Get().Attach(TavernBrawlDisplay.Get()));
                }
                return;
            }
            s_instance.Watch(store);
        }

        // The store has closed: nothing of it is left to read or press
        private void Forget()
        {
            m_target = null;
            m_signature = null;
            m_menu = null;
            m_description = null;
            m_readingDescription = false;
            m_purchasing = false;
            m_readAt = -1f;
        }

        private static bool PurchaseGoingOn() => StoreManager.Get()?.TransactionInProgress() == true;

        private static bool Usable(UIBButton button) => button != null && button.gameObject.activeInHierarchy && button.IsEnabled();

        // The game's own flag; if a game update renames it, gold is offered as build 54 offered it
        private bool Understood() => m_target != null && (!ClassicGame.HasField(typeof(TavernBrawlStore), "m_isUnderstood") || m_target.Field<bool>("m_isUnderstood"));

        private bool GoldEnabled() => MenuGameExtensions.Call(m_target, "GetGoldButtonState")?.ToString() == "ENABLED";

        private ProductInfo Bundle() => m_target.Field<ProductInfo>("m_bundle");

        // The game's Runestones button is showing (the brawl's ticket has a Runestones price where you play)
        private bool RunestonesShown() => m_target.m_buyWithVCButton != null && m_target.m_buyWithVCButton.gameObject.activeInHierarchy;

        // The Runestones price of the entry when the game offers it, else null
        private PriceDataModel RunestonesPrice() => RunestonesShown() ? StoreRunestones.Price(Bundle()) : null;

        private string Signature()
        {
            return $"{Usable(m_target.m_ContinueButton)}|{Usable(m_target.m_ContinueButtonPRTB)}|{GoldEnabled()}|{m_target.m_buyWithGoldButton?.gameObject.activeInHierarchy}|{Understood()}|{RunestonesShown()}|{StoreRunestones.Key(Bundle())}";
        }

        private void Watch(TavernBrawlStore store)
        {
            if (store != m_target)
            {
                m_target = store;
                m_signature = null;
                m_wasUnderstood = Understood();
                m_purchasing = false;
                m_readAt = -1f;
            }
            var signature = Signature();
            if (signature != m_signature)
            {
                bool first = m_signature == null;
                m_signature = signature;
                BuildMenu(first);
            }
            ReadAfterPurchasePopup();
        }

        // A popup of the purchase closed and the store got the focus back: it's read again only if it's still up a
        // moment later with nothing over it and no purchase going on (the purchase was cancelled or failed). Reading
        // it at once said "Spend 1000 Runestones to enter?" again right after Confirm, before "Working on it".
        private void ReadAfterPurchasePopup()
        {
            if (m_readAt < 0f || UnityEngine.Time.realtimeSinceStartup < m_readAt)
            {
                return;
            }
            if (!AccessibilityMgr.IsCurrentlyFocused(this))
            {
                // The purchase's next popup is up and speaks for itself; the store waits for it to close
                m_readAt = -1f;
                return;
            }
            if (PurchaseGoingOn())
            {
                m_readAt = UnityEngine.Time.realtimeSinceStartup + PURCHASE_POPUP_GAP;
                return;
            }
            m_readAt = -1f;
            m_purchasing = false;
            m_menu?.StartReading();
        }

        // The game's buy button is about to be pressed: the store's own menu (on the way in) comes back, unread, for
        // when the purchase's popups have closed without it going ahead
        private void StartPurchase()
        {
            m_purchasing = true;
            BuildMenu(false, true);
        }

        private long GoldPrice()
        {
            var bundle = Bundle();
            return bundle != null && bundle.TryGetVCPrice(CurrencyType.GOLD, out var price) ? price : 0;
        }

        // The brawl's scenario (the game fills the screen's texts from it in ShowImpl)
        private static ScenarioDbfRecord Scenario()
        {
            var mission = TavernBrawlManager.Get()?.CurrentMission();
            return mission != null ? GameDbf.Scenario.GetRecord(mission.missionId) : null;
        }

        // What the game shows in one of the screen's texts (a text still holding its placeholder's string name is
        // looked up, as the game does when drawing it), or the same text from its data while it's still empty
        private static string Written(UberText text, string fromData)
        {
            string written = text != null ? HearthstoneAccess.Game.GameBinding.ShownText(text) : null;
            return string.IsNullOrWhiteSpace(written) ? fromData : written;
        }

        private void BuildMenu(bool readTitle, bool focusEntry = false)
        {
            bool understood = Understood();
            string title = Written(m_target.m_ChalkboardTitleText, Scenario()?.Name?.GetString()) ?? "";
            m_menu = new AccessibleMenu(this, title, Back);
            m_menu.AddOption(LocalizationUtils.Get(LocalizationKey.UI_SHOP_ITEM_READ_DESCRIPTION), ReadDescription);
            int count = 1;
            var continueButton = Usable(m_target.m_ContinueButton) ? m_target.m_ContinueButton : Usable(m_target.m_ContinueButtonPRTB) ? m_target.m_ContinueButtonPRTB : null;
            if (continueButton != null)
            {
                string text = continueButton.GetText();
                m_menu.AddOption(string.IsNullOrWhiteSpace(text) ? Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_CONTINUE", "Continue") : text, () => continueButton.TriggerRelease());
                count++;
            }
            long price = GoldPrice();
            int entryIndex = -1;
            if (understood && GoldEnabled() && price > 0)
            {
                entryIndex = count++;
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_BRAWL_ENTER_WITH_GOLD", "Enter with {0} gold", price), () => ConfirmGold(price));
            }
            else if (understood && price > 0 && m_target.m_buyWithGoldButton != null && m_target.m_buyWithGoldButton.gameObject.activeInHierarchy)
            {
                entryIndex = count++;
                // Enter says it again (it said nothing)
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_BRAWL_NOT_ENOUGH_GOLD", "Entry costs {0} gold. You don't have enough gold", price), () => m_menu?.ReadCurrentOption());
            }
            // Rewrite addition: Runestones, on the back of the card with gold, only when you have enough
            var runestones = understood ? RunestonesPrice() : null;
            if (runestones != null)
            {
                long amount = StoreRunestones.Amount(runestones);
                if (entryIndex < 0)
                {
                    entryIndex = count;
                }
                count++;
                if (StoreRunestones.Covered(runestones))
                {
                    m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_BRAWL_ENTER_WITH_RUNESTONES", "Enter with {0} Runestones", amount), () => ConfirmRunestones(runestones));
                }
                else
                {
                    m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_BRAWL_NOT_ENOUGH_RUNESTONES", "Entry costs {0} Runestones. You don't have enough Runestones", amount), () => m_menu?.ReadCurrentOption());
                }
            }
            m_menu.AddOption(LocalizedText.SCREEN_GO_BACK, Back);
            m_readingDescription = false;
            // "I understand!" has just turned the card over: the way in that it shows comes next (and after No)
            if (entryIndex >= 0 && (focusEntry || (understood && !m_wasUnderstood)))
            {
                m_menu.SetIndex(entryIndex);
            }
            m_wasUnderstood = understood;
            // While a purchase is going on its popups speak: the menu works but isn't read (ReadAfterPurchasePopup)
            if (m_purchasing)
            {
                m_menu.ContinueSilently();
                return;
            }
            // Made the screen now, it reads itself (OnGainedFocus); reading it here as well said everything twice
            if (AccessibilityMgr.IsCurrentlyFocused(this))
            {
                m_menu.StartReading(readTitle);
            }
            else
            {
                AccessibilityMgr.SetScreen(this);
            }
        }

        private void ConfirmGold(long price)
        {
            var confirm = new AccessibleMenu(this, Text.Get("ACCESSIBILITY_REWRITE_BRAWL_CONFIRM_GOLD", "Spend {0} gold to enter?", price), () => BuildMenu(false, true));
            confirm.AddOption(Text.Get("ACCESSIBILITY_REWRITE_SHOP_YES_SPEND_GOLD", "Yes, spend the gold"), () =>
            {
                if (PurchaseGoingOn())
                {
                    AccessibilityMgr.Output(this, LocalizedText.GLOBAL_PLEASE_WAIT, true);
                }
                else if (GoldEnabled())
                {
                    StartPurchase();
                    m_target.m_buyWithGoldButton.TriggerRelease();
                }
            });
            confirm.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_NO", "No"), () => BuildMenu(false, true));
            m_menu = confirm;
            m_menu.StartReading();
        }

        private void ConfirmRunestones(PriceDataModel offered)
        {
            var confirm = new AccessibleMenu(this, Text.Get("ACCESSIBILITY_REWRITE_BRAWL_CONFIRM_RUNESTONES", "Spend {0} Runestones to enter?", StoreRunestones.Amount(offered)), () => BuildMenu(false, true));
            confirm.AddOption(Text.Get("ACCESSIBILITY_REWRITE_SHOP_YES_SPEND_RUNESTONES", "Yes, spend the Runestones"), () =>
            {
                // Checked again now, the moment before the game's button: no purchase already going on, the same
                // price, and what you have still covers it, so the game doesn't go on to selling you more
                if (PurchaseGoingOn())
                {
                    AccessibilityMgr.Output(this, LocalizedText.GLOBAL_PLEASE_WAIT, true);
                }
                else if (Understood() && RunestonesShown() && StoreRunestones.StillCovered(Bundle(), offered, this))
                {
                    StartPurchase();
                    m_target.m_buyWithVCButton.TriggerRelease();
                }
            });
            confirm.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_NO", "No"), () => BuildMenu(false, true));
            m_menu = confirm;
            m_menu.StartReading();
        }

        // Build 54's ReadStore also read the brawl's rewards (after the description) and, for a prerelease brawl, its
        // entrance fee (last). Build 54 read the fee's text without the number of tickets in it; this is the game's
        // own line with the number filled in.
        private string RewardText()
        {
            var key = m_target.Field<Hearthstone.DataModels.TavernBrawlDetailsDataModel>("m_tavernBrawlDetailsDataModel")?.RewardDesc;
            return string.IsNullOrEmpty(key) ? null : GameStrings.Get(key);
        }

        private string FeeText()
        {
            var model = m_target.Field<Hearthstone.DataModels.TavernBrawlDetailsDataModel>("m_tavernBrawlDetailsDataModel");
            return model != null && model.PopupType == PegasusShared.TavernBrawlPopupType.POPUP_TYPE_PRERELEASE ? model.FeeDesc : null;
        }

        private void ReadDescription()
        {
            var scenario = Scenario();
            var lines = new System.Collections.Generic.List<string>();
            foreach (var line in new[]
            {
                Written(m_target.m_ChalkboardTitleText, scenario?.Name?.GetString()),
                Written(m_target.m_ChalkboardDescriptionText, scenario?.Description?.GetString()),
                RewardText(),
                Written(m_target.m_EndsInTextChalk, TavernBrawlManager.Get()?.EndingTimeText),
                FeeText(),
            })
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    lines.Add(line);
                }
            }
            if (lines.Count == 0)
            {
                m_menu?.ReadCurrentOption();
                return;
            }
            m_description = new AccessibleMultilineText(this, lines);
            m_readingDescription = true;
            m_description.ReadAllLines();
        }

        private void Back()
        {
            m_target?.m_backButton?.TriggerRelease();
        }

        public void HandleInput()
        {
            if (m_target == null)
            {
                return;
            }
            if (m_readingDescription)
            {
                if (AccessibleKey.BACK.IsPressed())
                {
                    m_readingDescription = false;
                    m_menu?.StartReading();
                }
                else
                {
                    m_description?.HandleAccessibleInput();
                }
                return;
            }
            m_menu?.HandleAccessibleInput();
        }

        public string GetHelp() => m_readingDescription ? AccessibleSpeech.PRESS_BACK_TO_GO_BACK : m_menu?.GetHelp() ?? "";

        public void OnGainedFocus()
        {
            // The store has closed (Frame moves on to the brawl screen): nothing of it is left to read
            if (m_target == null)
            {
                return;
            }
            // A popup of the purchase closed: read again a moment later, only if the purchase didn't go ahead
            if (m_purchasing)
            {
                m_readAt = UnityEngine.Time.realtimeSinceStartup + PURCHASE_POPUP_GAP;
                return;
            }
            m_menu?.StartReading();
        }
    }
}
