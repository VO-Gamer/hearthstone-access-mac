using System;
using System.Collections.Generic;

namespace Accessibility
{
    class AccessibleCardUtils
    {
        internal static string GetType(TAG_CARDTYPE type)
        {
            return GameStrings.GetCardTypeName(type);
        }

        internal static string GetRarity(EntityDef entityDef)
        {
            if (entityDef.IsElite())
            {
                // All elite cards are legendary at the moment. Legendary cards like Cairne Bloodhoof are elite but have their rarity set to invalid for some reason
                return GameStrings.GetRarityText(TAG_RARITY.LEGENDARY);
            }

            var rarity = entityDef.GetRarity();

            if (rarity == TAG_RARITY.INVALID || rarity == TAG_RARITY.FREE)
            {
                return "";
            }

            return GameStrings.GetRarityText(rarity);
        }

        internal static string GetSet(EntityDef entityDef)
        {
            return GameStrings.GetCardSetNameShortened(entityDef.GetCardSet());
        }

        internal static List<string> GetLinesForNormalEntityDef(EntityDef entityDef, TAG_PREMIUM premiumType, string className = null, bool readOwned = false, int numCopies = 0)
        {
            var ret = new List<string>();

            ret.Add(GetNameWithPremium(entityDef.GetName(), premiumType)); // Golden/Diamond/Signature edition

            if (readOwned)
            {
                AddOwnedLine(ret, numCopies);
            }

            if (className != null)
            {
                ret.Add(className); // We don't always want to show the class name but it's useful sometimes e.g. pack opening
            }

            ret.Add(GetCardCost(entityDef.GetCost())); // x mana
            AddLineIfExists(GetRunes(entityDef), ret);

            AddLineIfExists(GetResourcesForEntityDef(entityDef), ret); // Resources
            AddLineIfExists(entityDef.GetCardTextInHand(), ret); // Description
            AddLineIfExists(entityDef.GetRaceText(), ret); // Race or spell school
            AddLineIfExists(GetFaction(entityDef), ret); // Starcraft factions

            ret.Add(GetType(entityDef.GetCardType())); // Weapon, spell, etc.

            AddLineIfExists(GetRarity(entityDef), ret); // Legendary, elite, etc.

            return ret;
        }

        internal static void AddOwnedLine(List<string> lines, int numCopies)
        {
            if (numCopies > 0)
            {
                lines.Add(GameStrings.Get("GLUE_COLLECTION_MANAGER_SEARCH_OWNED"));
            }
            else
            {
                lines.Add(GameStrings.Get("GLUE_COLLECTION_MANAGER_SEARCH_MISSING"));
            }
        }

        internal static void AddLineIfExists(string line, List<string> lines)
        {
            if (line == null || line.Length == 0)
            {
                return;
            }

            lines.Add(line);
        }

        internal static string GetResourcesForEntityDef(EntityDef entityDef)
        {
            if (entityDef.GetCardType() == TAG_CARDTYPE.MINION)
            {
                return LocalizationUtils.Format(LocalizationKey.READ_CARD_ATK_HEALTH, entityDef.GetATK(), entityDef.GetHealth());
            }
            else if (entityDef.GetCardType() == TAG_CARDTYPE.WEAPON)
            {
                return LocalizationUtils.Format(LocalizationKey.READ_CARD_ATK_DURABILITY, entityDef.GetATK(), entityDef.GetHealth());
            }
            else if (entityDef.GetCardType() == TAG_CARDTYPE.LOCATION)
            {
                // This is internally tracked as health, but most game literature refers to it as durability so we do too
                return LocalizationUtils.Format(LocalizationKey.READ_CARD_DURABILITY, entityDef.GetHealth());
            }
            else if (entityDef.GetCardType() == TAG_CARDTYPE.HERO)
            {
                var atk = entityDef.GetATK();
                var hp = entityDef.GetHealth();
                var armor = entityDef.GetArmor();

                var stats = new List<string>();

                if (atk > 0)
                {
                    stats.Add(LocalizationUtils.Format(LocalizationKey.READ_HERO_CARD_ATK, atk));
                }
                if (armor > 0)
                {
                    stats.Add(LocalizationUtils.Format(LocalizationKey.READ_HERO_CARD_ARMOR, armor));
                }

                stats.Add(LocalizationUtils.Format(LocalizationKey.READ_HERO_CARD_HEALTH, hp));

                return AccessibleSpeechUtils.HumanizeList(stats);
            }
            else
            {
                return "";
            }
        }

