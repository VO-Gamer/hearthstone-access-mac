using System;
using System.Collections;
using System.Collections.Generic;
using Hearthstone.Progression;
using Text = HearthstoneAccess.Core.Text;

// Build 54's accessibility block from DeckPickerTrayDisplay (the deck picker for ranked, casual, friendly and practice
// games, and for creating a deck), moved into its own screen beside the game object. The code is build 54's; the
// game's private members it used are read through the properties at the top. Driven by the menu-deck-* hooks.
namespace Accessibility
{
internal class AccessibleDeckPickerTray : AccessibleScreen
{
	private static readonly AccessibleDeckPickerTray s_instance = new AccessibleDeckPickerTray();

	internal static AccessibleDeckPickerTray Get() => s_instance;

	private DeckPickerTrayDisplay m_tray;

	internal void Attach(DeckPickerTrayDisplay tray)
	{
		if (m_tray != tray)
		{
			ClassicGame.StartFresh(this);
			m_tray = tray;
			m_curAccessibleState = AccessibleState.LOADING;
			// Build 54 kept this on the game's tray, so a new tray started without it; here it would stay set from the
			// last deck you chose, and the game's own deck selection on opening would start a game
			m_chosenDeck = false;
		}
	}

	private SwitchFormatButton m_switchFormatButton => m_tray.Field<SwitchFormatButton>("m_switchFormatButton");
	private UberText m_modeName => m_tray.Field<UberText>("m_modeName");
	// The mode's name at the top, beside the text the game set there (roadmap Phase 4, log only)
	private string ModeName
	{
		get
		{
			var text = m_modeName.Text;
			var tray = m_tray;
			HearthstoneAccess.Beside.Value("deck picker", "mode name", text, () => HearthstoneAccess.MenuData.DeckPickerHeader(tray));
			return text;
		}
	}
	private List<HeroPickerButton> m_heroButtons => m_tray.Field<List<HeroPickerButton>>("m_heroButtons");
	private UIBButton m_backButton => m_tray.Field<UIBButton>("m_backButton");

	// Rewrite fix (29 November 2026): after cancelling the queue the game waits for Battle.net to confirm, and until it
	// does (GameMgr.IsFindingGame) Back does nothing; it was silent and the game seemed frozen. Say why instead.
	private void PressBack()
	{
		var gameMgr = GameMgr.Get();
		if (gameMgr != null && gameMgr.IsFindingGame())
		{
			HearthstoneAccess.ModLog.Info($"[MacDiag] deck picker Back while the game is still finding a game (state {gameMgr.Field<object>("m_findGameState")})");
			AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_PLAY_STILL_CANCELLING", "Still cancelling the search for a game. Try again in a moment."));
			return;
		}
		m_backButton.TriggerRelease();
	}
	private UIBButton m_collectionButton => m_tray.Field<UIBButton>("m_collectionButton");
	private UIBButton m_DeckShareRequestButton => m_tray.Field<UIBButton>("m_DeckShareRequestButton");
	private List<CustomDeckPage> m_customPages => m_tray.Field<List<CustomDeckPage>>("m_customPages");
	private int m_currentPageIndex => m_tray.Field<int>("m_currentPageIndex");
	private PlayButton m_playButton => m_tray.PlayButton();

	// m_formatConfig[current format].EnabledPageTypes.Contains(page.DeckPageType), without naming the game's private
	// config type
	private bool PageTypeEnabled(CustomDeckPage page)
	{
		var configs = m_tray.Field<IDictionary>("m_formatConfig");
		var config = configs?[MenuGameExtensions.CurrentVisualsFormatType()];
		var type = config?.GetType();
		// A HashSet in the game (read as an IList it was always null, so every page counted as enabled)
		var enabled = type?.GetField("EnabledPageTypes")?.GetValue(config);
		var contains = enabled?.GetType().GetMethod("Contains");
		return contains == null || (bool)contains.Invoke(enabled, new object[] { page.DeckPageType });
	}


	private enum AccessibleState
	{
		LOADING,
		CREATE_DECK_MAIN_MENU,
		CREATE_DECK_SWITCHING_FORMAT,
		CREATE_DECK_CHOOSING_CLASS,
		CREATE_DECK_CLASS_CHOSEN,
		FRIENDLY_MAIN_MENU,
		FRIENDLY_CHOOSING_DECK,
		RANKED_MAIN_MENU,
		RANKED_CHOOSING_DECK,
		RANKED_READING_RANK_MEDAL,
	};

