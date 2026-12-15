using Hearthstone.DataModels;
using System;
using System.Collections.Generic;
using System.Text;

namespace Accessibility
{
    class AccessibleRankedUtils
    {
        public static string GetBestRank(MedalInfoTranslator medalInfo)
        {
			if (medalInfo == null)
			{
				return null;
			}
            if (medalInfo.IsDisplayable())
            {
                var sb = new StringBuilder();
                var bestFormat = medalInfo.GetBestCurrentRankFormatType();

                if (bestFormat != PegasusShared.FormatType.FT_STANDARD)
                {
                    sb.Append($"{GameStrings.GetFormatName(bestFormat)} ");
                }

                var bestMedal = medalInfo.GetCurrentMedal(bestFormat);
                sb.Append(GetRankText(bestMedal));

                return sb.ToString();
            }

            return "";
        }

        public static string GetRankText(TranslatedMedalInfo medalInfo)
		{
			var sb = new StringBuilder();

			sb.Append(medalInfo.GetRankName());

			if (medalInfo.IsLegendRank())
			{
				sb.Append($" {medalInfo.legendIndex}");
			}

			return sb.ToString();
		}

        public static string GetRankStarsText(TranslatedMedalInfo medalInfo)
		{
			if (!medalInfo.IsLegendRank())
			{
				var earnedStars = medalInfo.earnedStars;
				var maxStars = medalInfo.RankConfig.Stars;

				return LocalizationUtils.Format(LocalizationKey.SCREEN_HEARTHSTONE_RANKED_READ_RANK_CURRENT_STARS, earnedStars, maxStars);
			}

			return null;
		}

        public static string GetStarBonusText(TranslatedMedalInfo medalInfo)
		{
			if (!medalInfo.IsLegendRank() && medalInfo.starsPerWin > 1)
			{
				return LocalizationUtils.Format(LocalizationKey.SCREEN_HEARTHSTONE_RANKED_READ_RANK_CURRENT_STAR_BONUS, medalInfo.starsPerWin);
			}

			return null;
		}

		public static bool PlayerHasStandardDecks()
		{
			return CollectionManager.Get().GetNumberOfStandardDecks() > 0 || PlayerHasLoanerDecks();
		}

		public static bool PlayerHasCasualDecks()
		{
			// This is highly inefficient but maintainability and less conflicts are more important here
			var numStandardDecks = CollectionManager.Get().GetNumberOfStandardDecks();
			var numWildDecks = CollectionManager.Get().GetNumberOfWildDecks();

			var numEligibleDecks = numStandardDecks + numWildDecks;

			return numEligibleDecks > 0 || PlayerHasLoanerDecks();
		}

		public static bool PlayerHasLoanerDecks()
		{
			var freeDeckMgr = FreeDeckMgr.Get();
			return freeDeckMgr.Status == FreeDeckMgr.FreeDeckStatus.TRIAL_PERIOD && freeDeckMgr.GetLoanerDecksCount() > 0;
		}

		public static bool PlayerCanPlayWild()
		{
			if (!CollectionManager.Get().ShouldAccountSeeStandardWild())
			{
				return false;
			}

			// This is highly inefficient but maintainability and less conflicts are more important here
			var numStandardDecks = CollectionManager.Get().GetNumberOfStandardDecks();
			var numWildDecks = CollectionManager.Get().GetNumberOfWildDecks();

			var numEligibleDecks = numStandardDecks + numWildDecks;

			return numEligibleDecks > 0;
		}

	}
}