        public static List<string> GetHeroPowerCardLinesForHeroCard(string heroCardId)
        {
            var ret = new List<string>();

            var heroPowerCardId = GameUtils.GetHeroPowerCardIdFromHero(heroCardId);
            EntityDef entityDef = DefLoader.Get().GetEntityDef(heroPowerCardId);
            var heroPowerName = entityDef.GetName();

            ret.Add(AccessibleSpeechUtils.CombineSentences(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_ZONE_PLAYER_HERO_POWER), heroPowerName));

            AddLineIfExists(GetEntityDefCost(entityDef), ret);
            AddLineIfExists(entityDef.GetCardTextInHand(), ret);

            return ret;
        }

        public static List<string> GetPassiveAbilityCardLinesForHeroCard(string heroCardId)
        {
            var ret = new List<string>();

            var passiveAbilityCardId = GameUtils.GetHeroPassiveCardIdFromHero(heroCardId);
            EntityDef entityDef = DefLoader.Get().GetEntityDef(passiveAbilityCardId);
            var passiveAbilityName = entityDef.GetName();

            ret.Add(AccessibleSpeechUtils.CombineSentences(LocalizationUtils.Get(LocalizationKey.SCREEN_TWIST_PASSIVE_ABILITY), passiveAbilityName));

            AddLineIfExists(entityDef.GetCardTextInHand(), ret);

            return ret;
        }

        public static List<string> GetHeroBuddyCardLinesForHeroCard(Entity heroCard)
        {
            var ret = new List<string>();

            var heroBuddyCardId = heroCard.GetHeroBuddyCardId();
            EntityDef entityDef = DefLoader.Get().GetEntityDef(heroBuddyCardId);
            var buddyName = entityDef.GetName();

            ret.Add(AccessibleSpeechUtils.CombineSentences(LocalizationUtils.Get(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_ZONE_HERO_BUDDY), buddyName));

            ret.Add($"{entityDef.GetATK()} {entityDef.GetHealth()}");

            AddLineIfExists(entityDef.GetCardTextInHand(), ret);

            AddLineIfExists(entityDef.GetRaceText(), ret);

            ret.Add(LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_TIER, entityDef.GetTag(GAME_TAG.TECH_LEVEL)));