	private AccessibleState m_curAccessibleState;
	private AccessibleHorizontalMenu<AccessibleHeroPickerButton> m_accessibleHeroPickerButtons;

	private bool m_chosenDeck; // Used to stop the game from starting immediately if we already have a deck selected

	internal void ReadPickerTrayDisplay()
	{
		if (CreatingDeck())
		{
			ReadCreateDeckScreen();
			return;
		}
	}

	private bool CreatingDeck()
	{
		return (bool)(MenuGameExtensions.Call(m_tray, "IsChoosingHero") ?? false);
	}


	internal void OnSetupDeckPages()
	{
		// TODO: Refactor Practice vs AI to do this properly
		// Merge ranked with friendly when that happens as most things are similar

		switch (SceneMgr.Get().GetMode())
		{
			case SceneMgr.Mode.ADVENTURE:
				// Practice vs AI
				AccessibleAdventureScene.Get().OnDeckPickerTrayDisplayReady(m_customPages);
				break;
			case SceneMgr.Mode.FRIENDLY:
				FriendlyOnDeckPickerTrayDisplayReady();
				break;
			case SceneMgr.Mode.TOURNAMENT:
				RankedOnDeckPickerTrayDisplayReady();
				break;
			default:
				break;
		}
	}

	internal void OnSelectedDeck(CollectionDeckBoxVisual deckbox)
	{
		// TODO: Refactor Practice vs AI to do this properly

		switch (SceneMgr.Get().GetMode())
		{
			case SceneMgr.Mode.ADVENTURE:
				// Practice vs AI
				AccessibleAdventureScene.Get().OnSelectedDeck(deckbox);
				break;
			case SceneMgr.Mode.FRIENDLY:
			case SceneMgr.Mode.TOURNAMENT:
				PvPOnSelectedDeck();
				break;
			default:
				break;
		}
	}

	internal void OnChosenHero()
	{
		if (CreatingDeck())
		{
			m_curAccessibleState = AccessibleState.CREATE_DECK_CLASS_CHOSEN;
			AccessibilityMgr.Output(this, AccessibleSpeech.PRESS_ENTER_TO_START);
			return;
		}
	}

	#region Deck creation
	private AccessibleMenu m_createDeckMainMenu;

	private void ReadCreateDeckScreen()
	{
		AccessibilityMgr.SetScreen(this);

		SetupCreateDeckMenu();
	}

	private void SetupCreateDeckMenu()
	{
		if (m_switchFormatButton.IsCovered())
		{
			SetupCreateDeckChooseClassMenu(false);
		}
		else
		{
			SetupCreateDeckMainMenu();
		}
	}

	private void SetupCreateDeckMainMenu()
	{
		m_createDeckMainMenu = new AccessibleMenu(this, "", AccessibilityUtils.GoBackToHub);
		m_createDeckMainMenu.AddOption(ModeName, () => SetupCreateDeckChooseClassMenu(true));
		m_createDeckMainMenu.AddOption(LocalizationUtils.Get(LocalizationKey.GLOBAL_SWITCH_FORMAT), OnSwitchFormat);

		ReadCreateDeckMainMenu();
	}

	private void ReadCreateDeckMainMenu()
	{
		m_createDeckMainMenu.StartReading();
		m_curAccessibleState = AccessibleState.CREATE_DECK_MAIN_MENU;
	}

	private void OnSwitchFormat()
	{
		m_curAccessibleState = AccessibleState.CREATE_DECK_SWITCHING_FORMAT;
		m_switchFormatButton.TriggerRelease();
	}

	// isSubMenu -> true if we can switch format / false if we haven't unlocked wild yet
	private void SetupCreateDeckChooseClassMenu(bool isSubMenu)
	{
		if (isSubMenu)
		{
			m_accessibleHeroPickerButtons = new AccessibleHorizontalMenu<AccessibleHeroPickerButton>(this, "", ReadCreateDeckMainMenu);
		}
		else
		{
			m_accessibleHeroPickerButtons = new AccessibleHorizontalMenu<AccessibleHeroPickerButton>(this, ModeName, AccessibilityUtils.GoBackToHub);
		}

		foreach (var hb in m_heroButtons)
		{
			if (!hb.IsLocked())
			{
				m_accessibleHeroPickerButtons.AddOption(new AccessibleHeroPickerButton(this, hb, true), () => hb.TriggerRelease());
			}
		}

		m_accessibleHeroPickerButtons.StartReading();

		m_curAccessibleState = AccessibleState.CREATE_DECK_CHOOSING_CLASS;
	}

