using Assets;
using Hearthstone;
using Hearthstone.DataModels;
using System;
using System.Collections.Generic;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // Mercenaries village (macOS port addition): the buildings as a menu, plus the workshop
    class AccessibleMercenariesVillage : AccessibleScreen
    {
        private enum State { LOADING, VILLAGE, WORKSHOP, OTHER_POPUP };

        private State m_curState = State.LOADING;

        private LettuceVillage m_village;

        private MercenariesMenu m_menu;

        private string m_menuSignature;

        private LettuceVillagePopupManager.PopupType m_curPopup = LettuceVillagePopupManager.PopupType.INVALID;

        private float m_nextPoll;

        // The travel point popup (new in the rewrite)
        private MercenariesZonePortal m_zones;

        private static AccessibleMercenariesVillage s_instance = new AccessibleMercenariesVillage();

        internal static AccessibleMercenariesVillage Get()
        {
            return s_instance;
        }

        internal void OnVillageReady(LettuceVillage village)
        {
            if (!MercenariesAccessibilityUtils.IsSupportEnabled())
            {
                return;
            }
            try
            {
                m_village = village;
                m_curState = State.LOADING;
                m_menu = null;
                m_menuSignature = null;
                AccessibilityUtils.LogDebug("[MacDiag] Mercenaries village ready");
                AccessibilityMgr.SetScreen(this);
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        internal void TryRefocus()
        {
            if (m_village != null && m_village.VillageIsReady)
            {
                m_curState = State.LOADING;
                AccessibilityMgr.SetScreen(this);
            }
        }

        private LettuceVillagePopupManager PopupManager => m_village?.AccessibleGetPopupManager();

        private State GetWantedState(out LettuceVillagePopupManager.PopupType popup)
        {
            popup = LettuceVillagePopupManager.PopupType.INVALID;
            if (m_village == null || !m_village.VillageIsReady)
            {
                return State.LOADING;
            }
            var popupManager = PopupManager;
            if (popupManager != null && popupManager.CurrentlyOpenPopup != LettuceVillagePopupManager.PopupType.INVALID)
            {
                popup = popupManager.CurrentlyOpenPopup;
                if (popup == LettuceVillagePopupManager.PopupType.WORKSHOP)
                {
                    var workshop = popupManager.AccessibleGetWorkshop();
                    return workshop != null && workshop.AccessibleIsProcessing() ? State.LOADING : State.WORKSHOP;
                }
                return State.OTHER_POPUP;
            }
            if (m_village.AccessibleIsBusy())
            {
                return State.LOADING;
            }
            return State.VILLAGE;
        }

        public void HandleInput()
        {
            if (m_village == null)
            {
                return;
            }

            try
            {
                if (Time.realtimeSinceStartup >= m_nextPoll)
                {
                    m_nextPoll = Time.realtimeSinceStartup + 0.25f;
                    var wanted = GetWantedState(out var popup);
                    if (wanted != State.VILLAGE)
                    {
                        m_clickedAt = -1f;
                    }
                    if (wanted != m_curState || popup != m_curPopup)
                    {
                        AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries village state {m_curState}/{m_curPopup} -> {wanted}/{popup}");
                        if (popup != LettuceVillagePopupManager.PopupType.TASKBOARD)
                        {
                            Tasks.Reset();
                        }
                        if (popup != LettuceVillagePopupManager.PopupType.TRAININGHALL)
                        {
                            Hall.Reset();
                        }
                        m_convertPending = false;
                        m_curState = wanted;
                        m_curPopup = popup;
                        SetupMenu(true);
                    }
                    else if (m_curState == State.VILLAGE || m_curState == State.WORKSHOP || m_curPopup == LettuceVillagePopupManager.PopupType.PVE ||
                        m_curPopup == LettuceVillagePopupManager.PopupType.TASKBOARD || m_curPopup == LettuceVillagePopupManager.PopupType.TRAININGHALL ||
                        m_curPopup == LettuceVillagePopupManager.PopupType.RENOWNCONVERSION)
                    {
                        // Buildings and prices change as the tutorial goes on; keep the menu current without re-reading it
                        var signature = BuildSignature();
                        if (signature != m_menuSignature)
                        {
                            // The experience popup after collecting from the training hall is read out
                            SetupMenu(m_curPopup == LettuceVillagePopupManager.PopupType.TRAININGHALL && Hall.TakeReadRequest(PopupManager));
                        }
                    }
                }

                if (m_curState != State.LOADING)
                {
                    m_menu?.HandleAccessibleInput();
                }
                CheckClickAnswered();
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        private string BuildSignature()
        {
            var parts = new List<string>();
            if (m_curState == State.VILLAGE)
            {
                foreach (var b in m_village.AccessibleGetBuildings())
                {
                    parts.Add(b.Name + b.Description);
                }
                parts.Add(m_village.AccessibleGetPacksAvailable().ToString());
            }
            else if (m_curState == State.WORKSHOP)
            {
                var workshop = PopupManager?.AccessibleGetWorkshop();
                if (workshop != null)
                {
                    foreach (var item in workshop.AccessibleGetItems())
                    {
                        parts.Add(DescribeWorkshopItem(item));
                    }
                }
            }
            else if (m_curState == State.OTHER_POPUP && m_curPopup == LettuceVillagePopupManager.PopupType.TRAININGHALL)
            {
                parts.Add(Hall.Signature(PopupManager));
            }
            else if (m_curState == State.OTHER_POPUP && m_curPopup == LettuceVillagePopupManager.PopupType.RENOWNCONVERSION)
            {
                var trade = LettuceRenownUtil.GetCurrentRenownTradeData();
                parts.Add($"{trade?.CurrentRenownBalance}|{trade?.CoinConversionCount}");
            }
            else if (m_curState == State.OTHER_POPUP && m_curPopup == LettuceVillagePopupManager.PopupType.TASKBOARD)
            {
                parts.Add(Tasks.Signature(PopupManager));
            }
            else if (m_curState == State.OTHER_POPUP && m_curPopup == LettuceVillagePopupManager.PopupType.PVE)
            {
                parts.Add(MercenariesZonePortal.Signature(PopupManager?.AccessibleGetZonePortal()));
            }
            return string.Join("|", parts);
        }

        private void SetupMenu(bool read)
        {
            int keepIndex = m_menu?.GetIndex() ?? 0;
            m_menu = null;
            switch (m_curState)
            {
                case State.VILLAGE:
                    SetupVillageMenu();
                    break;
                case State.WORKSHOP:
                    SetupWorkshopMenu();
                    break;
                case State.OTHER_POPUP:
                    SetupOtherPopupMenu();
                    break;
            }
            m_menuSignature = BuildSignature();
            if (read && m_menu != null)
            {
                m_menu.StartReading();
            }
            else if (!read && m_menu != null)
            {
                // Rebuilt in place (something on screen changed): keep the place and keep Enter working; a menu
                // that was never read out ignored Enter (the Travel Point and task board "freezes")
                m_menu.SetIndex(Math.Max(0, Math.Min(keepIndex, m_menu.GetNumItems() - 1)));
                m_menu.ContinueSilently();
            }
        }

        private void SetupVillageMenu()
        {
            m_menu = new MercenariesMenu(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_VILLAGE", "Mercenaries village"), () => m_village.AccessibleExit());

            var hints = m_village.AccessibleGetTutorialHints();
            if (hints.Count > 0)
            {
                // Enter goes to the building the tutorial points at
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TUTORIAL", "Tutorial: {0}", string.Join(" ", hints)), () =>
                {
                    foreach (var b in m_village.AccessibleGetBuildings())
                    {
                        if (b.IsNextInTutorial)
                        {
                            ClickBuilding(b.Type, b.Name);
                            return;
                        }
                    }
                });
            }

            else if (!GameUtils.IsMercenariesVillageTutorialComplete())
            {
                // No hint on screen (some steps only show theirs inside a building): point at what's new, the
                // Workshop first (new in the rewrite)
                MercenariesGameExtensions.AccessibleBuildingInfo next = null;
                foreach (var b in m_village.AccessibleGetBuildings())
                {
                    if (b.IsNew && (next == null || b.Type == MercenaryBuilding.Mercenarybuildingtype.BUILDINGMANAGER))
                    {
                        next = b;
                    }
                }
                if (next != null)
                {
                    var target = next;
                    string what = target.Type == MercenaryBuilding.Mercenarybuildingtype.BUILDINGMANAGER &&
                        !MercenariesGameExtensions.IsBuildingBuilt(MercenaryBuilding.Mercenarybuildingtype.PVEZONES)
                        ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TUTORIAL_BUILD_TRAVEL_POINT", "build the Travel Point in the Workshop") : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TUTORIAL_GO_TO", "go to the {0}", target.Name);
                    m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TUTORIAL", "Tutorial: {0}", what), () => ClickBuilding(target.Type, target.Name));
                }
            }

            foreach (var building in m_village.AccessibleGetBuildings())
            {
                var b = building;
                string text = string.IsNullOrEmpty(b.Description) ? b.Name : $"{b.Name}, {b.Description}";
                m_menu.AddOption(text, () => ClickBuilding(b.Type, b.Name));
            }

            int packs = m_village.AccessibleGetPacksAvailable();
            if (packs > 0)
            {
                m_menu.AddOption(packs == 1 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_OPEN_PACK", "Open your pack") : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_OPEN_PACKS", "Open your packs, {0}", packs), () => m_village.AccessibleOpenPacks());
            }

            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_GOLD", "Gold: {0}", MercenariesGameExtensions.AccessibleGetGold()), () => { });
            m_menu.AddOption(LocalizedText.SCREEN_GO_BACK, () => m_village.AccessibleExit());
        }

        // A building that doesn't respond is said, not left silent
        private float m_clickedAt = -1f;
        private MercenaryBuilding.Mercenarybuildingtype m_clickedType;

        private void CheckClickAnswered()
        {
            if (m_clickedAt < 0f)
            {
                return;
            }
            // A key pressed after the click means you've moved on (or a popup came and went between two checks, as the
            // empty Mailbox did on 11 December 2026): a late "Nothing opened" would be about something else by then
            if (UnityEngine.Input.anyKeyDown && Time.realtimeSinceStartup - m_clickedAt > 0.2f)
            {
                m_clickedAt = -1f;
                return;
            }
            if (Time.realtimeSinceStartup - m_clickedAt < 2f)
            {
                return;
            }
            m_clickedAt = -1f;
            var scenes = SceneMgr.Get();
            if (m_curState == State.VILLAGE && scenes != null && scenes.GetMode() == SceneMgr.Mode.LETTUCE_VILLAGE && !scenes.IsTransitioning() &&
                PopupManager?.CurrentlyOpenPopup == LettuceVillagePopupManager.PopupType.INVALID)
            {
                HearthstoneAccess.ModLog.Info($"mercenaries: village click {m_clickedType} got no answer");
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NOTHING_OPENED", "Nothing opened. Try again."));
            }
        }

        private void ClickBuilding(MercenaryBuilding.Mercenarybuildingtype type, string name)
        {
            var popups = PopupManager;
            HearthstoneAccess.ModLog.Info($"mercenaries: village click {type} (open popup {popups?.CurrentlyOpenPopup}, busy {m_village.AccessibleIsBusy()})");
            if (type == MercenaryBuilding.Mercenarybuildingtype.PVEZONES && MercenariesTravel.TryGoToActiveMap())
            {
                AccessibilityMgr.Output(this, LocalizedText.GLOBAL_LOADING);
                return;
            }
            // (the shop opens over the village without a village popup)
            m_clickedAt = type == MercenaryBuilding.Mercenarybuildingtype.SHOP ? -1f : Time.realtimeSinceStartup;
            m_clickedType = type;
            switch (type)
            {
                case MercenaryBuilding.Mercenarybuildingtype.COLLECTION:
                case MercenaryBuilding.Mercenarybuildingtype.SHOP:
                case MercenaryBuilding.Mercenarybuildingtype.PVP:
                    AccessibilityMgr.Output(this, LocalizedText.GLOBAL_LOADING);
                    break;
            }
            m_village.AccessibleClickBuilding(type);
        }

        private static string DescribeWorkshopItem(MercenaryVillageWorkshopItemDataModel item)
        {
            var lines = new List<string>();
            lines.Add(item.Title);
            if (item.IsFullyUpgraded)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BUILDING_FULLY_UPGRADED", "fully upgraded"));
            }
            else if (!item.IsAchievementCompleted)
            {
                string progress = item.Quota > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PROGRESS", "{0} of {1}", item.Progress, item.Quota) : "";
                // The game's description ends with a full stop ("...in the Barrens."), which read as "Barrens., 0 of 1"
                string why = item.AchievementDescription?.Trim().TrimEnd('.');
                lines.Add(string.IsNullOrEmpty(why) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LOCKED", "locked") : string.IsNullOrEmpty(progress) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BUILDING_LOCKED_BECAUSE", "locked: {0}", why) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BUILDING_LOCKED_PROGRESS", "locked: {0}, {1}", why, progress));
            }
            else
            {
                int cost = (int)(item.Price?.Amount ?? 0f);
                if (item.IsNewBuilding)
                {
                    lines.Add(cost > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BUILD_FOR_GOLD", "Build for {0} gold", cost) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BUILD_FOR_FREE", "Build for free"));
                }
                else
                {
                    lines.Add(cost > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UPGRADE_FOR_GOLD", "Upgrade for {0} gold", cost) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UPGRADE_FOR_FREE", "Upgrade for free"));
                }
                if (!item.CanAffordUpgrade && cost > 0)
                {
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NOT_ENOUGH_GOLD", "not enough gold"));
                }
            }
            if (!string.IsNullOrEmpty(item.TierDescription))
            {
                lines.Add(item.TierDescription);
            }
            else if (!string.IsNullOrEmpty(item.Description))
            {
                lines.Add(item.Description);
            }
            return AccessibleSpeechUtils.CombineLines(lines);
        }

        private void SetupWorkshopMenu()
        {
            var workshop = PopupManager?.AccessibleGetWorkshop();
            if (workshop == null)
            {
                return;
            }
            m_menu = new MercenariesMenu(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_WORKSHOP", "Workshop, {0} gold", MercenariesGameExtensions.AccessibleGetGold()), ClosePopup);
            var items = workshop.AccessibleGetItems();
            foreach (var item in items)
            {
                var it = item;
                m_menu.AddOption(DescribeWorkshopItem(it), () => ClickWorkshopItem(it));
            }
            if (items.Count == 0)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NOTHING_TO_BUILD", "Nothing to build right now"), () => { });
            }
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_CLOSE", "Close"), ClosePopup);
        }

        private void ClickWorkshopItem(MercenaryVillageWorkshopItemDataModel item)
        {
            if (item.IsFullyUpgraded)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ALREADY_FULLY_UPGRADED", "Already fully upgraded"));
                return;
            }
            if (!item.IsAchievementCompleted)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NOT_UNLOCKED_YET", "Not unlocked yet"));
                return;
            }
            if (!item.CanAffordUpgrade && (item.Price?.Amount ?? 0f) > 0f)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NOT_ENOUGH_GOLD_TO_BUILD", "You don't have enough gold"));
                return;
            }
            AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries workshop upgrade {item.Title} tier {item.NextTierId}");
            PopupManager.AccessibleGetWorkshop().AccessibleUpgrade(item);
            m_curState = State.LOADING;
            m_menu = null;
        }

        private void SetupOtherPopupMenu()
        {
            string name;
            switch (m_curPopup)
            {
                case LettuceVillagePopupManager.PopupType.TASKBOARD:
                    name = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TASK_BOARD", "Task board");
                    break;
                case LettuceVillagePopupManager.PopupType.PVE:
                    name = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TRAVEL_POINT", "Travel point");
                    break;
                case LettuceVillagePopupManager.PopupType.MAILBOX:
                    name = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MAILBOX", "Mailbox");
                    break;
                case LettuceVillagePopupManager.PopupType.TRAININGHALL:
                    name = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TRAINING_HALL", "Training hall");
                    break;
                case LettuceVillagePopupManager.PopupType.RENOWNCONVERSION:
                    name = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_RENOWN", "Renown");
                    break;
                default:
                    name = m_curPopup.ToString();
                    break;
            }
            if (m_curPopup == LettuceVillagePopupManager.PopupType.TASKBOARD)
            {
                SetupTaskBoardMenu();
                return;
            }
            if (m_curPopup == LettuceVillagePopupManager.PopupType.PVE)
            {
                m_zones = m_zones ?? new MercenariesZonePortal(this);
                m_menu = m_zones.BuildMenu(PopupManager?.AccessibleGetZonePortal(), ClosePopup);
                return;
            }
            if (m_curPopup == LettuceVillagePopupManager.PopupType.TRAININGHALL)
            {
                m_menu = Hall.BuildMenu(PopupManager, ClosePopup);
                return;
            }
            if (m_curPopup == LettuceVillagePopupManager.PopupType.RENOWNCONVERSION)
            {
                SetupRenownConversionMenu();
                return;
            }
            // The mailbox's letters are the game's message window (read by the message popup); this is what's under it
            m_menu = new MercenariesMenu(this, name, ClosePopup);
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_CLOSE", "Close"), ClosePopup);
        }

        private MercenariesTaskBoard m_tasks;

        private MercenariesTrainingHall m_hall;

        private MercenariesTrainingHall Hall => m_hall = m_hall ?? new MercenariesTrainingHall(this, () => SetupMenu(true));

        private bool m_convertPending;

        // Surplus coins (for mercenaries that need no more) into renown; the game's one button, asked twice here as it
        // can't be undone (new in the rewrite)
        private void SetupRenownConversionMenu()
        {
            m_menu = new MercenariesMenu(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_RENOWN", "Renown"), ClosePopup);
            var trade = LettuceRenownUtil.GetCurrentRenownTradeData();
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_RENOWN_BALANCE", "{0} renown", trade?.CurrentRenownBalance ?? 0), () => { });
            int coins = trade?.CoinConversionCount ?? 0;
            int renown = trade?.CurrentConvertableRenownBalance ?? 0;
            if (coins > 0 && renown > 0)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONVERT_COINS", "Convert {0} surplus coins into {1} renown", coins, renown), () =>
                {
                    var conversion = PopupManager?.Field<LettuceVillageRenownConversion>("m_renownConversion");
                    if (conversion == null || conversion.IsProcessing)
                    {
                        AccessibilityMgr.Output(this, LocalizedText.GLOBAL_LOADING);
                        return;
                    }
                    if (!m_convertPending)
                    {
                        m_convertPending = true;
                        AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CONFIRM_CONVERT", "This can't be undone. Press Enter again to convert."));
                        return;
                    }
                    m_convertPending = false;
                    AccessibilityUtils.LogDebug("[MacDiag] Mercenaries renown conversion");
                    MenuGameExtensions.Call(conversion, "OnConvertButtonReleased", new object[] { null });
                });
            }
            else
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_SURPLUS_COINS", "No surplus coins to convert"), () => { });
            }
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_CLOSE", "Close"), ClosePopup);
        }

        private MercenariesTaskBoard Tasks => m_tasks = m_tasks ?? new MercenariesTaskBoard(this, () => SetupMenu(true));

        private void SetupTaskBoardMenu()
        {
            m_menu = Tasks.BuildMenu(PopupManager, ClosePopup);
        }

        private void ClosePopup()
        {
            var popupManager = PopupManager;
            if (popupManager == null)
            {
                return;
            }
            popupManager.Hide(popupManager.CurrentlyOpenPopup);
        }

        public string GetHelp()
        {
            return m_menu?.GetHelp() ?? "";
        }

        public void OnGainedFocus()
        {
            if (m_village == null)
            {
                return;
            }
            m_curState = GetWantedState(out m_curPopup);
            SetupMenu(true);
        }
    }
}
