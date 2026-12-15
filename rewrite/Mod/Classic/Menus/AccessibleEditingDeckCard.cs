using System.Collections.Generic;

namespace Accessibility
{
    class AccessibleEditingDeckCard : AccessibleItem
    {
        private AccessibleCollectibleCard m_card;

        private CollectibleCard m_collectibleCard;

        private readonly DeckTrayDeckTileVisual m_cardTile;

        private readonly CollectionDeckSlot m_slot;

        private bool m_includeEligibility;

        public AccessibleEditingDeckCard(AccessibleComponent parent, DeckTrayDeckTileVisual cardTile, bool includeEligibility = true) : base(parent)
        {
            m_cardTile = cardTile;
            m_slot = cardTile.GetSlot();
            m_includeEligibility = includeEligibility;
            SetupCard();
        }

        public AccessibleEditingDeckCard(AccessibleComponent parent, CollectionDeckSlot slot, bool includeEligibility = true) : base(parent)
        {
            m_slot = slot;
            m_includeEligibility = includeEligibility;
            SetupCard();
        }

        private void SetupCard()
        {
            var cardId = m_slot.CardID;
            var cardRecord = GameUtils.GetCardRecord(cardId);
            var cardEntityDef = m_slot.GetEntityDef();
            var premium = m_cardTile != null ? m_cardTile.GetPremium() : m_slot.PreferredPremium;

            m_collectibleCard = CardVariants.NewCard(cardRecord, cardEntityDef, premium);
        }

        internal override List<string> GetLines()
        {
            int count = m_slot?.Count ?? 1;
            m_card = new AccessibleCollectibleCard(m_parent, m_collectibleCard, count);
            var lines = m_card.GetLines();
            var eligibility = GetEligibility();
            if (m_includeEligibility && eligibility != null)
            {
                lines.Insert(1, eligibility);
            }
            return lines;
        }

        private string GetEligibility()
        {
            if (m_cardTile != null)
            {
                var deck = m_cardTile.GetDeck();
                if (!deck.Runes.CanAddRunes(m_collectibleCard.Runes, 3))
                {
                    return LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_INVALID_CARD);
                }
                switch (deck.GetSlotStatus(m_cardTile.GetSlot()))
                {
                    case CollectionDeck.SlotStatus.MISSING:
                    return GameStrings.Get("GLUE_COLLECTION_MANAGER_SEARCH_MISSING");
                    case CollectionDeck.SlotStatus.NOT_VALID:
                    return LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_INVALID_CARD);
                    default:
                    return null;
                }
            }
            else if (!m_slot.Owned)
            {
                return GameStrings.Get("GLUE_COLLECTION_MANAGER_SEARCH_MISSING");
            }
            return null;
        }

        public DeckTrayDeckTileVisual GetCardTile()
        {
            return m_cardTile;
        }
    }
}
