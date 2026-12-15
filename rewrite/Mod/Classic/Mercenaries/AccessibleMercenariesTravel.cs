using System;
using System.Collections.Generic;
using Assets;
using Hearthstone;
using Hearthstone.DataModels;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

// New in the rewrite (build 54 had none of it): the way into a bounty. The village's travel point (zone and
// difficulty, AccessibleMercenariesVillage uses ZonePortal), the bounty board (LettuceBountyBoardDisplay) and the team
// picker (LettuceBountyTeamSelectDisplay). Each choice takes two Enters: the first reads what was picked, the second
// goes on. The game's screens choose through widget events; here the same choice is made the way those events do
// (the fields and methods they set and call), and the game's own Play/Back buttons do the rest, so its checks and
// confirmation popups (read by the dialog reader) still apply. ClassicMercenaries.cs makes the screens current.
namespace Accessibility
{
    internal static class MercenariesTravel
    {
        internal static string DifficultyName(LettuceBounty.MercenariesBountyDifficulty difficulty)
        {
            var key = $"GLUE_LETTUCE_{difficulty}_SUB_BUTTON";
            var text = GameStrings.Get(key);
            return string.IsNullOrEmpty(text) || text == key ? difficulty.ToString().ToLowerInvariant() : text;
        }

        internal static LettuceVillageDisplay.LettuceSceneTransitionPayload Payload(object display) =>
            display?.Field<object>("m_sceneTransitionPayload") as LettuceVillageDisplay.LettuceSceneTransitionPayload;

        // The travel point with a bounty already under way goes straight to its map: LettuceVillageZonePortal's
        // TryNavigatingDirectlyToMap builds the same payload, but hands it to the village screen by an event sent up
        // from the portal's object, which got lost right after the travel point was built (nothing happened). Here
        // the village screen is asked directly, as its TRANSITION_SCENE handler does (new in the rewrite).
        internal static bool TryGoToActiveMap()
        {
            var map = NetCache.Get()?.GetNetObject<NetCache.NetCacheLettuceMap>()?.Map;
            if (map == null || !map.Active)
            {
                return false;
            }
            var bounty = GameDbf.LettuceBounty.GetRecord((int)map.BountyId);
            var set = bounty == null ? null : GameDbf.LettuceBountySet.GetRecord(bounty.BountySetId);
            var display = UnityEngine.Object.FindFirstObjectByType<LettuceVillageDisplay>();
            if (set == null || display == null)
            {
                return false;
            }
            var payload = new LettuceVillageDisplay.LettuceSceneTransitionPayload
            {
                m_SelectedBountySet = set,
                m_DifficultyMode = bounty.DifficultyMode
            };
            if (set.IsTutorial)
            {
                payload.m_SelectedBounty = GameDbf.LettuceBounty.GetRecord(r => r.BountySetId == set.ID);
            }
            HearthstoneAccess.ModLog.Info($"mercenaries: travel point goes to the bounty under way ({bounty.ID})");
            if (!Network.IsLoggedIn())
            {
                DialogManager.Get().ShowReconnectHelperDialog();
                return true;
            }
            display.SetNextModeAndHandleTransition(SceneMgr.Mode.LETTUCE_MAP, SceneMgr.TransitionHandlerType.NEXT_SCENE, payload);
            return true;
        }

