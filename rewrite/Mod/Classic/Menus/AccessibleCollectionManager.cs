using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    class AccessibleCollectionManager : AccessibleScreen, AccessibleUI
    {
        private enum Mode
        {
            INVALID,
            TRADITIONAL,
            EMBEDDED,
            BACON, // TODO
            LETTUCE // TODO
        }

        private enum State
        {
            LOADING,
            MAIN_MENU,
            BROWSE_COLLECTION_MENU,
            BROWSING_CARDS,
            BROWSING_COINS,
            BROWSING_CARD_BACKS,
            BROWSING_HERO_SKINS,
            BROWSING_HERO_SKIN_CLASSES,
            MANAGE_DECKS_MENU,
            BROWSING_DECKS_FOR_EDITING,
            BROWSING_DECKS_FOR_DELETING,
            EDIT_DECK_MENU,
            EDIT_DECK_SEE_COLLECTION,
            EDIT_DECK_SEE_DECK,
            EDIT_DECK_RENAME_DECK,
            CREATE_DECK_FROM_CLIPBOARD,
            CRAFTING_MENU,
            CRAFTING_FILTERS,
            CRAFTING_SEE_COLLECTION,
            VIEW_CARD,
            VIEW_CARD_READ_CARD,
            VIEW_CARD_VIEW_RELATED_CARDS,
            VIEW_CARD_CRAFTING,
            BATTLEGROUNDS_MAIN_MENU,
            BATTLEGROUNDS_BROWSING_HERO_SKINS,
            BATTLEGROUNDS_BROWSING_GUIDE_SKINS,
            BATTLEGROUNDS_BROWSING_FINISHERS,
        };

        private State m_curState;

        private Mode m_curMode;

        private AccessibleMenu m_mainMenu;

        private AccessibleMenu m_browseCollectionMenu;

        private AccessibleMenu m_manageDecksMenu;

        private AccessibleHorizontalMenu<AccessibleCollectionDeckBoxVisual> m_editDecksMenu;

        private AccessibleHorizontalMenu<AccessibleCollectionDeckBoxVisual> m_deleteDecksMenu;

        private AccessibleMenu m_editDeckMenu;

        // Collection book stuff
        private TAG_CLASS? m_curClassContext;
        private AccessibleListOfItems<AccessibleCollectible> m_curPageCollectibles;
        private AccessibleListOfItems<AccessibleCollectionCardBack> m_curPageCardBacks; // Card backs code is different than everything else
        private AccessibleListOfItems<AccessibleCollectionHeroPickerButton> m_heroPickerClassButtons; // Hero skins are grouped by classes now
        private bool m_justPressedLeft;
        private int m_curPageNum;
        private bool m_shouldAnnounceBattlegroundsHeroSkinFilterMode;

        // Crafting
        private AccessibleMenu m_craftingMenu;
        private AccessibleMenu m_craftingFiltersMenu;
        private AccessibleMenu m_viewCardMenu;
        private AccessibleMenu m_viewCardCraftingMenu;
        private CraftingUI m_craftingUI;
        private CardInfoPane m_cardInfoPane;
        private EntityDef m_cardBeingRead;
        private TAG_PREMIUM m_cardBeingReadPremium;
        private AccessibleItem m_accessibleCardBeingRead;
        private AccessibleListOfItems<AccessibleMultilineText> m_relatedCards;
        private State m_stateBeforeViewCard; // Used to go back to the right menu after closing a card view

        // Crafting filters
        private AccessibleCheckBox m_normalOwnedCheckbox;
        private AccessibleCheckBox m_normalMissingCheckbox;
        private AccessibleCheckBox m_premiumOwnedCheckbox;
        private AccessibleCheckBox m_premiumMissingCheckbox;
        private AccessibleCheckBox m_includeUncraftableCheckbox;

        private bool m_waitingForServerResponse; // Used to read things more intuitively when regaining focus in certain cases

        private bool m_isExecutingDeeplink; // Used to prevent spam while opening from a deeplink.

        private bool m_justCanceledDisenchantPopup;

        private bool m_isTransitioning;

        internal bool m_willEditDeck;

        private static AccessibleDeckChangeHook[] s_deckChangeHooks = new[] { new VyranothDeckChangeHook() };

        private static AccessibleCollectionManager s_instance = new AccessibleCollectionManager();

        internal static AccessibleCollectionManager Get()
        {
            return s_instance;
        }

        internal void OnCollectionManagerOpened()
        {
            SetMode();
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED && m_curMode != Mode.BACON)
            {
                return;
            }

            m_curState = State.LOADING;
            m_stateBeforeViewCard = State.LOADING;
            m_waitingForServerResponse = false;
            m_justCanceledDisenchantPopup = false;
            m_willEditDeck = false;
            m_shouldAnnounceBattlegroundsHeroSkinFilterMode = true;

            AccessibilityUtils.LogDebug("CM OnCollectionManagerOpened");
            if (m_curMode == Mode.TRADITIONAL || m_curMode == Mode.BACON)
            {
                AccessibilityMgr.SetScreen(this);
            }
        }

        internal void OpenFromDeeplink()
        {
            m_isExecutingDeeplink = true;
        }

        private void SetMode()
        {
            switch (SceneMgr.Get().GetMode())
            {
                case SceneMgr.Mode.COLLECTIONMANAGER:
                m_curMode = Mode.TRADITIONAL;
                break;
                case SceneMgr.Mode.TAVERN_BRAWL:
                case SceneMgr.Mode.PVP_DUNGEON_RUN:
                m_curMode = Mode.EMBEDDED;
                break;
                case SceneMgr.Mode.BACON_COLLECTION:
                case SceneMgr.Mode.BACON:
                m_curMode = Mode.BACON;
                break;
                case SceneMgr.Mode.LETTUCE_COLLECTION:
                m_curMode = Mode.LETTUCE;
                break;
                default:
                m_curMode = Mode.INVALID;
                break;
            }
        }

        private void HandlePageInput()
        {
            HandlePageInput(m_curPageCollectibles);
        }

        private void HandleCardBacksPageInput()
        {
            HandlePageInput(m_curPageCardBacks);
        }

        private void HandlePageInput<T>(AccessibleListOfItems<T> items) where T : AccessibleItem
        {
            if (items != null)
            {
                if (AccessibleKey.READ_NEXT_PAGE.IsPressed())
                {
                    GetPageManager().m_pageRightClickableRegion.TriggerRelease();
                }
                else if (AccessibleKey.READ_PREV_PAGE.IsPressed())
                {
                    GetPageManager().m_pageLeftClickableRegion.TriggerRelease();
                }
                else if (!items.HandleAccessibleInput())
                {
                    if (AccessibleKey.READ_PREV_ITEM.IsPressed())
                    {
                        m_justPressedLeft = true;
                        GetPageManager().m_pageLeftClickableRegion.TriggerRelease();
                    }
                    else if (AccessibleKey.READ_NEXT_ITEM.IsPressed())
                    {
                        GetPageManager().m_pageRightClickableRegion.TriggerRelease();
                    }
                }
                else
                {
                    m_justPressedLeft = false;
                }
            }
        }

        private CollectibleDisplay GetCollectibleDisplay()
        {
            return CollectionManager.Get().GetCollectibleDisplay();
        }

        private CollectionManagerDisplay GetTraditionalCollectibleDisplay()
        {
            return GetCollectibleDisplay() as CollectionManagerDisplay;
        }

        private BaconCollectionDisplay GetBattlegroundsCollectibleDisplay()
        {
            return GetCollectibleDisplay() as BaconCollectionDisplay;
        }


        private ManaFilterTabManager GetManaFilterTabManager()
        {
            return GetTraditionalCollectibleDisplay()?.m_manaTabManager;
        }

        private BookPageManager GetPageManager()
        {
            return GetCollectibleDisplay().GetPageManager();
        }

        private CollectionPageManager GetTraditionalPageManager()
        {
            return GetPageManager() as CollectionPageManager;
        }

        internal BaconCollectionPageManager GetBattlegroundsPageManager()
        {
            return GetPageManager() as BaconCollectionPageManager;
        }

        internal void OnCancelDisenchantPopup()
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            m_justCanceledDisenchantPopup = true;
        }

        internal void OnPageChanged<TCollectible>(int curPageNum, ICollection<TCollectible> collectiblesToDisplay, List<CollectionCardActors> cardActors) where TCollectible : ICollectible
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED && m_curMode != Mode.BACON)
            {
                return;
            }

            AccessibilityUtils.LogDebug("CM OnPageChanged");
            AccessibilityUtils.LogDebug($"CM curPageNum {curPageNum}");

            var classContext = ShouldAnnounceClass() ? GetTraditionalPageManager().Field<CollectionTabInfo>("m_currentClassContext") as CollectionTabInfo? : null;

            AccessibilityUtils.LogDebug($"CM classContext={classContext} | m_curClassContext={m_curClassContext}");

            if (m_curState == State.BATTLEGROUNDS_BROWSING_HERO_SKINS && m_shouldAnnounceBattlegroundsHeroSkinFilterMode)
            {
                ReadBattlegroundsHeroSkinFilterMode();
            }

            if (curPageNum != m_curPageNum && IsBrowsingCards())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_COLLECTION_PAGE_NUM, curPageNum));
                AccessibilityMgr.Output(this, classContext == null ? null : GameStrings.GetClassName((classContext?.tagClass) ?? TAG_CLASS.NEUTRAL));
            }
            else if (curPageNum != m_curPageNum && IsBrowsingOtherCollectibles())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_COLLECTION_PAGE_NUM, curPageNum));
            }

            var readOwned = IsBrowsingOtherCollectibles() || IsCrafting() || m_curMode == Mode.BACON;
            var readFavorites = m_curState == State.BROWSING_HERO_SKIN_CLASSES || m_curState == State.BROWSING_HERO_SKINS || m_curState == State.BROWSING_COINS || m_curMode == Mode.BACON;

            var accessibleCollectibles = AccessibleCollectibleFactory.MakeAccessibleCollectibles(collectiblesToDisplay, cardActors, readOwned, readFavorites);

            if (accessibleCollectibles == null)
            {
                return;
            }

            var curPageCards = new AccessibleListOfItems<AccessibleCollectible>(this, accessibleCollectibles);

            if (IsWaitingForServerResponse() && (m_stateBeforeViewCard == State.CRAFTING_SEE_COLLECTION || m_stateBeforeViewCard == State.BROWSING_CARDS))
            {
                OnServerResponse();

                var prevIndex = m_curPageCollectibles.GetItemBeingReadIndex();
                var readFromIndex = Math.Min(prevIndex, curPageCards.Count);

                if (m_curClassContext != classContext?.tagClass || m_curPageNum != curPageNum)
                {
                    readFromIndex = 0;
                }

                curPageCards.StartReadingFromIndex(readFromIndex);
            }
            else if (m_curPageCollectibles == null || !SameCards(curPageCards.Items, m_curPageCollectibles.Items))
            {
                if (IsBrowsingCards() || IsBrowsingOtherCollectibles())
                {
                    if (m_justPressedLeft)
                    {
                        curPageCards.StartReadingReverse();
                    }
                    else
                    {
                        curPageCards.StartReading();
                    }
                }
            }

            m_curPageCollectibles = curPageCards;
            m_curClassContext = classContext?.tagClass;
            m_curPageNum = curPageNum;
            m_justPressedLeft = false;
        }

        private bool ShouldAnnounceClass()
        {
            return (m_curMode == Mode.TRADITIONAL || m_curMode == Mode.EMBEDDED) && (!CollectionDeckTray.Get()?.IsZilliaxSideboardOpen() ?? true);
        }

        internal void OnCardBacksPageChanged(int curPageNum, List<CollectionCardActors> cardActors)
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            AccessibilityUtils.LogDebug("CM OnCardBacksPageChanged");
            AccessibilityUtils.LogDebug($"CM curPageNum {curPageNum}");

            if (curPageNum != m_curPageNum)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_COLLECTION_PAGE_NUM, curPageNum));
            }

            var accessibleCardBacks = new List<AccessibleCollectionCardBack>(cardActors.Count);
            foreach (var actor in cardActors)
            {
                var cardBack = actor.GetPreferredActor().GetComponent<CollectionCardBack>(); // Flimsy but covered by tests
                accessibleCardBacks.Add(new AccessibleCollectionCardBack(this, cardBack));
            }

            var curPageCardBacks = new AccessibleListOfItems<AccessibleCollectionCardBack>(this, accessibleCardBacks);

            if (m_curPageCardBacks == null || !SameCardBacks(curPageCardBacks.Items, m_curPageCardBacks.Items))
            {
                if (m_justPressedLeft)
                {
                    curPageCardBacks.StartReadingReverse();
                }
                else
                {
                    curPageCardBacks.StartReading();
                }
            }

            m_curPageCardBacks = curPageCardBacks;
            m_curClassContext = TAG_CLASS.NEUTRAL;
            m_curPageNum = curPageNum;
            m_justPressedLeft = false;
        }

        internal void OnShowNoMatchesFound(string key)
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED && m_curMode != Mode.BACON)
            {
                return;
            }

            var text = GameStrings.Get(key);
            m_curPageCollectibles = new AccessibleListOfItems<AccessibleCollectible>(this, new List<AccessibleCollectible>(), text);
            m_curPageCollectibles.StartReading();
        }

        private bool SameCards(List<AccessibleCollectible> l1, List<AccessibleCollectible> l2)
        {
            if (l1.Count != l2.Count)
            {
                return false;
            }

            for (int i = 0; i < l1.Count; i++)
            {
                if (!l1[i].GetName().Equals(l2[i].GetName()))
                {
                    return false;
                }
            }

            return true;
        }

        private bool SameCardBacks(List<AccessibleCollectionCardBack> l1, List<AccessibleCollectionCardBack> l2)
        {
            if (l1.Count != l2.Count)
            {
                return false;
            }

            for (int i = 0; i < l1.Count; i++)
            {
                if (l1[i].GetCardBackId() != l2[i].GetCardBackId())
                {
                    return false;
                }
            }

            return true;
        }

        internal void OnCollectionManagerClosed()
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            m_isExecutingDeeplink = false;

            AccessibilityUtils.LogDebug("CM OnCollectionManagerClosed");
            AccessibilityMgr.TransitioningScreens();
        }

        internal void OnCollectibleDisplayReady()
        {
            AccessibilityUtils.LogDebug("CM OnCollectibleDisplayReady");
            AccessibilityUtils.LogDebug($"{SceneMgr.Get().GetMode()}");

            if (m_isExecutingDeeplink)
            {
                return;
            }

            if (m_curMode == Mode.TRADITIONAL)
            {
                SetupMainMenu();
            }
            else if (m_curMode == Mode.BACON)
            {
                SetupBattlegroundsMainMenu();
            }
        }

        internal void OnChangeViewMode(CollectionUtils.ViewMode prevMode, CollectionUtils.ViewMode curMode)
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            if (prevMode == CollectionUtils.ViewMode.MASS_DISENCHANT && curMode == CollectionUtils.ViewMode.CARDS)
            {
                AccessibleMassDisenchant.Get().HideThis();
            }
        }

        #region Battlegrounds
        private AccessibleMenu m_BattlegroundsMainMenu;

        private void SetupBattlegroundsMainMenu()
        {
            m_BattlegroundsMainMenu = new AccessibleMenu(this, LocalizationUtils.Get(LocalizationKey.GLOBAL_MY_COLLECTION), () => Navigation.GoBack());
            m_BattlegroundsMainMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_BROWSE_HERO_SKINS), BattlegroundsBrowseHeroSkins);
            m_BattlegroundsMainMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_BROWSE_GUIDE_SKINS), BattlegroundsBrowseGuideSkins);
            m_BattlegroundsMainMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_BROWSE_FINISHERS), BattlegroundsBrowseFinishers);

            ReadBattlegroundsMainMenu();
        }

        private void ReadBattlegroundsMainMenu(bool readMenuName=true)
        {
            m_BattlegroundsMainMenu.StartReading(readMenuName);
            m_curState = State.BATTLEGROUNDS_MAIN_MENU;
        }

        private void RereadBattlegroundsMainMenu()
        {
            ReadBattlegroundsMainMenu(false);
        }


        private void BattlegroundsBrowseHeroSkins()
        {
            m_curState = State.BATTLEGROUNDS_BROWSING_HERO_SKINS;
            var heroSkinsTab = GetBattlegroundsPageManager().m_heroSkinsTab;
            if (heroSkinsTab.IsSelected())
            {
                ReadBattlegroundsHeroSkinFilterMode();
                StartReadingCurrentPage(m_curPageCollectibles);
            }
            else
            {
                ChangeToTab(heroSkinsTab);
            }
        }

        private void BattlegroundsBrowseGuideSkins()
        {
            m_curState = State.BATTLEGROUNDS_BROWSING_GUIDE_SKINS;
            var guideSkinsTab = GetBattlegroundsPageManager().m_guideSkinsTab;
            if (guideSkinsTab.IsSelected())
            {
                StartReadingCurrentPage(m_curPageCollectibles);
            }
            else
            {
                ChangeToTab(guideSkinsTab);
            }
        }

        private void BattlegroundsBrowseFinishers()
        {
            m_curState = State.BATTLEGROUNDS_BROWSING_FINISHERS;
            var finishersTab = GetBattlegroundsPageManager().m_finishersTab;
            if (finishersTab.IsSelected())
            {
                StartReadingCurrentPage(m_curPageCollectibles);
            }
            else
            {
                ChangeToTab(finishersTab);
            }
        }

        private void ReadBattlegroundsHeroSkinFilterMode()
        {
            m_shouldAnnounceBattlegroundsHeroSkinFilterMode = false;
            var currentFilterMode = GetBattlegroundsCollectibleDisplay().GetHeroSkinFilterMode();
            switch (currentFilterMode)
            {
                case CollectionUtils.BattlegroundsHeroSkinFilterMode.DEFAULT:
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_HERO_SKIN_FILTER_MODE_OWNED));
                break;
                case CollectionUtils.BattlegroundsHeroSkinFilterMode.ALL:
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_BATTLEGROUNDS_HERO_SKIN_FILTER_MODE_ALL));
                break;
            }
        }


        #endregion

        #region Input

        public void HandleInput()
        {
            switch (m_curState)
            {
                case State.BROWSING_CARDS:
                case State.BROWSING_COINS:
                case State.BATTLEGROUNDS_BROWSING_FINISHERS:
                case State.BATTLEGROUNDS_BROWSING_GUIDE_SKINS:
                case State.BATTLEGROUNDS_BROWSING_HERO_SKINS:
                    HandleBrowsingCollectionInput();
                    break;
                case State.BROWSING_HERO_SKINS:
                    HandleBrowsingCollectionInput(true);
                    break;
                case State.BROWSING_CARD_BACKS:
                    HandleBrowsingCardBacksInput();
                    break;
                case State.BROWSING_HERO_SKIN_CLASSES:
                    HandleBrowsingHeroSkinClassesInput();
                    break;
                case State.MANAGE_DECKS_MENU:
                    m_manageDecksMenu?.HandleAccessibleInput();
                    break;
                case State.BROWSING_DECKS_FOR_EDITING:
                    m_editDecksMenu?.HandleAccessibleInput();
                    break;
                case State.BROWSING_DECKS_FOR_DELETING:
                    m_deleteDecksMenu?.HandleAccessibleInput();
                    break;
                case State.MAIN_MENU:
                    m_mainMenu?.HandleAccessibleInput();
                    break;
                    case State.BATTLEGROUNDS_MAIN_MENU:
                    m_BattlegroundsMainMenu?.HandleAccessibleInput();
                    break;
                case State.BROWSE_COLLECTION_MENU:
                    m_browseCollectionMenu?.HandleAccessibleInput();
                    break;
                case State.EDIT_DECK_MENU:
                    m_editDeckMenu?.HandleAccessibleInput();
                    break;
                case State.EDIT_DECK_SEE_COLLECTION:
                    HandleEditDeckSeeCollection();
                    break;
                case State.EDIT_DECK_SEE_DECK:
                    HandleEditDeckSeeDeck();
                    break;
                case State.CRAFTING_MENU:
                    m_craftingMenu?.HandleAccessibleInput();
                    break;
                case State.CRAFTING_FILTERS:
                    m_craftingFiltersMenu?.HandleAccessibleInput();
                    break;
                case State.CRAFTING_SEE_COLLECTION:
                    HandleCraftingSeeCollection();
                    break;
                case State.VIEW_CARD:
                    m_viewCardMenu?.HandleAccessibleInput();
                    break;
                case State.VIEW_CARD_READ_CARD:
                    HandleViewCardReadCard();
                    break;
                    case State.VIEW_CARD_VIEW_RELATED_CARDS:
                    HandleViewCardViewRelatedCards();
                    break;
                case State.VIEW_CARD_CRAFTING:
                    m_viewCardCraftingMenu?.HandleAccessibleInput();
                    break;
                default:
                    break;
            }
        }

        private void HandleCommonBrowseCollectionInput()
        {
            UpdateMouseWhenBrowsingCollection();

            if (AccessibleKey.GLOBAL_FIND.IsPressed())
            {
                var collectionSearch = GetCollectibleDisplay().m_search;
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_SEARCH_PROMPT));
                collectionSearch.m_background.TriggerRelease();
                collectionSearch.ClearFilter(false);
                return;
            }

            if (IsBrowsingCards())
            {
                HandleCommonBrowsingCardsInput();
            }
            else
            {
                HandlePageInput();
            }
        }

        private void HandleCommonBrowsingCardsInput()
        {
            HandleManaFiltersInput();
            if (!HandleClassTabsInput())
            {
                HandlePageInput(); // Protect against tabs
            }

            if (AccessibleKey.READ_TOOLTIP.IsPressed())
            {
                AccessibilityUtils.ReadTooltip(this);
            }
        }

        private bool IsBrowsingCards()
        {
            return m_curState == State.BROWSING_CARDS || m_curState == State.CRAFTING_SEE_COLLECTION || m_curState == State.EDIT_DECK_SEE_COLLECTION;
        }

        private bool IsBrowsingOtherCollectibles()
        {
            return m_curState == State.BROWSING_HERO_SKIN_CLASSES || m_curState == State.BROWSING_HERO_SKINS || m_curState == State.BROWSING_CARD_BACKS || m_curState == State.BROWSING_COINS || m_curState == State.BATTLEGROUNDS_BROWSING_FINISHERS || m_curState == State.BATTLEGROUNDS_BROWSING_GUIDE_SKINS || m_curState == State.BATTLEGROUNDS_BROWSING_HERO_SKINS;
        }

        private bool IsCrafting()
        {
            return CraftingTray.Get()?.IsShown() ?? false;
        }

        private void HandleBrowsingCollectionInput(bool heroSkins = false)
        {
            if (m_curState == State.BATTLEGROUNDS_BROWSING_HERO_SKINS && (AccessibleKey.READ_NEXT_VALID_ITEM.IsPressed() || AccessibleKey.READ_PREV_VALID_ITEM.IsPressed()))
            {
                m_shouldAnnounceBattlegroundsHeroSkinFilterMode = true;
                GetBattlegroundsCollectibleDisplay().ToggleHeroSkinFilterMode();
                return;
            }

            HandleCommonBrowseCollectionInput();

            if (AccessibleKey.BACK.IsPressed())
            {
                if (heroSkins)
                {
                    OnBrowseHeroSkins();
                }
                else
                {
                    if (m_curMode == Mode.TRADITIONAL)
                    {
                        RereadMainMenu();
                    }
                    else if (m_curMode == Mode.BACON)
                    {
                        RereadBattlegroundsMainMenu();
                    }
                    RemoveFiltersIfNecessary();
                }
            }
            else if (AccessibleKey.CONFIRM.IsPressed())
            {
                m_curPageCollectibles.GetItemBeingRead()?.Activate();
            }
        }

        private void HandleBrowsingCardBacksInput()
        {
            UpdateMouseWhenBrowsingCardBacks();
            HandleCardBacksPageInput();

            if (AccessibleKey.BACK.IsPressed())
            {
                RereadMainMenu();
                RemoveFiltersIfNecessary();
            }
            else if (AccessibleKey.CONFIRM.IsPressed())
            {
                m_curPageCardBacks.GetItemBeingRead()?.Activate();
            }
        }

        private void HandleBrowsingHeroSkinClassesInput()
        {
            if (AccessibleKey.BACK.IsPressed())
            {
                RereadMainMenu();
                GetCollectibleDisplay().SetViewMode(CollectionUtils.ViewMode.CARDS);
                RemoveFiltersIfNecessary();
            }
            else if (AccessibleKey.CONFIRM.IsPressed())
            {
                ChooseHeroSkinClass(m_heroPickerClassButtons.GetItemBeingRead());
            }
            else
            {
                m_heroPickerClassButtons.HandleAccessibleInput();
            }
        }

        private void ChooseHeroSkinClass(AccessibleCollectionHeroPickerButton button)
        {
            if (button == null)
            {
                return;
            }

            button.GetHeroPickerButton().TriggerRelease();

            m_curState = State.BROWSING_HERO_SKINS;
        }

        private void RemoveFiltersIfNecessary()
        {
            m_shouldAnnounceBattlegroundsHeroSkinFilterMode = true;

            var collectionSearch = GetCollectibleDisplay()?.m_search;
            collectionSearch?.ClearFilter(true);

            var filterTabManager = GetManaFilterTabManager();

            if (filterTabManager?.IsFilterActive ?? false)
            {
                filterTabManager.ClearFilter(true);
            }

            if (CollectionDeckTray.Get()?.IsZilliaxSideboardOpen() ?? false)
            {
                GetTraditionalPageManager()?.m_ZilliaxModulesTab.TriggerRelease();
            }
        }

        private void HandleEditDeckSeeCollection()
        {
            HandleCommonBrowseCollectionInput();

            if (AccessibleKey.BACK.IsPressed())
            {
                SetupEditDeckMenu();
                RemoveFiltersIfNecessary();
            }
            else if (AccessibleKey.CONFIRM.IsPressed())
            {
                m_curPageCollectibles.GetItemBeingRead()?.Activate();
            }
            else
            {
                HandleEditDeckShortcuts();
            }
        }

        private void HandleCraftingSeeCollection()
        {
            HandleCommonBrowseCollectionInput();

            if (AccessibleKey.BACK.IsPressed())
            {
                ReadCraftingMenu();
                RemoveFiltersIfNecessary();
            }
            else if (AccessibleKey.CONFIRM.IsPressed())
            {
                m_curPageCollectibles.GetItemBeingRead()?.Activate();
            }
        }

        private void HandleEditDeckShortcuts()
        {
            if (AccessibleKey.SEE_PLAYER_DECK.IsPressed())
            {
                EditDeckSeeDeck();
            }
            else if (AccessibleKey.SEE_PLAYER_HAND.IsPressed())
            {
                EditDeckAddCards();
            }
        }

        private void HandleEditDeckSeeDeck()
        {
            UpdateMouseWhenEditingDeck();

            m_editingDeckCards?.HandleAccessibleInput();

            if (AccessibleKey.BACK.IsPressed())
            {
                SetupEditDeckMenu();
            }
            else if (AccessibleKey.CONFIRM.IsPressed())
            {
                if (AccessibleKey.CONFIRM.IsPressed())
                {
                    AccessibleInputMgr.ClickLeftMouseButton();
                }
            }
            else if (AccessibleKey.SPACE.IsPressed())
            {
                OpenSideboard();
            }
            else if (AccessibleKey.EDIT_DECK_ENTER_CRAFTING_MODE.IsPressed())
            {
                AccessibleInputMgr.ClickRightMouseButton();
            }
            else
            {
                HandleEditDeckShortcuts();
            }
        }

        internal bool IsInEditDeckMode()
        {
            return m_curState == State.EDIT_DECK_MENU || m_curState == State.EDIT_DECK_RENAME_DECK || m_curState == State.EDIT_DECK_SEE_COLLECTION || m_curState == State.EDIT_DECK_SEE_DECK;
        }

        private void UpdateMouseWhenBrowsingCollection()
        {
            UpdateMouseWhenBrowsingCollectibles(m_curPageCollectibles);
        }

        private void UpdateMouseWhenBrowsingCardBacks()
        {
            UpdateMouseWhenBrowsingCollectibles(m_curPageCardBacks);
        }

        private void UpdateMouseWhenBrowsingCollectibles<T>(AccessibleListOfItems<T> items) where T : AccessibleCollectible
        {
            if (items == null || items.Count == 0)
            {
                return;
            }

            items.GetItemBeingRead()?.UpdateMouse();
        }

        private AccessibleEditingDeckCard m_prevCardBeingRead;

        private void UpdateMouseWhenEditingDeck()
        {
            var curCard = m_editingDeckCards?.GetItemBeingRead();

            if (curCard != m_prevCardBeingRead)
            {
                AccessibilityUtils.CenterScrollbarAroundObject(CollectionDeckTray.Get().m_scrollbar, curCard.GetCardTile().gameObject);
            }

            AccessibleInputMgr.MoveMouseTo(curCard.GetCardTile().GetActor());

            m_prevCardBeingRead = curCard;
        }

        private static bool s_justOutOfSetFilterTray;

        internal void OnSelectFilterItem()
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            s_justOutOfSetFilterTray = true;

            if (m_curState == State.MAIN_MENU)
            {
                // Reset main menu to ease journey
                m_mainMenu.SetIndex(0);
            }
            else if (m_curState == State.CRAFTING_MENU)
            {
                // Focus crafting menu on "browse cards" to ease journey
                if (CanMassDisenchant(CraftingTray.Get()?.m_massDisenchantButton))
                {
                    m_craftingMenu.SetIndex(1);
                }
                else
                {
                    m_craftingMenu.SetIndex(0);
                }
            }
        }

        private bool CanMassDisenchant(PegUIElement massDisenchantButton)
        {
            if (massDisenchantButton == null)
            {
                return false;
            }

            return massDisenchantButton.IsEnabled();
        }

        private void HandleManaFiltersInput()
        {
            int? numKeyPressed = AccessibleInputMgr.TryGetPressedNumKey();

            if (numKeyPressed.HasValue)
            {
                int pressedTab = numKeyPressed.Value;

                if (pressedTab == 10)
                {
                    pressedTab = 0;
                }
                else if (pressedTab > CollectionGameExtensions.NUM_MANA_FILTERS)
                {
                    return;
                }

                var tabs = GetManaFilterTabManager().Field<List<ManaFilterTab>>("m_tabs");

                if (pressedTab >= tabs.Count)
                {
                    return;
                }

                m_justPressedLeft = false;
                ClickManaFilter(tabs[pressedTab]);
            }
        }

        private void ClickManaFilter(ManaFilterTab manaFilterTab)
        {
            if (!GetManaFilterTabManager()?.IsManaValueActive(manaFilterTab.GetManaID()) ?? false)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_MANA_FILTER_ON, manaFilterTab.ManaCostText()));
            }
            else
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_MANA_FILTER_OFF));
            }

            manaFilterTab.TriggerRelease();
        }

        private bool HandleClassTabsInput()
        {
            if (AccessibleKey.READ_NEXT_VALID_ITEM.IsPressed())
            {
                FlipToNextClass(1);
                return true;
            }
            else if (AccessibleKey.READ_PREV_VALID_ITEM.IsPressed())
            {
                FlipToNextClass(-1);
                return true;
            }

            return false;
        }

        private void FlipToFirstClassTab()
        {
            var classTabs = GetTraditionalPageManager().Field<List<CollectionClassTab>>("m_classTabs").FindAll(t => t.IsVisible()); // Show only visible tabs due to filters

            if (classTabs.Count > 0)
            {
                classTabs[0].TriggerRelease();
            }
        }

        private void FlipToNextClass(int inc)
        {
            m_justPressedLeft = false;

            var classTabs = GetTraditionalPageManager().Field<List<CollectionClassTab>>("m_classTabs").FindAll(t => t.IsVisible()); // Show only visible tabs due to filters

            var curClassTab = 0;
            for (int i = 0; i < classTabs.Count; i++)
            {
                if (classTabs[i].IsSelected())
                {
                    curClassTab = i;
                    break;
                }
            }

            int targetClassTab = curClassTab + inc;

            if (targetClassTab < 0)
            {
                targetClassTab = classTabs.Count - 1;
            }
            else if (targetClassTab >= classTabs.Count)
            {
                targetClassTab = 0;
            }

            classTabs[targetClassTab].TriggerRelease();
        }

        private void SetupMainMenu()
        {
            m_mainMenu = new AccessibleMenu(this, LocalizationUtils.Get(LocalizationKey.GLOBAL_MY_COLLECTION), () => Navigation.GoBack());
            m_mainMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_BROWSE_COLLECTION), OnBrowseCollection);
            m_mainMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_MY_DECKS), SetupDeckManagementMenu);

            if (CollectionManagerDisplay.ShouldSeeCraftingButton())
            {
                m_mainMenu.AddOption(GameStrings.Get("GLUE_COLLECTION_CRAFTING_MODE_SHORT"), ClickCraftingButton);
            }

            AddChangeSetButton(m_mainMenu);

            ReadMainMenu();
        }

        private void OnBrowseCollection()
        {
            m_browseCollectionMenu = new AccessibleMenu(this, "", RereadMainMenu);

            m_browseCollectionMenu.AddOption(LocalizedText.GLOBAL_CARD_PLURAL, OnBrowseCards);

            if (GetTraditionalPageManager().m_heroSkinsTab.IsVisible())
            {
                m_browseCollectionMenu.AddOption(GameStrings.Get("GLUE_COLLECTION_MANAGER_HERO_SKINS_TITLE"), OnBrowseHeroSkins);
            }

            if (GetTraditionalPageManager().m_cardBacksTab.IsVisible())
            {
                m_browseCollectionMenu.AddOption(GameStrings.Get("GLUE_COLLECTION_MANAGER_CARD_BACKS_TITLE"), OnBrowseCardBacks);
            }

            if (GetTraditionalPageManager().m_coinsTab.IsVisible())
            {
                m_browseCollectionMenu.AddOption(GameStrings.Get("GLUE_COLLECTION_MANAGER_COINS_TITLE"), OnBrowseCoins);
            }

            m_browseCollectionMenu.StartReading();
            m_curState = State.BROWSE_COLLECTION_MENU;
        }

        private void OnBrowseHeroSkins()
        {
            m_curState = State.LOADING;

            var heroSkinsTab = GetTraditionalPageManager().m_heroSkinsTab;
            if (heroSkinsTab.IsSelected())
            {
                m_heroPickerClassButtons.StartReading();
                m_curState = State.BROWSING_HERO_SKIN_CLASSES;
            }
            else
            {
                ChangeToTab(heroSkinsTab);
            }
        }

        private void OnBrowseCardBacks()
        {
            m_curState = State.BROWSING_CARD_BACKS;

            var cardBacksTab = GetTraditionalPageManager().m_cardBacksTab;
            if (cardBacksTab.IsSelected())
            {
                StartReadingCurrentPage(m_curPageCardBacks);
            }
            else
            {
                ChangeToTab(cardBacksTab);
            }
        }

        private void ResetBook()
        {
            m_curPageCollectibles = null;
            m_curPageCardBacks = null;
            m_curPageNum = 0;
            m_justPressedLeft = false;
            m_curClassContext = TAG_CLASS.NEUTRAL;
        }

        private void StartReadingCurrentPage<T>(AccessibleListOfItems<T> items) where T : AccessibleItem
        {
            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_COLLECTION_PAGE_NUM, m_curPageNum));
            items.StartReading();
        }

        private void OnBrowseCoins()
        {
            m_curState = State.BROWSING_COINS;

            var coinsTab = GetTraditionalPageManager().m_coinsTab;
            if (coinsTab.IsSelected())
            {
                StartReadingCurrentPage(m_curPageCollectibles);
            }
            else
            {
                ChangeToTab(coinsTab);
            }
        }

        private void ChangeToTab(PegUIElement tab)
        {
            ResetBook();
            tab.TriggerRelease();
        }

        private void ReadMainMenu(bool readMenuName = true)
        {
            m_mainMenu.StartReading(readMenuName);
            m_curState = State.MAIN_MENU;
        }

        private void RereadMainMenu()
        {
            ReadMainMenu(false);
        }

        private void OnBrowseCards()
        {
            FlipToFirstClassTab();
            OutputFilter();
            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_COLLECTION_PAGE_NUM, m_curPageNum));
            AccessibilityMgr.Output(this, GameStrings.GetClassName(m_curClassContext ?? TAG_CLASS.NEUTRAL));
            m_curPageCollectibles.StartReading();
            m_curState = State.BROWSING_CARDS;
        }

        private void SetupDeckManagementMenu()
        {
            m_manageDecksMenu = new AccessibleMenu(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_MY_DECKS), RereadMainMenu);

            if (HasDecks())
            {
                m_manageDecksMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK), SetupEditDecksMenu);
            }

            if (CanCreateDecks())
            {
                m_manageDecksMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_NEW_DECK), OnNewDeck);
            }

            if (CanDeleteDecks())
            {
                m_manageDecksMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_DELETE_DECK), SetupDeleteDecksMenu);
            }

            m_manageDecksMenu.StartReading();
            m_curState = State.MANAGE_DECKS_MENU;
        }

        private void SetupDeleteDecksMenu()
        {
            m_deleteDecksMenu = new AccessibleHorizontalMenu<AccessibleCollectionDeckBoxVisual>(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_DELETE_DECK), SetupDeckManagementMenu);
            var scrollbar = CollectionDeckTray.Get().m_scrollbar;

            foreach (var traySection in GetVisibleTraySections())
            {
                var deckBox = traySection.m_deckBox;

                m_deleteDecksMenu.AddOption(new AccessibleCollectionDeckBoxVisual(this, deckBox, true), () => DeleteDeck(deckBox), () => AccessibilityUtils.CenterScrollbarAroundObject(scrollbar, deckBox.gameObject));
            }

            m_deleteDecksMenu.StartReading();
            m_curState = State.BROWSING_DECKS_FOR_DELETING;
        }

        private void DeleteDeck(CollectionDeckBoxVisual deck)
        {
            CollectionManager.Get().RegisterDeckDeletedListener(OnDeckDeleted);
            deck.m_deleteButton.TriggerRelease();
        }

        private void OnDeckDeleted(CollectionDeck removedDeck)
        {
            SetupDeckManagementMenu();

            CollectionManager.Get().RemoveDeckDeletedListener(OnDeckDeleted);
        }

        private void SetupEditDecksMenu()
        {
            m_editDecksMenu = new AccessibleHorizontalMenu<AccessibleCollectionDeckBoxVisual>(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK), SetupDeckManagementMenu);
            var scrollbar = CollectionDeckTray.Get().m_scrollbar;

            foreach (var traySection in GetVisibleTraySections())
            {
                var deckBox = traySection.m_deckBox;
                m_editDecksMenu.AddOption(new AccessibleCollectionDeckBoxVisual(this, deckBox, true), () => EditDeck(deckBox), () => AccessibilityUtils.CenterScrollbarAroundObject(scrollbar, deckBox.gameObject));
            }

            m_editDecksMenu.StartReading();
            m_curState = State.BROWSING_DECKS_FOR_EDITING;
        }

        internal void OnFinishRenamingDeck(bool forceReread = false)
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            if (m_curState == State.EDIT_DECK_RENAME_DECK || forceReread)
            {
                // Prevent against rename notifications when the deck closes
                SetupEditDeckMenu();
            }
        }

        private List<TraySection> GetVisibleTraySections()
        {
            var ret = new List<TraySection>();

            var collectionDeckTray = CollectionDeckTray.Get();
            var decksContent = collectionDeckTray.GetDecksContent();

            foreach (var traySection in decksContent.Field<List<TraySection>>("m_traySections"))
            {
                if (traySection.IsDeckBoxShown())
                {
                    ret.Add(traySection);
                }
            }

            return ret;
        }

        private void SetupEditDeckMenu()
        {
            AccessibilityUtils.LogDebug("Setup EditDeckMenu");

            AccessibleInputMgr.HideMouse();

            var collectionDeckTray = CollectionDeckTray.Get();
            var decksContent = collectionDeckTray.GetDecksContent();
            var deckName = !collectionDeckTray.IsSideboardOpen ? CollectionManager.Get().GetEditedDeck().Name : LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_SIDEBOARD);

            //m_editDeckMenu = new AccessibleMenu(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK), null); // TODO: Back from both edit and create new
            m_editDeckMenu = new AccessibleMenu(this, deckName, null); // TODO: Back from both edit and create new

            m_editDeckMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_ADD_CARDS_OPTION), EditDeckAddCards);
            if (!collectionDeckTray.IsSideboardOpen)
            {
                m_editDeckMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_SEE_DECK_OPTION), () => EditDeckSeeDeck());
                if (CollectionManager.Get().GetEditedDeck()?.GetClass() == TAG_CLASS.DEATHKNIGHT && collectionDeckTray.GetRuneIndicatorVisualForAccessibility() != null)
                    m_editDeckMenu.AddOption(() => Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNES", "Runes: {0}", DescribeDeckRunes()), SetupRuneMenu);
                if (m_curMode == Mode.TRADITIONAL)
                    m_editDeckMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_RENAME_DECK_OPTION), EditDeckRenameDeck);
                m_editDeckMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_COPY_DECK_OPTION), EditDeckCopyDeck);
                if (m_curMode == Mode.TRADITIONAL)
                    SetupEditDeckFormatSwitcherButtons();
                    if (SceneMgr.Get().IsInTavernBrawlMode())
                    m_editDeckMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_DELETE_DECK), () => TavernBrawlDisplay.Get().m_editDeckButton.TriggerRelease());
                m_editDeckMenu.AddOption(CollectionDeckTray.Get().m_doneButton.GetText(), EditDeckDone);
            }
            else
            {
                m_editDeckMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_SEE_SIDEBOARD_OPTION), () => EditDeckSeeDeck());
                if (collectionDeckTray.IsZilliaxSideboardOpen())
                m_editDeckMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_LOAD_SAVED_VERSION_OPTION), SetupSavedZilliaxVersions);
                m_editDeckMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_BACK_TO_DECK_OPTION), CloseSideboard);
            }
            m_editDeckMenu.StartReading();
            m_curState = State.EDIT_DECK_MENU;

            var sideboardContent = collectionDeckTray.GetSideboardCardsContent();
            sideboardContent?.UnregisterCardCountUpdated(OnSideboardCardCountUpdated);
            sideboardContent?.RegisterCardCountUpdated(OnSideboardCardCountUpdated);

            CollectionDeckTray.Get().m_cardsContent.UnregisterCardCountUpdated(OnDeckCardCountUpdated);
            CollectionDeckTray.Get().m_cardsContent.RegisterCardCountUpdated(OnDeckCardCountUpdated);
        }

        // Death Knight runes: each of the 3 rune slots is an option; choosing one moves it to the next rune (Blood,
        // Frost, Unholy, empty), the same as clicking it. Cards that need runes the deck no longer has stay in the
        // deck (the game marks them invalid) until "Remove cards that don't fit the runes" takes them out.
        private void SetupRuneMenu()
        {
            var visual = CollectionDeckTray.Get().GetRuneIndicatorVisualForAccessibility();
            if (visual == null || CollectionManager.Get().GetEditedDeck() == null)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNES_LOCKED", "Runes can't be changed right now"));
                return;
            }
            m_editDeckMenu = new AccessibleMenu(this, Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNES", "Runes: {0}", DescribeDeckRunes()), SetupEditDeckMenu);
            for (int i = 0; i < visual.AccessibleRuneSlotCount(); i++)
            {
                int slot = i;
                m_editDeckMenu.AddOption(() => DescribeRuneSlot(visual, slot), () => CycleRuneSlot(visual, slot));
            }
            m_editDeckMenu.AddOption(() => Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_REMOVE_RUNE_MISFITS", "Remove cards that don't fit the runes ({0})", InvalidRuneCardCount()), RemoveCardsNotFittingRunes);
            m_editDeckMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_GLOBAL_DONE", "Done"), SetupEditDeckMenu);
            m_editDeckMenu.StartReading();
            m_curState = State.EDIT_DECK_MENU;
        }

        private static string RuneName(PegasusShared.RuneType rune)
        {
            switch (rune)
            {
                case PegasusShared.RuneType.RT_BLOOD: return LocalizationUtils.Get(LocalizationKey.READ_CARD_RUNE_BLOOD);
                case PegasusShared.RuneType.RT_FROST: return LocalizationUtils.Get(LocalizationKey.READ_CARD_RUNE_FROST);
                case PegasusShared.RuneType.RT_UNHOLY: return LocalizationUtils.Get(LocalizationKey.READ_CARD_RUNE_UNHOLY);
                default: return Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNE_EMPTY", "empty");
            }
        }

        private static string DescribeRuneSlot(RuneIndicatorVisual visual, int slot)
        {
            return Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNE_SLOT", "Rune {0}: {1}", slot + 1, RuneName(visual.AccessibleGetRune(slot)));
        }

        private static string DescribeDeckRunes()
        {
            var deck = CollectionManager.Get().GetEditedDeck();
            if (deck == null)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNES_NONE", "none");
            }
            var text = AccessibleRuneUtils.StringifyRunePattern(deck.Runes);
            return string.IsNullOrEmpty(text) ? Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNES_NONE", "none") : text;
        }

        private static int InvalidRuneCardCount()
        {
            return CollectionManager.Get().GetEditedDeck()?.GetTotalInvalidRuneCardCount() ?? 0;
        }

        private void CycleRuneSlot(RuneIndicatorVisual visual, int slot)
        {
            if (!visual.AccessibleCycleRune(slot))
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNES_LOCKED", "Runes can't be changed right now"));
                return;
            }
            var text = DescribeRuneSlot(visual, slot);
            int invalid = InvalidRuneCardCount();
            if (invalid > 0)
            {
                text += ". " + Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNE_MISFITS", "{0} |4(card doesn't,cards don't) fit the runes", invalid);
            }
            AccessibilityMgr.Output(this, text);
        }

        private void RemoveCardsNotFittingRunes()
        {
            var deck = CollectionManager.Get().GetEditedDeck();
            if (deck == null)
            {
                return;
            }
            var toRemove = new List<string>();
            foreach (var slot in deck.GetSlots())
            {
                var entityDef = slot.GetEntityDef();
                if (entityDef != null && !deck.CanAddRunes(entityDef.GetRuneCost(), deck.Runes.CombinedValue) && !toRemove.Contains(slot.CardID))
                {
                    toRemove.Add(slot.CardID);
                }
            }
            if (toRemove.Count == 0)
            {
                AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNES_ALL_FIT", "Every card fits the runes"));
                return;
            }
            int removed = 0;
            foreach (var cardId in toRemove)
            {
                if (CollectionDeckTray.Get().RemoveAllCopiesOfCard(cardId))
                {
                    removed++;
                }
            }
            AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_RUNE_MISFITS_REMOVED", "Removed {0} |4(card that didn't,cards that didn't) fit the runes", removed));
        }

        private void SetupEditDeckFormatSwitcherButtons()
        {
            var deckOptionsMenu = CollectionDeckTray.Get().GetDecksContent().Field<DeckOptionsMenu>("m_deckOptionsMenu");
            foreach (var format in (System.Collections.Generic.IEnumerable<PegasusShared.FormatType>)MenuGameExtensions.Call(deckOptionsMenu, "GetFormatTypesToConvert", CollectionManager.Get().GetEditedDeck().FormatType))
            {
                if (CollectionGameExtensions.s_FORMAT_TO_SWITCH_STRING.TryGetValue(format, out var switchString))
                {
                    m_editDeckMenu.AddOption(GameStrings.Get(switchString), () => deckOptionsMenu.StartCoroutine((System.Collections.IEnumerator)MenuGameExtensions.Call(deckOptionsMenu, "SwitchFormat", format)));
                }
            }
        }

        internal void OnDeckFormatChanged(CollectionDeck deck)
        {
            if (CollectionManager.Get() .GetEditedDeck() != deck)
            {
                return;
            }

            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_FORMAT_CHANGED));
            SetupEditDeckMenu();
        }

        private void SetupSavedZilliaxVersions()
        {
            GetTraditionalPageManager().m_ZilliaxBlueprintsTab.TriggerRelease();
            EditDeckAddCards();
        }

        private void OnCardCountUpdated(int cardCount, int maxCount, bool isSideboard)
        {
            if (m_isTransitioning)
            {
                return;
            }
            if ((m_curState == State.EDIT_DECK_SEE_DECK || m_curState == State.EDIT_DECK_SEE_COLLECTION) && (!CollectionDeckTray.Get().IsSideboardOpen || isSideboard))
            {
                int deckSize = GetDeckSize();

                if (CollectionDeckTray.Get().IsZilliaxSideboardOpen())
                {
                    // This is needed because we only want to count functional modules for Zilliax.
                    var sideboardDeck = CollectionManager.Get().GetEditedDeck().GetCurrentSideboardDeck() as ZilliaxSideboardDeck;
                    cardCount = sideboardDeck.GetFunctionalModules().Count;
                }

                AccessibilityMgr.Output(this, LocalizationUtils.Format(!isSideboard ? LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_CARDS_IN_DECK : LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_CARDS_IN_SIDEBOARD, cardCount, deckSize) + (!isSideboard ? UnusableCardsNote(cardCount) : ""));

                // Fire deck change hooks (currently just Vyranoth)
                if (!isSideboard)
                {
                    var deck = CollectionManager.Get().GetEditedDeck();
                    if (deck == null)
                    {
                        return;
                    }
                    foreach (var hook in s_deckChangeHooks)
                    {
                        if (hook.ShouldRun(deck))
                        {
                            hook.Run(deck);
                        }
                    }
                }

                // Update deck cards if needed
                if (m_curState == State.EDIT_DECK_SEE_DECK)
                {
                    UpdateEditingDeckCardsAfterCardRemoved();
                }
            }
        }

        private void OnDeckCardCountUpdated(int cardCount, int maxCount)
        {
            OnCardCountUpdated(cardCount, maxCount, false);
        }

        private void OnSideboardCardCountUpdated(int cardCount, int maxCount)
        {
            OnCardCountUpdated(cardCount, maxCount, true);
        }

        private int GetDeckSize()
        {
            var collectionDeckTray = CollectionDeckTray.Get();
            if (collectionDeckTray.IsSideboardOpen)
            {
                if (collectionDeckTray.IsZilliaxSideboardOpen())
                {
                    // Technically 3 cards, however we don't support changing the cosmetic module
                    return 2;
                }
                return (collectionDeckTray.GetCurrentDeckContext() as SideboardDeck).DataModel.MaxCards;
            }
            return CollectionManager.Get().GetDeckSize();
        }

        private void UpdateEditingDeckCardsAfterCardRemoved()
        {
            var numCardsBeforeRemovingCard = m_editingDeckCards.Count;
            var editingDeckCards = BuildAccessibleEditingDeckCards();
            var numCardsAfterRemovingCard = editingDeckCards.Count;

            AccessibilityUtils.LogDebug($"CM card removed numCardsBeforeRemovingCard={numCardsBeforeRemovingCard} numCardsAfterRemovingCard={numCardsAfterRemovingCard}");


            if (editingDeckCards.Count == 0)
            {
                SetupEditDeckMenu();
            }
            else if (numCardsBeforeRemovingCard != numCardsAfterRemovingCard)
            {
                m_editingDeckCards.UpdateItems(editingDeckCards);
                m_editingDeckCards.StartReading();
            }
            else
            {
                m_editingDeckCards.GetItemBeingRead().Reset();
                m_editingDeckCards.StartReading();
            }
        }

        private void EditDeckRenameDeck()
        {
            var collectionDeckTray = CollectionDeckTray.Get();
            var decksContent = collectionDeckTray.GetDecksContent();

            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_RENAME_DECK_PROMPT));

            decksContent.Field<TraySection>("m_editingTraySection").m_deckBox.SetDeckName("");
            decksContent.RenameCurrentlyEditingDeck();
            AccessibilityMgr.AllowTextInput();

            m_curState = State.EDIT_DECK_RENAME_DECK;
        }

        private void EditDeckCopyDeck()
        {
            CollectionInputMgr.Get().CopyEditedDeck();
        }

        private AccessibleListOfItems<AccessibleEditingDeckCard> m_editingDeckCards;

        private void EditDeckSeeDeck(bool isReread = false)
        {
            var editingDeckCards = BuildAccessibleEditingDeckCards();
            var cachedCardIdx = m_editingDeckCards?.GetItemBeingReadIndex();

            if (editingDeckCards.Count == 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(!CollectionDeckTray.Get().IsSideboardOpen ? LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_SEE_DECK_OPTION_EMPTY_DECK : LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_MENU_SEE_DECK_OPTION_EMPTY_SIDEBOARD));
            }
            else
            {
                AccessibleInputMgr.HideMouse();

                if (!isReread)
                {
                    int cardCount = CountCards(editingDeckCards);
                    int deckSize = GetDeckSize();
                    AccessibilityMgr.Output(this, LocalizationUtils.Format(!CollectionDeckTray.Get().IsSideboardOpen ? LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_CARDS_IN_DECK : LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_CARDS_IN_SIDEBOARD, cardCount, deckSize) + (!CollectionDeckTray.Get().IsSideboardOpen ? UnusableCardsNote(cardCount) : ""));
                }

                m_editingDeckCards = new AccessibleListOfItems<AccessibleEditingDeckCard>(this, BuildAccessibleEditingDeckCards());
                if (isReread)
                {
                    m_editingDeckCards.StartReadingFromIndex(cachedCardIdx ?? 0);
                }
                else
                {
                    m_editingDeckCards.StartReading();
                }
                m_curState = State.EDIT_DECK_SEE_DECK;
            }
        }

        // The game's count includes cards you don't own, cards not allowed in the deck's format and cards that need
        // runes the deck doesn't have (a sighted player sees them marked); say how many of those there are
        private static string UnusableCardsNote(int cardCount)
        {
            var deck = CollectionManager.Get()?.GetEditedDeck();
            if (deck == null)
            {
                return "";
            }
            int unusable = Math.Max(cardCount - deck.GetTotalValidCardCount(), deck.GetTotalInvalidRuneCardCount());
            if (unusable <= 0)
            {
                return "";
            }
            return ", " + Text.Get("ACCESSIBILITY_REWRITE_COLLECTION_UNUSABLE_CARDS", "{0} of them can't be used (missing, not allowed, or not fitting the runes)", unusable);
        }

        private int CountCards(List<AccessibleEditingDeckCard> editingDeckCards)
        {
            int ret = 0;

            foreach (var card in editingDeckCards)
            {
                ret += card.GetCardTile().GetSlot()?.Count ?? 0;
            }

            return ret;
        }

        private List<AccessibleEditingDeckCard> BuildAccessibleEditingDeckCards()
        {
            var editingDeckCards = new List<AccessibleEditingDeckCard>();

            foreach (var cardTile in GetCardTilesInUse())
            {
                editingDeckCards.Add(new AccessibleEditingDeckCard(this, cardTile));
            }

            return editingDeckCards;
        }

        private List<DeckTrayDeckTileVisual> GetCardTilesInUse()
        {
            var ret = new List<DeckTrayDeckTileVisual>();

            CollectionDeckTray collectionDeckTray = CollectionDeckTray.Get();
            var cardTiles = collectionDeckTray.GetCurrentCardListContext().GetCardTiles();

            foreach (var cardTile in cardTiles)
            {
                if (cardTile.IsInUse())
                {
                    ret.Add(cardTile);
                }
            }

            return ret;
        }



        private void EditDeckAddCards()
        {
            if (ShouldAnnounceClass())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_COLLECTION_PAGE_NUM, m_curPageNum));
                AccessibilityMgr.Output(this, GameStrings.GetClassName(m_curClassContext ?? TAG_CLASS.NEUTRAL));
            }
            m_curPageCollectibles.StartReading();
            m_curState = State.EDIT_DECK_SEE_COLLECTION;
        }

        private void EditDeckDone()
        {
            CollectionDeckTray.Get().m_doneButton.TriggerRelease();
        }

        private void EditDeck(CollectionDeckBoxVisual deckBox)
        {
            PrepareToEditDeck();
            AccessibleInputMgr.Click(deckBox.transform);
        }

        internal void PrepareToEditDeck()
        {
            m_willEditDeck = true;
        }

        internal void OnStartEditingDeck(bool isNew = false)
        {
            m_willEditDeck = false;
            if (isNew)
            {
                return; // Handled elsewhere.
            }
            if (m_curMode == Mode.EMBEDDED)
            {
                AccessibilityMgr.ShowUI(this);
            }
            SetupEditDeckMenu();
        }

        internal void OnDoneEditingDeck()
        {
            if (m_curState != State.EDIT_DECK_MENU && m_curState != State.EDIT_DECK_SEE_COLLECTION && m_curState != State.EDIT_DECK_SEE_DECK)
            {
                return;
            }
            m_willEditDeck = false;
            if (m_curMode == Mode.EMBEDDED)
            {
                AccessibilityMgr.HideUI(this);
            }
            else
            {
                ReadMainMenu();
            }
        }

        private void OnNewDeck()
        {
            GetNewDeckButton().TriggerRelease();
        }

        private bool CanCreateDecks()
        {
            var newDeckButton = GetNewDeckButton();

            return newDeckButton != null && newDeckButton.IsEnabled() && newDeckButton.IsUsable();
        }

        private bool CanDeleteDecks()
        {
            return HasDecks(); // TODO
        }

        private CollectionDeckTrayButton GetNewDeckButton()
        {
            return CollectionDeckTray.Get()?.GetDecksContent()?.m_newDeckButton;
        }

        private bool HasDecks()
        {
            return GetVisibleTraySections().Count > 0;
        }

        internal void OnEditDeckScreen()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            // Just wait if we're creating from clipboard as it'll switch back once the cards fill
            if (m_curState != State.CREATE_DECK_FROM_CLIPBOARD)
            {
                if (m_curMode == Mode.TRADITIONAL)
                {
                    AccessibilityMgr.SetScreen(this);
                }
                else if (m_curMode == Mode.EMBEDDED)
                {
                    AccessibilityMgr.ShowUI(this);
                }

                SetupEditDeckMenu();
            }
        }

        private void OpenSideboard()
        {
            var curCard = m_editingDeckCards?.GetItemBeingRead()?.GetCardTile();
            if (curCard?.GetActor().GetEntityDef().HasSideboard ?? false)
            {
                m_isTransitioning = true;
                MenuGameExtensions.Call(CollectionDeckTray.Get(), "OnDeckTileSideboardButtonPressed", curCard.GetActor());
            }
        }

        private void CloseSideboard()
        {
            var DeckTray = CollectionDeckTray.Get();
            if (DeckTray.IsSideboardOpen)
            {
                m_isTransitioning = true;
                DeckTray.OnSideboardDoneButtonPressed();
            }
        }

        internal void OnSideboardOpenedOrClosed(bool isOpen)
        {
            SetupEditDeckMenu();
            m_isTransitioning = false;
        }


        private void SetupCraftingMenu(bool forceHideMassDisenchantButton = false)
        {
            AccessibleInputMgr.HideMouse();

            var collectionDeckTray = CollectionDeckTray.Get();

            m_craftingMenu = new AccessibleMenu(this, "", ClickCraftingButton);

            if (!forceHideMassDisenchantButton)
            {
                var massDisenchantButton = CraftingTray.Get().m_massDisenchantButton;

                if (CanMassDisenchant(massDisenchantButton))
                {
                    m_craftingMenu.AddOption(GameStrings.Get("GLUE_COLLECTION_CRAFTING_DISENCHANT_BUTTON_TEXT"), massDisenchantButton.TriggerRelease);
                }
            }
            m_craftingMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARDS), CraftingBrowseCards);
            m_craftingMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_DUST), ReadArcaneDust);

            AddChangeSetButton(m_craftingMenu);

            m_craftingMenu.AddOption(GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS"), SetupCraftingFilters);

            ReadCraftingMenu();
        }

        private void ReadCraftingMenu()
        {
            m_craftingMenu.StartReading();
            m_curState = State.CRAFTING_MENU;
        }

        private void SetupCraftingFilters()
        {
            var craftingTray = CraftingTray.Get();
            m_normalOwnedCheckbox = new AccessibleCheckBox(this, $"{GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_NORMAL")} {GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_OWNED")}", craftingTray.m_normalOwnedCheckbox);
            m_normalMissingCheckbox = new AccessibleCheckBox(this, $"{GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_NORMAL")} {GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_MISSING")}", craftingTray.m_normalMissingCheckbox);
            m_premiumOwnedCheckbox = new AccessibleCheckBox(this, $"{GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_PREMIUM")} {GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_OWNED")}", craftingTray.m_premiumOwnedCheckbox);
            m_premiumMissingCheckbox = new AccessibleCheckBox(this, $"{GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_PREMIUM")} {GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_MISSING")}", craftingTray.m_premiumMissingCheckbox);
            m_includeUncraftableCheckbox = new AccessibleCheckBox(this, GameStrings.Get("GLUE_COLLECTION_CRAFTING_FILTERS_UNCRAFTABLE"), craftingTray.m_includeUncraftableCheckbox);

            m_craftingFiltersMenu = new AccessibleMenu(this, "", ReadCraftingMenu);
            m_craftingFiltersMenu.AddOption(m_normalOwnedCheckbox.GetText, m_normalOwnedCheckbox.Toggle);
            m_craftingFiltersMenu.AddOption(m_normalMissingCheckbox.GetText, m_normalMissingCheckbox.Toggle);
            m_craftingFiltersMenu.AddOption(m_premiumOwnedCheckbox.GetText, m_premiumOwnedCheckbox.Toggle);
            m_craftingFiltersMenu.AddOption(m_premiumMissingCheckbox.GetText, m_premiumMissingCheckbox.Toggle);
            m_craftingFiltersMenu.AddOption(m_includeUncraftableCheckbox.GetText, m_includeUncraftableCheckbox.Toggle);

            m_curState = State.CRAFTING_FILTERS;
            m_craftingFiltersMenu.StartReading();
        }

        private void CraftingBrowseCards()
        {
            FlipToFirstClassTab();
            OutputFilter();
            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_COLLECTION_PAGE_NUM, m_curPageNum));
            AccessibilityMgr.Output(this, GameStrings.GetClassName(m_curClassContext ?? TAG_CLASS.NEUTRAL));
            m_curPageCollectibles.StartReading();
            m_curState = State.CRAFTING_SEE_COLLECTION;
        }

        private void AddChangeSetButton(AccessibleMenu menu)
        {
            if (((CollectionManagerDisplay)CollectionManager.Get().GetCollectibleDisplay()).ShouldSeeFilterButton())
            {
                menu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_CHANGE_SET), () =>
                {
                    BackToCardsView();
                    GetCollectibleDisplay().Field<SetFilterTray>("m_setFilterTray").m_toggleButton.TriggerPress();
                });
            }
        }

        // The game turns its crafting button and set filter off while card backs, coins, hero skins or pets are shown,
        // and the main menu's Crafting and Change set press them, so after browsing those they did nothing and said
        // nothing. Build 54 kept both on in those views (its edits to CollectionManagerDisplay.EnableCraftingByViewMode
        // and EnableSetAndManaFiltersByViewMode). The rewrite goes back to the cards first, as a sighted player does
        // (7 December 2026, from audit/build54-game-logic-edits.md)
        private void BackToCardsView()
        {
            var display = GetCollectibleDisplay();
            if (m_curMode != Mode.TRADITIONAL || display == null)
            {
                return;
            }
            var mode = display.GetViewMode();
            if (mode == CollectionUtils.ViewMode.CARD_BACKS || mode == CollectionUtils.ViewMode.COINS
                || mode == CollectionUtils.ViewMode.HERO_SKINS || mode == CollectionUtils.ViewMode.PETS)
            {
                display.SetViewMode(CollectionUtils.ViewMode.CARDS);
            }
        }

        private void OutputFilter()
        {
            var filterTray = GetCollectibleDisplay().Field<SetFilterTray>("m_setFilterTray");

            //if (filterTray?.HasActiveFilter() ?? false)
            if (filterTray?.Field<SetFilterItem>("m_selected") != null)
            {
                AccessibilityMgr.Output(this, filterTray.Field<SetFilterItem>("m_selected").Text);
            }
        }

        private void ReadArcaneDust()
        {
            var arcaneDust = NetCache.Get().GetArcaneDustBalance();
            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_ARCANE_DUST, arcaneDust));
        }

        private void ClickCraftingButton()
        {
            var tray = CraftingTray.Get();
            bool trayWasShown = tray != null && tray.IsShown();
            BackToCardsView();
            if (!trayWasShown && tray != null && tray.IsShown())
            {
                return; // back on the cards, the game brought back the crafting tray it had hidden for the card backs
            }
            GetCollectibleDisplay().m_craftingModeButton.TriggerRelease();
        }

        internal void OnCraftingTrayOpened()
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            if (m_isExecutingDeeplink)
            {
                return;
                }

            SetupCraftingMenu();
        }

        internal void OnCraftingTrayClosed()
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            RereadMainMenu();
        }

        internal void OnEnterCraftMode(EntityDef cardBeingRead, TAG_PREMIUM cardBeingReadPremium, CardInfoPane cardInfoPane, CraftingUI craftingUI)
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            m_isExecutingDeeplink = false;

            m_cardBeingRead = cardBeingRead;
            m_cardBeingReadPremium = cardBeingReadPremium;
            m_cardInfoPane = cardInfoPane;
            m_craftingUI = craftingUI;
            PushState();

            m_viewCardMenu = new AccessibleMenu(this, "", CancelCraftMode);

            m_viewCardMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_CARD), ReadCard);

            var relatedCardIds = GameUtils.GetRelatedCardIds(m_cardBeingRead, out bool unused);

            if (relatedCardIds.Count > 0)
            {
                m_viewCardMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_RELATED_CARDS), () => ReadRelatedCards(relatedCardIds));
            }

            m_viewCardMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_FLAVOR), ReadCardFlavor);
            m_viewCardMenu.AddOption(GameStrings.Get("GLUE_COLLECTION_CRAFTING_MODE_SHORT"), ViewCardCraftingMenu);

            ReadViewCard();
        }

        private void PushState()
        {
            AccessibilityUtils.LogDebug($"PushState - {m_curState}");
            m_stateBeforeViewCard = m_curState;
        }

        private void PopState()
        {
            AccessibilityUtils.LogDebug($"PopState - cur: {m_curState} ; prev: {m_stateBeforeViewCard}");
            m_curState = m_stateBeforeViewCard;

            if (m_curState == State.LOADING)
            {
                // Came here from deeplink
                CollectionDeckTray.Get().OnBackOutOfCollectionScreen();
                }
        }

        private void CancelCraftMode()
        {
            Navigation.GoBack();
        }

        private void ReadRelatedCards(List<string> cardIds)
        {
            var accessibleRelatedCards = new List<AccessibleMultilineText>();
            foreach (var relatedCardId in cardIds)
            {
                var entityDef = DefLoader.Get().GetEntityDef(relatedCardId);

                var lines = AccessibleCardUtils.GetLinesForNormalEntityDef(entityDef, m_cardBeingReadPremium);
                var card = new AccessibleMultilineText(this, lines);
                accessibleRelatedCards.Add(card);
            }

            m_relatedCards = new AccessibleListOfItems<AccessibleMultilineText>(this, accessibleRelatedCards);
            m_relatedCards.StartReading();
            m_curState = State.VIEW_CARD_VIEW_RELATED_CARDS;
        }

        private void ReadCard()
        {
            // Rewrite fix: the collection can have no entry for this card and premium (9 December 2026: Read card failed
            // with an error and said nothing). Then read it as a card you may not own, else from its card text alone.
            var cardId = m_cardBeingRead.GetCardId();
            var collectibleCard = CardVariants.GetCard(cardId, m_cardBeingReadPremium)
                ?? CardVariants.NewCard(GameUtils.GetCardRecord(cardId), m_cardBeingRead, m_cardBeingReadPremium);
            if (collectibleCard != null)
            {
                m_accessibleCardBeingRead = new AccessibleCollectibleCard(this, collectibleCard);
            }
            else
            {
                AccLog.PrintError($"AccessibleCollectionManager.ReadCard: no collection entry for {cardId} ({m_cardBeingReadPremium})");
                m_accessibleCardBeingRead = new AccessibleMultilineText(this, AccessibleCardUtils.GetLinesForNormalEntityDef(m_cardBeingRead, m_cardBeingReadPremium));
            }

            m_accessibleCardBeingRead.ReadLine();
            m_curState = State.VIEW_CARD_READ_CARD;
        }

        private void HandleViewCardReadCard()
        {
            if (AccessibleKey.BACK.IsPressed())
            {
                ReadViewCard();
            }
            else
            {
                m_accessibleCardBeingRead.HandleAccessibleInput();
            }
        }

        private void HandleViewCardViewRelatedCards()
        {
            if (AccessibleKey.BACK.IsPressed())
            {
                ReadViewCard();
            }
            else
            {
                m_relatedCards.HandleAccessibleInput();
            }
        }

        private void ReadCardFlavor()
        {
            var flavor = m_cardInfoPane.m_flavorText.Text;
            HearthstoneAccess.Beside.Value("collection", "card flavor", flavor, HearthstoneAccess.MenuData.CardFlavor); // roadmap Phase 6, log only
            AccessibilityMgr.Output(this, flavor);
        }

        private void ReadViewCard()
        {
            m_viewCardMenu.StartReading();
            m_curState = State.VIEW_CARD;
        }

        private void ViewCardCraftingMenu()
        {
            if (m_craftingUI.m_soulboundNotification.activeSelf)
            {
                AccessibilityMgr.Output(this, m_craftingUI.m_soulboundTitle.Text);
                AccessibilityMgr.Output(this, m_craftingUI.m_soulboundDesc.Text);
                return;
            }

            m_viewCardCraftingMenu = new AccessibleMenu(this, "", ReadViewCard);

            var disenchantText = LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_DISENCHANT_CARD_FOR_N_DUST, m_craftingUI.DisenchantDustGain());
            if (m_craftingUI.NumOwnedIncludePending() > 0)
            {
                m_viewCardCraftingMenu.AddOption(disenchantText, ClickDisenchantCard);
            }

            var craftText = LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_FOR_N_DUST, m_craftingUI.CraftCost());
            m_viewCardCraftingMenu.AddOption(craftText, ClickCraftCard);

            m_viewCardCraftingMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_DUST), ReadArcaneDust);

            m_viewCardCraftingMenu.StartReading();
            m_curState = State.VIEW_CARD_CRAFTING;
        }

        private void ClickCraftCard()
        {
            if (ReachedCardLimit())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_ERROR_CARD_LIMIT_REACHED));
            }
            else if (m_craftingUI?.CraftCost() > NetCache.Get().GetArcaneDustBalance())
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_ERROR_NOT_ENOUGH_DUST));
            }
            //Looks like this is no longer trustworthy in 25.4, so moved it to the bottom.
            else if (m_craftingUI?.m_buttonCreate?.IsButtonEnabled() ?? false)
            {
                m_craftingUI.m_buttonCreate.TriggerRelease();
            }
            else
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GLOBAL_CANNOT_DO_THAT));
            }
        }

        private void ClickDisenchantCard()
        {
            if (m_craftingUI?.m_buttonDisenchant?.IsButtonEnabled() ?? false)
            {
                m_craftingUI.m_buttonDisenchant.TriggerRelease();
            }
            else
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.GLOBAL_CANNOT_DO_THAT));
            }
        }

        internal void OnCancelCraftMode(CardInfoPane cardInfoPane, CraftingUI craftingUI)
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            m_cardInfoPane = null;
            m_craftingUI = null;

            CraftingRereadIfPossible();
        }

        internal void OnCreateAnimStarted()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            m_curState = State.LOADING;
        }

        internal void OnCreateAnimDone()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            CommitCrafting();
        }

        internal void OnDisenchantAnimStarted()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            m_curState = State.LOADING;
        }

        internal void OnDisenchantAnimDone()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            CommitCrafting();
        }

        private void CommitCrafting()
        {
            WaitingForServerResponse();
            CancelCraftMode();
        }

        internal void OnMassDisenchantAnimStarted()
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            AccessibilityUtils.LogDebug($"OnMassDisenchantAnimStarted() m_curState={m_curState}");
            m_curState = State.LOADING;
        }

        internal void OnMassDisenchantAnimDone()
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            AccessibilityUtils.LogDebug($"OnMassDisenchantAnimDone() m_curState={m_curState}");
            CloseMassDisenchant();

            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_DISENCHANT_DONE));

            SetupCraftingMenu(true);
        }

        // Rewrite fix: after disenchanting, the game turns the tray's mass disenchant button off (nothing left to
        // disenchant), so build 54's TriggerRelease did nothing and the screen stayed open with the mod silent. When the
        // button is off, leave the mass disenchant view the way the button would (back to the view before it).
        private static void CloseMassDisenchant()
        {
            var tray = CraftingTray.Get();
            var display = CollectionManager.Get()?.GetCollectibleDisplay();
            if (tray != null && tray.m_massDisenchantButton != null && tray.m_massDisenchantButton.IsEnabled())
            {
                tray.m_massDisenchantButton.TriggerRelease();
            }
            else if (display != null && display.GetViewMode() == CollectionUtils.ViewMode.MASS_DISENCHANT)
            {
                var previous = tray != null ? tray.Field<CollectionUtils.ViewMode>("m_previousViewMode") : CollectionUtils.ViewMode.CARDS;
                display.SetViewMode(previous == CollectionUtils.ViewMode.MASS_DISENCHANT ? CollectionUtils.ViewMode.CARDS : previous);
            }
            AccessibleMassDisenchant.Get().HideThis();
        }

        internal void OnCardCreated()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_CRAFT_CARD_DONE));

            if (m_stateBeforeViewCard == State.EDIT_DECK_SEE_DECK)
            {
                OnServerResponse();
            }

            // The reread is handled by the normal flow as the server response triggers it
            PopState();
        }

        internal void OnCardDisenchanted()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            AccessibilityUtils.LogDebug($"OnCardDisenchanted");
            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_DISENCHANT_DONE));

            if (m_stateBeforeViewCard == State.EDIT_DECK_SEE_DECK)
            {
                OnServerResponse();
            }

            // The reread is handled by the normal flow as the server response triggers it
            PopState();
        }

        private void CraftingRereadIfPossible()
        {
            AccessibilityUtils.LogDebug($"CraftingRereadIfPossible: IsWaitingForServerResponse: {IsWaitingForServerResponse()} ; m_curState: {m_curState} ; m_stateBeforeViewCard: {m_stateBeforeViewCard}");
            if (IsWaitingForServerResponse())
            {
                return;
            }

            if (m_stateBeforeViewCard == State.BROWSING_CARDS)
            {
                m_curPageCollectibles.StartReading();
                m_curState = State.BROWSING_CARDS;
            }
            else if (m_stateBeforeViewCard == State.CRAFTING_SEE_COLLECTION)
            {
                m_curPageCollectibles.StartReading();
                m_curState = State.CRAFTING_SEE_COLLECTION;
            }
            else if (m_stateBeforeViewCard == State.EDIT_DECK_SEE_DECK)
            {
                EditDeckSeeDeck(isReread: true);
            }
            else if (m_stateBeforeViewCard == State.LOADING)
            {
                // Came here from deeplink
                CollectionDeckTray.Get().OnBackOutOfCollectionScreen();
            }
            else
            {
                AccessibilityUtils.LogFatalError($"CraftingRereadIfPossible - reached unexpected state: {m_stateBeforeViewCard}");
            }
        }

        #endregion

        public void OnGainedFocus()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.BACON)
            {
                return;
            }

            if (m_curState == State.MAIN_MENU)
            {
                if (s_justOutOfSetFilterTray)
                {
                    s_justOutOfSetFilterTray = false;
                    RereadMainMenu();
                }
                else
                {
                    ReadMainMenu();
                }
            }
            else if (m_curState == State.BROWSING_DECKS_FOR_DELETING)
            {
                if (!CollectionManager.Get().IsDeleteDeckPending())
                {
                    m_deleteDecksMenu?.StartReading();
                }
            }
            else if (m_curState == State.CRAFTING_MENU)
            {
                m_craftingMenu?.StartReading();
            }
            else if (m_curState == State.CRAFTING_FILTERS)
            {
                m_craftingFiltersMenu?.StartReading();
                }
            else if (m_curState == State.BROWSING_CARDS || m_curState == State.CRAFTING_SEE_COLLECTION || m_curState == State.BROWSING_HERO_SKINS || m_curState == State.BROWSING_COINS || m_curState == State.BATTLEGROUNDS_BROWSING_FINISHERS || m_curState == State.BATTLEGROUNDS_BROWSING_GUIDE_SKINS || m_curState == State.BATTLEGROUNDS_BROWSING_HERO_SKINS)
            {
                RereadIfPossible(m_curPageCollectibles);
            }
            else if (m_curState == State.BROWSING_CARD_BACKS)
            {
                RereadIfPossible(m_curPageCardBacks);
            }
            else if (m_justCanceledDisenchantPopup)
            {
                m_justCanceledDisenchantPopup = false;
                m_viewCardCraftingMenu.StartReading();
            }
        }

        private void RereadIfPossible<T>(AccessibleListOfItems<T> items) where T : AccessibleItem
        {
            if (!IsWaitingForServerResponse())
            {
                items.StartReading();
            }
        }

        private void RereadAfterServerResponse<T>(AccessibleListOfItems<T> items) where T : AccessibleItem
        {
            OnServerResponse();
            RereadIfPossible(items);
        }

        #region Help

        public string GetHelp()
        {
            switch (m_curState)
            {
                case State.MAIN_MENU:
                    return m_mainMenu?.GetHelp();
                case State.BROWSE_COLLECTION_MENU:
                    return m_browseCollectionMenu?.GetHelp();
                case State.BROWSING_CARDS:
                    return GetHelpForBrowsingCollection();
                case State.BROWSING_COINS:
                    return GetHelpForBrowsingCoins();
                case State.BROWSING_CARD_BACKS:
                    return GetHelpForBrowsingCardBacks();
                case State.BROWSING_HERO_SKINS:
                    return GetHelpForBrowsingHeroSkins();
                case State.BROWSING_HERO_SKIN_CLASSES:
                    return GetHelpForBrowsingHeroSkins();
                case State.MANAGE_DECKS_MENU:
                    return m_manageDecksMenu?.GetHelp();
                case State.BROWSING_DECKS_FOR_EDITING:
                    return m_editDecksMenu?.GetHelp();
                case State.BROWSING_DECKS_FOR_DELETING:
                    return m_deleteDecksMenu?.GetHelp();
                case State.EDIT_DECK_MENU:
                    return m_editDeckMenu?.GetHelp();
                case State.EDIT_DECK_SEE_COLLECTION:
                    return GetHelpForEditDeckSeeCollection();
                case State.EDIT_DECK_SEE_DECK:
                    return GetHelpForEditDeckSeeDeck();
                case State.EDIT_DECK_RENAME_DECK:
                    return GetHelpForEditDeckRenameDeck();
                case State.CRAFTING_MENU:
                    return m_craftingMenu?.GetHelp();
                case State.CRAFTING_FILTERS:
                    return m_craftingFiltersMenu?.GetHelp();
                case State.CRAFTING_SEE_COLLECTION:
                    return GetHelpForCraftingSeeCollection();
                case State.VIEW_CARD:
                    return m_viewCardMenu?.GetHelp();
                case State.VIEW_CARD_READ_CARD:
                    return AccessibleSpeech.PRESS_BACK_TO_GO_BACK;
                    case State.VIEW_CARD_VIEW_RELATED_CARDS:
                    return m_relatedCards?.GetHelp(true);
                case State.VIEW_CARD_CRAFTING:
                    return m_viewCardCraftingMenu?.GetHelp();
                case State.BATTLEGROUNDS_MAIN_MENU:
                    return m_BattlegroundsMainMenu?.GetHelp();
                case State.BATTLEGROUNDS_BROWSING_FINISHERS:
                case State.BATTLEGROUNDS_BROWSING_GUIDE_SKINS:
                    return m_curPageCollectibles?.GetHelp(true);
                case State.BATTLEGROUNDS_BROWSING_HERO_SKINS:
                    return GetHelpForBrowsingBattlegroundsHeroSkins();
            }

            return "";
        }

        internal void OnFinishingDeckAutoFill()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            m_curState = State.LOADING;
        }

        private string GetHelpForBrowsingCollection()
        {
            return AccessibleSpeechUtils.CombineLines(GetHelpLinesForBrowsingCollection());
        }

        private List<string> GetHelpLinesForBrowsingCollection()
        {
            var ret = new List<string>();

            ret.Add(LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_READ_COLLECTION_HELP, AccessibleKey.READ_NEXT_VALID_ITEM));
            ret.Add(LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_READ_COLLECTION_FILTERS_HELP, AccessibleKey.GLOBAL_FIND));

            return ret;
        }

        private string GetHelpForBrowsingCoins()
        {
            return LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_READ_COINS_HELP, AccessibleKey.CONFIRM);
        }

        private string GetHelpForBrowsingCardBacks()
        {
            return LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_READ_CARD_BACKS_HELP, AccessibleKey.CONFIRM);
        }

        private string GetHelpForBrowsingHeroSkins()
        {
            return LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_READ_HERO_SKINS_HELP, AccessibleKey.CONFIRM);
        }

                private string GetHelpForBrowsingBattlegroundsHeroSkins()
        {
            // Rewrite fix: the message also names the key that switches between owned and all skins ({1}, Tab), and
            // without it the help failed to format and nothing was said (build 54 too)
            return LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_READ_BATTLEGROUNDS_HERO_SKINS_HELP, AccessibleKey.CONFIRM, AccessibleKey.READ_NEXT_VALID_ITEM);
        }

        internal void OnDeleteDeckCanceled()
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            m_deleteDecksMenu?.StartReading();
        }

        private string GetHelpForEditDeckSeeDeck()
        {
            var ret = new List<string>();

            ret.Add(LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_READING_DECK_HELP));
            ret.Add(LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_REMOVE_CARD_HELP, AccessibleKey.CONFIRM));
            ret.Add(LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_CRAFT_CARD_HELP, AccessibleKey.EDIT_DECK_ENTER_CRAFTING_MODE));

            return AccessibleSpeechUtils.CombineLines(ret);
        }

        private string GetHelpForEditDeckSeeCollection()
        {
            var ret = GetHelpLinesForBrowsingCollection();

            ret.Add(LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_ADD_CARD_HELP, AccessibleKey.CONFIRM));

            return AccessibleSpeechUtils.CombineLines(ret);
        }

        private string GetHelpForEditDeckRenameDeck()
        {
            return LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_EDIT_DECK_RENAME_DECK_PROMPT);
        }

        private string GetHelpForCraftingSeeCollection()
        {
            var ret = GetHelpLinesForBrowsingCollection();

            return AccessibleSpeechUtils.CombineLines(ret);
        }

        #endregion

        internal void OnCreateDeckFromClipboard()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            m_curState = State.CREATE_DECK_FROM_CLIPBOARD;
        }

        internal void OnFinishAutoAddCardsWithTiming()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            if (m_curState == State.CREATE_DECK_FROM_CLIPBOARD)
            {
                if (m_curMode == Mode.TRADITIONAL)
                {
                    AccessibilityMgr.SetScreen(this);
                }
                else if (m_curMode == Mode.EMBEDDED && SceneMgr.Get().IsInTavernBrawlMode())
                {
                    AccessibilityMgr.ShowUI(this);
                    // Build 54 set Tavern Brawl's own screen under this one (the brawl-deck-created hook in ClassicBrawl
                    // does too, for a deck that's created before this runs)
                    var brawl = TavernBrawlDisplay.Get();
                    if (brawl != null)
                    {
                        AccessibilityMgr.SetScreen(AccessibleTavernBrawlDisplay.Get().Attach(brawl));
                    }
                }

                SetupEditDeckMenu();
            }
        }

        internal bool IsCreatingDeckFromClipboard()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.EMBEDDED)
            {
                return false;
            }

            return m_curState == State.CREATE_DECK_FROM_CLIPBOARD;
        }

        #region Favorites

        internal void OnFavoriteHeroSkinChanged()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.BACON)
            {
                return;
            }

            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_FAVORITE_HERO_SKIN_SET));
            RereadAfterServerResponse(m_curPageCollectibles);
        }

        internal void OnFavoriteBattlegroundsGuideSkinChanged()
        {
            if (m_curMode != Mode.BACON)
            {
                return;
            }

            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_FAVORITE_BATTLEGROUNDS_GUIDE_SKIN_SET));
            RereadAfterServerResponse(m_curPageCollectibles);
        }

        internal void OnFavoriteBattlegroundsFinisherChanged()
        {
            if (m_curMode != Mode.BACON)
            {
                return;
            }

            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_FAVORITE_BATTLEGROUNDS_FINISHER_SET));
            RereadAfterServerResponse(m_curPageCollectibles);
        }

        internal void OnFavoriteCardBackChanged(bool isFavorite)
        {
            if (m_curMode != Mode.TRADITIONAL || !isFavorite) // Signal on favorite=true only
            {
                return;
            }

            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_FAVORITE_CARD_BACK_SET));
            RereadAfterServerResponse(m_curPageCardBacks);
        }

        internal void OnFavoriteCoinChanged()
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_FAVORITE_COIN_SET));
            RereadAfterServerResponse(m_curPageCollectibles);
        }

        #endregion

        internal void WaitingForServerResponse()
        {
            if (m_curMode != Mode.TRADITIONAL && m_curMode != Mode.BACON && m_curMode != Mode.EMBEDDED)
            {
                return;
            }

            AccessibilityUtils.LogDebug("WaitingForServerResponse()");
            m_waitingForServerResponse = true;
        }

        private void OnServerResponse()
        {
            AccessibilityUtils.LogDebug("OnServerResponse()");
            m_waitingForServerResponse = false;
        }

        private bool IsWaitingForServerResponse()
        {
            AccessibilityUtils.LogDebug($"IsWaitingForServerResponse() -> {m_waitingForServerResponse}");
            return m_waitingForServerResponse;
        }

        internal void OnBrowsingHeroSkinClasses()
        {
            if (m_curMode != Mode.TRADITIONAL)
            {
                return;
            }

            var collectionPageDisplay = GetTraditionalPageManager().GetCollectionPageDisplay();
            var heroPickerButtons = collectionPageDisplay.Field<UnityEngine.GameObject>("m_heroPicker")?.GetComponentInChildren<CollectionHeroPickerButtons>();

            var accessibleHeroPickerButtons = new List<AccessibleCollectionHeroPickerButton>();
            foreach (var btn in heroPickerButtons.Field<List<HeroPickerButton>>("m_heroButtons"))
            {
                accessibleHeroPickerButtons.Add(new AccessibleCollectionHeroPickerButton(this, btn));
            }
            m_heroPickerClassButtons = new AccessibleListOfItems<AccessibleCollectionHeroPickerButton>(this, accessibleHeroPickerButtons);
            m_heroPickerClassButtons.StartReading();

            m_curState = State.BROWSING_HERO_SKIN_CLASSES;
        }

        public void HandleAccessibleInput()
        {
            HandleInput();
        }

        public string GetAccessibleHelp()
        {
            return GetHelp();
        }

        // CraftingUI.m_reachedCardLimit (build 54): the shown card is already at its collection limit
        private bool ReachedCardLimit()
        {
            var crafting = CraftingManager.Get();
            var entityDef = crafting?.GetShownActor()?.GetEntityDef();
            // CraftingManager.HasReachedCardLimit (added by build 54): one copy of a legendary, two of anything else
            return entityDef != null && crafting.GetNumOwnedIncludePending() >= (entityDef.IsElite() ? 1 : 2);
        }
    }
}
