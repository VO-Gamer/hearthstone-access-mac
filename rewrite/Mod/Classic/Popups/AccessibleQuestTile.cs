using System.Collections.Generic;
using Hearthstone.DataModels;

namespace Accessibility
{
    class AccessibleQuestTile : AccessibleItem
    {
        private readonly QuestTile m_quest;

        internal AccessibleQuestTile(AccessibleComponent parent, QuestTile quest) : base(parent)
        {
            m_quest = quest;
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string>();

            var tile = m_quest;
            HearthstoneAccess.Beside.Value("quest log", "quest name", m_quest.m_questName.Text, () => HearthstoneAccess.MenuData.QuestName(tile)); // roadmap Phase 6, log only
            HearthstoneAccess.Beside.Value("quest log", "quest requirement", m_quest.m_requirement.Text, () => HearthstoneAccess.MenuData.QuestRequirement(tile));
            ret.Add(m_quest.m_questName.Text);
            ret.Add(GetRewards());
            ret.Add(m_quest.m_requirement.Text);

            var progress = GetProgress();
            if (progress.Length > 0)
            {
                ret.Add(progress);
            }

            return ret;
        }

        private string GetRewards()
        {
            var rewards = m_quest.GetQuest().Rewards;

            var rewardTexts = new List<string>();

            foreach (var reward in rewards)
            {
                rewardTexts.Add(StringifyRewardType(reward.RewardType));
            }

            return LocalizationUtils.Format(LocalizationKey.UI_QUEST_REWARD_DESCRIPTION, AccessibleSpeechUtils.HumanizeList(rewardTexts));
        }

        private string GetProgress()
        {
            var achievement = m_quest.GetQuest();
            if (achievement.MaxProgress > 1)
            {
                return LocalizationUtils.Format(LocalizationKey.TOAST_QUEST_PROGRESS_TOAST_PROGRESS, achievement.Progress, achievement.MaxProgress);
            }

            return "";
        }

        private string StringifyRewardType(Reward.Type rewardType)
        {
            switch (rewardType)
            {
                case Reward.Type.ARCANE_DUST:
                    return LocalizationUtils.Get(LocalizationKey.UI_REWARD_TYPE_ARCANE_DUST);
                case Reward.Type.BOOSTER_PACK:
                    return LocalizationUtils.Get(LocalizationKey.UI_REWARD_TYPE_ONE_CARD_PACK);
                case Reward.Type.CARD:
                    return LocalizationUtils.Get(LocalizationKey.UI_REWARD_TYPE_ONE_CARD);
                case Reward.Type.CARD_BACK:
                    return LocalizationUtils.Get(LocalizationKey.UI_REWARD_TYPE_ONE_CARD_BACK);
                case Reward.Type.GOLD:
                    return LocalizationUtils.Get(LocalizationKey.UI_REWARD_TYPE_GOLD);
                case Reward.Type.MOUNT:
                    return LocalizationUtils.Get(LocalizationKey.UI_REWARD_TYPE_ONE_MOUNT);
                case Reward.Type.ARCANE_ORBS:
                    return LocalizationUtils.Get(LocalizationKey.UI_REWARD_TYPE_ARCANE_ORBS);
                case Reward.Type.MINI_SET:
                    return LocalizationUtils.Get(LocalizationKey.UI_REWARD_TYPE_ONE_MINI_SET);
                default:
                    return LocalizationUtils.Get(LocalizationKey.UI_REWARD_TYPE_UNKNOWN);
            }
        }
    }
}
