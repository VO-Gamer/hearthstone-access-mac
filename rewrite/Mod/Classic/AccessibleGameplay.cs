using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    partial class AccessibleGameplay : AccessibleScreen
    {
        protected enum AccessibleGamePhase
        {
            WAITING_FOR_GAME_TO_START,
            MULLIGAN,
            WAITING_FOR_OPPONENT_MULLIGAN,
            PLAYING,
            GAME_OVER
        }

        protected enum AccessibleGameState
        {
            UNKNOWN,
            WAITING,
            OPPONENT_TURN,
            MAIN_OPTION_MODE,
            SUB_OPTION_MODE,
            TARGET_MODE,
            REVERSE_TARGET_DRAGGING_CARD,
            CHOICE_MODE,
            RewindMode,
            CHOICE_MODE_CHOICES_HIDDEN,
            SUMMONING_MINION,
            POSITIONING_LOCATION,
            PLAYING_CARD,
            PERFORMING_DECK_ACTION,
            CONFIRMING_END_TURN,
            BROWSING_HISTORY,
            ALL_MINIONS_TO_FACE,
            MINION_TO_FACE,

            // Battlegrounds-only
            BUYING_CARD,
            SELLING_MINION,
            MOVING_MINION,
            PASSING_CARD,
            VIEWING_TEAMMATES_BOARD,
            VIEWING_TEAMMATES_CHOICES,
            TEAMMATES_CHOICES_HIDDEN,
            READING_LEADERBOARD,
            SHOP_CHOICE,
        }

        private static AccessibleGameplay s_instance;

        protected AccessibleGamePhase m_curPhase;

        protected AccessibleGameState m_curState;
        private bool IsInBeginningChooseOne = false;//used to allow player to pick options after their mulligan.

        protected AccessibleGameState m_prevState;

        protected GameState.ResponseMode m_curResponseMode;
        protected GameState.ResponseMode m_prevResponseMode;

        protected IZone m_curZone;

        protected AccessibleCard m_cardBeingRead;

        protected Card m_heldCard;

        protected bool m_playerTurn;

        private bool m_confirmingEndTurn;

        // Hearthstone Duos (the 2v2 Tavern Brawl), see Track2v2EndTurn: the confirmation asks before taking an end back;
        // what the game said last about you and your ally having ended this turn; when the mod last took an end back
        private bool m_confirmingEndTurnCancel;
        private bool m_2v2LocalEnded;
        private bool m_2v2AllyEnded;
        private float m_2v2CancelSentAt = -100f;
        private static readonly HashSet<string> s_2v2FollowFailed = new HashSet<string>();

        // Hearthstone Duos, see Track2v2Board: whether the game shows your ally's board; when to say that a press of the
        // portal didn't change the board (-1: not waiting)
        private bool m_2v2OnAllysBoard;

        // Spectating a 2v2 game: the game entity of the board shown (it changes when the board does)
        private Entity m_2v2SpectatedGame;
        private float m_2v2SwitchCheckAt = -1f;

        // Hearthstone Duos, see AskToPassToAlly: the card Space asked about passing (null: none)
        private Entity m_2v2PassQuery;

        private bool m_sendingAllMinionsToFace;
        private Card m_curFaceAttacker;
        private bool m_sendingMinionToFace;
        private int m_minionAttackState;

        private float m_nextAction = 0; // Needed to circumvent a lot of frame-related issues that would arise otherwise

        // The clock for the waits between automatic attacks (an add-on that changes the game's speed sets real time)
        internal static Func<float> ActionClock = () => Time.time;

        // Choice mode
        protected AccessibleListOfItems<AccessibleCard> m_accessibleChoiceCards;

        protected bool m_waitingForChoiceConfirmation; // Multi-step choices (currently just BG trinkets)

        // Mulligan
        protected AccessibleListOfItems<AccessibleCard> m_accessibleMulliganCards;
        private Dictionary<AccessibleCard, bool> m_mulliganMarkedForReplacement;
        protected NormalButton m_mulliganConfirmButton;
        private bool m_waitingForMulliganReplacementCards;

        protected bool m_justReconnected;

        private bool m_performingDeckAction;
        private bool m_performingDeckActionWaitingForHold; // Used to prevent "Summon?" or "Play?" when a card is traded straight from hand but we still need to wait for it to be held

        protected bool m_forceAnnounceChooseTarget; // Needed so that cards with multiple targets can correctly inform the player.
        private bool m_reverseTargetWaitingForDrag;

        // New tutorial stuff
        private bool m_disableManaCounters;
        private bool m_disableCorpseCounters;

        internal static AccessibleGameplay Get()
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
                s_instance = new AccessibleBattlegroundsGameplay();
            }
            else
            {
                s_instance = new AccessibleGameplay();
            }
        }

        public void OnTurnStart()
        {
            try
            {
                AccessiblePowerTaskListDescriber.Get().OnTurnStart(!m_disableManaCounters);
                if (!AccessibleGameplayUtils.IsAwayFromOwnBoardIn2v2()) // 2v2: not your ally's game
                {
                    MacAddOns.Each("OnTurnStarted", a => a.OnTurnStarted());
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        public void OnCoinResult(bool friendlyPlayerGoesFirst)
        {
            if (friendlyPlayerGoesFirst)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_YOU_GO_FIRST));
            }
            else
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_OPPONENT_GOES_FIRST));
            }
        }

        public void OnStartingHand(List<Card> cards)
        {
            try
            {
                if (AccessibilityUtils.IsInPvPGame())
                {
                    var opponent = GameState.Get().GetOpposingSidePlayer();
                    var opponentName = opponent.GetName();
                    var opponentClass = opponent.GetHero().GetClass();
                    var opponentClassName = GameStrings.GetClassName(opponentClass);
                    AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_VS_PLAYER_ANNOUNCEMENT, opponentName, opponentClassName));
                    AccessibleHistoryMgr.Get().AddEntry(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_VS_PLAYER_ANNOUNCEMENT, opponentName, opponentClassName));
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }

            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_YOU_START_WITH_N_CARDS, cards.Count));
        }

        public virtual void EndMulligan()
        {
            try
            {
                if (m_accessibleMulliganCards != null)
                {
                    var originalCards = new HashSet<Card>(m_accessibleMulliganCards.Count);
                    m_accessibleMulliganCards.Items.ForEach(c => originalCards.Add(c.GetCard()));
                    var cardsAfterMulligan = GameState.Get().GetFriendlySidePlayer().GetHandZone().GetCards();
                    var newCards = new List<Card>();
                    var droppedCards = new List<Card>();

                    foreach (var card in originalCards)
                    {
                        if (!cardsAfterMulligan.Contains(card))
                        {
                            droppedCards.Add(card);
                        }
                    }

                    foreach (var card in cardsAfterMulligan)
                    {
                        if (!originalCards.Contains(card) && !IsCoinCard(card.GetEntity()))
                        {
                            newCards.Add(card);
                        }
                    }

                    if (droppedCards.Count > 0)
                    {
                        var droppedNames = AccessibleSpeechUtils.GetNames(droppedCards);
                        var newNames = AccessibleSpeechUtils.GetNames(newCards);
AccessibleHistoryMgr.Get().AddEntry(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_DISCARDED_CARDS, droppedNames));
                        AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_DREW_CARDS, newNames));
                        AccessibleHistoryMgr.Get().AddEntry(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_DREW_CARDS, newNames));
                    }
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }

            TransitionFromMulliganToGame();
        }

        protected void TransitionFromMulliganToGame()
        {
            m_accessibleMulliganCards = null;
            m_waitingForMulliganReplacementCards = false;

            OnGameStart();
        }

        private bool IsCoinCard(Entity entity)
        {
            return CosmeticCoinManager.Get()?.IsCoinCard(entity.GetCardId()) ?? false;
        }

        public void OnMulliganCardsDealt(List<Card> cards)
        {
        }

        public void OnGameplayScreenStart()
        {
            Reset();

            InitInstance();
            s_instance.Reset();

            AccessibilityMgr.SetScreen(s_instance);
        }

        protected virtual void Reset()
        {
            m_curPhase = AccessibleGamePhase.WAITING_FOR_GAME_TO_START;
            m_curState = AccessibleGameState.UNKNOWN;
            m_prevState = AccessibleGameState.UNKNOWN;
            m_curResponseMode = GameState.ResponseMode.NONE;
            m_prevResponseMode = GameState.ResponseMode.NONE;
            m_curZone = null;
            m_cardBeingRead = null;
            m_heldCard = null;
            m_playerTurn = false;
            m_confirmingEndTurn = false;
            m_confirmingEndTurnCancel = false;
            m_2v2LocalEnded = false;
            m_2v2AllyEnded = false;
            m_2v2CancelSentAt = -100f;
            m_2v2OnAllysBoard = false;
            m_2v2SpectatedGame = null;
            m_2v2SwitchCheckAt = -1f;
            m_2v2PassQuery = null;
            m_sendingAllMinionsToFace = false;
            m_curFaceAttacker = null;
            m_sendingMinionToFace = false;
            m_minionAttackState = 0;
            m_nextAction = 0;
            m_accessibleChoiceCards = null;
            m_zoneSelectedListeners.Clear();
            m_cardSelectedListeners.Clear();
            m_summoningMinionListeners.Clear();
            m_stopHidingMouse = false;
            m_waitingForMulliganReplacementCards = false;
            m_performingDeckAction = false;
            m_performingDeckActionWaitingForHold = false;
            m_forceAnnounceChooseTarget = false;
            m_reverseTargetWaitingForDrag = false;
            m_disableManaCounters = false;
            m_disableCorpseCounters = false;
            AccessibleHistoryMgr.Get().Reset();
        }

        public void DisableManaCounters()
        {
            m_disableManaCounters = true;
        }

        public void DisableCorpseCounters()
        {
            m_disableCorpseCounters = true;
        }

        public void OnCoinCard()
        {
            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_YOU_GET_THE_COIN));
        }

        public virtual void WaitingForOpponentToFinishMulligan()
        {
            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_WAITING_FOR_OPPONENT));
            m_curPhase = AccessibleGamePhase.WAITING_FOR_OPPONENT_MULLIGAN;
        }

        public void OnDrawCard(Card card)
        {
        }

        private void SetCardBeingRead(Card card, bool forceZoneRead)
        {
            m_cardBeingRead = AccessibleCard.CreateCard(this, card);
            var prevZone = m_curZone;
            m_curZone = card.GetAccessibleZone();
            NoteMercenariesAbilityFocus(card); // Mercenaries: the ability to come back to
            ReadZoneChangeIfNecessary(card, prevZone, m_curZone, forceZoneRead);
        }

        protected void ReadZoneChangeIfNecessary(Card card, IZone fromZone, IZone toZone, bool forceZoneRead)
        {
            if (fromZone == toZone && !forceZoneRead)
            {
                return;
            }
            // The zone was just read with a zone key: saying it again on the move is optional (mod options)
            if (AccessibleModOptions.SkipZoneNames && AccessibleModOptions.ZoneKeyPressedThisFrame())
            {
                return;
            }
            if (TryReadMercenariesZoneName(toZone))
            {
                return;
            }

            var player = GameState.Get().GetFriendlySidePlayer();
            var opponent = GameState.Get().GetOpposingSidePlayer();

            if (card.GetEntity().IsHeroPower() && card.GetEntity().IsControlledByFriendlySidePlayer())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_ZONE_PLAYER_HERO_POWER));
            }
            else if (card.GetEntity().IsHeroPower() && card.GetEntity().IsControlledByOpposingSidePlayer())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_ZONE_OPPONENT_HERO_POWER));
            }
            else if (card == player.GetWeaponCard())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_ZONE_PLAYER_WEAPON));
            }
            else if (card == opponent.GetWeaponCard())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_ZONE_OPPONENT_WEAPON));
            }
            else if (toZone == GetPlayerHand())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_ZONE_PLAYER_HAND));
            }
            else if (toZone == ZoneAdapter.Of(opponent.GetHandZone()))
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_ZONE_OPPONENT_HAND)); // Not needed atm
            }
            else if (toZone == GetPlayerMinions())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_ZONE_PLAYER_MINIONS));
            }
            else if (toZone == GetOpponentMinions())
            {
                ReadOpponentZoneName();
            }
            else if (toZone == GetPlayerSecrets())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_ZONE_PLAYER_SECRETS));
            }
            else if (toZone == GetOpponentSecrets())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_ZONE_OPPONENT_SECRETS)); // Not needed atm
            }
            else if (card.GetEntity().IsBattlegroundTrinket())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(card.GetEntity().IsControlledByFriendlySidePlayer() ? LocalizationKey.BATTLEGROUNDS_GAMEPLAY_ZONE_PLAYER_TRINKETS : LocalizationKey.BATTLEGROUNDS_GAMEPLAY_ZONE_OPPONENT_TRINKETS));
            }
        }

        protected virtual void ReadOpponentZoneName()
        {
            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_ZONE_OPPONENT_MINIONS));
        }

        public virtual void HandleInput()
        {
            if (GameState.Get() == null || InputManager.Get() == null)
            {
                // Game hasn't even started yet
                return;
            }

            if (GameState.Get().IsMulliganPhase() && !IsInBeginningChooseOne)
            {
                m_curPhase = AccessibleGamePhase.MULLIGAN;
            }
            else if (GameState.Get().IsGameOver())
            {
                m_curPhase = AccessibleGamePhase.GAME_OVER;
            }
            else if (GameState.Get().IsMulliganPhasePending())
            {
                m_curPhase = AccessibleGamePhase.WAITING_FOR_GAME_TO_START;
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

            switch (m_curPhase)
            {
                case AccessibleGamePhase.PLAYING:
                    HandleInGameInput();
                    break;
                case AccessibleGamePhase.MULLIGAN:
                    HandleMulliganInput();
                    break;
                default:
                    break;
            }
        }

        private void HandleMulliganInput()
        {
            if (m_accessibleMulliganCards == null)
            {
                return; // yield
            }

            if (m_justReconnected)
            {
                m_justReconnected = false;
            }

            HandleReadAnomaliesKey();

            if (AccessibleKey.MULLIGAN_MARK_CARD.IsPressed())
            {
                var focusedCard = m_accessibleMulliganCards.GetItemBeingRead();
                AccessibleInputMgr.MoveMouseTo(focusedCard.GetCard());
                AccessibleInputMgr.ClickLeftMouseButton();
                m_mulliganMarkedForReplacement[focusedCard] = !m_mulliganMarkedForReplacement[focusedCard];

                if (m_mulliganMarkedForReplacement[focusedCard])
                {
                    AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_MULLIGAN_WILL_BE_REPLACED));
                }
                else
                {
                    AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_MULLIGAN_WILL_NOT_BE_REPLACED));
                }
            }
            else if (AccessibleKey.CONFIRM.IsPressed())
            {
                m_mulliganConfirmButton.TriggerRelease();

                // Prevent flicker while the game starts and new cards are drawn
                m_waitingForMulliganReplacementCards = true;
                HideMouse();
            }
            else if (!m_waitingForMulliganReplacementCards)
            {
                m_accessibleMulliganCards.HandleAccessibleInput();
                MoveMouseToCard(m_accessibleMulliganCards.GetItemBeingRead().GetCard());
            }
        }

        private void HandleInGameInput()
        {
            if (m_justReconnected)
            {
                m_justReconnected = false;

                if (GameState.Get().IsFriendlySidePlayerTurn())
                {
                    AccessibilityMgr.Output(this, LocalizedText.GAMEPLAY_YOUR_TURN);
                }
                else
                {
                    AccessibilityMgr.Output(this, LocalizedText.GAMEPLAY_OPPONENT_TURN);
                }

                GameState.Get().RegisterGameOverListener(OnGameOver);
                AccessiblePowerTaskListDescriber.Get().OnReconnected();
            }

            UpdateState();

            Follow2v2("board", Track2v2Board);
            Follow2v2("end turn", Track2v2EndTurn);

            TrackMercenariesBrowsing();
            UpdateMercenariesAbilityZone();

            if (m_curState == AccessibleGameState.ALL_MINIONS_TO_FACE)
            {
                HandleAllMinionsToFace();
                return;
            }
            else if (m_curState == AccessibleGameState.MINION_TO_FACE)
            {
                HandleMinionToFace();
                return;
            }
            else if (m_curState == AccessibleGameState.PERFORMING_DECK_ACTION)
            {
                HandlePerformingDeckAction();
                return;
            }
            else if (m_curState == AccessibleGameState.REVERSE_TARGET_DRAGGING_CARD)
            {
                HandleReverseTargetDraggingCard();
                return;
            }

            try
            {
                UpdateMousePosition();
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
                StopReadingCard();
            }

            if (m_curState == AccessibleGameState.CONFIRMING_END_TURN)
            {
                if (AccessibleKey.CONFIRM.IsPressed() || AccessibleKey.END_TURN.IsPressed())
                {
                    if (m_confirmingEndTurnCancel)
                    {
                        m_2v2CancelSentAt = Time.realtimeSinceStartup;
                    }
                    EndTurn();
                    if (Is2v2Game())
                    {
                        // The turn doesn't end here until the ally has ended too, so the question isn't left open: another
                        // E would send the end again, and each one switches between ended and taken back
                        m_confirmingEndTurn = false;
                        m_confirmingEndTurnCancel = false;
                    }
                    return;
                }
                else if (Input.anyKeyDown)
                {
                    m_confirmingEndTurn = false;
                    m_confirmingEndTurnCancel = false;
                    UpdateState();
                }
            }

            // Mercenaries: your mercenary's open abilities are a choice, as a Discover's cards are
            if (HandleMercenariesAbilityChoice())
            {
                return;
            }

            if (Is2v2Game() && m_heldCard == null && Handle2v2BoardInput())
            {
                return;
            }

            if ((m_curState == AccessibleGameState.OPPONENT_TURN || m_curState == AccessibleGameState.MAIN_OPTION_MODE) && HandleEmotes())
            {
                return;
            }

            switch (m_curState)
            {
                case AccessibleGameState.WAITING:
                case AccessibleGameState.UNKNOWN:
                case AccessibleGameState.OPPONENT_TURN:
                    HandleCardReadingInput();
                    HandleCheckStatusKeys();
                    HandleZoneInput();
                    HandleValidOptionsSelectionInput();
                    HandleZoneSelection();
                    HandleHistoryInput();
                    return;
                case AccessibleGameState.MAIN_OPTION_MODE:
                    HandleCardReadingInput();
                    HandleCheckStatusKeys();
                    HandleMainOptionMode();
                    HandleEndTurnInput();
                    HandleHistoryInput();
                    return;
                case AccessibleGameState.SUB_OPTION_MODE:
                    HandleCheckStatusKeys();
                    HandleSubOptionMode();
                    return;
                case AccessibleGameState.CHOICE_MODE:
                    HandleCheckStatusKeys();
                    bool canHandleChoiceMode = HandleChoiceMode();
                    if (!canHandleChoiceMode) HandleTargetMode();
                    return;
                case AccessibleGameState.RewindMode:
                    HandleCheckStatusKeys();
                    HandleZoneSelection();
                    HandleZoneInput();
                    HandleCardReadingInput();
                    HandleRewindMode();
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
                    HandleDeckActionWhenHoldingCardInput();
                    return;
                case AccessibleGameState.POSITIONING_LOCATION:
                    HandleCardReadingInput();
                    HandleCheckStatusKeys();
                    HandleCardPlacement();
                    // HandleTradeCardWhenHoldingCardInput();
                    return;
                case AccessibleGameState.PLAYING_CARD:
                    //HandleCardReadingInput();
                    HandleCheckStatusKeys();
                    HandlePlayingCard();
                    HandleDeckActionWhenHoldingCardInput();
                    return;
                case AccessibleGameState.BROWSING_HISTORY:
                    HandleHistoryInput();
                    return;
                default:
                    return;
            }
        }

        protected void HandleTooltipReading()
        {
            AccessibilityUtils.ReadTooltip(this);
        }

        private void HandleAllMinionsToFace()
        {
            if (ActionClock() < m_nextAction)
            {
                return;
            }

            if (m_curFaceAttacker != null)
            {
                ClickCard(GameState.Get().GetOpposingSidePlayer().GetHeroCard());
                m_curFaceAttacker = null;
                SetNextAction();
            }
            else
            {
                List<Card> remainingAttackers = GetValidFaceAttackers();

                if (remainingAttackers.Count > 0)
                {
                    m_curFaceAttacker = remainingAttackers[0];
                    ClickCard(m_curFaceAttacker);
                    SetNextAction();
                }
                else
                {
                    m_sendingAllMinionsToFace = false;
                }
            }
        }

        private void HandleMinionToFace()
        {
            if (ActionClock() < m_nextAction)
            {
                return;
            }

            if (m_minionAttackState == 0)
            {
                ClickCard(m_cardBeingRead.GetCard());
                m_minionAttackState = 1;
                SetNextAction(0.1f);
            }
            else if (m_minionAttackState == 1)
            {
                ClickCard(GameState.Get().GetOpposingSidePlayer().GetHeroCard());
                m_minionAttackState = 2;
            }
            else
            {
                m_minionAttackState = 0;
                m_sendingMinionToFace = false;
            }
        }

        private void SetNextAction(float delay = 0f)
        {
            if(delay==0f) delay=HsaOptions.GetFloat("ACCESSIBILITY_AUTO_ATTACK_SPEED", 1.0f);
            if(delay==0f) delay=1.0f;
            m_nextAction = ActionClock() + delay;
        }

        private void ClickCard(Card card)
        {
            MoveMouseToCard(card);
            AccessibleInputMgr.ClickLeftMouseButton();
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
            else
            {
                HideMouse();
            }
        }

        private void HideMouse()
        {
            if (!m_stopHidingMouse)
            {
                AccessibleInputMgr.HideMouse();
            }
        }

        private void HandleDeckActionWhenHoldingCardInput()
        {
            if (AccessibleKey.PERFORM_DECK_ACTION.IsPressed() && CanPerformDeckAction(m_heldCard))
            {
                QueryDeckAction(m_heldCard);
            }
        }

        private void QueryDeckAction(Card card)
        {
            m_performingDeckAction = true;
            var key = GetDeckActionKey(card);
            AccessibilityMgr.Output(this, LocalizationUtils.Get(key));
        }

        private static LocalizationKey GetDeckActionKey(Card card)
        {
            var entity = card.GetEntity();
            if (entity.IsForgeable())
            {
                return LocalizationKey.GAMEPLAY_QUERY_FORGE_CARD;
            }
            if (entity.IsPrepareable())
            {
                return LocalizationKey.GAMEPLAY_QUERY_PREPARE_CARD;
            }
            return LocalizationKey.GAMEPLAY_QUERY_TRADE_CARD;
        }

        private bool CanPerformDeckAction(Card card)
        {
            if (card == null || card.GetAccessibleZone() != ZoneAdapter.Of(GameState.Get().GetFriendlySidePlayer().GetHandZone()))
            {
                return false;
            }

            return card.GetEntity().HasDeckAction() && !card.GetEntity().IsPassable();
        }

        private int m_summonPos;

        private Player.Side m_summoningSide;

        // The aim that Enter found off the board (CheckDropAim): while this card, side, slot and number of minions stay
        // the same, the middle of the zone instead
        private Card m_middleAimCard;
        private Player.Side m_middleAimSide;
        private int m_middleAimSlot;
        private int m_middleAimCount;

        protected void HandleCardPlacement()
        {
            var summoningStartedThisFrame = m_prevState != AccessibleGameState.SUMMONING_MINION && m_prevState != AccessibleGameState.POSITIONING_LOCATION;
            if (summoningStartedThisFrame)
            {
                m_middleAimCard = null;
                SetSummoningSide(Player.Side.FRIENDLY);
            }

            var battlefield = GetSummoningZone();

            if (battlefield.GetCardCount() == 0)
            {
                MoveMouseToZone(battlefield);
            }
            else
            {
                HandleSummoningPositionInput();

                // Rewrite fix (27 November 2026): the board can change while you place a card (Battlegrounds
                // triggers add or remove minions), which left the chosen slot past the end. That threw every frame,
                // so Enter and Escape did nothing until another key moved the slot
                m_summonPos = Math.Max(1, Math.Min(m_summonPos, battlefield.GetLastPos()));
                if (m_summonPos == battlefield.GetLastPos())
                {
                    MoveMouseToRightOfZone(battlefield);
                }
                else if (m_summonPos == 1)
                {
                    MoveMouseToLeftOfZone(battlefield);
                }
                else
                {
                    var prevMinion = battlefield.GetCardAtSlot(m_summonPos - 1);
                    var nextMinion = battlefield.GetCardAtSlot(m_summonPos);
                    if (prevMinion == null || nextMinion == null)
                    {
                        MoveMouseToRightOfZone(battlefield);
                    }
                    else
                    {
                        var pos = prevMinion.transform.position + (nextMinion.transform.position - prevMinion.transform.position) / 2;
                        AccessibleInputMgr.MoveMouseToWorldPosition(pos);
                    }
                }
            }

            if (m_middleAimCard != null && m_middleAimCard == m_heldCard && m_middleAimSide == m_summoningSide && m_middleAimSlot == m_summonPos && m_middleAimCount == battlefield.GetCardCount())
            {
                MoveMouseToZone(battlefield);
            }
            else
            {
                m_middleAimCard = null;
            }

            HandleSummoningSideInput();
            // Roadmap phase 1 (14 December 2026): with the drop hooks the game takes the side and slot from the mod, so
            // the pointer's aim doesn't need checking
            HandleConfirmOrCancel(beforeClick: () =>
            {
                if (!NoteDrop(HearthstoneAccess.ClassicDrops.Intent.Board, m_summoningSide, $"{m_curState}, slot {m_summonPos}"))
                {
                    CheckDropAim();
                }
            });
        }

        // Roadmap phase 1 (14 December 2026): the drop Enter is about to make, for ClassicDrops. True when the game file
        // takes the mod's answers for it (where the card lands), so the pointer's place doesn't matter.
        internal bool NoteDrop(HearthstoneAccess.ClassicDrops.Intent intent, Player.Side side = Player.Side.FRIENDLY, string detail = null)
        {
            try
            {
                return HearthstoneAccess.ClassicDrops.Expect(m_heldCard, intent, side, detail ?? m_curState.ToString());
            }
            catch (Exception e)
            {
                HearthstoneAccess.ModLog.Error("drop: " + e.Message);
                return false;
            }
        }

        // Rewrite fix (8 December 2026, a tester couldn't play minions until they changed the screen resolution): the game
        // takes a dropped minion or location only when the mouse is over the board's hitbox (InputManager.
        // DropHeldMinionLikeCard asks GameLayer.InvisibleHitBox2 through the main camera, which also fails off the screen
        // or under something with a higher hit priority); otherwise the card goes back to the hand without a word. So
        // Enter asks the game the same question first. When the aim misses, the middle of the zone, if the match-drop-slot
        // hook gives the game the chosen slot (without it the minion would land in the middle). Logged either way.
        private void CheckDropAim()
        {
            var battlefield = GetSummoningZone();
            var aim = AccessibleInputMgr.AimedPosition;
            if (battlefield == null || HearthstoneAccess.Game.HitTest.OverBattlefield(aim) != false)
            {
                return;
            }
            var screen = $"{Screen.width}x{Screen.height}{(Screen.fullScreen ? " full screen" : " in a window")}";
            if (battlefield.GetCardCount() == 0)
            {
                HearthstoneAccess.ModLog.Info($"drop aim: the middle of the empty board at {aim} isn't over the board ({screen})");
                return;
            }
            if (!HearthstoneAccess.Hooks.IsInstalled("match-drop-slot") || !HearthstoneAccess.Hooks.CanSupplyResults)
            {
                HearthstoneAccess.ModLog.Info($"drop aim: slot {m_summonPos} at {aim} isn't over the board ({screen}); kept, since without the match-drop-slot hook the middle would lose the slot");
                return;
            }
            var middleWorld = battlefield.GetComponent<Collider>().bounds.center;
            var middle = AccessibleInputMgr.GetMousePosition(middleWorld);
            var middleOver = HearthstoneAccess.Game.HitTest.OverBattlefield(middle);
            HearthstoneAccess.ModLog.Info($"drop aim: slot {m_summonPos} at {aim} isn't over the board ({screen}); the middle {middle} {(middleOver == false ? "isn't either" : "is used instead")}");
            if (middleOver == false)
            {
                return;
            }
            m_middleAimCard = m_heldCard;
            m_middleAimSide = m_summoningSide;
            m_middleAimSlot = m_summonPos;
            m_middleAimCount = battlefield.GetCardCount();
            AccessibleInputMgr.MoveMouseToWorldPosition(middleWorld);
        }

        // The board slot the player chose while placing a held minion or location (1 = leftmost, as the game's
        // PlayZoneSlotMousedOver counts), or null when not placing this card in this zone
        internal int? ChosenSummonSlot(ZonePlay zone, Card card)
        {
            if ((m_curState != AccessibleGameState.SUMMONING_MINION && m_curState != AccessibleGameState.POSITIONING_LOCATION) || card == null || card != m_heldCard || zone == null || zone != GetSummoningZone())
            {
                return null;
            }
            return Math.Max(1, Math.Min(m_summonPos, zone.GetLastPos()));
        }

        private void SetSummoningSide(Player.Side side)
        {
            m_summoningSide = side;

            m_summonPos = GetSummoningZone().GetLastPos();
            QuerySummonPosition(0);
        }

        private Zone GetSummoningZone()
        {
            return ZoneMgr.Get().FindZoneOfType<ZonePlay>(m_summoningSide);
        }

        private void HandleSummoningPositionInput()
        {
            if (AccessibleKey.READ_PREV_ITEM.IsPressed())
            {
                QuerySummonPosition(-1);
            }
            else if (AccessibleKey.READ_NEXT_ITEM.IsPressed())
            {
                QuerySummonPosition(1);
            }
            else if (AccessibleKey.READ_FIRST_ITEM.IsPressed())
            {
                m_summonPos = 1;
                QuerySummonPosition(0);
            }
            else if (AccessibleKey.READ_LAST_ITEM.IsPressed())
            {
                var battlefield = GetSummoningZone();
                var lastPos = battlefield.GetLastPos();
                m_summonPos = lastPos;
                QuerySummonPosition(0);
            }
            else
            {
                int? numKeyPressed = AccessibleInputMgr.TryGetPressedNumKey();

                if (numKeyPressed.HasValue)
                {
                    var battlefield = GetSummoningZone();
                    var lastPos = battlefield.GetLastPos();

                    m_summonPos = Math.Min(lastPos, numKeyPressed.Value);
                    QuerySummonPosition(0);
                }
            }
        }

        private void HandleSummoningSideInput()
        {
            if (!CanChangeSummoningSide())
            {
                return;
            }

            if (m_summoningSide == Player.Side.FRIENDLY && (AccessibleKey.SWITCH_TO_OPPOSING_SUMMONING_SIDE.IsPressed() || (!HearthstoneAccess.Platform.OS.IsWindows && AccessibleKey.SWITCH_TO_OPPOSING_SUMMONING_SIDE_MAC.IsPressed()) || AccessibleKey.SWITCH_TO_OPPOSING_SUMMONING_SIDE_PAGE.IsPressed()))
            {
                SetSummoningSide(Player.Side.OPPOSING);
            }
            else if (m_summoningSide == Player.Side.OPPOSING && (AccessibleKey.SWITCH_TO_FRIENDLY_SUMMONING_SIDE.IsPressed() || (!HearthstoneAccess.Platform.OS.IsWindows && AccessibleKey.SWITCH_TO_FRIENDLY_SUMMONING_SIDE_MAC.IsPressed()) || AccessibleKey.SWITCH_TO_FRIENDLY_SUMMONING_SIDE_PAGE.IsPressed()))
            {
                SetSummoningSide(Player.Side.FRIENDLY);
            }
        }

        private bool CanChangeSummoningSide()
        {
            return m_heldCard?.GetEntity()?.HasDisguisedAction() ?? false;
        }

        private void QuerySummonPosition(int inc)
        {
            var prevSummonPos = m_summonPos;
            var battlefield = GetSummoningZone();
            var lastPos = battlefield.GetLastPos();

            m_summonPos += inc;

            if (m_summonPos > lastPos)
            {
                m_summonPos = lastPos;
            }
            else if (m_summonPos < 1)
            {
                m_summonPos = 1;
            }

            if (inc != 0 && prevSummonPos == m_summonPos)
            {
                return;
            }

            if (battlefield.GetCardCount() == 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(GetSideKey(LocalizationKey.GAMEPLAY_QUERY_SUMMON_MINION, LocalizationKey.GAMEPLAY_QUERY_SUMMON_MINION_OPPOSING_SIDE)));
            }
            else if (m_summonPos == lastPos)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(GetSideKey(LocalizationKey.GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_RIGHT, LocalizationKey.GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_RIGHT_OPPOSING_SIDE)));
            }
            else if (m_summonPos == 1)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(GetSideKey(LocalizationKey.GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_LEFT, LocalizationKey.GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_LEFT_OPPOSING_SIDE)));
            }
            else
            {
                var prevMinion = battlefield.GetCardAtSlot(m_summonPos - 1);
                var nextMinion = battlefield.GetCardAtSlot(m_summonPos);
                var prevMinionName = GetPreferredCardName(prevMinion);
                var nextMinionName = GetPreferredCardName(nextMinion);
                AccessibilityMgr.Output(this, LocalizationUtils.Format(GetSideKey(LocalizationKey.GAMEPLAY_QUERY_SUMMON_MINION_BETWEEN, LocalizationKey.GAMEPLAY_QUERY_SUMMON_MINION_BETWEEN_OPPOSING_SIDE), prevMinionName, nextMinionName));
            }

            OnSummoningMinion(m_heldCard);

            LocalizationKey GetSideKey(LocalizationKey friendlyKey, LocalizationKey opposingKey)
            {
                return m_summoningSide == Player.Side.FRIENDLY ? friendlyKey : opposingKey;
            }
            }

        protected virtual string GetPreferredCardName(Card card)
        {
            return card.GetEntity().GetName();
        }

        protected void HandlePlayingCard()
        {
            if (AccessibleUnityInput.Get().GetMousePosition().y < AccessibleInputMgr.GetMousePosition(GameState.Get().GetFriendlySidePlayer().GetHeroCard()).y)
            {
                MoveMouseToZone(GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone());
            }

            if (GameState.Get().IsInTargetMode())
            {
                HandleTargetMode();
            }
            else
            {
                if (m_prevState != AccessibleGameState.PLAYING_CARD && !RequiresTarget(m_heldCard)) // If a target is required, "choose a target" will already indicate we're using it
                {
                    QueryPlayCard();
                }

                HandleConfirmOrCancel(beforeClick: () => NoteDrop(HearthstoneAccess.ClassicDrops.Intent.Board));
            }
        }

        private void HandlePerformingDeckAction()
        {
            Collider collider = Board.Get().GetDeckActionArea();
            // Rewrite fix (player, 12 December 2026: "trading and preparing are broken if animations are sped up"). The aim
            // is worked out from where the card is now, half a card to the right of the area's nearest point, and build 54
            // moved the pointer there every frame. At normal speed the card trails the pointer, so it's over the deck when
            // Enter comes. Sped up, the card is on the pointer at once, so each frame's aim was half a card further right:
            // the pointer walked to the area's edge (the log shows it stepping right), and whether the card was still
            // inside when Enter came depended on the screen. Once the game counts the card as over the deck (the check it
            // makes when the card is let go), the pointer now stays put.
            if (collider != null && !m_heldCard.IsInDeckActionArea())
            {
                var cardBounds = m_heldCard.GetActor().GetMeshRenderer().bounds;
                Vector3 tradeAreaCenter = collider.bounds.ClosestPoint(m_heldCard.gameObject.transform.position);
                Vector3 target = tradeAreaCenter;
                target.x += cardBounds.size.x / 2;
                AccessibleInputMgr.MoveMouseToWorldPosition(target);
            }

            HandleConfirmOrCancel(beforeClick: () =>
            {
                if (!NoteDrop(HearthstoneAccess.ClassicDrops.Intent.DeckAction) && !m_heldCard.IsInDeckActionArea())
                {
                    AccessibilityUtils.LogDebug($"deck action: the card isn't over the deck when Enter is pressed (card at {m_heldCard.gameObject.transform.position}, area {collider?.bounds})");
                }
            });
        }

        private void HandleReverseTargetDraggingCard()
        {
            var interactableObject = GameState.Get().GetInteractableObject();
            if (interactableObject != null)
            {
                AccessibleInputMgr.MoveMouseTo(interactableObject);

                HandleConfirmOrCancel(beforeClick: () => NoteDrop(HearthstoneAccess.ClassicDrops.Intent.ReverseTarget));

                if (m_prevState != AccessibleGameState.REVERSE_TARGET_DRAGGING_CARD)
                {
                    AccessibilityMgr.Output(this, LocalizedText.GLOBAL_PRESS_ENTER_TO_CONFIRM_OR_BACKSPACE_TO_CANCEL);
                }

            }
        }

        private bool RequiresTarget(Card heldCard)
        {
            return GameState.Get().EntityHasTargets(heldCard.GetEntity());
        }

        private void QueryPlayCard()
        {
            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_QUERY_PLAY_CARD));
        }

        private void HandleConfirmOrCancel(bool targetRequired = false, Action beforeClick = null)
        {
            if (AccessibleKey.CONFIRM.IsPressed())
            {
                if (!targetRequired || m_cardBeingRead != null)
                {
                    beforeClick?.Invoke();
                    AccessibleInputMgr.ClickLeftMouseButton();
                }
            }
            else if (AccessibleKey.BACK.IsPressed())
            {
                CancelOption();
            }
        }

        private void HandleEndTurnInput()
        {
            if (!GameState.Get().IsInMainOptionMode())
            {
                return;
            }

            // Hearthstone Duos: once you've ended, the game's End Turn button takes the end back, so the key asks first
            if (Is2v2Game() && GameState.Get().GetLocalSidePlayerEndedTurnIn2v2())
            {
                if (AccessibleKey.FORCE_END_TURN.IsPressed() || AccessibleKey.END_TURN.IsPressed())
                {
                    AccessibilityMgr.Output(this, CancelEndTurnQuestion());
                    StopReadingCard();
                    m_confirmingEndTurn = true;
                    m_confirmingEndTurnCancel = true;
                }
                return;
            }

            if (AccessibleKey.FORCE_END_TURN.IsPressed())
            {
                EndTurn();
            }

            if (AccessibleKey.END_TURN.IsPressed())
            {
                if (EndTurnButton.Get().HasNoMorePlays())
                {
                    EndTurn();
                }
                else
                {
                    var mercenariesQuestion = GetMercenariesEndTurnQuestion();
                    if (mercenariesQuestion != null)
                    {
                        AccessibilityMgr.Output(this, mercenariesQuestion);
                    }
                    else if (PlayerHasReadyAttackers() || PlayerHeroCanStillAttack())
                    {
                        AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_QUERY_END_TURN_WHEN_CAN_ATK));
                    }
                    else if (PlayerHasReadyLocations())
                    {
                        AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_QUERY_END_TURN_WHEN_CAN_USE_LOCATION));
                    }
                    else if (PlayerCanStillUseHeroPower())
                    {
                        AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_QUERY_END_TURN_WHEN_CAN_USE_HERO_POWER));
                    }
                    else
                    {
                        AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_QUERY_END_TURN_WHEN_VALID_PLAYS));
                    }

                    StopReadingCard();
                    m_confirmingEndTurn = true;
                }
            }
        }

        private bool PlayerHasReadyAttackers()
        {
            List<Card> cards = GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetCards();

            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i].GetEntity().IsMinion() && GameState.Get().HasResponse(cards[i].GetEntity()))
                {
                    return true;
                }
            }
            return false;
        }

        private bool PlayerHeroCanStillAttack()
        {
            var player = GameState.Get().GetFriendlySidePlayer();

            if (GameState.Get().HasResponse(player.GetHero()))
            {
                return true;
            }
            return false;
        }

        private bool PlayerHasReadyLocations()
        {
            List<Card> cards = GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetCards();

            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i].GetEntity().IsLocation() && GameState.Get().HasResponse(cards[i].GetEntity()))
                {
                    return true;
                }
            }
            return false;
        }

        private bool PlayerCanStillUseHeroPower()
        {
            var player = GameState.Get().GetFriendlySidePlayer();
            var heroPower = player.GetHeroPower();

            if (heroPower == null)
            {
                return false;
            }

            return GameState.Get().HasResponse(heroPower);
        }

        private void HandleMainOptionMode()
        {
            if (AccessibleKey.SEND_ALL_MINIONS_TO_FACE.IsPressed())
            {
                SendAllMinionsToFace();
                return;
            }
            else if (AccessibleKey.SEND_MINION_TO_FACE.IsPressed())
            {
                SendMinionToFace();
                return;
            }

            HandleZoneInput();
            HandleValidOptionsSelectionInput();
            HandleZoneSelection();

            if (AccessibleKey.CONFIRM.IsPressed())
            {
                ClickCard();
            }
            else if (AccessibleKey.PERFORM_DECK_ACTION.IsPressed() && m_cardBeingRead != null && CanPerformDeckAction(m_cardBeingRead.GetCard()))
            {
                QueryDeckAction(m_cardBeingRead.GetCard());
                ClickCard(true);
            }
        }

        private void SendAllMinionsToFace()
        {
            if (GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetCardCount() == 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEND_TO_FACE_NO_MINIONS));
                return;
            }

            // No enemy hero in Mercenaries (rewrite fix, 5 December 2026: this key threw there)
            var enemyHero = GameState.Get().GetOpposingSidePlayer()?.GetHero();
            if (enemyHero == null || !enemyHero.CanBeAttacked())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEND_TO_FACE_HERO_CANT_BE_ATTACKED));
                return;
            }

            if (!enemyHero.CanBeTargetedByOpponents())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEND_TO_FACE_HERO_CANT_BE_TARGETED));
                return;
            }

            List<Card> validAttackers = GetValidFaceAttackers();

            if (validAttackers.Count == 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEND_TO_FACE_HERO_NO_VALID_ATTACKERS));
            }
            else
            {
                m_sendingAllMinionsToFace = true;
            }
        }

        private void SendMinionToFace()
        {
            if (m_cardBeingRead == null)
            {
                return;
            }

            if (m_cardBeingRead.GetCard().GetAccessibleZone() != ZoneAdapter.Of(GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone()))
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEND_TO_FACE_NOT_FRIENDLY_MINION));
                return;
            }

            if (!m_cardBeingRead.GetCard().GetEntity().IsMinion())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEND_TO_FACE_NOT_MINION));
                return;
            }

            if (!IsValidFaceAttacker(m_cardBeingRead.GetCard()))
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEND_TO_FACE_NOT_VALID_ATTACKER));
                return;
            }

            // No enemy hero in Mercenaries (rewrite fix, 5 December 2026: this key threw there)
            var enemyHero = GameState.Get().GetOpposingSidePlayer()?.GetHero();
            if (enemyHero == null || !enemyHero.CanBeAttacked())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEND_TO_FACE_HERO_CANT_BE_ATTACKED));
                return;
            }

            if (!enemyHero.CanBeTargetedByOpponents())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEND_TO_FACE_HERO_CANT_BE_TARGETED));
                return;
            }

            m_sendingMinionToFace = true;
        }

        public void OnReconnected()
        {
            AccessibilityMgr.InterruptTexts();
            AccessibilityMgr.Output(this, LocalizedText.GLOBAL_RECONNECTED);

            m_justReconnected = true;
        }

        private List<Card> GetValidFaceAttackers()
        {
            List<Card> ret = new List<Card>();
            List<Entity> faceTargetters = GetOptionsWithTarget(GameState.Get().GetOpposingSidePlayer().GetHero());

            foreach (var entity in faceTargetters)
            {
                if (entity.IsMinion() && !entity.HasActivatableMinionAbilities() && entity.GetCard()?.GetAccessibleZone() == ZoneAdapter.Of(GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone()))
                {
                    ret.Add(entity.GetCard());
                }
            }

            return ret;
        }

        private List<Entity> GetOptionsWithTarget(Entity target)
        {
            List<Entity> ret = new List<Entity>();
            Network.Options optionsPacket = GameState.Get().GetOptionsPacket();

            if (optionsPacket == null)
            {
                return ret;
            }

            for (int i = 0; i < optionsPacket.List.Count; i++)
            {
                Network.Options.Option option = optionsPacket.List[i];
                if (option.Type == Network.Options.Option.OptionType.POWER)
                {
                    if (option.Main.IsValidTarget(target.GetEntityId()))
                    {
                        ret.Add(GameState.Get().GetEntity(option.Main.ID));
                    }
                }
            }

            return ret;
        }

        private bool IsValidFaceAttacker(Card minion)
        {
            return GetValidFaceAttackers().Contains(minion);
        }

        private void EndTurn()
        {
            InputManager.Get().DoEndTurnButton();
            StopReadingCard();
        }

        private static bool Is2v2Game() => GameMgr.Get() != null && GameMgr.Get().Is2v2Game();

        private static string CancelEndTurnQuestion() =>
            Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_QUERY_CANCEL_END_TURN", "Waiting for your ally. Press {0} again to cancel ending your turn.", AccessibleKey.END_TURN.ToString());

        // Hearthstone Duos (GameMgr.Is2v2Game, the 2v2 Tavern Brawl): the team's turn ends once both allies have ended
        // theirs, or when the timer runs out. Ending yours only marks you done (THO_LOCAL_ENDED_TURN), and the game's End
        // Turn button then reads "Cancel": pressing it again takes the end back. Build 54 had no Duos code: its first E
        // ended your part without a word, the next one said "You still have valid plays" (the game's no-more-plays check
        // is false once you've ended), and confirming took the end back (player, 9 December 2026: "Why can't I end my
        // turn": each E switched between ended and taken back until the timer ran out). Said here, from what the game
        // shows on its button: that you're waiting for your ally, that an end the mod took back is taken back, and
        // "Ally done" (THO_ALLY_ENDED_TURN) while you're still playing. Run every frame.
        private void Track2v2EndTurn()
        {
            var state = GameState.Get();
            if (state != null && Is2v2Game() && state.GetFriendlySidePlayer() == null)
            {
                return; // the boards are being swapped (see Track2v2Board): kept as they were
            }
            bool active = state != null && Is2v2Game() && state.IsFriendlySidePlayerTurn();
            bool local = active && state.GetLocalSidePlayerEndedTurnIn2v2();
            bool ally = active && state.GetAllyPlayerEndedTurnIn2v2();
            if (active)
            {
                if (local && !m_2v2LocalEnded && !ally)
                {
                    AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_WAITING_FOR_ALLY", "Waiting for your ally."));
                }
                else if (!local && m_2v2LocalEnded && Time.realtimeSinceStartup - m_2v2CancelSentAt < 5f)
                {
                    m_2v2CancelSentAt = -100f;
                    AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_END_TURN_CANCELLED", "End turn cancelled."));
                }
                if (ally && !m_2v2AllyEnded && !local)
                {
                    AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_ALLY_DONE", "Your ally is done."));
                }
            }
            m_2v2LocalEnded = local;
            m_2v2AllyEnded = ally;
        }

        // Runs one of the 2v2 followers (every frame), logging it once if it fails
        private static void Follow2v2(string what, Action follow)
        {
            try
            {
                follow();
            }
            catch (Exception e)
            {
                if (s_2v2FollowFailed.Add(what)) // once: this runs every frame
                {
                    AccessibilityUtils.LogDebug($"Following the 2v2 {what} failed: {e}");
                }
            }
        }

        // Hearthstone Duos: your ally's board (player, 9 December 2026: "check the code for seeing your ally's stuff").
        // In the game you click the portal beside your deck (HS_Duos loads it; HSDuosViewer.OnPortalClicked asks the
        // server for your ally's game, or yours again), and the server then swaps the whole game for your ally's
        // (GameState.OnResetGame): their board in your seat, a game you aren't a player in (GameState.GetLocalSidePlayer
        // is null there), until the portal is clicked again. Nothing in the mod could press it (build 54 had no Duos
        // code). The Duos keys (Control+Tab; Option+Tab on a Mac) press it as a click does. On your ally's board, E and
        // L say how to go back, as nothing of yours can be done there.
        private bool Handle2v2BoardInput()
        {
            // The card Space asked about: Enter or Space passes it, any other key lets it be (and does what it does)
            if (m_2v2PassQuery != null)
            {
                if (AccessibleKey.CONFIRM.IsPressed() || AccessibleKey.SPACE.IsPressed())
                {
                    var card = m_2v2PassQuery;
                    m_2v2PassQuery = null;
                    PassToAlly(card);
                    return true;
                }
                if (Input.anyKeyDown)
                {
                    m_2v2PassQuery = null;
                }
            }
            if (AccessibleKey.BATTLEGROUNDS_DUOS_SWITCH_TO_TEAMMATES_BOARD.IsPressed() || (!HearthstoneAccess.Platform.OS.IsWindows && AccessibleKey.BATTLEGROUNDS_DUOS_SWITCH_TO_TEAMMATES_BOARD_MAC.IsPressed()) || NativeKeys.ControlTabPressed)
            {
                Press2v2Portal();
                return true;
            }
            if (m_2v2OnAllysBoard && (AccessibleKey.END_TURN.IsPressed() || AccessibleKey.FORCE_END_TURN.IsPressed()))
            {
                AccessibilityMgr.Output(this, OnAllysBoardText());
                return true;
            }
            // Space on a card in your hand (or a minion of yours): pass it, as Battlegrounds Duos' Space does. On a hero,
            // Space still shows the emotes (HandleEmotes).
            if (AccessibleKey.SPACE.IsPressed() && IsFreeFor2v2Input() && !GameMgr.Get().IsSpectator())
            {
                var entity = m_cardBeingRead?.GetCard()?.GetEntity();
                if (entity != null && entity.IsControlledByFriendlySidePlayer()
                    && (entity.GetZone() == TAG_ZONE.HAND || (entity.GetZone() == TAG_ZONE.PLAY && entity.IsMinion())))
                {
                    if (m_2v2OnAllysBoard)
                    {
                        AccessibilityMgr.Output(this, OnAllysBoardText());
                    }
                    else
                    {
                        AskToPassToAlly(entity);
                    }
                    return true;
                }
            }
            return false;
        }

        // The moments a click on the portal would work: not with a card held or a target being chosen, nor during a
        // choice (the game's press puts a choice away)
        private bool IsFreeFor2v2Input()
        {
            return m_curState == AccessibleGameState.MAIN_OPTION_MODE || m_curState == AccessibleGameState.OPPONENT_TURN
                || m_curState == AccessibleGameState.WAITING || m_curState == AccessibleGameState.UNKNOWN;
        }

        // Hearthstone Duos (player, 9 December 2026: "Pass cards"): in the game you drag a card from your hand to the
        // portal ("You must wait until the end of your next turn to pass again", the brawl's rules). The portal is a game
        // entity (THO_005, THO_PORTAL_ID on your player, Player.GetPassingPortal) with an option of its own whose targets
        // are the cards you can pass now, so the game's IsValidPotentialOptionTarget(portal, card) says whether a card can
        // go. Space asks "Pass Fireball?" (the Battlegrounds Duos question); Enter or Space passes it.
        private void AskToPassToAlly(Entity entity)
        {
            var state = GameState.Get();
            var portal = state.GetFriendlySidePlayer()?.GetPassingPortal();
            if (portal == null || !state.IsValidPotentialOptionTarget(portal, entity))
            {
                AccessibilityUtils.LogDebug($"2v2: can't pass {entity}: portal found={portal != null}, cooldown={portal?.GetTag(GAME_TAG.LOCATION_ACTION_COOLDOWN)}, main option mode={state.IsInMainOptionMode()}");
                AccessibilityMgr.Output(this, CantPassText(entity, portal));
                return;
            }
            m_2v2PassQuery = entity;
            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_DUOS_GAMEPLAY_QUERY_PASS_CARD, AccessibleSpeechUtils.GetEntityName(entity)));
        }

        // As the game's drop on the portal (InputManager.DropHeldPassable): the portal's option, then the card as its
        // target. Only once the portal's option is chosen does the card go: on its own, the card's response would play it.
        private void PassToAlly(Entity entity)
        {
            var state = GameState.Get();
            var input = InputManager.Get();
            var portal = state.GetFriendlySidePlayer()?.GetPassingPortal();
            if (input == null || portal == null || !state.IsValidPotentialOptionTarget(portal, entity))
            {
                AccessibilityMgr.Output(this, CantPassText(entity, portal)); // things changed since the question
                return;
            }
            var name = AccessibleSpeechUtils.GetEntityName(entity);
            bool chosen = input.DoNetworkResponse(portal);
            var mode = state.GetResponseMode();
            if (!chosen || (mode != GameState.ResponseMode.OPTION_TARGET && mode != GameState.ResponseMode.OPTION_REVERSE_TARGET))
            {
                AccessibilityUtils.LogDebug($"2v2: the portal's option wasn't chosen (chosen={chosen}, mode={mode})");
                if (chosen)
                {
                    MenuGameExtensions.Call(input, "CancelOption", false);
                }
                AccessibilityMgr.Output(this, CantPassText(entity, portal));
                return;
            }
            if (!input.DoNetworkResponse(entity))
            {
                AccessibilityUtils.LogDebug($"2v2: the portal didn't take {name} as its target");
                MenuGameExtensions.Call(input, "CancelOption", false);
                AccessibilityMgr.Output(this, CantPassText(entity, portal));
                return;
            }
            AccessibilityUtils.LogDebug($"2v2: passed {name}");
            StopReadingCard();
            AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_PASSED_CARD", "You passed {0} to your ally.", name));
        }

        // Why a card can't be passed: the portal's cooldown in the game's words ("Still on cooldown for 1 more turn",
        // what the game shows when a card is dropped on it then), or not now (an unpassable card, not your turn)
        private static string CantPassText(Entity entity, Entity portal)
        {
            int cooldown = portal != null ? portal.GetTag(GAME_TAG.LOCATION_ACTION_COOLDOWN) : 0;
            if (cooldown > 0)
            {
                return GameStrings.Format("GAMEPLAY_PlayErrors_REQ_NOT_IN_COOLDOWN", cooldown);
            }
            return Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_CANT_PASS", "You can't pass {0} now.", AccessibleSpeechUtils.GetEntityName(entity));
        }

        private void Press2v2Portal()
        {
            var state = GameState.Get();
            var viewer = HSDuosViewer.Get();
            var portal = viewer != null ? viewer.DuosPortal : null;
            AccessibilityUtils.LogDebug($"2v2: switch boards key pressed, {Portal2v2State()}");
            // As a click on the portal (IsFreeFor2v2Input), and not during the mulligan. From your ally's board, always:
            // you can't be held there.
            bool canPress = m_2v2OnAllysBoard || (IsFreeFor2v2Input() && !state.IsInTargetMode() && !state.IsMulliganManagerActive());
            if (GameMgr.Get().IsSpectator())
            {
                // A spectator sees the board the player they watch is looking at; the game only takes a switch from the
                // players (12 December 2026, player's log: five presses all said "Couldn't switch boards right now")
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_SPECTATOR_SWITCH", "You're spectating: the board follows the player you're watching"));
                return;
            }
            if (portal == null || !canPress)
            {
                AccessibilityMgr.Output(this, CantSwitchBoardsText());
                return;
            }
            bool wasObservingAlly = viewer.IsObservingTeammate();
            portal.PortalPushed();
            if (wasObservingAlly && viewer.IsObservingTeammate())
            {
                // The portal stayed unclickable on the ally's board (11 December 2026, first turn of a 2v2 brawl: the
                // board swap's animation stalled, four presses did nothing, then the game disconnected). Going home is
                // always allowed: ask for your own board the way the portal's click does (HSDuosViewer.OnPortalClicked)
                AccessibilityUtils.LogDebug($"2v2: the portal took no press on the ally's board; asking for your own board directly, {Portal2v2State()}");
                viewer.OnPortalClicked();
            }
            if (viewer.IsObservingTeammate() == wasObservingAlly)
            {
                // The portal took no press (the game makes it unclickable at times)
                AccessibilityUtils.LogDebug($"2v2: the portal took no press, {Portal2v2State()}");
                AccessibilityMgr.Output(this, CantSwitchBoardsText());
                return;
            }
            // The server's swap can wait behind what's being shown: Track2v2Board says it once it comes
            m_2v2SwitchCheckAt = Time.realtimeSinceStartup + 10f;
        }

        // Says which board you're on once the game has swapped (not at the key press: until the swap, every key still
        // reads the board you were on). Your ally's board is read as the game shows it: from your ally's seat, so "you"
        // there is your ally. Run every frame.
        private void Track2v2Board()
        {
            var state = GameState.Get();
            if (state != null && Is2v2Game() && GameMgr.Get().IsSpectator())
            {
                TrackSpectated2v2Board(state);
                return;
            }
            if (state == null || !Is2v2Game() || state.GetFriendlySidePlayer() == null)
            {
                return; // not a 2v2 game, or the boards are being swapped
            }
            bool onAllysBoard = state.GetLocalSidePlayer() == null;
            if (onAllysBoard != m_2v2OnAllysBoard)
            {
                m_2v2OnAllysBoard = onAllysBoard;
                m_2v2SwitchCheckAt = -1f;
                AccessibilityUtils.LogDebug($"2v2: the game now shows {(onAllysBoard ? "the ally's" : "your own")} board");
                StopReadingCard(); // the card being read was on the other board
                AccessibilityMgr.Output(this, onAllysBoard
                    ? Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_ALLYS_BOARD", "Ally's board")
                    : LocalizationUtils.Get(LocalizationKey.BATTLEGROUNDS_DUOS_GAMEPLAY_SWITCH_TO_PLAYERS_BOARD));
                return;
            }
            if (m_2v2SwitchCheckAt > 0f && Time.realtimeSinceStartup > m_2v2SwitchCheckAt)
            {
                m_2v2SwitchCheckAt = -1f;
                AccessibilityUtils.LogDebug($"2v2: no swap 10 seconds after the portal press, {Portal2v2State()}");
                AccessibilityMgr.Output(this, CantSwitchBoardsText());
            }
        }

        // Spectating a 2v2 game (12 December 2026, player's log): the board shown follows the player being watched, who
        // switches between their own board and their ally's. Each switch is said by whose board it is now; the board
        // itself is read fresh (AccessiblePowerTaskListDescriber.Follow2v2BoardSwap), not compared with the other one.
        private void TrackSpectated2v2Board(GameState state)
        {
            var game = state.GetGameEntity();
            var player = state.GetFriendlySidePlayer();
            if (game == null || player == null || game == m_2v2SpectatedGame)
            {
                return;
            }
            bool first = m_2v2SpectatedGame == null;
            m_2v2SpectatedGame = game;
            if (first)
            {
                return;
            }
            string name = player.GetName();
            if (string.IsNullOrEmpty(name))
            {
                name = player.GetHero() != null ? AccessibleSpeechUtils.GetEntityName(player.GetHero()) : null;
            }
            AccessibilityUtils.LogDebug("2v2 spectating: the board shown changed");
            StopReadingCard();
            if (!string.IsNullOrEmpty(name))
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_SPECTATED_BOARD", "{0}'s board", name));
            }
        }

        private static string OnAllysBoardText() =>
            Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_2V2_ON_ALLYS_BOARD", "You're on your ally's board. Press {0} to go back to yours.", AccessibleKey.BATTLEGROUNDS_DUOS_SWITCH_TO_TEAMMATES_BOARD.ToString());

        private static string CantSwitchBoardsText() =>
            Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_CANT_SWITCH_BOARDS", "Couldn't switch boards right now");

        // For the log: what could keep a press of the portal from switching boards
        private static string Portal2v2State()
        {
            try
            {
                var viewer = HSDuosViewer.Get();
                if (viewer == null)
                {
                    return "no 2v2 viewer";
                }
                var portal = viewer.DuosPortal;
                var clickable = portal != null ? portal.GetType().GetField("m_clickable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(portal) : null;
                var state = GameState.Get();
                return $"portal found={portal != null}, clickable={clickable}, observing ally={viewer.IsObservingTeammate()}, "
                    + $"ally's game shown={state?.GetFriendlySidePlayer() != null && state.GetLocalSidePlayer() == null}, "
                    + $"target mode={state?.IsInTargetMode()}, mulligan={state?.IsMulliganManagerActive()}";
            }
            catch (Exception e)
            {
                return "state unknown: " + e.Message;
            }
        }

        protected void HandleSubOptionMode()
        {
            HandleChoiceMode();
        }

        protected bool HandleChoiceMode()
        {
            if (IsTargetChoice() || m_accessibleChoiceCards == null || !m_accessibleChoiceCards.IsReading())
            {
                return false; // yield
            }
            try
            {
                m_cardBeingRead = m_accessibleChoiceCards.GetItemBeingRead();
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }

            if (HandleChoiceConfirmation())
            {
                return true;
            }

            if (GameMgr.Get().IsSpectator())
            {
                // Watching: the cards can be read, but only the player you're watching chooses
                if (AccessibleKey.CONFIRM.IsPressed())
                {
                    AccessibilityMgr.Output(this, HearthstoneAccess.Core.Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_SPECTATOR_CANT_CHOOSE", "Only the player you're watching can choose"));
                }
                else
                {
                    m_accessibleChoiceCards.HandleAccessibleInput();
                }
                return true;
            }

            if (AccessibleKey.CONFIRM.IsPressed())
            {
                AccessibleInputMgr.MoveMouseTo(m_cardBeingRead.GetCard());
                AccessibleInputMgr.ClickLeftMouseButton();
            }
            else if (AccessibleKey.REROLL_QUEST.IsPressed())
            {
                ClassicGame.RerollTryGet()?.Field<NormalButton>("m_rerollButton")?.TriggerRelease();
            }
            else if (AccessibleKey.READ_NEXT_VALID_ITEM.IsPressed() && m_curState == AccessibleGameState.CHOICE_MODE)
            {
                ChoiceCardMgr.Get().GetToggleButton().TriggerRelease();
            }
            else
            {
                m_accessibleChoiceCards.HandleAccessibleInput();
            }
            return true;
        }

        private bool HandleChoiceConfirmation()
        {
            if (!m_waitingForChoiceConfirmation)
            {
                return false;
            }
            if (AccessibleKey.CONFIRM.IsPressed())
            {
                ChoiceCardMgr.Get().GetConfirmButton().TriggerRelease();
            }
            else if (AccessibleKey.BACK.IsPressed())
            {
                m_waitingForChoiceConfirmation = false;
                m_accessibleChoiceCards.StartReading();
            }
            return true;
        }

        // Spectating, and the watched player's choice cards (Discover, Dredge, Choose One) are on screen and were read
        protected bool IsSpectatorWatchingChoice()
        {
            try
            {
                var mgr = ChoiceCardMgr.Get();
                return m_accessibleChoiceCards != null && GameMgr.Get() != null && GameMgr.Get().IsSpectator()
                    && mgr != null && mgr.IsFriendlyShown();
            }
            catch (Exception)
            {
                return false;
            }
        }

        protected bool IsTargetChoice()
        {
            return GameState.Get().GetFriendlyEntityChoices()?.ChoiceType == CHOICE_TYPE.TARGET;
        }

        public void OnChoicesHidden()
        {
            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_CHOICES_HIDDEN));
            StopReadingCard();
            m_waitingForChoiceConfirmation = false;
        }

        public void OnWaitingForChoiceConfirmation()
        {
            m_waitingForChoiceConfirmation = true;
            AccessibilityMgr.Output(this, LocalizedText.GLOBAL_PRESS_ENTER_TO_CONFIRM_OR_BACKSPACE_TO_CANCEL);
        }

        protected void HandleRewindMode()
        {
            if (m_prevState != AccessibleGameState.RewindMode)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_QUERY_REWIND));
            }

            if (AccessibleKey.REWIND.IsPressed())
            {
                RewindUIManager.Get().Field<UIBButton>("m_rewindButton").TriggerRelease();
            }
            else if (AccessibleKey.REWIND_KEEP.IsPressed())
            {
                RewindUIManager.Get().Field<UIBButton>("m_keepButton").TriggerRelease();
            }
        }

        protected void HandleTargetMode()
        {
            //if (m_prevState != AccessibleGameState.TARGET_MODE) // Was broken due to play
            if (m_forceAnnounceChooseTarget || (m_prevResponseMode != m_curResponseMode && m_curResponseMode != GameState.ResponseMode.CHOICE))
            {
                m_forceAnnounceChooseTarget = false;
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_CHOOSE_TARGET));

                if (m_cardBeingRead != null && m_cardBeingRead.GetCard().GetAccessibleZone() == ZoneAdapter.Of(GameState.Get().GetFriendlySidePlayer().GetHandZone()))
                {
                    StopReadingCard(false);
                }
            }

            HandleZoneInput();
                            HandleCardReadingInput();
            HandleValidOptionsSelectionInput();
            HandleZoneSelection(!GameState.Get().CanTargetCardsInHand());
            HandleConfirmOrCancel(true);
        }

        public void ForceAnnounceChooseTarget()
        {
            m_forceAnnounceChooseTarget = true;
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

            if (!GameState.Get().IsInMainOptionMode())
            {
                m_confirmingEndTurn = false;
                m_confirmingEndTurnCancel = false;
            }

            // TODO: Debug this properly as I think this is the flow causing the tab right after choose one issues
            ResetChoiceCardsIfNecessary();

            if (m_heldCard == null)
            {
                m_performingDeckAction = false;
            }
            else if (m_performingDeckActionWaitingForHold && CanPerformDeckAction(m_heldCard))
            {
                // Additional check via CanPerformDeckAction to prevent potential race conditions around turns ending in-between trades/selections
                m_performingDeckActionWaitingForHold = false;
                m_performingDeckAction = true;
            }
            else if (m_curResponseMode == GameState.ResponseMode.OPTION_REVERSE_TARGET)
            {
                m_reverseTargetWaitingForDrag = true;
            }

            m_prevState = m_curState;
            m_prevResponseMode = m_curResponseMode;
            m_curResponseMode = GameState.Get().GetResponseMode();

            // Proper states
            // Rewrite fix (5 December 2026, player report: "spectators can't see dredge and discover options"): a
            // spectator never has the game's choice mode (it belongs to the player choosing), so the Discover or Dredge
            // cards the game shows them were set up but the keys went to the hand and board. While the watched player's
            // choice is on screen, a spectator reads it like a choice of their own, without choosing.
            if (IsSpectatorWatchingChoice())
            {
                m_curState = AccessibleGameState.CHOICE_MODE;
            }
            else if (!m_playerTurn)
            {
                m_curState = AccessibleGameState.OPPONENT_TURN;
                m_sendingAllMinionsToFace = false;
                m_sendingMinionToFace = false;
            }
            else if (m_sendingAllMinionsToFace)
            {
                m_curState = AccessibleGameState.ALL_MINIONS_TO_FACE;
            }
            else if (m_sendingMinionToFace)
            {
                m_curState = AccessibleGameState.MINION_TO_FACE;
            }
            else if (m_performingDeckAction)
            {
                m_curState = AccessibleGameState.PERFORMING_DECK_ACTION;
            }
            else if (m_reverseTargetWaitingForDrag)
            {
                m_curState = AccessibleGameState.REVERSE_TARGET_DRAGGING_CARD;
                m_reverseTargetWaitingForDrag = false;
            }
            else if (m_confirmingEndTurn)
            {
                m_curState = AccessibleGameState.CONFIRMING_END_TURN;
            }
            else if (AccessibleHistoryMgr.Get().IsReadingHistory())
            {
                m_curState = AccessibleGameState.BROWSING_HISTORY;
            }
            else if (m_heldCard != null)
            {
                if (m_heldCard.GetEntity().IsMinion())
                {
                    m_curState = AccessibleGameState.SUMMONING_MINION;
                }
                else if (m_heldCard.GetEntity().IsLocation())
                {
                    m_curState = AccessibleGameState.POSITIONING_LOCATION;
                }
                else if (GameState.Get().IsInMainOptionMode())
                {
                    m_curState = AccessibleGameState.PLAYING_CARD;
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
                if (RewindUIManager.IsShowingRewindUI)
                {
                    m_curState = AccessibleGameState.RewindMode;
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
            else if (GameState.Get().IsInTargetMode() || m_curResponseMode==GameState.ResponseMode.OPTION_TARGET || m_curResponseMode == GameState.ResponseMode.OPTION_REVERSE_TARGET)
            {
                m_curState = AccessibleGameState.TARGET_MODE;
            }
            else
            {
                // Normally happens in between turns (i.e. after button press but before response) due to network time
                m_curState = AccessibleGameState.UNKNOWN;
            }

        }

        protected void ResetChoiceCardsIfNecessary()
        {
            if (m_prevState != m_curState && (m_prevState == AccessibleGameState.CHOICE_MODE || m_prevState == AccessibleGameState.SUB_OPTION_MODE))
            {
                if (!ChoiceCardMgr.Get()?.IsFriendlyShown() ?? false)
                {
                    // Potential race condition when multiple choices happen in a game
                    m_accessibleChoiceCards = null;
                    m_waitingForChoiceConfirmation = false;
                }
            }
        }

        protected void UpdateCardBeingReadState()
        {
            if (m_cardBeingRead == null || m_curZone == null)
            {
                return;
            }

            if (m_cardBeingRead.GetCard().GetAccessibleZone() != m_curZone)
            {
                StopReadingCard();
            }
        }

        protected void StopReadingCard(bool hideMouse = true)
        {
            m_cardBeingRead = null;
            m_curZone = null;

            if (hideMouse)
            {
                HideMouse();
            }
        }

        protected void HandleZoneSelection(bool minionsAndHeroesOnly = false)
        {
            if (HandleMercenariesZoneKeys(minionsAndHeroesOnly))
            {
                return;
            }
            if (AccessibleKey.SEE_PLAYER_HAND.IsPressed() && !minionsAndHeroesOnly)
            {
                SeePlayerHand();
            }
            else if (IsSeePlayerSecretsPressed() && !minionsAndHeroesOnly)
            {
                SeePlayerSecrets();
            }
            else if (IsSeeOpponentSecretsPressed() && !minionsAndHeroesOnly)
            {
                SeeOpponentSecrets();
            }
            else if (AccessibleKey.SEE_PLAYER_MINIONS.IsPressed())
            {
                SeePlayerMinions();
            }
            else if (AccessibleKey.SEE_OPPONENT_MINIONS.IsPressed())
            {
                SeeOpponentMinions();
            }
            else if (IsSeeOpponentHeroPressed())
            {
                SeeOpponentHero();
            }
            else if (AccessibleKey.SEE_PLAYER_HERO.IsPressed())
            {
                SeePlayerHero();
            }
            else if (IsSeePlayerHeroPowerPressed())
            {
                SeePlayerHeroPower();
            }
            else if (IsSeeOpponentHeroPowerPressed())
            {
                SeeOpponentHeroPower();
            }
            else if (AccessibleKey.SEE_PLAYER_WEAPON.IsPressed())
            {
                SeePlayerWeapon();
            }
            else if (AccessibleKey.SEE_OPPONENT_WEAPON.IsPressed())
            {
                SeeOpponentWeapon();
            }
        }

        private bool IsSeePlayerSecretsPressed()
        {
            return AccessibleKey.SEE_PLAYER_SECRETS.IsPressed();
        }

        private bool IsSeeOpponentSecretsPressed()
        {
            return AccessibleKey.SEE_OPPONENT_SECRETS.IsPressed();
        }

        protected virtual bool IsSeeOpponentHeroPressed()
        {
            return AccessibleKey.SEE_OPPONENT_HERO.IsPressed();
        }

        protected virtual bool IsSeePlayerHeroPowerPressed()
        {
            return AccessibleKey.SEE_PLAYER_HERO_POWER.IsPressed();
        }

        protected virtual bool IsSeeOpponentHeroPowerPressed()
        {
            return AccessibleKey.SEE_OPPONENT_HERO_POWER.IsPressed();
        }

        private void HandleHistoryInput()
        {
            AccessibleHistoryMgr.Get().HandleAccessibleInput();
        }

        internal virtual void HandleCheckStatusKeys()
        {
            if (!AccessibleGameplayUtils.IsPlayingBattlegrounds())
            {
            HandleReadAnomaliesKey();
            }
            if (HandleMercenariesStatusKeys())
            {
                return;
            }

            if (AccessibleKey.SEE_PLAYER_MANA.IsPressed() && !m_disableManaCounters)
            {
                ReadPlayerResources();
            }
            else if (AccessibleKey.SEE_OPPONENT_MANA.IsPressed() && !m_disableManaCounters)
            {
                ReadOpponentResources();
            }
            else if (AccessibleKey.SEE_PLAYER_DECK.IsPressed())
            {
                ReadPlayerDeck();
            }
            else if (AccessibleKey.SEE_OPPONENT_DECK.IsPressed())
            {
                ReadOpponentDeck();
            }
            else if (AccessibleKey.SEE_OPPONENT_HAND.IsPressed())
            {
                ReadOpponentHand();
            }
            else if (AccessibleGameplayUtils.IsAwayFromOwnBoardIn2v2())
            {
                // 2v2: an add-on keeps to your own game (your ally's game would mix into what it remembers)
                if (m_2v2OnAllysBoard && MacAddOns.Count > 0 && AccessibleKey.ADDON_KEY.IsPressed())
                {
                    AccessibilityMgr.Output(this, OnAllysBoardText());
                }
            }
            else
            {
                MacAddOns.Any("HandleGameplayKey", a => a.HandleGameplayKey());
            }
        }

        protected void HandleReadAnomaliesKey()
        {
            if (AccessibleKey.READ_ANOMALIES.IsPressed())
            {
                ReadAnomalies();
            }
        }

        protected void HandleCardReadingInput()
        {
            if (m_cardBeingRead == null)
            {
                return;
            }

            if (AccessibleKey.READ_ORIGINAL_CARD_STATS.IsPressed() && m_cardBeingRead.GetCard().GetEntity().IsMinion())
            {
                ReadBigCard();
            }
            else
            {
                m_cardBeingRead.HandleAccessibleInput();
            }
        }

        private void ReadBigCard()
        {
            ReadBigCardStats();

            var bigCard = BigCard.Get();
            if (bigCard != null && bigCard.GetCard() != null && bigCard.isActiveAndEnabled && bigCard.Field<EnchantmentBanner>("m_enchantmentBanner").isActiveAndEnabled)
            {
                // Banner (e.g. turns until this revives: 2 on BoH valeera 5)
                var bannerText = bigCard.Field<EnchantmentBanner>("m_enchantmentBanner")?.m_EnchantmentBannerText;

                if (bannerText?.gameObject.activeInHierarchy ?? false)
                {
                    AccessibilityMgr.Output(this, bannerText.Text);
                }
            }
            ReadCardEnchantments();
        }

        private void ReadCardEnchantments()
        {
            Dictionary<Tuple<string, string>, uint> enchantmentCounts = new Dictionary<Tuple<string, string>, uint>();
            List<Tuple<string, string>> enchantmentInfos = new List<Tuple<string, string>>();
            var enchantments = m_cardBeingRead.GetCard().GetEntity().GetDisplayedEnchantments();
            foreach (var enchantment in enchantments)
            {
                var enchantmentInfo = new Tuple<string, string>(enchantment.GetName(), enchantment.GetCardTextInHand());
                if (!enchantmentInfos.Contains(enchantmentInfo))
                {
                    enchantmentInfos.Add(enchantmentInfo);
                }
                uint count = 0;
                enchantmentCounts.TryGetValue(enchantmentInfo, out count);
                enchantmentCounts[enchantmentInfo] = (uint)Mathf.Max(enchantment.GetTag(GAME_TAG.SPAWN_TIME_COUNT), 1) + count;
            }

            foreach (var enchantmentInfo in enchantmentInfos)
            {
                AccessibilityMgr.Output(this, LocalizedText.GLOBAL_ENCHANTMENT);
                var enchantmentCount = enchantmentCounts[enchantmentInfo];
                var header = enchantmentCount > 1 ? GameStrings.Format("GAMEPLAY_ENCHANTMENT_MULTIPLIER_HEADER", enchantmentCount, enchantmentInfo.Item1) : enchantmentInfo.Item1;
                AccessibilityMgr.Output(this,  header);
                AccessibilityMgr.Output(this, enchantmentInfo.Item2);
            }
        }

        private void ReadBigCardStats()
        {
            var entity = m_cardBeingRead.GetCard().GetEntity();

            if (AccessibleCardUtils.HasHiddenStats(entity))
            {
                // e.g. BoH Valeera 06
                return;
            }

            var atk = entity.GetEntityDef().GetATK();
            var hp = entity.GetEntityDef().GetHealth();

            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.READ_CARD_ATK_HEALTH, atk, hp));
        }

        protected void SeeOpponentMinions()
        {
            var opponentMinions = GetOpponentMinions();

            if (opponentMinions.GetCardCount() == 0)
            {
                ReadOpponentMinionsEmpty();
            }
            else
            {
                SeeZone(opponentMinions);
            }
        }

        protected virtual IZone GetOpponentMinions()
        {
            return ZoneAdapter.Of(GameState.Get().GetOpposingSidePlayer().GetBattlefieldZone());
        }

        protected virtual void ReadOpponentMinionsEmpty()
        {
            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEE_ZONE_OPPONENT_MINIONS_EMPTY));
        }

        protected void SeePlayerMinions()
        {
            var playerMinions = GetPlayerMinions();

            if (playerMinions.GetCardCount() == 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEE_ZONE_PLAYER_MINIONS_EMPTY));
            }
            else
            {
                SeeZone(playerMinions);
            }
        }

        protected virtual IZone GetPlayerMinions()
        {
            return ZoneAdapter.Of(GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone());
        }

        protected void SeePlayerSecrets()
        {
            var playerSecrets = GetPlayerSecrets();

            if (playerSecrets.GetCardCount() == 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEE_ZONE_PLAYER_SECRETS_EMPTY));
            }
            else
            {
                SeeZone(playerSecrets);
            }
        }

        protected virtual  IZone GetPlayerSecrets()
        {
            return ZoneAdapter.Of(GameState.Get().GetFriendlySidePlayer().GetSecretZone());
        }

        protected void SeeOpponentSecrets()
        {
            var opponentSecrets = GetOpponentSecrets();

            if (opponentSecrets.GetCardCount() == 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEE_ZONE_OPPONENT_SECRETS_EMPTY));
            }
            else
            {
                SeeZone(opponentSecrets);
            }
        }

        protected virtual IZone GetOpponentSecrets()
        {
            return ZoneAdapter.Of(GameState.Get().GetOpposingSidePlayer().GetSecretZone());
        }

        protected void SeeOpponentHero()
        {
            var heroCard = GetOpponentHero();
            if (heroCard == null)
            {
                AccessibilityMgr.Output(this, MercenariesAccessibilityUtils.IsPlayingMercenaries() ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_HEROES", "No heroes in Mercenaries. Your mercenaries are on {0}, the enemy's on {1}.", AccessibleKey.SEE_PLAYER_MINIONS, AccessibleKey.SEE_OPPONENT_MINIONS) : LocalizedText.MENU_NO_ITEMS);
                return;
            }
            FocusOnCard(heroCard, false);
        }

        protected void SeePlayerHero()
        {
            var heroCard = GetPlayerHero();
            if (heroCard == null)
            {
                AccessibilityMgr.Output(this, MercenariesAccessibilityUtils.IsPlayingMercenaries() ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_HEROES", "No heroes in Mercenaries. Your mercenaries are on {0}, the enemy's on {1}.", AccessibleKey.SEE_PLAYER_MINIONS, AccessibleKey.SEE_OPPONENT_MINIONS) : LocalizedText.MENU_NO_ITEMS);
                return;
            }
            FocusOnCard(heroCard, false);
        }

        protected virtual Card GetPlayerHero()
        {
            return GameState.Get().GetFriendlySidePlayer().GetHeroCard();
        }

        protected virtual Card GetOpponentHero()
        {
            return GameState.Get().GetOpposingSidePlayer().GetHeroCard();
        }

        protected void SeePlayerHeroPower()
        {
            if (TrySeeMercenariesAbilities())
            {
                return;
            }
            var heroPowers = GetPlayerHeroPowers();
            if (heroPowers.GetCardCount() != 0)
            {
                SeeZone(heroPowers);
            }
            else
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEE_ZONE_PLAYER_HERO_POWER_EMPTY));
            }
        }

        protected virtual IZone GetPlayerHeroPowers()
        {
            return GameState.Get().GetFriendlySidePlayer().GetHeroPowers();
        }

        protected void SeeOpponentHeroPower()
        {
            var heroPowers = GameState.Get().GetOpposingSidePlayer().GetHeroPowers();
            if (heroPowers.GetCardCount() != 0)
            {
                SeeZone(heroPowers);
            }
            else
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEE_ZONE_OPPONENT_HERO_POWER_EMPTY));
            }
        }

        protected virtual void SeePlayerWeapon()
        {
            var weapon = GameState.Get().GetFriendlySidePlayer().GetWeaponCard();
            if (weapon != null)
            {
                FocusOnCard(weapon, false);
            }
            else
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEE_ZONE_PLAYER_WEAPON_EMPTY));
            }
        }

        protected virtual void SeeOpponentWeapon()
        {
            var weapon = GameState.Get().GetOpposingSidePlayer().GetWeaponCard();
            if (weapon != null)
            {
                FocusOnCard(weapon, false);
            }
            else
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEE_ZONE_OPPONENT_WEAPON_EMPTY));
            }
        }

        private void ClickCard(bool performingDeckAction = false)
        {
            if (m_cardBeingRead == null)
            {
                return;
            }

            if (performingDeckAction)
            {
                m_performingDeckActionWaitingForHold = true;
            }

            if (MercenariesAccessibilityUtils.IsPlayingMercenaries() && InputManager.Get().AccessibleClickMercenariesCard(m_cardBeingRead.GetCard()))
            {
                OnMercenariesCardClicked(m_cardBeingRead.GetCard());
                return;
            }

            // Clicks on cards go straight to the game (AccessibleInputMgr); only the simulated mouse needed the card
            // to be under it first ("Try again")
            AccessibleInputMgr.SetTargetCard(m_cardBeingRead.GetCard());
            if(!AccessibleInputMgr.CanClickDirectly(m_cardBeingRead.GetCard()) && m_cardBeingRead.GetCard()!=InputManager.Get().GetMousedOverCard()) {
                AccessibilityMgr.Output(null,LocalizationUtils.Get(LocalizationKey.GAMEPLAY_TRY_AGAIN));
                InputManager.Get().SetMousedOverCard(m_cardBeingRead.GetCard());
            }

            AccessibleInputMgr.ClickLeftMouseButton();
        }

        internal virtual void ReadPlayerResources()
        {
            var player = GameState.Get().GetFriendlySidePlayer();
            int availableMana = player.GetNumAvailableResources();
            int totalMana = player.GetTag(GAME_TAG.RESOURCES);

            if (availableMana != totalMana)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_READ_PLAYER_MANA_CURRENT_AND_TOTAL, availableMana, totalMana));
            }
            else
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_READ_PLAYER_MANA, availableMana));
            }

            // Overloaded crystals this turn
            var overloadedMana = player.GetTag(GAME_TAG.OVERLOAD_OWED);
            if (overloadedMana > 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_READ_PLAYER_OVERLOADED_MANA, overloadedMana));
            }

            // Locked crystals due to overload last turn
            var lockedMana = player.GetTag(GAME_TAG.OVERLOAD_LOCKED);
            if (lockedMana > 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_READ_PLAYER_LOCKED_MANA, lockedMana));
            }
            // Death knight corpses
            if (ClassicGame.ShouldShowCorpseCounter(player) && !m_disableCorpseCounters)
            {
                var corpses = player.GetNumAvailableCorpses();
                if (corpses == 0)
                {
                    AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_READ_CORPSES_EMPTY));
                }
                else
                {
                    AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_READ_CORPSES, corpses));
                }
            }

            ReadStarshipLaunchCostIfNecessary(player);
        }

        internal virtual void ReadOpponentResources()
        {
            var opponent = GameState.Get().GetOpposingSidePlayer();

            int availableMana = opponent.GetNumAvailableResources();
            int totalMana = opponent.GetTag(GAME_TAG.RESOURCES);
            if (availableMana != totalMana)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_READ_OPPONENT_MANA_CURRENT_AND_TOTAL, availableMana, totalMana));
            }
            else
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_READ_OPPONENT_MANA, availableMana));
            }


            // Overloaded crystals this turn
            var overloadedMana = opponent.GetTag(GAME_TAG.OVERLOAD_OWED);
            if (overloadedMana > 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_READ_OPPONENT_OVERLOADED_MANA, overloadedMana));
            }
            // Death knight corpses
            if (ClassicGame.ShouldShowCorpseCounter(opponent) && !m_disableCorpseCounters)
            {
                var corpses = opponent.GetNumAvailableCorpses();
                if (corpses == 0)
                {
                    AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_READ_CORPSES_EMPTY));
                }
                else
                {
                    AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_READ_CORPSES, corpses));
                }
            }

            ReadStarshipLaunchCostIfNecessary(opponent);
        }

        private void ReadStarshipLaunchCostIfNecessary(Player player)
        {
            foreach (var card in player.GetBattlefieldZone().GetCards())
            {
                if (card.GetEntity().IsLaunchpad())
                {
                    AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_READ_STARSHIP_LAUNCH_COST, GameUtils.StarshipLaunchCost(player)));
                    return;
                }
            }
        }

        internal void ReadAnomalies(bool addToHistory = false)
        {
            var anomalyIds = ClassicGame.GetAnomalies();
            if (anomalyIds.Count == 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_NO_ANOMELIES));
                return;
            }

            foreach (var anomalyId in anomalyIds.Select((entityId) => GameUtils.TranslateCardIdToDbId(GameState.Get().GetEntity(entityId).GetCardId())))
            {
                string text = AccessibleCardUtils.GetAnomalyText(anomalyId);
                AccessibilityMgr.Output(this, text);
                if (addToHistory)
                {
                    AccessibleHistoryMgr.Get().AddEntry(text);
                }
            }
        }

        // Rewrite addition: a subclass can narrow which cards of a zone are navigated (the Battlegrounds type filter).
        // Positions and counts are then within the shown cards.
        protected virtual bool IsZoneFiltered(IZone zone) => false;

        protected virtual bool IsCardShownInFilter(Card card) => true;

        // Rewrite addition: true when the Battlegrounds type filter hides this card in Bob's Tavern, so the
        // "appeared in Bob's Tavern" announcements leave it out too
        internal static bool IsHiddenByTavernFilter(Card card)
        {
            var zone = card?.GetAccessibleZone();
            return s_instance != null && zone != null && s_instance.IsZoneFiltered(zone) && !s_instance.IsCardShownInFilter(card);
        }

        protected virtual void ReadFilteredZoneEmpty() { }

        protected List<Card> GetShownCards(IZone zone)
        {
            var ret = new List<Card>();
            for (int i = 1; i <= zone.GetCardCount(); i++)
            {
                var card = zone.GetCardAtSlot(i);
                if (card != null && IsCardShownInFilter(card))
                {
                    ret.Add(card);
                }
            }
            return ret;
        }

        private void HandleFilteredZoneInput()
        {
            var shown = GetShownCards(m_curZone);
            if (shown.Count == 0)
            {
                if (AccessibleInputMgr.TryGetPressedNumKey().HasValue || AccessibleKey.READ_NEXT_ITEM.IsPressed() || AccessibleKey.READ_PREV_ITEM.IsPressed()
                    || AccessibleKey.READ_FIRST_ITEM.IsPressed() || AccessibleKey.READ_LAST_ITEM.IsPressed())
                {
                    ReadFilteredZoneEmpty();
                }
                return;
            }
            int cur = m_cardBeingRead != null ? shown.IndexOf(m_cardBeingRead.GetCard()) : -1;
            int? target = null;
            int? numKeyPressed = AccessibleInputMgr.TryGetPressedNumKey();
            if (numKeyPressed.HasValue)
            {
                target = numKeyPressed.Value - 1;
            }
            else if (AccessibleKey.READ_NEXT_ITEM.IsPressed())
            {
                target = cur + 1;
            }
            else if (AccessibleKey.READ_PREV_ITEM.IsPressed())
            {
                target = cur < 0 ? 0 : cur - 1;
            }
            else if (AccessibleKey.READ_FIRST_ITEM.IsPressed())
            {
                target = 0;
            }
            else if (AccessibleKey.READ_LAST_ITEM.IsPressed())
            {
                target = shown.Count - 1;
            }
            if (target.HasValue && target.Value >= 0 && target.Value < shown.Count)
            {
                FocusOnCard(shown[target.Value], false);
            }
        }

        protected void HandleZoneInput()
        {
            if (m_curZone == null)
            {
                return;
            }

            if (IsZoneFiltered(m_curZone))
            {
                HandleFilteredZoneInput();
                return;
            }

            int? numKeyPressed = AccessibleInputMgr.TryGetPressedNumKey();

            if (numKeyPressed.HasValue)
            {
                ReadCardInZone(numKeyPressed.Value);
            }
            else if (AccessibleKey.READ_NEXT_ITEM.IsPressed())
            {
                int curPos = GetCardBeingReadPosition();
                ReadCardInZone(curPos + 1);
            }
            else if (AccessibleKey.READ_PREV_ITEM.IsPressed())
            {
                int curPos = GetCardBeingReadPosition();
                ReadCardInZone(curPos - 1);
            }
            else if (AccessibleKey.READ_FIRST_ITEM.IsPressed())
            {
                ReadCardInZone(1);
            }
            else if (AccessibleKey.READ_LAST_ITEM.IsPressed())
            {
                ReadCardInZone(m_curZone.GetCardCount());
            }
        }

        protected void HandleValidOptionsSelectionInput()
        {
            if (AccessibleKey.READ_NEXT_VALID_ITEM.IsPressed())
            {
                FindNextValidCard();
            }
            else if (AccessibleKey.READ_PREV_VALID_ITEM.IsPressed())
            {
                FindNextValidCard(true);
            }
        }

        private void FindNextValidCard(bool reverseDirection = false)
        {
            List<Card> candidates = GetCandidateOptions();
            List<Card> validOptions = GetValidOptions(candidates);

            if (validOptions.Count == 0)
            {
                OnNoValidPlays();
                return;
            }
            else if (validOptions.Count == 1)
            {
                // The old interface read "no more valid options" instead of reading the focused card again when this happened
                // However, quite a few players found it confusing and often mistakenly ended their turn as "no more valid options" is quite similar to "no valid plays"
                FocusOnCard(validOptions[0], true);
            }

            if (GameState.Get().IsInTargetMode() && m_cardBeingRead?.GetCard() == GameState.Get().GetFriendlySidePlayer().GetHeroPowerCard())
            {
                m_cardBeingRead = null;
            }

            if (m_cardBeingRead == null)
            {
                if (reverseDirection)
                {
                    FocusOnCard(validOptions[validOptions.Count - 1], false);
                    return;
                }
                else
                {
                    FocusOnCard(validOptions[0], false);
                    return;
                }
            }

            int curCardIndex = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i] == m_cardBeingRead.GetCard())
                {
                    curCardIndex = i;
                }
            }

            int inc = reverseDirection ? -1 : 1;

            for (int toRead = candidates.Count - 1, i = curCardIndex + inc; toRead > 0; toRead--, i += inc)
            {
                if (i < 0)
                {
                    i = candidates.Count - 1;
                }
                else if (i >= candidates.Count)
                {
                    i = 0;
                }

                var card = candidates[i];

                if (IsValidOption(card))
                {
                    FocusOnCard(card, false);
                    return;
                }
            }
        }

        private List<Card> GetValidOptions(List<Card> candidates)
        {
            var ret = new List<Card>();

            foreach (var card in candidates)
            {
                if (IsValidOption(card))
                {
                    ret.Add(card);
                }
            }

            return ret;
        }

        private List<Card> GetCandidateOptions()
        {
            var cycleFriendlyEntitiesFirst = true;

            if (GameState.Get().IsInTargetMode())
            {
                var source = GameState.Get().GetSelectedNetworkOption();
                var sourceEntity = GameState.Get().GetEntity(source.Main.ID);

                if (CardEffectInterpreter.GetEffect(sourceEntity.GetCardId()) == CardEffectInterpreter.CardEffect.UNFRIENDLY)
                {
                    cycleFriendlyEntitiesFirst = false;
                }
            }

            var ret = new List<Card>();
            var player = GameState.Get().GetFriendlySidePlayer();
            var opponent = GameState.Get().GetOpposingSidePlayer();

            var playerWeapon = player.GetWeaponCard();
            var playerHero = player.GetHeroCard();
            var playerHeroPower = player.GetHeroPowerCard();
            var opponentWeapon = opponent.GetWeaponCard();
            var opponentHero = opponent.GetHeroCard();
            var opponentHeroPower = opponent.GetHeroPowerCard();

            var playerEntities = new List<Card>();
            var opponentEntities = new List<Card>();

            playerEntities.AddRange(player.GetHandZone().GetCards());
            if (playerWeapon != null) playerEntities.Add(playerWeapon);
            if (playerHero != null) playerEntities.Add(playerHero);
            if (playerHeroPower != null) playerEntities.Add(playerHeroPower);
            playerEntities.AddRange(player.GetBattlefieldZone().GetCards());

            opponentEntities.AddRange(opponent.GetBattlefieldZone().GetCards());
            if (opponentHero != null) opponentEntities.Add(opponentHero);
            if (opponentWeapon != null) opponentEntities.Add(opponentWeapon);
            if (opponentHeroPower != null) opponentEntities.Add(opponentHeroPower);

            AddMercenariesCandidates(playerEntities);

            if (cycleFriendlyEntitiesFirst)
            {
                ret.AddRange(playerEntities);
                ret.AddRange(opponentEntities);
            }
            else
            {
                ret.AddRange(opponentEntities);
                ret.AddRange(playerEntities);
            }


            return ret;
        }

        private bool IsValidOption(Card card)
        {
            if (card == null)
            {
                return false;
            }

            Entity entity = card.GetEntity();

            if (GameState.Get().IsInMainOptionMode())
            {
                if (IsMercenaryNeedingAbility(entity))
                {
                    return true;
                }
                return GameState.Get().IsValidOption(entity);
            }
            else if (GameState.Get().IsInSubOptionMode())
            {
                return GameState.Get().IsValidSubOption(entity);
            }
            else if (GameState.Get().IsInChoiceMode())
            {
                return GameState.Get().IsChoice(entity);
            }
            else if (GameState.Get().IsInTargetMode() || GameState.Get().IsInReverseTargetMode())
            {
                return GameState.Get().IsValidOptionTarget(entity, true);
            }

            return false;
        }

        private int GetCardBeingReadPosition()
        {
            for (int i = 1; i <= m_curZone.GetCardCount(); i++)
            {
                if (m_curZone.GetCardAtSlot(i) == m_cardBeingRead.GetCard())
                {
                    return i;
                }
            }

            return 0;
        }

        private void ReadCardInZone(int pos)
        {
            Card card = m_curZone.GetCardAtSlot(pos);

            if (card != null)
            {
                FocusOnCard(card, false);
            }
        }

        protected void FocusOnCard(Card card, bool forceZoneRead)
        {
            SetCardBeingRead(card, forceZoneRead);

            var speech = m_cardBeingRead.GetLine(0);

            var zonePos = card.GetAccessibleZone().FindCardPos(card); // card.GetAccessibleZonePosition() isn't trustworthy. Wasn't working for secrets
            var zoneCount = card.GetAccessibleZone().GetCardCount();
            if (IsZoneFiltered(card.GetAccessibleZone()))
            {
                var shown = GetShownCards(card.GetAccessibleZone());
                zonePos = shown.IndexOf(card) + 1;
                zoneCount = shown.Count;
            }

            if (ShouldReadCardAsList(card))
            {
                AccessibilityMgr.Output(this, AccessibleSpeech.MENU_OPTION(speech, zonePos, zoneCount));
            }
            else
            {
                AccessibilityMgr.Output(this, speech);
            }
            MoveMouseToCard(card);
            OnCardSelected(card, m_cardBeingRead);
        }

        protected bool ShouldReadCardAsList(Card card)
        {
            var player = GameState.Get().GetFriendlySidePlayer();
            var opponent = GameState.Get().GetOpposingSidePlayer();
            var zone = card.GetAccessibleZone();

            return zone == GetPlayerHand() ||
                zone == ZoneAdapter.Of(opponent.GetHandZone()) ||
                zone == GetPlayerMinions() ||
                zone == GetOpponentMinions() ||
                zone == GetPlayerSecrets() ||
                zone == GetOpponentSecrets() ||
                card.GetEntity().IsBattlegroundTrinket() ||
                IsMercenariesAbilityZone(zone) ||
                card.GetEntity().IsHeroPower() && zone.GetCardCount() > 1;
        }

        protected virtual void MoveMouseToCard(Card card)
        {
            MoveMouseToCardImpl(card);
            AccessibleInputMgr.SetTargetCard(card);
        }

        private void MoveMouseToCardImpl(Card card)
        {
            if (ZoneAdapter.TypeOf(card.GetAccessibleZone()) == typeof(ZoneHand) && card.GetActor() == null)
            {
                // Rewrite fix (24 November 2026): a card in hand with no actor yet (still being drawn, or just
                // replaced) has no mana gem to point at; build 54 logged a "FATAL ERROR" here and pointed nowhere
                AccessibleInputMgr.MoveMouseTo(card);
            }
            else if (ZoneAdapter.TypeOf(card.GetAccessibleZone()) == typeof(ZoneHand) && card.GetActor() != null && card.GetActor().m_manaObject == null)
            {
                // macOS port: Mercenaries bench cards have no mana gem to point at
                if (!card.IsMousedOver())
                {
                    AccessibleInputMgr.MoveMouseTo(card);
                }
            }
            else if (ZoneAdapter.TypeOf(card.GetAccessibleZone()) == typeof(ZoneHand))
            {
                if (!card.IsMousedOver())
                {
                    // Note: All of this code was added to trace a rare edge case some players have fallen into with cards such as shadowstep.
                    // I haven't been able to reproduce so far but I think the bug has something to do with a NPE somewhere in the actor/manaObject chain
                    // TODO: Clean all of this up once the bug is detected/fixed
                    try
                    {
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

        private void MoveMouseToZone(Zone zone)
        {
            Vector3 zoneCenter = zone.GetComponent<Collider>().bounds.center;
            AccessibleInputMgr.MoveMouseToWorldPosition(zoneCenter);
        }

        protected void MoveMouseToRightOfZone(Zone zone)
        {
            AccessibleInputMgr.MoveMouseToWorldPosition(EndOfZone(zone, right: true));
        }

        protected void MoveMouseToLeftOfZone(Zone zone)
        {
            AccessibleInputMgr.MoveMouseToWorldPosition(EndOfZone(zone, right: false));
        }

        // Rewrite fix (8 December 2026, a tester couldn't play minions until they changed the screen resolution): build 54
        // aimed "at the right" and "at the left" at the very edge of the zone, where the game's test for a drop on the
        // board passes or fails by rounding at the screen's resolution. Now halfway between the outermost minion (not
        // the one being placed or moved) and the edge (Core/DropAim)
        private Vector3 EndOfZone(Zone zone, bool right)
        {
            var bounds = zone.GetComponent<Collider>().bounds;
            m_endOfZoneCards.Clear();
            foreach (var card in zone.GetCards())
            {
                if (card != null && card != m_heldCard)
                {
                    m_endOfZoneCards.Add(card.transform.position.x);
                }
            }
            Vector3 pos = bounds.center;
            pos.x = HearthstoneAccess.Core.DropAim.EndX(bounds.center.x, right ? bounds.max.x : bounds.min.x, m_endOfZoneCards, right);
            return pos;
        }

        // Reused every frame while a card is placed at an end of the board
        private readonly List<float> m_endOfZoneCards = new List<float>();

        // Rewrite safety net (AccessibilityMgr): after repeated errors, cancel what was going on, as Escape does
        internal virtual void RecoverAfterErrors()
        {
            CancelOption();
        }

        private void CancelOption()
        {
            AccessibleInputMgr.ClickRightMouseButton();
            HideMouse();
        }

        internal virtual void ReadOpponentHand()
        {
            var opponent = GameState.Get().GetOpposingSidePlayer();
            int numCards = opponent.GetHandZone().GetCardCount();

            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_READ_OPPONENT_HAND, numCards));
        }

        internal virtual void ReadPlayerDeck()
        {
            var player = GameState.Get().GetFriendlySidePlayer();
            int numCards = player.GetDeckZone().GetCardCount();

            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_READ_PLAYER_DECK, numCards));
        }

        internal virtual void ReadOpponentDeck()
        {
            var opponent = GameState.Get().GetOpposingSidePlayer();
            int numCards = opponent.GetDeckZone().GetCardCount();

            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_READ_OPPONENT_DECK, numCards));
        }

        internal Card GetSelectedCard()
        {
            return m_cardBeingRead?.GetCard();
        }

        protected void SeePlayerHand()
        {
            var playerHand = GetPlayerHand();
            if (playerHand.GetCardCount() == 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_SEE_ZONE_PLAYER_HAND_EMPTY));
            }
            else
            {
                SeeZone(playerHand);
            }
        }

        protected virtual IZone GetPlayerHand()
        {
            return ZoneAdapter.Of(GameState.Get().GetFriendlySidePlayer().GetHandZone());
        }

        protected void SeeZone(IZone zone)
        {
            if (zone == null)
            {
                return;
            }

            Card card = zone.GetCardAtSlot(1);
            if (IsZoneFiltered(zone))
            {
                var shown = GetShownCards(zone);
                if (shown.Count == 0)
                {
                    ReadFilteredZoneEmpty();
                    return;
                }
                card = shown[0];
            }

            if (card != null) // Race conditions
            {
                FocusOnCard(card, true);
            }
        }

        private void OnGameStart()
        {
            try
            {
                m_curPhase = AccessibleGamePhase.PLAYING;
                IsInBeginningChooseOne = false;
                m_curState = AccessibleGameState.WAITING;

                GameState.Get().RegisterGameOverListener(OnGameOver);
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        protected void OnGameOver(TAG_PLAYSTATE playState, object userData)
        {
            m_curPhase = AccessibleGamePhase.GAME_OVER;

            AccessibilityMgr.Output(this, GetGameOverMessage(playState));
            SaveGameHistory();
        }
private void SaveGameHistory() {
                if (AccessibleGameplayUtils.IsFindingOrPlayingBattlegrounds()) return;
if(HsaOptions.GetBool("ACCESSIBILITY_SAVE_BATTLE_LOGS", false)) {
    AccessibleHistoryMgr.Get().SaveToFile(DateTime.Now.ToString("yyyy-M-d H_mm")+" "+GameState.Get().GetFriendlySidePlayer().GetName()+" v "+GameState.Get().GetOpposingSidePlayer().GetName()+".txt");
    }
}
        private string GetGameOverMessage(TAG_PLAYSTATE playState)
        {
            switch (playState)
            {
                case TAG_PLAYSTATE.WON:
                    return LocalizationUtils.Get(LocalizationKey.GAMEPLAY_GAME_OVER_WON);
                case TAG_PLAYSTATE.LOST:
                case TAG_PLAYSTATE.CONCEDED:
                    return LocalizationUtils.Get(LocalizationKey.GAMEPLAY_GAME_OVER_LOST);
                case TAG_PLAYSTATE.TIED:
                    return LocalizationUtils.Get(LocalizationKey.GAMEPLAY_GAME_OVER_TIED);
                default:
                    return LocalizationUtils.Get(LocalizationKey.GAMEPLAY_GAME_OVER_GENERIC);
            }
        }

        public void OnRevealDrawnOpponentCard(Card card)
        {
        }

        public void OnDrawUnknownOpponentCard(Card card)
        {
        }

        public void OnCardToDeck(Card card)
        {
        }

        public void OnShowBigCard(HistoryCard card)
        {
            try
            {
                AccessibilityUtils.LogDebug($"Card played: {card.GetEntity().GetName()} / type = {card.Field<HistoryInfoType>("m_historyInfoType")}");

                if (card.Field<HistoryInfoType>("m_historyInfoType") == HistoryInfoType.CARD_PLAYED)
                {
                    OnCardPlayed(card.HsaOriginTaskList(), card.GetEntity());
                }
                else if (card.Field<HistoryInfoType>("m_historyInfoType") == HistoryInfoType.TRIGGER)
                {
                    OnCardTriggered(card.HsaOriginTaskList(), card.GetEntity());
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        private void OnCardTriggered(PowerTaskList taskList, Entity card)
        {
            AccessiblePlayDescriber.Get().OnBigCardTriggered(taskList, card);
        }

        private void OnCardPlayed(PowerTaskList taskList, Entity card)
        {
            AccessiblePlayDescriber.Get().OnBigCardPlayed(taskList, card);
        }

        public void OnChoice(List<Card> cards, Banner choiceBanner, bool isTrinketDiscover)
        {
            // Clear up any previous choices
            m_accessibleChoiceCards = null;
            StopReadingCard();
            m_waitingForChoiceConfirmation = false;

            try
            {
                var accessibleCards = new List<AccessibleCard>(cards.Count);
                cards.ForEach(c => accessibleCards.Add(AccessibleCard.CreateCard(this, c)));

                m_accessibleChoiceCards = new AccessibleListOfItems<AccessibleCard>(this, accessibleCards);
                var title = isTrinketDiscover ? LocalizationUtils.Get(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_BUY_TRINKET) : choiceBanner.m_headline.Text;
                AccessibilityMgr.Output(this, title);
                m_curPhase = AccessibleGamePhase.PLAYING;
                IsInBeginningChooseOne = true;
                m_accessibleChoiceCards.StartReading();

                if (CanRerollChoice())
                {
                    AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.GAMEPLAY_REROLL_CHOICE_HELP, AccessibleKey.REROLL_CHOICE));
                }

                AccessibleHistoryMgr.Get().AddEntry(title + ": " + AccessibleSpeechUtils.GetNames(cards));
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        private static bool CanRerollChoice()
        {
            var rerollManager = ClassicGame.RerollTryGet();
            return rerollManager != null && rerollManager.isActiveAndEnabled;
        }

        public void OnSubOption(List<Card> cards)
        {
            // Clear up any previous choices
            m_accessibleChoiceCards = null;
            m_waitingForChoiceConfirmation = false;
            StopReadingCard();

            try
            {
                var accessibleCards = new List<AccessibleCard>(cards.Count);
                cards.ForEach(c => accessibleCards.Add(AccessibleCard.CreateCard(this, c)));

                m_accessibleChoiceCards = new AccessibleListOfItems<AccessibleCard>(this, accessibleCards);

                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_CHOOSE_ONE));
                m_accessibleChoiceCards.StartReading();
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        public void OnMulliganChoiceStart(List<Card> startingCards, NormalButton mulliganConfirmButton)
        {
            try
            {
                m_mulliganConfirmButton = mulliganConfirmButton;

                var accessibleCards = new List<AccessibleCard>(startingCards.Count);
                startingCards.ForEach(c => accessibleCards.Add(AccessibleCard.CreateCard(this, c)));

                m_accessibleMulliganCards = new AccessibleListOfItems<AccessibleCard>(this, accessibleCards);
                m_mulliganMarkedForReplacement = new Dictionary<AccessibleCard, bool>();
                accessibleCards.ForEach(c => m_mulliganMarkedForReplacement.Add(c, false));

                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_MULLIGAN));
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_MULLIGAN_KEEP_OR_REPLACE_CARDS));
                m_accessibleMulliganCards.StartReading();
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        #region Help
        public virtual string GetHelp()
        {
            switch (m_curPhase)
            {
                case AccessibleGamePhase.WAITING_FOR_GAME_TO_START:
                    return GetWaitingForGameToStartHelp();
                case AccessibleGamePhase.MULLIGAN:
                    return GetMulliganHelp();
                case AccessibleGamePhase.WAITING_FOR_OPPONENT_MULLIGAN:
                    return GetWaitingForOpponentHelp();
                case AccessibleGamePhase.PLAYING:
                    return GetPlayingHelp();
                case AccessibleGamePhase.GAME_OVER:
                    return GetGameOverHelp();
                default:
                    return "";
            }
        }

        private string GetGameOverHelp()
        {
            return LocalizationUtils.Get(LocalizationKey.GAMEPLAY_GAME_OVER_GENERIC);
        }

        protected virtual string GetPlayingHelp()
        {
            if (EmoteHandler.Get()?.AreEmotesActive() ?? false)
            {
                return m_accessibleEmotes?.GetHelp();
            }
            else if (EnemyEmoteHandler.Get()?.AreEmotesActive() ?? false)
            {
                return m_accessibleEnemyEmotes?.GetHelp();
            }

            switch (m_curState)
            {
                case AccessibleGameState.OPPONENT_TURN:
                    return GetOpponentTurnHelp();
                case AccessibleGameState.MAIN_OPTION_MODE:
                    return GetMainOptionModeHelp();
                case AccessibleGameState.SUB_OPTION_MODE:
                    return GetSubOptionModeHelp();
                case AccessibleGameState.TARGET_MODE:
                    return GetTargetModeHelp();
                case AccessibleGameState.RewindMode:
                    return GetRewindModeHelp();
                case AccessibleGameState.CHOICE_MODE:
                    return GetChoiceModeHelp();
                case AccessibleGameState.CHOICE_MODE_CHOICES_HIDDEN:
                    return GetHiddenChoiceHelp();
                case AccessibleGameState.SUMMONING_MINION:
                    return GetSummoningMinionHelp();
                case AccessibleGameState.POSITIONING_LOCATION:
                    return GetPositioningLocationHelp();
                case AccessibleGameState.PLAYING_CARD:
                    return GetPlayingCardHelp();
                case AccessibleGameState.CONFIRMING_END_TURN:
                    return GetConfirmingEndTurnHelp();
                case AccessibleGameState.BROWSING_HISTORY:
                    return GetBrowsingHistoryHelp();
                case AccessibleGameState.PERFORMING_DECK_ACTION:
                    return GetDeckActionHelp();
                    case AccessibleGameState.SHOP_CHOICE:
                    return GetShopChoiceHelp();
                default:
                    return "";
            }
        }

        private string GetWaitingForOpponentHelp()
        {
            return LocalizationUtils.Get(LocalizationKey.GAMEPLAY_WAITING_FOR_OPPONENT);
        }

        protected virtual string GetMulliganHelp()
        {
            return LocalizationUtils.Format(LocalizationKey.GAMEPLAY_MULLIGAN_HELP, AccessibleKey.MULLIGAN_MARK_CARD, AccessibleKey.CONFIRM);
        }

        private string GetWaitingForGameToStartHelp()
        {
            return LocalizationUtils.Get(LocalizationKey.GAMEPLAY_MULLIGAN_HELP_WAITING_FOR_GAME_TO_START);
        }

        private string GetBrowsingHistoryHelp()
        {
            return GetOrNarrateHelpSpeech(AccessibleSpeech.GAMEPLAY_READ_HISTORY_HELP);
        }

        private string GetConfirmingEndTurnHelp()
        {
            if (m_confirmingEndTurnCancel)
            {
                return CancelEndTurnQuestion();
            }
            return GetOrNarrateHelpSpeech(AccessibleSpeech.GAMEPLAY_CONFIRM_END_TURN_HELP);
        }

        private string GetPlayingCardHelp()
        {
            return GetOrNarrateHelpSpeech(AccessibleSpeech.GAMEPLAY_PLAY_CARD_HELP);
        }

        private string GetDeckActionHelp()
        {
            return GetOrNarrateHelpSpeech(AccessibleSpeech.TUTORIAL_HOGGER_2_5);
        }

        private string GetShopChoiceHelp()
        {
            return LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TIMEWARPED_TAVERN_HELP, AccessibleKey.SEE_OPPONENT_MINIONS, AccessibleKey.CONFIRM, AccessibleKey.SEE_PLAYER_MANA);
        }

        private string GetSummoningMinionHelp()
        {
            if (MercenariesAccessibilityUtils.IsPlayingMercenaries())
            {
                return GetMercenariesSummoningHelp();
            }
            return GetOrNarrateHelpSpeech(AccessibleSpeech.GAMEPLAY_SUMMON_MINION_HELP);
        }

        private string GetPositioningLocationHelp()
        {
            return GetOrNarrateHelpSpeech(AccessibleSpeech.GAMEPLAY_POSITION_LOCATION_HELP);
        }

        private string GetChoiceModeHelp()
        {
            if (m_waitingForChoiceConfirmation)
            {
                return LocalizedText.GLOBAL_PRESS_ENTER_TO_CONFIRM_OR_BACKSPACE_TO_CANCEL;
            }
            return GetOrNarrateHelpSpeech(AccessibleSpeech.GAMEPLAY_CHOICE_MODE_HELP);
        }

        private string GetHiddenChoiceHelp()
        {
            return LocalizationUtils.Format(LocalizationKey.GAMEPLAY_HIDDEN_CHOICE_HELP, AccessibleKey.READ_NEXT_VALID_ITEM);
        }

        private string GetTargetModeHelp()
        {
            return GetOrNarrateHelpSpeech(AccessibleSpeech.GAMEPLAY_CHOOSE_TARGET_HELP);
        }

        private string GetRewindModeHelp()
        {
            return LocalizationUtils.Format(LocalizationKey.GAMEPLAY_REWIND_MODE_HELP, AccessibleKey.REWIND, AccessibleKey.REWIND_KEEP);
        }

        private string GetSubOptionModeHelp()
        {
            return GetOrNarrateHelpSpeech(AccessibleSpeech.GAMEPLAY_CHOICE_MODE_HELP);
        }

        protected virtual string GetMainOptionModeHelp()
        {
            if (MercenariesAccessibilityUtils.IsPlayingMercenaries())
            {
                return GetMercenariesMainOptionHelp();
            }
            if (m_cardBeingRead != null)
            {
                return NarrateMainOptionWhenCardBeingRead();
            }
            else
            {
                return NarrateMainOption();
            }
        }

        private string NarrateMainOption()
        {
            var speeches = GetMainOptionSpeeches(false);

            return GetOrNarrateHelpSpeeches(speeches);
        }

        private List<HSASpeech> GetMainOptionSpeeches(bool hasReadEndTurn, bool readManaFirst = false)
        {
            var playerHasValidOptions = PlayerHasValidOptions();

            var speeches = new List<HSASpeech>();

            if (!hasReadEndTurn && !playerHasValidOptions)
            {
                speeches.Add(AccessibleSpeech.GAMEPLAY_END_TURN_HELP);
            }

            if (readManaFirst)
            {
                speeches.Add(AccessibleSpeech.GAMEPLAY_READ_PLAYER_MANA_HELP);
            }

            if (PlayerHasValidOptions())
            {
                speeches.Add(AccessibleSpeech.GAMEPLAY_SEE_VALID_OPTIONS);
            }

            if (GameState.Get().GetFriendlySidePlayer().GetHandZone().GetCardCount() > 0)
            {
                speeches.Add(AccessibleSpeech.GAMEPLAY_SEE_PLAYER_HAND_HELP);
            }

            if (GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetCardCount() > 0)
            {
                speeches.Add(AccessibleSpeech.GAMEPLAY_SEE_PLAYER_MINIONS_HELP);
            }

            if (GameState.Get().GetFriendlySidePlayer().GetSecretZone().GetCardCount() > 0)
            {
                speeches.Add(AccessibleSpeech.GAMEPLAY_SEE_PLAYER_SECRETS_HELP);
            }

            speeches.Add(AccessibleSpeech.GAMEPLAY_SEE_PLAYER_HERO_HELP);

            if (GameState.Get().GetFriendlySidePlayer().GetHeroPower() != null)
            {
                speeches.Add(AccessibleSpeech.GAMEPLAY_READ_PLAYER_HERO_POWER_HELP);
            }

            if (GameState.Get().GetOpposingSidePlayer().GetHeroPower() != null)
            {
                speeches.Add(AccessibleSpeech.GAMEPLAY_READ_OPPONENT_HERO_POWER_HELP);
            }

            speeches.Add(AccessibleSpeech.GAMEPLAY_SEE_OPPONENT_HERO_HELP);

            if (GameState.Get().GetOpposingSidePlayer().GetBattlefieldZone().GetCardCount() > 0)
            {
                speeches.Add(AccessibleSpeech.GAMEPLAY_SEE_OPPONENT_MINIONS_HELP);
            }

            // Counts
            if (!IsPlayingTutorial())
            {
                speeches.Add(AccessibleSpeech.GAMEPLAY_COUNT_PLAYER_DECK_HELP);
                speeches.Add(AccessibleSpeech.GAMEPLAY_COUNT_OPPONENT_DECK_HELP);
                speeches.Add(AccessibleSpeech.GAMEPLAY_COUNT_OPPONENT_HAND_HELP);
                speeches.Add(AccessibleSpeech.GAMEPLAY_COUNT_OPPONENT_SECRETS_HELP);
            }

            if (!readManaFirst)
            {
                speeches.Add(AccessibleSpeech.GAMEPLAY_READ_PLAYER_MANA_HELP);
            }

            if (!IsPlayingTutorial())
            {
                speeches.Add(AccessibleSpeech.GAMEPLAY_READ_OPPONENT_MANA_HELP);
                speeches.Add(AccessibleSpeech.GAMEPLAY_OPEN_HISTORY_LOG_HELP);
            }

            return speeches;
        }

        private bool IsPlayingTutorial()
        {
            var gameEntity = GameState.Get().GetGameEntity();

            return gameEntity.GetType().IsSubclassOf(typeof(TutorialEntity));
        }

        private bool PlayerHasValidOptions()
        {
            var candidates = GetCandidateOptions();
            return GetValidOptions(candidates).Count > 0;
        }

        private string NarrateMainOptionWhenCardBeingRead()
        {
            var card = m_cardBeingRead.GetCard();
            var playerHand = ZoneAdapter.Of(GameState.Get().GetFriendlySidePlayer().GetHandZone());
            var playerBattlefield = ZoneAdapter.Of(GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone());
            var playerHero = GameState.Get().GetFriendlySidePlayer().GetHeroCard();
            var playerHeroPower = GameState.Get().GetFriendlySidePlayer().GetHeroPowerCard();

            var speeches = new List<HSASpeech>();

            var hasReadEndTurn = false;

            if (!PlayerHasValidOptions())
            {
                speeches.Add(AccessibleSpeech.GAMEPLAY_END_TURN_HELP);
                hasReadEndTurn = true;
            }

            speeches.Add(AccessibleSpeech.GAMEPLAY_READ_CARD_HELP);

            if (TooltipPanelManager.Get()?.GetTooltipPanels()?.Count > 0 || TutorialKeywordManager.Get()?.GetPanels()?.Count > 0)
            {
                speeches.Add(AccessibleSpeech.GAMEPLAY_READ_CARD_TOOLTIP_HELP);
            }

            var readManaFirst = false;

            if (IsValidOption(card))
            {
                if (card.GetAccessibleZone() == playerHand)
                {
                    speeches.Add(AccessibleSpeech.GAMEPLAY_PLAY_CARD_HELP);

                    if (card.GetEntity().IsTradeable())
                    {
                        speeches.Add(AccessibleSpeech.GAMEPLAY_TRADE_CARD_HELP);
                    }
                    if (card.GetEntity().IsForgeable())
                    {
                        speeches.Add(AccessibleSpeech.GAMEPLAY_FORGE_CARD_HELP);
                    }
                    if (card.GetEntity().IsPrepareable())
                    {
                        speeches.Add(AccessibleSpeech.GAMEPLAY_PREPARE_CARD_HELP);
                    }
                }
                else if (card.GetAccessibleZone() == playerBattlefield)
                {
                    speeches.Add(AccessibleSpeech.GAMEPLAY_ATTACK_WITH_MINION_HELP);
                }
                else if (card == playerHero)
                {
                    speeches.Add(AccessibleSpeech.GAMEPLAY_ATTACK_WITH_HERO_HELP);
                }
                else if (card == playerHeroPower)
                {
                    speeches.Add(AccessibleSpeech.GAMEPLAY_USE_HERO_POWER_HELP);
                }
            }
            else
            {
                if (card.GetAccessibleZone() == playerHand)
                {
                    readManaFirst = true;
                }
            }

            speeches.AddRange(GetMainOptionSpeeches(hasReadEndTurn, readManaFirst));

            return GetOrNarrateHelpSpeeches(speeches);
        }

        protected virtual string GetOpponentTurnHelp()
        {
            return GetOrNarrateHelpSpeech(AccessibleSpeech.GAMEPLAY_OPPONENT_TURN_VOICE);
        }

        private string GetOrNarrateHelpSpeech(HSASpeech speech)
        {
            return speech.GetLocalizedText();
        }

        private string GetOrNarrateHelpSpeeches(List<HSASpeech> speeches)
        {
            var lines = new List<string>(speeches.Count);
            speeches.ForEach(s => lines.Add(s.GetLocalizedText()));

            return AccessibleSpeechUtils.CombineLines(lines);
        }

        #endregion Help

        public void OnGainedFocus()
        {
            // TODO: Think about this but we probably don't want to say anything given that no one will forget they're playing a game
        }

        #region Tutorial stuff
        private Dictionary<IZone, Action> m_zoneSelectedListeners = new Dictionary<IZone, Action>();
        private Dictionary<Card, Action<AccessibleCard>> m_cardSelectedListeners = new Dictionary<Card, Action<AccessibleCard>>();
        private Dictionary<Card, Action> m_summoningMinionListeners = new Dictionary<Card, Action>();

        private void OnZoneSelected(IZone zone)
        {
            if (m_zoneSelectedListeners.ContainsKey(zone))
            {
                m_zoneSelectedListeners[zone]();
                m_zoneSelectedListeners.Remove(zone);
            }
        }

        private void OnCardSelected(Card card, AccessibleCard accessibleCard)
        {
            OnZoneSelected(card.GetAccessibleZone());

            if (m_cardSelectedListeners.ContainsKey(card))
            {
                m_cardSelectedListeners[card](accessibleCard);
                m_cardSelectedListeners.Remove(card);
            }

            OnCardHovered(card);
        }

        private void OnSummoningMinion(Card card)
        {
            if (m_summoningMinionListeners.ContainsKey(card))
            {
                m_summoningMinionListeners[card]();
                m_summoningMinionListeners.Remove(card);
            }
        }

        internal void RegisterZoneSelectedListener(Zone zone, Action action)
        {
            m_zoneSelectedListeners[ZoneAdapter.Of(zone)] = action;
        }

        internal void RegisterCardSelectedListener(Card card, Action<AccessibleCard> action)
        {
            m_cardSelectedListeners[card] = action;
        }

        internal void RegisterSummoningCardListener(Card card, Action action)
        {
            m_summoningMinionListeners[card] = action;
        }

        private Action m_noValidPlaysListener;

        internal void RegisterNoValidPlaysListener(Action action)
        {
            m_noValidPlaysListener = action;
        }

        private void OnNoValidPlays()
        {
            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GAMEPLAY_NO_VALID_PLAYS));
            StopReadingCard();

            if (m_noValidPlaysListener != null)
            {
                m_noValidPlaysListener();
                m_noValidPlaysListener = null;
            }
        }

        private bool m_stopHidingMouse;

        // Useful for e.g. pack opening in the tutorial
        internal void StopHidingMouse()
        {
            m_stopHidingMouse = true;
        }

        internal void StartHidingMouse()
        {
            m_stopHidingMouse = true;
        }
        #endregion

        #region Emotes
        private AccessibleMenu m_accessibleEmotes;
        private AccessibleMenu m_accessibleEnemyEmotes;

        internal void OnEmotesShown(List<EmoteOption> availableEmotes)
        {
            m_accessibleEmotes = new AccessibleMenu(this, "", EmoteHandler.Get().HideEmotes, false, true);

            foreach (var emote in availableEmotes)
            {
                m_accessibleEmotes.AddOption(emote.m_Text.Text, emote.DoClick);
            }

            m_accessibleEmotes.StartReading();
        }

        internal void OnEnemyEmotesShown(string curSquelchText)
        {
            m_accessibleEnemyEmotes = new AccessibleMenu(this, "", EnemyEmoteHandler.Get().HideEmotes, false, true);

            m_accessibleEnemyEmotes.AddOption(curSquelchText, () => EnemyEmoteHandler.Get().DoSquelchClick());

            m_accessibleEnemyEmotes.StartReading();
        }

        private bool HandleEmotes()
        {
            if (EmoteHandler.Get()?.AreEmotesActive() ?? false)
            {
                m_accessibleEmotes?.HandleAccessibleInput();
                return true;
            }
            else if (EnemyEmoteHandler.Get()?.AreEmotesActive() ?? false)
            {
                m_accessibleEnemyEmotes?.HandleAccessibleInput();
                return true;
            }
            else if (AccessibleKey.SPACE.IsPressed())
            {
                if (m_cardBeingRead == null)
                {
                    return false;
                }

                if (GameMgr.Get().IsSpectator())
                {
                    return false;
                }

                var entity = m_cardBeingRead.GetCard().GetEntity();

                if (!entity.IsHero() || entity.GetZone() != TAG_ZONE.PLAY)
                {
                    return false;
                }

                if (entity.IsControlledByFriendlySidePlayer())
                {
                    EmoteHandler.Get()?.ShowEmotes();
                    return true;
                }
                else
                {
                    EnemyEmoteHandler.Get()?.ShowEmotes();
                    return true;
                }
            }

            return false;
        }
        #endregion

        #region Battlegrounds-only

        internal virtual void OnBattlegroundsCombatPhasePopupShown()
        {
            // No-op
        }

        internal virtual void OnBattlegroundsShopPhasePopupShown()
        {
            // No-op
        }

        internal virtual void OnFreezeOrUnfreezeEvent()
        {
            // No-op
        }

        internal virtual void OnOpponentHeroChanged()
        {
            // No-op
        }

        internal virtual void OnAnyHeroGainedAtk()
        {
            // No-op
        }

        internal virtual void OnPlayerAvailableResourcesChanged(int before, int after)
        {
            // No-op
        }

        internal virtual void OnTurnEnded()
        {
            // No-op
        }

        internal virtual void OnFirstTaskListStart()
        {
            // No-op
        }

        internal virtual void OnMainStepEnd()
        {
            // No-op
        }

        internal virtual void OnEnterMultiplayerWaitingArea(List<Card> startingCards, string mulliganBannerText, string mulliganBannerSubtitleText, NormalButton confirmButton)
        {
            // No-op
        }

        internal virtual void OnMainActionStep()
        {
            // No-op
        }

        protected virtual void OnCardHovered(Card card)
        {
            // No-op
        }

        #endregion
    }
}
