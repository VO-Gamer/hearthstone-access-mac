using Hearthstone.Progression;
using PegasusShared;
using System;

namespace Accessibility
{
    class AccessibleHub : AccessibleScreen
    {
        private enum State { LOADING, MAIN_MENU, PLAY_RANKED_MENU_CHOOSE_FORMAT };

        private State m_curState = State.LOADING;

        private AccessibleMenu m_mainMenu;

        private static AccessibleHub s_instance = new AccessibleHub();

        internal static AccessibleHub Get()
        {
            return s_instance;
        }

        public void OnHubOpened()
        {
            try
            {
                SetupMainMenu();

                AccessibilityMgr.SetScreen(this);
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        // Darkmoon Faire Treasures load several seconds after the main menu appears (and change when one starts or
        // ends), so the menu is rebuilt when they do, keeping you on the same item, without reading it again
        private int m_treasuresIndex = -1;
        private bool m_listeningForTreasures;

        private void ListenForTreasures()
        {
            if (m_listeningForTreasures)
            {
                return;
            }
            var manager = LuckyDrawManager.Get();
            if (manager == null)
            {
                return;
            }
            manager.RegisterOnLuckyDrawStateUpdatedListeners(OnTreasuresUpdated);
            m_listeningForTreasures = true;
        }

        private void OnTreasuresUpdated(bool success, int boxId)
        {
            try
            {
                if (m_mainMenu == null || m_curState != State.MAIN_MENU || !AccessibilityMgr.IsCurrentScreen(this))
                {
                    return;
                }
                bool shown = m_treasuresIndex >= 0;
                bool open = AccessibilityUtils.CanSeeShop() && AccessibleLuckyDraw.GetOpenTreasures().Count > 0;
                if (shown == open)
                {
                    return;
                }
                int index = m_mainMenu.GetIndex();
                int oldTreasuresIndex = m_treasuresIndex;
                SetupMainMenu();
                if (open && m_treasuresIndex >= 0 && index >= m_treasuresIndex)
                {
                    index++;
                }
                else if (!open && oldTreasuresIndex >= 0 && index > oldTreasuresIndex)
                {
                    index--;
                }
                m_mainMenu.SetIndex(Math.Max(0, Math.Min(index, m_mainMenu.GetNumItems() - 1)));
                m_mainMenu.ContinueSilently();
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogDebug($"AccessibleHub.OnTreasuresUpdated: {e}");
            }
        }

        private void SetupMainMenu()
        {
            m_mainMenu = new AccessibleMenu(this, LocalizedText.HUB_MAIN_MENU_TITLE, null);
            var box = Box.Get();

            if (box.m_PlayButton.IsEnabled())
            {
                if (!GameUtils.HasCompletedApprentice())
                {
                    m_mainMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_HEARTHSTONE_PLAY_HEARTHSTONE), PlayCasual);
                }
                else
                {
                    m_mainMenu.AddOption(AccessibleKey.HUB_RANKED, LocalizationUtils.Get(LocalizationKey.SCREEN_HEARTHSTONE_PLAY_RANKED), OnPlayRanked);
                    m_mainMenu.AddOption(AccessibleKey.HUB_CASUAL, LocalizationUtils.Get(LocalizationKey.SCREEN_HEARTHSTONE_PLAY_CASUAL), PlayCasual);
                }
            }

            if (box.m_GameModesButton.IsEnabled())
                m_mainMenu.AddOption(AccessibleKey.HUB_MODES, LocalizedText.HUB_GAME_MODES_OPTION, OnClickModes);

             if (box.m_ArenaButton.IsEnabled())
                 m_mainMenu.AddOption(LocalizationUtils.Get(LocalizationKey.GLOBAL_ARENA), OnClickArena);
            if (box.m_BattleGroundsButton.IsEnabled())
                m_mainMenu.AddOption(AccessibleKey.HUB_BATTLEGROUNDS, LocalizedText.HUB_BATTLEGROUNDS_OPTION, OnClickBattlegrounds);
            if (box.m_CollectionButton.IsEnabled())
                m_mainMenu.AddOption(AccessibleKey.HUB_MY_COLLECTION, LocalizedText.HUB_MY_COLLECTION_OPTION, OnClickMyCollection);
            if (box.m_OpenPacksButton.IsEnabled())
            {
                var packs = Box.Get().m_OpenPacksButton.m_count.Text;
                HearthstoneAccess.Beside.Value("main menu", "pack count", packs, HearthstoneAccess.MenuData.PackCount); // roadmap Phase 4, log only
                m_mainMenu.AddOption(AccessibleKey.HUB_OPEN_PACKS, $"{LocalizationUtils.Get(LocalizationKey.GLOBAL_OPEN_PACKS)} {packs}", OnClickOpenPacks);
            }
			m_mainMenu.AddOption(AccessibleKey.HUB_JOURNAL, LocalizationUtils.Get(LocalizationKey.GLOBAL_JOURNAL), OnClickJournal);

            if (AccessibilityUtils.CanSeeShop() && box.m_StoreButton.IsEnabled())
			{
				m_mainMenu.AddOption(AccessibleKey.HUB_SHOP, LocalizationUtils.Get(LocalizationKey.GLOBAL_SHOP), OnClickShop);
			}

            ListenForTreasures();
            m_treasuresIndex = -1;
            if (AccessibilityUtils.CanSeeShop() && AccessibleLuckyDraw.GetOpenTreasures().Count > 0)
            {
                m_treasuresIndex = m_mainMenu.GetNumItems();
                m_mainMenu.AddOption(AccessibleKey.HUB_DARKMOON_FAIRE, GameStrings.Get("GLUE_LUCKY_DRAW_TITLE"), () => AccessibleLuckyDraw.OpenFromHub(this));
            }

            // The Black Market, while its event is on (new in the rewrite): what its button on the box does
            var blackMarket = UnityEngine.Object.FindFirstObjectByType<BlackMarketButton>();
            if (blackMarket != null && blackMarket.Field<bool>("m_buttonEnabledAndVisible"))
            {
                // The name the box button's tooltip shows ("Black Market" in English), so it's in the game's language
                m_mainMenu.AddOption(GameStrings.Get("GLUE_TOOLTIP_BUTTON_BLACK_MARKET_HEADLINE"), () => blackMarket.OpenBlackMarketShop());
            }
			m_mainMenu.AddOption(LocalizedText.HUB_HELP_OPTION, OnClickHelp);
            m_mainMenu.AddOption(LocalizedText.GAME_MENU_TITLE, OnClickGameMenu);
            m_mainMenu.AddOption(LocalizationUtils.Get(LocalizationKey.UI_SOCIAL_MENU_NAME), OnClickSocialMenu);

            m_curState = State.MAIN_MENU;
        }