        // A team in a list you move through with left and right, as a deck is (rewrite, 6 December 2026): its name (and
        // whether it's the selected one), then its mercenaries, then what stops it playing
        internal static List<string> TeamLines(LettuceTeam team, bool selected)
        {
            var names = new List<string>();
            foreach (var merc in team.GetMercs())
            {
                names.Add(!string.IsNullOrEmpty(merc.m_mercName) ? merc.m_mercName : DefLoader.Get().GetEntityDef(merc.GetCardId())?.GetName() ?? "");
            }
            string name = names.Count == 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TEAM_EMPTY", "{0}, empty", team.Name) : team.Name;
            var lines = new List<string> { selected ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TEAM_SELECTED", "{0}, selected", name) : name };
            if (names.Count > 0)
            {
                lines.Add(string.Join(", ", names));
            }
            if (!team.IsValid())
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TEAM_NOT_COMPLETE", "not complete"));
            }
            if (team.DoesContainDisabledMerc())
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TEAM_HAS_DISABLED", "has a mercenary that can't play"));
            }
            return lines;
        }
    }

    // The travel point's zones (part of the village screen)
    internal class MercenariesZonePortal
    {
        private readonly AccessibleComponent m_owner;
        private LettuceLobbyChooserSubButton m_pending;

        internal MercenariesZonePortal(AccessibleComponent owner)
        {
            m_owner = owner;
        }

        private static List<ChooserButton> Buttons(LettuceVillageZonePortal portal) =>
            portal?.Field<LettuceLobbyChooserTray>("m_lettuceLobbyChooserTray")?.Field<List<ChooserButton>>("m_ChooserButtons") ?? new List<ChooserButton>();

        // What the menu is made from (it's rebuilt when this changes: the buttons arrive after the popup opens)
        internal static string Signature(LettuceVillageZonePortal portal)
        {
            int count = 0;
            foreach (var button in Buttons(portal))
            {
                count += button?.GetSubButtons()?.Length ?? 0;
            }
            return "zones" + count;
        }

        internal MercenariesMenu BuildMenu(LettuceVillageZonePortal portal, Action close)
        {
            m_pending = null;
            var menu = new MercenariesMenu(m_owner, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TRAVEL", "Travel"), close);
            foreach (var button in Buttons(portal))
            {
                if (button == null)
                {
                    continue;
                }
                foreach (var sub in button.GetSubButtons() ?? new ChooserSubButton[0])
                {
                    if (!(sub is LettuceLobbyChooserSubButton zone) || zone.GetBountySetRecord() == null)
                    {
                        continue;
                    }
                    var parts = new List<string> { zone.GetBountySetRecord().Name?.GetString() ?? "", MercenariesTravel.DifficultyName(zone.GetDifficulty()) };
                    if (zone.GetLockedReason() != MercenariesDataUtil.MercenariesBountyLockedReason.UNLOCKED)
                    {
                        parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LOCKED", "locked"));
                    }
                    menu.AddOption(AccessibleSpeechUtils.CombineLines(parts), () => Choose(portal, zone));
                }
            }
            if (Buttons(portal).Count == 0)
            {
                menu.AddOption(LocalizedText.GLOBAL_LOADING, () => { });
            }
            menu.AddOption(GameStrings.Get("GLOBAL_BUTTON_CLOSE"), close);
            return menu;
        }

        private void Choose(LettuceVillageZonePortal portal, LettuceLobbyChooserSubButton zone)
        {
            var data = portal.Field<MercenaryVillageZonePortalDataModel>("m_dataModel");
            if (m_pending != zone)
            {
                // The game's own selection (LettuceLobbyChooserTray.ButtonModeSelected, then the portal's OnModeSelected)
                zone.TriggerRelease();
                m_pending = zone;
                if (data != null && data.IsSelectedModeLocked)
                {
                    m_pending = null;
                    AccessibilityMgr.Output(m_owner, string.IsNullOrEmpty(data.SelectedModeLockedReason) ? Text.Get("ACCESSIBILITY_SCREEN_MISSION_LOCKED", "Locked") : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LOCKED_REASON", "Locked. {0}", data.SelectedModeLockedReason));
                    return;
                }
                var description = data?.SelectedZoneDescription;
                AccessibilityMgr.Output(m_owner, string.IsNullOrEmpty(description) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_TRAVEL", "Press Enter again to travel") : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_TRAVEL_DESCRIBED", "{0} Press Enter again to travel", description));
                return;
            }
            m_pending = null;
            var choose = portal.Field<PlayButton>("m_chooseButton");
            if (choose == null)
            {
                return;
            }
            AccessibilityMgr.Output(m_owner, LocalizedText.GLOBAL_LOADING);
            choose.TriggerRelease();
        }
    }

    // The bounty board
    internal class AccessibleMercenariesBountyBoard : AccessibleScreen
    {
        private static readonly AccessibleMercenariesBountyBoard s_instance = new AccessibleMercenariesBountyBoard();

        internal static AccessibleMercenariesBountyBoard Get() => s_instance;

        private LettuceBountyBoardDisplay m_display;
        private MercenariesMenu m_menu;
        private int m_pending = -1;

        internal AccessibleMercenariesBountyBoard Attach(LettuceBountyBoardDisplay display)
        {
            if (display != m_display)
            {
                m_display = display;
                m_menu = null;
                m_pending = -1;
            }
            return this;
        }

        private LettuceBountyBoardDataModel Data => m_display?.Field<LettuceBountyBoardDataModel>("m_bountyBoardDataModel");

        private void BuildMenu()
        {
            m_pending = -1;
            var data = Data;
            // Left and right, each bounty said whole (the player's choice, 12 December 2026); Backspace goes back
            m_menu = MercenariesMenu.Whole(this, string.IsNullOrEmpty(data?.HeaderText) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BOUNTIES", "Bounties") : data.HeaderText, GoBack);
            if (data?.Bounties != null)
            {
                foreach (var bounty in data.Bounties)
                {
                    var b = bounty;
                    m_menu.AddOption(BountyLines(b), () => Choose(b));
                }
            }
            if (data?.DifficultyMode == LettuceBounty.MercenariesBountyDifficulty.MYTHIC)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MYTHIC_LEVEL_OPTION", "Mythic level {0}, Enter to change", m_display.CurrentMythicLevel), ChooseMythicLevel);
            }
        }

        // The mythic level slider as a list of its stops (1, then steps of 5, as the slider moves); choosing one does what
        // the selector's Set button does (new in the rewrite)
        private void ChooseMythicLevel()
        {
            var info = NetCache.Get()?.GetNetObject<NetCache.NetCacheMercenariesPlayerInfo>();
            if (info == null)
            {
                AccessibilityMgr.Output(this, LocalizedText.GLOBAL_LOADING);
                return;
            }
            int min = info.MinMythicBountyLevel == 1 ? 1 : (int)(Math.Ceiling(info.MinMythicBountyLevel / 5f) * 5);
            int max = (int)(Math.Floor(info.MaxMythicBountyLevel / 5f) * 5);
            var levels = new List<int>();
            if (min == 1)
            {
                levels.Add(1);
            }
            for (int level = Math.Max(5, min); level <= max; level += 5)
            {
                levels.Add(level);
            }
            if (levels.Count == 0)
            {
                levels.Add(Math.Max(1, info.MinMythicBountyLevel));
            }
            m_menu = new MercenariesMenu(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MYTHIC_LEVEL", "Mythic level"), BuildMenuAndRead);
            foreach (var level in levels)
            {
                int l = level;
                m_menu.AddOption(l == m_display.CurrentMythicLevel ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LEVEL_CURRENT", "Level {0}, current", l) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LEVEL_NUMBER", "Level {0}", l), () =>
                {
                    // The setter is private; the game's SET_MYTHIC_LEVEL sets it the same way
                    typeof(LettuceBountyBoardDisplay).GetProperty("CurrentMythicLevel")?.GetSetMethod(true)?.Invoke(m_display, new object[] { l });
                    LettuceVillageDataUtil.UpdateCurrentSavedMythicBountyLevel(l);
                    AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries mythic level {l}");
                    BuildMenuAndRead();
                });
            }
            m_menu.AddOption(LocalizedText.SCREEN_GO_BACK, BuildMenuAndRead);
            m_menu.StartReading();
        }

        private void BuildMenuAndRead()
        {
            BuildMenu();
            m_menu.StartReading();
        }

        // Rewrite fix (6 December 2026, the player's log: "Level 4. Ferocious Quilboar. Level 4. Completed"): unless a
        // bounty has a poster name of its own, the game's poster says just its level ("Level 4"), and the level was said
        // again after the boss. Now the boss's name comes first, then the level once.
        private static List<string> BountyLines(LettuceBountyDataModel bounty)
        {
            var record = GameDbf.LettuceBounty.GetRecord(bounty.BountyId);
            var parts = new List<string>();
            string poster = bounty.PosterText;
            string bossName = null;
            bool hasBoss = record != null && LettuceVillageDataUtil.TryGetBountyBossData(record, out bossName, out var _) && !string.IsNullOrEmpty(bossName);
            bool posterIsLevel = record != null && !string.IsNullOrEmpty(poster) && poster == GameStrings.Format("GLUE_LETTUCE_BOUNTY_POSTER_TEXT", record.BountyLevel);
            if (!string.IsNullOrEmpty(poster) && !(posterIsLevel && hasBoss))
            {
                parts.Add(poster);
            }
            if (hasBoss && bossName != poster)
            {
                parts.Add(bossName);
            }
            if (record != null && !(posterIsLevel && !hasBoss))
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LEVEL", "level {0}", record.BountyLevel));
            }
            if (bounty.IsComingSoon)
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COMING_SOON_ITEM", "coming soon"));
            }
            else if (bounty.IsLocked || bounty.IsEventLocked)
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LOCKED", "locked"));
            }
            else if (bounty.Complete)
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COMPLETED", "completed"));
            }
            if (bounty.IsNew)
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEW", "new"));
            }
            if (bounty.BestMythicLevel > 0)
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BEST_MYTHIC_LEVEL", "best mythic level {0}", bounty.BestMythicLevel));
            }
            return parts;
        }

        private void Choose(LettuceBountyDataModel bounty)
        {
            var record = GameDbf.LettuceBounty.GetRecord(bounty.BountyId);
            if (record == null)
            {
                return;
            }
            bool playable = !bounty.IsDisabled && !bounty.IsLocked && !bounty.IsComingSoon && bounty.Available;
            if (!playable)
            {
                AccessibilityMgr.Output(this, bounty.IsComingSoon ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COMING_SOON", "Coming soon") : Text.Get("ACCESSIBILITY_SCREEN_MISSION_LOCKED", "Locked"));
                return;
            }
            if (m_pending != bounty.BountyId)
            {
                m_pending = bounty.BountyId;
                var lines = new List<string>();
                // The game gives the descriptions as text keys (its screen looks them up) and the rewards as a list
                var items = LettuceVillageDataUtil.GetFinalBossRewards(record, out string rewards, out string extra);
                if (!string.IsNullOrEmpty(rewards))
                {
                    lines.Add(GameStrings.Get(rewards));
                }
                var names = new List<string>();
                foreach (var item in items)
                {
                    if (item?.MercenaryCoin != null && !string.IsNullOrEmpty(item.MercenaryCoin.MercenaryName))
                    {
                        names.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NAMED_COINS", "{0} coins", item.MercenaryCoin.MercenaryName));
                    }
                    else if (item?.ItemType == RewardItemType.MERCENARY_RENOWN)
                    {
                        names.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_RENOWN", "Renown"));
                    }
                }
                if (names.Count > 0)
                {
                    lines.Add(string.Join(", ", names) + ".");
                }
                if (!string.IsNullOrEmpty(extra))
                {
                    lines.Add(GameStrings.Get(extra));
                }
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_CHOOSE_TEAM", "Press Enter again to choose your team"));
                AccessibilityMgr.Output(this, string.Join(" ", lines));
                return;
            }
            m_pending = -1;
            if (!(NetCache.Get().GetNetObject<NetCache.NetCacheFeatures>()?.Games?.MercenariesAI ?? false))
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BOUNTIES_UNAVAILABLE", "Bounties are unavailable right now"));
                return;
            }
            // What the board's OnBountySelected does with the chosen bounty, then its Play button
            var payload = MercenariesTravel.Payload(m_display);
            if (payload == null)
            {
                return;
            }
            payload.m_SelectedBounty = record;
            var data = Data;
            if (data != null)
            {
                data.CurrentSelectedBountyRecordId = record.ID;
            }
            AccessibilityMgr.Output(this, LocalizedText.GLOBAL_LOADING);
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

    // The team picker before a bounty
    internal class AccessibleMercenariesTeamSelect : AccessibleScreen
    {
        private static readonly AccessibleMercenariesTeamSelect s_instance = new AccessibleMercenariesTeamSelect();

        internal static AccessibleMercenariesTeamSelect Get() => s_instance;

        private LettuceBountyTeamSelectDisplay m_display;
        private MercenariesMenu m_menu;
        private LettuceTeam m_pending;

        internal AccessibleMercenariesTeamSelect Attach(LettuceBountyTeamSelectDisplay display)
        {
            if (display != m_display)
            {
                m_display = display;
                m_menu = null;
                m_pending = null;
            }
            return this;
        }

        internal static bool IsReady(LettuceBountyTeamSelectDisplay display) =>
            display.Field<bool>("m_playButtonFinishedLoading") && display.Field<bool>("m_teamListFinishedLoading");

        private List<LettuceTeam> Teams() => m_display.Field<List<LettuceTeam>>("m_teamList") ?? CollectionManager.Get().GetTeams();

        private void BuildMenu()
        {
            m_pending = null;
            var header = (MenuGameExtensions.Call(m_display, "GetBountyTeamSelectDataModel") as LettuceBountyTeamSelectDataModel)?.HeaderText;
            // Left and right, each team said whole (the player's choice, 12 December 2026); Backspace goes back
            m_menu = MercenariesMenu.Whole(this, string.IsNullOrEmpty(header) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CHOOSE_TEAM", "Choose a team") : header, GoBack);
            var teams = Teams();
            foreach (var team in teams)
            {
                var t = team;
                m_menu.AddOption(MercenariesTravel.TeamLines(t, false), () => Choose(t));
            }
            if (teams.Count == 0)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_TEAMS", "No teams yet"), () => { });
            }
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EDIT_TEAMS", "Edit teams"), () => ClassicGame.PressOnce(this, () => MenuGameExtensions.Call(m_display, "OnCollectionButtonRelease", new object[] { null })));
        }

        private void Choose(LettuceTeam team)
        {
            if (m_pending != team)
            {
                // What the screen's OnTeamSelected does with the chosen team
                m_pending = team;
                m_display.SetField("m_selectedTeam", team);
                var payload = MercenariesTravel.Payload(m_display);
                if (payload != null)
                {
                    payload.m_TeamId = team.ID;
                }
                GameSaveDataManager.Get().SaveSubkey(new GameSaveDataManager.SubkeySaveRequest(GameSaveKeyId.MERCENARIES, GameSaveKeySubkeyId.MERCENARIES_LAST_SELECTED_PVP_TEAM, team.ID));
                MenuGameExtensions.Call(m_display, "PopulateTeamPreviewData", team);
                if (!team.IsValid() || team.DoesContainDisabledMerc())
                {
                    m_pending = null;
                    AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TEAM_CANT_PLAY", "This team can't play. Edit it in your teams first."));
                    return;
                }
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_START", "Press Enter again to start"));
                return;
            }
            m_pending = null;
            // The game's Play button: its own checks and the team lock confirmation follow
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
