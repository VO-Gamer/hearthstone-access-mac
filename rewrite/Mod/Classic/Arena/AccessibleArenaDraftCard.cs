using System;
using System.Collections.Generic;

namespace Accessibility
{
    class AccessibleArenaDraftCard : AccessibleItem
    {
        private readonly EntityDef m_entityDef;

        private bool m_readClass;

        private bool m_countOverride=true;
        private int m_count;
        internal AccessibleArenaDraftCard(AccessibleComponent parent, EntityDef def, int count=1) : base(parent)
        {
            m_entityDef=def;
            m_count=count;
        }

        internal override List<string> GetLines()
        {
            switch (m_entityDef.GetCardType())
            {
                case TAG_CARDTYPE.HERO:
                    return GetLinesForHero();
                case TAG_CARDTYPE.HERO_POWER:
                    return GetLinesForHeroPower();
                case TAG_CARDTYPE.WEAPON:
                case TAG_CARDTYPE.ENCHANTMENT:
                case TAG_CARDTYPE.MINION:
                case TAG_CARDTYPE.SPELL:
                    return GetLinesForNormalCard();
                default:
                    AccessibilityUtils.LogDebug($"AccessibleCollectibleCard: Found unhandled CardType {m_entityDef.GetCardType()}");
                    return GetLinesForNormalCard();
            }
        }

        private List<string> GetLinesForHero()
        {
            if (m_entityDef.IsHeroSkin())
            {
                return GetLinesForHeroSkin();
            }
            else if (m_entityDef.GetArmor() > 0) // TODO: Figure out how we can differentiate this as this is a wild guess
            {
                return GetLinesForHeroCard();
            }
            else
            {
                // Generic default just in case we're missing something
                var lines = new List<string>();
                lines.Add(GetName());

                AccessibleCardUtils.AddLineIfExists(GetResources(), lines);

                return lines;
            }
        }

        private List<string> GetLinesForHeroCard()
        {
            var lines = new List<string>();
            lines.Add(GetName());

            if (m_readClass)
            {
                lines.Add(GetClassName());
            }
            lines.Add(GetCost());
            lines.Add(GetCardType());

            var armor = m_entityDef.GetArmor();

            lines.Add(LocalizationUtils.Format(LocalizationKey.READ_HERO_CARD_ARMOR, armor));

            AccessibleCardUtils.AddLineIfExists(GetDescription(), lines);

            try
            {
                lines.AddRange(AccessibleCardUtils.GetHeroPowerCardLinesForHeroCard(m_entityDef.GetCardId()));
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }

            AccessibleCardUtils.AddLineIfExists(GetRarity(), lines);

            AccessibleCardUtils.AddLineIfExists(AccessibleCardUtils.GetSet(m_entityDef), lines);

            return lines;
        }

        private string GetClassName()
        {
            return GameStrings.GetClassName(m_entityDef.GetClass());
        }

        private List<string> GetLinesForHeroSkin()
        {
            var lines = new List<string>();
            lines.Add(GetName());

                lines.Add(GetClassName());
            return lines;
        }

        private List<string> GetLinesForHeroPower()
        {
            var lines = new List<string>();
            lines.Add(GetName());
            lines.Add(GetCost());

            AccessibleCardUtils.AddLineIfExists(GetDescription(), lines);

            return lines;
        }

        private List<string> GetLinesForNormalCard()
        {
            string className = null;
            if (m_readClass)
            {
                className = GetClassName();
            }

            var lines = new List<string>();

            if (IsCoin())
            {
                AddCoinName(lines);
                AddFavoriteCoinIfNeeded(lines);

                lines.AddRange(AccessibleCardUtils.GetLinesForNormalEntityDef(m_entityDef, TAG_PREMIUM.NORMAL));
            }
            else
            {
                lines.AddRange(AccessibleCardUtils.GetLinesForNormalEntityDef(m_entityDef, TAG_PREMIUM.NORMAL, className, false, GetNumCopies()));
            }

            AccessibleCardUtils.AddLineIfExists(GetCardCount(), lines);

            AccessibleCardUtils.AddLineIfExists(AccessibleCardUtils.GetSet(m_entityDef), lines);

            return lines;
        }

        private bool IsCoin()
        {
            return false;
        }

        private void AddCoinName(List<string> lines)
        {

        }

        private void AddFavoriteCoinIfNeeded(List<string> lines)
        {

        }

        private string GetDescription()
        {
            return m_entityDef.GetCardTextInHand();
        }

        private string GetCardType()
        {
            return AccessibleCardUtils.GetType(m_entityDef.GetCardType());
        }

        private string GetRarity()
        {
            return AccessibleCardUtils.GetRarity(m_entityDef);
        }

        private string GetCost()
        {
            return AccessibleCardUtils.GetCardCost(m_entityDef.GetCost());
        }

        private string GetCardCount()
        {
            var numCopies = GetNumCopies();

            if (numCopies <= 1)
            {
                return "";
            }
            return LocalizationUtils.Format(LocalizationKey.READ_CARD_N_COPIES, numCopies);
        }

        private int GetNumCopies()
        {
            if (m_countOverride)
            {
                // Used by e.g. deck builder
                return m_count;
            }
            else
            {
                return 1;
            }
        }

        private string GetResources()
        {
            return AccessibleCardUtils.GetResourcesForEntityDef(m_entityDef);
        }

        internal string GetName()
        {
            return AccessibleCardUtils.GetNameWithPremium(m_entityDef.GetName(), TAG_PREMIUM.NORMAL);
        }
    }
}
