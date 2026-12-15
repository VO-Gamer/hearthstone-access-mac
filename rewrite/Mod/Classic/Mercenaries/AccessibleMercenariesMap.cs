using Hearthstone;
using Hearthstone.DataModels;
using PegasusLettuce;
using System;
using System.Collections.Generic;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // Mercenaries bounty map (macOS port addition): pick the next fight, treasures and visitors with menus
    class AccessibleMercenariesMap : AccessibleScreen
    {
        private enum State { LOADING, MAP, TREASURE, VISITOR, END_OF_RUN, TASKS };

        private State m_curState = State.LOADING;

        private LettuceMapDisplay m_display;

        private MercenariesMenu m_menu;

        private int m_treasureChoiceIndex = -1;

        private float m_nextPoll;

        private bool m_busyWaitingForGame;

        private MercenariesTaskBoard m_tasks;

        private string m_taskSignature;

        // Rewrite, 5 December 2026 (the player: "the mystery hot potato breaks the game"): the anomalies the bounty had
        // when the map opened; one added later (a Mystery stop) is said. And the time the map has been waiting for an
        // animation after a stop: past 8 seconds Enter moves it on, so the map can't stay on "Loading"
        private HashSet<string> m_knownAnomalies;
        private float m_animationWaitSince = -1f;
        private bool m_offeredSkip;

        private static AccessibleMercenariesMap s_instance = new AccessibleMercenariesMap();

        internal static AccessibleMercenariesMap Get()
        {
            return s_instance;
        }

        internal void OnMapDisplayStarted(LettuceMapDisplay display)
        {
            if (!MercenariesAccessibilityUtils.IsSupportEnabled())
            {
                return;
            }
            try
            {
                m_display = display;
                m_curState = State.LOADING;
                m_menu = null;
                m_treasureChoiceIndex = -1;
                m_busyWaitingForGame = false;
                m_knownAnomalies = null;
                m_animationWaitSince = -1f;
                m_offeredSkip = false;
                AccessibilityUtils.LogDebug("[MacDiag] Mercenaries map started");
                AccessibilityMgr.SetScreen(this);
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        private State GetWantedState()
        {
            if (m_display == null || !m_display.AccessibleIsDataReady())
            {
                return State.LOADING;
            }
            // A "task list" stop opens the village's task board over the map (new in the rewrite: build 54 left it unread)
            if (LettuceVillagePopupManager.Get()?.CurrentlyOpenPopup == LettuceVillagePopupManager.PopupType.TASKBOARD)
            {
                return State.TASKS;
            }
            if (m_display.AccessibleIsWaitingForTreasure())
            {
                return State.TREASURE;
            }
            if (m_display.AccessibleIsWaitingForVisitor())
            {
                return State.VISITOR;
            }
            if (m_display.AccessibleIsBusy())
            {
                return State.LOADING;
            }
            if (m_display.AccessibleIsMapComplete())
            {
                // Won or lost, the run ends on the same screen and button (build 54 only handled a win)
                return State.END_OF_RUN;
            }
            return State.MAP;
        }

        public void HandleInput()
        {
            if (m_display == null)
            {
                AccessibleMercenariesVillage.Get().TryRefocus();
                return;
            }

            try
            {
                if (Time.realtimeSinceStartup >= m_nextPoll)
                {
                    m_nextPoll = Time.realtimeSinceStartup + 0.2f;
                    var wanted = GetWantedState();
                    AnnounceNewAnomalies();
                    WatchAnimationWait(wanted);
                    bool treasureMovedOn = wanted == State.TREASURE && m_display.AccessibleGetTreasureChoiceIndex() != m_treasureChoiceIndex;
                    string taskSignature = wanted == State.TASKS && m_tasks != null ? m_tasks.Signature(LettuceVillagePopupManager.Get()) : null;
                    if (wanted != m_curState || treasureMovedOn || taskSignature != m_taskSignature)
                    {
                        if (wanted != State.TASKS)
                        {
                            m_tasks?.Reset();
                        }
                        AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries map state {m_curState} -> {wanted}");
                        bool read = wanted != m_curState || treasureMovedOn;
                        m_curState = wanted;
                        m_taskSignature = taskSignature;
                        SetupMenuForState(read);
                    }
                }

                if (m_curState != State.LOADING)
                {
                    m_menu?.HandleAccessibleInput();
                }
                else if (m_offeredSkip && AccessibleKey.CONFIRM.IsPressed())
                {
                    AccessibilityUtils.LogDebug("[MacDiag] Mercenaries map: the animation after the stop was skipped with Enter");
                    m_offeredSkip = false;
                    m_animationWaitSince = -1f;
                    m_display.AccessibleSkipAnimation();
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        private void AnnounceNewAnomalies()
        {
            if (m_display == null || !m_display.AccessibleIsDataReady())
            {
                return;
            }
            var ids = m_display.AccessibleGetAnomalyCardIds();
            if (m_knownAnomalies == null)
            {
                m_knownAnomalies = new HashSet<string>(ids);
                return;
            }
            foreach (var id in ids)
            {
                if (m_knownAnomalies.Add(id))
                {
                    AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries map: new anomaly {id}");
                    AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEW_ANOMALY", "New anomaly: {0}", MercenariesAccessibilityUtils.DescribeEntityDef(id)));
                }
            }
        }

        private void WatchAnimationWait(State wanted)
        {
            bool waiting = wanted == State.LOADING && m_display != null && m_display.AccessibleIsBusy() && m_display.AccessibleIsWaitingForAnimation();
            if (!waiting)
            {
                m_animationWaitSince = -1f;
                m_offeredSkip = false;
                return;
            }
            if (m_animationWaitSince < 0f)
            {
                m_animationWaitSince = Time.realtimeSinceStartup;
                return;
            }
            if (!m_offeredSkip && Time.realtimeSinceStartup - m_animationWaitSince > 8f)
            {
                m_offeredSkip = true;
                AccessibilityUtils.LogDebug("[MacDiag] Mercenaries map: still waiting for the animation after the stop");
                AccessibilityMgr.Output(this, AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
            }
        }

        private void SetupMenuForState(bool read)
        {
            int keepIndex = m_menu?.GetIndex() ?? 0;
            m_menu = null;
            switch (m_curState)
            {
                case State.MAP:
                    SetupMapMenu();
                    break;
                case State.TREASURE:
                    SetupTreasureMenu();
                    break;
                case State.VISITOR:
                    SetupVisitorMenu();
                    break;
                case State.END_OF_RUN:
                    SetupEndOfRunMenu();
                    break;
                case State.TASKS:
                    var popups = LettuceVillagePopupManager.Get();
                    m_tasks = m_tasks ?? new MercenariesTaskBoard(this, () =>
                    {
                        SetupMenuForState(true);
                        m_taskSignature = m_tasks.Signature(LettuceVillagePopupManager.Get());
                    });
                    m_menu = m_tasks.BuildMenu(popups, () => popups?.Hide(LettuceVillagePopupManager.PopupType.TASKBOARD));
                    break;
                default:
                    if (read && !m_busyWaitingForGame)
                    {
                        AccessibilityMgr.Output(this, LocalizedText.GLOBAL_LOADING);
                    }
                    break;
            }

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

        private static string NodeDescription(LettuceMapCoinDataModel coin, LettuceMapDisplay display, bool includeState)
        {
            var parts = new List<string>();
            string header = coin.HoverTooltipHeader;
            if (string.IsNullOrWhiteSpace(header))
            {
                header = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NODE", "Node");
            }
            parts.Add(header);

            var bosses = display.AccessibleGetBossNames(coin.Id);
            if (bosses.Count > 0)
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ENEMIES", "Enemies: {0}", string.Join(", ", bosses)));
            }

            string role = MercenariesAccessibilityUtils.GetRoleName(GameUtils.GetMercenaryTagRoleFromProtoRole(coin.MercenaryRole));
            if (!string.IsNullOrEmpty(role))
            {
                parts.Add(role);
            }

            if (!string.IsNullOrWhiteSpace(coin.HoverTooltipBody))
            {
                parts.Add(coin.HoverTooltipBody);
            }

            if (includeState)
            {
                parts.Add(MercenariesAccessibilityUtils.GetNodeStateName(coin.CoinState));
            }

            return AccessibleSpeechUtils.CombineLines(parts);
        }

        private void SetupMapMenu()
        {
            string bountyName = m_display.AccessibleGetBountyName();
            string title = string.IsNullOrEmpty(bountyName) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BOUNTY_MAP", "Bounty map") : bountyName;
            m_menu = new MercenariesMenu(this, title, OnGoBack);

            var unlocked = m_display.AccessibleGetUnlockedCoins();
            foreach (var coin in unlocked)
            {
                var c = coin;
                m_menu.AddOption(NodeDescription(c, m_display, false), () => PlayCoin(c));
            }

            if (unlocked.Count == 0)
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NOTHING_TO_PLAY", "Nothing to play right now"), () => { });
            }

            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_READ_WHOLE_MAP", "Read whole map"), ReadWholeMap);
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_READ_TEAM", "Read team"), ReadTeam);
            if (!m_display.AccessibleIsTutorial())
            {
                m_menu.AddOption(Text.Get("ACCESSIBILITY_SCREEN_ADVENTURE_SCREEN_ADVENTURE_MENU_RETIRE_OPTION", "Retire"), () => m_display.AccessibleRetire());
            }
            m_menu.AddOption(LocalizedText.SCREEN_GO_BACK, OnGoBack);
        }

        private void PlayCoin(LettuceMapCoinDataModel coin)
        {
            AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries map play coin {coin.Id} type {coin.NodeTypeId} state {coin.CoinState}");
            if (!m_display.AccessiblePlayCoin(coin, out string reason))
            {
                AccessibilityMgr.Output(this, reason);
                return;
            }
            m_busyWaitingForGame = true;
            m_curState = State.LOADING;
            m_menu = null;
            AccessibilityMgr.Output(this, LocalizedText.GLOBAL_LOADING);
        }

        private void ReadWholeMap()
        {
            var coins = m_display.AccessibleGetAllCoins();
            if (coins == null || coins.Count == 0)
            {
                AccessibilityMgr.Output(this, LocalizedText.MENU_NO_ITEMS);
                return;
            }

            var byRow = new SortedDictionary<int, List<LettuceMapCoinDataModel>>();
            foreach (var coin in coins)
            {
                int row = m_display.AccessibleGetRowOfCoin(coin.Id);
                if (!byRow.ContainsKey(row))
                {
                    byRow[row] = new List<LettuceMapCoinDataModel>();
                }
                byRow[row].Add(coin);
            }

            var lines = new List<string>();
            foreach (var entry in byRow)
            {
                var names = new List<string>();
                foreach (var coin in entry.Value)
                {
                    string header = string.IsNullOrWhiteSpace(coin.HoverTooltipHeader) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NODE", "Node") : coin.HoverTooltipHeader;
                    names.Add($"{header} ({MercenariesAccessibilityUtils.GetNodeStateName(coin.CoinState)})");
                }
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MAP_STEP", "Step {0}: {1}", entry.Key + 1, string.Join(", ", names)));
            }

            foreach (var line in lines)
            {
                AccessibilityMgr.Output(this, line);
            }
        }

        private void ReadTeam()
        {
            var team = m_display.AccessibleGetTeam();
            if (team?.MercenaryList == null || team.MercenaryList.Count == 0)
            {
                AccessibilityMgr.Output(this, LocalizedText.MENU_NO_ITEMS);
                return;
            }

            foreach (var merc in team.MercenaryList)
            {
                AccessibilityMgr.Output(this, MercenariesAccessibilityUtils.DescribeMercenaryDataModel(merc, true));
            }
        }

        private void SetupTreasureMenu()
        {
            var selection = m_display.AccessibleGetCurrentTreasureSelection();
            m_treasureChoiceIndex = m_display.AccessibleGetTreasureChoiceIndex();
            if (selection == null)
            {
                return;
            }

            string mercName = selection.ChoiceMercenary?.MercenaryName ?? "";
            string title = string.IsNullOrEmpty(mercName) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CHOOSE_TREASURE", "Choose a treasure") : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CHOOSE_TREASURE_FOR", "Choose a treasure for {0}", mercName);
            // Left and right, as the Dungeon Run's treasures (rewrite, 6 December 2026): each treasure's name, then its text
            m_menu = MercenariesMenu.Choice(this, title, null);

            // Said as part of the list (spoken before it, the list's title cut it off)
            if (selection.ChoiceMercenaryHasTreasure && selection.ChoiceMercenaryTreasure != null)
            {
                var current = MercenariesAccessibilityUtils.GetLinesForCardDataModel(selection.ChoiceMercenaryTreasure);
                if (current.Count > 0)
                {
                    current[0] = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CURRENT_TREASURE", "Current treasure: {0}", current[0]);
                }
                m_menu.AddOption(current, () => { });
            }

            for (int i = 0; i < selection.TreasureOptions.Count; i++)
            {
                int index = i;
                var treasure = selection.TreasureOptions[i];
                m_menu.AddOption(MercenariesAccessibilityUtils.GetLinesForCardDataModel(treasure), () => ChooseTreasure(index));
            }
        }

        private void ChooseTreasure(int index)
        {
            AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries choose treasure {index}");
            m_display.AccessibleChooseTreasure(index);
            m_curState = State.LOADING;
            m_menu = null;
            m_treasureChoiceIndex = -1;
        }

        private void SetupVisitorMenu()
        {
            var selection = m_display.AccessibleGetVisitorSelection();
            if (selection == null)
            {
                return;
            }

            // Left and right, as the Dungeon Run's loot (rewrite, 6 December 2026): the visitor's name, then the rest
            m_menu = MercenariesMenu.Choice(this, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CHOOSE_VISITOR", "Choose a visitor"), null);
            for (int i = 0; i < selection.VisitorOptions.Count; i++)
            {
                int index = i;
                var merc = selection.VisitorOptions[i];
                var lines = MercenariesAccessibilityUtils.GetLinesForMercenaryDataModel(merc, false);
                if (selection.TaskOptions != null && i < selection.TaskOptions.Count && selection.TaskOptions[i] != null)
                {
                    var task = selection.TaskOptions[i];
                    lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_VISITOR_TASK", "Task: {0}", task.Title));
                    lines.Add(task.Description);
                }
                m_menu.AddOption(lines, () => ChooseVisitor(index));
            }
        }

        private void ChooseVisitor(int index)
        {
            AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries choose visitor {index}");
            m_display.AccessibleChooseVisitor(index);
            m_curState = State.LOADING;
            m_menu = null;
        }

        private void SetupEndOfRunMenu()
        {
            string bountyName = m_display.AccessibleGetBountyName();
            string result = m_display.AccessibleWonMap() ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BOUNTY_COMPLETE", "Bounty complete") : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_BOUNTY_FAILED", "Bounty failed");
            m_menu = new MercenariesMenu(this, string.IsNullOrEmpty(bountyName) ? result : $"{result}: {bountyName}", null);
            m_menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_CONTINUE", "Continue"), () =>
            {
                m_curState = State.LOADING;
                m_menu = null;
                m_display.AccessibleEndOfRunContinue();
            });
        }

        private void OnGoBack()
        {
            m_display?.AccessibleGoBack();
        }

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
            SetupMenuForState(true);
        }
    }
}
