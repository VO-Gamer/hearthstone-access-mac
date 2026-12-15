using System;
using System.Collections.Generic;

namespace Accessibility
{
    class VirtualZone : IZone
    {
        private List<Card> m_cards;

        public VirtualZone()
        {
            m_cards = new List<Card>();
        }

        public void UpdateCardPosition(Card card, int index)
        {
            m_cards.Remove(card);
            card.SetVirtualZone(this);
            if (index > m_cards.Count)
            {
                m_cards.Add(card);
                return;
            }
            m_cards.Insert(index, card);
        }

        // Rewrite addition: the zone's cards replaced in place, so the zone stays the same object (the mod checks a
        // card's zone against the zone being read, and a new zone each time lost your place)
        public void SetCards(IEnumerable<Card> cards)
        {
            var next = new List<Card>();
            foreach (var card in cards)
            {
                if (card != null && !next.Contains(card))
                {
                    next.Add(card);
                }
            }
            foreach (var old in m_cards)
            {
                if (!next.Contains(old) && old.GetVirtualZone() == this)
                {
                    old.ClearVirtualZone();
                }
            }
            m_cards = next;
            foreach (var card in m_cards)
            {
                card.SetVirtualZone(this);
            }
        }

        public void RemoveCard(Card card)
        {
            m_cards.Remove(card);
            card.ClearVirtualZone();
        }

        public Card GetCardAtSlot(int slot)
        {
            if (slot <= 0 || slot > m_cards.Count)
            {
                return null;
            }
            return m_cards[slot - 1];
        }

        public int GetCardCount()
        {
            return m_cards.Count;
        }

        public int FindCardPos(Card card)
        {
            return 1 + m_cards.FindIndex((Card currCard) => currCard == card);
        }

    }
}