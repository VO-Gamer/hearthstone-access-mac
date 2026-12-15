using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Accessibility
{
    public class BattlegroundsCardEffectInterpreter
    {
        private static HashSet<string> s_relevantAvengerCards = new HashSet<string>() {
			"BG21_009", "BG21_009_G", "BG21_030", "BG21_030_G", "BG21_031", "BG21_031_G",
			"BG22_HERO_002_Buddy", "BG22_HERO_002_Buddy_G", "BG22_HERO_003_Buddy", "BG22_HERO_003_Buddy_G",
			"BG22_HERO_002p", "BG22_HERO_003p"
		};

		private static HashSet<string> s_relevantTriggerCards = new HashSet<string>()
		{
			"BGS_110", "BGS_111", "BGS_204", "BG21_024", "BG21_024_G", "BG20_HERO_100_Buddy", "BG20_HERO_100_Buddy_G", "BG22_HERO_305_Buddy", "BG22_HERO_305_Buddy_G",
			"BG20_HERO_100p",
			"BG24_708", "BG24_708_G", "BG24_300", "BG24_300_G"
		};

		private static HashSet<string> s_tarecgosas = new HashSet<string>()
		{
			"BG21_015", "BG21_015_G",
		};

		private static HashSet<string> s_nonRelevantCards = new HashSet<string>()
		{
			"BG24_Reward_113"
		};

		// Used by regression tests only
		internal static bool AreAllBGCardsAccountedFor(HashSet<string> cardIdsWithPermanentlyEffects)
		{
			var superSet = new HashSet<string>();
			foreach (var elem in s_relevantAvengerCards) superSet.Add(elem);
			foreach (var elem in s_relevantTriggerCards) superSet.Add(elem);
			foreach (var elem in s_tarecgosas) superSet.Add(elem);
			foreach (var elem in s_nonRelevantCards) superSet.Add(elem);

			var ret = true;

			foreach (var cardId in cardIdsWithPermanentlyEffects)
			{
				if (!superSet.Contains(cardId))
				{
					ret = false;
					AccessibilityUtils.LogDebug($"Found unhandled BG cardID with permanently effect: {cardId}");
				}
			}

			foreach (var cardId in superSet)
			{
				if (!cardIdsWithPermanentlyEffects.Contains(cardId))
				{
					ret = false;
					AccessibilityUtils.LogDebug($"Found outdated BG cardID with permanently effect (no longer needed): {cardId}");
				}
			}

			return ret;
		}

		internal static bool ShouldOutputStateDiff(PowerTaskList taskList, AccessibleInGameState before, AccessibleInGameState after)
		{
			if (!IsFriendlyPlayerTriggerEffect(taskList))
			{
				return false;
			}

			var sourceEntityId = taskList.GetSourceEntity().GetEntityId();
			var sourceEntityCardId = taskList.GetSourceEntity().GetCardId();

			// Not all minions trigger in the same task as their underlying effects e.g. BG buddies trigger in a previous task
			if (s_relevantAvengerCards.Contains(sourceEntityCardId) && HasAvengeTriggered(before, after, sourceEntityId))
			{
				return true;
			}

			return s_relevantTriggerCards.Contains(sourceEntityCardId);
		}

		private static bool HasAvengeTriggered(AccessibleInGameState before, AccessibleInGameState after, int entityId)
		{
			var beforeEntity = before.GetEntity(entityId);
			var afterEntity = after.GetEntity(entityId);

			if (beforeEntity == null || afterEntity == null )
			{
				return false;
			}

			var avengeTotal = afterEntity.GetTag(GAME_TAG.SCORE_VALUE_1);

			var beforeCurAvenge = beforeEntity.GetTag(GAME_TAG.SCORE_VALUE_2);
			var afterCurAvenge = afterEntity.GetTag(GAME_TAG.SCORE_VALUE_2);

			if (afterCurAvenge > 0 && afterCurAvenge == avengeTotal)
			{
				// Note: The actual trigger will come after
				// The order is SCORE_VALUE_2 set to SCORE_VALUE_1 and in a future task list SCORE_VALUE_2 set to 0
				return true;
			}
			else if (afterCurAvenge == 0 && beforeCurAvenge == avengeTotal)
			{
				// We're in the task that actually applies the effects on the other minions
				return true;
			}

			return false;
		}

		private static bool IsFriendlyPlayerTriggerEffect(PowerTaskList taskList)
		{
			if (taskList == null)
			{
				return false;
			}

			if (!taskList.IsTriggerBlock())
			{
				return false;
			}

			var sourceEntity = taskList.GetSourceEntity();

			if (sourceEntity == null)
			{
				return false;
			}

			if (!sourceEntity.IsControlledByFriendlySidePlayer())
			{
				// Don't output opponent buffs to reduce noise since not all would always be that interesting
				// Could be useful for Tarecgosas and SI:Sefins maybe in a 1v1 scenario at the end of the game but we'll wait for feedback
				return false;
			}

			return true;
		}

		internal static List<string> GetTarecgosaDiffs(PowerTaskList taskList, AccessibleInGameState prevState, AccessibleInGameState newState, AccessibleInGameState stateAtStartOfCombatPhase)
		{
			var ret = new List<string>();

			if (!IsFriendlyPlayerTriggerEffect(taskList))
			{
				return ret;
			}

			if (AccessibleInGameState.WasAnyPlayerMinionBuffedOrDebuffed(prevState, newState, s_tarecgosas))
			{
				var tarecgosasAfter = GetTarecgosas(newState);
				var tarecgosasBefore = GetTarecgosas(prevState);
				var tarecgosasAtStartOfCombatPhase = GetTarecgosas(stateAtStartOfCombatPhase);

				var tarecgosaLines = GetTarecgosaLines(tarecgosasAtStartOfCombatPhase, tarecgosasBefore, tarecgosasAfter);

				if (tarecgosaLines.Count > 0)
				{
					var triggerSource = AccessibleSpeechUtils.GetEntityName(taskList.GetSourceEntity());

					ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAYER_CARD_TRIGGERED, triggerSource));
					ret.AddRange(tarecgosaLines);
				}
			}

			return ret;
		}

		private static List<string> GetTarecgosaLines(List<Entity> tarecgosasAtStartOfCombatPhase, List<Entity> tarecgosasBefore, List<Entity> tarecgosasAfter)
		{
			var ret = new List<string>();

			var socTarecgosasById = new Dictionary<int, Entity>();
			var beforeTarecgosasById = new Dictionary<int, Entity>();

			tarecgosasAtStartOfCombatPhase.ForEach(t => socTarecgosasById.Add(t.GetEntityId(), t));
			tarecgosasBefore.ForEach(t => beforeTarecgosasById.Add(t.GetEntityId(), t));

			foreach(var tarecgosa in tarecgosasAfter)
			{
				var entityId = tarecgosa.GetEntityId();

				if (socTarecgosasById.ContainsKey(entityId) && beforeTarecgosasById.ContainsKey(entityId))
				{
					var diff = GetTarecgosaDiff(socTarecgosasById[entityId], beforeTarecgosasById[entityId], tarecgosa);

					if (diff != null && diff.Length > 0)
					{
						var tarecgosaName = AccessibleSpeechUtils.GetFullNameInZone(tarecgosa);
						ret.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_SPEECHES_FORMAT, tarecgosaName, diff));
					}
				}
			}

			return ret;
		}

		private static string GetTarecgosaDiff(Entity soc, Entity before, Entity after)
		{
			var lines = new List<string>();

			if (after.GetCurrentHealth() <= 0)
			{
				return null;
			}

			if (HasTransformed(before, after))
			{
				// Normal to Golden Tarecgosas would be covered by this
				lines.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_TRANSFORMED, AccessibleSpeechUtils.GetEntityName(after)));
				return AccessibleSpeechUtils.HumanizeList(lines);
			}

			var gainedDescriptions = new List<string>();

			// Effects
			var gainedDivineShield = after.HasDivineShield() && !before.HasDivineShield() && !before.HasDivineShield();
			var gainedWindfury = after.HasWindfury() && !before.HasWindfury() && !before.HasWindfury();
			var gainedTaunt = after.HasTaunt() && !before.HasTaunt() && !soc.HasTaunt();
			var gainedReborn = after.HasReborn() && !before.HasReborn() && !soc.HasReborn();
			var becamePoisonous = after.IsPoisonous() && !before.IsPoisonous() && !before.IsPoisonous();
			// TODO: Think about deathrattles as those would be considerably harder (does N'Zoth's fish become permanent?)

			if (gainedDivineShield) gainedDescriptions.Add(LocalizedText.GLOBAL_DIVINE_SHIELD);
			if (gainedWindfury) gainedDescriptions.Add(LocalizedText.GLOBAL_WINDFURY);
			if (gainedTaunt) gainedDescriptions.Add(LocalizedText.GLOBAL_TAUNT);
			if (gainedReborn) gainedDescriptions.Add(LocalizedText.GLOBAL_REBORN);
			if (becamePoisonous) lines.Add(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_DIFF_ENTITY_BECAME_POISONOUS));

			// Stats
			var atkDiff = after.GetATK() - before.GetATK();
			var healthDiff = after.GetHealth() - before.GetHealth();

			if (atkDiff > 0) gainedDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_N_ATTACK, atkDiff));
			if (healthDiff > 0) gainedDescriptions.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_N_HEALTH, healthDiff));

			// Group everything together
			var groupedGainedDescriptions = AccessibleSpeechUtils.HumanizeList(gainedDescriptions);

			if (groupedGainedDescriptions.Length > 0)
			{
				lines.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_ENTITY_GAINED_STATS, groupedGainedDescriptions));
			}

			return AccessibleSpeechUtils.HumanizeList(lines);
		}

		private static bool HasTransformed(Entity before, Entity after)
		{
			if (before == null || after == null)
			{
				return false;
			}

			var beforeName = AccessibleSpeechUtils.GetEntityName(before);
			var afterName = AccessibleSpeechUtils.GetEntityName(after);

			return !beforeName.Equals(afterName);
		}

		private static List<Entity> GetTarecgosas(AccessibleInGameState state)
		{
			var ret = new List<Entity>();

			foreach(var minion in state.GetPlayerMinions())
			{
				if (IsTarecgosa(minion))
				{
					ret.Add(minion);
				}
			}

			return ret;
		}

		private static bool IsTarecgosa(Entity minion)
		{
			if (minion == null)
			{
				return false;
			}

			return s_tarecgosas.Contains(minion.GetCardId());
		}
	}
}
