using System;
using System.Collections.Generic;
using Hearthstone.DataModels;
using Hearthstone.UI;
using UnityEngine;
using PegasusShared;
using Assets;
using PegasusUtil;

// Build 54's accessibility block from ArenaLandingPageManager (the Arena's landing page: start a run, continue it,
// view the deck, wins and rating, claim rewards, retire, switch to Underground), moved into its own class beside the
// game object. The code is build 54's; the game's private members it used are read through the properties at the top.
namespace Accessibility
{
    internal class AccessibleArenaLandingPage : AccessibleScreen
    {
        private static readonly AccessibleArenaLandingPage s_instance = new AccessibleArenaLandingPage();

        internal static AccessibleArenaLandingPage Get() => s_instance;

        private ArenaLandingPageManager m_target;

        internal ArenaLandingPageManager Target => m_target;

        internal AccessibleArenaLandingPage Attach(ArenaLandingPageManager target)
        {
            if (target != m_target)
            {
                ClassicGame.StartFresh(this);
                m_target = target;
                m_accessibleLandingPageState = AccessibleLandingPageState.INVALID;
                m_accessibleLandingPageMenu = null;
                m_accessibilityRewardsPopupClosing = false;
            }
            return this;
        }

        // The game's private members build 54 used
        private DraftManager m_draftManager => m_target.Field<DraftManager>("m_draftManager");
        private ArenaLandingPageDataModel m_arenaLandingPageDataModel => m_target.Field<ArenaLandingPageDataModel>("m_arenaLandingPageDataModel");
        private ArenaLandingPage m_normalLandingPage => m_target.Field<ArenaLandingPage>("m_normalLandingPage");
        private ArenaLandingPage m_undergroundLandingPage => m_target.Field<ArenaLandingPage>("m_undergroundLandingPage");
        private WidgetInstance m_modeToggleButtonWidget => m_target.Field<WidgetInstance>("m_modeToggleButtonWidget");
        private WidgetInstance m_arenaRewardListPopupWidget => m_target.Field<WidgetInstance>("m_arenaRewardListPopupWidget");
        private void BackButtonPress() => ClassicGame.PressOnce(this, () => MenuGameExtensions.Call(m_target, "BackButtonPress"));

        // ArenaLandingPage's play buttons (build 54 added getters for them)
        private static GameObject GetActiveRunPlayButton(ArenaLandingPage page) => page.Field<GameObject>("m_playButtonActiveRun");
        private static GameObject GetNoActiveRunPlayButton(ArenaLandingPage page) => page.Field<GameObject>("m_playButtonNoActiveRun");

        // ArenaLandingPageManager.UpdateArenaSessionState: the state before it changed
        internal ArenaSessionState StateBefore(bool isUnderground)
        {
            var model = m_arenaLandingPageDataModel;
            if (model == null)
            {
                return ArenaSessionState.INVALID;
            }
            return isUnderground ? model.undergroundSessionState : model.normalSessionState;
        }

        // ...and after it changed (build 54's addition at its end)
        internal void OnSessionStateUpdated(ArenaSessionState prevState, ArenaSessionState sessionState)
        {
            if (AccessibilityMgr.IsCurrentlyFocused(this))
            {
                AccessibilityProcessStateChange(prevState, sessionState);
            }
        }

        // ArenaLandingPageManager.ToggleUndergroundState
        internal void OnUndergroundToggled() => UpdateAccessibleMenu();

        // Build 54's code from here

	private enum AccessibleLandingPageState
	{
		INVALID,
		MAIN_MENU,
		DECK_VIEW
	}

	private AccessibleLandingPageState m_accessibleLandingPageState = AccessibleLandingPageState.INVALID;
	private AccessibleMenu m_accessibleLandingPageMenu;
	private bool m_accessibilityRewardsPopupClosing = false;

	private void AccessibilityProcessStateChange(ArenaSessionState prevState, ArenaSessionState newState)
	{
		if (prevState == newState)
		{
			return;
		}
		if (ShouldUpdateAccessibleMenuOnEnteringState(newState))
		{
			UpdateAccessibleMenu();
		}
	}

	private bool ShouldUpdateAccessibleMenuOnEnteringState(ArenaSessionState state)
	{
		return (state == ArenaSessionState.NO_RUN || state == ArenaSessionState.MIDRUN || state == ArenaSessionState.REWARDS);
	}

