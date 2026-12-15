using System;
using System.Collections.Generic;
using Hearthstone.DataModels;
using Hearthstone.UI;
using UnityEngine;

// Build 54's accessibility blocks from CardBackInfoManager and BaseHeroSkinInfoManager (the collection's card back and
// hero skin previews), TrialCardPeriodPopup, RedundantNDEPopup (duplicate-card reroll) and LoanerDeckDisplay, each
// moved into its own class beside the game object. The code is build 54's; the game's private members it used are
// read through the properties at the top. ClassicPopups.cs drives them.
namespace Accessibility
{
    internal class AccessibleCardBackInfoManager : AccessibleUI
    {
        private static readonly AccessibleCardBackInfoManager s_instance = new AccessibleCardBackInfoManager();

        internal static AccessibleCardBackInfoManager For(CardBackInfoManager target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        private CardBackInfoManager m_target;
        private UberText m_title => m_target.m_title;
        private UberText m_description => m_target.m_description;
        private UIBButton m_favoriteButton => m_target.m_favoriteButton;
        private UIBButton m_buyButton => m_target.m_buyButton;
        private VisualController m_userActionVisualController => m_target.Field<VisualController>("m_userActionVisualController");
        private int? m_currentCardBackIdx => m_target.Field<int?>("m_currentCardBackIdx");
        private void CancelPreview() => m_target.CancelPreview();

        private const string SUFFICIENT_CURRENCY_STATE = "SUFFICIENT_CURRENCY";
        private const string INSUFFICIENT_CURRENCY_STATE = "INSUFFICIENT_CURRENCY";

	private AccessibleMenu m_accessibleMenu;
        // The game's buy and favorite state the menu was made from
        private string m_menuState;

	internal void ReadCardBackPreview()
	{
		AccessibilityMgr.ShowUI(this);
		BuildMenu();
		m_accessibleMenu.StartReading();
	}

        private void BuildMenu()
        {
		var cardBackId = m_currentCardBackIdx;
		HearthstoneAccess.Beside.Value("card back preview", "name", m_title.Text, () => HearthstoneAccess.MenuData.CardBackName(cardBackId)); // roadmap Phase 6, log only
		m_accessibleMenu = new AccessibleMenu(this, m_title.Text, CancelPreview);
		m_accessibleMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_FLAVOR), () =>
		{
			HearthstoneAccess.Beside.Value("card back preview", "description", m_description.Text, () => HearthstoneAccess.MenuData.CardBackDescription(cardBackId));
			AccessibilityMgr.Output(this, m_description.Text);
		});

		if (m_favoriteButton.IsEnabled())
		{
			m_accessibleMenu.AddOption(m_favoriteButton.GetText(), m_favoriteButton.TriggerRelease);
		}

            AddBuyOption(m_accessibleMenu);
            m_menuState = MenuState();
        }

        // Rewrite addition (2 December 2026, player request): buying a card back with gold, which the game offers on
        // this preview (build 54 left it out). The game buys card backs here with gold only (StartPurchaseTransaction)
        // and asks its own "Are you sure" first (OnBuyButtonReleased), so the option presses the game's Buy button, as
        // the hero skin preview does; with too little gold it says so instead.
        private void AddBuyOption(AccessibleMenu menu)
        {
            var state = m_userActionVisualController?.State;
            if (state != SUFFICIENT_CURRENCY_STATE && state != INSUFFICIENT_CURRENCY_STATE)
            {
                return;
            }
            long price = GoldPrice();
            if (price <= 0)
            {
                return;
            }
            string label = LocalizationUtils.Format(LocalizationKey.UI_SHOP_ITEM_BUY_FOR_N_GOLD, price);
            if (state == SUFFICIENT_CURRENCY_STATE)
            {
                menu.AddOption(label, () =>
                {
                    if (m_userActionVisualController?.State == SUFFICIENT_CURRENCY_STATE && m_buyButton != null && m_buyButton.IsEnabled())
                    {
                        m_buyButton.TriggerRelease();
                    }
                });
            }
            else
            {
                menu.AddOption(label, () => AccessibilityMgr.Output(this, GameStrings.Get("GAMEPLAY_PlayErrors_REQ_ENOUGH_COIN")));
            }
        }

