using System;
using System.Collections.Generic;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // Mercenaries PvP (the village's arena, LettucePlayDisplay; new in the rewrite): your rating, the season's reward
    // tiers, and a team to queue with. Enter on a team selects it (what the screen's team list does), Enter again finds
    // a game through the screen's Play button; the "finding opponent" popup can cancel.
    internal class AccessibleMercenariesPvP : AccessibleScreen
    {
        private static readonly AccessibleMercenariesPvP s_instance = new AccessibleMercenariesPvP();

        internal static AccessibleMercenariesPvP Get() => s_instance;

        private LettucePlayDisplay m_display;
        private MercenariesMenu m_menu;
        private LettuceTeam m_pending;

        internal AccessibleMercenariesPvP Attach(LettucePlayDisplay display)
        {
            if (display != m_display)
            {
                m_display = display;
                m_menu = null;
                m_pending = null;
            }
            return this;
        }

        internal static bool IsReady(LettucePlayDisplay display) => display.IsFinishedLoading(out _);

        private static NetCache.NetCacheMercenariesPlayerInfo Info => NetCache.Get()?.GetNetObject<NetCache.NetCacheMercenariesPlayerInfo>();

        private void BuildMenu()
        {
            m_pending = null;
            // Left and right, each said whole (the player's choice, 12 December 2026): your rating first, then "Season
            // rewards" (Enter reads them all), then your teams; Backspace goes back
            m_menu = MercenariesMenu.Whole(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PVP", "Mercenaries PvP"), GoBack);
            var info = Info;
            if (info != null)
            {
                var lines = new List<string>
                {
                    Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PVP_RATING", "Rating {0}, season best {1}", info.PvpRating, info.PvpSeasonHighestRating),
                    Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PVP_SEASON_REWARDS", "Season rewards"),
                };
                m_menu.AddOption(lines, ReadRewards);
            }
            var teams = CollectionManager.Get().GetTeams();
            var selected = m_display.Field<LettuceTeam>("m_selectedTeam");
            foreach (var team in teams)
            {
                var t = team;
                m_menu.AddOption(MercenariesTravel.TeamLines(t, t == selected), () => Choose(t));
            }
            if (teams.Count == 0)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_TEAMS", "No teams yet"), () => { });
            }
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EDIT_TEAMS", "Edit teams"), () => ClassicGame.PressOnce(this, () => MenuGameExtensions.Call(m_display, "OnCollectionButtonRelease", new object[] { null })));
        }

        // The season's reward tiers by rating (the screen's rating popup)
        private static List<string> RewardLines(NetCache.NetCacheMercenariesPlayerInfo info)
        {
            var lines = new List<string>();
            var records = LettucePlayDisplay.SortedRewardRecords;
            if (info == null || records == null)
            {
                return lines;
            }
            foreach (var record in records)
            {
                bool earned = info.PvpSeasonHighestRating >= record.MinPublicRatingUnlock;
                lines.Add(earned ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PVP_REWARD_EARNED", "Rating {0}: earned", record.MinPublicRatingUnlock) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PVP_REWARD_NOT_YET", "Rating {0}: not yet", record.MinPublicRatingUnlock));
            }
            return lines;
        }

        private void ReadRewards()
        {
            var lines = RewardLines(Info);
            AccessibilityMgr.Output(this, lines.Count == 0 ? LocalizedText.MENU_NO_ITEMS : string.Join(". ", lines));
        }

        private void Choose(LettuceTeam team)
        {
            if (m_pending != team)
            {
                // What the screen's OnTeamSelected does with the chosen team
                m_display.SetField("m_selectedTeam", team);
                GameSaveDataManager.Get().SaveSubkey(new GameSaveDataManager.SubkeySaveRequest(GameSaveKeyId.MERCENARIES, GameSaveKeySubkeyId.MERCENARIES_LAST_SELECTED_PVP_TEAM, team.ID));
                MenuGameExtensions.Call(m_display, "PopulateTeamPreviewData", team);
                if (!team.IsValid() || team.DoesContainDisabledMerc())
                {
                    m_pending = null;
                    AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TEAM_CANT_PLAY", "This team can't play. Edit it in your teams first."));
                    return;
                }
                m_pending = team;
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_FIND_GAME", "Press Enter again to find a game"));
                return;
            }
            m_pending = null;
            AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries PvP find game with team {team.ID}");
            // The game's Play button, with its own checks
            ClassicGame.PressOnce(this, () => MenuGameExtensions.Call(m_display, "OnPlayButtonRelease", new object[] { null }));
        }

        private void GoBack() => ClassicGame.PressOnce(this, () => MenuGameExtensions.Call(m_display, "OnBackButtonRelease", new object[] { null }));

        public void HandleInput()
        {
            if (m_menu == null && m_display != null)
            {
                BuildMenu();
                m_menu.StartReading();
            }
            m_menu?.HandleAccessibleInput();
        }

        public string GetHelp() => m_menu?.GetHelp() ?? "";

        public void OnGainedFocus()
        {
            if (m_display == null)
            {
                return;
            }
            BuildMenu();
            m_menu.StartReading();
        }
    }
}
