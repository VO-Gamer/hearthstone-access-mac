using System;
using System.Collections;
using System.Collections.Generic;
using Blizzard.T5.Core;
using Hearthstone.DataModels;
using PegasusShared;

// What build 54 added to (or made internal in) the collection manager's game classes, as extensions over the clean
// game. Names read by reflection are in classic-names.txt.
namespace Accessibility
{
    internal static class CollectionGameExtensions
    {
        // BookTab.IsSelected (added by build 54)
        internal static bool IsSelected(this BookTab tab) => tab.Field<bool>("m_selected");

        // BaconCollectionPageDisplay.OnFinisherClicked (added by build 54): open a finisher's details, as clicking it does
        internal static void OnFinisherClicked(this BaconCollectionPageDisplay page, BattlegroundsFinisherDataModel finisher)
        {
            var pageModel = (BattlegroundsFinisherCollectionPageDataModel)MenuGameExtensions.Call(page, "GetOrCreateFinisherCollectionPageDataModel");
            var display = CollectionManager.Get().GetCollectibleDisplay() as BaconCollectionDisplay;
            if (display == null)
            {
                return;
            }
            if (!string.IsNullOrEmpty(finisher.DetailsRenderConfig))
            {
                MenuGameExtensions.Call(display, "ShowFinisherDetailsRendered", finisher, pageModel);
            }
            else
            {
                MenuGameExtensions.Call(display, "ShowFinisherDetailsDisplay", finisher, pageModel);
            }
            MenuGameExtensions.Call(page, "MarkFinisherSeen", finisher);
        }

        // CollectionDeckTray
        internal static RuneIndicatorVisual GetRuneIndicatorVisualForAccessibility(this CollectionDeckTray tray) => tray.Field<RuneIndicatorVisual>("m_runeIndicatorVisual");

        internal static bool IsZilliaxSideboardOpen(this CollectionDeckTray tray) => tray.IsSideboardOpen && tray.Field<DeckSideboardTray>("m_currentSideboardTray") is ZilliaxDeckSideboardTray;

        internal static void OnBackOutOfCollectionScreen(this CollectionDeckTray tray) => MenuGameExtensions.Call(tray, "OnBackOutOfCollectionScreen");

        // CollectionManager.IsDeleteDeckPending (added by build 54)
        internal static bool IsDeleteDeckPending(this CollectionManager manager) => manager.Field<ICollection>("m_pendingDeckDeleteList")?.Count > 0;

        // CollectiblePageManager.GetCollectionPageDisplay (added by build 54)
        internal static CollectionPageDisplay GetCollectionPageDisplay(this CollectiblePageManager manager) => MenuGameExtensions.Call(manager, "GetCurrentCollectiblePage") as CollectionPageDisplay;

        // DeckTrayCardListContent.GetCardTiles (added by build 54)
        internal static List<DeckTrayDeckTileVisual> GetCardTiles(this DeckTrayCardListContent content) => content.Field<List<DeckTrayDeckTileVisual>>("m_cardTiles");

        // CollectionManagerDisplay.ShouldSeeFilterButton (made internal by build 54)
        internal static bool ShouldSeeFilterButton(this CollectionManagerDisplay display) => (bool)(MenuGameExtensions.Call(display, "ShouldSeeFilterButton") ?? false);

        // DeckOptionsMenu: build 54 made these internal and moved the format names out to a static map
        internal static readonly Map<FormatType, string> s_FORMAT_TO_SWITCH_STRING = new Map<FormatType, string>
        {
            { FormatType.FT_STANDARD, "GLUE_COLLECTION_TO_STANDARD" },
            { FormatType.FT_WILD, "GLUE_COLLECTION_TO_WILD" },
            { FormatType.FT_TWIST, "GLUE_COLLECTION_TO_TWIST" },
        };

        // CollectionInputMgr.CopyEditedDeck (added by build 54): export the deck being edited, as the game's copy does
        internal static void CopyEditedDeck(this CollectionInputMgr input)
        {
            CollectionDeck editedDeck = CollectionManager.Get().GetEditedDeck();
            if (editedDeck != null && UIStatus.Get() != null)
            {
                DeckRuleViolation topViolation = null;
                bool num = editedDeck.CanCopyAsShareableDeck(out topViolation);
                if (topViolation != null)
                {
                    string message = CollectionDeck.GetUserFriendlyCopyErrorMessageFromDeckRuleViolation(topViolation);
                    if (!string.IsNullOrEmpty(message))
                    {
                        UIStatus.Get().AddInfo(message);
                    }
                }
                if (num)
                {
                    ClipboardUtils.CopyToClipboard(editedDeck.GetShareableDeck().Serialize());
                    UIStatus.Get().AddInfo(GameStrings.Get("GLUE_COLLECTION_DECK_COPIED_TOAST"));
                }
            }
        }

        // RuneIndicatorVisual (added by build 54): read and change a Death Knight rune slot
        internal static int AccessibleRuneSlotCount(this RuneIndicatorVisual visual) => visual.runeButtons?.Length ?? 0;

        internal static RuneType AccessibleGetRune(this RuneIndicatorVisual visual, int index)
        {
            return index >= 0 && index < visual.AccessibleRuneSlotCount() ? visual.runeButtons[index].RuneType : RuneType.RT_NONE;
        }

        internal static bool AccessibleCycleRune(this RuneIndicatorVisual visual, int index)
        {
            var currentDeck = visual.Field<CollectionDeck>("m_currentDeck");
            if (currentDeck == null || index < 0 || index >= visual.AccessibleRuneSlotCount())
            {
                return false;
            }
            RuneButton runeButton = visual.runeButtons[index];
            runeButton.ShowNextRune();
            currentDeck.SetRuneAtIndex(runeButton.ButtonIndex, runeButton.RuneType);
            // RuneIndicatorVisual.RunePatternChanged?.Invoke(m_currentDeck): a static event, raised through its field
            var handler = typeof(RuneIndicatorVisual).GetField("RunePatternChanged", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.GetValue(null) as Action<CollectionDeck>;
            handler?.Invoke(currentDeck);
            foreach (KeyValuePair<string, SideboardDeck> sideboard in currentDeck.GetAllSideboards())
            {
                sideboard.Value.UpdateInvalidCardsData();
            }
            return true;
        }

        // CraftingUI: values build 54 kept in fields as the game set them
        private static int ParseNumber(UberText text)
        {
            var digits = new System.Text.StringBuilder();
            foreach (char c in text?.Text ?? "")
            {
                if (char.IsDigit(c))
                {
                    digits.Append(c);
                }
            }
            return int.TryParse(digits.ToString(), out var n) ? n : 0;
        }

        internal static int CraftCost(this CraftingUI ui) => ParseNumber(ui.Field<UberText>("m_craftValue"));

        internal static int DisenchantDustGain(this CraftingUI ui) => ParseNumber(ui.Field<UberText>("m_disenchantValue"));

        internal static int NumOwnedIncludePending(this CraftingUI ui) => CraftingManager.Get()?.GetNumOwnedIncludePending() ?? 0;

        // ManaFilterTab.m_manaCostText (build 54 kept the text UpdateManaText worked out)
        internal static string ManaCostText(this ManaFilterTab tab)
        {
            int manaId = tab.Field<int>("m_manaID");
            if (manaId == -1)
            {
                return GameStrings.Get("GLUE_COLLECTION_ALL");
            }
            var text = manaId.ToString();
            return manaId == 7 ? text + GameStrings.Get("GLUE_COLLECTION_PLUS") : text;
        }

        internal const int NUM_MANA_FILTERS = 7;
    }
}
