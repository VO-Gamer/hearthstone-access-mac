using System;
using System.Collections.Generic;

namespace Accessibility
{
    class AccessiblePackOpeningCard : AccessibleItem
    {
        private readonly PackOpeningCard m_card;

        private readonly NetCache.BoosterCard m_boosterCard;

        internal AccessiblePackOpeningCard(AccessibleComponent parent, PackOpeningCard card) : base(parent)
        {
            m_card = card;
        }

        internal AccessiblePackOpeningCard(AccessibleComponent parent, NetCache.BoosterCard boosterCard) : base(parent)
        {
            m_boosterCard = boosterCard;
        }

        internal override List<string> GetLines()
        {
            if (m_boosterCard != null || (m_card?.IsRevealed() ?? false))
            {
                return GetLinesForRevealedCard();
            }
            else
            {
                return GetLinesForHiddenCard();
            }
        }

        private List<string> GetLinesForRevealedCard()
        {
            var ret = new List<string>();
            var entityDef = GetEntityDef();
            var premium = GetPremium();
            var roleName = MercenariesAccessibilityUtils.GetRoleName(entityDef.GetMercenaryRole());
            if (!string.IsNullOrEmpty(roleName))
            {
                // Rewrite change (agreed with the player, 21 November 2026): a mercenary in a pack says its role where
                // the class goes (it has no class: build 54 said "UNKNOWN") and no mana cost (Mercenaries has none)
                var lines = AccessibleCardUtils.GetLinesForNormalEntityDef(entityDef, premium, roleName);
                lines.Remove(AccessibleCardUtils.GetCardCost(entityDef.GetCost()));
                ret.AddRange(lines);
            }
            else
            {
                ret.AddRange(AccessibleCardUtils.GetLinesForNormalEntityDef(entityDef, premium, PackOpeningCardClassName(entityDef)));
            }

            if (m_card != null && IsNew())
            {
                ret.Add(LocalizedText.COLLECTION_CARD_NEW);
            }

            return ret;
        }

        private List<string> GetLinesForHiddenCard()
        {
            var ret = new List<string>();

            ret.Add(LocalizationUtils.Get(LocalizationKey.UI_REWARD_TYPE_ONE_CARD));

            return ret;
        }

        private EntityDef GetEntityDef()
        {
            return m_card != null ? m_card.GetEntityDef() : DefLoader.Get().GetEntityDef(m_boosterCard.Def.Name);
        }

        private TAG_PREMIUM GetPremium()
        {
            return m_card != null ? m_card.GetPremium() : m_boosterCard.Def.Premium;
        }

        public PackOpeningCard GetPackOpeningCard()
        {
            return m_card;
        }

        // PackOpeningCard.GetClassName (made internal static by build 54)
        private static string PackOpeningCardClassName(EntityDef entityDef)
        {
            TAG_CLASS @class = entityDef.GetClass();
            if (entityDef.IsMultiClass())
            {
                return MenuGameExtensions.GetFamilyClassNames(entityDef);
            }
            if (@class == TAG_CLASS.NEUTRAL)
            {
                return GameStrings.Get("GLUE_PACK_OPENING_ALL_CLASSES");
            }
            return GameStrings.GetClassName(@class);
        }

        // PackOpeningCard.m_isNew (build 54 worked it out when the card's actor loaded): never seen, and this is the
        // only copy
        private bool IsNew()
        {
            var entityDef = GetEntityDef();
            var card = entityDef != null ? CardVariants.GetCard(entityDef.GetCardId(), m_card.Field<TAG_PREMIUM>("m_premium")) : null;
            return card != null && card.SeenCount < 1 && card.OwnedCount < 2;
        }
    }
}