            return ret;
        }

        private static string GetEntityDefCost(EntityDef entityDef)
        {
            if (entityDef.HasTag(GAME_TAG.HIDE_STATS) || entityDef.HasTag(GAME_TAG.HIDE_COST))
            {
                return null;
            }

            // TODO: Refactor once we get to BG collection as well
            var cost = entityDef.GetCost();

            if (AccessibleGameplayUtils.IsPlayingBattlegrounds())
            {
                return LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_COST, cost);
            }
            else
            {
                return LocalizationUtils.Format(LocalizationKey.READ_CARD_COST, cost);
            }
        }

        public static string GetRunes(EntityDef entityDef)
        {
            return AccessibleRuneUtils.StringifyRunePattern(entityDef.GetRuneCost());
        }

        public static List<string> GetQuestRewardCardLines(Entity questEnt, string cardId)
        {
            var ret = new List<string>();

            EntityDef entityDef = DefLoader.Get().GetEntityDef(cardId);
            var cardName = entityDef.GetName();

            ret.Add(LocalizationUtils.Format(LocalizationKey.UI_QUEST_REWARD_DESCRIPTION, cardName));

            if (!entityDef.HasTag(GAME_TAG.HIDE_STATS) && !entityDef.HasTag(GAME_TAG.HIDE_COST))
            {
                ret.Add(LocalizationUtils.Format(LocalizationKey.READ_CARD_COST, entityDef.GetCost()));
            }

            AccessibleCardUtils.AddLineIfExists(GetResources(entityDef), ret);

            var formattedText = ClassicGame.FormatDynamicQuestRewardText(questEnt, entityDef);
            var text = formattedText != null ? formattedText : entityDef.GetCardTextInHand();
            AccessibleCardUtils.AddLineIfExists(text, ret);

            AccessibleCardUtils.AddLineIfExists(entityDef.GetRaceText(), ret);

            ret.Add(GetType(entityDef.GetCardType()));

            AccessibleCardUtils.AddLineIfExists(GetRarity(entityDef), ret);

            return ret;
        }

        private static string GetResources(EntityDef entityDef)
        {
            if (entityDef.IsMinion())
            {
                var atk = entityDef.GetATK();
                var hp = entityDef.GetHealth();
                return LocalizationUtils.Format(LocalizationKey.READ_CARD_ATK_HEALTH, atk, hp);
            }
            else if (entityDef.IsWeapon())
            {
                var atk = entityDef.GetATK();
                var durability = entityDef.GetHealth();
                return LocalizationUtils.Format(LocalizationKey.READ_CARD_ATK_DURABILITY, atk, durability);
            }
            // TODO: Hero cards
            else
            {
                return "";
            }
        }

        internal static string GetQuestProgressLine(Entity entity)
        {
            var curProgress = entity.GetTag(GAME_TAG.QUEST_PROGRESS);
            var questProgressTotal = entity.GetTag(GAME_TAG.QUEST_PROGRESS_TOTAL);

            return LocalizationUtils.Format(LocalizationKey.TOAST_QUEST_PROGRESS_TOAST_PROGRESS, curProgress, questProgressTotal);
        }

        internal static string GetInGameCardNameWithPremium(Card card)
        {
            return GetInGameEntityNameWithPremium(card.GetEntity());
        }

        internal static string GetInGameEntityNameWithPremium(Entity entity)
        {
            var entityName = entity.GetName();
            var premiumType = entity.GetPremiumType();

            if (premiumType == TAG_PREMIUM.GOLDEN)
            {
                return LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_PREMIUM_GOLDEN, entityName);
            }
            else
            {
                return entityName;
            }
        }

        internal static string GetRewardCardIDFromQuestCardID(Entity entity)
        {
            return QuestController.GetRewardCardIDFromQuestCardID(entity);
        }

        internal static string GetNameWithPremium(string name, TAG_PREMIUM premiumType)
        {
            switch (premiumType)
            {
                case TAG_PREMIUM.GOLDEN:
                    return LocalizationUtils.Format(LocalizationKey.READ_COLLECTION_CARD_NAME_GOLDEN, name);
                case TAG_PREMIUM.DIAMOND:
                    return LocalizationUtils.Format(LocalizationKey.READ_COLLECTION_CARD_NAME_DIAMOND, name);
                case TAG_PREMIUM.SIGNATURE:
                    return LocalizationUtils.Format(LocalizationKey.READ_COLLECTION_CARD_NAME_SIGNATURE, name);
                default:
                    return name;
            }
        }

        internal static string GetCardCost(int cost)
        {
            return LocalizationUtils.Format(LocalizationKey.READ_CARD_COST, cost);
        }

        internal static string GetCardPackName(int packId)
        {
            BoosterDbfRecord record = GameDbf.Booster.GetRecord(packId);

            if (record == null)
            {
                return null;
            }

            var name = record.Name?.GetString();

            if (name == null || name.Length == 0)
            {
                if (record.Field<string>("m_noteDesc") != null && record.Field<string>("m_noteDesc").Length > 0)
                {
                    // e.g. standard warrior pack from BoH Garrosh
                    return record.Field<string>("m_noteDesc");
                }

                return null;
            }

            return name;
        }

        internal static bool ShouldShowFavoriteHeroText(EntityDef entityDef)
        {
            if (entityDef == null)
            {
                return false;
            }

            TAG_CLASS @class = entityDef.GetClass();
            string cardId = entityDef.GetCardId();

            return CollectionManager.Get().GetCountOfOwnedHeroesForClass(@class) > 1 && CollectionManager.Get().IsFavoriteHero(cardId);
        }

        internal static bool HasHiddenStats(Entity card)
        {
            return card.HasTag(GAME_TAG.HIDE_STATS);
        }

        internal static bool IsCursed(Entity entity)
        {
            if (entity == null)
            {
                return false;
            }

            return entity.HasTag(GAME_TAG.EVIL_GLOW);
        }

        internal static bool IsReady(Card card)
        {
            if (card.GetEntity().IsLocation())
            {
                return (card.GetEntity().GetZone() == TAG_ZONE.PLAY) && (!card.GetEntity().IsExhausted());
            }

            var actorStateType = card?.GetActor()?.GetActorStateType();

            return actorStateType == ActorStateType.CARD_POWERED_UP || actorStateType == ActorStateType.CARD_COMBO;
        }

        internal static bool IsSilencedMinion(Entity entity)
        {
            if (entity == null)
            {
                return false;
            }

            if (entity.GetCardType() != TAG_CARDTYPE.MINION || entity.GetZone() != TAG_ZONE.PLAY)
            {
                return false;
            }

            return entity.IsSilenced();
        }

        internal static string GetCost(Card card)
        {
            int cost = card.GetEntity().GetCost();

            if (IsCostHidden(card))
            {
                cost = 0;
            }

            if (card.GetEntity().GetRealTimeCardCostsHealth())
            {
                // Stealer of souls changes cost to health instead of mana
                return LocalizationUtils.Format(LocalizationKey.READ_HERO_CARD_HEALTH, cost);
            }
            else if (card.GetEntity().GetAlternateCost() == TAG_CARD_ALTERNATE_COST.ALT_TAVERN_COIN)
            {
                // Battlegrounds timewarped tavern chronum.
                return LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_CHRONUM_COST, cost);
            }
            else
            {
                if (AccessibleGameplayUtils.IsPlayingBattlegrounds())
                {
                    return LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_COST, cost);
                }
                else
                {
                    return LocalizationUtils.Format(LocalizationKey.READ_CARD_COST, cost);
                }
            }
        }

        internal static bool IsCostHidden(Card card)
        {
            return AreStatsHidden(card) || card.GetEntity().HasTag(GAME_TAG.HIDE_COST);
        }

        internal static bool AreStatsHidden(Card card)
        {
            return card.GetEntity().HasTag(GAME_TAG.HIDE_STATS);
        }

        internal static bool IsAttackHidden(Card card)
        {
            return AreStatsHidden(card) || card.GetEntity().HasTag(GAME_TAG.HIDE_ATTACK);
        }

        internal static bool IsHealthHidden(Card card)
        {
            return AreStatsHidden(card) || card.GetEntity().HasTag(GAME_TAG.HIDE_HEALTH);
        }

        internal static bool IsArmorHidden(Card card)
        {
            return AreStatsHidden(card);
        }

        internal static string GetAnomalyText(int anomalyId)
        {
            var entityDef = DefLoader.Get().GetEntityDef(anomalyId);
            return LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_ANOMALY, entityDef.GetName(), entityDef.GetCardTextInHand());
        }

        internal static string GetCardPingedText(Actor actor)
        {
            // Rewrite fix: a card without an actor (one that just left Bob's Tavern) crashed the board keys
            if (actor != null && GameMgr.Get().IsBattlegroundDuoGame() && actor.GetActivePingType() != TEAMMATE_PING_TYPE.INVALID)
            {
                return LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_CARD_PINGED_LINE, AccessibleBattlegroundsGameplay.GetPingName(actor.GetActivePingType()));
            }
            return null;
        }

        internal static string GetFaction(EntityDef entityDef)
        {
            string key = null;
            if (entityDef.HasTag(GAME_TAG.PROTOSS))
                key = "GLOBAL_KEYWORD_PROTOSS";
            if (entityDef.HasTag(GAME_TAG.TERRAN))
                key = "GLOBAL_KEYWORD_TERRAN";
            if (entityDef.HasTag(GAME_TAG.ZERG))
                key = "GLOBAL_KEYWORD_ZERG";
            return key != null ? GameStrings.Get(key) : null;
        }
    }
}