        private void RereadMainMenu()
		{
            m_mainMenu?.StartReading();
            m_curState = State.MAIN_MENU;
		}

        private void OnClickGameMenu()
        {
            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.HUB_MAIN_MENU_OPTION_GAME_MENU, AccessibleKey.OPEN_GAME_MENU));
        }

        private void OnClickSocialMenu()
        {
            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.HUB_MAIN_MENU_OPTION_SOCIAL_MENU, AccessibleKey.OPEN_SOCIAL_MENU));
        }

        private void OnClickHelp()
        {
            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.HUB_MAIN_MENU_OPTION_HELP, AccessibleKey.HELP, AccessibleKey.TOGGLE_ACCESSIBILITY));
        }

        private void ClickPlay()
        {
            Box.Get().m_PlayButton.TriggerRelease();
        }

        private void OnClickModes()
        {
            Box.Get().m_GameModesButton.TriggerRelease();
        }

        private void OnClickArena()
        {
            Box.Get().m_ArenaButton.TriggerRelease();
        }

        private void OnClickBattlegrounds()
        {
            Box.Get().m_BattleGroundsButton.TriggerRelease();
        }

        private void OnClickMyCollection()
        {
            Box.Get().m_CollectionButton.TriggerRelease();
        }

        private void OnClickOpenPacks()
        {
            var openPacksButton = Box.Get().m_OpenPacksButton;
            if (openPacksButton.NumPacks() < 1)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_PACK_OPENING_NO_CARD_PACKS));
            }
            else
            {
                Box.Get().m_OpenPacksButton.TriggerRelease();
            }
        }

        private void OnClickJournal()
        {
            AccessibleWidgetUtils.TriggerButtonClicked(Box.Get().m_journalButtonWidget);
        }

        private void OnClickShop()
        {
            Box.Get().m_StoreButton.TriggerRelease();
        }

        #region Ranked and Casual
        private AccessibleMenu m_playRankedChooseFormatMenu;

        private void PlayCasual()
		{
            if (!AccessibleRankedUtils.PlayerHasCasualDecks())
			{
                NotifyNeedToBuildDeckFirst();
                return;
			}

            Options.SetInRankedPlayMode(false);
            Options.SetFormatType(FormatType.FT_STANDARD);
            ClickPlay();
		}

        private void OnPlayRanked()
		{
            if (CollectionManager.Get().ShouldAccountSeeStandardWild())
			{
                ReadPlayRankedChooseFormatMenu();
			}
            else if (AccessibleRankedUtils.PlayerHasStandardDecks())
			{
                PlayRankedStandard();
			}
            else
			{
                NotifyNeedToBuildDeckFirst();
			}
		}

		private void NotifyNeedToBuildDeckFirst()
		{
            AccessibilityMgr.Output(this, GameStrings.Get("GLOBAL_FRIENDLIST_CHALLENGE_CHALLENGER_NO_DECK"));
		}

		private void NotifyNoStandardDeck()
		{
            AccessibilityMgr.Output(this, GameStrings.Get("GLOBAL_FRIENDLIST_CHALLENGE_CHALLENGER_NO_STANDARD_DECK"));
		}

		private void EnterRankedMode(FormatType format)
		{
            Options.SetInRankedPlayMode(true);
            Options.SetFormatType(format);
            ClickPlay();
		}

		private void ReadPlayRankedChooseFormatMenu()
		{
            m_playRankedChooseFormatMenu = new AccessibleMenu(this, "", RereadMainMenu);

            m_playRankedChooseFormatMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_HEARTHSTONE_PLAY_STANDARD), PlayRankedStandard);
			m_playRankedChooseFormatMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_HEARTHSTONE_PLAY_WILD), PlayRankedWild);

			m_playRankedChooseFormatMenu.StartReading();
			m_curState = State.PLAY_RANKED_MENU_CHOOSE_FORMAT;
		}

		private void PlayRankedStandard()
		{
            if (!AccessibleRankedUtils.PlayerHasStandardDecks())
			{
                NotifyNoStandardDeck();
                return;
			}

            EnterRankedMode(FormatType.FT_STANDARD);
		}

		private void PlayRankedWild()
		{
            if (!AccessibleRankedUtils.PlayerCanPlayWild())
			{
                NotifyNeedToBuildDeckFirst();
                return;
			}

            EnterRankedMode(FormatType.FT_WILD);
		}

		#endregion

        public void HandleInput()
        {
            if (m_curState == State.MAIN_MENU)
            {
				m_mainMenu?.HandleAccessibleInput();
			}
			else if (m_curState == State.PLAY_RANKED_MENU_CHOOSE_FORMAT)
			{
                m_playRankedChooseFormatMenu?.HandleAccessibleInput();
			}
        }

		public string GetHelp()
        {
            switch (m_curState)
            {
                case State.MAIN_MENU:
                    return m_mainMenu?.GetHelp();
                case State.PLAY_RANKED_MENU_CHOOSE_FORMAT:
                    return m_playRankedChooseFormatMenu?.GetHelp();
                default:
                    break;
            }

            return "";
        }

        public void OnGainedFocus()
        {
            if (m_curState == State.MAIN_MENU)
            {
                SetupMainMenu(); // Incase we're returning from the journal and box railroading was updated.
                m_mainMenu?.StartReading();
            }
            else if (m_curState == State.PLAY_RANKED_MENU_CHOOSE_FORMAT)
			{
                m_playRankedChooseFormatMenu?.StartReading();
			}
        }
	}
}
