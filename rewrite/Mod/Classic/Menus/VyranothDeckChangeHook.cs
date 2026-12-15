using System.Linq;

namespace Accessibility
{
    class VyranothDeckChangeHook : AccessibleDeckChangeHook
    {
        public void Run(CollectionDeck deck)
        {
            var vyranothDef = deck.GetSlots().First(s => s.CardID == ClassicGame.StaticField<string>(typeof(VyranothCollectionCardHandler), "VyranothCardId"))
                ?.GetEntityDef();
                if (vyranothDef == null)
            {
                return;
            }

            var actualCount = deck.GetTotalDeckMinionCost();
            var expectedCount = vyranothDef.GetTag(GAME_TAG.DECK_BUILDER_BAR_AMOUNT);

            AccessibilityMgr.Output(AccessibleCollectionManager.Get(), LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_COST_OF_MINIONS_IN_DECK, actualCount, expectedCount));
            }

        public bool ShouldRun(CollectionDeck deck)
        {
            return deck.GetSlots().Any(s => s.CardID == ClassicGame.StaticField<string>(typeof(VyranothCollectionCardHandler), "VyranothCardId"));
        }
    }
}
