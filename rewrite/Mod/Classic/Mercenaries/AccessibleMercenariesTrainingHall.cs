using System;
using System.Collections.Generic;
using Hearthstone;
using Hearthstone.DataModels;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // The village's training hall (new in the rewrite; build 54 said "isn't accessible yet"): its slots, putting a
    // mercenary in (the game's drag and drop), and the slot's own button (collect the experience, or take the mercenary
    // out; the game asks first when that would lose progress). The experience popup after collecting closes with Enter.
    internal class MercenariesTrainingHall
    {
        private readonly AccessibleScreen m_owner;

        private readonly Action m_refresh;

        // The empty slot a mercenary is being chosen for, or -1
        private int m_choosingFor = -1;

        internal MercenariesTrainingHall(AccessibleScreen owner, Action refresh)
        {
            m_owner = owner;
            m_refresh = refresh;
        }

        private static LettuceVillageTrainingHall Hall(LettuceVillagePopupManager popups) => popups?.Field<LettuceVillageTrainingHall>("m_trainingHall");

        private static LettuceTrainingHallPopupDataModel Data(LettuceVillageTrainingHall hall) => hall?.Field<LettuceTrainingHallPopupDataModel>("m_dataModel");

        internal static bool IsBusy(LettuceVillagePopupManager popups) => Hall(popups)?.IsProcessingUpdate() ?? false;

        private static bool ShowingReward(LettuceVillageTrainingHall hall) => hall != null && hall.Field<bool>("m_isShowingMercenariesExperienceRewards");

        internal void Reset() => m_choosingFor = -1;

        private bool m_rewardWasShowing;

        // True once each time the experience popup appears or goes away
        internal bool TakeReadRequest(LettuceVillagePopupManager popups)
        {
            bool showing = ShowingReward(Hall(popups));
            bool changed = showing != m_rewardWasShowing;
            m_rewardWasShowing = showing;
            return changed;
        }

        internal string Signature(LettuceVillagePopupManager popups)
        {
            var hall = Hall(popups);
            var data = Data(hall);
            if (data == null)
            {
                return "";
            }
            // Progress is left out: it ticks up while the menu is open
            return $"{m_choosingFor}|{ShowingReward(hall)}|{hall.IsProcessingUpdate()}|{SlotKey(data.Slot1)}|{SlotKey(data.Slot2)}|{data.MercenaryList?.Count}";
        }

        private static string SlotKey(LettuceTrainingHallSlotDataModel slot) =>
            slot == null ? "" : $"{slot.Locked}{slot.SlotIsEmpty}{slot.Mercenary?.MercenaryId}{slot.TrainingIsComplete}{slot.PreparationText != null}";

        internal MercenariesMenu BuildMenu(LettuceVillagePopupManager popups, Action close)
        {
            var hall = Hall(popups);
            var data = Data(hall);
            if (hall == null || data == null)
            {
                var loading = new MercenariesMenu(m_owner, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TRAINING_HALL", "Training hall"), close);
                loading.AddOption(LocalizedText.GLOBAL_LOADING, () => { });
                return loading;
            }
            if (ShowingReward(hall))
            {
                return RewardMenu(hall);
            }
            if (m_choosingFor >= 0)
            {
                return ChooseMenu(hall, data);
            }
            var menu = new MercenariesMenu(m_owner, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TRAINING_HALL", "Training hall"), close);
            AddSlot(menu, hall, data.Slot1, 0);
            AddSlot(menu, hall, data.Slot2, 1);
            menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_CLOSE", "Close"), close);
            return menu;
        }

        private void AddSlot(MercenariesMenu menu, LettuceVillageTrainingHall hall, LettuceTrainingHallSlotDataModel slot, int index)
        {
            if (slot == null)
            {
                return;
            }
            string name = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT", "Slot {0}", index + 1);
            if (slot.Locked)
            {
                menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_LOCKED", "{0}: locked", name), () => { });
                return;
            }
            if (slot.SlotIsEmpty || slot.Mercenary == null)
            {
                menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_EMPTY", "{0}: empty, choose a mercenary to train", name), () =>
                {
                    m_choosingFor = index;
                    m_refresh();
                });
                return;
            }
            var parts = new List<string> { Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_TRAINING", "{0}: {1}, level {2}", name, slot.Mercenary.MercenaryName, slot.Mercenary.MercenaryLevel) };
            string action;
            if (slot.MercIsMaxLevel)
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_MAX_LEVEL_ITEM", "max level"));
                action = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_TAKE_OUT", "take out");
            }
            else if (!string.IsNullOrEmpty(slot.PreparationText))
            {
                parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_PREPARING", "preparing, {0}", slot.PreparationText));
                action = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_TAKE_OUT", "take out");
            }
            else
            {
                parts.Add(slot.TrainingIsComplete ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_EXPERIENCE_FULL", "{0} experience, full", slot.Progress) : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_EXPERIENCE", "{0} of {1} experience", slot.Progress, slot.MaxExp));
                action = Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_COLLECT", "collect the experience");
            }
            parts.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SLOT_ENTER_TO", "Enter to {0}", action));
            menu.AddOption(AccessibleSpeechUtils.CombineLines(parts), () => PressSlot(hall, index));
        }

        private void PressSlot(LettuceVillageTrainingHall hall, int index)
        {
            if (hall.IsProcessingUpdate())
            {
                AccessibilityMgr.Output(m_owner, LocalizedText.GLOBAL_LOADING);
                return;
            }
            AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries training slot {index} pressed");
            MenuGameExtensions.Call(hall, "OnSlotButtonPressed", index);
        }

        private MercenariesMenu ChooseMenu(LettuceVillageTrainingHall hall, LettuceTrainingHallPopupDataModel data)
        {
            int slot = m_choosingFor;
            // Left and right, as the collection's cards (rewrite, 6 December 2026); Backspace goes back to the slots
            var menu = MercenariesMenu.Choice(m_owner, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TRAIN_IN_SLOT", "Train in slot {0}", slot + 1), () =>
            {
                m_choosingFor = -1;
                m_refresh();
            });
            int count = 0;
            foreach (var merc in data.MercenaryList)
            {
                var m = merc;
                if (m == null)
                {
                    continue;
                }
                count++;
                menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NAME_LEVEL", "{0}, level {1}", m.MercenaryName, m.MercenaryLevel), () =>
                {
                    AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries train {m.MercenaryId} in slot {slot}");
                    hall.PlaceMercenaryInTraining(m.MercenaryId, slot);
                    m_choosingFor = -1;
                    AccessibilityMgr.Output(m_owner, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_TRAINING", "Training {0}", m.MercenaryName));
                });
            }
            if (count == 0)
            {
                menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NONE_CAN_TRAIN", "No mercenaries can train right now"), () => { });
            }
            return menu;
        }

        private MercenariesMenu RewardMenu(LettuceVillageTrainingHall hall)
        {
            var popup = hall.Field<UnityEngine.GameObject>("m_expRewardContainer")?.GetComponent<MercenariesTrainingHallExpRewardPopup>();
            Action dismiss = () =>
            {
                if (popup != null)
                {
                    MenuGameExtensions.Call(popup, "OnClosed");
                }
            };
            // Left and right, as the game's reward screens (rewrite, 6 December 2026): Enter or Backspace closes it
            var menu = MercenariesMenu.Choice(m_owner, Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EXPERIENCE_GAINED", "Experience gained"), dismiss);
            foreach (var reward in popup?.Field<List<MercenaryExpRewardData>>("m_mercenaryExpRewards") ?? new List<MercenaryExpRewardData>())
            {
                string name = CollectionManager.Get()?.GetMercenary(reward.MercenaryId)?.m_mercName ?? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UNKNOWN_NAME", "Mercenary");
                string line = reward.NumberOfLevelUps > 0
                    ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PLUS_EXPERIENCE_LEVEL_UP", "{0}: plus {1} experience, now level {2}", name, reward.Amount, GameUtils.GetMercenaryLevelFromExperience(reward.FinalExperience))
                    : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PLUS_EXPERIENCE", "{0}: plus {1} experience", name, reward.Amount);
                menu.AddOption(line, dismiss);
            }
            menu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_CONTINUE", "Continue"), dismiss);
            return menu;
        }
    }
}
