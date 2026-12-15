using System;
using Accessibility;
using Blizzard.T5.Core;
using UnityEngine;

namespace HearthstoneAccess
{
    // Roadmap Phase 7 (matches), log only: the values build 54's match code still reads off the screen, worked out from
    // the game's data the way the game's own code draws them, for Beside.Value. Each names the game method it mirrors.
    internal static class MatchData
    {
        // Battlegrounds leaderboard: PlayerLeaderboardRecentCombatsPanel.SetRaces, from the counts the overlay passes it
        // (PlayerLeaderboardPlayerOverlay.m_raceCounts): the tribe with the most minions, minions of every tribe counting
        // for each; "Mixed" when two tie or none leads; nothing on an empty board. Null when the counts can't be read.
        internal static string MainTribe(PlayerLeaderboardPlayerOverlay overlay)
        {
            var counts = overlay == null ? null : overlay.Field<Map<TAG_RACE, int>>("m_raceCounts");
            if (counts == null)
            {
                return null;
            }
            int all = counts.ContainsKey(TAG_RACE.ALL) ? counts[TAG_RACE.ALL] : 0;
            var best = TAG_RACE.ALL;
            int top = all;
            int second = 0;
            foreach (var pair in counts)
            {
                if (pair.Key == TAG_RACE.ALL)
                {
                    continue;
                }
                int n = pair.Value + all;
                if (n >= top && n > 0)
                {
                    second = top;
                    top = n;
                    best = pair.Key;
                }
                else if (n >= second && n > 0)
                {
                    second = n;
                }
            }
            if (best == TAG_RACE.ALL || top == second)
            {
                return top == 0 ? "" : GameStrings.Get("GLOBAL_RACE_MIXED_BATTLEGROUNDS");
            }
            return AccessibleSpeechUtils.CombineWordsWithColon(GameStrings.GetRaceNameBattlegrounds(best), top.ToString());
        }

        // MulliganTimer.Update draws ":ss" from its countdown (ComputeCountdownRemainingSec, rounded). The text may be a
        // frame old, so the second a tenth of a second earlier counts too. Null before the timer is set.
        internal static string MulliganSeconds(MulliganTimer timer, string drawn)
        {
            if (timer == null || !timer.Field<bool>("m_remainingTimeSet"))
            {
                return null;
            }
            float remaining = timer.ComputeCountdownRemainingSec();
            return MenuData.OneOf(drawn, Seconds(remaining), Seconds(remaining + 0.1f));
        }

        private static string Seconds(float remaining) => $":{Math.Max(0, Mathf.RoundToInt(remaining)):D2}";
    }
}
