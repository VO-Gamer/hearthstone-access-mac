using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using static FriendListFrame;

namespace Accessibility
{
    class AccessiblePlayerProfile : AccessibleItem
    {
        private readonly Me m_me;

        internal AccessiblePlayerProfile(AccessibleComponent parent, Me me) : base(parent)
        {
            m_me = me;
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string>();

            ret.Add(m_me.nameText.Text);

            ret.AddRange(GetRankedPlayDataModel());

            return ret;
        }

        private List<string> GetRankedPlayDataModel()
        {
            var ret = new List<string>();

            MedalInfoTranslator medalInfo = RankMgr.Get().GetLocalPlayerMedalInfo();

            var rankedMedalText = AccessibleRankedUtils.GetBestRank(medalInfo);

            if (rankedMedalText?.Length > 0)
            {
                ret.Add(rankedMedalText);
            }

            return ret;
        }

        public void CopyBattleTagToClipboard()
        {
            BnetPlayer myPlayer = BnetPresenceMgr.Get().GetMyPlayer();

            var battleTag = myPlayer.GetBattleTag();

            ClipboardUtils.CopyToClipboard(battleTag.ToString());

            UIStatus.Get().AddInfo(LocalizationUtils.Get(LocalizationKey.UI_SOCIAL_BATTLETAG_COPIED_TO_CLIPBOARD));
        }
    }
}
