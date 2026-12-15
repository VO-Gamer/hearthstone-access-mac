using PegasusGame;
using System;
using System.Collections.Generic;
using System.Text;
using static Accessibility.AccessibleSpeechUtils;

namespace Accessibility
{
    class AccessiblePowerTaskListDescriber
    {
        private AccessibleInGameState m_lastDescribedState;

        private bool m_blocked;

        private bool m_canSnapshot;

        private bool m_waitingForYourTurnBanner;

        private List<string> m_descriptionsWaitingForTurnChange = new List<string>();

        private TAG_STEP m_prevStep;

        private bool m_gameOfficiallyStarted;

        private bool m_turnStarted;

        private int m_numEndTurnAttempts;

        private static AccessiblePowerTaskListDescriber s_instance;

        // Battlegrounds
        private bool m_inBattlegroundsHeroAttackPhase;

        // Mercenaries: the ability being played, said once all of it has happened
        private readonly MercenariesActionNarration m_mercAction = new MercenariesActionNarration();
        private PowerTaskList m_mercStartSaid; // the Mercenaries ability whose start was said (SayMercenariesAbilityStart)

        // Hearthstone Duos (the 2v2 Tavern Brawl), see Follow2v2BoardSwap: the game the last described state is from,
        // whether that was your ally's, and your own board as it was when you went to your ally's
        private GameEntity m_describedGame;
        private bool m_describedAllysGame;
        private AccessibleInGameState m_ownBoardWhenLeft;

        public static AccessiblePowerTaskListDescriber Get()
		{
            if (s_instance == null)
			{
                InitInstance();
			}

            return s_instance;
		}

		private static void InitInstance()
		{
			if (AccessibleGameplayUtils.IsFindingOrPlayingBattlegrounds())
			{
                s_instance = new AccessibleBattlegroundsPowerTaskListDescriber();
			}
            else
			{
                s_instance = new AccessiblePowerTaskListDescriber();
			}
		}

