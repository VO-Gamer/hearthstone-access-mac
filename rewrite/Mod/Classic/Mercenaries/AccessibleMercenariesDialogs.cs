using UnityEngine;

// Mercenaries dialogs build 54 left unread (InaccessibleDialogBase: "this dialog hasn't been made accessible", and no
// keys): the season reward chest the Fighting Pit shows after a Mercenaries season ends, and "Zone Unlocked" when a new
// bounty zone opens. Rewrite, 5 December 2026 (the player: "in the fighting pit, when you get rewards, and you click to
// accept them, it locks your screen up"): the general dialog reader could read them but not open the chest (a click on
// a 3D widget) or close either one, and the game's input stays off while they're up. Both appear from a coroutine
// (ShowWhenReady), so ClassicMenus.Frame reads them once they're shown.
namespace Accessibility
{
    internal static class MercenariesDialogWatch
    {
        // Every frame
        internal static void Frame()
        {
            var dialog = DialogManager.Get()?.Field<DialogBase>("m_currentDialog");
            if (!(dialog is MercenariesSeasonRewardsDialog) && !(dialog is MercenariesZoneUnlockDialog))
            {
                return;
            }
            if (!dialog.IsShown())
            {
                return;
            }
            if (AccessibleDialog.For(dialog) is AccessibleMercenariesDialog accessible && !accessible.HasBeenRead)
            {
                HearthstoneAccess.ModLog.Info($"[MacDiag] {dialog.GetType().Name} shown");
                HearthstoneAccess.DialogData.Shown(dialog, () => AccessibleDialog.Safely(dialog, accessible.ReadPopup));
            }
        }
    }

    internal abstract class AccessibleMercenariesDialog : AccessibleDialog
    {
        internal bool HasBeenRead { get; private set; }

        internal void ReadPopup()
        {
            HasBeenRead = true;
            Read();
        }

        protected abstract void Read();
    }

    // "Mercenary Rating Reward": Enter opens the chest; its rewards come up in the reward boxes (AccessibleRewardBoxesDisplay)
    // and, for mercenaries and items, as banners after them, which Enter closes here one by one. Then the dialog closes.
    internal sealed class AccessibleMercenariesSeasonRewardsDialog : AccessibleMercenariesDialog
    {
        // The event the chest widget sends when it's clicked (MercenariesSeasonRewardsDialog.ChestEventListener)
        private const string CHEST_CLICKED_EVENT = "MERC_REWARD_3D_CHEST_CLICKED";

        // How long the chest's opening animation may take before the dialog is moved on without it
        private const float OPENING_TIME = 8f;

        private readonly MercenariesSeasonRewardsDialog m_dialog;
        private float m_openedAt = -1f;
        private bool m_openedWithoutChest;

        internal AccessibleMercenariesSeasonRewardsDialog(MercenariesSeasonRewardsDialog dialog)
        {
            m_dialog = dialog;
        }

        private bool ChestOpened => m_dialog.Field<bool>("m_chestOpened");

        protected override void Read()
        {
            AccessibilityMgr.ShowUI(this);
            AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
            AccessibilityMgr.Output(this, GameStrings.Get("GLUE_LETTUCE_SEASON_RATING_REWARD_TITLE"));
            AccessibilityMgr.Output(this, GameStrings.Get("GLUE_LETTUCE_SEASON_RATING_REWARD_HEADER"));
            // The rating the chest is for (shown on the chest), then "Next Reward at Rating ..." unless it's the top one
            int rating = RewardRating();
            if (rating > 0)
            {
                AccessibilityMgr.Output(this, $"{GameStrings.Get("GLUE_LETTUCE_SEASON_REWARD_DECKSELECT_TITLE_TEXT_RATING")} {rating}");
            }
            var footer = m_dialog.m_footer;
            if (footer != null && footer.gameObject.activeInHierarchy && !string.IsNullOrEmpty(footer.Text))
            {
                AccessibilityMgr.Output(this, footer.Text);
            }
            AccessibilityMgr.Output(this, GetAccessibleHelp());
        }

        private int RewardRating()
        {
            var info = m_dialog.Field<MercenariesSeasonRewardsDialog.Info>("m_info");
            if (info == null)
            {
                return 0;
            }
            var record = LettucePlayDisplay.SortedRewardRecords?.Find(r => r.ID == info.m_rewardAssetId);
            return record != null ? record.MinPublicRatingUnlock : 0;
        }

