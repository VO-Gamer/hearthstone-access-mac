using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Accessibility
{
    // The mod's card lookups, in one place. Hearthstone 37.2 (December 2026) gave cards premium variants:
    // CollectionManager.GetCard and the CollectibleCard constructor take a variant number, 0 for the plain one. The mod
    // reads whichever variant the player has: the plain one first, then the card's other variants of that premium.
    // Future-proofing: the game calls are in their own methods (not inlined), so if Blizzard changes them again the
    // failure (MissingMethodException) stays here: the lookup gives null and is logged, and the screen around it carries
    // on (GameCheck also says once that parts of the mod don't match the game).
    internal static class CardVariants
    {
        private static bool s_logged;

        internal static CollectibleCard GetCard(string cardId, TAG_PREMIUM premium)
        {
            try
            {
                return GetCardFromGame(cardId, premium);
            }
            catch (Exception e)
            {
                LogOnce(e);
                return null;
            }
        }

        // A card the player may not own (a shop or adventure list), for reading
        internal static CollectibleCard NewCard(CardDbfRecord record, EntityDef entityDef, TAG_PREMIUM premium)
        {
            try
            {
                return NewCardFromGame(record, entityDef, premium);
            }
            catch (Exception e)
            {
                LogOnce(e);
                return null;
            }
        }

        private static void LogOnce(Exception e)
        {
            if (!s_logged)
            {
                s_logged = true;
                HearthstoneAccess.ModLog.Error("card lookup failed (does this game version still have it?): " + e);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static CollectibleCard NewCardFromGame(CardDbfRecord record, EntityDef entityDef, TAG_PREMIUM premium)
        {
            return new CollectibleCard(record, entityDef, premium, 0);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static CollectibleCard GetCardFromGame(string cardId, TAG_PREMIUM premium)
        {
            var manager = CollectionManager.Get();
            if (manager == null || cardId == null)
            {
                return null;
            }
            var card = manager.GetCard(cardId, premium, 0);
            if (card != null)
            {
                return card;
            }
            List<PremiumVariantsDbfRecord> variants = null;
            try
            {
                variants = GameUtils.GetPremiumVariantsForCard(GameUtils.TranslateCardIdToDbId(cardId), premium);
            }
            catch (Exception)
            {
                // No variant table for this card: there's only the plain one
            }
            if (variants != null)
            {
                foreach (var variant in variants)
                {
                    card = manager.GetCard(cardId, premium, variant.VariantId);
                    if (card != null)
                    {
                        return card;
                    }
                }
            }
            return null;
        }
    }
}
