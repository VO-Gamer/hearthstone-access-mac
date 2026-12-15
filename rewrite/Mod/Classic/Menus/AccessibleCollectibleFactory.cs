using System;
using System.Collections.Generic;
using System.Linq;

namespace Accessibility
{
    static class AccessibleCollectibleFactory
    {
        internal static List<AccessibleCollectible> MakeAccessibleCollectibles<TCollectible>(ICollection<TCollectible> collectibles, List<CollectionCardActors> cardActors, bool readOwned, bool readFavorites) where TCollectible : ICollectible
        {
            switch (collectibles)
            {
                case List<CollectibleCard> cards:
                return MakeAccessibleCollectibleCards(cards, cardActors, readOwned, readFavorites);
                case List<CollectibleBattlegroundsFinisher> finishers:
                return MakeAccessibleCollectibleBattlegroundsFinishers(finishers);
                default:
                return null;
            }
        }

        private static List<AccessibleCollectible> MakeAccessibleCollectibleCards(List<CollectibleCard> cards, List<CollectionCardActors> cardActors, bool readOwned, bool readFavorites)
        {
            var accessibleCards = new List<AccessibleCollectible>(cards.Count);
            for (int i = 0; i < cards.Count(); i++)
            {
                accessibleCards.Add(new AccessibleCollectibleCard(AccessibleCollectionManager.Get(), cards[i], true, false, readOwned, readFavorites, cardActors[i]));
            }
            return accessibleCards;
        }

        private static List<AccessibleCollectible> MakeAccessibleCollectibleBattlegroundsFinishers(List<CollectibleBattlegroundsFinisher> finishers)
        {
            return finishers.Select((finisher) => new AccessibleCollectibleBattlegroundsFinisher(AccessibleCollectionManager.Get(), finisher) as AccessibleCollectible).ToList();
        }
    }
}