using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using static FriendListFrame;

// The game's PlayerLeaderboardSoloTeam is internal: held as its public base class, PlayerLeaderboardTeam
namespace Accessibility
{
    class AccessiblePlayerLeaderboardSoloTeam : AccessiblePlayerLeaderboardTeam
    {
        internal AccessiblePlayerLeaderboardSoloTeam(AccessibleComponent parent, PlayerLeaderboardTeam team) : base(parent, team)
        {
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string>();
            var card = GetCard();
            if (card == null)
            {
                return ret;
            }
            var heroEntity = card.Entity;

            AccessibleCardUtils.AddLineIfExists(GetName(heroEntity), ret);
            AccessibleCardUtils.AddLineIfExists(GetPlace(), ret);
            AddHealthAndArmorLines(heroEntity, ret);
            AccessibleCardUtils.AddLineIfExists(GetTavernTier(heroEntity), ret);
            AccessibleCardUtils.AddLineIfExists(GetRacesText(card.m_overlay?.RecentCombatsPanel()), ret);
            AccessibleCardUtils.AddLineIfExists(GetTriplesText(heroEntity), ret);

            AddCombatInfoLines(heroEntity, ret);
            MacAddOns.Each("AddLeaderboardLines", a => a.AddLeaderboardLines(heroEntity, ret));

            return ret;
        }

    }
}