        // The card back's price as the game shows it, when it's in gold; 0 otherwise
        private long GoldPrice()
        {
            try
            {
                var index = m_currentCardBackIdx;
                var price = index.HasValue ? CardBackManager.Get()?.GetCollectionManagerCardBackPriceDataModel(index.Value) : null;
                return price != null && price.Currency == CurrencyType.GOLD ? (long)Math.Round(price.Amount) : 0;
            }
            catch (Exception e)
            {
                HearthstoneAccess.ModLog.Error("card back price: " + e.Message);
                return 0;
            }
        }

        private string MenuState() => $"{m_userActionVisualController?.State}|{m_favoriteButton.IsEnabled()}";

        // Each frame (ClassicMenus.Frame): the game updates the preview when a purchase finishes (the card back is yours
        // and can be made a favorite) or your gold changes. Once the preview has the focus again, the menu follows: read
        // again after a change to buying, made again quietly when the game had only just set the preview up.
        internal static void Frame()
        {
            var me = s_instance;
            if (me.m_target == null || me.m_accessibleMenu == null || !AccessibilityMgr.IsCurrentlyFocused(me))
            {
                return;
            }
            var before = me.m_menuState;
            if (me.MenuState() == before)
            {
                return;
            }
            int index = me.m_accessibleMenu.GetIndex();
            bool wasBuying = before != null && (before.StartsWith(SUFFICIENT_CURRENCY_STATE + "|") || before.StartsWith(INSUFFICIENT_CURRENCY_STATE + "|"));
            me.BuildMenu();
            if (wasBuying)
            {
                // Bought: on to making it a favorite (the option after the flavor text)
                if (me.m_userActionVisualController?.State == "MAKE_FAVORITE" && me.m_favoriteButton.IsEnabled() && me.m_accessibleMenu.GetNumItems() > 1)
                {
                    me.m_accessibleMenu.SetIndex(1);
                }
                me.m_accessibleMenu.StartReading();
            }
            else
            {
                me.m_accessibleMenu.SetIndex(Math.Max(0, Math.Min(index, me.m_accessibleMenu.GetNumItems() - 1)));
                me.m_accessibleMenu.ContinueSilently();
            }
        }

	internal void HideThis()
	{
		AccessibilityMgr.HideUI(this);
	}

	public void HandleAccessibleInput()
	{
		m_accessibleMenu?.HandleAccessibleInput();
	}

