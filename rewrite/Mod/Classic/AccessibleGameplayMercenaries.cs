using System;
using System.Collections.Generic;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // Mercenaries battles (macOS port addition).
    // Pressing Enter on one of your mercenaries opens its abilities (the game's ability tray). Since 9 December 2026 the
    // open abilities are a choice, as a Discover's cards are (HandleMercenariesAbilityChoice): left and right go through
    // them, Enter picks one, then choose a target as usual. Tab sets them aside to inspect the board; Tab or R comes back.
    partial class AccessibleGameplay
    {
        private VirtualZone m_mercAbilityZone;

        private Entity m_mercAbilitySource;

        private int m_mercAbilityZoneCount;

        private int m_mercAllReadyAnnouncedTurn = -1;

        // The game the turn above belongs to (turn numbers start again every game)
        private GameState m_mercAllReadyGame;

        // Rewrite fix (6 December 2026, testers' report and the player's log: "focusing doesn't work properly, with
        // abilities and quickly pressing G"): the game opens the next mercenary's abilities by itself, about half a
        // second after you choose a target or an ability and when a round's preparation starts. Build 54 always moved
        // you to them, so a G (or any key) pressed in that half second was undone: you heard the first enemy, then the
        // first ability took your place. Now the abilities only take your place if you haven't moved or read anything
        // since your last action (Enter, E, Backspace or R), or nothing is focused; otherwise you hear whose abilities
        // are open and R (or Tab, since 9 December) goes there.
        private bool m_mercBrowsedSinceAction;

        // The ability you were on last in each mercenary's abilities this turn (mercenary id, ability id), so the choice
        // comes back to it (MercenariesChoiceCard). Noted as the focus lands on it (NoteMercenariesAbilityFocus), forgotten
        // when the turn changes; a new game has a new AccessibleGameplay.
        private readonly Dictionary<int, int> m_mercLastAbility = new Dictionary<int, int>();
        private int m_mercLastAbilityTurn = -1;

        // Tab set the abilities aside (nothing is focused then): abilities the game opens by itself wait too, until you
        // come back to them or the turn changes
        private bool m_mercSetAside;

        private bool IsMercenariesAbilityZone(IZone zone)
        {
            return zone != null && m_mercAbilityZone != null && zone == m_mercAbilityZone;
        }

        private void ClearMercenariesAbilityZone()
        {
            if (m_mercAbilityZone != null)
            {
                for (int i = m_mercAbilityZone.GetCardCount(); i >= 1; i--)
                {
                    var card = m_mercAbilityZone.GetCardAtSlot(i);
                    if (card != null)
                    {
                        m_mercAbilityZone.RemoveCard(card);
                    }
                }
            }
            m_mercAbilityZone = null;
            m_mercAbilitySource = null;
            m_mercAbilityZoneCount = 0;
        }

        private void UpdateMercenariesAbilityZone()
        {
            if (!MercenariesAccessibilityUtils.IsPlayingMercenaries())
            {
                if (m_mercAbilityZone != null)
                {
                    ClearMercenariesAbilityZone();
                }
                return;
            }

            try
            {
                ResetMercenariesChoiceOnNewTurn();

                var zoneMgr = ZoneMgr.Get();
                Entity source = zoneMgr?.GetLettuceAbilitiesSourceEntity();
                List<Card> cards = zoneMgr?.GetDisplayedLettuceAbilityCards();
                bool trayShown = source != null && cards != null && cards.Count > 0 && zoneMgr.IsMercenariesAbilityTrayVisible();

                if (!trayShown)
                {
                    if (m_mercAbilityZone != null)
                    {
                        ClearMercenariesAbilityZone();
                    }
                }
                else if (source != m_mercAbilitySource || cards.Count != m_mercAbilityZoneCount)
                {
                    ClearMercenariesAbilityZone();
                    m_mercAbilityZone = new VirtualZone();
                    for (int i = 0; i < cards.Count; i++)
                    {
                        if (cards[i] != null)
                        {
                            m_mercAbilityZone.UpdateCardPosition(cards[i], i);
                        }
                    }
                    m_mercAbilitySource = source;
                    m_mercAbilityZoneCount = cards.Count;

                    AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries ability tray for {source.GetName()} ({cards.Count} abilities)");

                    // Rewrite fix (12 December 2026, a spectated Mercenaries battle): a spectator can't choose, so the player's prompts
                    // ("Boggy, choose an ability with R", "All mercenaries ready", "Choose 3 mercenaries from your bench") aren't said
                    if (source.IsControlledByFriendlySidePlayer() && GameState.Get().IsInMainOptionMode() && m_heldCard == null && !GameMgr.Get().IsSpectator())
                    {
                        // With nothing focused, there's no place to lose, unless Tab set the abilities aside
                        if (m_mercBrowsedSinceAction && (m_cardBeingRead != null || m_mercSetAside))
                        {
                            AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CHOOSE_ABILITY_WITH_KEY", "{0}, choose an ability with {1}", source.GetName(), AccessibleKey.SEE_PLAYER_HERO_POWER));
                        }
                        else
                        {
                            AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CHOOSE_ABILITY", "{0}, choose an ability", source.GetName()));
                            var toFocus = MercenariesChoiceCard(false);
                            if (toFocus != null)
                            {
                                FocusOnCard(toFocus, false);
                            }
                        }
                    }
                }

                AnnounceChoosingFromBenchIfNeeded();
                AnnounceAllMercenariesReadyIfNeeded();
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
                ClearMercenariesAbilityZone();
            }
        }

        // Keys that don't count as moving or reading: modifiers alone (Control silences VoiceOver) and mouse buttons
        private static readonly UnityEngine.KeyCode[] s_mercNeutralKeys =
        {
            UnityEngine.KeyCode.LeftShift, UnityEngine.KeyCode.RightShift, UnityEngine.KeyCode.LeftControl,
            UnityEngine.KeyCode.RightControl, UnityEngine.KeyCode.LeftAlt, UnityEngine.KeyCode.RightAlt,
            UnityEngine.KeyCode.AltGr, UnityEngine.KeyCode.LeftCommand, UnityEngine.KeyCode.RightCommand,
            UnityEngine.KeyCode.LeftWindows, UnityEngine.KeyCode.RightWindows, UnityEngine.KeyCode.CapsLock,
            UnityEngine.KeyCode.Mouse0, UnityEngine.KeyCode.Mouse1, UnityEngine.KeyCode.Mouse2,
        };

        // Each frame of a Mercenaries battle, before the abilities are checked: Enter, E, Backspace and R are actions
        // (after them the next abilities the game opens take your place, as in build 54); any other key moves or reads
        private void TrackMercenariesBrowsing()
        {
            if (!UnityEngine.Input.anyKeyDown || !MercenariesAccessibilityUtils.IsPlayingMercenaries())
            {
                return;
            }
            if (UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Return) || UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.KeypadEnter)
                || UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.E) || UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.Backspace)
                || UnityEngine.Input.GetKeyDown(UnityEngine.KeyCode.R))
            {
                m_mercBrowsedSinceAction = false;
                return;
            }
            foreach (var key in s_mercNeutralKeys)
            {
                if (UnityEngine.Input.GetKeyDown(key))
                {
                    return;
                }
            }
            m_mercBrowsedSinceAction = true;
        }

        // Each frame, first: a new turn forgets the abilities you were on and whether they were set aside (the one you're
        // on, if any, is noted again)
        private void ResetMercenariesChoiceOnNewTurn()
        {
            int turn = GameState.Get()?.GetTurn() ?? m_mercLastAbilityTurn;
            if (turn == m_mercLastAbilityTurn)
            {
                return;
            }
            m_mercLastAbility.Clear();
            m_mercLastAbilityTurn = turn;
            m_mercSetAside = false;
            if (IsInsideMercenariesChoice())
            {
                NoteMercenariesAbilityFocus(m_cardBeingRead.GetCard());
            }
        }

        // The focus landed on a card (SetCardBeingRead): an open ability is the one to come back to
        private void NoteMercenariesAbilityFocus(Card card)
        {
            var ability = card?.GetEntity();
            if (ability != null && m_mercAbilitySource != null && IsMercenariesAbilityZone(m_curZone))
            {
                m_mercLastAbility[m_mercAbilitySource.GetEntityId()] = ability.GetEntityId();
                m_mercSetAside = false;
            }
        }

        // The ability the choice puts you on (Core/AbilityChoice). When the abilities open (your Enter on the mercenary,
        // or the game opening the next one): its chosen ability, which Enter takes back; else the one you were on this
        // turn (after Backspace while choosing a target); else the first ready one; else the first. Coming back to them
        // (Tab, R, Enter on the mercenary): the one you were on first. Build 54 always put you on the first ready one, and
        // R on the first.
        private Card MercenariesChoiceCard(bool comingBack)
        {
            if (m_mercAbilityZone == null || m_mercAbilitySource == null)
            {
                return null;
            }
            ReadMercenariesAbilities(out var ids, out var ready);
            int chosen = m_mercAbilitySource.GetSelectedLettuceAbilityID(); // 0 when none is chosen
            m_mercLastAbility.TryGetValue(m_mercAbilitySource.GetEntityId(), out int wasOn);
            int at = comingBack
                ? HearthstoneAccess.Core.AbilityChoice.OpenAt(ids, ready, wasOn, chosen)
                : HearthstoneAccess.Core.AbilityChoice.OpenAt(ids, ready, chosen, wasOn);
            return at >= 0 ? m_mercAbilityZone.GetCardAtSlot(at + 1) : null;
        }

        // The open abilities in order: each one's entity id (0: none) and whether it can be chosen now
        private void ReadMercenariesAbilities(out List<int> ids, out List<bool> ready)
        {
            var gameState = GameState.Get();
            ids = new List<int>();
            ready = new List<bool>();
            for (int i = 1; i <= m_mercAbilityZone.GetCardCount(); i++)
            {
                var entity = m_mercAbilityZone.GetCardAtSlot(i)?.GetEntity();
                ids.Add(entity != null ? entity.GetEntityId() : 0);
                ready.Add(entity != null && gameState.IsValidOption(entity));
            }
        }

        // Rewrite change (9 December 2026, the player: "when you're choosing your ability, hitting g or any other key
        // takes you out of the screen and puts you on your [opponent]... Would this screen be better suited as a
        // discovery screen"): your mercenary's open abilities are a choice, as a Discover's cards are (HandleChoiceMode).
        // Left and right go through them, up and down read one, Enter chooses it, E still fights. The keys for the rest
        // of the board (C, B, G, S, F, V) don't take you out: they say to press Tab. Tab sets the abilities aside to
        // inspect the board, as a Discover's Tab hides its cards ("Choices hidden"), and Tab or R comes back to the
        // ability you were on. Shift+Tab goes to the ready ability before, as in a Discover's list. Backspace goes back
        // to the mercenary; Enter on it opens its abilities again. Before, the abilities were a zone like the hand: G put
        // you on your opponent's mercenaries, Tab went to the next option anywhere, and R came back to the first ability.
        // True when the key was answered here.
        private bool HandleMercenariesAbilityChoice()
        {
            // Every key below is one pressed this frame
            if (!UnityEngine.Input.anyKeyDown || !IsMercenariesChoiceOpen())
            {
                return false;
            }
            if (!IsInsideMercenariesChoice())
            {
                // Set aside (Tab, Backspace, or the game opened them while you were reading): Tab comes back
                return AccessibleKey.READ_NEXT_VALID_ITEM.IsPressed() && TrySeeMercenariesAbilities();
            }
            if (AccessibleKey.READ_NEXT_VALID_ITEM.IsPressed())
            {
                SetMercenariesAbilitiesAside();
                return true;
            }
            if (AccessibleKey.READ_PREV_VALID_ITEM.IsPressed())
            {
                ReadMercenariesAbilities(out _, out var ready);
                ReadCardInZone(HearthstoneAccess.Core.AbilityChoice.PreviousReady(ready, GetCardBeingReadPosition() - 1) + 1);
                return true;
            }
            if (AccessibleKey.BACK.IsPressed())
            {
                var merc = m_mercAbilitySource.GetCard();
                if (merc != null && merc.GetAccessibleZone() != null)
                {
                    FocusOnCard(merc, true);
                }
                else
                {
                    SetMercenariesAbilitiesAside();
                }
                return true;
            }
            if (IsBoardZoneKeyPressed())
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TAB_FOR_BOARD", "Press {0} to inspect the board", AccessibleKey.READ_NEXT_VALID_ITEM));
                return true;
            }
            return false;
        }

        // Tab (or Backspace once the mercenary is gone): the abilities set aside, as a Discover's Tab hides its cards
        private void SetMercenariesAbilitiesAside()
        {
            OnChoicesHidden();
            m_mercSetAside = true;
        }

        // Your mercenary's abilities are open and can be chosen from now. Not while choosing a target, placing a
        // mercenary, watching someone else's game, or while the game asks for mercenaries from your bench: no ability can
        // be chosen then, and C goes to the bench as "Choose 3 mercenaries from your bench with C" says.
        private bool IsMercenariesChoiceOpen()
        {
            if (!MercenariesAccessibilityUtils.IsPlayingMercenaries() || m_mercAbilityZone == null || m_mercAbilityZone.GetCardCount() == 0
                || m_mercAbilitySource == null || !m_mercAbilitySource.IsControlledByFriendlySidePlayer() || m_heldCard != null
                || GameMgr.Get().IsSpectator() || IsChoosingFromBench())
            {
                return false;
            }
            return m_curState == AccessibleGameState.MAIN_OPTION_MODE || m_curState == AccessibleGameState.WAITING
                || m_curState == AccessibleGameState.UNKNOWN;
        }

        // You're on one of the open abilities
        private bool IsInsideMercenariesChoice()
        {
            return m_cardBeingRead != null && IsMercenariesAbilityZone(m_curZone);
        }

        // The keys that go to another part of the board (HandleZoneSelection). Not R (the abilities), nor Shift+R, W and
        // Shift+W, which Mercenaries answers without moving you (HandleMercenariesZoneKeys).
        private bool IsBoardZoneKeyPressed()
        {
            return AccessibleKey.SEE_PLAYER_HAND.IsPressed() || AccessibleKey.SEE_PLAYER_MINIONS.IsPressed()
                || AccessibleKey.SEE_OPPONENT_MINIONS.IsPressed() || IsSeePlayerSecretsPressed() || IsSeeOpponentSecretsPressed()
                || AccessibleKey.SEE_PLAYER_HERO.IsPressed() || IsSeeOpponentHeroPressed();
        }

        // The ability one of your mercenaries has chosen: Enter on it takes the choice back (AccessibleClickMercenariesCard,
        // as the game's click)
        private static bool IsChosenFriendlyAbility(Entity entity)
        {
            var owner = entity != null && entity.IsLettuceAbility() ? entity.GetLettuceAbilityOwner() : null;
            return owner != null && owner.IsControlledByFriendlySidePlayer() && owner.GetSelectedLettuceAbilityID() == entity.GetEntityId();
        }

        private static string CancelAbilityHelp()
        {
            return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CANCEL_ABILITY_HELP", "Press {0} to cancel this choice", AccessibleKey.CONFIRM);
        }

        private void AnnounceAllMercenariesReadyIfNeeded()
        {
            var gameState = GameState.Get();
            if (!gameState.IsInMainOptionMode() || !gameState.IsFriendlySidePlayerTurn())
            {
                return;
            }
            // Rewrite fix (6 December 2026, from the player's log): only where abilities are chosen, and only while the
            // game takes input. While mercenaries are placed from the bench, and while a round's opening banner is up,
            // no ability can be chosen, so "all ready" was said there (after the first mercenary was placed, and at the
            // start of every round), and the round's real one was then never said: the player waited 34 seconds for it.
            // At least one ability must have been chosen, too.
            if (!gameState.IsActionStep() || gameState.GetActionStepType() != ACTION_STEP_TYPE.DEFAULT || gameState.IsResponsePacketBlocked())
            {
                return;
            }

            if (GameMgr.Get().IsSpectator())
            {
                return; // not the spectator's to fight (see the ability prompt)
            }
            int turn = gameState.GetTurn();
            if (m_mercAllReadyGame != gameState)
            {
                m_mercAllReadyGame = gameState;
                m_mercAllReadyAnnouncedTurn = -1;
            }
            if (turn == m_mercAllReadyAnnouncedTurn)
            {
                return;
            }

            var mercs = gameState.GetFriendlySidePlayer().GetBattlefieldZone().GetCards();
            if (mercs.Count == 0)
            {
                return;
            }

            bool anyChosen = false;
            foreach (var card in mercs)
            {
                var entity = card.GetEntity();
                if (entity == null || !entity.IsMercenary())
                {
                    continue;
                }
                if (entity.HasSelectedLettuceAbility())
                {
                    anyChosen = true;
                }
                else if (HasValidAbilityOption(entity))
                {
                    return;
                }
            }
            if (!anyChosen)
            {
                return;
            }

            m_mercAllReadyAnnouncedTurn = turn;
            AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ALL_READY", "All mercenaries ready. Press {0} to fight.", AccessibleKey.END_TURN));
        }

        private static bool HasValidAbilityOption(Entity merc)
        {
            var gameState = GameState.Get();
            foreach (var id in merc.GetLettuceAbilityEntityIDs())
            {
                var ability = gameState.GetEntity(id);
                if (ability != null && !ability.IsLettuceEquipment() && gameState.IsValidOption(ability))
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsMercenaryNeedingAbility(Entity entity)
        {
            if (entity == null || !MercenariesAccessibilityUtils.IsPlayingMercenaries())
            {
                return false;
            }
            if (!entity.IsMercenary() || !entity.IsControlledByFriendlySidePlayer() || entity.GetZone() != TAG_ZONE.PLAY)
            {
                return false;
            }
            return !entity.HasSelectedLettuceAbility() && HasValidAbilityOption(entity);
        }

        private void AddMercenariesCandidates(List<Card> playerEntities)
        {
            if (m_mercAbilityZone == null || !MercenariesAccessibilityUtils.IsPlayingMercenaries())
            {
                return;
            }
            for (int i = m_mercAbilityZone.GetCardCount(); i >= 1; i--)
            {
                var card = m_mercAbilityZone.GetCardAtSlot(i);
                if (card != null && !playerEntities.Contains(card))
                {
                    playerEntities.Insert(0, card);
                }
            }
        }

        // Enter on a mercenary whose abilities are already open goes straight to them
        private void OnMercenariesCardClicked(Card card)
        {
            var entity = card?.GetEntity();
            if (entity != null && entity.IsMercenary() && entity == m_mercAbilitySource && m_mercAbilityZone != null)
            {
                TrySeeMercenariesAbilities();
            }
        }

        private bool TrySeeMercenariesAbilities()
        {
            if (!MercenariesAccessibilityUtils.IsPlayingMercenaries())
            {
                return false;
            }

            // The ability you were on (MercenariesChoiceCard); build 54 went to the first
            var card = MercenariesChoiceCard(true);
            if (card != null)
            {
                if (m_mercAbilitySource != null)
                {
                    AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITIES_OF", "{0} abilities", m_mercAbilitySource.GetName()));
                }
                FocusOnCard(card, true);
            }
            else
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_ABILITIES_OPEN", "No abilities open. Choose a mercenary with {0} and press Enter.", AccessibleKey.SEE_PLAYER_MINIONS));
            }
            return true;
        }

        // Rewrite change (9 December 2026, approved by the player after an audit of the whole game): Mercenaries battles
        // used the traditional game's words and help. C said "Hand" and "Your hand is empty" for the bench, B and G said
        // "Minions", E asked "You can still attack?" until every mercenary had an ability, A, D, W and Shift+R answered
        // with mana, decks, weapons and hero powers Mercenaries doesn't have, F1 spoke of the hand, hero and mana and
        // never of R, and nothing said when to choose mercenaries from the bench.

        // 0: nothing said in this bench step yet, 1: "choose from your bench" said, 2: "press E when you're ready" said
        private int m_mercBenchPrompt;

        private static bool IsChoosingFromBench()
        {
            var gameState = GameState.Get();
            return gameState != null && gameState.IsActionStep() && gameState.GetActionStepType() == ACTION_STEP_TYPE.LETTUCE_MERCENARY_SELECTION;
        }

        private static int CountFriendlyMercenaries(List<Card> cards)
        {
            int count = 0;
            foreach (var card in cards)
            {
                var entity = card?.GetEntity();
                if (entity != null && entity.IsMercenary() && entity.IsControlledByFriendlySidePlayer())
                {
                    count++;
                }
            }
            return count;
        }

        // How many more mercenaries the game wants from your bench: its own count (LettuceMissionEntity's button text),
        // up to the most that can be in play, if the bench has that many
        private static int MercenariesLeftToChoose()
        {
            var gameState = GameState.Get();
            var player = gameState.GetFriendlySidePlayer();
            var local = gameState.GetLocalSidePlayer();
            if (player == null || local == null)
            {
                return 0;
            }
            int inPlay = CountFriendlyMercenaries(player.GetBattlefieldZone().GetCards());
            int onBench = CountFriendlyMercenaries(player.GetHandZone().GetCards());
            int most = local.GetTag(GAME_TAG.LETTUCE_MAX_IN_PLAY_MERCENARIES);
            return Math.Max(0, Math.Min(inPlay + onBench, most) - inPlay);
        }

        // At the start of a battle, and after a mercenary dies, the game asks for mercenaries from the bench (its button
        // says "0/3 selected", then "Ready"). Said once the game takes input, and again when enough are in play.
        private void AnnounceChoosingFromBenchIfNeeded()
        {
            if (!IsChoosingFromBench() || GameMgr.Get().IsSpectator()) // not the spectator's to choose
            {
                m_mercBenchPrompt = 0;
                return;
            }
            var gameState = GameState.Get();
            if (m_mercBenchPrompt == 2 || !gameState.IsInMainOptionMode() || !gameState.IsFriendlySidePlayerTurn() || gameState.IsResponsePacketBlocked() || m_heldCard != null)
            {
                return;
            }
            int left = MercenariesLeftToChoose();
            if (m_mercBenchPrompt == 0 && left > 0)
            {
                m_mercBenchPrompt = 1;
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CHOOSE_FROM_BENCH", "Choose {0} |4(mercenary,mercenaries) from your bench with {1}", left, AccessibleKey.SEE_PLAYER_HAND));
            }
            else if (m_mercBenchPrompt == 1 && left == 0)
            {
                m_mercBenchPrompt = 2;
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BENCH_DONE", "Mercenaries chosen. Press {0} when you're ready.", AccessibleKey.END_TURN));
            }
        }

        // The zone said when you move into the bench or the mercenaries in play
        private bool TryReadMercenariesZoneName(IZone toZone)
        {
            if (toZone == null || !MercenariesAccessibilityUtils.IsPlayingMercenaries())
            {
                return false;
            }
            string name;
            if (toZone == GetPlayerHand())
            {
                name = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ZONE_BENCH", "Bench");
            }
            else if (toZone == GetPlayerMinions())
            {
                name = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ZONE_MERCENARIES", "Mercenaries");
            }
            else if (toZone == GetOpponentMinions())
            {
                name = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ZONE_OPPONENT_MERCENARIES", "Opponent's mercenaries");
            }
            else
            {
                return false;
            }
            AccessibilityMgr.Output(this, name);
            return true;
        }

        // C, B and G with nothing there, and Shift+R, W and Shift+W: true when the key was answered here
        private bool HandleMercenariesZoneKeys(bool minionsAndHeroesOnly)
        {
            if (!MercenariesAccessibilityUtils.IsPlayingMercenaries())
            {
                return false;
            }
            // With mercenaries there, the traditional keys go to them (the zone's name is TryReadMercenariesZoneName's)
            string text = null;
            if (AccessibleKey.SEE_PLAYER_HAND.IsPressed() && !minionsAndHeroesOnly && GetPlayerHand().GetCardCount() == 0)
            {
                text = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BENCH_EMPTY", "Your bench is empty");
            }
            else if (AccessibleKey.SEE_PLAYER_MINIONS.IsPressed() && GetPlayerMinions().GetCardCount() == 0)
            {
                text = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NONE_IN_PLAY", "You have no mercenaries in play");
            }
            else if (AccessibleKey.SEE_OPPONENT_MINIONS.IsPressed() && GetOpponentMinions().GetCardCount() == 0)
            {
                text = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_OPPONENT_NONE_IN_PLAY", "Your opponent has no mercenaries in play");
            }
            else if (IsSeeOpponentHeroPowerPressed())
            {
                text = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_HERO_POWERS", "No hero powers in Mercenaries. Read an enemy with {0} to hear which ability it will use.", AccessibleKey.SEE_OPPONENT_MINIONS);
            }
            else if (AccessibleKey.SEE_PLAYER_WEAPON.IsPressed() || AccessibleKey.SEE_OPPONENT_WEAPON.IsPressed())
            {
                text = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_WEAPONS", "No weapons in Mercenaries");
            }
            if (text == null)
            {
                return false;
            }
            AccessibilityMgr.Output(this, text);
            return true;
        }

        // A, Shift+A, D, Shift+D and Shift+C: true when the key was answered here
        private bool HandleMercenariesStatusKeys()
        {
            if (!MercenariesAccessibilityUtils.IsPlayingMercenaries())
            {
                return false;
            }
            string text;
            if (AccessibleKey.SEE_PLAYER_MANA.IsPressed() || AccessibleKey.SEE_OPPONENT_MANA.IsPressed())
            {
                text = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_MANA", "No mana in Mercenaries");
            }
            else if (AccessibleKey.SEE_PLAYER_DECK.IsPressed() || AccessibleKey.SEE_OPPONENT_DECK.IsPressed())
            {
                text = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_DECKS", "No decks in Mercenaries");
            }
            else if (AccessibleKey.SEE_OPPONENT_HAND.IsPressed())
            {
                int benched = GameState.Get().GetOpposingSidePlayer().GetHandZone().GetCardCount();
                text = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_OPPONENT_BENCH", "Opponent's bench. {0} |4(mercenary,mercenaries)", benched);
            }
            else
            {
                return false;
            }
            AccessibilityMgr.Output(this, text);
            return true;
        }

        // E before everything is done: what's left (null outside Mercenaries)
        private string GetMercenariesEndTurnQuestion()
        {
            if (!MercenariesAccessibilityUtils.IsPlayingMercenaries())
            {
                return null;
            }
            if (IsChoosingFromBench())
            {
                return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_QUERY_END_TURN_BENCH", "You can still play mercenaries from your bench. Are you sure?");
            }
            foreach (var card in GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetCards())
            {
                if (IsMercenaryNeedingAbility(card?.GetEntity()))
                {
                    return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_QUERY_END_TURN_ABILITIES", "Some mercenaries have no ability chosen. Are you sure?");
                }
            }
            return LocalizationUtils.Get(LocalizationKey.GAMEPLAY_QUERY_END_TURN_WHEN_VALID_PLAYS);
        }

        // F1 on your turn in a Mercenaries battle
        private string GetMercenariesMainOptionHelp()
        {
            var gameState = GameState.Get();
            var player = gameState.GetFriendlySidePlayer();
            bool choosingFromBench = IsChoosingFromBench();
            bool hasOptions = PlayerHasValidOptions();
            string endTurn = choosingFromBench
                ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_READY_HELP", "Press {0} when you're ready", AccessibleKey.END_TURN)
                : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_FIGHT_HELP", "Press {0} to fight", AccessibleKey.END_TURN);

            // On the open abilities: a Discover's help, then what's different here (9 December 2026)
            bool abilitiesOpen = IsMercenariesChoiceOpen();
            if (abilitiesOpen && IsInsideMercenariesChoice())
            {
                var choice = new List<string> { GetOrNarrateHelpSpeech(AccessibleSpeech.GAMEPLAY_CHOICE_MODE_HELP) };
                if (IsChosenFriendlyAbility(m_cardBeingRead.GetCard()?.GetEntity()))
                {
                    choice.Add(CancelAbilityHelp());
                }
                choice.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BACK_TO_MERCENARY_HELP", "Press {0} to go back to {1}", AccessibleKey.BACK, m_mercAbilitySource.GetName()));
                choice.Add(endTurn);
                return AccessibleSpeechUtils.CombineLines(choice);
            }

            var lines = new List<string>();
            // Abilities set aside to inspect the board: a Discover's help for its hidden cards (Tab comes back)
            if (abilitiesOpen)
            {
                lines.Add(GetHiddenChoiceHelp());
            }
            if (!hasOptions)
            {
                lines.Add(endTurn);
            }
            var entity = m_cardBeingRead?.GetCard()?.GetEntity();
            if (entity != null)
            {
                lines.Add(GetOrNarrateHelpSpeech(AccessibleSpeech.GAMEPLAY_READ_CARD_HELP));
                if (IsChosenFriendlyAbility(entity))
                {
                    lines.Add(CancelAbilityHelp());
                }
                else if (entity.IsLettuceAbility() && gameState.IsValidOption(entity))
                {
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CHOOSE_ABILITY_HELP", "Press {0} to choose this ability", AccessibleKey.CONFIRM));
                }
                else if (entity.IsMercenary() && entity.IsControlledByFriendlySidePlayer() && entity.GetZone() == TAG_ZONE.HAND && choosingFromBench)
                {
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PLAY_MERCENARY_HELP", "Press {0} to play this mercenary", AccessibleKey.CONFIRM));
                }
                else if (entity.IsMercenary() && entity.IsControlledByFriendlySidePlayer() && entity.GetZone() == TAG_ZONE.PLAY && !choosingFromBench)
                {
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_OPEN_ABILITIES_HELP", "Press {0} to choose its ability", AccessibleKey.CONFIRM));
                }
            }
            if (hasOptions && !abilitiesOpen) // with abilities open, Tab goes back to them
            {
                lines.Add(GetOrNarrateHelpSpeech(AccessibleSpeech.GAMEPLAY_SEE_VALID_OPTIONS));
            }
            if (player.GetHandZone().GetCardCount() > 0)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SEE_BENCH_HELP", "Press {0} to look at your bench", AccessibleKey.SEE_PLAYER_HAND));
            }
            if (player.GetBattlefieldZone().GetCardCount() > 0)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SEE_MERCENARIES_HELP", "Press {0} to look at your mercenaries", AccessibleKey.SEE_PLAYER_MINIONS));
            }
            if (!choosingFromBench)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SEE_ABILITIES_HELP", "Press {0} to go to the open abilities", AccessibleKey.SEE_PLAYER_HERO_POWER));
            }
            if (gameState.GetOpposingSidePlayer().GetBattlefieldZone().GetCardCount() > 0)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SEE_OPPONENT_MERCENARIES_HELP", "Press {0} to look at your opponent's mercenaries", AccessibleKey.SEE_OPPONENT_MINIONS));
            }
            lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COUNT_OPPONENT_BENCH_HELP", "Press {0} to count your opponent's bench", AccessibleKey.SEE_OPPONENT_HAND));
            if (hasOptions)
            {
                lines.Add(endTurn);
            }
            lines.Add(GetOrNarrateHelpSpeech(AccessibleSpeech.GAMEPLAY_OPEN_HISTORY_LOG_HELP));
            return AccessibleSpeechUtils.CombineLines(lines);
        }

        // F1 while placing a mercenary from the bench
        private string GetMercenariesSummoningHelp()
        {
            return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PLAY_MERCENARY_HELP", "Press {0} to play this mercenary", AccessibleKey.CONFIRM);
        }
    }
}