        public override void HandleAccessibleInput()
        {
            if (!AccessibleKey.CONFIRM.IsPressed() && !AccessibleKey.BACK.IsPressed())
            {
                return;
            }
            // A banner after the reward boxes (a mercenary, an item) waits for a click
            if (QuestToast.IsQuestActive())
            {
                QuestToast.GetCurrentToast()?.CloseQuestToast();
                return;
            }
            if (!ChestOpened)
            {
                OpenChest();
                return;
            }
            if (m_openedAt < 0f)
            {
                m_openedAt = Time.realtimeSinceStartup; // opened some other way (a click)
            }
            // The rewards are on their way (the chest is opening) or showing
            if (Object.FindFirstObjectByType<RewardBoxesDisplay>() != null || Time.realtimeSinceStartup - m_openedAt < OPENING_TIME)
            {
                AccessibilityMgr.Output(this, LocalizedText.GLOBAL_PLEASE_WAIT, true);
                return;
            }
            // Safety net: the chest's animation never brought the rewards up, or they're done and the dialog stayed. What
            // the game would have done next, so the dialog can't stay (the rewards are the player's already: the dialog only
            // shows them)
            if (!m_openedWithoutChest && m_dialog.Field<object>("m_boxRewards") == null)
            {
                m_openedWithoutChest = true;
                m_openedAt = Time.realtimeSinceStartup;
                HearthstoneAccess.ModLog.Info("[MacDiag] Mercenaries season rewards: the chest didn't bring the rewards up; showing them");
                MenuGameExtensions.Call(m_dialog, "OpenRewards");
                return;
            }
            HearthstoneAccess.ModLog.Info("[MacDiag] Mercenaries season rewards: closing the dialog");
            MenuGameExtensions.Call(m_dialog, "AckAndHide");
        }

        private void OpenChest()
        {
            var chest = m_dialog.Field<Hearthstone.UI.Widget>("m_chestWidget");
            if (chest == null)
            {
                AccessibilityMgr.Output(this, LocalizedText.GLOBAL_PLEASE_WAIT, true);
                return;
            }
            chest.TriggerEvent(CHEST_CLICKED_EVENT);
            if (!ChestOpened)
            {
                // The widget's event didn't reach the dialog: its listener directly (it opens the chest only once)
                MenuGameExtensions.Call(m_dialog, "ChestEventListener", CHEST_CLICKED_EVENT);
            }
            m_openedAt = Time.realtimeSinceStartup;
            HearthstoneAccess.ModLog.Info($"[MacDiag] Mercenaries season rewards: chest opened {ChestOpened}");
        }

        public override string GetAccessibleHelp()
        {
            return ChestOpened
                ? AccessibleSpeech.PRESS_ENTER_TO_CONTINUE
                : LocalizationUtils.Format(LocalizationKey.UI_SEASON_END_DIALOG_CHEST_EARNED_HELP, AccessibleKey.CONFIRM);
        }
    }

    // "Zone Unlocked", the zone's name and what it says; Enter (or Backspace) closes it, as a click anywhere does
    internal sealed class AccessibleMercenariesZoneUnlockDialog : AccessibleMercenariesDialog
    {
        private readonly MercenariesZoneUnlockDialog m_dialog;

        internal AccessibleMercenariesZoneUnlockDialog(MercenariesZoneUnlockDialog dialog)
        {
            m_dialog = dialog;
        }

        protected override void Read()
        {
            AccessibilityMgr.ShowUI(this);
            AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
            AccessibilityMgr.Output(this, GameStrings.Get("GLUE_LETTUCE_ZONE_UNLOCK_HEADER"));
            var info = m_dialog.Field<MercenariesZoneUnlockDialog.Info>("m_info");
            var record = info != null ? GameDbf.LettuceBountySet.GetRecord(info.m_zoneId) : null;
            if (record != null)
            {
                string name = record.Name;
                string text = record.UnlockPopupText;
                if (!string.IsNullOrEmpty(name))
                {
                    AccessibilityMgr.Output(this, name);
                }
                if (!string.IsNullOrEmpty(text))
                {
                    AccessibilityMgr.Output(this, text);
                }
            }
            AccessibilityMgr.Output(this, AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
        }

        public override void HandleAccessibleInput()
        {
            if (!AccessibleKey.CONFIRM.IsPressed() && !AccessibleKey.BACK.IsPressed())
            {
                return;
            }
            if (m_dialog.m_clickCatcher != null)
            {
                m_dialog.m_clickCatcher.TriggerRelease();
            }
            else
            {
                m_dialog.Hide();
            }
        }

        public override string GetAccessibleHelp() => AccessibleSpeech.PRESS_ENTER_TO_CONTINUE;
    }
}
