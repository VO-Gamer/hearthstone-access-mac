using Assets;
using System;
using System.Collections.Generic;
using System.Linq;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    class AccessibleRewardData : AccessibleItem
    {
        internal RewardData RewardData { get; }

        private List<string> m_cachedLines;

        internal AccessibleRewardData(AccessibleComponent parent, RewardData rewardData) : base(parent)
        {
            RewardData = rewardData;
        }

        internal override List<string> GetLines()
        {
            if (m_cachedLines == null)
            {
                m_cachedLines = GetLinesImpl();
            }

            return m_cachedLines;
        }

        private List<string> GetLinesImpl()
        {
            switch (RewardData.RewardType)
            {
                case Reward.Type.ARCANE_DUST:
                    return GetLinesForArcaneDustReward();
                case Reward.Type.BOOSTER_PACK:
                    return GetLinesForBoosterPackReward();
                case Reward.Type.GOLD:
                    return GetLinesForGoldReward();
                 case Reward.Type.CARD:
                    return GetLinesForCardReward();
                 case Reward.Type.CARD_BACK:
                    return GetLinesForCardBackReward();
                 case Reward.Type.MOUNT:
                    return GetLinesForMountReward();
                 case Reward.Type.ARCANE_ORBS:
                    return GetLinesForArcaneOrbsReward();
                 case Reward.Type.MINI_SET:
                    return GetLinesForMiniSetReward();
                 case Reward.Type.FORGE_TICKET:
                    return GetLinesForForgeTicketReward();
                    case Reward.Type.DECK:
                    return GetLinesForDeckReward();
                    case Reward.Type.BATTLEGROUNDS_TOKEN:
                    return GetLinesForBattlegroundsTokenReward();
                // Mercenaries and the reward-item kinds (new in the rewrite: build 54 called them "unknown reward")
                case Reward.Type.MERCENARY_COIN:
                    {
                        var coin = (MercenaryCoinRewardData)RewardData;
                        return AsLines(Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARY_COINS", "{0} {1} |4(coin,coins)", coin.Quantity, MercName(coin.MercenaryId)));
                    }
                case Reward.Type.MERCENARY_EXP:
                    {
                        var xp = (MercenaryExpRewardData)RewardData;
                        string line = xp.NumberOfLevelUps > 0
                            ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PLUS_EXPERIENCE_LEVEL_UP", "{0}: plus {1} experience, now level {2}", MercName(xp.MercenaryId), xp.Amount, GameUtils.GetMercenaryLevelFromExperience(xp.FinalExperience))
                            : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PLUS_EXPERIENCE", "{0}: plus {1} experience", MercName(xp.MercenaryId), xp.Amount);
                        return AsLines(line);
                    }
                case Reward.Type.MERCENARY_ABILITY_UNLOCK:
                    {
                        var unlock = (MercenariesAbilityUnlockRewardData)RewardData;
                        var ability = CollectionManager.Get()?.GetMercenary(unlock.MercenaryId)?.GetLettuceAbility(unlock.AbilityId);
                        return AsLines(ability == null
                            ? Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARY_NEW_ABILITY", "{0}: new ability", MercName(unlock.MercenaryId))
                            : Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARY_NEW_ABILITY_NAMED", "{0}: new ability, {1}", MercName(unlock.MercenaryId), CleanName(ability.GetCardName())));
                    }
                case Reward.Type.MERCENARY_EQUIPMENT:
                    {
                        var equip = (MercenariesEquipmentRewardData)RewardData;
                        var item = CollectionManager.Get()?.GetMercenary(equip.MercenaryId)?.GetLettuceEquipment(equip.EquipmentId);
                        return AsLines(item == null
                            ? Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARY_EQUIPMENT", "{0}: equipment", MercName(equip.MercenaryId))
                            : Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARY_EQUIPMENT_NAMED", "{0}: equipment, {1}", MercName(equip.MercenaryId), CleanName(item.GetCardName())));
                    }
                case Reward.Type.MERCENARY_RENOWN:
                    return AsLines(Text.Get("ACCESSIBILITY_REWRITE_REWARD_RENOWN", "{0} renown", ((MercenaryRenownRewardData)RewardData).Amount));
                case Reward.Type.MERCENARY_KNOCKOUT:
                    {
                        var knockout = (MercenariesKnockoutRewardData)RewardData;
                        var lines = new List<string>();
                        if (knockout.MercenaryDataModel != null) lines.AddRange(new AccessibleRewardItemDataModel(m_parent, knockout.MercenaryDataModel).GetLines());
                        if (knockout.KnockoutDataModel != null) lines.AddRange(new AccessibleRewardItemDataModel(m_parent, knockout.KnockoutDataModel).GetLines());
                        return lines.Count > 0 ? lines : GetLinesForUnknownReward();
                    }
                case Reward.Type.REWARD_ITEM:
                case Reward.Type.MERCENARY_BOOSTER:
                case Reward.Type.MERCENARY_MERCENARY:
                case Reward.Type.MERCENARY_RANDOM_MERCENARY:
                case Reward.Type.BATTLEGROUNDS_GUIDE_SKIN:
                case Reward.Type.BATTLEGROUNDS_HERO_SKIN:
                case Reward.Type.BATTLEGROUNDS_FINISHER:
                case Reward.Type.BATTLEGROUNDS_BOARD_SKIN:
                case Reward.Type.BATTLEGROUNDS_EMOTE:
                case Reward.Type.PET:
                case Reward.Type.PET_VARIANT:
                case Reward.Type.REWARD_LIST:
                    if (RewardData is RewardItemRewardData itemReward && itemReward.DataModel != null)
                    {
                        return new AccessibleRewardItemDataModel(m_parent, itemReward.DataModel).GetLines();
                    }
                    return GetLinesForUnknownReward();
                 case Reward.Type.CRAFTABLE_CARD:
                 case Reward.Type.CLASS_CHALLENGE:
                 case Reward.Type.EVENT:
                 case Reward.Type.RANDOM_CARD:
                 case Reward.Type.BONUS_CHALLENGE:
                 case Reward.Type.ADVENTURE_DECK:
                 case Reward.Type.ADVENTURE_HERO_POWER:
                 default:
                    return GetLinesForUnknownReward();
            }
        }

		private static List<string> AsLines(string line) => new List<string> { line };

		private static string MercName(int mercenaryId) => CollectionManager.Get()?.GetMercenary(mercenaryId)?.m_mercName ?? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UNKNOWN_NAME", "Mercenary");

		// Ability card names end in their tier ("Crusader's Blow 1")
		private static string CleanName(string name) => System.Text.RegularExpressions.Regex.Replace(name ?? "", @"\s+\d+$", "");

		private List<string> GetLinesForUnknownReward()
		{
			var ret = new List<string>();
			ret.Add(LocalizationUtils.Get(LocalizationKey.UI_REWARD_TYPE_UNKNOWN));
			return ret;
		}

		private List<string> GetLinesForForgeTicketReward()
        {
            var ret = new List<string>();

            ForgeTicketRewardData reward = (ForgeTicketRewardData)RewardData;

            var numTickets = reward.Quantity;

            ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_TICKETS, numTickets));
            return ret;
        }

        private List<string> GetLinesForMiniSetReward()
        {
            var ret = new List<string>();

            MiniSetRewardData reward = (MiniSetRewardData)RewardData;

			MiniSetDbfRecord record = GameDbf.MiniSet.GetRecord(reward.MiniSetID);
			int count = 0; // I broke in patch 36.2, so fix me maybe.

            ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_MINI_SET_WITH_N_CARDS, count));
            return ret;
        }

        private List<string> GetLinesForArcaneOrbsReward()
        {
            var ret = new List<string>();

            SimpleRewardData reward = (SimpleRewardData)RewardData;

            ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_ARCANE_ORBS, reward.Amount));
            return ret;
        }

        private List<string> GetLinesForMountReward()
        {
            var ret = new List<string>();

            MountRewardData reward = (MountRewardData)RewardData;

            // Localizing this would be pointless
            /*switch (reward.Mount)
            {
                case MountRewardData.MountType.HEROES_MAGIC_CARPET_CARD:
                    ret.Add($"You got a Magic Carpet mount in Heroes of the Storm");
                    break;
                case MountRewardData.MountType.WOW_HEARTHSTEED:
                    ret.Add($"You got a Hearthsteed mount in World of Warcraft");
                    ret.Add(LocalizationUtils.Get(LocalizationKey.UI_REWARD_TYPE_ONE_MOUNT));
                    break;
                default:
                    break;

            }*/

            ret.Add(LocalizationUtils.Get(LocalizationKey.UI_REWARD_TYPE_ONE_MOUNT));
            return ret;
        }

        private List<string> GetLinesForArcaneDustReward()
        {
            var ret = new List<string>();

            ArcaneDustRewardData reward = (ArcaneDustRewardData)RewardData;

            ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_ARCANE_DUST, reward.Amount));
            return ret;
        }

        private List<string> GetLinesForBoosterPackReward()
        {
            var ret = new List<string>();

            BoosterPackRewardData reward = (BoosterPackRewardData)RewardData;

            var numPacks = reward.Count;

            ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_CARD_PACKS, numPacks));

            AccessibleCardUtils.AddLineIfExists(AccessibleCardUtils.GetCardPackName(reward.Id), ret);

            return ret;
        }

        private List<string> GetLinesForGoldReward()
        {
            var ret = new List<string>();

            GoldRewardData reward = (GoldRewardData)RewardData;

            ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_GOLD, reward.Amount));
            return ret;
        }

        private List<string> GetLinesForCardReward()
        {
            CardRewardData reward = (CardRewardData)RewardData;

            EntityDef entityDef = DefLoader.Get().GetEntityDef(reward.CardID);

            if (entityDef.GetTag(GAME_TAG.BACON_SKIN) == 1)
			{
                // BG Hero skins are marked with RewardType card for some reason (even though a proper RewardType exists for it)
                return GetLinesForUnknownReward();
			}
            else if (entityDef.IsHeroSkin())
            {
                return GetLinesForUnlockedHero(reward);
            }
            else
            {
                var ret = new List<string>();
                var numCards = reward.Count;
                var collectibleCard = CardVariants.GetCard(reward.CardID, reward.Premium);
                var cardClass = GameStrings.GetClassName(entityDef.GetClass());

                if (entityDef.IsCoreCard())
                {
                    ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_CORE_CARD_FROM_CLASS, numCards, cardClass));
                }
                else
                {
                    ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_CARD_FROM_CLASS, numCards, cardClass));
                }

                ret.AddRange(new AccessibleCollectibleCard(m_parent, collectibleCard, false).GetLines());

                return ret;
            }
        }

        private List<string> GetLinesForUnlockedHero(CardRewardData reward)
        {
            var ret = new List<string>();

            var collectibleCard = CardVariants.GetCard(reward.CardID, TAG_PREMIUM.NORMAL);
            var heroName = collectibleCard.Name;
            var @class = DefLoader.Get().GetEntityDef(reward.CardID).GetClass();
            var className = GameStrings.GetClassName(@class);

            if (reward.Premium == TAG_PREMIUM.GOLDEN)
            {
                ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_GOLDEN_HERO, heroName));
                ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_CLASS_HERO, className));
                return ret;
            }
            else if (GameUtils.IsVanillaHero(reward.CardID))
            {
                var numHeroes = GameUtils.DEFAULT_HERO_CLASSES.Length;
                var numUnlockedHeroes = AchieveManager.Get().NumDefaultHeroesUnlocked();
                var record = GameDbf.Class.GetRecord((int)@class);

                ret.Add(LocalizationUtils.Get(LocalizationKey.UI_REWARD_NEW_CLASS_UNLOCKED));
                ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_CLASS_HERO, className));
                ret.Add(record.PreviewDesc.GetString());
                ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_NEW_CLASS_STRENGTHS, record.StrengthsDesc.GetString()));
                ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_NEW_CLASS_WEAKNESSES, record.WeaknessesDesc.GetString()));
                ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_CLASS_UNLOCK_PROGRESS, numUnlockedHeroes, numHeroes));
                return ret;
            }
            else
            {
                ret.Add(heroName);
                ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_CLASS_HERO, className));
                return ret;
            }
        }

        private List<string> GetLinesForCardBackReward()
        {
            var ret = new List<string>();

            CardBackRewardData reward = (CardBackRewardData)RewardData;

            ret.Add(LocalizationUtils.Get(LocalizationKey.UI_REWARD_TYPE_ONE_CARD_BACK));
            return ret;
        }

        private List<string> GetLinesForDeckReward()
        {
            var ret = new List<string>();
            DeckRewardData reward = (DeckRewardData)RewardData;
            ret.Add(LocalizationUtils.Get(LocalizationKey.UI_REWARD_DECK));
            var record = GameDbf.Deck.GetRecord(reward.DeckId);
            if (record != null)
            {
                ret.Add(record.Name.GetString());
            }
            return ret;
        }

        private List<string> GetLinesForBattlegroundsTokenReward()
        {
        var reward = (BattlegroundsTokenRewardData)RewardData;
        var ret = new List<string>();
        ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_BATTLEGROUNDS_TOKENS, reward.Amount));
        return ret;
        }
    }
}
