using Assets;
using Hearthstone.DataModels;
using System;
using System.Collections.Generic;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    class AccessibleRewardItemDataModel : AccessibleItem
    {
        private RewardItemDataModel m_reward;

        private List<string> m_cachedLines;

        private bool m_includeRewardType; // Used to suppress redundant reward types in certain screens e.g. choosing hero skins in a "choose hero skin" menu

        internal AccessibleRewardItemDataModel(AccessibleComponent parent, RewardItemDataModel reward, bool includeRewardType = true) : base(parent)
        {
            m_reward = reward;
            m_includeRewardType = includeRewardType;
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
            switch (m_reward.ItemType)
            {
                case RewardItemType.BOOSTER:
                    return GetLinesForCardPackReward();
                case RewardItemType.DUST:
                    return AsList(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_ARCANE_DUST, m_reward.Quantity));
                case RewardItemType.HERO_SKIN:
                    return GetLinesForHeroSkinReward();
                case RewardItemType.CARD_BACK:
                    return AsList(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_CARD_BACKS, m_reward.Quantity));
                /*case RewardItemType.ADVENTURE_WING:
                    return AsList($"{m_reward.Quantity} Adventure Wing{suffix}");*/
                case RewardItemType.ARENA_TICKET:
                    return AsList(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_ARENA_TICKETS, m_reward.Quantity));
                /*case RewardItemType.RANDOM_CARD:
                    return AsList($"{m_reward.Quantity} random card{suffix}");*/
                case RewardItemType.CN_RUNESTONES:
                    return AsList(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_RUNESTONES, m_reward.Quantity));
                case RewardItemType.CN_ARCANE_ORBS:
                    return AsList(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_ARCANE_ORBS, m_reward.Quantity));
                case RewardItemType.ADVENTURE:
                    return AsList(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_ADVENTURES, m_reward.Quantity));
                case RewardItemType.CARD:
                    return GetLinesForCardReward();
                /*case RewardItemType.BATTLEGROUNDS_BONUS:
                    return AsList($"{m_reward.Quantity} Battlegrounds bonus{bonusSuffix}");*/
                case RewardItemType.TAVERN_BRAWL_TICKET:
                    return AsList(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_TAVERN_BRAWL_TICKETS, m_reward.Quantity));
                case RewardItemType.GOLD:
                    return AsList(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_GOLD, m_reward.Quantity));
                case RewardItemType.CUSTOM_COIN:
                    return AsList(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_CUSTOM_COINS, m_reward.Quantity));
                /*case RewardItemType.PROGRESSION_BONUS:
                    return AsList($"{m_reward.Quantity} progression bonus{bonusSuffix}");*/
                case RewardItemType.REWARD_TRACK_XP_BOOST:
                    return AsList(LocalizationUtils.Format(LocalizationKey.UI_REWARD_XP_BOOST, m_reward.Quantity));
                case RewardItemType.MINI_SET:
                    return AsList(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_MINI_SETS, m_reward.Quantity));
                /*case RewardItemType.CARD_SUBSET:
                    return AsList($"{m_reward.Quantity} Card subset{suffix}");
                case RewardItemType.SELLABLE_DECK:
                    return AsList($"{m_reward.Quantity} Sellable deck{suffix}");*/
                case RewardItemType.BATTLEGROUNDS_HERO_SKIN:
                    return AsList(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_BATTLEGROUNDS_HERO_SKINS, m_reward.Quantity));
                case RewardItemType.BATTLEGROUNDS_EMOTE:
                    return AsList(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_BATTLEGROUNDS_EMOTES, m_reward.Quantity));
                case RewardItemType.BATTLEGROUNDS_GUIDE_SKIN:
                    return AsList(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_BATTLEGROUNDS_GUIDE_SKINS, m_reward.Quantity));
                case RewardItemType.BATTLEGROUNDS_FINISHER:
                    return AsList(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_BATTLEGROUNDS_STRIKES, m_reward.Quantity));
                case RewardItemType.DECK:
                    return GetLinesForDeckReward();
                case RewardItemType.GAME_MODE:
                    return GetLinesForGameModeReward();
                case RewardItemType.LOANER_DECKS:
                    return AsList(LocalizationUtils.Get(LocalizationKey.UI_REWARD_LOANER_DECKS));
                case RewardItemType.BATTLEGROUNDS_TOKEN:
                    return AsList(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_BATTLEGROUNDS_TOKENS, m_reward.Quantity));
                // Mercenaries (new in the rewrite: build 54 called them all "unknown reward")
                case RewardItemType.MERCENARY_COIN:
                    {
                        var coin = m_reward.MercenaryCoin;
                        int amount = coin?.Quantity > 0 ? coin.Quantity : m_reward.Quantity;
                        string who = coin == null || coin.IsRandom || string.IsNullOrEmpty(coin.MercenaryName) ? Text.Get("ACCESSIBILITY_REWRITE_REWARD_RANDOM_MERCENARY", "random mercenary") : coin.MercenaryName;
                        return AsList(Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARY_COINS", "{0} {1} |4(coin,coins)", amount, who));
                    }
                case RewardItemType.MERCENARY:
                    return AsList(m_reward.Mercenary?.MercenaryName is string name && name.Length > 0 ? Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARY", "Mercenary: {0}", name) : Text.Get("ACCESSIBILITY_REWRITE_REWARD_A_MERCENARY", "A mercenary"));
                case RewardItemType.MERCENARY_RANDOM_MERCENARY:
                    return AsList(m_reward.Quantity > 1 ? Text.Get("ACCESSIBILITY_REWRITE_REWARD_RANDOM_MERCENARIES", "{0} random mercenaries", m_reward.Quantity) : Text.Get("ACCESSIBILITY_REWRITE_REWARD_A_RANDOM_MERCENARY", "A random mercenary"));
                case RewardItemType.MERCENARY_XP:
                    return AsList(Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARY_EXPERIENCE", "{0} experience", m_reward.Quantity));
                case RewardItemType.MERCENARY_EQUIPMENT:
                case RewardItemType.MERCENARY_EQUIPMENT_ICON:
                    return AsList(m_reward.MercenaryEquip?.AbilityName is string equip && equip.Length > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EQUIPMENT", "Equipment: {0}", equip) : Text.Get("ACCESSIBILITY_REWRITE_REWARD_EQUIPMENT", "Equipment"));
                case RewardItemType.MERCENARY_BOOSTER:
                    return AsList(Text.Get("ACCESSIBILITY_REWRITE_REWARD_MERCENARIES_PACKS", "{0} Mercenaries |4(pack,packs)", m_reward.Quantity));
                case RewardItemType.MERCENARY_RENOWN:
                    return AsList(Text.Get("ACCESSIBILITY_REWRITE_REWARD_RENOWN", "{0} renown", m_reward.Quantity));
                case RewardItemType.ROW_RUNESTONES:
                    return AsList(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_RUNESTONES, m_reward.Quantity));
                case RewardItemType.BATTLEGROUNDS_BOARD_SKIN:
                    return AsList(m_reward.Quantity > 1 ? Text.Get("ACCESSIBILITY_REWRITE_REWARD_BOARD_SKINS", "{0} Battlegrounds board skins", m_reward.Quantity) : Text.Get("ACCESSIBILITY_REWRITE_REWARD_A_BOARD_SKIN", "A Battlegrounds board skin"));
                case RewardItemType.REWARD_TRACK_XP:
                    return AsList(Text.Get("ACCESSIBILITY_REWRITE_REWARD_TRACK_EXPERIENCE", "{0} reward track experience", m_reward.Quantity));
                default:
                    // The game's own text when it has one, else the kind of reward (new in the rewrite: build 54 said
                    // "unknown reward")
                    if (!string.IsNullOrEmpty(m_reward.StandaloneDescription))
                    {
                        return AsList(m_reward.StandaloneDescription);
                    }
                    if (m_reward.ItemType != RewardItemType.UNDEFINED)
                    {
                        string kind = m_reward.ItemType.ToString().Replace('_', ' ').ToLowerInvariant();
                        return AsList(m_reward.Quantity > 1 ? $"{m_reward.Quantity} {kind}" : kind);
                    }
                    var ret = new List<string>();
                    ret.Add(LocalizationUtils.Get(LocalizationKey.UI_REWARD_TYPE_UNKNOWN));
                    return ret;
            }
        }

        private List<string> GetLinesForHeroSkinReward()
        {
            var ret = new List<string>();

            if (m_includeRewardType)
            {
                ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_HERO_SKINS, m_reward.Quantity));
            }

            string skinName;
            string className = null;

            if (m_reward.Card != null)
            {
                EntityDef entityDef = DefLoader.Get().GetEntityDef(m_reward.Card.CardId);
                skinName = entityDef?.GetName();
                className = GameStrings.GetClassName((TAG_CLASS)(entityDef?.GetTag(GAME_TAG.CLASS) ?? 0));
            }
            else
            {
                var record = GameDbf.RewardItem.GetRecord(m_reward.AssetId);
                skinName = record.CardRecord.Name.GetString();
                className = GameStrings.GetClassName(GameUtils.GetTagClassFromCardDbId(record.Card));
            }

            if ((skinName?.Length ?? 0) > 0)
            {
                ret.Add(skinName);
            }

            if ((className?.Length ?? 0) > 0)
            {
                ret.Add(className);
            }

            return ret;
        }

        private List<string> GetLinesForCardPackReward()
        {
            var ret = new List<string>();

            ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_CARD_PACKS, m_reward.Quantity));

            AccessibleCardUtils.AddLineIfExists(AccessibleCardUtils.GetCardPackName((int)m_reward.Booster.Type), ret);

            return ret;
        }

        private List<string> GetLinesForCardReward()
        {
            var ret = new List<string>();

            ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_CARD, m_reward.Quantity));

            var card = CardVariants.GetCard(m_reward.Card.CardId, m_reward.Card.Premium);
            var accessibleCard = new AccessibleCollectibleCard(m_parent, card, false, true);

            ret.AddRange(accessibleCard.GetLines());

            return ret;
        }

        private List<string> GetLinesForDeckReward()
        {
            var ret = new List<string>();
            if (m_includeRewardType)
            {
                ret.Add(LocalizationUtils.Get(LocalizationKey.UI_REWARD_DECK));
            }
            var record = GameDbf.DeckTemplate.GetRecord(m_reward.DeckTemplateId);
            var deckRecord = record.DeckRecord;
            ret.Add(deckRecord.Name.GetString());
            ret.Add(GameStrings.GetClassName((TAG_CLASS)record.ClassId));
            ret.Add(deckRecord.Description.GetString());
            return ret;
        }

        private List<string> GetLinesForGameModeReward()
        {
            var ret = new List<string>();
            if (m_includeRewardType)
            {
                ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_GAME_MODE));
            }

            ret.Add(GameStrings.GetGameModeName((RewardItem.UnlockableGameMode)m_reward.GameModeId));
            return ret;
        }

        private List<string> AsList(string str)
        {
            var ret = new List<string>();
            ret.Add(str);
            return ret;
        }

        public RewardItemDataModel GetDataModel()
        {
            return m_reward;
        }
    }
}
