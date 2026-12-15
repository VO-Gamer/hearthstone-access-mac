using System;
using System.Collections.Generic;
using Hearthstone.DataModels;

namespace Accessibility
{
    class AccessibleCollectibleBattlegroundsFinisher : AccessibleCollectible
    {
        private CollectibleBattlegroundsFinisher m_finisher;

        internal AccessibleCollectibleBattlegroundsFinisher(AccessibleComponent parent, CollectibleBattlegroundsFinisher finisher) : base(parent)
        {
            m_finisher = finisher;
        }

        internal override void Activate()
        {
            var curPage = AccessibleCollectionManager.Get().GetBattlegroundsPageManager() is BookPageManager manager ? MenuGameExtensions.Call(manager, "GetCurrentPage") as BaconCollectionPageDisplay : null;
            var pageDataModel = (BattlegroundsFinisherCollectionPageDataModel)MenuGameExtensions.Call(curPage, "GetOrCreateFinisherCollectionPageDataModel");
            BattlegroundsFinisherDataModel finisherDataModel = null;
            foreach (var dataModel in pageDataModel.FinisherList)
            {
                if (dataModel.FinisherDbiId == m_finisher.DbfRecord.ID)
                {
                    finisherDataModel = dataModel;
                }
            }

            if (finisherDataModel == null)
            {
                AccessibilityUtils.LogFatalError("AccessibleCollectibleBattlegroundsFinisher.Activate: Could not find an appropriate finisher data model on the current page, the details display will not behave correctly.");
                finisherDataModel = m_finisher.CreateFinisherDataModel();
            }

            curPage.OnFinisherClicked(finisherDataModel);
        }

        internal override List<string> GetLines()
        {
            var lines = new List<string>();
            lines.Add(GetName());
            if (CollectionManager.Get().IsFavoriteBattlegroundsFinisher(m_finisher.FinisherId))
            {
                lines.Add(GameStrings.Get("GLUE_BACON_COLLECTION_FAVORITE_FINISHER"));
            }

            AccessibleCardUtils.AddOwnedLine(lines, m_finisher.OwnedCount);
            AccessibleCardUtils.AddLineIfExists(GameStrings.GetRarityText((TAG_RARITY)m_finisher.DbfRecord.Rarity), lines);

            return lines;
        }

        internal override string GetName()
        {
            return m_finisher.DbfRecord.CollectionName;
        }

        internal override void UpdateMouse()
        {
            // This would be very complicated, and since we don't click with the mouse to activate we don't care.
        }
    }
}