using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Accessibility
{
    class AccessibleSpeechUtils
    {
        internal static string GetFullName(Entity entity)
        {
            if (entity.IsControlledByFriendlySidePlayer())
            {
                return LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_PLAYER_ENTITY_FULL_NAME, GetName(entity));
            }
            else
            {
                return GetFullNameForOpponent(entity);
            }
        }

		private static string GetFullNameForOpponent(Entity entity)
		{
            var key = AccessibleGameplayUtils.IsInBattlegroundsShopPhase() ? LocalizationKey.BATTLEGROUNDS_GAMEPLAY_DIFF_BARTENDER_ENTITY_FULL_NAME : LocalizationKey.GAMEPLAY_DIFF_OPPONENT_ENTITY_FULL_NAME;
			return LocalizationUtils.Format(key, GetName(entity));
		}

		internal static string GetFullNameInZone(Entity entity)
        {
            if (entity.GetZone() == TAG_ZONE.GRAVEYARD ||
                entity.GetZone() == TAG_ZONE.INVALID ||
                entity.GetZone() == TAG_ZONE.REMOVEDFROMGAME ||
                entity.GetZone() == TAG_ZONE.SETASIDE)
            {
                return GetFullName(entity);
            }

            var entitiesInZone = new List<Entity>();

            foreach (var card in entity.GetCard().GetZone()?.GetCards())
            {
                entitiesInZone.Add(card.GetEntity());
            }

            return GetFullNameInList(entity, entitiesInZone);
        }

        internal static string GetFullNameInList(Entity entity, List<Entity> entitiesInZone)
        {
            // TODO: entities are not necessarily in the same zone so there may be cases where this is confusing.. e.g. your X (in your hand) and your X (in your battlefield) did Y
            // Haven't really run into anything yet so keeping it like this for now

            int entityNum = 0;
            int entityCount = 0;

            foreach(var ent in entitiesInZone)
            {
                if (GetFullName(ent).Equals(GetFullName(entity)))
                {
                    entityCount++;
                }

                if (ent.GetEntityId() == entity.GetEntityId())
                {
                    entityNum = entityCount;
                }
            }

            if (entityCount <= 1)
            {
                return GetFullName(entity);
            }
            else
            {
                var order = LocalizationUtils.GetOrdinalNumber(entityNum);
                var entityName = GetName(entity);

                if (entity.IsControlledByFriendlySidePlayer())
                {
                    return LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_PLAYER_ENTITY_FULL_NAME_IN_LIST, order, entityName);
                }
                else
                {
                    return GetFullNameInListForOpponent(order, entityName);
                }
            }
        }

        // "your second X" / "your opponent's second X", for telling apart things with the same name
        internal static string GetOrdinalFullName(Entity entity, int number)
        {
            var order = LocalizationUtils.GetOrdinalNumber(number);
            var entityName = GetName(entity);
            return entity.IsControlledByFriendlySidePlayer()
                ? LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_PLAYER_ENTITY_FULL_NAME_IN_LIST, order, entityName)
                : GetFullNameInListForOpponent(order, entityName);
        }

		private static string GetFullNameInListForOpponent(string order, string entityName)
		{
            var key = AccessibleGameplayUtils.IsInBattlegroundsShopPhase() ? LocalizationKey.BATTLEGROUNDS_GAMEPLAY_DIFF_BARTENDER_ENTITY_FULL_NAME_IN_LIST : LocalizationKey.GAMEPLAY_DIFF_OPPONENT_ENTITY_FULL_NAME_IN_LIST;
			return LocalizationUtils.Format(key, order, entityName);
		}

		internal static string GetName(Entity entity)
        {
            if (entity.IsHero() && !GameState.Get().IsMulliganManagerActive()) // Speak the actual name in mulligan for BG Duos
            {
                return GameStrings.GetCardTypeName(entity.GetCardType());
            }
            else if (entity.IsHeroPower())
            {
                return GameStrings.GetCardTypeName(entity.GetCardType());
            }
            else if (entity.GetCardType() == TAG_CARDTYPE.INVALID)
            {
                return LocalizedText.GLOBAL_CARD;
            }
            else
			{
                return GetEntityName(entity);
			}
        }

		internal static string GetEntityName(Entity entity)
		{
            if (AccessibleGameplayUtils.IsPlayingBattlegrounds())
            {
                return AccessibleCardUtils.GetInGameEntityNameWithPremium(entity);
            }
            else
            {
                return SpokenName(entity);
            }
		}

        // A Mercenaries ability's card name ends in its tier ("Crusader's Blow 1"); said without it (new in the rewrite)
        internal static string SpokenName(Entity entity)
        {
            var name = entity?.GetName();
            if (name != null && (entity.IsLettuceAbility() || entity.IsLettuceEquipment()))
            {
                name = System.Text.RegularExpressions.Regex.Replace(name, @"\s+\d+$", "");
            }
            return name;
        }

		internal static string GetNames(List<Card> cards)
        {
            // Mostly used for mulligan (cards only i.e. no heroes)
            var nameCounts = new Dictionary<string, int>();
            var orderedCardNames = new List<string>(); // Could just create an insertion-order dictionary but whatever

            foreach (var card in cards)
            {
                // Note: Have to clone the entity here because of dropped mulligan cards which are hidden by the time this is called.
                var cardName = GetEntityName(card.GetEntity().CloneForAccessibility());

                if (nameCounts.ContainsKey(cardName))
                {
                    nameCounts[cardName]++;
                }
                else
                {
                    nameCounts.Add(cardName, 1);
                    orderedCardNames.Add(cardName);
                }
            }

            return HumanizeNames(orderedCardNames, nameCounts);
        }

        internal static string FormatZoneMovementText(List<string> cards, LocalizationKey singularKey, LocalizationKey pluralKey)
		{
            if (cards.Count == 0)
			{
                return null;
			}

            if (cards.Count == 1)
            {
                return LocalizationUtils.Format(singularKey, cards[0]);
            }
            else
            {
                var counts = new Dictionary<string, int>();
                foreach (var card in cards)
                {
                    if (!counts.ContainsKey(card))
                    {
                        counts.Add(card, 1);
                    }
                    else
                    {
                        counts[card]++;
                    }
                }

                var cardNames = HumanizeNames(cards, counts);

                return LocalizationUtils.Format(pluralKey, cardNames);
            }
		}

        internal static string HumanizeNames(List<string> orderedNames, Dictionary<string, int> nameCounts)
        {
            var separator = LocalizationUtils.Get(LocalizationKey.FORMATTING_LIST_SEPARATOR);
            var finalSeparator = LocalizationUtils.Get(LocalizationKey.FORMATTING_LIST_FINAL_SEPARATOR);
            var cardString = LocalizationUtils.Get(LocalizationKey.GLOBAL_CARD);
            var cardStringPlural = LocalizationUtils.Get(LocalizationKey.GLOBAL_CARD_PLURAL);

            var sb = new StringBuilder();
            int idx = 0;

            orderedNames = GetDistinct(orderedNames);

            foreach(var name in orderedNames)
            {
                if (idx > 0)
                {
                    if (idx < orderedNames.Count - 1)
                    {
                        sb.Append($"{separator} ");
                    }
                    else
                    {
						sb.Append($" {finalSeparator} ");
					}
				}

                var curNameCount = nameCounts[name];

                if (curNameCount > 1)
                {
                    if(name.Equals(cardString)) sb.Append(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES, curNameCount, cardStringPlural));
                    else sb.Append(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES, curNameCount, name));
                }
                else
                {
                    if( name.Equals(cardString))                    sb.Append(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES, curNameCount,  name));
                    // Rewrite fix: without a count the template left a leading space ("You drew  Sprint")
                    else sb.Append(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_DIFF_MULTIPLE_ENTITIES, "",  name).TrimStart());
                }

                idx++;
            }

            return sb.ToString();
        }

        private static List<string> GetDistinct(List<string> elems)
        {
            var ret = new List<string>();
            var handled = new HashSet<string>();

            foreach(var elem in elems)
            {
                if (!handled.Contains(elem))
                {
                    ret.Add(elem);
                    handled.Add(elem);
                }
            }

            return ret;
        }

        public static string HumanizeList(IReadOnlyList<string> list)
        {
            var separator = LocalizationUtils.Get(LocalizationKey.FORMATTING_LIST_SEPARATOR);
            var finalSeparator = LocalizationUtils.Get(LocalizationKey.FORMATTING_LIST_FINAL_SEPARATOR);

            if (list.Count == 0)
            {
                return "";
            }

            if (list.Count == 1)
            {
                return list[0];
            }
            else
            {
                var sb = new StringBuilder();

                for (int i = 0; i < list.Count - 1; i++)
                {
                    if (i != 0)
                    {
                        sb.Append($"{separator} ");
                    }

                    sb.Append(list[i]);
                }

                sb.Append($" {finalSeparator} ");
                sb.Append(list[list.Count - 1]);

                return sb.ToString();
            }
        }

        internal static string CombineLines(List<string> lines)
        {
            var sentenceEndingChars = LocalizationUtils.Get(LocalizationKey.FORMATTING_SENTENCE_ENDING_CHARACTERS);
            var period = LocalizationUtils.Get(LocalizationKey.FORMATTING_PERIOD);
            var sb = new StringBuilder();

            foreach (var line in lines)
            {
                if (line.Length == 0)
                {
                    continue;
                }

                if (sb.Length > 0)
                {
                    if (sentenceEndingChars.IndexOf(sb[sb.Length - 1]) < 0)
                    {
                        sb.Append(period);
                    }

                    sb.Append(" ");
                }

                sb.Append(line);
            }

            return sb.ToString();
        }

        internal static string CombineSentences(string a, string b)
        {
            var sentenceEndingChars = LocalizationUtils.Get(LocalizationKey.FORMATTING_SENTENCE_ENDING_CHARACTERS);
            var period = LocalizationUtils.Get(LocalizationKey.FORMATTING_PERIOD);

            if (a.Length == 0)
            {
                return b;
            }
            else if (b.Length == 0)
            {
                return a;
            }

            var lastAChar = a[a.Length - 1];
            if (sentenceEndingChars.IndexOf(lastAChar) >= 0)
            {
                return $"{a} {b}";
            }
            else
            {
                return $"{a}{period} {b}";
            }
        }

        internal static string CombineWordsWithComma(string a, string b)
        {
            return $"{a} ; {b}";
        }

        internal static string CombineWordsWithColon(string a, string b)
        {
            return $"{a}: {b}";
        }
    }
}
