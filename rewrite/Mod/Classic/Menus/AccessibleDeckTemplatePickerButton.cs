using System.Collections.Generic;

namespace Accessibility
{
    class AccessibleDeckTemplatePickerButton : AccessibleItem
    {
        private readonly DeckTemplatePickerButton m_button;

        private bool m_isCustomDeck;

        internal AccessibleDeckTemplatePickerButton(AccessibleComponent parent, DeckTemplatePickerButton button, bool isCustomDeck = false) : base(parent)
        {
            m_button = button;
            m_isCustomDeck = isCustomDeck;
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string>();

            // Template name
            ret.Add(m_button.m_title.Text);

            if (!m_isCustomDeck)
            {
                // Owned cards
                var ownedCardCount = m_button.GetOwnedCardCount();
                int deckSize = CollectionManager.Get().GetDeckSize();
                ret.Add(LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_RECIPE_OWNED_CARDS_COUNT, ownedCardCount, deckSize));
            }

            return ret;
        }
    }
}
