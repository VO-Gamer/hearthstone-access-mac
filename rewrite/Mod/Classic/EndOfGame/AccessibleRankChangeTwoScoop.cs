using System.Collections.Generic;

// Build 54's accessibility block from RankChangeTwoScoop_NEW (the ranked stars screen after a game: stars earned or
// lost, bonuses, the new rank), moved into its own class beside the game object. The code is build 54's; the game's
// private members it used are read through the properties at the top. ClassicEndScreen.cs drives it.
namespace Accessibility
{
    internal class AccessibleRankChangeTwoScoop
    {
        private static readonly AccessibleRankChangeTwoScoop s_instance = new AccessibleRankChangeTwoScoop();

        private RankChangeTwoScoop_NEW m_target;

        internal static AccessibleRankChangeTwoScoop For(RankChangeTwoScoop_NEW target)
        {
            if (target != s_instance.m_target)
            {
                s_instance.m_target = target;
                s_instance.m_outputLines = new List<string>();
            }
            return s_instance;
        }

        private TranslatedMedalInfo m_currMedalInfo => m_target.Field<TranslatedMedalInfo>("m_currMedalInfo");
        private TranslatedMedalInfo m_prevMedalInfo => m_target.Field<TranslatedMedalInfo>("m_prevMedalInfo");
        private Hearthstone.DataModels.RankedPlayDataModel m_currMedalDataModel => m_target.Field<Hearthstone.DataModels.RankedPlayDataModel>("m_currMedalDataModel");
        private Hearthstone.DataModels.RankedPlayDataModel m_prevMedalDataModel => m_target.Field<Hearthstone.DataModels.RankedPlayDataModel>("m_prevMedalDataModel");
        private bool m_isOnWinStreak => m_target.Field<bool>("m_isOnWinStreak");

        // PlayStarChange read the rank again when no stars changed
        internal bool StarsUnchanged => m_currMedalDataModel.Stars - m_prevMedalDataModel.Stars == 0;

        // Build 54's code from here

    private static int WIN_STREAK_MULT = 2;

    private List<string> m_outputLines = new List<string>();

    private void Output(string text)
    {
        AccessibilityMgr.Output(AccessibleEndGameScreen.Get(), text);
        m_outputLines.Add(text);
    }

    private void ReadCannotLoseStars()
    {
        Output(GameStrings.Get("GLOBAL_RANK_SCRUB_RANK_DESC"));
    }

    private void ReadCannotLoseLevel()
    {
        Output(GameStrings.Get("GLOBAL_RANK_CANT_LOSE_LEVEL"));
    }

    internal void ReadCurrentRank()
    {
        var prevRank = AccessibleRankedUtils.GetRankText(m_prevMedalInfo);
        var curRank = AccessibleRankedUtils.GetRankText(m_currMedalInfo);

        var rankChanged = !prevRank.Equals(curRank);

        if (rankChanged)
        {
            Output(LocalizationUtils.Format(LocalizationKey.UI_RANK_CHANGE_UI_NEW_RANK, curRank));
        }
        else
        {
            Output(LocalizationUtils.Format(LocalizationKey.UI_RANK_CHANGE_UI_CURRENT_RANK, curRank));
        }

        if (!m_currMedalInfo.IsLegendRank())
        {
            var earnedStars = m_currMedalInfo.earnedStars;
            var maxStars = m_currMedalInfo.RankConfig.Stars;

            Output(LocalizationUtils.Format(LocalizationKey.UI_RANK_CHANGE_UI_CURRENT_STARS, earnedStars, maxStars));
        }

        // Rewrite fix: Enter mustn't cut the rank and stars off (they follow "You've earned 1 star")
        AccessibilityMgr.KeepSpeechThroughNextKey();

        // Setup accessible item so players can reread
        AccessibleEndGameScreen.Get().SetupLines(m_outputLines);
    }

    internal void ReadRankUp()
    {
        ReadEarnedOrLostStars();
    }

    internal void ReadRankDown()
    {
        ReadEarnedOrLostStars();
    }

    private void ReadEarnedOrLostStars()
    {
        if (m_currMedalInfo.IsLegendRank())
        {
            if (!m_prevMedalInfo.IsLegendRank())
            {
                // We've just reached legend!
                ReadEarnedStars();
            }

            return;
        }

        var curStarLevel = m_currMedalDataModel.StarLevel;
        var prevStarLevel = m_prevMedalDataModel.StarLevel;
        var curStars = m_currMedalDataModel.Stars;
        var prevStars = m_prevMedalDataModel.Stars;

        if (curStarLevel == prevStarLevel && curStars == prevStars)
        {
            // Nothing changed
            return;
        }

        // Huge mess but there's a few bugs with star level on the previous medal which would mess everything up
        if (prevStarLevel == curStarLevel)
        {
            if (prevStars < curStars)
            {
                ReadEarnedStars();
            }
            else if (prevStars > curStars)
            {
                ReadLostStars();
            }
        }
        else if (prevStarLevel < curStarLevel)
        {
            ReadEarnedStars();
        }
        else if (prevStarLevel > curStarLevel)
        {
            ReadLostStars();
        }
    }

    private void ReadLostStars()
    {
        Output(LocalizationUtils.Format(LocalizationKey.UI_RANK_CHANGE_UI_LOST_STARS, 1));
    }

    private void ReadEarnedStars()
    {
        var starBonus = m_prevMedalDataModel.StarMultiplier;
        if (starBonus > 1)
        {
            Output(LocalizationUtils.Format(LocalizationKey.UI_RANK_CHANGE_UI_STAR_BONUS_MULT, starBonus));
        }

        if (m_isOnWinStreak)
        {
            Output(LocalizationUtils.Format(LocalizationKey.UI_RANK_CHANGE_UI_WIN_STREAK_MULT, WIN_STREAK_MULT));
        }

        var earnedStars = m_prevMedalInfo.starsPerWin;
        if (m_isOnWinStreak)
        {
            earnedStars *= WIN_STREAK_MULT;
        }
        Output(LocalizationUtils.Format(LocalizationKey.UI_RANK_CHANGE_UI_EARNED_STARS, earnedStars));
    }

    internal void ReadStarChange(bool canLoseStars, bool canLoseLevel)
    {
        if (m_currMedalDataModel.IsLegend)
        {
            return;
        }
        else
        {
            var curStarLevel = m_currMedalDataModel.StarLevel;
            var prevStarLevel = m_prevMedalDataModel.StarLevel;
            var curStars = m_currMedalDataModel.Stars;
            var prevStars = m_prevMedalDataModel.Stars;

            if (curStarLevel == prevStarLevel && curStars == prevStars)
            {
                if (!m_currMedalDataModel.IsNewPlayer)
                {
                    if (!canLoseStars)
                    {
                        ReadCannotLoseStars();
                    }
                    else if (!canLoseLevel)
                    {
                        ReadCannotLoseLevel();
                    }
                }
            }
            else
            {
                ReadEarnedOrLostStars();
            }
        }
    }
    }
}
