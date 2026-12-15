using System.Collections.Generic;

namespace Accessibility
{
    class AccessibleCollectionHeroPickerButton : AccessibleItem
    {
        private readonly HeroPickerButton m_button;

        internal AccessibleCollectionHeroPickerButton(AccessibleComponent parent, HeroPickerButton button) : base(parent)
        {
            m_button = button;
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string>();

            var heroClass = m_button.GetEntityDef().GetClass();
            var className = GameStrings.GetClassName(heroClass);

            if (className != null && className.Length > 0)
            {
                ret.Add(className);
            }

            var numHeroesForClass = GetCountOfHeroesForClass(heroClass);
			var numHeroesOwnedForClass = CollectionManager.Get().GetCountOfOwnedHeroesForClass(heroClass);

            ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_CLASS_UNLOCK_PROGRESS, numHeroesOwnedForClass, numHeroesForClass));

            return ret;
        }

		private int GetCountOfHeroesForClass(TAG_CLASS heroClass)
		{
			List<CollectibleCard> cards = CollectionManager.Get().FindCards(null, null, null, null, minOwned: 0, isHero: true, theseClassTypes: new TAG_CLASS[1] { heroClass }).m_cards;
            var uniqueHeroes = new HashSet<int>(); // Keep track of IDs so golden skins and similar things don't interfere

            cards.ForEach(c => uniqueHeroes.Add(c.CardDbId));

            return uniqueHeroes.Count;
		}

		internal HeroPickerButton GetHeroPickerButton()
        {
            return m_button;
        }
    }
}
