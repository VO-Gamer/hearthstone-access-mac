using System;
using System.Collections.Generic;
using Hearthstone.DungeonCrawl;
using PegasusShared;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

// Build 54's accessibility block from AdventureDungeonCrawlDisplay (dungeon runs: the play menu, the deck, loot,
// treasures, retiring and the run's end), moved into its own class beside the game object. The code is build 54's;
// the game's private members it used are read through the properties at the top. ClassicAdventure.cs drives it.
namespace Accessibility
{
    internal class AccessibleDungeonCrawlDisplay : AccessibleScreen
    {
        private static readonly AccessibleDungeonCrawlDisplay s_instance = new AccessibleDungeonCrawlDisplay();

        internal static AccessibleDungeonCrawlDisplay Get() => s_instance;

        private AdventureDungeonCrawlDisplay m_target;

        internal AccessibleDungeonCrawlDisplay Attach(AdventureDungeonCrawlDisplay target)
        {
            if (target != m_target)
            {
                ClassicGame.StartFresh(this);
                m_target = target;
                m_curAccessibleState = AccessibleState.WAITING;
                m_prevAccessibleState = AccessibleState.WAITING;
                m_stateAfterVO = AccessibleState.WAITING;
                IsTreasureRewardChosen = false;
            }
            return this;
        }

        // The game's members build 54 used (some it made internal)
        private AdventureDungeonCrawlPlayMat m_playMat => m_target.m_playMat;
        private UIBButton m_BackButton => m_target.m_BackButton;
        private AdventureDungeonCrawlDeckTray m_dungeonCrawlDeckTray => m_target.m_dungeonCrawlDeckTray;
        private CollectionDeck m_dungeonCrawlDeck => m_target.Field<CollectionDeck>("m_dungeonCrawlDeck");
        private GameObject m_retireButton => m_target.Field<GameObject>("m_retireButton");
        private static GameSaveKeyId m_gameSaveDataServerKey => ClassicGame.StaticField<GameSaveKeyId>(typeof(AdventureDungeonCrawlDisplay), "m_gameSaveDataServerKey");
        private bool ShouldShowRunCompletedScreen() => (bool)(MenuGameExtensions.Call(m_target, "ShouldShowRunCompletedScreen") ?? false);

        // Build 54 kept the adventure's record in a field; it's looked up the same way here
        private AdventureDataDbfRecord m_adventureDataRecord
        {
            get
            {
                var data = m_target.Field<IDungeonCrawlData>("m_dungeonCrawlData");
                return GameUtils.GetAdventureDataRecord((int)data.GetSelectedAdventure(), (int)data.GetSelectedMode());
            }
        }

        // AdventureDungeonCrawlDisplay.InitializeFromGameSaveData's end
        internal void OnInitialized() => ReadScreen();

        // Where build 54 set IsTreasureRewardChosen (loot shown, a reward chosen)
        internal void OnTreasureRewardChosen() => IsTreasureRewardChosen = true;

        // AdventureDungeonCrawlPlayMat.PlayRewardOptionAnimations's end (build 54's calls)
        internal void OnRewardOptionsShown(AdventureDungeonCrawlPlayMat.OptionType optionType)
        {
            switch (optionType)
            {
                case AdventureDungeonCrawlPlayMat.OptionType.TREASURE:
                    ChooseTreasureReward("GLUE_ADVENTURE_DUNGEON_CRAWL_CHOOSE_TREASURE");
                    break;
                case AdventureDungeonCrawlPlayMat.OptionType.LOOT:
                    ChooseLoot();
                    break;
                // Rewrite additions (22 November 2026): the later dungeon runs' choices (Rastakhan's Rumble's shrine, the
                // Dalaran Heist's and Tombs of Terror's hero power, deck and treasure satchel)
                case AdventureDungeonCrawlPlayMat.OptionType.SHRINE_TREASURE:
                    ChooseTreasureReward("GLUE_ADVENTURE_DUNGEON_CRAWL_CHOOSE_SHRINE");
                    break;
                case AdventureDungeonCrawlPlayMat.OptionType.HERO_POWER:
                    ChooseHeroPower();
                    break;
                case AdventureDungeonCrawlPlayMat.OptionType.DECK:
                    ChooseDeck();
                    break;
                case AdventureDungeonCrawlPlayMat.OptionType.TREASURE_SATCHEL:
                    ChooseTreasure();
                    break;
            }
        }

