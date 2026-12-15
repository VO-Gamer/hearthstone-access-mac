using Assets;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;
using static Accessibility.AccessibleSpeechUtils;

namespace Accessibility
{
    class AccessiblePlayDescriber
    {
        private static AccessiblePlayDescriber s_AccessiblePlayDescriber;

        private HashSet<PowerTaskList> m_describedTaskLists = new HashSet<PowerTaskList>();
        private readonly HashSet<PowerTaskList> m_reportedAddOnPlays = new HashSet<PowerTaskList>();

        private int m_pendingReadings;

        private AccessiblePlayDescriber() { }

        internal static AccessiblePlayDescriber Get()
        {
            if (s_AccessiblePlayDescriber == null)
            {
                s_AccessiblePlayDescriber = new AccessiblePlayDescriber();
            }

            return s_AccessiblePlayDescriber;
        }

        internal void Reset()
        {
            m_describedTaskLists.Clear();
            m_reportedAddOnPlays.Clear();
        }

        private bool ShouldCalloutTrigger(Entity entity)
        {
            if (entity == null)
            {
                return false;
            }

            if (entity.IsHero())
            {
                return false; // Don't think we need this since it just seems to be mission events
            }

            if (entity.IsCharacter() || entity.IsWeapon() || entity.IsSecret() || entity.IsQuest() || entity.IsQuestline() || entity.IsSideQuest() || entity.IsHeroPower())
            {
                return true;
            }

            return false;
        }

		private bool ShouldOutputTrigger(Entity card)
		{
            if (!AccessibleGameplayUtils.IsPlayingBattlegrounds())
			{
                return true;
			}

            // Battlegrounds exceptions
            if (card.IsHeroPower() && AccessibleGameplayUtils.IsInBattlegroundsShopPhase())
			{
                return false;
			}

            return true;
		}

        internal string OnCardTriggered(PowerTaskList taskList)
        {
            var card = taskList.GetSourceEntity()?.CloneForAccessibility();

            if (card == null || m_describedTaskLists.Contains(taskList) || card.IsGame()) // Passive treasures in duels are revealed as part of a game entity trigger.
            {
                return null;
            }

            m_describedTaskLists.Add(taskList);

            // Some triggers (e.g. Battlegrounds Hero Powers in shop phase) are annoying
            if (!ShouldOutputTrigger(card))
			{
                return null;
			}

            if (ShouldShowTriggeredBigCard(card, taskList))
            {
                return GetBigCardTriggeredText(card);
            }

            if (!ShouldCalloutTrigger(card))
            {
                return null;
            }

            var fullCardName = AccessibleSpeechUtils.GetFullNameInZone(card);

            // Not really a play but the card itself may be useful if the player wants to read it
            var play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_CARD_IN_ZONE_TRIGGERED, fullCardName);
            return play;
        }

