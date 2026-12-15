using System;
using System.Collections.Generic;
using Hearthstone.Progression;
using Hearthstone.DataModels;

namespace Accessibility
{
    class AccessibleCollectionDeckBoxVisual : AccessibleItem
    {
        private readonly CollectionDeckBoxVisual m_deck;

        private bool m_inCollectionManager;

        internal AccessibleCollectionDeckBoxVisual(AccessibleComponent parent, CollectionDeckBoxVisual deck, bool inCollectionManager=false) : base(parent)
        {
            m_deck = deck;
            m_inCollectionManager = inCollectionManager;
        }

        internal CollectionDeckBoxVisual GetDeck()
        {
            return m_deck;
        }

        internal override List<string> GetLines()
        {
            if (m_inCollectionManager)
            {
                return GetLinesForCollectionManager();
            }
            else
            {
                return GetLinesForNormalDeck();
            }
        }

        private List<string> GetLinesForNormalDeck()
        {
            // Name and class
            var ret = GetCommonDeckLines();
            try
            {
                // Hero level
                var heroLevel = GameUtils.GetHeroLevel(m_deck.GetClass());
                var currentLevel = heroLevel.CurrentLevel?.Level;
                ret.Add(LocalizationUtils.Format(LocalizationKey.SCREEN_CHOOSE_DECK_HERO_LEVEL, currentLevel));
                if (GameUtils.HERO_SKIN_ACHIEVEMENTS.TryGetValue(m_deck.GetClass(), out var value))
                {
                    AchievementDataModel achievementDataModel = AchievementManager.Get().GetAchievementDataModel(value.Golden500Win);
                                AchievementDataModel achievementDataModel2 = AchievementManager.Get().GetAchievementDataModel(value.Honored1kWin);
                    int num = achievementDataModel?.Progress ?? 0;
                    int num2 = achievementDataModel?.Quota ?? 0;
                    if (achievementDataModel != null && AchievementManager.Get().IsAchievementComplete(achievementDataModel.ID))
                    {
                        num = achievementDataModel2?.Progress ?? num;
                        num2 = achievementDataModel2?.Quota ?? num2;
                    }
                    ret.Add(GameStrings.Format("GLOBAL_HERO_WINS", num,""));
                }
            }
            catch (Exception)
            {
                // In some scenarios such as the first time we open practice mode right after the tutorial ends the hero level isn't populated
            }
            if (m_deck.IsLoanerDeck() && FreeDeckMgr.Get().Status == FreeDeckMgr.FreeDeckStatus.TRIAL_PERIOD) {
                ret.Insert(1, LocalizationUtils.Format(LocalizationKey.SCREEN_DECK_PICKER_TRAY_DISPLAY_LOANER_DECK, FreeDeckMgr.Get().TrialPeriodEndTime));
            }
            return ret;
        }



        private List<string> GetLinesForCollectionManager()
        {
            // Name and class for now. TODO: Missing cards later
            return GetCommonDeckLines();
        }

        private List<string> GetCommonDeckLines()
        {
            var ret = new List<string>();

            // Deck name
            var deckName = m_deck.GetDeckNameText().Text;
            var box = m_deck;
            HearthstoneAccess.Beside.Value("collection", "deck name", deckName, () => HearthstoneAccess.MenuData.DeckName(box)); // roadmap Phase 6, log only
            ret.Add(deckName);

            if (SceneMgr.Get()?.GetMode() != SceneMgr.Mode.ADVENTURE)
			{
				// Format
				var deckFormat = m_deck.GetFormatType();
				ret.Add(GameStrings.GetFormatName(deckFormat));
			}

			// Hero name
			var className = GameStrings.GetClassName(m_deck.GetClass());
            if (!className.Equals(deckName, StringComparison.InvariantCultureIgnoreCase))
            {
                ret.Add(className);
            }

            if (m_deck.GetClass() == TAG_CLASS.DEATHKNIGHT)
            {
                ret.Add(AccessibleRuneUtils.StringifyRunePattern(m_deck.GetCollectionDeck().Runes));
            }

            // Invalid cards (used to be missing cards before 23.2.0 but decks can now have more than 30 while being built)
            if (m_deck.Field<bool>("m_isShowingInvalidCardCount"))
            {
                var collectionDeck = m_deck.GetCollectionDeck();
				int maxCardCount = collectionDeck.GetMaxCardCount();
				int totalValidCardCount = collectionDeck.GetTotalValidCardCount();

                ret.Add(LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_CARDS_IN_DECK, totalValidCardCount, maxCardCount));
            }

            return ret;
        }
    }
}
