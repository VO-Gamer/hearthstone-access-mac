// Build 54's SeasonEndDialog block (the popup at the start of a ranked season: rank earned, reward chest, welcome,
// reminders), as a popup beside the game's dialog. Build 54 read the popup each time it moved to a new page
// (HandleAccessibility); the season-* hooks and a per-frame check for the first page call Read.
namespace Accessibility
{
    internal class AccessibleSeasonEndDialog : AccessibleDialog
    {
        private const string REWARD_CHEST_WIDGET_OPEN_EVENT_NAME = "CLICKED";

        private readonly SeasonEndDialog m_dialog;

        internal AccessibleSeasonEndDialog(SeasonEndDialog dialog)
        {
            m_dialog = dialog;
        }

        // SeasonEndDialog.MODE is the game's own (private) enum: compared by name
        private string m_currentMode => m_dialog.Field<object>("m_currentMode")?.ToString();
        private SeasonEndDialog.SeasonEndInfo m_seasonEndInfo => m_dialog.Field<SeasonEndDialog.SeasonEndInfo>("m_seasonEndInfo");
        private TranslatedMedalInfo m_seasonBestMedalInfo => m_dialog.Field<TranslatedMedalInfo>("m_seasonBestMedalInfo");
        private NetCache.NetCacheRewardProgress m_rewardProgress => m_dialog.Field<NetCache.NetCacheRewardProgress>("m_rewardProgress");
        private TranslatedMedalInfo m_currentMedalInfo => m_dialog.Field<TranslatedMedalInfo>("m_currentMedalInfo");
        private PegUIElement m_rewardChestLegacy => m_dialog.Field<PegUIElement>("m_rewardChestLegacy");
        private bool m_chestOpened => m_dialog.Field<bool>("m_chestOpened");
        private Hearthstone.UI.Widget m_rankedRewardChestWidget => m_dialog.Field<Hearthstone.UI.Widget>("m_rankedRewardChestWidget");
        private UIBButton m_okayButton => m_dialog.Field<UIBButton>("m_okayButton");

        internal string LastReadMode;

        // Build 54's HandleAccessibility
        internal void Read()
        {
            LastReadMode = m_currentMode;
            switch (m_currentMode)
            {
                case "RANK_EARNED":
                    AccessibilityMgr.ShowUI(this);
                    AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
                    var seasonName = GameUtils.GetRankedSeasonName(m_seasonEndInfo.m_seasonID);
                    var rankName = m_seasonBestMedalInfo.GetRankName();
                    AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.UI_SEASON_END_DIALOG_RANK_EARNED, seasonName, rankName));
                    AccessibilityMgr.Output(this, AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
                    break;
                case "CHEST_EARNED":
                    AccessibilityMgr.ShowUI(this);
                    AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
                    AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_SEASON_END_DIALOG_CHEST_EARNED));
                    AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.UI_SEASON_END_DIALOG_CHEST_EARNED_HELP, AccessibleKey.CONFIRM));
                    break;
                case "SEASON_WELCOME":
                    AccessibilityMgr.ShowUI(this);
                    AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
                    var seasonName2 = GameUtils.GetRankedSeasonName(m_rewardProgress.Season);
                    AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.UI_SEASON_END_DIALOG_SEASON_WELCOME, seasonName2));
                    AccessibilityMgr.Output(this, AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
                    break;
                case "REDUCED_WELCOME":
                    AccessibilityMgr.ShowUI(this);
                    AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
                    AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_SEASON_END_DIALOG_REDUCED_WELCOME));
                    AccessibilityMgr.Output(this, AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
                    break;
                case "REMINDER_CHEST":
                    int seasonRollRewardMinWins = RankMgr.Get().GetLeagueRecord(m_seasonEndInfo.m_leagueId).SeasonRollRewardMinWins;
                    AccessibilityMgr.ShowUI(this);
                    AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
                    AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.UI_SEASON_END_DIALOG_REMINDER_CHEST, seasonRollRewardMinWins));
                    AccessibilityMgr.Output(this, AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
                    break;
                case "STAR_MULTIPLIER":
                    AccessibilityMgr.ShowUI(this);
                    AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
                    AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.UI_RANKED_BONUS_STARS_POPUP, m_currentMedalInfo.starsPerWin));
                    AccessibilityMgr.Output(this, AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
                    break;
                case "REMINDER_CARDBACK":
                    int seasonCardBackMinWins = RankMgr.Get().GetLocalPlayerMedalInfo().GetSeasonCardBackMinWins();
                    AccessibilityMgr.ShowUI(this);
                    AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
                    AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.UI_SEASON_END_DIALOG_REMINDER_CARDBACK, seasonCardBackMinWins));
                    AccessibilityMgr.Output(this, AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
                    break;
                default:
                    break;
            }
        }

        public override void HandleAccessibleInput()
        {
            if (m_currentMode == "CHEST_EARNED" && AccessibleKey.CONFIRM.IsPressed())
            {
                if (m_rewardChestLegacy != null)
                {
                    m_rewardChestLegacy.TriggerRelease();
                    return;
                }

                if (!m_chestOpened)
                {
                    m_rankedRewardChestWidget.TriggerEvent(REWARD_CHEST_WIDGET_OPEN_EVENT_NAME);
                }
            }
            else if (AccessibleKey.CONFIRM.IsPressed())
            {
                m_okayButton.TriggerRelease();
            }
        }

        public override string GetAccessibleHelp()
        {
            if (m_currentMode == "CHEST_EARNED")
            {
                return LocalizationUtils.Format(LocalizationKey.UI_SEASON_END_DIALOG_CHEST_EARNED_HELP, AccessibleKey.CONFIRM);
            }
            return AccessibleSpeech.PRESS_ENTER_TO_CONTINUE;
        }
    }
}
