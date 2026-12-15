using System;
using System.Collections.Generic;
using Hearthstone.DataModels;
using Hearthstone.Progression;

namespace Accessibility
{
    class AccessibleTavernGuideQuest : AccessibleItem
    {
        private TavernGuideQuestDataModel m_dataModel;

        internal AccessibleTavernGuideQuest(AccessibleComponent parent, TavernGuideQuestDataModel dataModel) : base(parent)
        {
            m_dataModel = dataModel;
        }
        internal override List<string> GetLines()
        {
            var ret = new List<string>();
            ret.Add(m_dataModel.Title);
            if (m_dataModel.Status == TavernGuideManager.TavernGuideQuestStatus.LOCKED)
            {
                ret.Add(LocalizationUtils.Format(LocalizationKey.TAVERN_GUIDE_QUEST_UNLOCK_REQUIREMENT, m_dataModel.UnlockRequirementsDescription));
                return ret;
            }
            if (m_dataModel.Status == TavernGuideManager.TavernGuideQuestStatus.COMPLETED)
            {
                ret.Add(LocalizationUtils.Get(LocalizationKey.TAVERN_GUIDE_QUEST_COMPLETED));
            }
            var questDataModel = m_dataModel.Quest;
            ret.Add(questDataModel.Description);
            var progress = AccessibleQuest.GetProgress(questDataModel);
            if (!string.IsNullOrEmpty(progress) && m_dataModel.Status != TavernGuideManager.TavernGuideQuestStatus.COMPLETED)
            {
                ret.Add(progress);
            }
            ret.Add(m_dataModel.SelectedDescription);
            if (!string.IsNullOrEmpty(m_dataModel.RecommendedClasses))
            {
                ret.Add(LocalizationUtils.Format(LocalizationKey.TAVERN_GUIDE_QUEST_RECOMMENDED_CLASSES, m_dataModel.RecommendedClasses));
            }
            return ret;
        }
    }
}
