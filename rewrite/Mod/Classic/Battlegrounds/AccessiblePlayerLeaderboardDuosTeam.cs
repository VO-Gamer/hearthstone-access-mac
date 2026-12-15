using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using static FriendListFrame;

// The game's PlayerLeaderboardDuosTeam is internal: held as its public base class, PlayerLeaderboardTeam
namespace Accessibility
{
    class AccessiblePlayerLeaderboardDuosTeam : AccessiblePlayerLeaderboardTeam
    {
        internal AccessiblePlayerLeaderboardDuosTeam(AccessibleComponent parent, PlayerLeaderboardTeam team) : base(parent, team)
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

            var members = m_team.Members;
            var names = new List<string>();
            foreach (var member in members)
            {
                if (member != null && member.Entity != null)
                {
                    names.Add(GetName(member.Entity));
                }
            }
            var separator = LocalizationUtils.Get(LocalizationKey.FORMATTING_LIST_FINAL_SEPARATOR);
            AccessibleCardUtils.AddLineIfExists(string.Join($" {separator} ", names), ret);
            AccessibleCardUtils.AddLineIfExists(GetPlace(), ret);
            AddHealthAndArmorLines(card.Entity, ret);

            foreach (var member in members)
            {
                if (member != null && member.Entity != null)
                {
                    AddHeroSummary(member, ret);
                }
            }

            return ret;
        }

        private void AddHeroSummary(PlayerLeaderboardCard card, List<string> ret)
        {
            var heroEntity = card.Entity;

            AccessibleCardUtils.AddLineIfExists(GetName(heroEntity), ret);
            AccessibleCardUtils.AddLineIfExists(GetTavernTier(heroEntity), ret);
            AccessibleCardUtils.AddLineIfExists(GetRacesText(card.m_overlay?.RecentCombatsPanel()), ret);
            AccessibleCardUtils.AddLineIfExists(GetTriplesText(heroEntity), ret);

            AddCombatInfoLines(heroEntity, ret);
            MacAddOns.Each("AddLeaderboardLines", a => a.AddLeaderboardLines(heroEntity, ret));
        }
    }
}