	#endregion

	#region Friendly

	private AccessibleMenu m_friendlyMainMenu;

	private AccessibleHorizontalMenu<AccessibleCollectionDeckBoxVisual> m_friendlyChooseDeckMenu;

	private void FriendlyOnDeckPickerTrayDisplayReady()
	{
		AccessibilityMgr.SetScreen(this);
		AccessibilityMgr.Output(this, ModeName);

		m_friendlyMainMenu = new AccessibleMenu(this, "", PressBack);
		m_friendlyMainMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_CHOOSE_DECK_TITLE), FriendlyReadChooseDeck);

		if (m_DeckShareRequestButton.isActiveAndEnabled)
		{
			m_friendlyMainMenu.AddOption(m_DeckShareRequestButton.GetText(), m_DeckShareRequestButton.TriggerRelease);
		}

		m_friendlyMainMenu.AddOption(m_backButton.GetText(), PressBack);

		FriendlyReadMainMenu();
	}

	private void FriendlyReadChooseDeck()
	{
		m_chosenDeck = false;
		m_curAccessibleState = AccessibleState.FRIENDLY_CHOOSING_DECK;
		m_friendlyChooseDeckMenu = new AccessibleHorizontalMenu<AccessibleCollectionDeckBoxVisual>(this, LocalizationUtils.Get(LocalizationKey.SCREEN_CHOOSE_DECK_TITLE), FriendlyReadMainMenu);

		var selectedDeckId = m_tray.GetLastChosenDeckId();
		var selectedDeckIdx = 0;

		for (int i = 0, curIdx = 0; i < m_customPages.Count; i++)
		{
			var page = m_customPages[i];
			var pageDecks = page.Field<List<CollectionDeckBoxVisual>>("m_customDecks");

			if (!PageTypeEnabled(page))
			{
				continue;
			}

			for (int j = 0; j < pageDecks.Count; j++, curIdx++)
			{
				var deck = pageDecks[j];
				var deckId = deck.GetDeckID();

				if (deckId == -1L && !deck.IsLoanerDeck())
				{
					break;
				}
				else if (deckId == selectedDeckId)
				{
					selectedDeckIdx = curIdx;
				}

				var deckPageIdx = i;

				var accessibleDeck = new AccessibleCollectionDeckBoxVisual(this, deck);

				m_friendlyChooseDeckMenu.AddOption(accessibleDeck, () => SelectDeck(deck), () => ShowDeckPage(deckPageIdx));
			}
		}

		m_friendlyChooseDeckMenu.SetIndex(selectedDeckIdx);
		m_friendlyChooseDeckMenu.StartReading();
	}

	private void SelectDeck(CollectionDeckBoxVisual deck)
	{
		m_chosenDeck = true;
		deck.TriggerRelease();
	}

	private void ShowDeckPage(int pageIndex)
	{
		if (m_currentPageIndex != pageIndex)
		{
			m_tray.ShowPage(pageIndex);
		}
	}

	private void FriendlyReadMainMenu()
	{
		m_friendlyMainMenu.StartReading();
		m_curAccessibleState = AccessibleState.FRIENDLY_MAIN_MENU;
	}

	private void PvPOnSelectedDeck()
	{
		if (AccessibilityMgr.IsAccessibilityEnabled() && m_chosenDeck)
		{
			m_playButton.TriggerRelease();
		}
	}

	internal void OnWaitingForSharedDeck()
	{
		// Stop the refocus message from coming up while we wait for the deck to arrive
		m_curAccessibleState = AccessibleState.LOADING;
	}

	#endregion

	#region Ranked

	private AccessibleMenu m_rankedMainMenu;

	private AccessibleHorizontalMenu<AccessibleCollectionDeckBoxVisual> m_rankedChooseDeckMenu;

	private AccessibleMultilineText m_accessibleRankedMedal;

	private void RankedOnDeckPickerTrayDisplayReady()
	{
		m_chosenDeck = false;
		AccessibilityMgr.SetScreen(this);
		if (!GameUtils.HasCompletedApprentice() && RewardTrackManager.Get().HasAnyUnclaimedApprenticeRewards())
		{
			AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.APPRENTICE_REWARD_REMINDER));
		}

		AccessibilityMgr.Output(this, ModeName);

		m_rankedMainMenu = new AccessibleMenu(this, "", PressBack);
		m_rankedMainMenu.AddOption(GetChooseDeckTitle(), RankedReadChooseDeck);

		if (Options.GetInRankedPlayMode())
		{
			m_rankedMainMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_HEARTHSTONE_RANKED_READ_RANK), ReadCurrentRank);
		}

		if (Options.GetFormatType() == PegasusShared.FormatType.FT_STANDARD)
		{
			m_rankedMainMenu.AddOption(GameStrings.Get("GLUE_BACON_INFO_POPUP_PLAY_TUTORIAL"), GameUtils.ReplayTraditionalTutorial);
		}

		m_rankedMainMenu.AddOption(m_backButton.GetText(), PressBack);

		RankedReadMainMenu();
	}

	private string GetChooseDeckTitle()
	{
		return LocalizationUtils.Get(LocalizationKey.SCREEN_CHOOSE_DECK_TITLE);
	}

	private void ReadCurrentRank()
	{
		var lines = new List<string>();

		var curMedal = RankMgr.Get().GetLocalPlayerMedalInfo().GetCurrentMedal(Options.GetFormatType());
		lines.Add(AccessibleRankedUtils.GetRankText(curMedal));
		AccessibleCardUtils.AddLineIfExists(AccessibleRankedUtils.GetRankStarsText(curMedal), lines);
		AccessibleCardUtils.AddLineIfExists(AccessibleRankedUtils.GetStarBonusText(curMedal), lines);

		m_accessibleRankedMedal = new AccessibleMultilineText(this, lines);
		m_accessibleRankedMedal.ReadAllLines();
		m_curAccessibleState = AccessibleState.RANKED_READING_RANK_MEDAL;
	}

	private void RankedReadChooseDeck()
	{
		m_chosenDeck = false;
		m_curAccessibleState = AccessibleState.RANKED_CHOOSING_DECK;
		m_rankedChooseDeckMenu = new AccessibleHorizontalMenu<AccessibleCollectionDeckBoxVisual>(this, GetChooseDeckTitle(), RankedReadMainMenu);

		var selectedDeckId = m_tray.GetLastChosenDeckId();
		var selectedDeckIdx = 0;

		for (int i = 0, curIdx = 0; i < m_customPages.Count; i++)
		{
			var page = m_customPages[i];
			var pageDecks = page.Field<List<CollectionDeckBoxVisual>>("m_customDecks");

			if (!PageTypeEnabled(page))
			{
				continue;
			}

			for (int j = 0; j < pageDecks.Count; j++, curIdx++)
			{
				var deck = pageDecks[j];
				var deckId = deck.GetDeckID();

				if (deckId == -1L && !deck.IsLoanerDeck())
				{
					break;
				}
				else if (deckId == selectedDeckId)
				{
					selectedDeckIdx = curIdx;
				}

				var deckPageIdx = i;

				var accessibleDeck = new AccessibleCollectionDeckBoxVisual(this, deck);

				m_rankedChooseDeckMenu.AddOption(accessibleDeck, () => SelectDeck(deck), () => ShowDeckPage(deckPageIdx));
			}
		}

		m_rankedChooseDeckMenu.SetIndex(selectedDeckIdx);
		m_rankedChooseDeckMenu.StartReading();
	}

	private void RankedReadMainMenu()
	{
		m_rankedMainMenu.StartReading();
		m_curAccessibleState = AccessibleState.RANKED_MAIN_MENU;
	}

	#endregion

	public void HandleInput()
	{
		if (m_curAccessibleState == AccessibleState.CREATE_DECK_MAIN_MENU)
		{
			m_createDeckMainMenu?.HandleAccessibleInput();
		}
		else if (m_curAccessibleState == AccessibleState.CREATE_DECK_CHOOSING_CLASS)
		{
			m_accessibleHeroPickerButtons?.HandleAccessibleInput();
		}
		else if (m_curAccessibleState == AccessibleState.CREATE_DECK_CLASS_CHOSEN)
		{
			if (AccessibleKey.CONFIRM.IsPressed())
			{
				m_playButton.TriggerRelease();
			}
			else if (AccessibleKey.BACK.IsPressed())
			{
				AccessibilityUtils.GoBackToHub();
			}
		}
		else if (m_curAccessibleState == AccessibleState.FRIENDLY_MAIN_MENU)
		{
			m_friendlyMainMenu?.HandleAccessibleInput();
		}
		else if (m_curAccessibleState == AccessibleState.FRIENDLY_CHOOSING_DECK)
		{
			if (AccessibleKey.HUB_MY_COLLECTION.IsPressed())
			{
				m_collectionButton.TriggerRelease();
			}
			else if (AccessibleKey.BACK.IsPressed())
			{
				FriendlyReadMainMenu();
			}
			else
			{
				m_friendlyChooseDeckMenu?.HandleAccessibleInput();
			}
		}
		else if (m_curAccessibleState == AccessibleState.RANKED_MAIN_MENU)
		{
			m_rankedMainMenu?.HandleAccessibleInput();
		}
		else if (m_curAccessibleState == AccessibleState.RANKED_CHOOSING_DECK)
		{
			if (AccessibleKey.HUB_MY_COLLECTION.IsPressed())
			{
				m_collectionButton.TriggerRelease();
			}
			else if (AccessibleKey.BACK.IsPressed())
			{
				RankedReadMainMenu();
			}
			else
			{
				m_rankedChooseDeckMenu?.HandleAccessibleInput();
			}
		}
		else if (m_curAccessibleState == AccessibleState.RANKED_READING_RANK_MEDAL)
		{
			m_accessibleRankedMedal?.HandleAccessibleInput();

			if (AccessibleKey.BACK.IsPressed())
			{
				RankedReadMainMenu();
			}
		}
	}

	public string GetHelp()
	{
		if (m_curAccessibleState == AccessibleState.CREATE_DECK_MAIN_MENU)
		{
			return m_createDeckMainMenu?.GetHelp();
		}
		else if (m_curAccessibleState == AccessibleState.CREATE_DECK_CHOOSING_CLASS)
		{
			return m_accessibleHeroPickerButtons?.GetHelp();
		}
		else if (m_curAccessibleState == AccessibleState.CREATE_DECK_CLASS_CHOSEN)
		{
			// Click to start seems fine and easier on translators
			return LocalizationUtils.Format(LocalizationKey.SCREEN_CHOOSE_ADVENTURER_SCREEN_HERO_CHOSEN_HELP, AccessibleKey.CONFIRM, AccessibleKey.BACK);
		}
		else if (m_curAccessibleState == AccessibleState.FRIENDLY_MAIN_MENU)
		{
			return m_friendlyMainMenu?.GetHelp();
		}
		else if (m_curAccessibleState == AccessibleState.FRIENDLY_CHOOSING_DECK)
		{
			return m_friendlyChooseDeckMenu?.GetHelp();
		}
		else if (m_curAccessibleState == AccessibleState.RANKED_MAIN_MENU)
		{
			return m_rankedMainMenu?.GetHelp();
		}
		else if (m_curAccessibleState == AccessibleState.RANKED_CHOOSING_DECK)
		{
			return m_rankedChooseDeckMenu?.GetHelp();
		}
		else if (m_curAccessibleState == AccessibleState.RANKED_READING_RANK_MEDAL)
		{
			return AccessibleSpeech.PRESS_BACK_TO_GO_BACK;
		}

		return "";
	}

	public void OnGainedFocus()
	{
		if (m_curAccessibleState == AccessibleState.CREATE_DECK_SWITCHING_FORMAT)
		{
			m_curAccessibleState = AccessibleState.CREATE_DECK_MAIN_MENU;
		}
		else if (m_curAccessibleState == AccessibleState.FRIENDLY_MAIN_MENU)
		{
			m_friendlyMainMenu?.StartReading();
		}
		else if (m_curAccessibleState == AccessibleState.FRIENDLY_CHOOSING_DECK)
		{
			m_friendlyChooseDeckMenu?.StartReading();
		}
		else if (m_curAccessibleState == AccessibleState.CREATE_DECK_MAIN_MENU)
		{
			m_createDeckMainMenu?.StartReading();
		}
		else if (m_curAccessibleState == AccessibleState.CREATE_DECK_CHOOSING_CLASS)
		{
			if (AccessibleCollectionManager.Get().IsCreatingDeckFromClipboard())
			{
				AccessibilityMgr.Output(this, LocalizedText.GLOBAL_PLEASE_WAIT);
			}
			else
			{
				m_accessibleHeroPickerButtons?.StartReading();
			}
		}
	}

	}
}
