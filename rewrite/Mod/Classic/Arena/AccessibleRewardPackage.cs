using System;
using System.Collections.Generic;
using static RewardBoxesDisplay;

namespace Accessibility
{
    class AccessibleRewardPackage : AccessibleItem
    {
        internal RewardBoxData RewardBoxData { get; }

        internal AccessibleRewardData RewardData { get; }

        internal bool Open { get; set; }

        internal AccessibleRewardPackage(AccessibleComponent parent, RewardBoxData rewardBoxData, RewardData rewardData) : base(parent)
        {
            RewardBoxData = rewardBoxData;
            RewardData = new AccessibleRewardData(parent, rewardData);
        }

        internal override List<string> GetLines()
        {
            if (!Open)
            {
                var ret = new List<string>();
                ret.Add(LocalizationUtils.Get(LocalizationKey.UI_REWARD_TYPE_REWARD_PACKAGE));
                return ret;
            }
            else
            {
                return RewardData.GetLines();
            }
        }
    }
}