        // Build 54's code from here

	private enum AccessibleState { WAITING, IS_VO_PLAYING, READING_PLAY_MENU, READING_DECK, CHOOSING_HERO_POWER, CHOOSING_TREASURE, CHOOSING_LOOT, RUN_COMPLETED, READING_STATS, CHOOSING_TREASURE_REWARD, CHOOSING_DECK}

	private AccessibleState m_curAccessibleState;
	private AccessibleState m_prevAccessibleState;

	private AccessibleState m_stateAfterVO;

	private AccessibleMenu m_accessibleMenu;
	private AccessibleListOfItems<AccessibleCollectibleCard> m_accessibleDeckTray;

	private AccessibleHorizontalMenu<AccessibleArenaDraftCard> m_AccessibleHeroPower;

	private AccessibleHorizontalMenu<AccessibleArenaDraftCard> m_AccessibleTreasure;
	private AccessibleHorizontalMenu<AccessibleArenaDraftCard> m_AccessibleTreasureReward;
	//private AccessibleHorizontalMenu<AccessibleArenaDraftCard> m_AccessibleLoot;
	private AccessibleMenu m_AccessibleLoot;
	private AccessibleHorizontalMenu<AccessibleArenaDraftCard> m_AccessibleLootA;

	private AccessibleHorizontalMenu<AccessibleArenaDraftCard> m_AccessibleLootB;

	private AccessibleHorizontalMenu<AccessibleArenaDraftCard> m_AccessibleLootC;


	private Boolean IsTreasureRewardChosen;
	private static int LootToRead = 0;
	private static int readFirstTime;
	public static Boolean ReadMenu = true;


	private void ReadScreen()
    {
		AccessibilityMgr.SetScreen(this);

		if (ShouldShowRunCompletedScreen())
        {
			ReadCompletedScreen();
        }
		else
        {
            ReadPlayMenu(); // TODO: Figure out a cleanway to delay this until VO plays that doesn't require refactoring playMat..
        }
    }

    private void ReadCompletedScreen()
    {
		m_curAccessibleState = AccessibleState.RUN_COMPLETED;
		m_stateAfterVO = AccessibleState.RUN_COMPLETED;

		AccessibilityMgr.Output(this, GetAdventureCompleteSpeech());
    }