	public string GetAccessibleHelp()
	{
		return m_accessibleMenu?.GetHelp();
	}
    }

    // Build 54's BaseHeroSkinInfoManager block. Buying here is build 54's: only offered when the game shows that you
    // have enough of the currency (gold, Runestones or Arcane Orbs you already own); never real money.
    internal class AccessibleHeroSkinInfoManager : AccessibleUI
    {
        private static readonly AccessibleHeroSkinInfoManager s_instance = new AccessibleHeroSkinInfoManager();

        internal static AccessibleHeroSkinInfoManager For(BaseHeroSkinInfoManager target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        private BaseHeroSkinInfoManager m_target;
        private const string SUFFICIENT_CURRENCY_STATE = "SUFFICIENT_CURRENCY";
        private const string INSUFFICIENT_CURRENCY_STATE = "INSUFFICIENT_CURRENCY";
        private string m_desiredVisibilityState => m_target.Field<string>("m_desiredVisibilityState");
        private EntityDef m_currentEntityDef => m_target.Field<EntityDef>("m_currentEntityDef");
        private CardHeroDbfRecord m_currentHeroRecord => m_target.Field<CardHeroDbfRecord>("m_currentHeroRecord");
        private VisualController m_userActionVisualController => m_target.Field<VisualController>("m_userActionVisualController");
        private UIBButton m_buyInLuckyDrawButton => m_target.m_buyInLuckyDrawButton;
        private bool CanToggleFavorite() => (bool)(MenuGameExtensions.Call(m_target, "CanToggleFavorite") ?? false);
        private void CancelPreview() => m_target.CancelPreview();

	protected AccessibleMenu m_accessibleMenu;

	protected UIBButton GetDesiredFavoriteButton()
	{
		return ((m_desiredVisibilityState == "SHOW_VANILLA_HERO") ? m_target.m_vanillaHeroFavoriteButton : m_target.m_newHeroFavoriteButton);
	}

	protected UIBButton GetDesiredBuyButton()
	{
		return (m_desiredVisibilityState == "SHOW_VANILLA_HERO") ? m_target.m_vanillaHeroBuyButton : m_target.m_newHeroBuyButton;
	}

	internal void ReadHeroSkinPreview()
	{
		AccessibilityMgr.ShowUI(this);

		m_accessibleMenu = new AccessibleMenu(this, m_currentEntityDef.GetName(), CancelPreview);
		m_accessibleMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_FLAVOR), () => AccessibilityMgr.Output(this, m_currentHeroRecord.Description));

		AddFavoriteAndBuyButtons(m_accessibleMenu);

		m_accessibleMenu.StartReading();
	}

	protected void AddFavoriteAndBuyButtons(AccessibleMenu menu)
	{
		// The logic around favorite and buy buttons is pretty tangled so there's no great way of doing this. This is covered by tests anyways so should be fine
		if (CanToggleFavorite())
		{
			AddButton(menu, GetDesiredFavoriteButton());
		}

		var buyBtn = GetDesiredBuyButton();

		// Hero skins can cost runestones or arcane orbs as well as gold
		var currency = CurrencyType.GOLD;
		Hearthstone.DataModels.PriceDataModel price = null;
		try
		{
			price = HeroSkinUtils.GetCollectionManagerHeroSkinPriceDataModel(m_currentEntityDef.GetCardId());
			if (price != null && price.Currency != CurrencyType.NONE)
			{
				currency = price.Currency;
			}
		}
		catch (Exception)
		{
		}
		// Roadmap Phase 5 rule, log only: the price on the button beside the price data the purchase charges
		// (BaseHeroSkinInfoManager starts the purchase with this model's currency and amount)
		if (buyBtn != null)
		{
			var shown = buyBtn.GetText();
			HearthstoneAccess.Beside.Value("collection", "hero skin price", shown, () => price == null ? null
				: HearthstoneAccess.Core.PopupCompare.Normal(shown) == HearthstoneAccess.Core.PopupCompare.Normal(price.DisplayText) ? price.DisplayText
				: price.Amount.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
		}

		if (m_userActionVisualController.State == INSUFFICIENT_CURRENCY_STATE)
		{
			var notEnough = IsRunestones(currency)
				? LocalizationUtils.Get(LocalizationKey.UI_SHOP_NOT_ENOUGH_RUNESTONES)
				: GameStrings.Get("GAMEPLAY_PlayErrors_REQ_ENOUGH_COIN");
			menu.AddOption(FormatBuyMessage(buyBtn, currency), () => AccessibilityMgr.Output(this, notEnough));
		}
		else if (m_userActionVisualController.State == SUFFICIENT_CURRENCY_STATE)
		{
			menu.AddOption(FormatBuyMessage(buyBtn, currency), buyBtn.TriggerRelease);
		}
		else if (m_userActionVisualController.State == "AVAILABLE_IN_LUCKY_DRAW" && m_buyInLuckyDrawButton != null)
		{
			AddButton(menu, m_buyInLuckyDrawButton);
		}
	}

	private static bool IsRunestones(CurrencyType currency)
	{
		return currency == CurrencyType.CN_RUNESTONES || currency == CurrencyType.ROW_RUNESTONES;
	}

	protected string FormatBuyMessage(UIBButton btn, CurrencyType currency = CurrencyType.GOLD)
	{
		if (IsRunestones(currency))
		{
			return LocalizationUtils.Format(LocalizationKey.UI_SHOP_ITEM_BUY_FOR_N_RUNESTONES, btn.GetText());
		}
		if (currency == CurrencyType.CN_ARCANE_ORBS)
		{
			return LocalizationUtils.Format(LocalizationKey.UI_SHOP_ITEM_BUY_FOR_N_ARCANE_ORBS, btn.GetText());
		}
		return LocalizationUtils.Format(LocalizationKey.UI_SHOP_ITEM_BUY_FOR_N_GOLD, btn.GetText());
	}

	protected void AddButton(AccessibleMenu menu, UIBButton btn)
	{
		menu.AddOption(btn.GetText(), btn.TriggerRelease);
	}

	public void HandleAccessibleInput()
	{
		m_accessibleMenu?.HandleAccessibleInput();
	}

	public string GetAccessibleHelp()
	{
		return m_accessibleMenu?.GetHelp();
	}

	internal void HideThis()
	{
		AccessibilityMgr.HideUI(this);
	}
    }

    internal class AccessibleTrialCardPeriodPopup : AccessibleUI
    {
        private static readonly AccessibleTrialCardPeriodPopup s_instance = new AccessibleTrialCardPeriodPopup();

        internal static AccessibleTrialCardPeriodPopup For(TrialCardPeriodPopup target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        private TrialCardPeriodPopup m_target;
        private UberText m_headerTextField => m_target.Field<UberText>("m_headerTextField");
        private UberText m_bodyTextField => m_target.Field<UberText>("m_bodyTextField");
        private UberText m_timeRemainingTextField => m_target.Field<UberText>("m_timeRemainingTextField");
        // Build 54 kept the popup's CustomVisualReward (the game looked it up and dropped it)
        private CustomVisualReward m_customVisualReward => m_target.gameObject.GetComponent<CustomVisualReward>();

	internal void ReadPopup()
	{
		AccessibilityMgr.ShowUI(this);

		AccessibilityMgr.Output(this, LocalizedText.UI_POPUP);
		AccessibilityMgr.Output(this, m_headerTextField?.Text);
		AccessibilityMgr.Output(this, m_bodyTextField?.Text);
		AccessibilityMgr.Output(this, m_timeRemainingTextField?.Text);
		AccessibilityMgr.Output(this, GetAccessibleHelp());
	}

	public void HandleAccessibleInput()
	{
		if (AccessibleKey.CONFIRM.IsPressed())
		{
			m_customVisualReward?.Complete();
		}
	}

	public string GetAccessibleHelp()
	{
		return LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_CONTINUE, AccessibleKey.CONFIRM);
	}
    }

    internal class AccessibleRedundantNDEPopup : AccessibleUI
    {
        private static readonly AccessibleRedundantNDEPopup s_instance = new AccessibleRedundantNDEPopup();

        internal static AccessibleRedundantNDEPopup For(RedundantNDEPopup target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        private RedundantNDEPopup m_target;
        private UIBButton m_rerollButton => m_target.m_rerollButton;
        private UIBButton m_refuseButton => m_target.m_refuseButton;
        // Build 54 passed the popup's data model into Show; it's the one bound to the popup's widget
        private NDERerollPopupDataModel m_dataModel => m_target.m_rootWidget?.GetDataModel<NDERerollPopupDataModel>() ?? m_target.GetComponentInParent<Widget>()?.GetDataModel<NDERerollPopupDataModel>();

	private AccessibleMenu m_accessibleMenu;

	internal void ReadPopup()
	{
		AccessibilityMgr.ShowUI(this);
		AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
		var dataModel = m_dataModel;
		if (dataModel != null)
		{
			AccessibilityMgr.Output(this, dataModel.HeaderText);
			AccessibilityMgr.Output(this, dataModel.BodyText);
		}

		m_accessibleMenu = new AccessibleMenu(this, LocalizedText.GLOBAL_OPTIONS, null);
		m_accessibleMenu.AddOption(GameStrings.Get("GLOBAL_REDUNDANT_NDE_BUTTON_REROLL"), m_rerollButton.TriggerRelease);
		m_accessibleMenu.AddOption(GameStrings.Get("GLOBAL_REDUNDANT_NDE_BUTTON_DECLINE"), m_refuseButton.TriggerRelease);
		m_accessibleMenu.StartReading();
	}

	public void HandleAccessibleInput()
	{
		m_accessibleMenu?.HandleAccessibleInput();
	}

	public string GetAccessibleHelp()
	{
		return m_accessibleMenu?.GetHelp();
	}
    }

    internal class AccessibleLoanerDeckDisplay : AccessibleScreen
    {
        private static readonly AccessibleLoanerDeckDisplay s_instance = new AccessibleLoanerDeckDisplay();

        internal static AccessibleLoanerDeckDisplay Get() => s_instance;

        private LoanerDeckDisplay m_target;

        internal AccessibleLoanerDeckDisplay Attach(LoanerDeckDisplay target)
        {
            if (target != m_target)
            {
                ClassicGame.StartFresh(this);
                m_target = target;
                m_decks = new AccessibleListOfItems<AccessibleLoanerDeck>(null, new List<AccessibleLoanerDeck>());
                m_numButtonsReady = 0;
            }
            return this;
        }

        private Widget m_loanerDeckDetails => m_target.Field<Widget>("m_loanerDeckDetails");
        private void ConfirmDeckSelection(string eventName) => m_target.ConfirmDeckSelection(eventName);

        // InitializeDeckSelectorButtons: build 54 collected each deck button in the game's ready listener; the same
        // listener is registered here after the game's
        internal void OnDeckSelectorButtonsInitialized()
        {
            var decks = FreeDeckMgr.Get().GetLoanerDecksAsMap();
            var templates = FreeDeckMgr.Get().GetLoanerDeckTemplateMap();
            int count = Math.Min(m_target.ClassButtonReferences.Count, templates.Count);
            for (int i = 0; i < count; i++)
            {
                m_target.ClassButtonReferences[i].RegisterReadyListener<Widget>(widget =>
                {
                    var button = widget?.GetComponentInChildren<LoanerDeckSelectButton>();
                    if (button == null || button.DeckTemplateRecord == null)
                    {
                        return;
                    }
                    foreach (var record in templates)
                    {
                        if (record.Value == button.DeckTemplateRecord && decks.TryGetValue(record.Key, out var deck))
                        {
                            m_decks.Items.Add(new AccessibleLoanerDeck(button, deck, record.Value.DeckRecord.Description));
                            m_numButtonsReady++;
                            break;
                        }
                    }
                });
            }
        }

        // Build 54's code from here

	private enum AccessibleState
	{
		INTRO,
		LOADING,
		BROWSING_DECKS,
		VIEW_DECK_MENU,
		VIEW_DECK_CARDS
	};

	private AccessibleMenu m_deckMenu;

	private AccessibleListOfItems<AccessibleLoanerDeck> m_decks = new AccessibleListOfItems<AccessibleLoanerDeck>(null, new List<AccessibleLoanerDeck>());
	private AccessibleLoanerDeck m_currDeck;
	private AccessibleListOfItems<AccessibleEditingDeckCard> m_currDeckCards  = new AccessibleListOfItems<AccessibleEditingDeckCard>(null, new List<AccessibleEditingDeckCard>());
	private AccessibleState m_currAccessibleState;
	private int m_numButtonsReady = 0;

	internal void ReadLoanerDeckDisplay()
	{
		if (AccessibilityMgr.IsCurrentlyFocused(this))
		{
			return;
		}
		SetupDeckMenu();
		m_currAccessibleState = AccessibleState.INTRO;
		AccessibilityMgr.SetScreen(this);
		AccessibilityMgr.Output(this, GameStrings.Get("GLUE_LOANER_DECK_TIME_REACHED"));
		AccessibilityMgr.Output(this, GameStrings.Get("GLUE_LOANER_DECK_CHOOSE_DECK"));
		AccessibilityMgr.Output(this, AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
	}

	private void SetupDeckMenu()
	{
		m_deckMenu = new AccessibleMenu(null, null, OnGoBackFromDeckMenu);
		m_deckMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_READ_DECK_OPTION), OnReadCurrDeck);
		m_deckMenu.AddOption(GameStrings.Get("GLUE_LOANER_DECK_CLAIM"), OnClaimDeck);
		m_deckMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_GO_BACK), OnGoBackFromDeckMenu);
	}

	private void OnReadCurrDeck()
	{
		m_currDeckCards.Items.Clear();
		foreach (var slot in m_currDeck.Deck.GetSlots())
		{
			m_currDeckCards.Items.Add(new AccessibleEditingDeckCard(null, slot));
		}
		m_currAccessibleState = AccessibleState.VIEW_DECK_CARDS;
		m_currDeckCards.StartReadingFromIndex(0);
	}

	private void OnClaimDeck()
	{
		ConfirmDeckSelection("ConfirmDeckChoice");
	}

	private void OnGoBackFromDeckMenu()
	{
		m_currAccessibleState = AccessibleState.BROWSING_DECKS;
		m_decks.StartReading();
	}

	public void HandleInput()
	{
		switch (m_currAccessibleState)
		{
			case AccessibleState.INTRO:
			if (AccessibleKey.CONFIRM.IsPressed())
			{
				AccessibilityUtils.LogDebug(m_loanerDeckDetails.transform.gameObject.name);
				var button = HearthstoneAccess.Fallbacks.ScenePath("loaner deck", m_loanerDeckDetails.transform, "LoanerDeckDetailsPopup/TimerExpiredNotification Popup Bone/TimerExpiredNotification/Button_Framed_Fast_Paging/ButtonFramed").GetComponent<UIBButton>();
				button.TriggerPress();
				button.TriggerRelease();
				m_currAccessibleState = AccessibleState.LOADING;
			}
			break;
			case AccessibleState.LOADING:
			if (m_numButtonsReady >= FreeDeckMgr.Get().GetLoanerDecksAsMap().Count)
			{
				m_currAccessibleState = AccessibleState.BROWSING_DECKS;
				m_decks.StartReading();
			}
			break;
			case AccessibleState.BROWSING_DECKS:
			if (AccessibleKey.CONFIRM.IsPressed())
			{
				m_currDeck = m_decks.GetItemBeingRead();
				m_currDeck.Button.OnDeckChoiceButtonClicked("Selected");
				m_currAccessibleState = AccessibleState.VIEW_DECK_MENU;
				m_deckMenu.SetIndex(0);
				m_deckMenu.StartReading();
				return;
			}
			m_decks.HandleAccessibleInput();
			break;
			case AccessibleState.VIEW_DECK_MENU:
			m_deckMenu.HandleAccessibleInput();
			break;
			case AccessibleState.VIEW_DECK_CARDS:
			if (AccessibleKey.BACK.IsPressed())
			{
				m_currAccessibleState = AccessibleState.VIEW_DECK_MENU;
				m_deckMenu.StartReading();
				return;
			}
			m_currDeckCards.HandleAccessibleInput();
			break;
		}
	}

	public string GetHelp()
	{
		switch (m_currAccessibleState)
		{
			case AccessibleState.INTRO:
			return AccessibleSpeech.PRESS_ENTER_TO_CONTINUE;
			case AccessibleState.BROWSING_DECKS:
			return m_decks.GetHelp(false);
			case AccessibleState.VIEW_DECK_MENU:
			return m_deckMenu.GetHelp();
			case AccessibleState.VIEW_DECK_CARDS:
			return m_currDeckCards.GetHelp(true);
		}
		return null;
	}

	public void OnGainedFocus()
	{
	}
    }
}
