using System.Linq;
using System;
using System.Collections.Generic;
using Hearthstone;
using Hearthstone.DataModels;
using Assets;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // The task board (new in the rewrite; build 54 only listed the tasks): Enter on a task opens its details through the
    // game, as a click does, and they claim a finished task's reward or abandon one (the game's own button, which asks
    // first). Used by the village and the bounty map, whose "task list" stops open the same board.
    internal class MercenariesTaskBoard
    {
        private readonly AccessibleScreen m_owner;

        // Rebuilds the owner's menu (and reads it)
        private readonly Action m_refresh;

        private MercenaryVillageTaskItemDataModel m_open;

        internal MercenariesTaskBoard(AccessibleScreen owner, Action refresh)
        {
            m_owner = owner;
            m_refresh = refresh;
        }

        private static LettuceVillageTaskBoardManager Manager(LettuceVillagePopupManager popups) => popups?.AccessibleGetTaskBoard();

        internal static List<MercenaryVillageTaskItemDataModel> Tasks(LettuceVillagePopupManager popups) =>
            Manager(popups)?.AccessibleGetBoard()?.AccessibleGetTasks() ?? new List<MercenaryVillageTaskItemDataModel>();

        internal string Signature(LettuceVillagePopupManager popups)
        {
            var parts = new List<string> { m_open?.TaskId.ToString() ?? "" };
            foreach (var task in Tasks(popups))
            {
                parts.Add($"{task.TaskId}{task.Progress}{task.TaskStatus}");
            }
            return string.Join("|", parts);
        }

        // Closing the board forgets the open task
        internal void Reset() => m_open = null;

        internal MercenariesMenu BuildMenu(LettuceVillagePopupManager popups, Action close)
        {
            if (m_open != null)
            {
                return DetailMenu(popups);
            }
            // Left and right, as the Journal's quests (rewrite, 6 December 2026): who gives the task, then its title, how
            // far it is, what it asks and its reward, a line each. Enter opens it (its buttons); Backspace closes the board
            var menu = MercenariesMenu.Choice(m_owner, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TASK_BOARD", "Task board"), close);
            var tasks = Tasks(popups);
            foreach (var task in tasks)
            {
                var t = task;
                var lines = new List<string> { t.MercenaryName, t.Title, Status(t), t.Description, RewardLine(t) };
                menu.AddOption(lines, () => Open(popups, t));
            }
            if (tasks.Count == 0)
            {
                menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NO_TASKS", "No tasks"), () => { });
            }
            return menu;
        }

        // "Reward: ...", or null with no reward
        private string RewardLine(MercenaryVillageTaskItemDataModel task)
        {
            var rewards = new List<string>();
            if (task.RewardList?.Items != null)
            {
                foreach (var item in task.RewardList.Items)
                {
                    var line = new AccessibleRewardItemDataModel(m_owner, item).GetLine(0);
                    if (!string.IsNullOrEmpty(line)) rewards.Add(line);
                }
            }
            // The same reward twice (two batches of coins for random mercenaries) is said once with how many times
            var grouped = rewards.GroupBy(r => r).Select(g => g.Count() > 1
                ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_REWARD_TIMES", "{0}, {1} times", g.Key, g.Count()) : g.Key).ToList();
            return grouped.Count > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TASK_REWARD", "Reward: {0}", string.Join(", ", grouped)) : null;
        }

        private static bool IsDone(MercenaryVillageTaskItemDataModel task) =>
            task.TaskStatus == PegasusLettuce.MercenariesTaskState.Status.COMPLETE ||
            (task.TaskStatus != PegasusLettuce.MercenariesTaskState.Status.CLAIMED && task.ProgressNeeded > 0 && task.Progress >= task.ProgressNeeded);

        private static string Status(MercenaryVillageTaskItemDataModel task)
        {
            if (task.TaskStatus == PegasusLettuce.MercenariesTaskState.Status.CLAIMED)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TASK_DONE", "done");
            }
            if (IsDone(task))
            {
                return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TASK_COMPLETE", "complete, reward to claim");
            }
            return task.ProgressNeeded > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PROGRESS", "{0} of {1}", task.Progress, task.ProgressNeeded) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TASK_IN_PROGRESS", "in progress");
        }

        private void Open(LettuceVillagePopupManager popups, MercenaryVillageTaskItemDataModel task)
        {
            var manager = Manager(popups);
            if (manager == null)
            {
                return;
            }
            AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries open task {task.TaskId}");
            // What the game's TASK_CLICKED does, then the detail opens with this task
            typeof(LettuceVillageTaskBoardManager).GetProperty("LastAcknowledgedTaskData")?.GetSetMethod(true)?.Invoke(manager, new object[] { task });
            popups.HideHelpPopupsInVillage();
            MenuGameExtensions.Call(manager, "ShowTaskDetail", task);
            m_open = task;
            m_refresh();
        }

        private MercenariesMenu DetailMenu(LettuceVillagePopupManager popups)
        {
            var task = m_open;
            // The task is said as a dialog's text is, then its buttons (rewrite, 6 December 2026: its lines were options in
            // the menu; on the board they're read with up and down)
            var about = new List<string> { string.IsNullOrEmpty(task.Title) ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TASK", "Task") : task.Title, task.Description, Status(task) };
            if (!MercenariesGameExtensions.IsBuildingBuilt(MercenaryBuilding.Mercenarybuildingtype.PVEZONES))
            {
                about.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TASK_NEEDS_TRAVEL_POINT", "Bounties start from the Travel Point, which isn't built yet. Build it in the Workshop."));
            }
            about.Add(RewardLine(task));
            var menu = new MercenariesMenu(m_owner, AccessibleSpeechUtils.CombineLines(about.FindAll(line => !string.IsNullOrEmpty(line))), () => CloseDetail(popups));
            if (task.IsRenownOffer)
            {
                // Paid in renown on the server (the game asks first); no shop and no money involved
                int cost = RenownCost(task.TaskId);
                int balance = LettuceRenownUtil.GetCurrentRenownTradeData()?.CurrentRenownBalance ?? 0;
                menu.AddOption(cost > 0 ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TAKE_OFFER_FOR", "Take offer for {0} renown, you have {1}", cost, balance) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TAKE_OFFER", "Take offer"), () => PressButton(popups, "OnPurchaseButtonRelease", "take offer"));
                menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TURN_DOWN_OFFER", "Turn down offer"), () => PressButton(popups, "OnDismissButtonRelease", "turn down offer"));
            }
            else if (task.TaskStatus != PegasusLettuce.MercenariesTaskState.Status.CLAIMED && task.TaskId > 0)
            {
                bool done = IsDone(task);
                menu.AddOption(done ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CLAIM_REWARD", "Claim reward") : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ABANDON_TASK", "Abandon task"), () => PressButton(popups, "OnDismissButtonRelease", done ? "claim" : "abandon"));
            }
            // A visitor's chain of tasks: the detail's arrows
            // (the game shows them for visitors' standard tasks only; a tutorial chain moves on by itself)
            if (task.TaskType == MercenaryVisitor.VillageVisitorType.STANDARD && task.TaskChainLength > 1)
            {
                if (task.TaskChainIndex + 1 < task.TaskChainLength)
                {
                    menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NEXT_TASK", "Next task in the chain, {0} of {1}", task.TaskChainIndex + 2, task.TaskChainLength), () => MoveInChain(popups, "OnNextTaskButtonReleased"));
                }
                if (task.TaskChainIndex > 0)
                {
                    menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PREVIOUS_TASK", "Previous task in the chain, {0} of {1}", task.TaskChainIndex, task.TaskChainLength), () => MoveInChain(popups, "OnPreviousTaskButtonReleased"));
                }
            }
            menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_CLOSE", "Close"), () => CloseDetail(popups));
            return menu;
        }

        private static int RenownCost(int offerId)
        {
            foreach (var offer in LettuceVillageDataUtil.ActiveRenownStates ?? new List<PegasusLettuce.MercenariesRenownOfferData>())
            {
                if (offer.RenownOfferId == offerId)
                {
                    return (int)offer.RenownCost;
                }
            }
            return 0;
        }

        private LettuceVillageTaskDetail OpenDetail(LettuceVillagePopupManager popups)
        {
            var detail = Manager(popups)?.Field<LettuceVillageTaskDetail>("m_taskDetail");
            if (detail == null || detail.CurrentTaskData == null || detail.CurrentTaskData.TaskId != m_open.TaskId)
            {
                AccessibilityMgr.Output(m_owner, LocalizedText.GLOBAL_LOADING);
                return null;
            }
            return detail;
        }

        // The detail's own buttons: claim a finished task or ask before abandoning one; take or turn down a renown offer
        // (the game asks first)
        private void PressButton(LettuceVillagePopupManager popups, string button, string what)
        {
            var detail = OpenDetail(popups);
            if (detail == null)
            {
                return;
            }
            AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries task {m_open.TaskId} {what}");
            MenuGameExtensions.Call(detail, button, new object[] { null });
            // The rewards (or the game's question) come next; the board is read again afterwards
            m_open = null;
            if (what == "claim")
            {
                AccessibilityMgr.Output(m_owner, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_CLAIMING", "Claiming"));
            }
        }

        private void MoveInChain(LettuceVillagePopupManager popups, string button)
        {
            var detail = OpenDetail(popups);
            if (detail == null)
            {
                return;
            }
            MenuGameExtensions.Call(detail, button, new object[] { null });
            if (detail.CurrentTaskData != null)
            {
                m_open = detail.CurrentTaskData;
            }
            m_refresh();
        }

        private void CloseDetail(LettuceVillagePopupManager popups)
        {
            var manager = Manager(popups);
            if (manager != null)
            {
                MenuGameExtensions.Call(manager, "DimissTaskDetail");
            }
            m_open = null;
            m_refresh();
        }
    }
}