	private string GetAdventureCompleteSpeech()
    {
		var text = LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_ADVENTURE_COMPLETE);
		return AccessibleSpeechUtils.CombineSentences(text, LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_FINISH, AccessibleKey.CONFIRM));
    }

    private void ReadPlayMenu()
    {
		m_curAccessibleState = AccessibleState.READING_PLAY_MENU;
		m_stateAfterVO = AccessibleState.READING_PLAY_MENU;

		var numDefeatedBosses = m_playMat.Field<int>("m_numBossesDefeated");
		var numBossesInRun = m_playMat.Field<int>("m_bossesPerRun");

		AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.SCREEN_ADVENTURE_SCREEN_PROGRESS_MESSAGE, numDefeatedBosses + 1, numBossesInRun));

		m_accessibleMenu = new AccessibleMenu(this, LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_TITLE), () => m_BackButton.TriggerRelease());

		m_accessibleMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_PLAY_OPTION), () => m_playMat.Field<PlayButton>("m_playButton").TriggerRelease());
        m_accessibleMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_READ_DECK_OPTION), ReadDeck);

        if (m_adventureDataRecord.DungeonCrawlIsRetireSupported)
        {
			m_accessibleMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_RETIRE_OPTION), () => RetireFromAdventure());
        }

		m_accessibleMenu.StartReading();
    }

    private void ReadDeck()
	{
		if (m_dungeonCrawlDeckTray == null || m_dungeonCrawlDeckTray.Field<CollectionDeck>("m_deck") == null || m_dungeonCrawlDeckTray.Field<CollectionDeck>("m_deck").GetCards().Count == 0)
		{
			AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_CANT_READ_DECK));
			return;
		}

		m_prevAccessibleState = m_curAccessibleState; // return to the previous state, e.g. choosing loot
		m_curAccessibleState = AccessibleState.READING_DECK;

		var cards = m_dungeonCrawlDeck.GetDeckContents();

		var accessibleCards = new List<AccessibleCollectibleCard>(cards.Cards.Count);

		foreach (var card in cards.Cards)
        {
			var cardDbId = card.Def.Asset;
			var cardId = GameUtils.TranslateDbIdToCardId(cardDbId);
			var cardQty = card.Qty;
			var entityDef = DefLoader.Get().GetEntityDef(cardId);
			var cardRecord = GameUtils.GetCardRecord(cardId);
			var collectibleCard = CardVariants.NewCard(cardRecord, entityDef, TAG_PREMIUM.NORMAL);
			if (collectibleCard == null)
			{
				continue;
			}
			collectibleCard.OwnedCount = cardQty;
			var accessibleCollectibleCard = new AccessibleCollectibleCard(this, collectibleCard, true);

			accessibleCards.Add(accessibleCollectibleCard);
        }

		m_accessibleDeckTray = new AccessibleListOfItems<AccessibleCollectibleCard>(this, accessibleCards);
		m_accessibleDeckTray.StartReading();
    }

	internal void ChooseHeroPower()
	{
		if (!AccessibilityMgr.IsCurrentlyFocused(this))
		{
			AccessibilityMgr.SetScreen(this);
		}

		m_AccessibleHeroPower = new AccessibleHorizontalMenu<AccessibleArenaDraftCard>(this, GameStrings.Get("GLUE_ADVENTURE_DUNGEON_CRAWL_CHOOSE_HERO_POWER"), () => m_BackButton.TriggerRelease());
		foreach (var HeroPower in m_playMat.m_heroPowerOptions)
		{
			var option = HeroPower;
			m_AccessibleHeroPower.AddOption(new AccessibleArenaDraftCard(this, DefLoader.Get().GetEntityDef((int)option.Field<long>("m_databaseId"))), () => SelectUnlessLocked(option));
		}
		m_curAccessibleState = AccessibleState.CHOOSING_HERO_POWER;
		m_stateAfterVO = AccessibleState.CHOOSING_HERO_POWER;
		m_AccessibleHeroPower.StartReading();
	}

	internal void ChooseTreasure()
	{
		if (!AccessibilityMgr.IsCurrentlyFocused(this))
		{
			AccessibilityMgr.SetScreen(this);
		}

		m_AccessibleTreasure = new AccessibleHorizontalMenu<AccessibleArenaDraftCard>(this, GameStrings.Get("GLUE_ADVENTURE_DUNGEON_CRAWL_CHOOSE_TREASURE_SATCHEL"), () => m_BackButton.TriggerRelease());
		foreach (var Treasure in m_playMat.Field<List<AdventureDungeonCrawlTreasureOption>>("m_treasureSatchelOptions"))
		{
			var option = Treasure;
			m_AccessibleTreasure.AddOption(new AccessibleArenaDraftCard(this, DefLoader.Get().GetEntityDef((int)option.Field<long>("m_databaseId"))), () => SelectUnlessLocked(option));
		}
		m_curAccessibleState = AccessibleState.CHOOSING_TREASURE;
		m_stateAfterVO = AccessibleState.CHOOSING_TREASURE;
		m_AccessibleTreasure.StartReading();
	}

	// The header: "Choose a treasure", or Rastakhan's Rumble's "Choose a shrine" (rewrite addition)
	private string m_treasureRewardTitle = "GLUE_ADVENTURE_DUNGEON_CRAWL_CHOOSE_TREASURE";

	internal void ChooseTreasureReward(string titleKey)
	{
		m_treasureRewardTitle = titleKey;
		ChooseTreasureReward();
	}

	internal void ChooseTreasureReward()
	{
		if (!AccessibilityMgr.IsCurrentlyFocused(this))
		{
			AccessibilityMgr.SetScreen(this);
		}
		m_AccessibleTreasureReward = new AccessibleHorizontalMenu<AccessibleArenaDraftCard>(this, GameStrings.Get(m_treasureRewardTitle), () => m_BackButton.TriggerRelease());

		foreach (var TreasureReward in m_playMat.Field<List<AdventureDungeonCrawlRewardOption>>("m_rewardOptions"))
		{
			var TreasureDatabaseID = TreasureReward.GetTreasureDatabaseID();
			var TreasureOptionEntity = DefLoader.Get().GetEntityDef(TreasureDatabaseID);
			m_AccessibleTreasureReward.AddOption(new AccessibleArenaDraftCard(this, TreasureOptionEntity), () => TreasureReward.m_chooseButton.TriggerRelease());
		}
		m_curAccessibleState = AccessibleState.CHOOSING_TREASURE_REWARD;
		m_stateAfterVO = AccessibleState.CHOOSING_TREASURE_REWARD;
		m_AccessibleTreasureReward.StartReading();
	}


	// Rewrite addition: a locked hero power, deck or treasure says why instead of doing nothing
	private bool SelectUnlessLocked(AdventureOptionWidget option)
	{
		var model = option.GetDataModel();
		if (model != null && model.Locked)
		{
			string locked = Text.Get("ACCESSIBILITY_SCREEN_MISSION_LOCKED", "Locked");
			AccessibilityMgr.Output(this, string.IsNullOrEmpty(model.LockedText) ? locked + LocalizationUtils.GetPeriod() : AccessibleSpeechUtils.CombineSentences(locked, model.LockedText));
			return false;
		}
		option.Select();
		return true;
	}

	private string OptionStatus(AdventureOptionWidget option)
	{
		var model = option.GetDataModel();
		if (model == null)
		{
			return "";
		}
		if (model.Locked)
		{
			return ", " + (string.IsNullOrEmpty(model.LockedText) ? Text.Get("ACCESSIBILITY_REWRITE_ADVENTURE_LOCKED", "locked") : Text.Get("ACCESSIBILITY_REWRITE_ADVENTURE_LOCKED_BECAUSE", "locked: {0}", model.LockedText));
		}
		return model.Completed ? ", " + Text.Get("ACCESSIBILITY_REWRITE_ADVENTURE_COMPLETED", "completed") : "";
	}

	// Rewrite addition: the Dalaran Heist's and Tombs of Terror's deck choice. Choosing a deck shows its cards and turns
	// the Play button on, as for sighted players; then Play, Read deck, or choose another deck.
	internal void ChooseDeck()
	{
		if (!AccessibilityMgr.IsCurrentlyFocused(this))
		{
			AccessibilityMgr.SetScreen(this);
		}
		m_curAccessibleState = AccessibleState.CHOOSING_DECK;
		m_stateAfterVO = AccessibleState.CHOOSING_DECK;
		m_accessibleMenu = new AccessibleMenu(this, GameStrings.Get("GLUE_ADVENTURE_DUNGEON_CRAWL_CHOOSE_DECK"), () => m_BackButton.TriggerRelease());
		var decks = m_playMat.Field<List<AdventureDungeonCrawlDeckOption>>("m_deckOptions") ?? new List<AdventureDungeonCrawlDeckOption>();
		foreach (var deck in decks)
		{
			var option = deck;
			var name = option.GetDataModel()?.Name;
			if (string.IsNullOrEmpty(name) || !option.gameObject.activeInHierarchy)
			{
				continue;
			}
			m_accessibleMenu.AddOption(name + OptionStatus(option), () =>
			{
				if (SelectUnlessLocked(option))
				{
					ReadDeckChosenMenu(name);
				}
			});
		}
		m_accessibleMenu.StartReading();
	}

	private void ReadDeckChosenMenu(string deckName)
	{
		m_curAccessibleState = AccessibleState.READING_PLAY_MENU;
		m_stateAfterVO = AccessibleState.READING_PLAY_MENU;
		m_accessibleMenu = new AccessibleMenu(this, deckName, ChooseDeck);
		m_accessibleMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_PLAY_OPTION), () => m_playMat.Field<PlayButton>("m_playButton").TriggerRelease());
		m_accessibleMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_READ_DECK_OPTION), ReadDeck);
		m_accessibleMenu.AddOption(GameStrings.Get("GLUE_ADVENTURE_DUNGEON_CRAWL_CHOOSE_DECK"), ChooseDeck);
		m_accessibleMenu.StartReading();
	}

	internal void ChooseLoot()
	{
		if (!AccessibilityMgr.IsCurrentlyFocused(this))
		{
			AccessibilityMgr.SetScreen(this);
		}
		readFirstTime = 0;
		m_curAccessibleState = AccessibleState.CHOOSING_LOOT;
		m_stateAfterVO = AccessibleState.CHOOSING_LOOT;

		List<long> LootOptionsA = null;
		List<long> LootOptionsB = null;
		List<long> LootOptionsC = null;
		GameSaveDataManager.Get().GetSubkeyValue(m_gameSaveDataServerKey, GameSaveKeySubkeyId.DUNGEON_CRAWL_LOOT_OPTION_A, out LootOptionsA);
		GameSaveDataManager.Get().GetSubkeyValue(m_gameSaveDataServerKey, GameSaveKeySubkeyId.DUNGEON_CRAWL_LOOT_OPTION_B, out LootOptionsB);
		GameSaveDataManager.Get().GetSubkeyValue(m_gameSaveDataServerKey, GameSaveKeySubkeyId.DUNGEON_CRAWL_LOOT_OPTION_C, out LootOptionsC);

		AccessibilityMgr.SetScreen(this);
		AccessibilityMgr.Output(this, GameStrings.Get("GLUE_ADVENTURE_DUNGEON_CRAWL_CHOOSE_LOOT"));

		// create 3 loot crates, only read the first when entering the menu
		for (int i = 0; i < LootOptionsA.Count; i++)
		{
			var Item = DefLoader.Get().GetEntityDef((int)LootOptionsA[i]);
			var ItemID = Item.GetCardId();
			var ItemTitle = Item.GetName();
			var TitleString = "1. " + ItemTitle;
			if (i == 0) {
				m_AccessibleLootA = new AccessibleHorizontalMenu<AccessibleArenaDraftCard>(this, TitleString, null); //
			}
			else {
				AccessibleArenaDraftCard newCard=new AccessibleArenaDraftCard(null, Item);
                m_AccessibleLootA.AddOption(newCard,null);
			}
		}
		//m_AccessibleLootA.StartReading();

		for (int i = 0; i < LootOptionsB.Count; i++)
		{
			var Item = DefLoader.Get().GetEntityDef((int)LootOptionsB[i]);
			var ItemID = Item.GetCardId();
			var ItemTitle = Item.GetName();
			var TitleString = "2. " + ItemTitle;
			if (i == 0) {
				m_AccessibleLootB = new AccessibleHorizontalMenu<AccessibleArenaDraftCard>(this, TitleString, null);
			}
			else {
				AccessibleArenaDraftCard newCard=new AccessibleArenaDraftCard(null, Item);
                m_AccessibleLootB.AddOption(newCard,null);
			}
		}
		//m_AccessibleLootB.StartReading();

		for (int i = 0; i < LootOptionsC.Count; i++)
		{
			var Item = DefLoader.Get().GetEntityDef((int)LootOptionsC[i]);
			var ItemID = Item.GetCardId();
			var ItemTitle = Item.GetName();
			var TitleString = "3. " + ItemTitle;
			if (i == 0) {
				m_AccessibleLootC = new AccessibleHorizontalMenu<AccessibleArenaDraftCard>(this, TitleString, null);
			}
			else {
				AccessibleArenaDraftCard newCard=new AccessibleArenaDraftCard(null, Item);
                m_AccessibleLootC.AddOption(newCard,null);
			}
		}
		//m_AccessibleLootC.StartReading();

	}

    public void HandleInput()
    {
		// Wait for VO to finish
		if (NotificationManager.Get().IsQuotePlaying)
		{
			m_curAccessibleState = AccessibleState.IS_VO_PLAYING;

			if (AccessibleKey.SKIP_NOTIFICATION.IsPressed())
			{
				NotificationManager.Get().Field<Notification>("m_quote")?.clickOff?.TriggerPress();
			}
			return;
		}
		else if (m_curAccessibleState == AccessibleState.IS_VO_PLAYING)
		{
			if (m_stateAfterVO == AccessibleState.RUN_COMPLETED)
			{
				ReadCompletedScreen();
			}
			else if (m_stateAfterVO == AccessibleState.CHOOSING_LOOT)
			{
				ChooseLoot();
				}
				else if (m_stateAfterVO == AccessibleState.CHOOSING_TREASURE)
				{
					ChooseTreasure();
				}
				else if (m_stateAfterVO == AccessibleState.CHOOSING_TREASURE_REWARD)
				{
					ChooseTreasureReward();
				}
				else if (m_stateAfterVO == AccessibleState.CHOOSING_HERO_POWER)
				{
					ChooseHeroPower();
				}
				else if (m_stateAfterVO == AccessibleState.CHOOSING_DECK)
				{
					ChooseDeck();
				}
			else
			{
				// Repeat menu
				ReadPlayMenu();
			}
			return;
		}

		// Normal flow
				if (m_curAccessibleState == AccessibleState.READING_PLAY_MENU)
		{
			m_accessibleMenu.HandleAccessibleInput();
		}
		else if (m_curAccessibleState == AccessibleState.READING_DECK)
		{
			if (AccessibleKey.BACK.IsPressed())
			{
				if (m_prevAccessibleState == AccessibleState.CHOOSING_TREASURE_REWARD)
				{
					ChooseTreasureReward();
					m_curAccessibleState = AccessibleState.CHOOSING_TREASURE_REWARD;
				}
				else if (m_prevAccessibleState == AccessibleState.CHOOSING_LOOT)
				{
					ChooseLoot();
					m_curAccessibleState = AccessibleState.CHOOSING_LOOT;
				}
				else {
					m_accessibleMenu.StartReading();
					m_curAccessibleState = AccessibleState.READING_PLAY_MENU;
				}
			}
			else
			{
				m_accessibleDeckTray.HandleAccessibleInput();
				var curCardIdx = m_accessibleDeckTray.GetItemBeingReadIndex();
				var cardTiles = m_dungeonCrawlDeckTray.GetCardsContent().GetCardTiles();
				AccessibleInputMgr.MoveMouseTo(cardTiles[curCardIdx]);
			}
		}
		else if (m_curAccessibleState == AccessibleState.CHOOSING_DECK)
		{
			m_accessibleMenu.HandleAccessibleInput();
		}
		else if (m_curAccessibleState == AccessibleState.CHOOSING_HERO_POWER)
		{
			m_AccessibleHeroPower.HandleAccessibleInput();
		}
		else if (m_curAccessibleState == AccessibleState.CHOOSING_TREASURE)
		{
			m_AccessibleTreasure.HandleAccessibleInput();
		}
		else if (m_curAccessibleState == AccessibleState.CHOOSING_TREASURE_REWARD)
		{
			if (AccessibleKey.READ_DECK.IsPressed())
			{
				ReadDeck();
				//m_accessibleDeckTray.StartReading(); // don't read first card twice
				m_curAccessibleState = AccessibleState.READING_DECK;
			}
			else
			{
				m_AccessibleTreasureReward.HandleAccessibleInput();
			}
		}
		else if (m_curAccessibleState == AccessibleState.CHOOSING_LOOT)
		{
			readFirstTime += 1;

			if (AccessibleKey.READ_LOOT_BACKWARDS.IsPressed())
			{
				LootToRead = LootToRead - 1;
				if (LootToRead < 0)
				{
					LootToRead = 2;
				}
				readFirstTime = 0;
			}
			else if (AccessibleKey.READ_LOOT_FORWARDS.IsPressed())
			{
				LootToRead = LootToRead + 1;
				if (LootToRead > 2)
				{
					LootToRead = 0;
				}
				readFirstTime = 0;
			}
			else if (AccessibleKey.TAKE_LOOT.IsPressed() || AccessibleKey.TAKE_LOOT_ALT.IsPressed())
			{
				m_curAccessibleState = AccessibleState.READING_PLAY_MENU;
				m_playMat.Field<List<AdventureDungeonCrawlRewardOption>>("m_rewardOptions")[LootToRead].m_chooseButton.TriggerRelease();
				ReadPlayMenu();
				LootToRead = 0; // read first loot crate again in next run, not the one we took
				return;
			}
			else if (AccessibleKey.GLOBAL_BACK.IsPressed())
			{
				m_BackButton.TriggerRelease();
			}
			else if (AccessibleKey.READ_DECK.IsPressed())
			{
				ReadDeck();
				//m_accessibleDeckTray.StartReading(); // don't read the first card twice
				m_curAccessibleState = AccessibleState.READING_DECK;
			}


			switch (LootToRead)
			{
				case 0:
					if (readFirstTime == 1)
					{
						m_AccessibleLootA?.StartReading();
					}
					m_AccessibleLootA.HandleAccessibleInput();
					break;
				case 1:
					if (readFirstTime == 1)
					{
						m_AccessibleLootB?.StartReading();
					}
					m_AccessibleLootB.HandleAccessibleInput();
					break;
				case 2:
					if (readFirstTime == 1)
					{
						m_AccessibleLootC?.StartReading();
					}
					m_AccessibleLootC.HandleAccessibleInput();
					break;
			}
		}

		else if (m_curAccessibleState == AccessibleState.RUN_COMPLETED)
		{
			if (AccessibleKey.CONFIRM.IsPressed())
			{
				m_BackButton.TriggerRelease();
			}
		}


		else if (m_playMat.GetPlayMatState() == AdventureDungeonCrawlPlayMat.PlayMatState.TRANSITIONING_FROM_PREV_STATE && IsTreasureRewardChosen == true )
		{
			m_curAccessibleState = AccessibleState.READING_PLAY_MENU; // after chosen loot crate read duels menu again -- todo not needed after first treasure -- but it reads main menu?!
		}
    }

    public string GetHelp()
    {
		if (m_curAccessibleState == AccessibleState.READING_PLAY_MENU)
        {
			return m_accessibleMenu.GetHelp();
        }

		else if (m_curAccessibleState == AccessibleState.RUN_COMPLETED)
        {
			return GetAdventureCompleteSpeech();
        }
        else if (m_curAccessibleState == AccessibleState.READING_DECK)
        {
			var helpText = LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_READING_DECK_HELP);
			return AccessibleSpeechUtils.CombineSentences(helpText, AccessibleSpeech.PRESS_BACK_ONCE_DONE);
        }
		else if (m_curAccessibleState == AccessibleState.IS_VO_PLAYING)
        {
			return LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_WAITING_FOR_VO_HELP);
        }

		else if (m_curAccessibleState == AccessibleState.CHOOSING_HERO_POWER)
		{
			return LocalizationUtils.Format(LocalizationKey.DUELS_CHOOSE_HERO_POWER_HELP, AccessibleKey.CONFIRM);
		}
		else if (m_curAccessibleState == AccessibleState.CHOOSING_TREASURE)
		{
			return LocalizationUtils.Format(LocalizationKey.DUELS_CHOOSE_STARTER_TREASURE_HELP, AccessibleKey.CONFIRM);
		}
		else if (m_curAccessibleState == AccessibleState.CHOOSING_TREASURE_REWARD)
		{
			return LocalizationUtils.Format(LocalizationKey.DUELS_CHOOSE_TREASURE_REWARD_HELP, AccessibleKey.CONFIRM, AccessibleKey.READ_DECK);
		}
		else if (m_curAccessibleState == AccessibleState.CHOOSING_LOOT)
		{
			return LocalizationUtils.Format(LocalizationKey.DUELS_CHOOSE_LOOT_HELP, AccessibleKey.READ_LOOT_FORWARDS, AccessibleKey.READ_LOOT_BACKWARDS, AccessibleKey.TAKE_LOOT, AccessibleKey.READ_DECK);
		}
		else if (m_curAccessibleState == AccessibleState.READING_STATS)
		{
			return AccessibleSpeech.PRESS_BACK_TO_GO_BACK;
		}
		return "";
    }

    public void OnGainedFocus()
    {
		if (m_curAccessibleState == AccessibleState.READING_PLAY_MENU)
        {
			m_accessibleMenu.StartReading();
        }
		else if(m_curAccessibleState == AccessibleState.CHOOSING_HERO_POWER)
		{
			m_AccessibleHeroPower.StartReading();
		}
		else if (m_curAccessibleState == AccessibleState.CHOOSING_TREASURE)
		{
			m_AccessibleTreasure.StartReading();
		}
		else if (m_curAccessibleState == AccessibleState.CHOOSING_TREASURE_REWARD)
		{
			m_AccessibleTreasureReward.StartReading();
		}
		else if (m_curAccessibleState == AccessibleState.CHOOSING_LOOT)
		{
			m_AccessibleLoot.StartReading();
		}
		else
        {
            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_TITLE));
        }
    }

    private void RetireFromAdventure()
    {
        m_retireButton.SetActive(value: false);
        AlertPopup.PopupInfo popupInfo = new AlertPopup.PopupInfo
        {
            m_headerText = GameStrings.Get("GLUE_ADVENTURE_DUNGEON_CRAWL_RETIRE_CONFIRMATION_HEADER"),
            m_text = GameStrings.Get("GLUE_ADVENTURE_DUNGEON_CRAWL_RETIRE_CONFIRMATION_BODY"),
            m_showAlertIcon = true,
            m_alertTextAlignmentAnchor = UberText.AnchorOptions.Middle,
            m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL
        };
		popupInfo.m_responseCallback = (AlertPopup.ResponseCallback)Delegate.CreateDelegate(typeof(AlertPopup.ResponseCallback), m_target, "OnRetirePopupResponse");
        DialogManager.Get().ShowPopup(popupInfo);
    }
    }
}
