using System;
using System.Collections.Generic;
using Hearthstone.DataModels;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    class AccessibleQuest : AccessibleItem
    {
        private readonly QuestDataModel m_questDataModel;

        private readonly Hearthstone.Progression.QuestTile m_questTile;

        internal AccessibleQuest(AccessibleComponent parent, QuestDataModel questDataModel, Hearthstone.Progression.QuestTile questTile=null) : base(parent)
        {
            m_questDataModel = questDataModel;
            m_questTile = questTile;
        }

        internal override List<string> GetLines()
        {
            if (m_questDataModel.DisplayMode == Hearthstone.Progression.QuestManager.QuestDisplayMode.NextQuestTime)
			{
                return GetLinesForNextQuestTime();
			}
            else
			{
                return GetLinesForNormalQuestTile();
			}
        }

		private List<string> GetLinesForNextQuestTime()
		{
            var ret = new List<string>();
            ret.Add(m_questDataModel.TimeUntilNextQuest);
			return ret;
		}

		private List<string> GetLinesForNormalQuestTile()
		{
            var ret = new List<string>();

            if (m_questDataModel.Name?.Length > 0) // New quests don't have a name. Instead, they have the XP scroll at the top so we use GetRewards as the name
            {
                ret.Add(m_questDataModel.Name);
            }

            if (m_questDataModel.Status == Hearthstone.Progression.QuestManager.QuestStatus.UNKNOWN && !string.IsNullOrEmpty(m_questDataModel.TimeUntilNextQuest))
            {
                ret.Add(AccessibleSpeechUtils.CombineSentences(GameStrings.Get("GLUE_QUEST_UPCOMING_HEADER"), m_questDataModel.TimeUntilNextQuest));
            }

            var rewards = GetRewards();

            if (rewards.Length > 0)
            {
                ret.Add(rewards);
            }

            ret.Add(m_questDataModel.Description);

            var progress = GetProgress(m_questDataModel);

            if (progress.Length > 0)
            {
                ret.Add(progress);
            }

            if (CanAbandonQuest())
			{
                ret.Add(LocalizationUtils.Format(LocalizationKey.UI_QUEST_LOG_ABANDON_QUEST, AccessibleKey.ABANDON_QUEST));
			}

            if (CanRerollQuest())
			{
                ret.Add(LocalizationUtils.Format(LocalizationKey.UI_QUEST_LOG_REROLL_QUEST, AccessibleKey.REROLL_QUEST));
			}

            return ret;
		}

        internal override bool HandleAccessibleInput()
		{
            if (base.HandleAccessibleInput())
            {
                return true;
            }
            else if (AccessibleKey.REROLL_QUEST.IsPressed() && CanRerollQuest())
			{
				m_questTile.GetComponent<Hearthstone.UI.WidgetTemplate>().TriggerEvent("CLICKED_REROLL");
				return true;
			}
			else if (AccessibleKey.REROLL_QUEST.IsPressed() && m_questTile != null && (m_questDataModel.Status == Hearthstone.Progression.QuestManager.QuestStatus.ACTIVE || m_questDataModel.Status == Hearthstone.Progression.QuestManager.QuestStatus.NEW))
			{
				// Rewrite addition: R used to do nothing here
				AccessibilityMgr.Output(m_parent, Text.Get("ACCESSIBILITY_REWRITE_QUESTS_NO_REROLLS", "No rerolls left for this quest"));
				return true;
			}
			else if (AccessibleKey.ABANDON_QUEST.IsPressed() && CanAbandonQuest())
			{
				AccessibleWidgetUtils.ClickButton(GetAbandonQuestButton());
				return true;
			}

            return false;
		}

		private string GetRewards()
        {
            if (m_questDataModel.RewardTrackXp > 0) // New quests give XP as rewards instead of anything else
            {
                return LocalizationUtils.Format(LocalizationKey.UI_QUEST_NO_NAME_XP_ONLY, GetRewardTrackXp(m_questDataModel));
            }

            var rewards = m_questDataModel.Rewards; // Non-XP quests give other rewards

            if (rewards == null)
            {
                return "";
            }

            if (rewards.Description?.Length > 0)
            {
                return LocalizationUtils.Format(LocalizationKey.UI_QUEST_REWARD_DESCRIPTION, rewards.Description);
            }

            var rwds = new List<string>();
            foreach (var rwd in rewards.Items)
            {
                rwds.Add(new AccessibleRewardItemDataModel(m_parent, rwd).GetLine(0));
            }

            var lst = AccessibleSpeechUtils.HumanizeList(rwds);

            if (rewards.ChooseOne)
            {
                return LocalizationUtils.Format(LocalizationKey.UI_QUEST_REWARD_CHOOSE_ONE_DESCRIPTION, lst);
            }

            return lst;
        }

        // Rewrite fix (player report, 30 November 2026): the quest popup at login said the base XP, without the Tavern
        // Pass bonus. The game puts the bonus into QuestDataModel.RewardTrackXp when it makes the model
        // (QuestManager: RewardTrack.ApplyXpBonusPercent), and at login that's before the reward track knows its bonus.
        // So it's worked out again here, the game's way, from the quest's base XP and the track's bonus now.
        internal static int GetRewardTrackXp(QuestDataModel quest)
        {
            try
            {
                var record = GameDbf.Quest.GetRecord(quest.QuestId);
                if (record == null || record.RewardTrackXp <= 0)
                {
                    return quest.RewardTrackXp;
                }
                var type = (Assets.Global.RewardTrackType)record.RewardTrackType;
                if (type == 0)
                {
                    return quest.RewardTrackXp;
                }
                var manager = Hearthstone.Progression.RewardTrackManager.Get();
                var track = manager?.GetRewardTrack(type);
                if (track == null || !track.IsValid)
                {
                    track = manager?.GetRewardTrackWithOverrideType(type);
                }
                if (track == null)
                {
                    return quest.RewardTrackXp;
                }
                return Math.Max(quest.RewardTrackXp, track.ApplyXpBonusPercent(record.RewardTrackXp));
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogDebug("GetRewardTrackXp: " + e.Message);
                return quest.RewardTrackXp;
            }
        }

        internal static string GetProgress(QuestDataModel questDataModel)
        {
            if (questDataModel.Quota == 0)
            {
                return "";
            }

            return LocalizationUtils.Format(LocalizationKey.TOAST_QUEST_PROGRESS_TOAST_PROGRESS, questDataModel.Progress, questDataModel.Quota);
        }

        public QuestDataModel GetQuestDataModel()
		{
            return m_questDataModel;
		}

        public Hearthstone.Progression.QuestTile GetQuestTile()
		{
            return m_questTile;
		}

        private bool CanAbandonQuest()
		{
            return GetAbandonQuestButton() != null;
		}

        private bool CanRerollQuest()
		{
            return m_questTile != null && RerollsLeft() > 0 && m_questTile.GetComponent<Hearthstone.UI.WidgetTemplate>() != null;
		}

        // Rewrite fix (27 November 2026): the quest's own RerollCount is copied when the quest is granted and can still
        // say a reroll is left after you've used them all ("Press R to reroll", and R did nothing). Ask the game's
        // quest manager for the pool's count now (QuestManager.RerollQuest refuses when it's 0), with the quest's
        // copy as the fallback.
        private int RerollsLeft()
		{
            var model = m_questTile?.GetQuestDataModel() ?? m_questDataModel;
            try
            {
                var manager = Hearthstone.Progression.QuestManager.Get();
                var record = GameDbf.Quest.GetRecord(model.QuestId);
                if (manager != null && record != null && MenuGameExtensions.Call(manager, "GetQuestPoolRerollCount", record.QuestPool) is int left)
                {
                    return left;
                }
            }
            catch (System.Exception e)
            {
                AccessibilityUtils.LogDebug("quest reroll count: " + e.Message);
            }
            return model.RerollCount;
		}

		private PegUIElement GetAbandonQuestButton()
		{
            return GetAbandonOrRerollQuestButton("AbandonButton");
		}

        private PegUIElement GetAbandonOrRerollQuestButton(string buttonName)
		{
            if (m_questTile == null)
			{
                return null;
			}

            // Looked up quietly: Battlegrounds quest tiles have none, which isn't an error
            var buttonGO = HearthstoneAccess.Fallbacks.ScenePath("quest", m_questTile.transform, $"Root/{buttonName}")?.gameObject;
            if (buttonGO == null)
            {
                // Battlegrounds quest tiles have no abandon or reroll button
                return null;
            }
            var button = AccessibleUnityUtils.GetComponent<PegUIElement>(buttonGO);

            if (button == null || !button.isActiveAndEnabled)
			{
                return null;
			}

            return button;
		}
    }
}
