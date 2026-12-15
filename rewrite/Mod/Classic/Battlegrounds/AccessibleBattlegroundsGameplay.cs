using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // TODO: See all players list (start with mine inc. ranking)
    // TODO: Chenvaala hero power meter

    class AccessibleBattlegroundsGameplay : AccessibleGameplay
    {
        private bool m_refreshingTavern;

        private bool m_freezingTavern;
        private bool m_unfreezingTavern;

        private bool m_tavernFrozen;

        private bool m_upgradingTavern;

        private bool m_buyingDarkGift;

        private bool m_movingMinion;
        private bool m_movingMinionWaitingForHold; // Used to prevent "Sell?" while we wait for the minion to be held

        private bool m_buyingCard;
        private bool m_sellingMinion;

        private bool m_passingCard;
        private bool m_passingCardWaitingForHold;
        private Entity m_duosPassQuery; // the card Space asked to pass (Battlegrounds Duos)
        private bool m_viewingTeammatesBoard;

        private bool m_isShopPhase;
        private bool m_isCombatPhase;

        private bool m_hasAnyPlayerWonThisPhase; // Used to output ties when no player won a combat phase

        private bool m_wasShopPhasePopupShown; // Used for reconnects

        private AccessibleInGameState m_lastDescribedState; // Used for storing the state of the board (i.e. Entity clones) at the start of a combat phase

        private int m_numTeamsAlive; // Used for saying x players died at the start of recruit phase

        private AccessibleListOfItems<AccessibleBattlegroundsCard> m_teammatesChoiceCards;

		internal override void OnBattlegroundsCombatPhasePopupShown()
		{
            ResetStateBetweenPhases();
			AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE));
            StopReadingCard();
		}

		private void OnBattlegroundsCombatPhaseStart()
		{
            if (m_isCombatPhase)
			{
                // Kel'Thuzad would read twice as Bob transforms into the real Hero first and into Kel'Thuzad afterwards
                return;
			}

            m_isCombatPhase = true;
            m_hasAnyPlayerWonThisPhase = false;
            m_lastDescribedState = AccessiblePowerTaskListDescriber.Get().GetLastDescribedState();

            // Rewrite fix (22 November 2026): sometimes combat starts a moment before the game puts the opponent's
            // board out, which said "0 minions" and skipped the list. With no minions yet, wait for them (up to a
            // second, or until the fight ends) before saying who you face.
            var opposing = GameState.Get().GetOpposingSidePlayer();
            if (!IsOpponentDead(opposing) && opposing.GetBattlefieldZone().GetCardCount() == 0)
			{
                m_combatAnnouncementDue = Time.realtimeSinceStartup + 1f;
                return;
			}
            AnnounceCombatOpponent();
		}

        private float m_combatAnnouncementDue = -1f;

        // Says who you face, once their board is out (see OnBattlegroundsCombatPhaseStart)
        private void AnnounceWaitingCombatOpponent(bool now)
		{
            if (m_combatAnnouncementDue < 0f)
			{
                return;
			}
            if (!m_isCombatPhase)
			{
                m_combatAnnouncementDue = -1f;
                return;
			}
            if (!now && Time.realtimeSinceStartup < m_combatAnnouncementDue
                && GameState.Get().GetOpposingSidePlayer().GetBattlefieldZone().GetCardCount() == 0)
			{
                return;
			}
            m_combatAnnouncementDue = -1f;
            AnnounceCombatOpponent();
		}

        private void AnnounceCombatOpponent()
		{
			var opponent = GameState.Get().GetOpposingSidePlayer();

			var opponentHero = opponent.GetHero();
            var opponentTier = GetOpponentTavernTier(opponent);
            var opponentHealth = GetOpponentHealth(opponent);
            var opponentArmor = GetOpponentArmor(opponent);
            var opponentBattlefield = opponent.GetBattlefieldZone();
            var opponentMinions = opponentBattlefield.GetCards();
            var numOpponentMinions = opponentBattlefield.GetCardCount();

			var opponentHeroName = opponentHero.GetName();

            if (IsOpponentDead(opponent))
			{
				AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_START_DESCRIBE_AGAINST_DEAD_PLAYER,
                    opponentHeroName
				));
			}
            else if (opponentArmor > 0)
			{
				AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_START_DESCRIBE_INCLUDE_ARMOR,
                    opponentTier, opponentHeroName, opponentHealth, numOpponentMinions, opponentArmor
				));
			}
			else
			{
				AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_START_DESCRIBE,
                    opponentTier, opponentHeroName, opponentHealth, numOpponentMinions
			    ));
			}

            ReadOpponentMinions(opponentMinions);
		}

		private int GetOpponentHealth(Player opponent)
		{
            // Edge cases around Tutorial vs PVP

            var nextOpponentTile = PlayerLeaderboardManager.Get().GetNextOpponentTile();

            if (nextOpponentTile == null)
			{
                return opponent.GetHero().GetCurrentHealth();
			}
            else
			{
                return nextOpponentTile.Entity.GetCurrentHealth();
			}
		}

		private int GetOpponentArmor(Player opponent)
		{
            // Edge cases around Tutorial vs PVP

            var nextOpponentTile = PlayerLeaderboardManager.Get().GetNextOpponentTile();

            if (nextOpponentTile == null)
			{
                return opponent.GetHero().GetArmor();
			}
            else
			{
                return nextOpponentTile.Entity.GetArmor();
			}
		}

		private int GetOpponentTavernTier(Player opponent)
		{
            // Edge cases around Tutorial vs PVP

            var nextOpponentTile = PlayerLeaderboardManager.Get().GetNextOpponentTile();

            if (nextOpponentTile == null)
			{
                return opponent.GetHero().GetRealTimePlayerTechLevel();
			}
            else
			{
                return nextOpponentTile.Entity.GetRealTimePlayerTechLevel();
			}
		}

		private bool IsOpponentDead(Player opponent)
		{
            // Edge cases around Tutorial vs PVP

            var nextOpponentTile = PlayerLeaderboardManager.Get().GetNextOpponentTile();

            if (nextOpponentTile == null)
			{
                return opponent.GetHero().GetCurrentHealth() <= 0;
			}
            else
			{
                return nextOpponentTile.Entity.GetCurrentHealth() <= 0;
			}
		}

		private void ReadOpponentMinions(List<Card> opponentMinions)
		{
            var minionSummaries = new List<string>();

			foreach (var card in opponentMinions)
			{
                var accessibleCard = new AccessibleBattlegroundsCard(this, card);

                minionSummaries.Add(accessibleCard.GetMinionSummary());
			}

            AccessibilityMgr.Output(this, AccessibleSpeechUtils.HumanizeList(minionSummaries));
		}

		internal override void OnBattlegroundsShopPhasePopupShown()
		{
            AnnounceWaitingCombatOpponent(true);
            m_isCombatPhase = false;
            m_isShopPhase = false;
            m_tavernFrozen = false;

            // Prevent your opponent's hero became Bob speeches
            AccessiblePowerTaskListDescriber.Get().OnBattlegroundsHeroAttackPhaseEnd();

            if (!m_wasShopPhasePopupShown)
			{
				AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_RECRUIT_PHASE));

                var numTeamsAlive = AccessibleBattlegroundsLeaderboardMgr.Get().GetNumTeamsAlive();

                if (numTeamsAlive < m_numTeamsAlive)
				{
                    var numTeamsDied = m_numTeamsAlive - numTeamsAlive;
					AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_ENDED_N_PLAYERS_DIED, numTeamsDied));
					AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_ENDED_N_PLAYERS_REMAINING, numTeamsAlive));
				}

                m_numTeamsAlive = numTeamsAlive;
			}

			m_wasShopPhasePopupShown = true;
            StopReadingCard();
		}

		private void OnBattlegroundsShopPhaseStart()
		{
            m_isShopPhase = true;
			var player = GameState.Get().GetFriendlySidePlayer();

            if (player != null)
			{
                // Reconnects start before the player is set
				var gold = player.GetNumAvailableResources();
                var tavernTier = GetTavernTier(player);

				AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_RECRUIT_PHASE_START_DESCRIBE, tavernTier, gold));
			}

            // Read Bob's minions
			var bob = GameState.Get().GetOpposingSidePlayer();
            var minionsForSale = bob.GetBattlefieldZone().GetCards();

            if (minionsForSale.Count > 0)
            {
                var minionNames = new List<string>();

                foreach (var minion in minionsForSale)
				{
                    if (IsHiddenByTavernFilter(minion))
                    {
                        continue;
                    }
                    minionNames.Add(AccessibleSpeechUtils.GetEntityName(minion.GetEntity()));
				}

                if (minionNames.Count > 0)
                {
                    var newMinionsInShopMessage = AccessibleSpeechUtils.FormatZoneMovementText(minionNames,
                        LocalizationKey.BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_TAVERN,
                        LocalizationKey.BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_TAVERN
                    );
                    AccessibilityMgr.Output(this, newMinionsInShopMessage);
                }
            }
		}

        private void ResetState()
		{
            m_freezingTavern = false;
            m_unfreezingTavern = false;
            m_refreshingTavern = false;
            m_upgradingTavern = false;
            m_buyingDarkGift = false;
            m_rerollingHero = false;
            m_movingMinion = false;
            m_movingMinionWaitingForHold = false;
            m_buyingCard = false;
            m_sellingMinion = false;
            m_passingCard = false;
            m_passingCardWaitingForHold = false;
            m_duosPassQuery = null;
		}

		internal override void ReadPlayerResources()
		{
            if (m_viewingTeammatesBoard)
            {
                var viewer = TeammateBoardViewer.Get().GetViewer<TeammateGameModeButtonViewer>();
                int teammateGold = viewer.GetTeammateGold();
                int teammateMaxGold = viewer.GetTeammateMaxGold();
                // Player request (30 November 2026): "They have", not "You have", for the teammate's gold
                if (teammateGold != teammateMaxGold)
                {
                    AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_GOLD_OF", "They have {0} out of {1} gold", teammateGold, teammateMaxGold));
                }
                else
                {
                    AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_GOLD", "They have {0} gold", teammateGold));
                }
                return;
            }

            var player = GameState.Get().GetFriendlySidePlayer();
            int availableResources = player.GetNumAvailableResources();
            int totalResources = player.GetTag(GAME_TAG.RESOURCES);

            if (availableResources != totalResources && m_curState != AccessibleGameState.SHOP_CHOICE)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_GOLD_CURRENT_AND_TOTAL, availableResources, totalResources));
            }
            else
            {
                ReadAvailablePlayerResources();
            }
		}

		private void ReadAvailablePlayerResources()
		{
            int curResources = GameState.Get().GetFriendlySidePlayer().GetNumAvailableResources();
            LocalizationKey key = m_curState != AccessibleGameState.SHOP_CHOICE ? LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_GOLD : LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_CHRONUM;
            AccessibilityMgr.Output(this, LocalizationUtils.Format(key, curResources));
		}

		private void ReadRemainingPlayerResources()
		{
            int curGold = GameState.Get().GetFriendlySidePlayer().GetNumAvailableResources();
			AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_REMAINING_GOLD, curGold));
		}

		public override void HandleInput()
        {
            if (GameState.Get() == null || InputManager.Get() == null)
            {
                // Game hasn't even started yet
                return;
            }

            if (GameState.Get().IsMulliganPhase())
			{
                m_curPhase = AccessibleGamePhase.MULLIGAN;
			}
            else if (GameState.Get().IsGameOver())
            {
                m_curPhase = AccessibleGamePhase.GAME_OVER;
            }
            else if (GameState.Get().IsGameCreated())
            {
                m_curPhase = AccessibleGamePhase.PLAYING;
            }
            else
            {
                m_curPhase = AccessibleGamePhase.WAITING_FOR_GAME_TO_START;
            }

            if (AccessibleKey.READ_TOOLTIP.IsPressed())
            {
                HandleTooltipReading();
            }

            if (m_curPhase == AccessibleGamePhase.PLAYING)
			{
                HandleInGameInput();
			}
            else if (m_curPhase == AccessibleGamePhase.MULLIGAN)
			{
                HandleChooseHeroInput();
			}
        }

        private void HandleInGameInput()
        {
            if (m_justReconnected)
            {
                m_justReconnected = false;

                if (AccessibleGameplayUtils.IsInBattlegroundsShopPhase())
				{
                    OnBattlegroundsShopPhaseStart();
				}
                else if (AccessibleGameplayUtils.IsInBattlegroundsCombatPhase())
				{
                    OnBattlegroundsCombatPhaseStart();
				}

                GameState.Get().RegisterGameOverListener(OnGameOver);
                AccessiblePowerTaskListDescriber.Get().OnReconnected();
            }

            AnnounceWaitingCombatOpponent(false);
            UpdateState();

            try
            {
                UpdateMousePosition();
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
                StopReadingCard();
            }

            // Rewrite addition: the minion pool (Shift+O) has the keys while it's open
            bool inMatchPhase = AccessibleGameplayUtils.IsInBattlegroundsShopPhase() || AccessibleGameplayUtils.IsInBattlegroundsCombatPhase();
            if (m_minionPool != null && inMatchPhase)
            {
                m_minionPool.HandleInput();
                return;
            }
            if (inMatchPhase && m_typeFilterMenu == null && AccessibleKey.BATTLEGROUNDS_MINION_POOL.IsPressed())
            {
                m_minionPool = AccessibleMinionPoolBrowser.Open(this, () => m_minionPool = null);
                return;
            }

            if (AccessibleGameplayUtils.IsInBattlegroundsShopPhase())
			{
                HandleShopPhaseInput();
			}
            else if (AccessibleGameplayUtils.IsInBattlegroundsCombatPhase())
			{
                HandleCombatPhaseInput();
			}
        }

		private void UpdateMousePosition()
		{
            if (m_heldCard != null)
            {
                return;
            }

            if (m_cardBeingRead != null)
            {
                MoveMouseToCard(m_cardBeingRead.GetCard());
            }

            // Note: We can't hide the mouse ever or refreshes etc will stop working
		}

		private void HandleShopPhaseInput()
		{
            // Rewrite addition: the type filter's checklist has the keys while it's open (Control+F)
            if (m_typeFilterMenu != null)
            {
                if (!HandleTypeFilterSpace())
                {
                    m_typeFilterMenu.HandleAccessibleInput();
                }
                return;
            }
            if (AccessibleKey.BATTLEGROUNDS_TYPE_FILTER.IsPressed())
            {
                OpenTypeFilter();
                return;
            }
            if (AccessibleKey.BATTLEGROUNDS_TYPE_FILTER_PAUSE.IsPressed())
            {
                ToggleTypeFilterPause();
                return;
            }

            HandleGeneralShopPhaseInput();

            // Give pings priority, otherwise they get clobbered by virtual queries.
            HandlePingCardInput();

            // Handle virtual queries first so we can smoothly click a different key to cancel by reading something else simultaneously
            if (m_upgradingTavern && HandleUpgradingTavern())
			{
                return;
			}
            else if (m_freezingTavern && HandleFreezingTavern())
			{
                return;
			}
            else if (m_unfreezingTavern && HandleUnfreezingTavern())
			{
                return;
			}
            else if (m_refreshingTavern && HandleRefreshTavern())
			{
                return;
			}
            else if (m_buyingDarkGift && HandleBuyingDarkGift())
            {
                return;
            }

            // The card Space asked to pass: Enter or Space passes it, any other key lets it be (and does what it does)
            if (m_duosPassQuery != null)
            {
                if (AccessibleKey.CONFIRM.IsPressed() || AccessibleKey.SPACE.IsPressed())
                {
                    var entity = m_duosPassQuery;
                    m_duosPassQuery = null;
                    PassToTeammate(entity);
                    return;
                }
                if (Input.anyKeyDown)
                {
                    m_duosPassQuery = null;
                }
            }

            if (GameMgr.Get().IsBattlegroundDuoGame() && m_heldCard == null) HandleDuosPortalInput();

            switch(m_curState)
            {
                case AccessibleGameState.MAIN_OPTION_MODE:
                    HandleCardReadingInput();
                    HandleCheckStatusKeys();
                    HandleMainOptionMode();
                    return;
                case AccessibleGameState.SUB_OPTION_MODE:
                    HandleCheckStatusKeys();
                    HandleSubOptionMode();
                    return;
                case AccessibleGameState.CHOICE_MODE:
                    HandleCheckStatusKeys();
                    bool canHandleChoiceMode=HandleChoiceMode();
                    if(!canHandleChoiceMode) HandleTargetMode();
                    return;
                                        case AccessibleGameState.CHOICE_MODE_CHOICES_HIDDEN:
                    HandleCheckStatusKeys();
                    HandleZoneSelection();
                    HandleZoneInput();
                    HandleCardReadingInput();
                    if (AccessibleKey.READ_NEXT_VALID_ITEM.IsPressed())
                    {
                        ChoiceCardMgr.Get().GetToggleButton().TriggerRelease();
                    }
                    return;
                case AccessibleGameState.TARGET_MODE:
                    HandleCheckStatusKeys();
                    HandleTargetMode();
                    return;
                case AccessibleGameState.SUMMONING_MINION:
                    HandleCardReadingInput();
                    HandleCheckStatusKeys();
                    HandleCardPlacement();
                    // TODO: Check base file to see what this is HandleTradeCardWhenHoldingCardInput();
                    return;
                case AccessibleGameState.BUYING_CARD:
                    HandleCheckStatusKeys();
                    HandleBuyingCard();
                    return;
                case AccessibleGameState.SELLING_MINION:
                    HandleCheckStatusKeys();
                    HandleSellingMinion();
                    return;
                case AccessibleGameState.MOVING_MINION:
                    HandleCheckStatusKeys();
                    HandleMovingMinion();
                    return;
                case AccessibleGameState.PLAYING_CARD:
                    HandleCardReadingInput();
                    HandleCheckStatusKeys();
                    HandlePlayingCard();
                    return;
                case AccessibleGameState.READING_LEADERBOARD:
                    HandleReadLeaderboardInput();
                    return;
                    case AccessibleGameState.PASSING_CARD:
                    HandleCheckStatusKeys();
                    HandlePassingCard();
                    return;
                    case AccessibleGameState.VIEWING_TEAMMATES_BOARD:
                    case AccessibleGameState.TEAMMATES_CHOICES_HIDDEN:
                    HandleCardReadingInput();
                    HandleCheckStatusKeys();
                    HandleViewingTeammatesBoard();
                    return;
                    case AccessibleGameState.VIEWING_TEAMMATES_CHOICES:
                    HandleCheckStatusKeys();
                    HandleViewingTeammatesChoices();
                    return;
                case AccessibleGameState.SHOP_CHOICE:
                    HandleCardReadingInput();
                    HandleCheckStatusKeys();
                    HandleShopChoice();
                    return;
                default:
                    return;
            }
		}

        private void HandleDuosPortalInput()
        {
            if (AccessibleKey.BATTLEGROUNDS_DUOS_SWITCH_TO_TEAMMATES_BOARD.IsPressed() || (!HearthstoneAccess.Platform.OS.IsWindows && AccessibleKey.BATTLEGROUNDS_DUOS_SWITCH_TO_TEAMMATES_BOARD_MAC.IsPressed()) || NativeKeys.ControlTabPressed)
            {
                ClickDuosPortal();
            }
        }

        private static void ClickDuosPortal()
        {
            var portal = TeammateBoardViewer.Get()?.GetDuosPortal();
            AccLog.Print($"[MacDiag] teammate board key pressed, portal found={portal != null}, {DuosPortalState()}");
            portal?.PortalPushed();
            if (portal != null)
            {
                // Checked a moment later: if the view didn't change, say so (and log why)
                s_portalPressedWhileViewing = TeammateBoardViewer.Get().IsViewingTeammate();
                s_portalCheckAt = Time.realtimeSinceStartup + 2f;
            }
        }

        // Rewrite fix (28 November 2026): say which board you're on when it changes (build 54 had these messages but
        // never said them, so Control+Tab gave no answer). Used wherever the view is read, the hero choice included.
        // Rewrite change (9 December 2026, player chose it): said even when zone names are skipped in the mod options
        // (F3). With them skipped (the player's setting), a switch that worked got no answer at all, while one that
        // didn't said "Couldn't switch boards right now"; the 2v2 Tavern Brawl's board message is always said too.
        private void UpdateViewingTeammate()
        {
            var was = m_viewingTeammatesBoard;
            m_viewingTeammatesBoard = IsViewingTeammatesBoard();
            if (was == m_viewingTeammatesBoard)
            {
                return;
            }
            s_portalCheckAt = -1f;
            AccLog.Print($"[MacDiag] duos view changed: viewing teammate={m_viewingTeammatesBoard}, {TeammateChoicesDiag()}");
            // The card being read was on the other board: start fresh (the first key read that old card)
            StopReadingCard();
            AccessibilityMgr.Output(this, LocalizationUtils.Get(m_viewingTeammatesBoard
                ? LocalizationKey.BATTLEGROUNDS_DUOS_GAMEPLAY_SWITCH_TO_TEAMMATES_BOARD
                : LocalizationKey.BATTLEGROUNDS_DUOS_GAMEPLAY_SWITCH_TO_PLAYERS_BOARD));
        }

        // NOTE (30 November 2026, the real cause of the missing trinket options): the game's teammate viewers
        // (TeammateViewer and its subclasses) derive from UnityEngine.Object but are made with "new", so Unity's ==
        // says they're null even when they're there. "viewer == null" was always true, the choice code returned early,
        // and the teammate's choices were never read. Test them with "is null" / ReferenceEquals, never == or !=.
        // The partner's choice viewer. Rewrite fix (30 November 2026): looking it up in TeammateBoardViewer's viewer list
        // found nothing in a real game ("no viewer" in every [MacDiag] line), so the partner's trinket options were never
        // read on their board. The viewer the game passes to AddDiscoverEntitiesToViewer is kept and used first.
        private static TeammateDiscoverViewer s_teammateDiscoverViewer;
        private static TeammateBoardViewer s_teammateDiscoverBoard;

        internal static void RememberTeammateDiscoverViewer(TeammateDiscoverViewer viewer)
        {
            s_teammateDiscoverViewer = viewer;
            s_teammateDiscoverBoard = TeammateBoardViewer.Get();
        }

        // Only the one from this game's board (a new game has a new TeammateBoardViewer)
        internal static TeammateDiscoverViewer TeammateDiscoverViewerOrNull()
        {
            var board = TeammateBoardViewer.Get();
            if (board == null)
            {
                return null;
            }
            if (!(s_teammateDiscoverViewer is null) && ReferenceEquals(board, s_teammateDiscoverBoard))
            {
                return s_teammateDiscoverViewer;
            }
            return board.GetViewer<TeammateDiscoverViewer>();
        }

        // Diagnostics (30 November 2026): the partner's trinket options weren't read on their board while they chose
        internal string TeammateChoicesDiag()
        {
            try
            {
                var viewer = TeammateDiscoverViewerOrNull();
                if (viewer is null)
                {
                    var list = TeammateBoardViewer.Get()?.Field<List<TeammateViewer>>("m_teammateViewers");
                    return "teammate choices: no viewer (board " + (TeammateBoardViewer.Get() != null) + ", viewers: "
                        + (list == null ? "none" : string.Join(", ", list.Select(v => v?.GetType().Name ?? "null"))) + ")";
                }
                var state = viewer.Field<ChoiceCardMgr.ChoiceState>("m_discoverCardsState");
                return $"teammate choices: cards={viewer.GetChoiceCards().Count}, shown={viewer.IsShowingChoices()}, active={viewer.Field<bool>("m_discoverActive")}, "
                    + $"trinket={state?.m_isMagicItemDiscover}, shopChoice={state?.m_isShopChoice}, list={m_teammatesChoiceCards != null}, "
                    + $"state={m_curState}, held={m_heldCard != null}, turn={m_playerTurn}";
            }
            catch (Exception e)
            {
                return "teammate choices: " + e.Message;
            }
        }

        private static float s_portalCheckAt = -1f;
        private static bool s_portalPressedWhileViewing;

        // Rewrite addition (28 November 2026): Control+Tab sometimes didn't switch boards, silently
        private void CheckPortalPress()
        {
            if (s_portalCheckAt < 0f || Time.realtimeSinceStartup < s_portalCheckAt)
            {
                return;
            }
            s_portalCheckAt = -1f;
            var viewer = TeammateBoardViewer.Get();
            if (viewer == null || viewer.IsViewingTeammate() != s_portalPressedWhileViewing)
            {
                return;
            }
            AccLog.Print($"[MacDiag] portal press didn't change the view: {DuosPortalState()}");
            AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_CANT_SWITCH_BOARDS", "Couldn't switch boards right now"));
        }

        // The game's own reasons a portal press can do nothing, for the log
        private static string DuosPortalState()
        {
            try
            {
                var viewer = TeammateBoardViewer.Get();
                if (viewer == null)
                {
                    return "no teammate viewer";
                }
                var portal = viewer.GetDuosPortal();
                const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
                object F(object o, string name) => o?.GetType().GetField(name, any)?.GetValue(o);
                var game = GameState.Get()?.GetGameEntity();
                return $"clickable={F(portal, "m_clickable")}, blocked={F(viewer, "m_blockViewTeammate")}, transitioning={F(viewer, "m_transitioningToTeammateView")}, "
                    + $"viewing={viewer.IsViewingTeammate()}, delay={viewer.m_transitionToTeammateDelay}, timeScale={Time.timeScale}, "
                    + $"shop={game?.IsInBattlegroundsShopPhase()}, combat={game?.IsInBattlegroundsCombatPhase()}, viewer active={viewer.isActiveAndEnabled}";
            }
            catch (Exception e)
            {
                return "state unknown: " + e.Message;
            }
        }

        internal override void HandleCheckStatusKeys()
        {
            base.HandleCheckStatusKeys();

            if (AccessibleKey.BATTLEGROUNDS_READ_NEXT_OPPONENT_STATS.IsPressed())
            {
                AccessibleBattlegroundsLeaderboardMgr.Get().ReadNextOpponent();
            }
            else if (AccessibleKey.BATTLEGROUNDS_READ_MY_STATS.IsPressed())
			{
                AccessibleBattlegroundsLeaderboardMgr.Get().ReadMyself();
			}
            else if (AccessibleKey.BATTLEGROUNDS_READ_NEXT_OPPONENT_STATS_TO_END.IsPressed())
            {
                AccessibleBattlegroundsLeaderboardMgr.Get().ReadNextOpponentToEnd();
            }
            else if (AccessibleKey.BATTLEGROUNDS_READ_MY_STATS_TO_END.IsPressed())
			{
                AccessibleBattlegroundsLeaderboardMgr.Get().ReadMyselfToEnd();
			}
            else if (AccessibleKey.BATTLEGROUNDS_READ_LEADERBOARD.IsPressed())
			{
                AccessibleBattlegroundsLeaderboardMgr.Get().StartReadingLeaderboard();
			}
            else if (AccessibleKey.BATTLEGROUNDS_READ_RACES_IN_GAME.IsPressed())
			{
                ReadRacesAndAnomaly();
			}
            else if (AccessibleKey.BATTLEGROUNDS_READ_HERO_BUDDY.IsPressed())
			{
                ReadHeroBuddy();
			}
            else if (AccessibleKey.BATTLEGROUNDS_READ_TRINKETS.IsPressed())
            {
                ReadTrinkets(Player.Side.FRIENDLY);
            }
        }

		internal AccessibleInGameState GetStateAtStartOfCombat()
		{
            return m_lastDescribedState;
		}

		private void ReadHeroBuddy()
        {
            if (!GameState.Get().BattlegroundAllowBuddies())
            {
                return;
            }
            var heroBuddyCard = GetHeroBuddyCard();

            if (heroBuddyCard == null)
            {
                return;
            }

            m_cardBeingRead = new AccessibleBattlegroundsHeroBuddyCard(this, heroBuddyCard, GetPlayerHero());
            m_curZone = heroBuddyCard.GetAccessibleZone();
            m_cardBeingRead.ReadLine();
        }

        private void ReadTrinkets(Player.Side side)
        {
            if (!GameState.Get().BattlegroundsAllowTrinkets())
            {
                return;
            }
            VirtualZone zone = GetTrinketsZone(side);
            if (zone == null || zone.GetCardCount() == 0)
            {
                return;
            }
            SeeZone(zone);
        }

        private VirtualZone GetTrinketsZone(Player.Side side)
        {
            // Normally every trinket gets its own individual zone, but we put them into a single virtual zone to avoid introducing special case code in AccessibleGameplay.

            if (m_viewingTeammatesBoard && side == Player.Side.FRIENDLY)
            {
                return TeammateBoardViewer.Get().GetViewer<TeammateHeroViewer>().GetTrinketVirtualZone();
            }

            var ret = new VirtualZone();
            foreach (var zone in ZoneMgr.Get().FindZonesOfType<ZoneBattlegroundTrinket>(side))
            {
                var card = zone.GetFirstCard();
                if (card != null)
                {
                    ret.UpdateCardPosition(card, zone.slot);
                }
            }
            return ret;
        }


		private void ReadRacesAndAnomaly()
		{
            var racesInGame = BaconShopHelpers.GetAvailableRacesText();
            if (racesInGame != null)   AccessibilityMgr.Output(this, racesInGame);
            var anomalyText = GetAnomalyText();
            if (anomalyText != null)   AccessibilityMgr.Output(this, anomalyText);
		}

        private string GetAnomalyText()
        {
            var anomalyId = GameState.Get().GetGameEntity().GetAnomalyId();
            if (anomalyId == 0)
            {
                return null;
            }

            if (GameState.Get().IsMulliganManagerActive())
            {
                return AccessibleCardUtils.GetAnomalyText(anomalyId);
            }

            var anomalyCard = ZoneMgr.Get().FindZoneOfType<ZoneBattlegroundAnomaly>(Player.Side.NEUTRAL)?.GetFirstCard();
            if (anomalyCard == null)
            {
                return null;
            }

            return LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_ANOMALY, anomalyCard.GetEntity().GetName(), anomalyCard.GetEntity().GetCardTextInHand());
        }

		private void HandleGeneralShopPhaseInput()
		{
            if (AccessibleKey.END_TURN.IsPressed())
			{
                var secondsRemaining = TurnTimer.Get().GetSecondsRemaining();

                if (secondsRemaining > 0)
				{
					AccessibilityUtils.OutputSecondsRemaining(secondsRemaining);
				}
			}
		}

		private void HandleBuyingCard()
		{
            AccessibleInputMgr.MoveMouseTo(GameState.Get().GetFriendlySidePlayer().GetHeroCard());

            HandleForcedConfirmOrCancel(() => ConfirmDrop(HearthstoneAccess.ClassicDrops.Intent.Buy), CancelActionWithHeldCard);
		}

		private void HandleSellingMinion()
		{
            AccessibleInputMgr.MoveMouseTo(GameState.Get().GetOpposingSidePlayer().GetHeroCard());

            HandleForcedConfirmOrCancel(() => ConfirmDrop(HearthstoneAccess.ClassicDrops.Intent.Sell), CancelActionWithHeldCard);
		}

        private void HandlePassingCard()
        {
            AccessibleInputMgr.MoveMouseTo(TeammateBoardViewer.Get().GetDuosPortal());

            HandleForcedConfirmOrCancel(() => ConfirmDrop(HearthstoneAccess.ClassicDrops.Intent.Pass), CancelActionWithHeldCard, true);
        }

		private bool HandleFreezingTavern()
		{
            return HandleSmoothConfirmOrCancel(ForceFreezeOrUnfreezeTavern, ResetState, AccessibleKey.FREEZE_TAVERN);
		}

		private bool HandleUnfreezingTavern()
		{
            return HandleSmoothConfirmOrCancel(ForceFreezeOrUnfreezeTavern, ResetState, AccessibleKey.FREEZE_TAVERN);
		}

		private bool HandleUpgradingTavern()
		{
            return HandleSmoothConfirmOrCancel(ForceUpgradeTavern, ResetState, AccessibleKey.UPGRADE_TAVERN);
		}

		internal bool IsInShopPhase()
		{
            return m_isShopPhase;
		}

		internal bool IsInCombatPhase()
		{
            return m_isCombatPhase;
		}

		private bool HandleRefreshTavern()
		{
			return HandleSmoothConfirmOrCancel(ForceRefreshTavern, ResetState, AccessibleKey.REFRESH_TAVERN);
		}

		private bool HandleBuyingDarkGift()
		{
			return HandleSmoothConfirmOrCancel(ForceBuyDarkGift, ResetState, AccessibleKey.BATTLEGROUNDS_BUY_DARK_GIFT);
		}

		private bool HandleReadLeaderboardInput()
		{
            return AccessibleBattlegroundsLeaderboardMgr.Get().HandleAccessibleInput();
		}

        private void ConfirmActionByClicking()
		{
			ResetState();
			AccessibleInputMgr.ClickLeftMouseButton();
		}

        // Roadmap phase 1 (14 December 2026): the drop is noted first (ResetState lets go of the card), so the game
        // takes where it goes from the mod (ClassicDrops)
        private void ConfirmDrop(HearthstoneAccess.ClassicDrops.Intent intent, string detail = null)
        {
            NoteDrop(intent, Player.Side.FRIENDLY, detail);
            ConfirmActionByClicking();
        }

        private void CancelActionWithHeldCard()
		{
            ResetState();
            AccessibleInputMgr.ClickRightMouseButton();
		}

		private void HandleForcedConfirmOrCancel(Action confirmAction, Action cancelAction, bool includeSpaceAsWell=false)
        {
            if (AccessibleKey.CONFIRM.IsPressed() ||
                (includeSpaceAsWell && AccessibleKey.SPACE.IsPressed()))
            {
                confirmAction();
			}
			else if (AccessibleKey.BACK.IsPressed())
            {
                cancelAction();
            }
        }

		private bool HandleSmoothConfirmOrCancel(Action confirmAction, Action cancelAction, AccessibleKey originalKey)
        {
            // Note: OriginalKey is used to make it so e.g. pressing U twice forces a tavern upgrade the same way that U+Enter would as players
            // are used to this due to the end turn behaviour
            if (AccessibleKey.CONFIRM.IsPressed() || originalKey.IsPressed())
            {
                confirmAction();
                return true;
			}
			else if (!Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift) && Input.anyKeyDown) // Ignore Shift for cancelation purposes so that we can still ping game mode buttons
            {
                cancelAction();
            }

            return false;
        }

		private void HandleCombatPhaseInput()
		{
			HandleCardReadingInput();
			HandleCheckStatusKeys();
			HandleZoneInput();
			HandleValidOptionsSelectionInput();
			HandleZoneSelection();

            if (AccessibleKey.BATTLEGROUNDS_READ_OPPONENT_TRINKETS.IsPressed())
            {
                ReadTrinkets(Player.Side.OPPOSING);
            }
		}

		private void UpdateState()
		{
            try
            {
                UpdateCardBeingReadState();
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
                StopReadingCard();
            }

            m_heldCard = InputManager.Get().GetHeldCard();
            m_playerTurn = GameState.Get().IsFriendlySidePlayerTurn();

            ResetChoiceCardsIfNecessary();
            ReadStateAfterClosingLeaderboardIfNecessary();

            if (m_heldCard == null)
            {
                m_movingMinion = false;
            }
            else if (m_movingMinionWaitingForHold)
			{
                m_movingMinionWaitingForHold = false;
                m_movingMinion = true;
			}
            else if (m_passingCardWaitingForHold)
            {
                m_passingCardWaitingForHold = false;
                m_passingCard = true;
            }

            m_prevState = m_curState;
            m_prevResponseMode = m_curResponseMode;
            m_curResponseMode = GameState.Get().GetResponseMode();
            UpdateViewingTeammate();
            CheckPortalPress();

            // Proper states
            if (!m_playerTurn)
            {
                m_curState = AccessibleGameState.WAITING;
            }
            else if (AccessibleBattlegroundsLeaderboardMgr.Get().IsReadingLeaderboard())
            {
                m_curState = AccessibleGameState.READING_LEADERBOARD;
            }
            else if (m_heldCard != null)
            {
                if (m_heldCard.GetEntity().GetCardType() == TAG_CARDTYPE.BATTLEGROUND_SPELL && m_heldCard.GetEntity().GetZone() == TAG_ZONE.PLAY && m_heldCard.GetEntity().IsControlledByOpposingSidePlayer())
                {
                    m_curState = AccessibleGameState.BUYING_CARD;
                    if (m_curState != m_prevState)
                    {
                        var spellName = AccessibleSpeechUtils.GetEntityName(m_heldCard.GetEntity());
                        AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_QUERY_BUY_MINION, spellName));
                    }
                }
                else if (m_passingCard)
                {
                    m_curState = AccessibleGameState.PASSING_CARD;
                    if (m_prevState != m_curState)
                    {
                        var cardName = AccessibleSpeechUtils.GetEntityName(m_heldCard.GetEntity());
                        AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_DUOS_GAMEPLAY_QUERY_PASS_CARD, cardName));
                    }
                }
                else if (m_heldCard.GetEntity().IsMinion())
                {
                    var entity = m_heldCard.GetEntity();
                    var zone = entity.GetZone();

                    if (zone == TAG_ZONE.PLAY)
					{
                        if (entity.IsControlledByFriendlySidePlayer() && m_movingMinion)
						{
                            m_curState = AccessibleGameState.MOVING_MINION;
						}
                        else if (entity.IsControlledByFriendlySidePlayer() && m_sellingMinion)
						{
							m_curState = AccessibleGameState.SELLING_MINION;

                            if (m_curState != m_prevState)
							{
                                var minionName = AccessibleSpeechUtils.GetEntityName(entity);
								AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_QUERY_SELL_MINION, minionName));
							}
						}
                        else if (m_buyingCard)
						{
							m_curState = AccessibleGameState.BUYING_CARD;

                            if (m_curState != m_prevState)
							{
                                var minionName = AccessibleSpeechUtils.GetEntityName(entity);
								AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_QUERY_BUY_MINION, minionName));
							}
						}
					}
                    else if (m_prevState != AccessibleGameState.PASSING_CARD)
					{
						m_curState = AccessibleGameState.SUMMONING_MINION;
					}
                }
                else if (GameState.Get().IsInMainOptionMode())
                {
                    m_curState = AccessibleGameState.PLAYING_CARD;
                }
            }
            else if (m_viewingTeammatesBoard)
            {
                m_curState = AccessibleGameState.VIEWING_TEAMMATES_BOARD;

                var teammateDiscoverViewer = TeammateDiscoverViewerOrNull();
                if (teammateDiscoverViewer is null)
                {
                    return;
                }
                if (teammateDiscoverViewer.IsActive())
                {
                    m_curState = teammateDiscoverViewer.IsShowingChoices() ? AccessibleGameState.VIEWING_TEAMMATES_CHOICES : AccessibleGameState.TEAMMATES_CHOICES_HIDDEN;

                    if (m_curState != m_prevState)
                    {
                        if (m_curState == AccessibleGameState.VIEWING_TEAMMATES_CHOICES)
                        {
                            AccessibilityMgr.Output(this, GameStrings.Get("GAMEPLAY_CHOOSE_ONE"));
                            m_teammatesChoiceCards.StartReading();
                        }
                        else if (m_curState == AccessibleGameState.TEAMMATES_CHOICES_HIDDEN)
                        {
                            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_CHOICES_HIDDEN));
                        }
                    }
                }
            }
            else if (GameState.Get().IsInMainOptionMode())
            {
				m_curState = AccessibleGameState.MAIN_OPTION_MODE;
			}
			else if (GameState.Get().IsInSubOptionMode())
            {
                m_curState = AccessibleGameState.SUB_OPTION_MODE;
            }
            else if (GameState.Get().IsInChoiceMode())
            {
                if (ChoiceCardMgr.Get().IsFriendlyShopChoice())
                {
                    m_curState = AccessibleGameState.SHOP_CHOICE;

                    if (m_prevState != m_curState)
                    {
                        AccessibilityMgr.Output(this, LocalizedText.GLOBAL_TIMEWARP);
                    }
                    }
                else if (IsTargetChoice() || ChoiceCardMgr.Get().IsShowingFriendlyCards())
                {
                    m_curState = AccessibleGameState.CHOICE_MODE;
                }
                else
                {
                    m_curState = AccessibleGameState.CHOICE_MODE_CHOICES_HIDDEN;
                }
            }
            else if (GameState.Get().IsInTargetMode())
            {
                m_curState = AccessibleGameState.TARGET_MODE;
            }
            else
            {
                // Normally happens in between turns (i.e. after button press but before response) due to network time
                m_curState = AccessibleGameState.UNKNOWN;
            }
		}

        private bool IsViewingTeammatesBoard()
        {
            if (!GameMgr.Get().IsBattlegroundDuoGame())
            {
                return false;
            }
            return TeammateBoardViewer.Get()?.IsViewingTeammate() ?? false;
        }

		private void ReadStateAfterClosingLeaderboardIfNecessary()
		{
            if (m_prevState == m_curState || m_prevState != AccessibleGameState.READING_LEADERBOARD)
			{
                return;
			}

            if (m_curState == AccessibleGameState.CHOICE_MODE || m_curState == AccessibleGameState.SUB_OPTION_MODE)
            {
                m_accessibleChoiceCards.StartReading();
            }

            else if (m_cardBeingRead != null && m_cardBeingRead.GetCard() != null)
			{
                // Reread zone regardless
                var card = m_cardBeingRead.GetCard();
				ReadZoneChangeIfNecessary(card, null, card.GetAccessibleZone(), true);
				m_cardBeingRead.Reset();
                var speech = m_cardBeingRead.GetLine(0);

				if (ShouldReadCardAsList(card))
				{
					var zonePos = card.GetAccessibleZone().FindCardPos(card); // card.GetAccessibleZonePosition() isn't trustworthy. Wasn't working for secrets
					AccessibilityMgr.Output(this, AccessibleSpeech.MENU_OPTION(speech, zonePos, card.GetAccessibleZone().GetCardCount()));
				}
                else
				{
                    AccessibilityMgr.Output(this, speech);
				}
			}
		}

		private void OnCombatPhaseCombatEnded()
		{
            if (m_hasAnyPlayerWonThisPhase)
			{
                // Heroes gain atk twice (one for tavern tier and one for all minions)
                return;
			}

			m_hasAnyPlayerWonThisPhase = true;
            AnnounceWaitingCombatOpponent(true);

			var numPlayerMinions = GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetCardCount();
            var numOpponentMinions = GameState.Get().GetOpposingSidePlayer().GetBattlefieldZone().GetCardCount();

            if (numPlayerMinions > numOpponentMinions)
			{
				AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_ENDED_PLAYER_WON, numPlayerMinions));
			}
            else if (numOpponentMinions > numPlayerMinions)
			{
				AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_COMBAT_PHASE_ENDED_OPPONENT_WON, numOpponentMinions));
			}

            // Note: ties are narrated in OnMainStepEnd as we have no proper way of knowing before then i.e. OnCombatPhaseCombatEnded is not invoked if no Hero launches
            // an attack
		}

		protected override void ReadOpponentZoneName()
		{
            if (AccessibleGameplayUtils.IsInBattlegroundsShopPhase())
			{
				AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_ZONE_MINIONS_FOR_SALE));
			}
			else
			{
                base.ReadOpponentZoneName();
			}
		}

		protected override void ReadOpponentMinionsEmpty()
		{
            if (AccessibleGameplayUtils.IsInBattlegroundsShopPhase())
			{
				AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_SEE_ZONE_MINIONS_FOR_SALE_EMPTY));
			}
            else
			{
                base.ReadOpponentMinionsEmpty();
			}
		}

        protected override void SeePlayerWeapon()
        {
            var bgQuestReward = GameState.Get().GetFriendlySidePlayer().GetQuestRewardCard();

            if (bgQuestReward != null)
			{
                FocusOnCard(bgQuestReward, false);
			}

            // TODO: Buddy meter
        }

        protected override void SeeOpponentWeapon()
        {
            var bgQuestReward = GameState.Get().GetOpposingSidePlayer().GetQuestRewardCard();

            if (bgQuestReward != null)
			{
                FocusOnCard(bgQuestReward, false);
			}

            // TODO: Buddy meter
        }

        private void HandleMainOptionMode()
        {
            HandleZoneInput();
            HandleValidOptionsSelectionInput();
            HandleZoneSelection();

            if (AccessibleKey.FREEZE_TAVERN.IsPressed())
			{
                QueryFreezeOrUnfreezeTavern();
			}
            else if (AccessibleKey.FORCE_FREEZE_TAVERN.IsPressed())
			{
                ForceFreezeOrUnfreezeTavern();
			}
            else if (AccessibleKey.UPGRADE_TAVERN.IsPressed())
			{
                QueryUpgradeTavern();
			}
            else if (AccessibleKey.FORCE_UPGRADE_TAVERN.IsPressed())
			{
                ForceUpgradeTavern();
			}
            else if (AccessibleKey.REFRESH_TAVERN.IsPressed())
			{
                QueryRefreshTavern();
			}
            else if (AccessibleKey.FORCE_REFRESH_TAVERN.IsPressed())
			{
                ForceRefreshTavern();
			}
            else if (AccessibleKey.BATTLEGROUNDS_BUY_DARK_GIFT.IsPressed())
            {
                QueryDarkGift();
            }
            else if (AccessibleKey.BATTLEGROUNDS_FORCE_BUY_DARK_GIFT.IsPressed())
            {
                ForceBuyDarkGift();
            }
            else if (AccessibleKey.CONFIRM.IsPressed())
            {
                ClickCard();
            }
            else if (AccessibleKey.BATTLEGROUNDS_ACTIVATE_MINION.IsPressed() || AccessibleKey.BATTLEGROUNDS_ACTIVATE_MINION_ALT.IsPressed())
            {
                TriggerActivateAbility  ();
            }
            else if (AccessibleKey.SPACE.IsPressed())
			{
                ClickCardForMovingOrPassing();
			}
        }

        private void HandleShopChoice()
        {
            HandleZoneInput();
            // HandleValidOptionsSelectionInput();
            HandleZoneSelection();

            if (AccessibleKey.CONFIRM.IsPressed() && m_cardBeingRead != null)
            {
                InputManager.Get().DoNetworkResponse(m_cardBeingRead.GetCard().GetEntity());
            }
        }

        private void HandleViewingTeammatesBoard()
        {
            HandleZoneInput();
            HandleZoneSelection();

            if (AccessibleKey.FREEZE_TAVERN.IsPressed())
			{
                QueryFreezeOrUnfreezeTavern();
			}
            else if (AccessibleKey.UPGRADE_TAVERN.IsPressed())
			{
                QueryUpgradeTavern();
			}
            else if (AccessibleKey.REFRESH_TAVERN.IsPressed())
			{
                QueryRefreshTavern();
			}

            if (m_curState == AccessibleGameState.TEAMMATES_CHOICES_HIDDEN && AccessibleKey.READ_NEXT_VALID_ITEM.IsPressed())
            {
                TeammateDiscoverViewerOrNull().GetToggleButton().TriggerRelease();
            }
        }

        private void HandleViewingTeammatesChoices()
        {
            if (m_teammatesChoiceCards == null)
            {
                return;
            }

            m_cardBeingRead = m_teammatesChoiceCards.GetItemBeingRead();
            if (AccessibleKey.READ_NEXT_VALID_ITEM.IsPressed())
            {
                TeammateDiscoverViewerOrNull().GetToggleButton().TriggerRelease();
            }
            else
            {
                m_teammatesChoiceCards.HandleAccessibleInput();
            }
        }

        private void ClickCard()
        {
            if (m_cardBeingRead == null)
            {
                return;
            }

			ResetState();

            var entity = m_cardBeingRead.GetCard().GetEntity();

            if (entity.GetZone() == TAG_ZONE.PLAY)
			{
				if (entity.IsControlledByFriendlySidePlayer())
				{
					m_sellingMinion = true;
				}
                else
				{
					m_buyingCard = true;
				}
			}

            AccessibleInputMgr.ClickLeftMouseButton();
        }

        private void TriggerActivateAbility()
        {
            if (m_cardBeingRead == null)
            {
                return;
            }

            var card = m_cardBeingRead.GetCard();

            // Filter out cards that aren't eligible to begin with.
            if (card.GetZone() != GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone() || !card.GetEntity().HasTag(GAME_TAG.INTERACTABLE_OBJECT))
            {
                return;
            }

            // Note: As it stands, we can't actually distinguish between a plain click and a click followed by a drag when emulating mouse events (see AccessibleInputMgr.cs:24).
            //  For an interactable object, a click would normally be recognized as an activation of the ability (See the branch starting at line 3299 in InputManager.cs).
            // In order to keep functionality that requires dragging (moving/selling), we currently disable this to restore the old behavior of a click always picking the card up.
            // Therefore, this currently invokes the option directly. Ideally, it should be fixed to emulate clicks properly, but this can only be done once AccessibleInputMgr can emulate propper dragging.
            InputManager.Get().DoNetworkResponse(card.GetEntity(), checkValidInput: true, GAME_TAG.INTERACTABLE_OBJECT);
        }

		private void ClickButtonCard(Card card)
		{
            StopReadingCard();
            AccessibleInputMgr.Click(card);
		}

        // As the game's drop on the portal (InputManager.DropHeldPassable): the card's option with the pass keyword. If
        // the game won't take it, the game's own error says why (not enough gold, or the card can't be passed), and the
        // mod reads it as it reads every gameplay error.
        private void PassToTeammate(Entity entity)
        {
            var input = InputManager.Get();
            bool inHand = entity.GetZone() == TAG_ZONE.HAND && entity.IsControlledByFriendlySidePlayer();
            bool passed = input != null && inHand && input.DoNetworkResponse(entity, true, GAME_TAG.BACON_DUO_PASSABLE);
            var name = AccessibleSpeechUtils.GetEntityName(entity);
            AccessibilityUtils.LogDebug($"Duos: passing {name}: {(passed ? "sent" : "not taken")} (in hand={inHand}, response mode={GameState.Get().GetResponseMode()})");
            if (passed)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_DUOS_PASSED_CARD", "You passed {0} to your teammate.", name));
                return;
            }
            var card = entity.GetCard();
            if (card != null && !card.HasEnoughManaToDeckAction())
            {
                PlayErrors.DisplayPlayError(PlayErrors.ErrorType.REQ_ENOUGH_MANA, null, entity, null, "GAMEPLAY_BACON_DUO_NO_GOLD_FOR_PASS");
            }
            else
            {
                PlayErrors.DisplayPlayError(PlayErrors.ErrorType.REQ_BACON_DUO_PASSABLE, null, entity);
            }
        }

        private void ClickCardForMovingOrPassing()
        {
            if (m_cardBeingRead == null)
            {
                return;
            }

            var card = m_cardBeingRead.GetCard();

            var playerBattlefield = GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone();
            var playerHand = GameState.Get().GetFriendlySidePlayer().GetHandZone();

            if (card.GetAccessibleZone() == ZoneAdapter.Of(playerBattlefield) && playerBattlefield.GetCardCount() > 1)
            {
                ResetState();

                m_movingMinionWaitingForHold = true;

                AccessibleInputMgr.ClickLeftMouseButton();
            }
            else if (card.GetAccessibleZone() == ZoneAdapter.Of(playerHand) && GameMgr.Get().IsBattlegroundDuoGame())
            {
                ResetState();

                // Rewrite fix (player, 13 December 2026, Windows: "I couldn't pass minions"). Build 54 picked the card up
                // and clicked on the portal, but the game passes a dropped card only if the card itself is inside the
                // portal's box (Card.IsInPassActionArea), and the card under the pointer never was: every Enter dropped
                // it back in the hand without a word. Now Space only asks, and Enter or Space sends the card's own pass
                // option, as the game's drop does (InputManager.DropHeldPassable). Any other key keeps the card.
                m_duosPassQuery = card.GetEntity();
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_DUOS_GAMEPLAY_QUERY_PASS_CARD, AccessibleSpeechUtils.GetEntityName(m_duosPassQuery)));
            }
        }

        private void QueryRefreshTavern()
		{
            ResetState();
            StopReadingCard();

            var refreshButtonCard = GetRefreshButtonCard();

            if (!m_viewingTeammatesBoard && !refreshButtonCard.IsInputEnabled())
            {
                return;
            }

            m_refreshingTavern = true;
            var refreshCost = refreshButtonCard.GetEntity().GetCost();
            var refreshText = LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_QUERY_REFRESH_TAVERN_FOR_N_GOLD, refreshCost);

            if (refreshCost == 0)
            {
                var freeRefreshCountText = GetFreeRefreshCountText(refreshButtonCard);
                if (!string.IsNullOrEmpty(freeRefreshCountText))
                {
                    refreshText = AccessibleSpeechUtils.CombineSentences(freeRefreshCountText, refreshText);
                }
            }

            AccessibilityMgr.Output(this, refreshText);

            var pingedText = AccessibleCardUtils.GetCardPingedText(refreshButtonCard.GetActor());
            if (pingedText != null)
            {
                AccessibilityMgr.Output(this, pingedText);
            }
		}


        private string GetFreeRefreshCountText(Card refreshButtonCard)
        {
            var freeRefreshCount = refreshButtonCard.GetEntity().GetTag(GAME_TAG.BACON_FREE_REFRESH_COUNT);
            if (freeRefreshCount <= 0)
            {
                return null;
            }

            return TextUtils.TryFormat(GameStrings.Get(GameStrings.GetKeywordTextKey(GAME_TAG.BACON_FREE_REFRESH_COUNT)), freeRefreshCount);
        }

		private void ForceRefreshTavern()
		{
            ResetState();
            StopReadingCard();

            var refreshButtonCard = GetGameState().GetRefreshButtonCard();
            ClickButtonCard(refreshButtonCard);
		}

		private void QueryFreezeOrUnfreezeTavern()
		{
            ResetState();
            StopReadingCard();

            if (IsTavernFrozen())
			{
                QueryUnfreezeTavern();
			}
            else
			{
                QueryFreezeTavern();
			}
		}

		private bool IsTavernFrozen()
		{
            return m_tavernFrozen;
		}

		private void ForceFreezeOrUnfreezeTavern()
		{
            ResetState();
            StopReadingCard();

            var freezeButton = GetGameState().GetFreezeButtonCard();

            ClickButtonCard(freezeButton);
		}

		private void QueryUnfreezeTavern()
		{
            ResetState();
            StopReadingCard();

            var freezeButtonCard = GetFreezeButtonCard();

            if (!m_viewingTeammatesBoard && !freezeButtonCard.IsInputEnabled())
            {
                return;
            }

            m_unfreezingTavern = true;

			AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_QUERY_UNFREEZE_TAVERN));

            var pingedText = AccessibleCardUtils.GetCardPingedText(freezeButtonCard.GetActor());
            if (pingedText != null)
            {
                AccessibilityMgr.Output(this, pingedText);
            }
		}

		private void QueryFreezeTavern()
		{
            ResetState();
            StopReadingCard();

            var freezeButtonCard = GetFreezeButtonCard();

            if (!m_viewingTeammatesBoard && !freezeButtonCard.IsInputEnabled())
            {
                return;
            }

            m_freezingTavern = true;
            var freezeCost = freezeButtonCard.GetEntity().GetCost();

            if (freezeCost == 0)
			{
				AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_QUERY_FREEZE_TAVERN));
			}
            else
			{
				AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_QUERY_FREEZE_TAVERN_FOR_N_GOLD, freezeCost));
			}

            var pingedText = AccessibleCardUtils.GetCardPingedText(freezeButtonCard.GetActor());
            if (pingedText != null)
            {
                AccessibilityMgr.Output(this, pingedText);
            }
		}

		private void QueryUpgradeTavern()
		{
            ResetState();
            StopReadingCard();

            var upgradeButtonCard = GetTavernUpgradeButtonCard();

            // Rewrite fix (27 November 2026): no upgrade button (the tavern is at its top tier, or it isn't there yet)
            if (upgradeButtonCard == null || upgradeButtonCard.GetEntity() == null)
            {
                // Build 54 failed silently here
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_CANT_UPGRADE_TAVERN", "Your tavern can't be upgraded"));
                return;
            }

            if (!m_viewingTeammatesBoard && !upgradeButtonCard.IsInputEnabled())
            {
                return;
            }

            m_upgradingTavern = true;
            var upgradeCost = upgradeButtonCard.GetEntity().GetCost();

            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_QUERY_UPGRADE_TAVERN_FOR_N_GOLD, upgradeCost));

            var pingedText = AccessibleCardUtils.GetCardPingedText(upgradeButtonCard.GetActor());
            if (pingedText != null)
            {
                AccessibilityMgr.Output(this, pingedText);
            }
		}

		private void ForceUpgradeTavern()
		{
            ResetState();
            StopReadingCard();

            var upgradeButtonCard = GetGameState().GetTavernUpgradeButtonCard();
            ClickButtonCard(upgradeButtonCard);
		}

        private void QueryDarkGift()
		{
            ResetState();
            StopReadingCard();

            var darkGiftCard = GetDarkGiftButtonCard();

            if (!m_viewingTeammatesBoard && !darkGiftCard.IsInputEnabled())
            {
                return;
            }

            m_buyingDarkGift = true;

                        var darkGiftCost = darkGiftCard.GetEntity().GetCost();
            var darkGiftText = LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_QUERY_BUY_DARK_GIFT, darkGiftCost);
            string extraText = darkGiftCard.GetEntity().GetCardTextInHand();

            AccessibilityMgr.Output(this, AccessibleSpeechUtils.CombineLines(new() { extraText, darkGiftText }));

            var pingedText = AccessibleCardUtils.GetCardPingedText(darkGiftCard.GetActor());
            if (pingedText != null)
            {
                AccessibilityMgr.Output(this, pingedText);
            }
		}

			private void ForceBuyDarkGift()
		{
            ResetState();
            StopReadingCard();

            var darkGiftButtonCard = GetGameState().GetDarkGiftButtonCard();
            ClickButtonCard(darkGiftButtonCard);
		}

        private Card GetFreezeButtonCard()
        {
            if (m_viewingTeammatesBoard)
            {
                return TeammateBoardViewer.Get().GetViewer<TeammateGameModeButtonViewer>().GetFreezeButtonCard();
            }
            return GetGameState().GetFreezeButtonCard();
        }

        private Card GetRefreshButtonCard()
        {
            if (m_viewingTeammatesBoard)
            {
                return TeammateBoardViewer.Get().GetViewer<TeammateGameModeButtonViewer>().GetRefreshButtonCard();
            }
            return GetGameState().GetRefreshButtonCard();
        }

        private Card GetTavernUpgradeButtonCard()
        {
            if (m_viewingTeammatesBoard)
            {
                return TeammateBoardViewer.Get().GetViewer<TeammateGameModeButtonViewer>().GetTavernUpgradeButtonCard();
            }
            return GetGameState().GetTavernUpgradeButtonCard();
        }

        private Card GetDarkGiftButtonCard()
        {
            if (m_viewingTeammatesBoard)
            {
                return TeammateBoardViewer.Get().GetViewer<TeammateGameModeButtonViewer>().GetDarkGiftButtonCard();
            }
            return GetGameState().GetDarkGiftButtonCard();
        }

		private TB_BaconShop GetGameState()
		{
            return GameState.Get().GetGameEntity() as TB_BaconShop;
		}

		protected override void Reset()
		{
            base.Reset();
            m_minionPool = null;

            ResetState();
		}

		protected override bool IsSeeOpponentHeroPressed()
		{
            if (AccessibleGameplayUtils.IsInBattlegroundsCombatPhase())
			{
				return AccessibleKey.SEE_OPPONENT_HERO.IsPressed();
			}
            else
			{
                return AccessibleKey.SEE_TAVERN.IsPressed();
			}
		}

		protected override bool IsSeePlayerHeroPowerPressed()
		{
            return AccessibleKey.BATTLEGROUNDS_SEE_PLAYER_HERO_POWER.IsPressed();
		}

		protected override bool IsSeeOpponentHeroPowerPressed()
		{
            if (AccessibleGameplayUtils.IsInBattlegroundsCombatPhase())
			{
                return AccessibleKey.BATTLEGROUNDS_SEE_OPPONENT_HERO_POWER.IsPressed();
			}

            // No-op in shop phase
            return false;
		}

		internal override void OnFreezeOrUnfreezeEvent()
		{
            // TODO: Figure out a better way of handling this
            m_tavernFrozen = !m_tavernFrozen;
		}

        protected override void OnCardHovered(Card card)
        {
            var entity = card.GetEntity();
            if (entity.HasTag(GAME_TAG.BACON_PAIR_CANDIDATE))
            {
                HSASoundMgr.Get().Play(HSASound.BATTLEGROUNDS_HOVER_PAIR_CANDIDATE);
            }
            else if (entity.HasTag(GAME_TAG.BACON_TRIPLE_CANDIDATE))
            {
                HSASoundMgr.Get().Play(HSASound.BATTLEGROUNDS_HOVER_TRIPLE_CANDIDATE);
            }
            else if (entity.HasTag(GAME_TAG.BACON_DUO_PAIR_CANDIDATE_TEAMMATE))
            {
                HSASoundMgr.Get().Play(HSASound.BATTLEGROUNDS_HOVER_TEAMMATES_PAIR_CANDIDATE);
            }
            else if (entity.HasTag(GAME_TAG.BACON_DUO_TRIPLE_CANDIDATE_TEAMMATE))
            {
                HSASoundMgr.Get().Play(HSASound.BATTLEGROUNDS_HOVER_TEAMMATES_TRIPLE_CANDIDATE);
            }
        }

        #region Moving Minions

        private int m_movePos;

        private void HandleMovingMinion()
        {
            var playerMinions = GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone();

			// TODO: Disable key if only 1 minion -> don't allow shortcuts either

			if (m_prevState != AccessibleGameState.MOVING_MINION)
			{
                m_movePos = 0;
                var startPos = m_heldCard.GetZonePosition();
				QueryMovingPosition(startPos);
			}

			HandleMovingPositionInput();

			if (m_movePos == playerMinions.GetLastPos())
			{
				MoveMouseToRightOfZone(playerMinions);
			}
			else if (m_movePos == 1)
			{
				MoveMouseToLeftOfZone(playerMinions);
			}
			else
			{
				var prevMinion = playerMinions.GetCardAtSlot(m_movePos - 1);
				var nextMinion = playerMinions.GetCardAtSlot(m_movePos);
				var pos = prevMinion.transform.position + (nextMinion.transform.position - prevMinion.transform.position) / 2;
				AccessibleInputMgr.MoveMouseToWorldPosition(pos);
			}

			HandleForcedConfirmOrCancel(() => ConfirmDrop(HearthstoneAccess.ClassicDrops.Intent.Move, $"{m_curState}, slot {m_movePos}"), CancelActionWithHeldCard, true);
        }

        private void HandleMovingPositionInput()
        {
            if (AccessibleKey.READ_PREV_ITEM.IsPressed())
            {
                QueryMovingPosition(-1);
            }
            else if (AccessibleKey.READ_NEXT_ITEM.IsPressed())
            {
                QueryMovingPosition(1);
            }
            else if (AccessibleKey.READ_FIRST_ITEM.IsPressed())
			{
                m_movePos = 1;
                QueryMovingPosition(0);
			}
            else if (AccessibleKey.READ_LAST_ITEM.IsPressed())
			{
				var playerMinions = GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone();
				var lastPos = playerMinions.GetLastPos();
                m_movePos = lastPos;
                QueryMovingPosition(0);
			}
            else
			{
				int? numKeyPressed = AccessibleInputMgr.TryGetPressedNumKey();

                if (numKeyPressed.HasValue)
				{
					var playerMinions = GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone();
					var lastPos = playerMinions.GetLastPos();

                    m_movePos = Math.Min(lastPos, numKeyPressed.Value);
                    QueryMovingPosition(0);
				}
			}
		}

        private void QueryMovingPosition(int inc)
        {
            var prevMovePos = m_movePos;
            var playerMinions = GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone();
            var lastPos = playerMinions.GetLastPos();

            m_movePos += inc;

            if (m_movePos > lastPos)
            {
                m_movePos = lastPos;
            }
            else if (m_movePos < 1)
            {
                m_movePos = 1;
            }

            if (inc != 0 && prevMovePos == m_movePos)
            {
                return;
            }

            if (m_movePos == lastPos)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_QUERY_MOVE_MINION_TO_LAST_POSITION));
            }
            else if (m_movePos == 1)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_QUERY_MOVE_MINION_TO_FIRST_POSITION));
            }
            else
            {
                var prevMinion = playerMinions.GetCardAtSlot(m_movePos - 1);
                var nextMinion = playerMinions.GetCardAtSlot(m_movePos);
                var prevMinionName = GetPreferredCardName(prevMinion);
                var nextMinionName = GetPreferredCardName(nextMinion);
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_QUERY_MOVE_MINION_BETWEEN, prevMinionName, nextMinionName));
            }
        }
        #endregion

        protected override string GetPreferredCardName(Card card)
		{
            return AccessibleCardUtils.GetInGameCardNameWithPremium(card);
		}

        protected override void MoveMouseToCard(Card card)
        {
            MoveMouseToCardBattlegrounds(card);
            AccessibleInputMgr.SetTargetCard(card);
        }

        private void MoveMouseToCardBattlegrounds(Card card)
        {
            if (ZoneAdapter.TypeOf(card.GetAccessibleZone()) == typeof(ZoneHand)) // the rewrite wraps game zones (ZoneAdapter)
            {
				// Note: Unlike in a game of traditional Hearthstone, we can't trust mousedOver as when Bob is speaking or highlighting certain
				// buttons (e.g. in the tutorial) the cards will have their input disabled which messes with mouse over state
				// Bit of a mess but not a whole lot we can do about it
				if (!IsMousedOver(card))
                {
                    // Note: All of this code was added to trace a rare edge case some players have fallen into with cards such as shadowstep.
                    // I haven't been able to reproduce so far but I think the bug has something to do with a NPE somewhere in the actor/manaObject chain
                    // TODO: Clean all of this up once the bug is detected/fixed
                    try
					{
                        var mousedOverCard = GetMousedOverCardRegardlessOfInput();

                        if (mousedOverCard != null && typeof(ZonePlay).IsAssignableFrom(ZoneAdapter.TypeOf(mousedOverCard.GetAccessibleZone()) ?? typeof(object)))
						{
                            // In Battlegrounds, lists of effects can get large enough to the point that it covers cards in hand so we need to hide the tooltip
                            // or we won't be able to hover the card in hand
                            mousedOverCard.HideTooltip();
						}

						AccessibleInputMgr.MoveMouseTo(card.GetActor().m_manaObject.transform);
					}
					catch (Exception e)
					{
                        AccessibilityUtils.LogFatalError(e);
                        AccessibilityUtils.LogFatalError($"card.GetActor(): {card.GetActor()}");
                        AccessibilityUtils.LogFatalError($"card.GetActor()?.m_manaObject: {card.GetActor()?.m_manaObject}");
                        AccessibilityUtils.LogFatalError($"card.GetActor()?.m_manaObject?.transform: {card.GetActor()?.m_manaObject?.transform}");
                        AccessibilityUtils.LogFatalError($"card.GetEntity()?.GetCardId(): {card.GetEntity()?.GetCardId()}");

                        if (card.GetActor() != null)
						{
                            if (card.GetActor().m_attackObject?.transform != null) AccessibleInputMgr.MoveMouseTo(card.GetActor().m_attackObject.transform);
                            else if (card.GetActor().m_healthObject?.transform != null) AccessibleInputMgr.MoveMouseTo(card.GetActor().m_healthObject.transform);
                            else AccessibilityUtils.LogFatalError("Unable to recover - Aborting MoveMouseToCard");
						}
                    }
				}
            }
            else
            {
                AccessibleInputMgr.MoveMouseTo(card);
            }
        }

		private bool IsMousedOver(Card card)
		{
            return GetMousedOverCardRegardlessOfInput() == card;
		}

        private Card GetMousedOverCardRegardlessOfInput()
		{
            return BattlegroundsGameExtensions.s_mousedOverCardRegardlessOfInput;
		}

		private int GetTavernTier(Player player)
		{
            return player.GetTag(GAME_TAG.PLAYER_TECH_LEVEL);
		}

		private int GetHeroTavernTier(Entity hero)
		{
            // Opponent sets this in Hero
            return hero.GetTag(GAME_TAG.PLAYER_TECH_LEVEL);
		}

		internal override void OnOpponentHeroChanged()
		{
            if (AccessibleGameplayUtils.IsInBattlegroundsCombatPhase())
			{
				OnBattlegroundsCombatPhaseStart();
			}
		}

		internal override void OnAnyHeroGainedAtk()
		{
            if (AccessibleGameplayUtils.IsInBattlegroundsCombatPhase())
			{
                OnCombatPhaseCombatEnded();
			}
		}

		internal override void OnPlayerAvailableResourcesChanged(int before, int after)
		{
            if (m_isShopPhase)
			{
                if (after > before)
				{
					ReadAvailablePlayerResources();
				}
                else
				{
					ReadRemainingPlayerResources();
				}
			}
		}

		private void ResetStateBetweenPhases()
		{
            m_wasShopPhasePopupShown = false;
            m_isShopPhase = false;
            m_isCombatPhase = false;
            AccessibleBattlegroundsLeaderboardMgr.Get().StopReadingLeaderboard();
		}

		internal override void OnFirstTaskListStart()
		{
            OnBattlegroundsShopPhasePopupShown(); // Not really shown for reconnects, but..
		}

		internal override void OnMainActionStep()
		{
            // We're guaranteed to have gold etc. refreshed when MAIN_ACTION starts
            if (!m_isShopPhase && m_wasShopPhasePopupShown)
			{
                OnBattlegroundsShopPhaseStart();
			}
		}

		internal override void OnMainStepEnd()
		{
            if (m_isCombatPhase)
			{
                if (!m_hasAnyPlayerWonThisPhase)
				{
					AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_GAME_OVER_TIED));
				}
			}

            m_isCombatPhase = false;
		}

        #region Mulligan i.e. Choose Hero

        private bool m_confirmingHero;

        private bool m_rerollingHero;

        private bool m_waitingForRerollResponse;

        private Entity m_heroBeingRerolled;

        private string m_originalHeroId;

        private bool m_waitingForOpponentsToChooseHero;

        private string m_prevWaitingText; // Used for reading x players ready whenever a new player becomes ready

        private AccessibleListOfItems<AccessibleCard> m_teammatesMulliganCards;

		private void HandleChooseHeroInput()
        {
            if (m_accessibleMulliganCards == null)
            {
                return; // yield
            }

            if (m_justReconnected)
            {
                m_justReconnected = false;
            }

            var wasViewingTeammatesBoard = m_viewingTeammatesBoard;
            UpdateViewingTeammate();
            CheckPortalPress();

            if ((!m_waitingForRerollResponse) && m_viewingTeammatesBoard || m_teammatesMulliganCards != null)
            {
                HandleDuosPortalInput();
            }

            var mulliganCards = GetCurrentMulliganCards();

            if (wasViewingTeammatesBoard != m_viewingTeammatesBoard)
            {
                mulliganCards?.StartReading();
                m_rerollingHero = false;
            }

            HandlePingCardInput();

            if (!m_viewingTeammatesBoard)
            {
                if (m_waitingForRerollResponse)
                {
                    HandleWaitingForRerollResponse();
                    return;
                }

                if (m_rerollingHero && HandleRerollingHero())
                {
                    return;
                }

                if (AccessibleKey.CONFIRM.IsPressed())
                {
                    if (m_waitingForOpponentsToChooseHero)
                    {
                        ReadNumberOfReadyPlayers(true);
                    }
                    else if (m_confirmingHero)
                    {
                        MulliganManager.Get().OnMulliganButtonReleased(null);
                    }
                    else
                    {
                        var focusedCard = m_accessibleMulliganCards.GetItemBeingRead();
                        AccessibleInputMgr.MoveMouseTo(focusedCard.GetCard());
                        AccessibleInputMgr.ClickLeftMouseButton();

                        m_confirmingHero = true;
                        AccessibilityMgr.Output(this, LocalizedText.GLOBAL_PRESS_ENTER_TO_CONFIRM_OR_BACKSPACE_TO_CANCEL);
                    }
                }
                else if (AccessibleKey.BACK.IsPressed() && m_confirmingHero)
                {
                    m_confirmingHero = false;
                    m_accessibleMulliganCards.StartReading();
                }
                else if (AccessibleKey.REFRESH_TAVERN.IsPressed() && !m_confirmingHero && !m_waitingForOpponentsToChooseHero)
                {
                    QueryRerollCurrentHero();
                }
                else if (AccessibleKey.FORCE_REFRESH_TAVERN.IsPressed() && !m_confirmingHero && !m_waitingForOpponentsToChooseHero)
                {
                    TryRerollCurrentHero();
                }
            }

            if (AccessibleKey.BATTLEGROUNDS_READ_RACES_IN_GAME.IsPressed())
			{
                ReadRacesAndAnomaly();
			}
            else if (AccessibleKey.END_TURN.IsPressed())
			{
                MulliganManager.Get().MulliganTimer()?.OutputSecondsRemaining();
			}
            else if (AccessibleKey.SEE_PLAYER_MANA.IsPressed())
            {
                ReadPlayerRerollTokens(forceRead: true);
            }
            else if (!m_confirmingHero && !m_waitingForOpponentsToChooseHero)
            {
                mulliganCards.HandleAccessibleInput();
                AccessibleInputMgr.MoveMouseTo(mulliganCards.GetItemBeingRead().GetCard());
            }

            // Re-read banner everytime a new player becomes ready while waiting for the game to start
            if (m_waitingForOpponentsToChooseHero)
			{
                ReadNumberOfReadyPlayers();
			}
        }

        private AccessibleListOfItems<AccessibleCard> GetCurrentMulliganCards()
        {
            return m_viewingTeammatesBoard ? m_teammatesMulliganCards : m_accessibleMulliganCards;
        }

		private bool HandleRerollingHero()
        {
            return HandleSmoothConfirmOrCancel(TryRerollCurrentHero, ResetState, AccessibleKey.REFRESH_TAVERN);
        }

        private void QueryRerollCurrentHero()
        {
            if (!HeroRerollEnabled())
            {
                return;
                }

                var currentHero = m_accessibleMulliganCards.GetItemBeingRead().GetCard();
                var cost = currentHero.GetEntity().BaconFreeRerollLeft() > 0 ? 0 : 1;
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_QUERY_REROLL_HERO, cost));
                m_rerollingHero = true;
        }

        private void HandleWaitingForRerollResponse()
        {
            if (m_heroBeingRerolled.GetCardId() == m_originalHeroId)
            {
                return;
            }
            m_accessibleMulliganCards.StartReading();
            m_waitingForRerollResponse = false;
            m_heroBeingRerolled = null;
            m_originalHeroId = null;
        }

        public void OnBattlegroundsHeroRerollRequested(Entity hero)
        {
            m_waitingForRerollResponse = true;
            m_heroBeingRerolled = hero;
            m_originalHeroId = hero.GetCardId();
        }

        private void TryRerollCurrentHero()
        {
            if (!HeroRerollEnabled())
            {
                return;
            }

            var currentHero = m_accessibleMulliganCards.GetItemBeingRead().GetCard();
            var canReroll = currentHero.GetEntity().ShouldEnableRerollButton();
            if (canReroll <= Entity.RerollButtonEnableResult.UNLOCK)
            {
                currentHero.GetActor().GetComponent<PlayerLeaderboardMainCardActor>()?.GetHeroRerollButton()?.TriggerRelease();
                return;
            }

            string key = null;
            switch (canReroll)
            {
                case Entity.RerollButtonEnableResult.OUT_OF_CURRENCY:
                    key = "GLUE_BACON_TOOLTIP_REROLL_BUTTON_NOT_ENOUGH_CURRENCY_DESC";
                    break;
                case Entity.RerollButtonEnableResult.HERO_REROLL_LIMITATION_REACHED:
                    key = "GLUE_BACON_TOOLTIP_REROLL_BUTTON_LIMIT_REACHED_DESC";
                    break;
                case Entity.RerollButtonEnableResult.INSUFFICIENT_MULLIGAN_TIME_LEFT:
                    key = "GLUE_BACON_TOOLTIP_REROLL_BUTTON_INSUFFICIENT_MULLIGAN_TIME_DESC";
                    break;
                default:
                    break;
            }
            if (!string.IsNullOrEmpty(key))
            {
                AccessibilityMgr.Output(this, GameStrings.Get(key));
            }
        }

        private static bool HeroRerollEnabled()
        {
            return GameState.Get().GetGameEntity().HasTag(GAME_TAG.BACON_MULLIGAN_HERO_REROLL_ACTIVE);
        }

        internal override void OnEnterMultiplayerWaitingArea(List<Card> startingCards, string mulliganBannerText, string mulliganBannerSubtitleText, NormalButton confirmButton)
		{
            ReadRacesAndAnomaly();

            ReadPlayerRerollTokens();

            if (mulliganBannerText != null) AccessibilityMgr.Output(this, mulliganBannerText);
            if (mulliganBannerSubtitleText != null) AccessibilityMgr.Output(this, mulliganBannerSubtitleText);


            try
            {
                m_mulliganConfirmButton = confirmButton;

                var unlockedCards = startingCards.Where((card) => !card.GetEntity().HasTag(GAME_TAG.BACON_LOCKED_MULLIGAN_HERO)).ToList();

                var accessibleCards = new List<AccessibleCard>(unlockedCards.Count);
                unlockedCards.ForEach(c => accessibleCards.Add(new AccessibleBattlegroundsChooseHeroCard(this, c)));

                m_accessibleMulliganCards = new AccessibleListOfItems<AccessibleCard>(this, accessibleCards);
                m_accessibleMulliganCards.StartReading();
                m_prevWaitingText = null;
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
		}

		public override void EndMulligan()
		{
            m_waitingForOpponentsToChooseHero = false;
            m_confirmingHero = false;
            m_accessibleMulliganCards = null;
            m_mulliganConfirmButton = null;

            TransitionFromMulliganToGame();
		}

        public override void WaitingForOpponentToFinishMulligan()
        {
            ReadNumberOfReadyPlayers();

            m_confirmingHero = false;
            m_waitingForOpponentsToChooseHero = true;
        }

		private void ReadNumberOfReadyPlayers(bool forceRead=false)
		{
            var tbBaconShop = GetGameState();
            var playersReady = tbBaconShop.CountPlayersFinishedMulligan();
            var playersInGame = tbBaconShop.CountPlayersInGame();
            var waitingText = LocalizationUtils.Format(LocalizationKey.UI_BATTLEGROUNDS_MULLIGAN_PLAYERS_READY, playersReady, playersInGame);

            if (m_prevWaitingText != waitingText || forceRead)
			{
				AccessibilityMgr.Output(this, waitingText);
			}

            m_prevWaitingText = waitingText;
		}

        internal void OnTeammateMulliganEntitiesReceived(List<Card> cards)
        {
            var teammatesMulliganCards = cards.Select((c) => (AccessibleCard)new AccessibleBattlegroundsChooseHeroCard(this, c)).ToList();
            m_teammatesMulliganCards = new AccessibleListOfItems<AccessibleCard>(this, teammatesMulliganCards);
        }

        internal void OnTeammateChoseHero(Card chosenHero)
        {
            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_DUOS_GAMEPLAY_TEAMMATE_CHOSE_HERO, chosenHero.GetEntity().GetName()));

            if (m_viewingTeammatesBoard)
            {
                ClickDuosPortal();
            }
        }

        private void ReadPlayerRerollTokens(bool forceRead = false)
        {
            if (!HeroRerollEnabled())
            {
                return;
            }

            long tokens = NetCache.Get().GetBattlegroundsTokenBalance();
            if (forceRead || tokens > 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_TOKENS, tokens));
            }
        }

        #endregion

        #region Duos Zones
        protected override IZone GetPlayerHand()
        {
            if (m_viewingTeammatesBoard)
            {
                return TeammateBoardViewer.Get().GetViewer<TeammateHandViewer>().GetVirtualZone();
            }
            return base.GetPlayerHand();
        }

        protected override IZone GetPlayerMinions()
        {
            if (m_viewingTeammatesBoard)
            {
                return TeammateBoardViewer.Get().GetViewer<TeammateMinionViewer>().GetFriendlyVirtualZone();
            }
            return base.GetPlayerMinions();
        }

        protected override IZone GetOpponentMinions()
        {
            if (m_viewingTeammatesBoard)
            {
                return TeammateBoardViewer.Get().GetViewer<TeammateMinionViewer>().GetOpposingVirtualZone();
            }
            if (m_curState == AccessibleGameState.SHOP_CHOICE)
            {
                return ZoneAdapter.Of(BaconShopHelpers.GetShopChoiceZone());
            }
            return base.GetOpponentMinions();
        }

        protected override IZone GetPlayerSecrets()
        {
            if (m_viewingTeammatesBoard)
            {
                return ZoneAdapter.Of(TeammateBoardViewer.Get().GetViewer<TeammateSecretViewer>().TeammateSecretZone());
            }
            return base.GetPlayerSecrets();
        }

        protected override Card GetPlayerHero()
        {
            if (m_viewingTeammatesBoard)
            {
                return TeammateBoardViewer.Get().GetViewer<TeammateHeroViewer>().GetTeammateHero().GetCard();
            }
            return base.GetPlayerHero();
        }

        protected override Card GetOpponentHero()
        {
            if (m_viewingTeammatesBoard)
            {
                return TeammateBoardViewer.Get().GetViewer<TeammateHeroViewer>().GetOpponentHero().GetCard();
            }
            return base.GetOpponentHero();
        }

        protected override IZone GetPlayerHeroPowers()
        {
            if (m_viewingTeammatesBoard)
            {
                return TeammateBoardViewer.Get().GetViewer<TeammateHeroViewer>().GetTeammateHeroPowers();
            }
            return base.GetPlayerHeroPowers();
        }

        private Card GetHeroBuddyCard()
        {
            if (m_viewingTeammatesBoard)
            {
                return TeammateBoardViewer.Get().GetViewer<TeammateHeroViewer>().GetTeammateBuddyButton()?.GetCard();
            }
            return TB_BaconShop.GetHeroBuddyCard(Player.Side.FRIENDLY);
        }
        #endregion

        #region Duos pings
        internal void OnEntityPinged(Actor actor, TEAMMATE_PING_TYPE pingType)
        {
            string fullName = GetPingedActorName(actor);
            var pingName = GetPingName(pingType);

            var msg = LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_DUOS_GAMEPLAY_ENTITY_PINGED, fullName, pingName);
            AccessibilityMgr.Output(this, msg);
            AccessibleHistoryMgr.Get().AddEntry(msg);
            PlayPingSound(pingType);
        }

        internal static string GetPingName(TEAMMATE_PING_TYPE pingType)
        {
            LocalizationKey key = null;
            switch (pingType)
            {
                case TEAMMATE_PING_TYPE.EXCLAMATION:
                key = LocalizationKey.BATTLEGROUNDS_DUOS_GAMEPLAY_PING_EXCLAMATION;
                break;
                case TEAMMATE_PING_TYPE.CHECK:
                key = LocalizationKey.BATTLEGROUNDS_DUOS_GAMEPLAY_PING_CHECK;
                break;
                case TEAMMATE_PING_TYPE.CROSS:
                key = LocalizationKey.BATTLEGROUNDS_DUOS_GAMEPLAY_PING_CROSS;
                break;
                case TEAMMATE_PING_TYPE.WARP:
                key = LocalizationKey.BATTLEGROUNDS_DUOS_GAMEPLAY_PING_WARP;
                break;
                case TEAMMATE_PING_TYPE.QUESTION:
                key = LocalizationKey.BATTLEGROUNDS_DUOS_GAMEPLAY_PING_QUESTION;
                break;
            }

            if (key != null)
            {
                return LocalizationUtils.Get(key);
            }
            return "";
        }

        private static void PlayPingSound(TEAMMATE_PING_TYPE pingType)
        {
            HSASound sound = null;
            switch (pingType)
            {
                case TEAMMATE_PING_TYPE.CHECK:
                sound = HSASound.BATTLEGROUNDS_DUOS_PING_CHECK;
                break;
                case TEAMMATE_PING_TYPE.CROSS:
                sound = HSASound.BATTLEGROUNDS_DUOS_PING_CROSS;
                break;
                case TEAMMATE_PING_TYPE.WARP:
                sound = HSASound.BATTLEGROUNDS_DUOS_PING_WARP;
                break;
                case TEAMMATE_PING_TYPE.QUESTION:
                sound = HSASound.BATTLEGROUNDS_DUOS_PING_QUESTION;
                break;
            }

            if (sound != null)
            {
                HSASoundMgr.Get().Play(sound);
            }
        }

        private static string GetPingedActorName(Actor actor)
        {
            var actorName = AccessibleSpeechUtils.GetName(actor.GetEntity());
            var fullName = LocalizationUtils.Format(TeammateBoardViewer.Get().IsActorTeammates(actor) ? LocalizationKey.BATTLEGROUNDS_DUOS_GAMEPLAY_TEAMMATES_ENTITY_FULL_NAME : LocalizationKey.GAMEPLAY_DIFF_PLAYER_ENTITY_FULL_NAME, actorName);
            return fullName;
        }

        private IEnumerator FastApplyPingToActor(Actor actor, TEAMMATE_PING_TYPE pingType)
        {
            if (actor.ArePingsBlocked())
            {
                yield break;
            }

            if (actor.GetActivePingType() == pingType)
            {
                actor.RemovePingAndNotifyTeammate();
                yield break;
            }
            else if (actor.GetActivePingType() != TEAMMATE_PING_TYPE.INVALID)
            {
                actor.RemovePingAndNotifyTeammate();
                yield return new WaitForSeconds(0.25f);
            }

            Network.Get().SendPingTeammateEntity(actor.GetEntity().GetEntityId(), (int)pingType, TeammateBoardViewer.Get().IsActorTeammates(actor));
            actor.ActivatePing(pingType);
        }

        private Actor GetActorToPing()
        {
            if (m_curPhase == AccessibleGamePhase.MULLIGAN)
            {
                var mulliganCards = GetCurrentMulliganCards();
                return mulliganCards?.GetItemBeingRead()?.GetCard()?.GetActor();
            }
            else if (m_freezingTavern)
            {
                return GetFreezeButtonCard()?.GetActor();
            }
            else if (m_refreshingTavern)
            {
                return GetRefreshButtonCard()?.GetActor();
            }
            else if (m_upgradingTavern)
            {
                return GetTavernUpgradeButtonCard()?.GetActor();
            }
            else if (m_buyingDarkGift)
            {
                return GetDarkGiftButtonCard()?.GetActor();
            }

            return m_cardBeingRead?.GetCard()?.GetActor();
        }

        private void ReadLastPingedCard()
        {
            var actor = TeammatePingWheelManager.Get()?.GetLastPingedCard()?.GetActor();

            if (actor == null)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.BATTLEGROUNDS_DUOS_GAMEPLAY_NO_PING));
            }
            else
            {
                var actorName = GetPingedActorName(actor);
                AccessibilityMgr.Output(this, AccessibleSpeechUtils.CombineWordsWithColon(actorName, GetPingName(actor.GetActivePingType())));
            }
        }

        private IEnumerator JumpToLastPingedCard()
        {
            var card = TeammatePingWheelManager.Get()?.GetLastPingedCard();
            if (card == null)
            {
                yield break;
            }
            if (TeammateBoardViewer.Get().IsActorTeammates(card.GetActor()) && !m_viewingTeammatesBoard)
            {
                ClickDuosPortal();
                while (!TeammateBoardViewer.Get().IsViewingTeammate())
                {
                    yield return null;
                }
            }
            if (m_curPhase == AccessibleGamePhase.MULLIGAN)
            {
                var mulliganCards = GetCurrentMulliganCards();
                for (int i = 0; i < mulliganCards.Count; i++)
                {
                    if (mulliganCards.Items[i].GetCard() == card)
                    {
                        mulliganCards.StartReadingFromIndex(i);
                        break;
                    }
                }
            }
            else
            {
                FocusOnCard(card, true);
            }
        }

        private void HandlePingCardInput()
        {
            if (!GameMgr.Get().IsBattlegroundDuoGame() || m_heldCard != null)
            {
                return;
            }

            if (AccessibleKey.BATTLEGROUNDS_DUOS_READ_LAST_PINGED_CARD.IsPressed())
            {
                ReadLastPingedCard();
            }
            else if (AccessibleKey.BATTLEGROUNDS_DUOS_JUMP_TO_LAST_PINGED_CARD.IsPressed())
            {
                Gameplay.Get().StartCoroutine(JumpToLastPingedCard());
            }

            if (!InputManager.Get().PermitDecisionMakingInput() || GetActorToPing() == null)
            {
                return;
            }
            if (AccessibleKey.BATTLEGROUNDS_DUOS_PING_CHECK.IsPressed())
            {
                PingCurrentCard(TEAMMATE_PING_TYPE.CHECK);
            }
            else if (AccessibleKey.BATTLEGROUNDS_DUOS_PING_CROSS.IsPressed())
            {
                PingCurrentCard(TEAMMATE_PING_TYPE.CROSS);
            }
            else if (AccessibleKey.BATTLEGROUNDS_DUOS_PING_QUESTION.IsPressed())
            {
                PingCurrentCard(TEAMMATE_PING_TYPE.QUESTION);
            }
            else if (AccessibleKey.BATTLEGROUNDS_DUOS_PING_WARP.IsPressed())
            {
                PingCurrentCard(TEAMMATE_PING_TYPE.WARP);
            }
        }

        private void PingCurrentCard(TEAMMATE_PING_TYPE pingType)
        {
            Gameplay.Get().StartCoroutine(FastApplyPingToActor(GetActorToPing(), pingType));
        }
        #endregion

        internal void OnAddTeammateDiscoverEntitiesToViewer(List<Card> cards)
        {
            var accessibleCards = cards.Select((c) => new AccessibleBattlegroundsCard(this, c)).ToList();
            m_teammatesChoiceCards = new AccessibleListOfItems<AccessibleBattlegroundsCard>(this, accessibleCards);
        }

        #region Help

        protected override string GetMulliganHelp()
        {
            var ret = new List<string>();
            ret.Add(m_accessibleMulliganCards?.GetHelp(false));
            if (HeroRerollEnabled())
            {
                ret.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_HERO_REROLL_HELP, AccessibleKey.REFRESH_TAVERN));
            }
            return AccessibleSpeechUtils.CombineLines(ret);
        }

        protected override string GetMainOptionModeHelp()
        {
            if (!m_isShopPhase)
			{
                // Don't think this can even happen to be honest
                return "";
			}

            // Keep it simple since most players would rather look at the commands online anyways. Contextual help as in traditional Hearthstone is not worth
            // the complexity

            var lines = new List<string>();

            lines.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_GOLD_HELP, AccessibleKey.SEE_PLAYER_MANA));
            lines.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_TAVERN_INFORMATION_HELP, AccessibleKey.SEE_TAVERN));
            if (GameState.Get().BattlegroundAllowBuddies())
            {
                lines.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_HERO_BUDDY_HELP, AccessibleKey.BATTLEGROUNDS_READ_HERO_BUDDY));
            }
            if (GameState.Get().BattlegroundsAllowTrinkets())
            {
                lines.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_PLAYER_TRINKETS_HELP, AccessibleKey.BATTLEGROUNDS_READ_TRINKETS));
            }
            lines.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_NEXT_OPPONENT_STATS_HELP, AccessibleKey.BATTLEGROUNDS_READ_NEXT_OPPONENT_STATS));
            lines.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_MY_STATS_HELP, AccessibleKey.BATTLEGROUNDS_READ_MY_STATS));
            lines.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_LEADERBOARD_HELP, AccessibleKey.BATTLEGROUNDS_READ_LEADERBOARD));
            lines.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_RACES_IN_GAME_HELP, AccessibleKey.BATTLEGROUNDS_READ_RACES_IN_GAME));
            lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_HELP_TYPE_FILTER", "Press {0} to choose which minion types Bob's Tavern shows. In that list, Space checks or unchecks a type, Enter applies your choices and Backspace leaves the filter as it was. In Duos you and your teammate each have a filter for your own tavern: Tab and Shift+Tab in that list switch between them.", AccessibleKey.BATTLEGROUNDS_TYPE_FILTER));
            lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_HELP_PAUSE_FILTER", "Press Ctrl + Shift + F to turn the type filter off for a while, and again to turn it back on."));
            lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_HELP_MINION_POOL", "Press Shift + O to browse the minion pool: every minion and Tavern spell in this game, by type and tier."));
            lines.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_READ_PLAYER_HERO_POWER_HELP, AccessibleKey.BATTLEGROUNDS_SEE_PLAYER_HERO_POWER));
            lines.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TUTORIAL_READ_TIME_REMAINING, AccessibleKey.END_TURN));
            lines.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TUTORIAL_MINION_UPGRADE_TAVERN_TUTORIAL_OVERRIDE, AccessibleKey.UPGRADE_TAVERN, AccessibleKey.CONFIRM));
            // Rewrite fix (2 December 2026): build 54 named the freeze key (F) for refreshing and said "Freeze tavern?" (the
            // freeze question) where the freeze line belongs; these are the tutorial's own lines, with R and F
            lines.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TUTORIAL_REFRESH_TUTORIAL_OVERRIDE, AccessibleKey.REFRESH_TAVERN, AccessibleKey.CONFIRM));
            lines.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TUTORIAL_FREEZE_TUTORIAL_OVERRIDE, AccessibleKey.FREEZE_TAVERN, AccessibleKey.CONFIRM));
            lines.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TUTORIAL_MINION_MOVE_TUTORIAL_OVERRIDE, AccessibleKey.SEE_PLAYER_MINIONS, AccessibleKey.SPACE));
            lines.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TUTORIAL_DRAGBUY_TUTORIAL_OVERRIDE, AccessibleKey.SEE_OPPONENT_MINIONS, AccessibleKey.CONFIRM));
            lines.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TUTORIAL_DRAGSELL_TUTORIAL_OVERRIDE, AccessibleKey.SEE_PLAYER_MINIONS, AccessibleKey.CONFIRM));

            return AccessibleSpeechUtils.CombineLines(lines);
        }

        protected override string GetOpponentTurnHelp()
        {
            // No-op
            return "";
        }

        public override string GetHelp()
        {
            var gameEntity = GameState.Get().GetGameEntity();
            if (gameEntity is TB_BaconShop_Tutorial)
			{
                return ((TB_BaconShop_Tutorial)gameEntity).GetHelp();
			}
            if (m_minionPool != null)
            {
                return m_minionPool.GetHelp();
            }

            return base.GetHelp();
        }

        #endregion

        #region Not used in BGs

        internal override void ReadOpponentResources()
		{
			// No-op
		}

        internal override void ReadOpponentHand()
		{
			// No-op
		}

		internal override void ReadPlayerDeck()
		{
			// No-op
		}

		internal override void ReadOpponentDeck()
		{
			// No-op
		}

		#endregion

        #region Type filter (rewrite addition, asked for by the player on 21 November 2026)

        // What Bob's Tavern shows while the filter is on: types (and neutral minions and Tavern spells) can be unchecked
        // in a checklist (Control+F). Only navigation in the tavern during the shop phase is filtered; nothing in the
        // game changes. Cleared each match, so an old filter never hides minions unnoticed.
        // Duos (player request, 29 November 2026): two filters, yours and your partner's. Each one filters the tavern on
        // its own board; Tab and Shift+Tab in the checklist switch between them.
        private class TavernFilter
        {
            internal readonly HashSet<TAG_RACE> HiddenRaces = new HashSet<TAG_RACE>();
            internal bool HideNeutral;
            internal bool HideSpells;
            // Minions of every type at once (amalgams)
            internal bool HideAll;

            internal bool On => HiddenRaces.Count > 0 || HideNeutral || HideSpells || HideAll;

            internal void CopyFrom(TavernFilter other)
            {
                HiddenRaces.Clear();
                HiddenRaces.UnionWith(other.HiddenRaces);
                HideNeutral = other.HideNeutral;
                HideSpells = other.HideSpells;
                HideAll = other.HideAll;
            }

            internal void Clear()
            {
                HiddenRaces.Clear();
                HideNeutral = HideSpells = HideAll = false;
            }

            public override string ToString() => $"hidden: {string.Join(", ", HiddenRaces)}{(HideAll ? ", all types" : "")}{(HideNeutral ? ", neutral" : "")}{(HideSpells ? ", spells" : "")}";
        }

        private const int YOURS = 0, PARTNERS = 1;
        private readonly TavernFilter[] m_filters = { new TavernFilter(), new TavernFilter() };
        // Ctrl+Shift+F: everything is shown for a while, and the checklist's settings are kept for when it's back on
        private bool m_filterPaused;
        private AccessibleMenu m_typeFilterMenu;
        private AccessibleMinionPoolBrowser m_minionPool;

        private static bool IsDuos => GameMgr.Get()?.IsBattlegroundDuoGame() ?? false;

        // The filter for the board you're looking at
        private int ViewedFilter => IsDuos && m_viewingTeammatesBoard ? PARTNERS : YOURS;

        private List<TAG_RACE> RacesInGame()
        {
            // A copy: sorting must never touch the game's own list
            var races = new List<TAG_RACE>(GameState.Get()?.GetAvailableRacesInBattlegroundsExcludingAmalgam() ?? new List<TAG_RACE>());
            races.Sort((a, b) => string.Compare(GameStrings.GetRaceNameBattlegrounds(a), GameStrings.GetRaceNameBattlegrounds(b), StringComparison.Ordinal));
            return races;
        }

        // Cleared once per match: the match is identified by the game's game entity object, which is new each match
        // (comparing the list of types turned out not to be stable within a match)
        private object m_filterGameEntity;

        private void ResetFilterIfNewGame()
        {
            var gameEntity = GameState.Get()?.GetGameEntity();
            if (gameEntity != null && !ReferenceEquals(gameEntity, m_filterGameEntity))
            {
                m_filterGameEntity = gameEntity;
                m_filters[YOURS].Clear();
                m_filters[PARTNERS].Clear();
                m_filterPaused = false;
                HearthstoneAccess.ModLog.Info("type filter: new match, filter cleared");
            }
        }

        private string m_lastFilterDecision;

        private void LogFilterDecision(string decision)
        {
            if (decision != m_lastFilterDecision)
            {
                m_lastFilterDecision = decision;
                HearthstoneAccess.ModLog.Info("type filter: " + decision);
            }
        }

        private bool AnyFilterOn => m_filters[YOURS].On || (IsDuos && m_filters[PARTNERS].On);

        protected override bool IsZoneFiltered(IZone zone)
        {
            if (zone == null || !AccessibleGameplayUtils.IsInBattlegroundsShopPhase())
            {
                return false;
            }
            ResetFilterIfNewGame();
            int which = TavernOf(zone);
            bool tavern = which >= 0;
            which = Math.Max(which, YOURS);
            var filter = m_filters[which];
            if (tavern)
            {
                LogFilterDecision($"{(which == PARTNERS ? "partner's " : "")}tavern {(filter.On && !m_filterPaused ? "filtered" : "not filtered")}{(m_filterPaused ? " (paused)" : "")} ({filter})");
            }
            return filter.On && !m_filterPaused && tavern;
        }

        // Whose tavern a zone is: yours, your partner's (Duos), or -1 for any other zone
        private int TavernOf(IZone zone)
        {
            if (zone == null)
            {
                return -1;
            }
            if (zone == ZoneAdapter.Of(GameState.Get()?.GetOpposingSidePlayer()?.GetBattlefieldZone()))
            {
                return YOURS;
            }
            if (IsDuos && zone == TeammateBoardViewer.Get()?.GetViewer<TeammateMinionViewer>()?.GetOpposingVirtualZone())
            {
                return PARTNERS;
            }
            return -1;
        }

        protected override bool IsCardShownInFilter(Card card)
        {
            var filter = m_filters[TavernOf(card?.GetAccessibleZone()) == PARTNERS ? PARTNERS : YOURS];
            var entity = card?.GetEntity();
            if (entity == null)
            {
                return true;
            }
            // Tavern spells have their own card type (BATTLEGROUND_SPELL), which IsSpell doesn't cover
            if (entity.IsBaconSpell() || entity.IsSpell())
            {
                return !filter.HideSpells;
            }
            if (!entity.IsMinion())
            {
                return true;
            }
            var races = entity.GetRaces().FindAll(r => r != TAG_RACE.INVALID);
            if (races.Contains(TAG_RACE.ALL))
            {
                // Every type at once (amalgams): their own checkbox
                return !filter.HideAll;
            }
            // The types this minion counts as in this game, as the game's minion pool groups them: its own types that
            // are in the game, plus the types it's added to the pool for (Treasure Parrot is a Beast that counts as a
            // Pirate). A minion with none of the game's types counts as neutral.
            var inGame = RacesInGame();
            var types = races.FindAll(r => inGame.Contains(r));
            foreach (var subset in AccessibleMinionPoolBrowser.s_subsetTags)
            {
                if (inGame.Contains(subset.Value) && !types.Contains(subset.Value) && entity.HasTag(subset.Key))
                {
                    types.Add(subset.Value);
                }
            }
            if (types.Count == 0)
            {
                return !filter.HideNeutral;
            }
            return types.Exists(r => !filter.HiddenRaces.Contains(r));
        }

        protected override void ReadFilteredZoneEmpty()
        {
            // Every card in Bob's Tavern is hidden by the type filter (was just "Nothing", which sounded like an empty tavern)
            AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_NOTHING_MATCHES", "Nothing in Bob's Tavern matches your filter"));
        }

        // The checklist's choices until Enter applies them (Space checks or unchecks, Backspace leaves the filters as they
        // were). In Duos both filters are edited at once; m_editingFilter is the one shown.
        private readonly TavernFilter[] m_pendingFilters = { new TavernFilter(), new TavernFilter() };
        private int m_editingFilter;
        private TavernFilter Pending => m_pendingFilters[m_editingFilter];
        // Space's action for each checklist option, by index (the last ones have none and act like Enter)
        private readonly List<Action> m_typeFilterToggles = new List<Action>();

        private static string CheckedText(bool hidden) => hidden ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_NOT_CHECKED", "not checked") : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_CHECKED", "checked");

        private static string FilterName(int which) => which == PARTNERS ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_TEAMMATES", "Your teammate's filter") : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_YOURS", "Your filter");

        private void OpenTypeFilter()
        {
            ResetFilterIfNewGame();
            HearthstoneAccess.ModLog.Info($"type filter: opened (types: {string.Join(", ", RacesInGame())}; yours {m_filters[YOURS]}; partner's {m_filters[PARTNERS]}; duos {IsDuos})");
            m_pendingFilters[YOURS].CopyFrom(m_filters[YOURS]);
            m_pendingFilters[PARTNERS].CopyFrom(m_filters[PARTNERS]);
            m_editingFilter = ViewedFilter;
            m_typeFilterToggles.Clear();

            m_typeFilterMenu = new AccessibleMenu(this, IsDuos ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_TITLE_DUOS", "{0}. Show in Bob's Tavern", FilterName(m_editingFilter)) : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_TITLE", "Show in Bob's Tavern"), CancelTypeFilter);
            foreach (var race in RacesInGame())
            {
                var r = race;
                m_typeFilterMenu.AddOption(() => $"{GameStrings.GetRaceNameBattlegrounds(r)}, {CheckedText(Pending.HiddenRaces.Contains(r))}", ApplyTypeFilter);
                m_typeFilterToggles.Add(() =>
                {
                    if (!Pending.HiddenRaces.Remove(r))
                    {
                        Pending.HiddenRaces.Add(r);
                    }
                });
            }
            m_typeFilterMenu.AddOption(() => Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_AMALGAMS", "Amalgams, {0}", CheckedText(Pending.HideAll)), ApplyTypeFilter);
            m_typeFilterToggles.Add(() => Pending.HideAll = !Pending.HideAll);
            m_typeFilterMenu.AddOption(() => Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_NEUTRAL", "Neutral minions, {0}", CheckedText(Pending.HideNeutral)), ApplyTypeFilter);
            m_typeFilterToggles.Add(() => Pending.HideNeutral = !Pending.HideNeutral);
            m_typeFilterMenu.AddOption(() => Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_SPELLS", "Tavern spells, {0}", CheckedText(Pending.HideSpells)), ApplyTypeFilter);
            m_typeFilterToggles.Add(() => Pending.HideSpells = !Pending.HideSpells);
            m_typeFilterMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_SHOW_EVERYTHING", "Show everything"), () =>
            {
                Pending.Clear();
                ApplyTypeFilter();
            });
            m_typeFilterMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_DONE", "Done"), ApplyTypeFilter);
            m_typeFilterMenu.StartReading();
        }

        // Space in the checklist: checks or unchecks the current type (Enter applies). Tab and Shift+Tab in Duos: the
        // other filter (yours or your partner's), at the same place in the list.
        private bool HandleTypeFilterSpace()
        {
            if (IsDuos && (AccessibleKey.READ_NEXT_VALID_MENU_OPTION.IsPressed() || AccessibleKey.READ_PREV_VALID_MENU_OPTION.IsPressed()))
            {
                m_editingFilter = m_editingFilter == YOURS ? PARTNERS : YOURS;
                HearthstoneAccess.ModLog.Info("type filter: editing " + (m_editingFilter == PARTNERS ? "partner's" : "yours"));
                AccessibilityMgr.Output(this, FilterName(m_editingFilter));
                m_typeFilterMenu.ReadCurrentOption();
                return true;
            }
            if (!AccessibleKey.SPACE.IsPressed())
            {
                return false;
            }
            int index = m_typeFilterMenu.GetIndex();
            if (index >= 0 && index < m_typeFilterToggles.Count)
            {
                m_typeFilterToggles[index]();
                m_typeFilterMenu.ReadCurrentOption();
            }
            return true;
        }

        private void ApplyTypeFilter()
        {
            m_filters[YOURS].CopyFrom(m_pendingFilters[YOURS]);
            m_filters[PARTNERS].CopyFrom(m_pendingFilters[PARTNERS]);
            HearthstoneAccess.ModLog.Info($"type filter: applied (yours {m_filters[YOURS]}; partner's {m_filters[PARTNERS]})");
            CloseTypeFilter();
        }

        private void CancelTypeFilter()
        {
            m_typeFilterMenu = null;
            HearthstoneAccess.ModLog.Info("type filter: closed without changes");
            AccessibilityMgr.Output(this, IsDuos ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTERS_UNCHANGED", "Type filters unchanged.") : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_UNCHANGED", "Type filter unchanged."));
        }

        private void ToggleTypeFilterPause()
        {
            ResetFilterIfNewGame();
            if (!AnyFilterOn)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_NONE_SET", "No type filter set. {0} to choose types.", AccessibleKey.BATTLEGROUNDS_TYPE_FILTER));
                return;
            }
            m_filterPaused = !m_filterPaused;
            HearthstoneAccess.ModLog.Info("type filter: " + (m_filterPaused ? "paused" : "resumed"));
            if (m_filterPaused)
            {
                AccessibilityMgr.Output(this, IsDuos ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTERS_OFF", "Type filters off. Bob's Tavern shows everything.") : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_OFF", "Type filter off. Bob's Tavern shows everything."));
            }
            else
            {
                AccessibilityMgr.Output(this, FilterSummary());
            }
        }

        private void CloseTypeFilter()
        {
            m_typeFilterMenu = null;
            // Setting the filter turns it back on
            m_filterPaused = false;
            AccessibilityMgr.Output(this, FilterSummary());
        }

        // Solo: as before. Duos: each filter in turn.
        private string FilterSummary()
        {
            if (!IsDuos)
            {
                return m_filters[YOURS].On ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_ON", "Type filter on. Hiding {0}.", HiddenTypesText(m_filters[YOURS])) : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_OFF", "Type filter off. Bob's Tavern shows everything.");
            }
            string Part(int which) => m_filters[which].On ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_PART_ON", "{0}: hiding {1}.", FilterName(which), HiddenTypesText(m_filters[which])) : Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_PART_OFF", "{0}: off.", FilterName(which));
            return Part(YOURS) + " " + Part(PARTNERS);
        }

        private string HiddenTypesText(TavernFilter filter)
        {
            var hidden = new List<string>();
            foreach (var race in RacesInGame())
            {
                if (filter.HiddenRaces.Contains(race))
                {
                    hidden.Add(GameStrings.GetRaceNameBattlegrounds(race));
                }
            }
            if (filter.HideAll)
            {
                hidden.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_HIDDEN_AMALGAMS", "amalgams"));
            }
            if (filter.HideNeutral)
            {
                hidden.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_HIDDEN_NEUTRAL", "neutral minions"));
            }
            if (filter.HideSpells)
            {
                hidden.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_FILTER_HIDDEN_SPELLS", "Tavern spells"));
            }
            return string.Join(", ", hidden);
        }

        #endregion
	}
}

