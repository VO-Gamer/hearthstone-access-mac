using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using UnityEngine;

// Build 54's accessibility block from Hearthstone.Progression.TavernGuideTabDisplay, moved into its own class beside the game object. The code is build 54's;
// the game's private members it used are read through the properties at the top.
namespace Accessibility
{
    internal class AccessibleTavernGuide : AccessibleUI
    {
        private static readonly AccessibleTavernGuide s_instance = new AccessibleTavernGuide();

        internal static AccessibleTavernGuide Get() => s_instance;

        private Hearthstone.Progression.TavernGuideTabDisplay m_target;

        internal AccessibleTavernGuide Attach(Hearthstone.Progression.TavernGuideTabDisplay target)
        {
            if (target != null && target != m_target)
            {
                ClassicGame.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        private Hearthstone.DataModels.TavernGuideDataModel m_tavernGuideDatamodel => m_target.Field<Hearthstone.DataModels.TavernGuideDataModel>("m_tavernGuideDatamodel");

		private enum State
		{
			INTRO,
			BROWSING_CATEGORIES,
			BROWSING_QUEST_SETS,
			BROWSING_QUESTS
		}

		private State m_curState;
		private AccessibleMenu m_categoryMenu;
		private AccessibleMenu m_questSetMenu;
		private AccessibleListOfItems<AccessibleTavernGuideQuest> m_quests;

		internal void ReadTavernGuide()
		{
			AccessibilityMgr.ShowUI(this);
			if (TavernGuideManager.Get().CanShowAllQuestSets())
			{
				ReadCategories();
			}
			else if (RewardTrackManager.Get().GetApprenticeTrackLevel() == 1)
			{
				ReadIntro();
			}
			else
			{
				AccessibilityUtils.LogFatalError("Tavern guide has reached an invalid state!");
				AccessibilityMgr.HideUI(this);
			}
		}

		private void ReadCategories()
		{
			m_categoryMenu = new AccessibleMenu(this, "", OnBackFromCategories);
			for (int i = 0; i < m_tavernGuideDatamodel.TavernGuideQuestSetCategories.Count; i++)
			{
				var idx = i;
				m_categoryMenu.AddOption(m_tavernGuideDatamodel.TavernGuideQuestSetCategories[idx].Title, () => ReadCategory(idx));
			}
			m_curState = State.BROWSING_CATEGORIES;
			m_categoryMenu.StartReading();
		}

		private void OnBackFromCategories()
		{
			AccessibilityMgr.HideUI(this);
			AccessibleJournal.Get().ReadJournal();
		}

		private void ReadCategory(int idx)
		{
			m_tavernGuideDatamodel.SelectedCategoryIndex = idx;
			m_tavernGuideDatamodel.IsOpening = false;
			var category = m_tavernGuideDatamodel.TavernGuideQuestSetCategories[idx];
			m_questSetMenu = new AccessibleMenu(this, "", ReadCategories);
			for (int i = 0; i < category.TavernGuideQuestSets.Count; i++)
			{
				if (idx == 0 && i == 0)
				{
					continue;
				}
				var idx2 = i;
				var questSet = category.TavernGuideQuestSets[idx2];
				m_questSetMenu.AddOption(() => GetQuestSetTitle(questSet), () => ReadQuestSet(idx2));
			}
			m_curState = State.BROWSING_QUEST_SETS;
			m_questSetMenu.StartReading();
		}

		private string GetQuestSetTitle(TavernGuideQuestSetDataModel questSet)
		{
			var sb = new StringBuilder();
			if (CanClaimQuestSetReward(questSet))
			{
				sb.Append(LocalizationUtils.Get(LocalizationKey.TAVERN_GUIDE_CLAIM_REWARD) + " ");
			}
			sb.Append(LocalizationUtils.Format(LocalizationKey.TAVERN_GUIDE_QUEST_SET_LABEL, questSet.Title, questSet.Description));
			return sb.ToString();
		}

		private void ReadQuestSet(int idx)
        {
            m_tavernGuideDatamodel.SelectedQuestSetIndex = idx;
            m_tavernGuideDatamodel.IsOpening = false;
            var questSet = (TavernGuideQuestSetDataModel)MenuGameExtensions.Call(m_target, "GetCurrentQuestSet");
            if (CanClaimQuestSetReward(questSet))
            {
                ClaimQuestSetReward(questSet.CompletionAchievement.ID);
                return;
            }
            var accessibleQuests = questSet.Quests.Select((q) => new AccessibleTavernGuideQuest(this, q)).ToList();
            m_quests = new AccessibleListOfItems<AccessibleTavernGuideQuest>(this, accessibleQuests);
            m_curState = State.BROWSING_QUESTS;
            m_quests.StartReading();
        }

        private static bool CanClaimQuestSetReward(TavernGuideQuestSetDataModel questSet)
        {
            return questSet.CompletionAchievement != null && questSet.CompletionAchievement.Status == AchievementManager.AchievementStatus.COMPLETED;
        }

        internal static void ClaimQuestSetReward(int achievementId)
	{
		if (achievementId != 0)
		{
			AchievementManager.Get().ClaimAchievementReward(achievementId);
		}
	}

	internal static void ExecuteDeeplink(TavernGuideQuestDataModel tavernGuideQuestDataModel)
	{
		string deepLink = tavernGuideQuestDataModel.Quest.DeepLink;
		if (!string.IsNullOrEmpty(deepLink))
		{
			DeepLinkManager.ExecuteDeepLink(deepLink.Substring("hearthstone://".Length).Split('/').ToList()
				.ToArray(), DeepLinkManager.DeepLinkSource.TAVERN_GUIDE, tavernGuideQuestDataModel.ID);
		}
	}

	private void ReadIntro()
	{
		AccessibilityMgr.Output(this, GameStrings.Get("GLUE_PROGRESSION_APPRENTICE_TUTORIALS_INNKEEEPER_LEARN_ROPES"));
		AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_START, AccessibleKey.CONFIRM));
		m_curState = State.INTRO;
	}


		public void HandleAccessibleInput()
		{
			switch (m_curState)
			{
				case State.BROWSING_CATEGORIES:
				m_categoryMenu?.HandleAccessibleInput();
				break;
				case State.BROWSING_QUEST_SETS:
				m_questSetMenu?.HandleAccessibleInput();
				break;
				case State.BROWSING_QUESTS:
				if (AccessibleKey.BACK.IsPressed())
				{
					ReadCategory(m_tavernGuideDatamodel.SelectedCategoryIndex);
				}
				else
				{
					m_quests?.HandleAccessibleInput();
				}
				break;
				case State.INTRO:
				if (AccessibleKey.CONFIRM.IsPressed())
				{
					var introQuest = m_tavernGuideDatamodel.TavernGuideQuestSetCategories[0].TavernGuideQuestSets[0].Quests[0];
					ExecuteDeeplink(introQuest);
				}
				break;
			}
		}

		public string GetAccessibleHelp()
		{
			switch (m_curState)
			{
				case State.BROWSING_QUEST_SETS:
				case State.BROWSING_CATEGORIES:
					return m_categoryMenu?.GetHelp();
					case State.BROWSING_QUESTS:
					return m_quests?.GetHelp(true);
					case State.INTRO:
					return LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_START, AccessibleKey.CONFIRM);
			}
			return "";
		}
    }
}