		private bool ShouldShowTriggeredBigCard(Entity card, PowerTaskList taskList)
        {
            if (ClassicGame.ShouldShowTriggeredBigCard(card))
            {
                return true;
            }

            if (card.GetController() != null && card.IsControlledByOpposingSidePlayer())
            {
                // card.GetController() is needed due to potential NPEs in some triggers
                // e.g. Baku the Mooneater
                foreach (var task in taskList.GetTaskList())
                {
                    if (task.IsShowStartOfGameCard())
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        internal string OnCardPlayed(PowerTaskList taskList)
        {
            var card = taskList.GetSourceEntity()?.CloneForAccessibility();
            var blockStart = taskList.GetBlockStart();

            AccessibilityUtils.LogDebug($"OnCardPlayed taskList ID: {taskList.GetId()}");
            var played = taskList.GetSourceEntity();
            if (played != null && !AccessibleGameplayUtils.IsAwayFromOwnBoardIn2v2() && m_reportedAddOnPlays.Add(taskList)) // (2v2: not your ally's game)
            {
                MacAddOns.Each("OnCardPlayed", a => a.OnCardPlayed(played));
            }

            if (card == null || m_describedTaskLists.Contains(taskList))
            {
                return null;
            }

            m_describedTaskLists.Add(taskList);

            if (ClassicGame.ShouldShowPlayedBigCard(card, blockStart))
            {
                var text = GetBigCardPlayedText(card, taskList);

                if (text.Length > 0)
                {
                    return text; // We ignore some things like hero powers
                }
            }

            bool isFriendlySide = card.IsControlledByFriendlySidePlayer();
            var cardName = GetEntityName(card);
            string play;

            if (IsBlacklistedCard(card))
			{
                // e.g. BG cards such as "Drag to Buy, Refresh, etc"
                return null;
			}
            else if (IsCardTrade(taskList))
            {
                if (isFriendlySide)
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_TRADED_CARD, cardName);
                }
                else
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_TRADED_CARD, cardName);
                }
            }
            else if (card.IsMinion())
            {
                if (isFriendlySide)
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_SUMMONED_MINION, cardName);
                }
                else
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_SUMMONED_MINION, cardName);
                }
            }
            else if (card.IsWeapon())
            {
                if (isFriendlySide)
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_EQUIPPED_WEAPON, cardName);
                }
                else
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_EQUIPPED_WEAPON, cardName);
                }
            }
            else if (card.IsHeroPower())
            {
                if (isFriendlySide)
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_USED_HERO_POWER, cardName);
                }
                else
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_USED_HERO_POWER, cardName);
                }
            }
            else if (card.IsSecret())
            {
                if (isFriendlySide)
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_CAST_SECRET, cardName);
                }
                else
                {
                    var cardClass = GameStrings.GetClassName(card.GetClass());
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_CAST_SECRET, cardClass);
                }
                // FIXME: not sure if this won't break
            }
            else
            {
                if (isFriendlySide)
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_PLAYED_CARD, cardName);
                }
                else
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_PLAYED_CARD, cardName);
                }
            }

            return play;
        }

		private bool IsBlacklistedCard(Entity card)
		{
            return AccessibleGameplayUtils.IsBattlegroundsSpecialCard(card);
		}

		private bool IsCardTrade(PowerTaskList taskList)
        {
            if (taskList == null || !taskList.IsOrigin() || !taskList.IsTradeBlock())
            {
                return false;
            }

            var source = taskList.GetSourceEntity();

            if (source == null)
            {
				return false;
            }

            foreach (var task in taskList.GetTaskList())
            {
                if (task.IsCardTrade(source.GetEntityId()))
                {
                    return true;
                }
            }

            return false;
        }

        private string GetBigCardPlayedText(Entity card, PowerTaskList taskList)
        {
            var cardName = GetEntityName(card);
            var cardText = card.GetCardTextBuilder().BuildCardTextInHand(card);
            var isFriendlySide = card.IsControlledByFriendlySidePlayer();
            string play;

            if (IsCardTrade(taskList))
            {
                if (isFriendlySide)
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_TRADED_CARD, cardName);
                }
                else
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_TRADED_CARD, cardName);
                }
            }
            else if (card.IsMinion())
            {
                var atk = card.GetATK();
                var hp = card.GetHealth();

                if (isFriendlySide)
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_SUMMONED_MINION_BIG_CARD, cardName, atk, hp, cardText);
                }
                else
                {
                    if (!AccessibleCardUtils.HasHiddenStats(card))
					{
						play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_SUMMONED_MINION_BIG_CARD, cardName, atk, hp, cardText);
					}
                    else
					{
                        // e.g. BoH Valeera 08 (Silent Shadows)
						play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_SUMMONED_MINION_BIG_CARD, cardName, "", "", cardText);
					}
				}
            }
            else if (card.IsSpell())
            {
                if (isFriendlySide)
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_PLAYED_CARD_BIG_CARD, cardName, cardText);
                }
                else
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_PLAYED_CARD_BIG_CARD, cardName, cardText);
                }
            }
            else if (card.IsHeroPower()) // This is tricky as it would fire after ptldescriber + we probably don't want to repeat this all the time
            {
                // Note: This wasn't being read but I think it's a good idea to do so since they're short anyways and can be read in the animation - experimenting

                if (isFriendlySide)
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_USED_HERO_POWER_BIG_CARD, cardName, cardText);
                }
                else
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_USED_HERO_POWER_BIG_CARD, cardName, cardText);
                }
            }
            else if (card.IsWeapon())
            {
                var atk = card.GetATK();
                var durability = card.GetHealth();

                if (isFriendlySide)
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_EQUIPPED_WEAPON_BIG_CARD, cardName, atk, durability, cardText);
                }
                else
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_EQUIPPED_WEAPON_BIG_CARD, cardName, atk, durability, cardText);
                }
            }
            else if (card.IsSecret())
            {
                if (isFriendlySide)
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_CAST_SECRET_BIG_CARD, cardName, cardText);
                }
                else
                {
                    var cardClass = GameStrings.GetClassName(card.GetClass());
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_CAST_SECRET, cardClass);
                }
            }
            else if (card.GetCardType() == TAG_CARDTYPE.ENCHANTMENT)
            {
                if (isFriendlySide)
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_PLAYED_CARD_BIG_CARD, cardName, cardText);
                }
                else
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_PLAYED_CARD_BIG_CARD, cardName, cardText);
                }
            }
            else if (card.IsLocation())
            {
                var durability = card.GetHealth();
                if (isFriendlySide)
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_PLAYED_LOCATION_BIG_CARD, cardName, durability, cardText);
                }
                else
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_PLAYED_LOCATION_BIG_CARD, cardName, durability, cardText);
                }
            }

            else
            {
                AccLog.Print($"GetBigCardPlayedText unknown type: {card.GetName()} / type = {card.GetCardType()}");
                return "";
            }

            return play;
        }

        private string GetBigCardTriggeredText(Entity card)
        {
            var cardName = GetEntityName(card);
            var cardText = $"{card.GetCardTextBuilder().BuildCardTextInHand(card)}";
            string play;

            if (card.IsControlledByFriendlySidePlayer())
            {
                // This might be the one that shows up for things like random spells and whatnot - confirm this
                play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_CARD_TRIGGERED, cardName);
            }
            else
            {
                play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_CARD_TRIGGERED_BIG_CARD, cardName, cardText);
            }

            return RegisterPlay(play);
        }

        internal void OnBigCardPlayed(PowerTaskList taskList, Entity card)
        {
            if (taskList == null)
            {
                AccessibilityUtils.LogDebug($"OnBigCardPlayed called with null taskList");
            }

            // Note: Splendiferous Whizbang shows its deck with a metadata power as part of its own start of game trigger block, Which is marked as handled when we announce the trigger.
            if (card == null || (taskList != null && m_describedTaskLists.Contains(taskList) && !taskList.IsTriggerBlock()))
            {
                return;
            }

            var text = GetBigCardPlayedText(card, taskList);

            if (text.Length == 0)
            {
                return;
            }

            m_describedTaskLists.Add(taskList);

            AccessibilityUtils.LogDebug("SPSGP Blocking power processor");
            m_pendingReadings++;

            AccessibilityMgr.OutputAndWait(text, null, OnOutputEnd);
            RegisterPlay(text);
        }

        internal void OnBigCardTriggered(PowerTaskList taskList, Entity card)
        {
            if (taskList == null)
            {
                AccessibilityUtils.LogDebug($"OnBigCardTriggered called with null curTaskList - dropping");
            }

            if (card == null || m_describedTaskLists.Contains(taskList))
            {
                return;
            }

            // Some triggers (e.g. Battlegrounds Hero Powers in shop phase) are annoying
            if (!ShouldOutputTrigger(card))
			{
                return;
			}

            var text = GetBigCardTriggeredText(card);

            if (text.Length == 0)
            {
                return;
            }

            m_describedTaskLists.Add(taskList);

            AccessibilityUtils.LogDebug("SPSGP Blocking power processor");
            m_pendingReadings++;

            AccessibilityMgr.OutputAndWait(text, null, OnOutputEnd);
        }

        internal string OnFatigue(PowerTaskList taskList)
        {
            var source = taskList.GetSourceEntity();

            if (source == null)
            {
                AccLog.Print("Fatigue had null source");
                return null;
            }

            var side = source.GetControllerSide();
            string play;

            if (side == Player.Side.FRIENDLY)
            {
                play = LocalizationUtils.Get(LocalizationKey.GAMEPLAY_PLAYER_DREW_CARD_FROM_EMPTY_DECK);
            }
            else
            {
                play = LocalizationUtils.Get(LocalizationKey.GAMEPLAY_OPPONENT_DREW_CARD_FROM_EMPTY_DECK);
            }

            return play;
        }

        internal List<string> OnCardsBurned(List<Entity> burnedCards, PowerTaskList taskList = null)
        {
            var ret = new List<string>();

            // A card that draws from the other player's deck (its text says "opponent's deck"), if one caused this
            Entity stealer = null;
            for (var list = taskList; list != null && stealer == null; list = list.GetParent())
            {
                var source = list.GetSourceEntity(warnIfNull: false);
                var text = source?.GetEntityDef()?.GetCardTextInHand();
                if (text != null && text.IndexOf("opponent's deck", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    stealer = source;
                }
            }

            foreach(var card in burnedCards)
            {
                var cardName = GetEntityName(card);
                string play;

                if (stealer != null && stealer.GetControllerId() != card.GetControllerId())
                {
                    play = stealer.IsControlledByFriendlySidePlayer()
                        ? Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_DREW_FROM_OPPONENTS_DECK_BURNED", "You drew {0} from your opponent's deck, but it burned", cardName)
                        : Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_OPPONENT_DREW_FROM_YOUR_DECK_BURNED", "Your opponent drew {0} from your deck, but it burned", cardName);
                }
                else if (card.IsControlledByFriendlySidePlayer())
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_DREW_CARD_BUT_BURNED, cardName);
                }
                else
                {
                    play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_OPPONENT_DREW_CARD_BUT_BURNED, cardName);
                }

                ret.Add(play);
            }

            return ret;
        }

        internal void OnAttack(PowerTaskList taskList)
        {
            if (AccessibleGameplayUtils.IsPlayingBattlegrounds())
			{
                BattlegroundsOnAttack(taskList);
			}
            else
			{
                NormalOnAttack(taskList);
			}
        }

		internal void BattlegroundsOnAttack(PowerTaskList taskList)
		{
            if (AccessibleGameplayUtils.IsInBattlegroundsCombatPhase())
			{
                if (taskList.GetAttacker().IsHero())
				{
                    AccessiblePowerTaskListDescriber.Get().OnBattlegroundsHeroAttackPhase();
				}
                else if (AccessibleGameplayUtils.ShouldNarrateBattlegroundsAttackPhase())
				{
                    NormalOnAttack(taskList);
				}
			}
            else
			{
                NormalOnAttack(taskList);
			}
		}

		private void NormalOnAttack(PowerTaskList taskList)
		{
            var text = GetAttackText(taskList);

            if (text != null)
            {
                AccessibilityMgr.OutputAndWait(text, null, OnOutputEnd);
            }
		}

		internal string GetAttackText(PowerTaskList taskList)
        {
            if (m_describedTaskLists.Contains(taskList))
            {
                return null;
            }

            m_describedTaskLists.Add(taskList);

            var attacker = taskList.GetAttacker();
            var defender = taskList.GetDefender();
            var proposedDefender = taskList.GetProposedDefender();

            // Attack blocks can arrive without both sides known (e.g. the attacker died first, or game modes without heroes)
            if (attacker == null || defender == null)
            {
                return null;
            }

            if (AccessibleGameplayUtils.IsPlayingBattlegrounds() &&
                (attacker.IsHero() || !AccessibleGameplayUtils.ShouldNarrateBattlegroundsAttackPhase()))
            {
                return null;
            }

            string play;

            if (proposedDefender != null && proposedDefender.GetEntityId() != defender.GetEntityId())
            {
                var attackerName = GetFullNameInZone(attacker);
                var proposedDefenderName = GetFullNameInZone(proposedDefender);
                var defenderName = GetFullNameInZone(defender);

                play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_ENTITY_ATTACKED_OTHER, attackerName, proposedDefenderName, defenderName);
            }
            else
            {
                var attackerName = GetFullNameInZone(attacker);
                var defenderName = GetFullNameInZone(defender);

                play = LocalizationUtils.Format(LocalizationKey.GAMEPLAY_ENTITY_ATTACKED, attackerName, defenderName);
            }

            return RegisterPlay(play);
        }

        private void OnOutputEnd()
        {
            AccessibilityUtils.LogDebug("SPSGP Unblocking power processor");
            m_pendingReadings--;
        }

        public bool IsBusy()
        {
            return m_pendingReadings > 0;
        }

        // History stuff
        private string RegisterPlay(string action)
        {
            AccessibleHistoryMgr.Get().AddEntry(action);
            return action;
        }
    }
}
