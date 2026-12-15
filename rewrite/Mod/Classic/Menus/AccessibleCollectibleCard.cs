using System;
using System.Collections.Generic;

namespace Accessibility
{
    class AccessibleCollectibleCard : AccessibleCollectible
    {
        private readonly CollectibleCard m_card;

        private readonly CollectionCardActors m_actors;

        private bool m_readCount;

        private bool m_readClass;

        private bool m_countOverride;
        private int m_count;

        private bool m_readOwned; // Used to read missing vs owned when e.g. crafting cards or seeing hero skins

        private bool m_readFavorites; // Used to read things like "favorite rogue" when reading hero skins or "favorite" when reading card backs

        internal AccessibleCollectibleCard(AccessibleComponent parent, CollectibleCard card, bool readCount=true, bool readClass=false, bool readOwned=false, bool readFavorites=false, CollectionCardActors actors = null) : base(parent)
        {
            m_card = card;
            m_readCount = readCount;
            m_readClass = readClass;
            m_readOwned = readOwned;
            m_readFavorites = readFavorites;

            m_actors = actors;
        }

        // Used for listing cards in e.g. deck building where the card count is not necessarily the owned count
        internal AccessibleCollectibleCard(AccessibleComponent parent,CollectibleCard card, int count) : base(parent)
        {
            m_card = card;
            m_countOverride = true;
            m_count = count;
            m_readCount = true;
            m_readClass = false;
            m_readOwned = false;
            m_readFavorites = false;
        }

        internal override List<string> GetLines()
        {
            switch (m_card.CardType)
            {
                case TAG_CARDTYPE.HERO:
                    return GetLinesForHero();
                case TAG_CARDTYPE.HERO_POWER:
                    return GetLinesForHeroPower();
                case TAG_CARDTYPE.WEAPON:
                case TAG_CARDTYPE.ENCHANTMENT:
                case TAG_CARDTYPE.MINION:
                case TAG_CARDTYPE.SPELL:
                case TAG_CARDTYPE.LOCATION: // Rewrite fix: read like the others (it always was), without logging an error
                    return GetLinesForNormalCard();
                default:
                    AccLog.PrintError($"AccessibleCollectibleCard: Found unhandled CardType {m_card.CardType}");
                    return GetLinesForNormalCard();
            }
        }

        private List<string> GetLinesForHero()
        {
            if (m_card.IsHeroSkin)
            {
                if (m_card.GetEntityDef().HasTag(GAME_TAG.BACON_SKIN))
                {
                    return GetLinesForBattlegroundsHeroSkin();
                }
                else if (m_card.GetEntityDef().HasTag(GAME_TAG.BACON_BOB_SKIN))
                {
                    return GetLinesForBattlegroundsGuideSkin();
                }
                else
                {
                    return GetLinesForTraditionalHeroSkin();
                }
            }
            else if (m_card.GetEntityDef().GetArmor() > 0) // TODO: Figure out how we can differentiate this as this is a wild guess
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

            AddOwnedIfNeeded(lines);

            lines.Add(GetCost());
            lines.Add(GetCardType());

            var armor = m_card.GetEntityDef().GetArmor();

            lines.Add(LocalizationUtils.Format(LocalizationKey.READ_HERO_CARD_ARMOR, armor));

            AccessibleCardUtils.AddLineIfExists(GetDescription(), lines);

            try
            {
                lines.AddRange(AccessibleCardUtils.GetHeroPowerCardLinesForHeroCard(m_card.GetEntityDef().GetCardId()));
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }

            AccessibleCardUtils.AddLineIfExists(GetRarity(), lines);

            AccessibleCardUtils.AddLineIfExists(AccessibleCardUtils.GetSet(m_card.GetEntityDef()), lines);

            return lines;
        }

        private string GetClassName()
        {
            var entityDef = m_card.GetEntityDef();
            if (entityDef.IsMultiClass())
            {
                return MenuGameExtensions.GetFamilyClassNames(entityDef);
            }
            return GameStrings.GetClassName(entityDef.GetClass());
        }

        private List<string> GetLinesForTraditionalHeroSkin()
        {
            var lines = new List<string>();
            lines.Add(GetName());

            if (m_readFavorites && AccessibleCardUtils.ShouldShowFavoriteHeroText(m_card.GetEntityDef()))
            {
                lines.Add(GameStrings.Format("GLUE_COLLECTION_MANAGER_FAVORITE_DEFAULT_TEXT", GameStrings.GetClassName(m_card.GetEntityDef().GetClass())));
            }
            else if (m_readClass)
            {
                lines.Add(GetClassName());
            }

            AddOwnedIfNeeded(lines);

            return lines;
        }

        private List<string> GetLinesForBattlegroundsHeroSkin()
        {
            var lines = new List<string>();
            lines.Add(GetName());
            if (m_readFavorites && BaconHeroSkinUtils.IsBattlegroundsHeroSkinFavorited(m_card.GetEntityDef()))
            {
                lines.Add(GameStrings.Get("GLUE_BACON_COLLECTION_FAVORITE"));
            }

            AddOwnedIfNeeded(lines);
            lines.Add(GetRarity());
            return lines;
        }

