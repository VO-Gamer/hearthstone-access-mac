using System;
using System.Collections.Generic;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // A Mercenaries friendly challenge (LettuceFriendlyDisplay; new in the rewrite): pick a team, then lock it in with
    // the screen's Play button; the game waits for your friend (its popup can cancel). Back leaves the challenge.
    internal class AccessibleMercenariesFriendly : AccessibleScreen
    {
        private static readonly AccessibleMercenariesFriendly s_instance = new AccessibleMercenariesFriendly();

        internal static AccessibleMercenariesFriendly Get() => s_instance;

        private LettuceFriendlyDisplay m_display;
        private MercenariesMenu m_menu;
        private LettuceTeam m_pending;

        internal AccessibleMercenariesFriendly Attach(LettuceFriendlyDisplay display)
        {
            if (display != m_display)
            {
                m_display = display;
                m_menu = null;
                m_pending = null;
            }
            return this;
        }

        internal static bool IsReady(LettuceFriendlyDisplay display) => display.IsFinishedLoading(out _);

        // The screen's list (your teams, or the ones a friend shared)
        private List<LettuceTeam> Teams() => m_display.Field<List<LettuceTeam>>("m_teamListInUse") ?? CollectionManager.Get().GetTeams();

        private void BuildMenu()
        {
            m_pending = null;
            // Left and right, each team said whole (the player's choice, 12 December 2026); Backspace leaves the challenge
            m_menu = MercenariesMenu.Whole(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_FRIENDLY_CHALLENGE", "Mercenaries friendly challenge"), GoBack);
            var selected = m_display.Field<LettuceTeam>("m_selectedTeam");
            var teams = Teams();
            foreach (var team in teams)
            {
                var t = team;
                m_menu.AddOption(MercenariesTravel.TeamLines(t, t == selected), () => Choose(t));
            }
            if (teams.Count == 0)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_TEAMS", "No teams yet"), () => { });
            }
        }

        private void Choose(LettuceTeam team)
        {
            if (m_pending != team)
            {
                // What the screen's OnTeamSelected does with the chosen team
                m_display.SetField("m_selectedTeam", team);
                if (m_display.Field<List<LettuceTeam>>("m_remoteTeamList") == null)
                {
                    GameSaveDataManager.Get().SaveSubkey(new GameSaveDataManager.SubkeySaveRequest(GameSaveKeyId.MERCENARIES, GameSaveKeySubkeyId.MERCENARIES_LAST_SELECTED_PVP_TEAM, team.ID));
                }
                MenuGameExtensions.Call(m_display, "PopulateTeamPreviewData", team);
                MenuGameExtensions.Call(m_display, "UpdatePlayButton");
                if (!team.IsValid() || team.DoesContainDisabledMerc())
                {
                    m_pending = null;
                    AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TEAM_CANT_PLAY", "This team can't play. Edit it in your teams first."));
                    return;
                }
                m_pending = team;
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_LOCK_IN", "Press Enter again to lock in this team"));
                return;
            }
            m_pending = null;
            AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries friendly lock in team {team.ID}");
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