		public void OnGameStart()
        {
            try
            {
                AccessibilityUtils.LogDebug("PTL OnGameStart");

                m_lastDescribedState = null;
                m_describedGame = null;
                m_describedAllysGame = false;
                m_ownBoardWhenLeft = null;
                m_canSnapshot = false;
                m_waitingForYourTurnBanner = false;
                m_descriptionsWaitingForTurnChange.Clear();
                m_prevStep = TAG_STEP.INVALID;
                m_gameOfficiallyStarted = false;
                m_turnStarted = false;
                m_numEndTurnAttempts = 0;

                AccessiblePlayDescriber.Get().Reset();
                AccessibleInGameState.Reset();
                m_mercAction.Reset();
                m_mercStartSaid = null;
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

		public void OnPowerTaskListStart(PowerTaskList taskList)
        {
            try
            {
                taskList.SetGlobalCompleteCallback(OnPowerTaskListEnd);

                Network.HistBlockStart blockStart = taskList.GetBlockStart();
                AccessibilityUtils.LogDebug($">>> Starting PowerTaskList.Id: {taskList.GetId()}. BlockType: {blockStart?.BlockType}");

                if (!GameState.Get().IsGameCreated())
                {
                    return;
                }
                SayMercenariesAbilityStart(taskList);
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        // Mercenaries: an ability is said as soon as any part of it runs, before its animation (see
        // MercenariesActionNarration). Queued behind what's being said, without holding the game.
        private void SayMercenariesAbilityStart(PowerTaskList taskList)
        {
            if (!MercenariesAccessibilityUtils.IsPlayingMercenaries() || !GameHasOfficiallyStarted())
            {
                return;
            }
            var origin = MercenariesActionNarration.AbilityOrigin(taskList);
            if (origin == null || origin == m_mercStartSaid)
            {
                return;
            }
            m_mercStartSaid = origin;
            var text = MercenariesActionNarration.StartSentence(origin);
            AccessibilityUtils.LogDebug($"SPS Mercenaries ability starts: {text}");
            HearthstoneAccess.ShadowNarration.Said(text); // Roadmap Phase 7, log only
            AccessibilityMgr.OutputAndWait(text, null, null);
            AccessibleHistoryMgr.Get().AddEntry(text);
        }

        public void OnPowerTaskListEnd(PowerTaskList taskList)
        {
            try
            {
                if (!GameState.Get().IsGameCreated())
                {
                    return;
                }
                AccessibilityUtils.LogDebug($">>> Ending PowerTaskList. Id: {taskList.GetId()}.");
                if (!AccessibleGameplayUtils.IsAwayFromOwnBoardIn2v2()) // 2v2 Tavern Brawl: not your ally's game
                {
                    MacAddOns.Each("OnTaskListEnded", a => a.OnTaskListEnded(taskList));
                }
                AccessibilityUtils.LogDebug("SPS blocking power processor");
                m_blocked = true;
                try
                {
                    SayMercenariesAbilityStart(taskList); // a list with no tasks never starts
                }
                catch (Exception e)
                {
                    AccessibilityUtils.LogDebug($"Mercenaries ability start failed: {e}");
                }

                var lines = new List<string>();

                var canDescribe = true;

                if (!GameHasOfficiallyStarted())
                {
                    canDescribe = false;
                }

                // Mercenaries (rewrite, 5 December 2026): an ability is said in one sentence once all of it has
                // happened (MercenariesActionNarration). One whose end wasn't seen is said before anything after it.
                bool mercenaries = canDescribe && MercenariesAccessibilityUtils.IsPlayingMercenaries();
                if (m_mercAction.Pending && !m_mercAction.Owns(taskList))
                {
                    var unfinishedState = m_mercAction.LatestState;
                    if (unfinishedState != null)
                    {
                        lines.AddRange(m_mercAction.Describe(taskList, m_lastDescribedState, unfinishedState, m_mercAction.Origin != null && m_mercAction.Origin == m_mercStartSaid));
                        m_lastDescribedState = unfinishedState;
                    }
                    m_mercAction.Reset();
                }
                if (mercenaries && !m_mercAction.Pending && MercenariesActionNarration.IsAbilityPlay(taskList))
                {
                    m_mercAction.Start(taskList);
                }
                bool inMercAction = m_mercAction.Pending && m_mercAction.Owns(taskList);

                if (taskList.IsOrigin() && taskList.IsPlayBlock())
                {
                    var played = AccessiblePlayDescriber.Get().OnCardPlayed(taskList);
                    if (!inMercAction)
                    {
                        AddIfNotNull(lines, played);
                    }
                }
                else if (taskList.IsOrigin() && taskList.IsBlockType(HistoryBlock.Type.FATIGUE))
                {
                    AccessibilityUtils.LogDebug("Fatigue");
                    AddIfNotNull(lines, AccessiblePlayDescriber.Get().OnFatigue(taskList));
                }
                else if (taskList.IsOrigin() && taskList.IsBlockType(HistoryBlock.Type.ATTACK))
                {
                    if (!inMercAction) // inside a Mercenaries ability its sentence says the attack
                    {
                        AddIfNotNull(lines, AccessiblePlayDescriber.Get().GetAttackText(taskList));
                        canDescribe = false;

                        if ((taskList.GetAttacker()?.IsHero() ?? false) || (taskList.GetDefender()?.IsHero() ?? false))
                        {
                            canDescribe = true; // Describe state when a Hero is involved as dmg taken is more important there
                        }
                        else if (mercenaries)
                        {
                            canDescribe = true; // Mercenaries has no heroes: the damage is the attack's result
                        }
                    }
                }

                if (taskList.IsOrigin() && taskList.IsTriggerBlock())
                {
                    AddIfNotNull(lines, AccessiblePlayDescriber.Get().OnCardTriggered(taskList));
                }

                var burnedCards = GetBurnedCards(taskList);
                if (burnedCards.Count > 0)
                {
                    lines.AddRange(AccessiblePlayDescriber.Get().OnCardsBurned(burnedCards, taskList));
                }

                // Battlegrounds hack
                canDescribe = OverrideCanDescribeIfNecessary(canDescribe);

                SnapshotAndDescribeGameState(lines, taskList, canDescribe);
            }
            catch (Exception e)
            {
                m_blocked = false;
                AccessibilityUtils.LogFatalError(e);
            }
        }

        // 2v2 Tavern Brawl (rewrite, 9 December 2026): switching boards swaps in your ally's whole game, or yours again
        // (AccessibleGameplay.Track2v2Board). The board before isn't compared with the board after: their cards would
        // come out as dying, appearing or turning into each other. Your ally's board starts fresh; back on yours, it's
        // compared with how you left it, so what happened there while you were away is said.
        private void Follow2v2BoardSwap()
        {
            var game = GameState.Get().GetGameEntity();
            if (game == m_describedGame)
            {
                return;
            }
            bool swapped = m_describedGame != null && m_lastDescribedState != null && GameMgr.Get().Is2v2Game();
            bool allys = AccessibleGameplayUtils.IsAwayFromOwnBoardIn2v2();
            m_describedGame = game;
            if (!swapped)
            {
                m_describedAllysGame = allys;
                return;
            }
            if (!m_describedAllysGame)
            {
                m_ownBoardWhenLeft = m_lastDescribedState;
            }
            m_lastDescribedState = allys ? null : m_ownBoardWhenLeft;
            if (GameMgr.Get().IsSpectator())
            {
                // Spectating: there's no board of "yours" to come back to; the one shown is read fresh (12 December 2026,
                // player's log: each switch read the whole board and hand as changes, "Your Hero became Kel'Thuzad...")
                m_lastDescribedState = null;
                m_ownBoardWhenLeft = null;
            }
            if (!allys)
            {
                m_ownBoardWhenLeft = null;
            }
            m_describedAllysGame = allys;
            AccessibilityUtils.LogDebug($"PTL 2v2 boards swapped: now {(allys ? "the ally's" : "your own")} board, compared with {(m_lastDescribedState == null ? "nothing" : "how you left it")}");
        }

		private bool OverrideCanDescribeIfNecessary(bool canDescribe)
		{
            if (AccessibleGameplayUtils.IsInBattlegroundsShopPhase())
			{
                return true;
			}

            return canDescribe;
		}

		private bool GameHasOfficiallyStarted()
        {
            if (!GameState.Get().IsGameCreated())
            {
                return false;
            }

            if (m_gameOfficiallyStarted)
            {
                return true;
            }

            // Tutorial games (no mulligan) must all go through one initial MAIN_READY step before they start (or so it seems)
            var step = GameState.Get().GetGameEntity().GetTag<TAG_STEP>(GAME_TAG.STEP);

            if (step == TAG_STEP.MAIN_READY)
            {
                m_gameOfficiallyStarted = true;
            }
            // Rewrite fix (player, 1 December 2026: "damage isn't read out" in Mercenaries): Mercenaries has no mulligan
            // and doesn't go through MAIN_READY, so the game never counted as started and nothing that changed on the
            // board (damage, healing, deaths) was described. Started once it's in its main steps.
            else if (MercenariesAccessibilityUtils.IsPlayingMercenaries() && step >= TAG_STEP.MAIN_BEGIN && step != TAG_STEP.FINAL_WRAPUP && step != TAG_STEP.FINAL_GAMEOVER)
            {
                m_gameOfficiallyStarted = true;
            }

            return m_gameOfficiallyStarted;
        }

        private static void AddIfNotNull(List<string> lines, string text)
        {
            if (text == null || text.Length == 0)
            {
                return;
            }

            lines.Add(text);
        }

        private static List<Entity> GetBurnedCards(PowerTaskList taskList)
        {
            var ret = new List<Entity>();

            List<PowerTask> taskList2 = taskList.GetTaskList();
            for (int i = 0; i < taskList2.Count; i++)
            {
                Network.PowerHistory power = taskList2[i].GetPower();
                if (power.Type != Network.PowerType.META_DATA)
                {
                    continue;
                }
                Network.HistMetaData histMetaData = (Network.HistMetaData)power;
                if (histMetaData.MetaType != HistoryMeta.Type.BURNED_CARD)
                {
                    continue;
                }
                if (histMetaData.Info.Count == 0)
                {
                    continue;
                }

                foreach (var entityId in histMetaData.Info)
                {
                    var entity = GameState.Get().GetEntity(entityId);

                    if (entity != null)
                    {
                        ret.Add(entity);
                    }
                }
            }

            return ret;
        }

        private void SnapshotAndDescribeGameState(List<string> lines, PowerTaskList taskList, bool canDescribe=true)
        {
            AccessibilityUtils.LogDebug($"PTL SnapshotAndDescribeGameState canDescribe={canDescribe}");

            var nextStep = GameState.Get().GetGameEntity().GetTag<TAG_STEP>(GAME_TAG.NEXT_STEP);
            var step = GameState.Get().GetGameEntity().GetTag<TAG_STEP>(GAME_TAG.STEP);

            if (step == TAG_STEP.MAIN_END)
            {
                AccessibilityUtils.LogDebug($"PTL SnapshotAndDescribeGameState D1");

                if (step != m_prevStep)
				{
                    // Battlegrounds-specific stuff to narrate Hero attacks
					m_inBattlegroundsHeroAttackPhase = false;
                    AccessibleGameplay.Get().OnMainStepEnd();
				}

				if (m_prevStep != step && m_turnStarted && IsRealEndTurn()) // IsRealEndTurn is because of Hemet Nesingwary and Illidan who break the game by ending the turn twice
                {
                    AccessibilityUtils.LogDebug($"PTL SnapshotAndDescribeGameState D2");

                    if (!AccessibleGameplayUtils.IsPlayingBattlegrounds())
					{
						lines.Add(LocalizedText.GAMEPLAY_TURN_ENDED);
//                        AccessibleHistoryMgr.Get().AddEntry(LocalizedText.GAMEPLAY_TURN_ENDED);
					}

					OnTurnEnded();
                    m_canSnapshot = true;
                }
            }
            else if (step == TAG_STEP.MAIN_READY) // Allow trigger effects to be described before turn-related stuff
            {
                lines.AddRange(OnTurnChange());
                AccessibilityUtils.LogDebug($"PTL SnapshotAndDescribeGameState D3");
                m_canSnapshot = true;
            }
            else if (step == TAG_STEP.MAIN_START_TRIGGERS)
            {
                AccessibilityUtils.LogDebug($"PTL SnapshotAndDescribeGameState D4");
                m_canSnapshot = true;
            }
            else if (step == TAG_STEP.MAIN_START)
            {
                AccessibilityUtils.LogDebug($"PTL SnapshotAndDescribeGameState D5");
                m_canSnapshot = true;
            }
            else if (step == TAG_STEP.MAIN_ACTION && step != m_prevStep)
			{
				AccessibleGameplay.Get().OnMainActionStep();
			}
			else if (step == TAG_STEP.BEGIN_MULLIGAN)
            {
                AccessibilityUtils.LogDebug($"PTL SnapshotAndDescribeGameState D6");
                m_canSnapshot = true;

                if (GameState.Get().IsFriendlySidePlayerTurn() && !m_turnStarted)
                {
                    // Start of game card (e.g. C'Thun) trigger during the mulligan and the banner comes first
                    m_waitingForYourTurnBanner = true;
                }
            }
            else if (m_prevStep == TAG_STEP.BEGIN_MULLIGAN && step != m_prevStep)
            {
                AccessibilityUtils.LogDebug($"PTL SnapshotAndDescribeGameState D7");
                m_canSnapshot = false;
            }

            m_prevStep = step;

            if (m_lastDescribedState == null)
            {
                AccessibilityUtils.LogDebug($"PTL SnapshotAndDescribeGameState D8");
                m_canSnapshot = true; // Start snapshotting after game starts due to tutorial stuff

                // Useful for e.g. handling reconnects in Battlegrounds
                AccessibleGameplay.Get().OnFirstTaskListStart();
            }

            if (!m_canSnapshot)
            {
                AccessibilityUtils.LogDebug($"PTL SnapshotAndDescribeGameState D9");

                if (!m_waitingForYourTurnBanner)
                {
                    AccessibilityUtils.LogDebug($"PTL SnapshotAndDescribeGameState D10");
                    Output(lines);
                }
                else
                {
                    AccessibilityUtils.LogDebug($"PTL SnapshotAndDescribeGameState D11");
                    m_descriptionsWaitingForTurnChange.AddRange(lines);
                    m_blocked = false;
                }
                return;
            }

            Follow2v2BoardSwap();

            var newState = AccessibleInGameState.GetCurrentState(taskList);

            // Mercenaries: a task list of the ability being played is said with the rest of the ability, once the last
            // one has ended (the state from before the ability is kept until then)
            if (m_mercAction.Pending && m_mercAction.Owns(taskList))
            {
                m_mercAction.Collect(taskList, lines, newState);
                if (!m_mercAction.IsLast(taskList))
                {
                    AccessibilityUtils.LogDebug("PTL SnapshotAndDescribeGameState Mercenaries ability goes on");
                    m_blocked = false;
                    return;
                }
                lines = m_mercAction.Describe(taskList, m_lastDescribedState, newState, m_mercAction.Origin == m_mercStartSaid);
                canDescribe = false; // the ability's sentence has the comparison in it
            }

            if (canDescribe) // TODO: Rethink this
            {
                AccessibilityUtils.LogDebug($"PTL SnapshotAndDescribeGameState D12");
                try
                {
                    var description = AccessibleInGameState.DescribeDiff(taskList, m_lastDescribedState, newState);

                    AddIfNotNull(lines, description);
                    //AccessibleHistoryMgr.Get().AddEntry(description);
                }
                catch (Exception e)
                {
                    // Rewrite fix (5 December 2026): a comparison that failed lost everything this task list had to
                    // say, and the state it compares from was never brought up to date (Mercenaries' missing heroes)
                    AccessibilityUtils.LogFatalError(e);
                }
            }

            // Roadmap Phase 7 step 3: the rewrite's narrator in the shadow of this one, log only (Mod/ShadowNarration.cs)
            HearthstoneAccess.ShadowNarration.Snapshot();

            var prevState = m_lastDescribedState;
            m_lastDescribedState = newState;
            var canOutputStateDiff = CanOutputStateDiff(taskList, prevState, newState);

            if (canOutputStateDiff)
            {
                AccessibilityUtils.LogDebug($"PTL SnapshotAndDescribeGameState D13");
                Output(lines);
            }
            else
            {
                AccessibilityUtils.LogDebug($"PTL SnapshotAndDescribeGameState D14");
                m_descriptionsWaitingForTurnChange.AddRange(lines);
                m_blocked = false;
            }

            // Hack for Battlegrounds - see below
            // Note: needs to be here so we don't read out things like "your opponent Hero became Bartender Bob etc" due to narration order
            OnNarrationEnd(taskList, prevState, newState, canOutputStateDiff);
        }

		private void OnNarrationEnd(PowerTaskList taskList, AccessibleInGameState prevState, AccessibleInGameState newState, bool hasOutputtedStateDiff)
		{
            // Necessary for Battlegrounds
            // TODO: Refactor everything once we figure out the final narration interface for Battlegrounds
            var opponentHeroChanged = AccessibleInGameState.HasOpponentHeroChanged(prevState, newState);

            if (opponentHeroChanged)
			{
                AccessibleGameplay.Get().OnOpponentHeroChanged();
			}

            var anyHeroGainedAtk = AccessibleInGameState.HasAnyHeroGainedAtk(prevState, newState);

            if (anyHeroGainedAtk)
			{
                AccessibleGameplay.Get().OnAnyHeroGainedAtk();
			}

            // Used for narrating permanent effects to Tarecgosa at the moment
            // TODO: Refactor everything once the interface is settled
            if (AccessibleGameplayUtils.IsInBattlegroundsCombatPhase())
			{
                HandleNarrationEndForBattlegrounds(taskList, prevState, newState, hasOutputtedStateDiff);
			}
		}

		private void HandleNarrationEndForBattlegrounds(PowerTaskList taskList, AccessibleInGameState prevState, AccessibleInGameState newState, bool hasOutputtedStateDiff)
		{
            // Note: hasOutputtedStateDiff is used to prevent against describing the same state twice in an edge case where
            // both the source card of a trigger and the target have permanent effects e.g. Tarecgosa gaining poison from a SI:Sefin
            var battlegroundsGameplay = AccessibleGameplay.Get() as AccessibleBattlegroundsGameplay;

            if (battlegroundsGameplay.IsInCombatPhase() && !hasOutputtedStateDiff)
			{
                var lines = BattlegroundsCardEffectInterpreter.GetTarecgosaDiffs(taskList, prevState, newState, battlegroundsGameplay.GetStateAtStartOfCombat());

                if (lines.Count > 0)
				{
                    Output(lines);
				}
			}
		}

		private bool CanOutputStateDiff(PowerTaskList taskList, AccessibleInGameState prevState, AccessibleInGameState newState)
		{
            // Hack for Battlegrounds while we don't refactor this entire thing
            // Note: need to figure out how much is going to be narrated before we even consider refactoring
            // As a starting point, describe everything within shop phase and leave everything out of combat phase until we get feedback from players
            if (AccessibleGameplayUtils.IsPlayingBattlegrounds())
			{
                return CanOutputStateDiffDuringBattlegrounds(taskList, prevState, newState);
			}

            return !m_waitingForYourTurnBanner;
		}

		private bool CanOutputStateDiffDuringBattlegrounds(PowerTaskList taskList, AccessibleInGameState before, AccessibleInGameState after)
		{
            if (GameState.Get().IsMulliganPhase())
			{
                // BG games start instantly for taskListDescriber
                return false;
			}

			if (AccessibleInGameState.HasOpponentHeroChanged(before, after))
			{
				// Bartender Bob became X is sometimes delayed (i.e. after the recruit phase starts)
				// Need to disable this or else we'll describe the tavern, your battlefield, hero powers, etc.
				return false;
			}

			if (m_inBattlegroundsHeroAttackPhase)
			{
                if (AccessibleInGameState.HasAnyHeroLostAtk(before, after))
				{
                    // Don't narrate attacks lost when the game ends. There's also a few edge cases when playing vs players where this would happen
                    return false;
				}

                if (AccessibleInGameState.HasAnyHeroRecoveredHealth(before, after))
				{
                    // Kel'Thuzad (i.e. ghost/dead players) causes your opponent's Hero to recover health at the end of the combat phase due to recovering back to 0
                    return false;
				}

				// Output state as normal as soon as one Hero attacks to inform about attack, damage and narrate any potential secrets (e.g. ice blocks) etc.
				return true;
			}

            if (AccessibleInGameState.HasPlayerReceivedCards(before, after))
			{
                // Output any received cards for cases such as Avenge(x): draw something, buddy meters, etc.
                return true;
			}

            var battlegroundsGameplay = AccessibleGameplay.Get() as AccessibleBattlegroundsGameplay;

            if (battlegroundsGameplay.IsInShopPhase())
			{
                return true;
			}
            else if (battlegroundsGameplay.IsInCombatPhase())
			{
                return BattlegroundsCardEffectInterpreter.ShouldOutputStateDiff(taskList, before, after);
			}

            return false;
		}

		private bool IsRealEndTurn()
        {
            m_numEndTurnAttempts++;

            return true;
        }

        private List<string> OnTurnChange()
        {
            var ret = new List<string>();

            if (m_turnStarted)
            {
                return ret;
            }

            m_turnStarted = true;

            if (GameState.Get().IsFriendlySidePlayerTurn())
            {
                m_waitingForYourTurnBanner = true;
            }
            else
            {
                if (!AccessibleGameplayUtils.IsPlayingBattlegrounds())
				{
					ret.Add(LocalizedText.GAMEPLAY_OPPONENT_TURN);
					DescribeInitialBoardStateIfNeeded(ret);
				}
			}

            return ret;
        }

        internal void OnTurnStart(bool readMana)
        {
            m_waitingForYourTurnBanner = false;
            m_turnStarted = true;

            var descriptions = new List<string>();
            descriptions.Add(LocalizedText.GAMEPLAY_YOUR_TURN);
            if (readMana)
            {
                descriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_TURN_START_READ_MANA, GameState.Get().GetFriendlySidePlayer().GetNumAvailableResources()));
            }
            DescribeInitialBoardStateIfNeeded(descriptions);
            descriptions.AddRange(m_descriptionsWaitingForTurnChange);
            m_descriptionsWaitingForTurnChange.Clear();

            Output(descriptions);
        }

        private static void DescribeInitialBoardStateIfNeeded(List<string> descriptions)
        {
            if (GameState.Get().GetTurn() != 1)
            {
                return;
            }

            // This is needed for some BoH such as Jaina 6 and Rexxar 3
            var friendlySideMinions = GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetCards();
            if (friendlySideMinions.Count > 0)
            {
                var friendlySideMinionNames = AccessibleSpeechUtils.GetNames(friendlySideMinions);
                descriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_SPECIAL_STARTING_PLAYER_BATTLEFIELD, friendlySideMinionNames));
            }

            var opposingSideMinions = GameState.Get().GetOpposingSidePlayer().GetBattlefieldZone().GetCards();
            if (opposingSideMinions.Count > 0)
            {
                var opposingSideMinionNames = AccessibleSpeechUtils.GetNames(opposingSideMinions);
                descriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_SPECIAL_STARTING_OPPONENT_BATTLEFIELD, opposingSideMinionNames));
            }
        }

