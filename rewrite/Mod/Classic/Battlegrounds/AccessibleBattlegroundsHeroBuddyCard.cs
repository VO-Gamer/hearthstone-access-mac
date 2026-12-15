using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Accessibility
{
    class AccessibleBattlegroundsHeroBuddyCard : AccessibleBattlegroundsCard
    {
        private Card m_heroCard;

		internal AccessibleBattlegroundsHeroBuddyCard(AccessibleComponent parent, Card card, Card heroCard) : base(parent, card)
        {
m_heroCard = heroCard;
        }

		internal override List<string> GetLines()
		{
            var ret = new List<string>();

            ret.AddRange(AccessibleCardUtils.GetHeroBuddyCardLinesForHeroCard(m_heroCard.GetEntity()));

            ret.Insert(1, AccessibleCardUtils.GetCost(m_card));

            return ret;
		}
	}
}