	private void UpdateAccessibleMenu()
	{
        var state = DraftManager.Get().GetArenaState();
        AccessibilityUtils.LogDebug($"Setting up arena landing page menu in {state} state.");
		int numberOfRewards = 0;
		LocalizationKey key = LocalizationKey.ARENA_MENU_WELCOME_BACK;
		switch (state)
		{
			case ArenaSessionState.REWARDS:
				{
					numberOfRewards = m_draftManager.GetRewards().Count; // safe, returns default constructed list even if no rewards
					if (numberOfRewards == 0 || m_accessibilityRewardsPopupClosing)
					{
						m_accessibleLandingPageMenu = null; // we clear this so it doesn't reread it after the popup closes, will update when loading finishes
						AccessibilityMgr.Output(this, LocalizedText.GLOBAL_PLEASE_WAIT);
						return;
					}
					key = LocalizationKey.ARENA_MENU_RUN_COMPLETE;
					break;
				}
			case ArenaSessionState.NO_RUN:
				{
					key = LocalizationKey.ARENA_MENU_WELCOME;
					break;
				}
		}
		m_accessibleLandingPageMenu = new AccessibleMenu(this, LocalizationUtils.Get(key), BackButtonPress);

		if (state == ArenaSessionState.REWARDS)
		{
			m_accessibleLandingPageMenu.AddOption(LocalizationUtils.Format(LocalizationKey.ARENA_CLAIM_REWARDS, numberOfRewards), () => AccessibleInputMgr.Click(m_arenaRewardListPopupWidget.transform));
		}
		else
		{
			CreateMainAccessibleMenu();
		}
		m_accessibleLandingPageMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_GO_BACK), BackButtonPress);
		m_accessibleLandingPageMenu?.StartReading();
    }

    private void CreateMainAccessibleMenu()
	{
		bool isUnderground = m_draftManager.IsUnderground();
		ArenaLandingPage landingPage = (m_draftManager.IsUnderground()) ? m_undergroundLandingPage : m_normalLandingPage;
        GameObject buttonObject = null;
		bool addRetireButton = false;
		bool hasActiveRun = m_draftManager.GetArenaState() != ArenaSessionState.NO_RUN;
		if(!hasActiveRun)
		{
			buttonObject = GetNoActiveRunPlayButton(landingPage);
			var clickableComponent = buttonObject.GetComponent<Clickable>();
			if (clickableComponent != null && clickableComponent.IsActive)
			{
				var key = (isUnderground) ? LocalizationKey.ARENA_START_UNDERGROUND_RUN : LocalizationKey.ARENA_START_NORMAL_RUN;
				// Rewrite addition (2 December 2026, player request): what the run costs, as the play button shows it
				string startText = AccessibleSpeechUtils.CombineSentences(LocalizationUtils.Get(key), TicketCostText(isUnderground) + LocalizationUtils.GetPeriod());
				m_accessibleLandingPageMenu.AddOption(startText, () => AccessibleInputMgr.Click(clickableComponent));
            }
            var ticketsInformation = GetTavernTicketsAsAccessibleString();
			m_accessibleLandingPageMenu.AddOption(ticketsInformation, () => AccessibilityMgr.Output(this, ticketsInformation));
		}
		else
		{
			buttonObject = GetActiveRunPlayButton(landingPage);
			// unfortunately the arena landing page widget handles interaction, but the play button component on it doesn't actually update in various cases so... unfortunately we have to do this
			PlayButton displayPlayButton = AccessibleDraftDisplay.Get().Attach(DraftDisplay.Get()).GetPlayButton();
			if (buttonObject != null && displayPlayButton != null)
			{
				var playButton = buttonObject.GetComponentInChildren<PlayButton>();
				var clickableComponent = buttonObject.GetComponentInChildren<Clickable>();
				if (playButton != null && playButton.IsEnabled() && clickableComponent != null && clickableComponent.IsActive)
				{
                    // Rewrite fix (8 December 2026, player report: "The arena is broken, and does work on build 54"): the
                    // press goes to the widget's Clickable, which is what sends the landing page its event (continue the
                    // draft, find a game). The PlayButton inside it only shows the button: the game turns its collider
                    // off (ArenaLandingPage.DisableSphereColliderOnPlayButton) and nothing listens to it. Build 54 clicked
                    // the PlayButton's spot on screen, which the mouse passed to the Clickable; since the rewrite presses
                    // buttons directly (19 November), pressing the PlayButton itself did nothing ("direct click on
                    // InteractionController", 18 times in the player's log).
                    m_accessibleLandingPageMenu.AddOption(GameStrings.Get(displayPlayButton.m_newPlayButtonText.Text), () => AccessibilityActivateButton(clickableComponent));
                    addRetireButton = true;
				}
			}
			m_accessibleLandingPageMenu.AddOption(LocalizationUtils.Get(LocalizationKey.ARENA_VIEW_DECK), AccessibilityViewDeck);
		}
		if (m_draftManager != null && m_draftManager.HasActiveRun && m_draftManager.CanShowWinsLosses)
		{
			string status = GetWinLossesText();
			m_accessibleLandingPageMenu.AddOption(status, () => AccessibilityMgr.Output(this, status));
		}
		string ratingText = GetArenaRatingText();
		m_accessibleLandingPageMenu.AddOption(ratingText, () => AccessibilityMgr.Output(this, ratingText));

		if (addRetireButton)
		{
			var retireWidget = DraftDisplay.Get().m_retireButtonWidget;
			if (retireWidget != null)
			{
				Clickable clickableRetireComponent = retireWidget.GetComponentInChildren<Clickable>();
				if (clickableRetireComponent != null && clickableRetireComponent.IsActive && clickableRetireComponent.enabled)
				{
					m_accessibleLandingPageMenu.AddOption(LocalizationUtils.Get(LocalizationKey.ARENA_RETIRE_BUTTON), () => AccessibilityClickRetireButton(clickableRetireComponent));
				}
			}
		}

		if (!hasActiveRun && GameModeUtils.HasUnlockedMode(Global.UnlockableGameMode.UNDERGROUND_ARENA))
		{
			if (isUnderground)
			{
				m_accessibleLandingPageMenu.AddOption(LocalizationUtils.Get(LocalizationKey.ARENA_SWITCH_TO_NORMAL_MODE), AccessibilityClickToggleArenaModeButton);
			}
			else
			{
                m_accessibleLandingPageMenu.AddOption(LocalizationUtils.Get(LocalizationKey.ARENA_SWITCH_TO_UNDERGROUND_MODE), AccessibilityClickToggleArenaModeButton);
            }
        }
        else if (!hasActiveRun)
        {
            // Rewrite addition (2 December 2026, player request): still locked, so the wins towards it, which the game
            // shows on the mode button
            string progress = UndergroundProgressText();
            if (progress != null)
            {
                m_accessibleLandingPageMenu.AddOption(progress, () => AccessibilityMgr.Output(this, progress));
            }
        }
    }

    // The mode's ticket cost from its data model, which the play button shows (UpdateArenaTicketCosts can change it);
    // else what ArenaLandingPageManager.SpendTicket takes: 1 for a normal run, 2 for Underground
    private string TicketCostText(bool isUnderground)
    {
        int cost = isUnderground ? 2 : 1;
        try
        {
            var model = m_target.Field<ArenaLandingPageModeDataModel>(isUnderground ? "m_arenaUndergroundLandingPageDataModel" : "m_arenaNormalLandingPageDataModel");
            if (model != null && model.ticketCost > 0)
            {
                cost = model.ticketCost;
            }
        }
        catch (Exception e)
        {
            AccessibilityUtils.LogDebug("Reading the Arena ticket cost failed: " + e.Message);
        }
        return GameStrings.Format("GLUE_ARENA_TICKET_COUNT", cost);
    }

    // ArenaModeToggleButton.UpdateGameProgressCount: wins towards unlocking Underground and the wins needed. The game
    // writes "3/10 Wins"; the mod drops slashes from what it says, so it's said as build 54 says progress ("3 out of
    // 10"). Null until the game knows both.
    private static string UndergroundProgressText()
    {
        try
        {
            var saves = GameSaveDataManager.Get();
            if (saves == null || !saves.IsDataReady(GameSaveKeyId.PLAYER_FLAGS))
            {
                return null;
            }
            int needed = DraftManager.Get()?.WinsNeededToUnlockUnderground() ?? 0;
            if (needed <= 0)
            {
                return null;
            }
            saves.GetSubkeyValue(GameSaveKeyId.PLAYER_FLAGS, GameSaveKeySubkeyId.PLAYER_FLAGS_WINS_TOWARDS_UNLOCKING_UNDERGROUND_ARENA, out long wins);
            return HearthstoneAccess.Core.Text.Get("ACCESSIBILITY_REWRITE_ARENA_UNDERGROUND_LOCKED", "{0}: {1} out of {2} wins to unlock.", GameStrings.Get("GLUE_UNDERGROUNDARENA"), wins, needed);
        }
        catch (Exception e)
        {
            AccessibilityUtils.LogDebug("Reading the Underground Arena progress failed: " + e.Message);
            return null;
        }
    }

    private string GetWinLossesText()
	{
		return LocalizationUtils.Format(LocalizationKey.ARENA_WINS_LOSSES, m_draftManager.GetWins(), m_draftManager.GetLosses());
	}

	private string GetArenaRatingText()
	{
		string rating = (m_arenaLandingPageDataModel.inUnderground) ?
			m_arenaLandingPageDataModel.undergroundRating :
			m_arenaLandingPageDataModel.rating;
		return LocalizationUtils.Format(LocalizationKey.ARENA_RATING, rating);
	}

	private void AccessibilityActivateButton(Clickable button)
	{
		AccessibilityUtils.LogDebug("Clicking the arena play button.");
		AccessibleInputMgr.Click(button);
	}

	private void AccessibilityClickRetireButton(Clickable clickableComponent)
	{
		AccessibilityUtils.LogDebug("Clicking the retire arena button.");
		AccessibleInputMgr.Click(clickableComponent);
	}

	private void AccessibilityClickToggleArenaModeButton()
	{
		var widget = m_modeToggleButtonWidget;
		if (widget == null)
		{
			return;
		}
		var clickableComponent = widget.GetComponentInChildren<Clickable>();
		if (clickableComponent != null)
		{
			AccessibilityUtils.LogDebug("Attempting to click the toggle arena modes button.");
			AccessibleInputMgr.Click(clickableComponent);
		}
	}

	private string GetTavernTicketsAsAccessibleString()
	{
		AccessibilityUtils.LogDebug("Clicked read tavern tickets in arena.");
		var tickets = DraftManager.Get().GetNumTicketsOwned();
		return LocalizationUtils.Format(LocalizationKey.ARENA_TICKETS_COUNT, tickets);
	}

	private void AccessibilityViewDeck()
	{
		if (AccessibleArenaDeckMgr.Get().TryToSwitchToDeckView(this, DraftManager.Get().GetDraftDeck()))
		{
			m_accessibleLandingPageState = AccessibleLandingPageState.DECK_VIEW;
		}
	}

    public void SetProcessingRewardsPopupForAccessibility(bool state)
	{
		AccessibilityUtils.LogDebug($"Setting rewards popup processing state: {state}.");
		m_accessibilityRewardsPopupClosing = state;
	}

	public void HandleInput()
	{
		if (m_accessibleLandingPageState == AccessibleLandingPageState.DECK_VIEW)
		{
			var deckMgr = AccessibleArenaDeckMgr.Get();
			if (deckMgr.ShouldCloseDeckView())
			{
				m_accessibleLandingPageState = AccessibleLandingPageState.MAIN_MENU;
				UpdateAccessibleMenu();
			}
			else
			{
				deckMgr?.HandleAccessibleInput();
			}
		}
		else
		{
			m_accessibleLandingPageMenu?.HandleAccessibleInput();
		}
	}

	public string GetHelp()
	{
		// Build 54 returned a debugging line ("MIDRUN: ...") before this help; the player agreed to use the help
		if (m_accessibleLandingPageState == AccessibleLandingPageState.DECK_VIEW)
		{
			return AccessibleArenaDeckMgr.Get().GetHelp(false);
		}
		else
		{
			return m_accessibleLandingPageMenu?.GetHelp();
		}
	}

	public void OnGainedFocus()
	{
        UpdateAccessibleMenu();
    }
    }
}