        private void Output(string text)
        {
            if (text == null || text.Length == 0)
            {
                AccessibilityUtils.LogDebug("SPS Unblocking power processor");
                m_blocked = false;
                return;
            }

            AccessibilityUtils.LogDebug($"SPS Describing blocked task list: {text}");
            HearthstoneAccess.ShadowNarration.Said(text); // Roadmap Phase 7, log only
            AccessibilityMgr.OutputAndWait(text, OnOutputStart, OnOutputEnd);
            AccessibleHistoryMgr.Get().AddEntry(text);
        }

        private void Output(List<string> lines)
        {
            if (lines == null || lines.Count == 0)
            {
                AccessibilityUtils.LogDebug("SPS Unblocking power processor");
                m_blocked = false;
            }
            else
            {
                Output(AccessibleSpeechUtils.CombineLines(lines));
            }
        }

		internal void OnBattlegroundsHeroAttackPhase()
		{
            m_inBattlegroundsHeroAttackPhase = true;
		}

		internal void OnBattlegroundsHeroAttackPhaseEnd()
		{
            m_inBattlegroundsHeroAttackPhase = false;
		}

		private void OnOutputStart()
        {
        }

        private void OnOutputEnd()
        {
            AccessibilityUtils.LogDebug("SPS Unblocking power processor");
            m_blocked = false;
        }

        public bool IsBusy()
        {
            return m_blocked;
        }

        #region Weapon stuff

        private void OnTurnEnded()
        {
            var curPlayer = GameState.Get().GetCurrentPlayer();
            var otherPlayer = GameState.Get().GetFirstOpponentPlayer(curPlayer);

            if (curPlayer.HasWeapon())
            {
                AccessibleInGameState.MarkWeaponSheathed(curPlayer.GetHero());
            }

            if (otherPlayer.HasWeapon())
            {
                AccessibleInGameState.MarkWeaponUnsheathed(otherPlayer.GetHero());
            }

            m_turnStarted = false;

            AccessibleGameplay.Get().OnTurnEnded();
        }

        internal void OnReconnected()
        {
            AccessibilityUtils.LogDebug("PTL OnReconnected");
            m_gameOfficiallyStarted = true;
            m_turnStarted = true;
        }

        #endregion

		internal AccessibleInGameState GetLastDescribedState()
		{
            return m_lastDescribedState;
		}
    }
}
