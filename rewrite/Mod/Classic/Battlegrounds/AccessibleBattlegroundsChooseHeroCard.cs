using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Accessibility
{
    class AccessibleBattlegroundsChooseHeroCard : AccessibleBattlegroundsCard
    {
		internal AccessibleBattlegroundsChooseHeroCard(AccessibleComponent parent, Card card) : base(parent, card)
        {
        }

		internal override List<string> GetLines()
		{
            var ret = new List<string>();

            var entity = m_card.GetEntity();

            ret.Add(entity.GetName());

            var armor = entity.GetArmor();

            if (armor > 0)
			{
                ret.Add(LocalizationUtils.Format(LocalizationKey.READ_HERO_CARD_ARMOR, armor));
			}

            try
			{
                var cardId = entity.GetCardId();
                ret.AddRange(AccessibleCardUtils.GetHeroPowerCardLinesForHeroCard(cardId));
                if (GameState.Get().BattlegroundAllowBuddies())
                {
                    ret.AddRange(AccessibleCardUtils.GetHeroBuddyCardLinesForHeroCard(entity));
                }
			}
            catch (Exception e)
			{
                AccessibilityUtils.LogFatalError(e);
			}

            return ret;
		}
	}
}
