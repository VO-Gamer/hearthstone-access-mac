using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Accessibility;

namespace Accessibility
{
    /* this is split out from DraftDisplay and the ArenaLandingPageManager because its used in both contexts but we want essentially identical behaviour as of this time
    * Currently, just a helpful wrapper around the processing to avoid duplication. Could be an AccessibleUI,
    * but  with how many states the UI could be in keeping this consistent where possible is likely for the best*/
    internal class AccessibleArenaDeckMgr
{
        private AccessibleListOfItems<AccessibleEditingDeckCard> m_accessibleDeckCards;
        private static AccessibleArenaDeckMgr s_instance = new AccessibleArenaDeckMgr();
        public static AccessibleArenaDeckMgr Get()
        {
            return s_instance;
        }

        // We're explicit about the deck we're passing in because we will likely want to use this when we come to redrafting, and that uses a separate dec internally by all appearances
        // So no default pass here
        public bool TryToSwitchToDeckView(AccessibleComponent parent, CollectionDeck deck)
        {
            if (deck == null)
            {
                NotifyOfEmptyDeck(parent);
                return false;
            }
            m_accessibleDeckCards = new AccessibleListOfItems<AccessibleEditingDeckCard>(parent, deck.GetSlots()
                .Select(slot => new AccessibleEditingDeckCard(parent, slot, false)) // no need for eligibility check since its drafted
                .ToList());
            if (m_accessibleDeckCards.Count == 0)
            {
                NotifyOfEmptyDeck(parent);
                return false;
            }
            m_accessibleDeckCards?.StartReading();
            return true;
        }

        private void NotifyOfEmptyDeck(AccessibleComponent parent)
        {
            AccessibilityMgr.Output(parent, LocalizationUtils.Get(LocalizationKey.ARENA_EMPTY_DECK));
        }

        public bool ShouldCloseDeckView()
        {
            return AccessibleKey.BACK.IsPressed();
        }

        public void HandleAccessibleInput()
        {
            m_accessibleDeckCards?.HandleAccessibleInput();
        }

        public string GetHelp(bool hasDraftModeToggleKey)
        {
            var stringBuilder = new StringBuilder();
            stringBuilder.Append(m_accessibleDeckCards?.GetHelp(true));
            if (stringBuilder.Length > 0)
            {
                stringBuilder.Append(". ");
            }
            if(hasDraftModeToggleKey)
            {
                stringBuilder.Append(LocalizationUtils.Format(LocalizationKey.ARENA_DRAFT_SWITCH_HELP, AccessibleKey.ARENA_TOGGLE_DRAFTING_DECK.ToString()));
            }
            return stringBuilder.ToString();
        }
        }
}
