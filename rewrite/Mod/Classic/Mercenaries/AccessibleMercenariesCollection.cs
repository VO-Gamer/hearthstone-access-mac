using System;
using System.Collections.Generic;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // Mercenaries Tavern (collection) — macOS port addition: mercenaries, ability upgrades, equipment and teams as menus
    class AccessibleMercenariesCollection : AccessibleScreen
    {
        private enum State { LOADING, MAIN, MERC_LIST, TEAM_LIST, DETAIL, TEAM_EDIT, TEAM_ADD, RECRUIT };

        private State m_curState = State.LOADING;

        // The part of the main screen the player picked; DETAIL and TEAM_EDIT come from the game's own state
        private State m_mainSubState = State.MAIN;

        private bool m_addingToTeam;

        private LettuceCollectionDisplay m_display;

        private MercenariesMenu m_menu;

        private string m_signature;

        private float m_nextPoll;

        private LettuceAbility m_pendingUpgrade;

        // An upgrade sent to the server, said when it comes through (build 54 only said "Upgrading")
        private LettuceAbility m_upgradeSent;
        private int m_upgradeSentTier;
        private float m_upgradeSentAt;

        private static AccessibleMercenariesCollection s_instance = new AccessibleMercenariesCollection();

        internal static AccessibleMercenariesCollection Get()
        {
            return s_instance;
        }

        internal void OnCollectionReady(LettuceCollectionDisplay display)
        {
            if (!MercenariesAccessibilityUtils.IsSupportEnabled())
            {
                return;
            }
            try
            {
                m_display = display;
                m_curState = State.LOADING;
                m_mainSubState = State.MAIN;
                m_addingToTeam = false;
                m_menu = null;
                m_signature = null;
                m_pendingUpgrade = null;
                AccessibilityUtils.LogDebug("[MacDiag] Mercenaries collection ready");
                AccessibilityMgr.SetScreen(this);
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        private State GetWantedState()
        {
            if (m_display == null)
            {
                return State.LOADING;
            }
            if (m_display.IsMercenaryDetailsDisplayActive())
            {
                return State.DETAIL;
            }
            if (CollectionManager.Get()?.GetEditingTeam() != null)
            {
                return m_addingToTeam ? State.TEAM_ADD : State.TEAM_EDIT;
            }
            m_addingToTeam = false;
            return m_mainSubState;
        }

        public void HandleInput()
        {
            if (m_display == null)
            {
                // The tavern closed without another screen taking over
                AccessibleMercenariesVillage.Get().TryRefocus();
                return;
            }
            try
            {
                if (Time.realtimeSinceStartup >= m_nextPoll)
                {
                    m_nextPoll = Time.realtimeSinceStartup + 0.25f;
                    CheckUpgradeDone();
                    var wanted = GetWantedState();
                    if (wanted != m_curState)
                    {
                        AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries collection state {m_curState} -> {wanted}");
                        m_curState = wanted;
                        m_pendingUpgrade = null;
                        SetupMenu(true);
                    }
                    else
                    {
                        var signature = BuildSignature();
                        if (signature != m_signature)
                        {
                            SetupMenu(false);
                        }
                    }
                }
                m_menu?.HandleAccessibleInput();
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        private void CheckUpgradeDone()
        {
            if (m_recruitSent != null && m_recruitSent.m_owned)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_RECRUITED", "Recruited {0}", GetMercName(m_recruitSent)));
                m_recruitSent = null;
            }
            else if (m_recruitSent != null && Time.realtimeSinceStartup - m_recruitSentAt > 15f)
            {
                m_recruitSent = null;
            }
            if (m_upgradeSent == null)
            {
                return;
            }
            if (m_upgradeSent.m_tier >= m_upgradeSentTier)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UPGRADED_TO_TIER", "Upgraded to tier {0}", m_upgradeSent.m_tier));
                m_upgradeSent = null;
            }
            else if (Time.realtimeSinceStartup - m_upgradeSentAt > 15f)
            {
                m_upgradeSent = null;
            }
        }

        // The village tutorial's "upgrade an ability" step (new in the rewrite: the game points at one mercenary and one
        // ability on screen; here they're marked and the tutorial line goes to them)
        private bool TutorialActive => m_display != null && m_display.TutorialShouldShowAbilityUpgrade();

        private static LettuceMercenary TutorialMerc()
        {
            foreach (var merc in GetOwnedMercenaries())
            {
                if (merc.CanAnyAbilityBeUpgraded())
                {
                    return merc;
                }
            }
            return null;
        }

        private string TutorialText()
        {
            var text = m_display.Field<Notification>("m_helpPopup")?.speechUberText?.Text;
            return string.IsNullOrEmpty(text) ? GameStrings.Get("GLUE_LETTUCE_COLLECTION_TUTORIAL01") : text;
        }

        #region Data

        private static List<LettuceMercenary> GetOwnedMercenaries()
        {
            var result = CollectionManager.Get().FindMercenaries(null, true, null, null, true).m_mercenaries;
            return result ?? new List<LettuceMercenary>();
        }

        private static string GetMercName(LettuceMercenary merc)
        {
            if (!string.IsNullOrEmpty(merc.m_mercName))
            {
                return merc.m_mercName;
            }
            return DefLoader.Get().GetEntityDef(merc.GetCardId())?.GetName() ?? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UNKNOWN_NAME", "Mercenary");
        }

        private static string GetRole(LettuceMercenary merc)
        {
            var def = DefLoader.Get().GetEntityDef(merc.GetCardId());
            return def == null ? "" : MercenariesAccessibilityUtils.GetRoleName(def.GetTag<TAG_ROLE>(GAME_TAG.LETTUCE_ROLE));
        }

        private static string DescribeMerc(LettuceMercenary merc, bool brief)
        {
            return AccessibleSpeechUtils.CombineLines(MercLines(merc, brief));
        }

        // The same, a line each (the name first), for the lists you move through with left and right
        private static List<string> MercLines(LettuceMercenary merc, bool brief)
        {
            var lines = new List<string>();
            lines.Add(GetMercName(merc));
            lines.Add(merc.IsMaxLevel() ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MAX_LEVEL", "max level {0}", merc.m_level) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LEVEL", "level {0}", merc.m_level));
            var role = GetRole(merc);
            if (!string.IsNullOrEmpty(role)) lines.Add(role);
            if (!brief)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ATTACK_HEALTH", "{0} attack, {1} health", merc.m_attack, merc.m_health));
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COINS", "{0} coins", merc.m_currencyAmount));
            }
            if (merc.CanAnyCardBeUpgraded()) lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UPGRADE_AVAILABLE", "upgrade available"));
            return lines;
        }

        // Without the tier digit the card names carry ("Crusader's Blow 1")
        private static string AbilityName(LettuceAbility ability)
        {
            string name = DefLoader.Get().GetEntityDef(ability.GetCardId())?.GetName();
            if (string.IsNullOrEmpty(name))
            {
                name = ability.GetCardName();
            }
            return System.Text.RegularExpressions.Regex.Replace(name ?? "", @"\s+\d+$", "");
        }

        private static string DescribeAbility(LettuceMercenary merc, LettuceAbility ability, bool isEquipment)
        {
            var lines = new List<string>();
            var def = DefLoader.Get().GetEntityDef(ability.GetCardId());
            string name = AbilityName(ability);
            lines.Add(isEquipment ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EQUIPMENT", "Equipment: {0}", name) : name);

            if (isEquipment)
            {
                if (!ability.Owned)
                {
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NOT_OWNED", "not owned"));
                }
                else if (merc.GetSlottedEquipment() == ability)
                {
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EQUIPPED_STATUS", "equipped"));
                }
            }
            else if (merc.m_level < ability.m_unlockLevel)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_UNLOCKS_AT_LEVEL", "unlocks at level {0}", ability.m_unlockLevel));
            }

            int maxTier = ability.GetMaxTier();
            if (maxTier > 1)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_TIER", "tier {0} of {1}", ability.m_tier, maxTier));
            }

            if (!isEquipment && def != null)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_SPEED", "speed {0}", def.GetCost()));
                int cooldown = def.GetTag(GAME_TAG.LETTUCE_COOLDOWN_CONFIG);
                if (cooldown > 0)
                {
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_COOLDOWN", "cooldown {0} |4(turn,turns)", cooldown));
                }
            }

            string text = def?.GetCardTextInHand();
            if (!string.IsNullOrEmpty(text))
            {
                lines.Add(text);
            }

            bool unlocked = isEquipment ? ability.Owned : merc.m_level >= ability.m_unlockLevel;
            if (unlocked && ability.m_tier < maxTier)
            {
                int cost = ability.GetNextUpgradeCost();
                lines.Add(merc.IsCardReadyForUpgrade(ability) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_UPGRADE_AVAILABLE", "upgrade available for {0} coins", cost) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABILITY_NEXT_UPGRADE", "next upgrade costs {0} coins", cost));
            }
            return AccessibleSpeechUtils.CombineLines(lines);
        }

        private string BuildSignature()
        {
            var parts = new List<string> { m_curState.ToString() };
            switch (m_curState)
            {
                case State.DETAIL:
                    var merc = m_display.GetMercenaryDetailsDisplay()?.GetCurrentlyDisplayedMercenary();
                    if (merc != null)
                    {
                        parts.Add(merc.ID.ToString());
                        parts.Add(merc.m_currencyAmount.ToString());
                        parts.Add(merc.m_level.ToString());
                        foreach (var a in merc.m_abilityList) parts.Add(a.m_tier.ToString());
                        foreach (var e in merc.m_equipmentList) parts.Add($"{e.m_tier}{e.Owned}{merc.GetSlottedEquipment() == e}");
                    }
                    break;
                case State.TEAM_EDIT:
                case State.TEAM_ADD:
                    var team = CollectionManager.Get().GetEditingTeam();
                    if (team != null)
                    {
                        parts.Add(team.ID.ToString());
                        parts.Add(team.Name);
                        foreach (var m in team.GetMercs()) parts.Add(m.ID.ToString());
                    }
                    break;
                case State.RECRUIT:
                    foreach (var r in GetRecruitable()) parts.Add($"{r.ID}{r.m_currencyAmount}{r.m_owned}");
                    break;
                case State.TEAM_LIST:
                    foreach (var t in CollectionManager.Get().GetTeams())
                    {
                        parts.Add(t.ID + t.Name + t.GetMercCount());
                    }
                    break;
            }
            return string.Join("|", parts);
        }

        #endregion

        #region Menus

        private void SetupMenu(bool read)
        {
            int keepIndex = m_menu?.GetIndex() ?? 0;
            m_menu = null;
            switch (m_curState)
            {
                case State.MAIN:
                    SetupMainMenu();
                    break;
                case State.MERC_LIST:
                    SetupMercListMenu();
                    break;
                case State.TEAM_LIST:
                    SetupTeamListMenu();
                    break;
                case State.DETAIL:
                    SetupDetailMenu();
                    break;
                case State.TEAM_EDIT:
                    SetupTeamEditMenu();
                    break;
                case State.TEAM_ADD:
                    SetupTeamAddMenu();
                    break;
                case State.RECRUIT:
                    SetupRecruitMenu();
                    break;
            }
            m_signature = BuildSignature();
            if (read && m_menu != null)
            {
                m_menu.StartReading();
            }
            else if (!read && m_menu != null)
            {
                // Rebuilt in place (something on screen changed): keep the place and keep Enter working; a menu
                // that was never read out ignored Enter (the Travel Point and task board "freezes")
                m_menu.SetIndex(keepIndex); // kept within the list by MercenariesMenu
                m_menu.ContinueSilently();
            }
        }

        private void GoToSubState(State state)
        {
            m_mainSubState = state;
            m_curState = state;
            SetupMenu(true);
        }

        private void SetupMainMenu()
        {
            m_menu = new MercenariesMenu(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TAVERN", "Tavern"), LeaveTavern);
            AddTutorialLine();
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_YOUR_MERCENARIES", "Your mercenaries"), () => GoToSubState(State.MERC_LIST));
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_YOUR_TEAMS", "Your teams"), () => GoToSubState(State.TEAM_LIST));
            var recruits = GetRecruitable();
            if (recruits.Count > 0)
            {
                int ready = recruits.FindAll(m => m.IsReadyForCrafting()).Count;
                m_menu.AddOption(ready > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_RECRUIT_READY", "Recruit mercenaries, {0} ready", ready) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_RECRUIT", "Recruit mercenaries"), () => GoToSubState(State.RECRUIT));
            }
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BACK_TO_VILLAGE", "Back to the village"), LeaveTavern);
        }

        // "Tutorial: ..." first in the tavern's menus while the tutorial wants an ability upgraded; Enter opens the mercenary
        private void AddTutorialLine()
        {
            if (!TutorialActive)
            {
                return;
            }
            var merc = TutorialMerc();
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TUTORIAL", "Tutorial: {0}", TutorialText()), () =>
            {
                if (merc != null)
                {
                    OpenDetails(merc);
                }
            });
        }

        private void LeaveTavern()
        {
            AccessibilityUtils.LogDebug("[MacDiag] Mercenaries leaving tavern");
            Navigation.GoBack();
        }

        private void SetupMercListMenu()
        {
            // Each mercenary said whole, Left and Right between them, Up and Down through the roles (testers, 12 December
            // 2026); Backspace goes back
            m_menu = MercenariesMenu.ByRole(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_YOUR_MERCENARIES", "Your mercenaries"), () => GoToSubState(State.MAIN));
            AddTutorialLine();
            var tutorialMerc = TutorialActive ? TutorialMerc() : null;
            foreach (var merc in GetOwnedMercenaries())
            {
                var m = merc;
                var lines = MercLines(m, true);
                if (m == tutorialMerc)
                {
                    lines[0] = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEXT_IN_TUTORIAL", "{0}, next in the tutorial", lines[0]);
                }
                m_menu.AddMercenary(GetRole(m), lines, () => OpenDetails(m));
            }
        }

        private void OpenDetails(LettuceMercenary merc)
        {
            AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries show details {merc.ID}");
            m_display.ShowMercenaryDetailsDisplay(merc);
        }

        private void SetupDetailMenu()
        {
            var merc = m_display.GetMercenaryDetailsDisplay()?.GetCurrentlyDisplayedMercenary();
            if (merc == null)
            {
                return;
            }
            m_menu = new MercenariesMenu(this, DescribeMerc(merc, false), CloseDetails);
            LettuceAbility tutorialAbility = null;
            if (TutorialActive)
            {
                foreach (var ability in merc.m_abilityList)
                {
                    if (merc.IsCardReadyForUpgrade(ability) && merc.m_level >= ability.m_unlockLevel)
                    {
                        tutorialAbility = ability;
                        break;
                    }
                }
                if (tutorialAbility != null)
                {
                    var target = tutorialAbility;
                    m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TUTORIAL_UPGRADE", "Tutorial: upgrade {0}", AbilityName(target)), () => UpgradeAbility(merc, target, false));
                }
            }
            foreach (var ability in merc.m_abilityList)
            {
                var a = ability;
                var text = DescribeAbility(merc, a, false);
                m_menu.AddOption(a == tutorialAbility ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEXT_IN_TUTORIAL", "{0}, next in the tutorial", text) : text, () => UpgradeAbility(merc, a, false));
            }
            foreach (var equipment in merc.m_equipmentList)
            {
                var e = equipment;
                m_menu.AddOption(DescribeAbility(merc, e, true), () => ClickEquipment(merc, e));
            }
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_DONE", "Done"), CloseDetails);
        }

        // Closes only the details, as the game's own Back button on them does (going back leaves the whole tavern, which
        // the tutorial blocks)
        private void CloseDetails()
        {
            if (m_display != null && m_display.IsMercenaryDetailsDisplayActive())
            {
                m_display.HideMercenaryDetailsDisplay();
            }
            else
            {
                Navigation.GoBack();
            }
        }

        private void UpgradeAbility(LettuceMercenary merc, LettuceAbility ability, bool isEquipment)
        {
            if (!isEquipment && merc.m_level < ability.m_unlockLevel)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CANT_UPGRADE_LOCKED", "Unlocks at level {0}", ability.m_unlockLevel));
                return;
            }
            if (ability.m_tier >= ability.GetMaxTier())
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_FULLY_UPGRADED", "Fully upgraded"));
                return;
            }
            int cost = ability.GetNextUpgradeCost();
            if (merc.m_currencyAmount < cost)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEEDS_COINS", "Needs {0} coins, you have {1}", cost, merc.m_currencyAmount));
                return;
            }
            if (m_pendingUpgrade != ability)
            {
                m_pendingUpgrade = ability;
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_UPGRADE", "Upgrade {0} to tier {1} for {2} coins? Press Enter again to confirm.", AbilityName(ability), ability.m_tier + 1, cost));
                return;
            }
            m_pendingUpgrade = null;
            AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries upgrade {(isEquipment ? "equipment" : "ability")} {ability.ID} on {merc.ID} to tier {ability.m_tier + 1}");
            if (isEquipment)
            {
                Network.Get().UpgradeMercenaryEquipment(merc.ID, ability.ID, (uint)(ability.m_tier + 1));
            }
            else
            {
                Network.Get().UpgradeMercenaryAbility(merc.ID, ability.ID, (uint)(ability.m_tier + 1));
            }
            m_upgradeSent = ability;
            m_upgradeSentTier = ability.m_tier + 1;
            m_upgradeSentAt = Time.realtimeSinceStartup;
            AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UPGRADING", "Upgrading"));
        }

        private void ClickEquipment(LettuceMercenary merc, LettuceAbility equipment)
        {
            if (!equipment.Owned)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NOT_OWNED_YET", "Not owned yet"));
                return;
            }
            if (merc.GetSlottedEquipment() != equipment)
            {
                AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries equip {equipment.ID} on {merc.ID}");
                m_display.GetMercenaryDetailsDisplay().SlotSelectedEquipment(equipment.GetCardId());
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EQUIPPED", "Equipped"));
                return;
            }
            UpgradeAbility(merc, equipment, true);
        }

        private void SetupTeamListMenu()
        {
            // Left and right, each team said whole: its name, then its mercenaries (the player's choice, 12 December
            // 2026); Backspace goes back
            m_menu = MercenariesMenu.Whole(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_YOUR_TEAMS", "Your teams"), () => GoToSubState(State.MAIN));
            foreach (var team in CollectionManager.Get().GetTeams())
            {
                var t = team;
                m_menu.AddOption(MercenariesTravel.TeamLines(t, false), () => EditTeam(t));
            }
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CREATE_TEAM", "Create a new team"), CreateTeam);
        }

        private void EditTeam(LettuceTeam team)
        {
            AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries edit team {team.ID}");
            m_display.RequestContentsToShowTeam(team.ID);
            AccessibilityMgr.Output(this, LocalizedText.GLOBAL_LOADING);
        }

        private void CreateTeam()
        {
            AccessibilityUtils.LogDebug("[MacDiag] Mercenaries create team");
            CollectionDeckTray.Get()?.GetTeamsContent()?.CreateNewTeam();
            AccessibilityMgr.Output(this, LocalizedText.GLOBAL_LOADING);
        }

        private static int GetMaxTeamSize()
        {
            return NetCache.Get().GetNetObject<NetCache.NetCacheFeatures>()?.MercenariesTeamMaxSize ?? 6;
        }

        private void SetupTeamEditMenu()
        {
            var team = CollectionManager.Get().GetEditingTeam();
            if (team == null)
            {
                return;
            }
            var mercs = team.GetMercs();
            m_menu = new MercenariesMenu(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EDITING_TEAM", "Editing {0}, {1} of {2} mercenaries", team.Name, mercs.Count, GetMaxTeamSize()), FinishTeam);
            foreach (var merc in mercs)
            {
                var m = merc;
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_REMOVE_FROM_TEAM", "Remove {0}", DescribeMerc(m, true)), () => RemoveFromTeam(m));
            }
            if (mercs.Count < GetMaxTeamSize())
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ADD_MERCENARY", "Add a mercenary"), () =>
                {
                    m_addingToTeam = true;
                    m_curState = State.TEAM_ADD;
                    SetupMenu(true);
                });
            }
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_DONE", "Done"), FinishTeam);
        }

        private void SetupTeamAddMenu()
        {
            var team = CollectionManager.Get().GetEditingTeam();
            if (team == null)
            {
                return;
            }
            // As your mercenaries: by role (testers, 12 December 2026); Backspace goes back to the team
            m_menu = MercenariesMenu.ByRole(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ADD_MERCENARY", "Add a mercenary"), BackToTeamEdit);
            foreach (var merc in GetOwnedMercenaries())
            {
                if (team.IsMercInTeam(merc.ID))
                {
                    continue;
                }
                var m = merc;
                m_menu.AddMercenary(GetRole(m), MercLines(m, true), () => AddToTeam(m));
            }
        }

        private void BackToTeamEdit()
        {
            m_addingToTeam = false;
            m_curState = State.TEAM_EDIT;
            SetupMenu(true);
        }

        private void AddToTeam(LettuceMercenary merc)
        {
            var def = DefLoader.Get().GetEntityDef(merc.GetCardId());
            bool added = def != null && (CollectionDeckTray.Get()?.AddCardToTeam(def, playSound: true) ?? false);
            AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries add {merc.ID} to team: {added}");
            AccessibilityMgr.Output(this, added ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ADDED_TO_TEAM", "Added {0}", GetMercName(merc)) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COULDNT_ADD", "Couldn't add that mercenary"));
            BackToTeamEdit();
        }

        private void RemoveFromTeam(LettuceMercenary merc)
        {
            AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries remove {merc.ID} from team");
            CollectionDeckTray.Get()?.GetMercsContent()?.RemoveMerc(merc.ID, playSound: true);
            AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_REMOVED_FROM_TEAM", "Removed {0}", GetMercName(merc)));
        }

        private void FinishTeam()
        {
            m_addingToTeam = false;
            Navigation.GoBack();
        }

        // Mercenaries you don't own yet that their coins can recruit (the game's crafting popup; new in the rewrite)
        private static List<LettuceMercenary> GetRecruitable()
        {
            var all = CollectionManager.Get().FindMercenaries(null, null, null, null, false).m_mercenaries ?? new List<LettuceMercenary>();
            return all.FindAll(m => !m.m_owned && m.IsAcquiredByCrafting());
        }

        private LettuceMercenary m_pendingRecruit;

        private LettuceMercenary m_recruitSent;
        private float m_recruitSentAt;

        private void SetupRecruitMenu()
        {
            m_pendingRecruit = null;
            // As your mercenaries: by role (testers, 12 December 2026); Backspace goes back
            m_menu = MercenariesMenu.ByRole(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_RECRUIT", "Recruit mercenaries"), () => GoToSubState(State.MAIN));
            // The ones ready to recruit first (the player's request, 5 December 2026), the rest in the game's order
            var recruits = GetRecruitable();
            var ordered = recruits.FindAll(m => m.IsReadyForCrafting());
            ordered.AddRange(recruits.FindAll(m => !m.IsReadyForCrafting()));
            foreach (var merc in ordered)
            {
                var m = merc;
                var parts = new List<string> { GetMercName(m) };
                var role = GetRole(m);
                if (!string.IsNullOrEmpty(role)) parts.Add(role);
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COINS_OF", "{0} of {1} coins", m.m_currencyAmount, m.GetCraftingCost()));
                if (m.IsReadyForCrafting()) parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_READY_TO_RECRUIT", "ready to recruit"));
                m_menu.AddMercenary(role, parts, () => Recruit(m));
            }
        }

        private void Recruit(LettuceMercenary merc)
        {
            if (!merc.IsReadyForCrafting())
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEEDS_COINS", "Needs {0} coins, you have {1}", merc.GetCraftingCost(), merc.m_currencyAmount));
                return;
            }
            if (m_pendingRecruit != merc)
            {
                m_pendingRecruit = merc;
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_RECRUIT", "Recruit {0} for {1} of their coins? Press Enter again to confirm.", GetMercName(merc), merc.GetCraftingCost()));
                return;
            }
            m_pendingRecruit = null;
            AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries recruit {merc.ID}");
            // What the crafting popup's confirmation sends; its network handler marks the mercenary owned
            Network.Get().CraftMercenary(merc.ID);
            m_recruitSent = merc;
            m_recruitSentAt = Time.realtimeSinceStartup;
            AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_RECRUITING", "Recruiting {0}", GetMercName(merc)));
        }

        #endregion

        public string GetHelp()
        {
            return m_menu?.GetHelp() ?? "";
        }

        public void OnGainedFocus()
        {
            if (m_display == null)
            {
                return;
            }
            m_curState = GetWantedState();
            SetupMenu(true);
        }
    }
}