        private List<string> GetLinesForBattlegroundsGuideSkin()
        {
            var lines = new List<string>();
            lines.Add(GetName());
            if (m_readFavorites && BaconHeroSkinUtils.IsBattlegroundsGuideSkinFavorited(m_card.GetEntityDef()))
            {
                lines.Add(GameStrings.Get("GLUE_BACON_COLLECTION_FAVORITE_GUIDE"));
            }

            AddOwnedIfNeeded(lines);
            lines.Add(GetRarity());
            return lines;
        }

        private void AddOwnedIfNeeded(List<string> lines)
        {
            if (m_readOwned)
            {
                AccessibleCardUtils.AddOwnedLine(lines, GetNumCopies().OwnedCopies);
            }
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
                AddOwnedIfNeeded(lines);

                lines.AddRange(AccessibleCardUtils.GetLinesForNormalEntityDef(m_card.GetEntityDef(), m_card.PremiumType));
            }
            else
            {
                lines.AddRange(AccessibleCardUtils.GetLinesForNormalEntityDef(m_card.GetEntityDef(), m_card.PremiumType, className, m_readOwned, GetNumCopies().OwnedCopies));
            }

            AccessibleCardUtils.AddLineIfExists(GetCardCount(), lines);

            AccessibleCardUtils.AddLineIfExists(AccessibleCardUtils.GetSet(m_card.GetEntityDef()), lines);
            return lines;
        }

        private bool IsCoin()
        {
            return CosmeticCoinManager.Get()?.IsCoinCard(m_card.CardId) ?? false;
        }

        private void AddCoinName(List<string> lines)
        {
            var coinRecord = CosmeticCoinManager.Get()?.GetCoinRecord(m_card);

            if (coinRecord != null)
            {
                lines.Add(coinRecord.Name);
            }
        }

        private void AddFavoriteCoinIfNeeded(List<string> lines)
        {
            if (!m_readFavorites)
            {
                return;
            }

            if (CosmeticCoinManager.Get()?.IsFavoriteCoinCard(m_card.CardId) ?? false)
            {
                lines.Add(GameStrings.Get("GLUE_COLLECTION_MANAGER_FAVORITE_COIN"));
            }
        }

        private string GetDescription()
        {
            return m_card.CardInHandText;
        }

        private string GetCardType()
        {
            return AccessibleCardUtils.GetType(m_card.CardType);
        }

        private string GetRarity()
        {
            return AccessibleCardUtils.GetRarity(m_card.GetEntityDef());
        }

        private string GetCost()
        {
            return AccessibleCardUtils.GetCardCost(m_card.ManaCost);
        }

        private string GetCardCount()
        {
            if (!m_readCount)
            {
                return "";
            }

            var numCopies = GetNumCopies();

            if (numCopies.OwnedCopies + numCopies.TrialCopies < 1)
            {
                return "";
            }

            switch(numCopies)
            {
            case {OwnedCopies: >= 1} and {TrialCopies: 0}:
                return LocalizationUtils.Format(LocalizationKey.READ_CARD_N_COPIES, numCopies.OwnedCopies);
            case {OwnedCopies: 0} and {TrialCopies: >= 1}:
                return LocalizationUtils.Format(LocalizationKey.READ_CARD_N_TRIAL_COPIES, numCopies.TrialCopies);
            case {OwnedCopies: >= 1} and {TrialCopies: >= 1}:
                return AccessibleSpeechUtils.HumanizeList(new[]
                {
                    LocalizationUtils.Format(LocalizationKey.READ_CARD_N_COPIES, numCopies.OwnedCopies),
                    LocalizationUtils.Format(LocalizationKey.READ_CARD_N_TRIAL_COPIES, numCopies.TrialCopies)
                });
            default:
                return "";
            }
        }

        private (int OwnedCopies, int TrialCopies) GetNumCopies()
        {
            if (m_countOverride)
            {
                // Used by e.g. deck builder
                return (m_count, 0);
            }
            else
            {
                return (m_card.OwnedCount, m_card.TrialCount);
            }
        }

        private string GetResources()
        {
            return AccessibleCardUtils.GetResourcesForEntityDef(m_card.GetEntityDef());
        }

        internal override string GetName()
        {
            if(IsCoin()) {
                var coinRecord = CosmeticCoinManager.Get()?.GetCoinRecord(m_card);

                if (coinRecord != null)
                {
                    return coinRecord.Name;
                }
            }
        return AccessibleCardUtils.GetNameWithPremium(m_card.Name, m_card.PremiumType);
        }

        internal override void Activate()
        {
            if (AccessibleCollectionManager.Get().IsInEditDeckMode())
            {
                AccessibleInputMgr.ClickLeftMouseButton();
            }
            else
            {
                AccessibleInputMgr.ClickRightMouseButton();
            }
        }

        internal override void UpdateMouse()
        {
            AccessibleInputMgr.MoveMouseTo(m_actors.GetPreferredActor());
        }
    }
}
