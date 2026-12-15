using System.Collections.Generic;

namespace Accessibility
{
    class AccessibleLoanerDeck : AccessibleItem
    {
        public CollectionDeck Deck;
        public LoanerDeckSelectButton Button;
        private string m_description;

        internal AccessibleLoanerDeck(LoanerDeckSelectButton button, CollectionDeck deck, string description) : base(null)
        {
            Button = button;
            Deck = deck;
            m_description = description;
        }

        internal override List<string> GetLines()
        {
            List<string> ret = new List<string>();
            ret.Add(Deck.Name);
            ret.Add(GameStrings.GetClassName(Deck.GetClass()));
            AccessibleCardUtils.AddLineIfExists(m_description, ret);
            return ret;
        }
    }
}
