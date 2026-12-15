using System;
using System.Collections.Generic;
using System.Reflection;
using HearthstoneAccess.Core;
using HearthstoneAccess.Game;

namespace HearthstoneAccess
{
    // Every game name the mod relies on (ARCHITECTURE.md section 8). F2 speaks the verdict; the full list goes to the
    // log at startup. Features check their own entries before the player starts a flow that needs them.
    internal static class SelfTest
    {
        internal sealed class Check
        {
            public string Feature;
            public string Type;
            public string Member;
            public bool Ok;
        }

        // feature, type, member (method/property/field; any overload counts). A "classic" name must be a field unless it
        // says "method:" or "property:" (a writable one): the old mod's code reads it by reflection as exactly that kind,
        // so a field that became a property in the game is caught here rather than crashing in a match.
        private static readonly string[,] s_names =
        {
            { "match", "GameState", "Get" },
            { "match", "GameState", "GetFriendlySidePlayer" },
            { "match", "GameState", "GetOpposingSidePlayer" },
            { "match", "GameState", "GetOptionsPacket" },
            { "match", "GameState", "GetResponseMode" },
            { "match", "GameState", "GetSelectedNetworkSubOption" },
            { "match", "GameState", "GetSelectedNetworkOption" },
            { "match", "GameState", "GetFriendlyEntityChoices" },
            { "match", "GameState", "IsChosenEntity" },
            { "match", "GameState", "GetChosenEntities" },
            { "match", "GameState", "SetSelectedOptionPosition" },
            { "match", "GameState", "SendChoices" },
            { "match", "GameState", "IsFriendlySidePlayerTurn" },
            { "match", "GameState", "GetTurn" },
            { "match", "GameState", "IsGameOver" },
            { "match", "GameState", "IsMulliganPhase" },
            { "match", "GameState", "GetErrorType" },
            { "match", "GameState", "GetErrorParam" },
            { "match", "GameState", "RegisterOptionsSentListener" },
            { "match", "GameState", "RegisterOptionRejectedListener" },
            { "match", "InputManager", "DoNetworkResponse" },
            { "match", "InputManager", "DoEndTurnButton" },
            { "match", "InputManager", "CancelTargetMode" },
            { "match", "InputManager", "CancelSubOptionMode" },
            { "match", "InputManager", "PermitDecisionMakingInput" },
            { "match", "InputManager", "GetControllersPlayZone" },
            { "match", "ZoneMgr", "PredictZonePosition" },
            { "match", "Player", "GetHandZone" },
            { "match", "Player", "GetBattlefieldZone" },
            { "match", "Player", "GetSecretZone" },
            { "match", "Player", "GetDeckZone" },
            { "match", "Player", "GetNumAvailableResources" },
            { "match", "Entity", "GetCardTextInHand" },
            { "match", "Zone", "GetCards" },
            { "mulligan", "MulliganManager", "ToggleHoldState" },
            { "mulligan", "MulliganManager", "OnMulliganButtonReleased" },
            { "mulligan", "MulliganManager", "GetMulliganButton" },
            { "results", "EndGameScreen", "ContinueEvents" },
            { "results", "EndGameScreen", "IsPlayingBlockingAnim" },
            { "play", "GameMgr", "FindGame" },
            { "play", "GameMgr", "IsFindingGame" },
            { "play", "GameMgr", "CancelFindGame" },
            { "play", "CollectionManager", "GetDecks" },
            { "errors", "PlayErrors", "GetErrorDescription" },
            { "dialogs", "DialogManager", "m_currentDialog" },
            { "dialogs", "DialogManager", "GoBack" },
            { "dialogs", "AlertPopup", "GetInfo" },
            { "dialogs", "AlertPopup", "ButtonPress" },
            { "classic", "InputCollection", "m_Inputs" },
            { "classic", "MulliganManager", "m_startingCards" },
            { "classic", "MulliganManager", "coinObject" },
            { "classic", "MulliganManager", "m_waitingForUserInput" },
            { "classic", "MulliganManager", "mulliganButton" },
            { "classic", "ChoiceCardMgr", "m_choiceBanner" },
            { "classic", "ChoiceCardMgr", "m_subOptionState" },
            { "classic", "ChoiceCardMgr", "m_friendlyChoicesShown" },
            { "classic", "ChoiceCardMgr", "m_confirmChoiceButton" },
            { "classic", "TurnStartManager", "m_twoScoopsDisplayed" },
            { "classic", "TurnStartManager", "m_turnStartInstance" },
            { "classic", "EmoteHandler", "m_availableEmotes" },
            { "classic", "EndGameScreen", "m_hitbox" },
            { "classic", "PowerProcessor", "method:ShouldShowPlayedBigCard" },
            { "classic", "PowerProcessor", "method:ShouldShowTriggeredBigCard" },
            { "classic", "RerollUIManager", "s_instance" },
            { "classic", "RerollUIManager", "m_rerollButton" },
            { "classic", "Entity", "m_staticEntityDef" },
            { "classic", "Entity", "m_dynamicEntityDef" },
            { "classic", "Entity", "m_duplicateForHistory" },
            { "classic", "Entity", "m_card" },
            { "classic", "EntityBase", "property:m_cardId" },
            { "classic", "Entity", "m_subCardIDs" },
            { "classic", "Entity", "m_loadState" },
            { "classic", "Entity", "m_displayedCreatorName" },
            { "classic", "Entity", "m_enchantmentCreatorCardIDForPortrait" },
            { "classic", "EnemyEmoteHandler", "m_squelched" },
            { "classic", "CosmeticCoinManager", "m_coinCards" },
            { "classic", "TooltipPanelManager", "m_tooltipPanels" },
            { "classic", "TutorialKeywordManager", "m_keywordPanels" },
            { "classic", "BigCard", "m_enchantmentBanner" },
            { "classic", "HistoryCard", "m_historyInfoType" },
            { "classic", "RewindUIManager", "m_rewindButton" },
            { "classic", "RewindUIManager", "m_keepButton" },
            { "classic", "QuestlineController", "m_QuestlineProgressUI" },
            { "classic", "TB_BaconShop", "m_gamePhase" },
            { "classic", "BoosterDbfRecord", "m_noteDesc" },
            { "classic", "CorpseCounter", "method:IsDeathKnightEntity" },
            { "menus", "Hearthstone.UI.WidgetInstance", "m_prefabInstance" },
            { "menus", "CollectionDeckBoxVisual", "m_isShowingInvalidCardCount" },
            { "menus", "CollectionDeckBoxVisual", "m_fullDef" },
            { "menus", "GameModeDisplay", "m_playButton" },
            { "menus", "GameModeDisplay", "m_backButton" },
            { "menus", "GameModeDisplay", "m_selectedGameModeButtonDataModel" },
            { "menus", "GameModeDisplay", "m_gameModeButtonController" },
            { "menus", "GameModeDisplay", "method:OnGameModeSelected" },
            { "menus", "GameModeDisplay", "method:CanEnterMode" },
            { "menus", "GameModeDisplay", "method:GetModuleTagForGameMode" },
            { "menus", "CustomDeckPage", "m_customDecks" },
            { "menus", "DeckPickerTrayDisplay", "m_DeckShareRequestButton" },
            { "menus", "DeckPickerTrayDisplay", "m_customPages" },
            { "menus", "DeckPickerTrayDisplay", "m_formatConfig" },
            { "menus", "DeckPickerTrayDisplay", "m_switchFormatButton" },
            { "menus", "DeckPickerTrayDisplay", "m_currentPageIndex" },
            { "menus", "DeckPickerTrayDisplay", "m_formatTypePickerWidget" },
            { "menus", "DeckPickerTrayDisplay", "method:GetLastChosenDeckId" },
            { "menus", "DeckPickerTrayDisplay", "method:ShowPage" },
            { "menus", "DeckPickerTrayDisplay", "method:IsChoosingHero" },
            { "menus", "AbsDeckPickerTrayDisplay", "m_playButton" },
            { "menus", "AbsDeckPickerTrayDisplay", "m_backButton" },
            { "menus", "AbsDeckPickerTrayDisplay", "m_collectionButton" },
            { "menus", "AbsDeckPickerTrayDisplay", "m_modeName" },
            { "menus", "AbsDeckPickerTrayDisplay", "m_heroButtons" },
            { "menus", "DialogManager", "m_dialogRequests" },
            { "menus", "BnetBar", "method:HandleEscapeKey" },
            { "menus", "LuckyDrawWidget", "m_isInPullPurchaseFlow" },
            { "menus", "LuckyDrawWidget", "m_currentPopupRoot" },
            { "menus", "LuckyDrawWidget", "m_isInErrorState" },
            { "menus", "LuckyDrawWidget", "method:StartLuckyDrawTransaction" },
            { "menus", "LuckyDrawWidget", "method:SetBoxId" },
            { "menus", "LuckyDrawWidget", "method:Close" },
            { "menus", "AdventureScene", "m_isLoading" },
            { "menus", "PracticePickerTrayDisplay", "m_practiceAIButtons" },
            { "menus", "UniversalInputManager", "method:UpdateTextInput" },
            { "menus", "ButtonListMenu", "m_allButtons" },
            { "menus", "GameMenu", "m_quitButton" },
            { "menus", "GameMenu", "m_optionsButton" },
            { "menus", "OptionsMenu", "m_graphicsRes" },
            { "menus", "OptionsMenu", "m_graphicsQuality" },
            { "menus", "OptionsMenu", "m_graphicsFps" },
            { "menus", "OptionsMenu", "m_screenShakeCheckbox" },
            { "menus", "OptionsMenu", "m_fullScreenCheckbox" },
            { "menus", "OptionsMenu", "m_spectatorOpenJoinCheckbox" },
            { "menus", "OptionsMenu", "m_soundOptionsButton" },
            { "menus", "SoundOptionsMenu", "m_backgroundSound" },
            { "menus", "SoundOptionsMenu", "m_monoSound" },
            { "menus", "SoundOptionsMenu", "m_masterVolume" },
            { "menus", "SoundOptionsMenu", "m_musicVolume" },
            { "menus", "SoundOptionsMenu", "m_dialogVolume" },
            { "menus", "SoundOptionsMenu", "m_soundEffectVolume" },
            { "menus", "SoundOptionsMenu", "m_ambienceVolume" },
            { "menus", "SoundOptionsMenu", "m_backButton" },
            { "menus", "SoundOptionsMenu", "m_resetDefaultsButton" },
            { "menus", "DropdownControl", "m_items" },
            { "menus", "ScrollbarControl", "method:FireUpdateEvent" },
            { "menus", "ScrollbarControl", "method:FireFinishEvent" },
            { "menus", "AlertPopup", "m_alertText" },
            { "menus", "AlertPopup", "m_popupInfo" },
            { "menus", "AlertPopup", "m_okayButton" },
            { "menus", "AlertPopup", "m_confirmButton" },
            { "menus", "AlertPopup", "m_cancelButton" },
            { "menus", "AlertPopup", "m_header" },
            { "menus", "BasicPopup", "m_popupInfo" },
            { "menus", "NotificationManager", "m_quote" },
            { "menus", "Hearthstone.Progression.QuestNotificationPopup", "m_widget" },
            { "menus", "Hearthstone.Progression.QuestProgressToast", "m_toast" },
            { "menus", "Hearthstone.Progression.AchievementToast", "m_text" },
            { "menus", "Hearthstone.InGameMessage.UI.MessageDataModelFactory", "method:CreateDataModel" },
            { "menus", "Hearthstone.Progression.JournalPopup", "m_widget" },
            { "menus", "Hearthstone.Progression.JournalPopup", "m_journalMetaDatamodel" },
            { "menus", "Hearthstone.Progression.JournalPopup", "m_rewardTrackType" },
            { "menus", "Hearthstone.Progression.JournalTrayDisplay", "m_journalMetaDatamodel" },
            { "menus", "Hearthstone.Progression.JournalTrayDisplay", "m_showDelayCoroutine" },
            { "menus", "Hearthstone.Progression.JournalTrayDisplay", "m_simulateFirstTransition" },
            { "menus", "Hearthstone.Progression.QuestTile", "m_isRerollPending" },
            { "menus", "Hearthstone.Progression.QuestTile", "m_isRerollAnimPlaying" },
            { "menus", "Hearthstone.Progression.QuestTile", "m_wasRerollSuccessful" },
            { "menus", "Hearthstone.Progression.AchievementCell", "m_widget" },
            { "menus", "Hearthstone.Progression.QuestTile", "m_widget" },
            { "menus", "DeckTrayDeckTileVisual", "m_deck" },
            { "menus", "Hearthstone.Progression.RewardTrack", "m_rewardTrackLevelState" },
            { "menus", "Hearthstone.Progression.RewardTrack", "method:HasOwnedRewardTrackPaidType" },
            { "menus", "Hearthstone.Progression.TavernGuideTabDisplay", "method:GetCurrentQuestSet" },
            { "collection", "CollectionManagerDisplay", "m_pageManager" },
            { "collection", "CollectibleDisplay", "m_cardActors" },
            { "collection", "CraftingManager", "m_collectionCardActor" },
            { "collection", "CraftingManager", "m_cardInfoPane" },
            { "collection", "CraftingManager", "m_craftingUI" },
            { "collection", "CraftingUI", "m_isAnimating" },
            { "collection", "CollectionDeckTray", "m_isAutoAddingCardsWithTiming" },
            { "collection", "CollectionPageDisplay", "m_noMatchExplanationText" },
            { "collection", "BookTab", "m_selected" },
            { "collection", "CollectionDeckTray", "m_runeIndicatorVisual" },
            { "collection", "CollectionDeckTray", "m_currentSideboardTray" },
            { "collection", "CollectionManager", "m_pendingDeckDeleteList" },
            { "collection", "DeckTrayCardListContent", "m_cardTiles" },
            { "collection", "RuneIndicatorVisual", "m_currentDeck" },
            { "collection", "CraftingUI", "m_craftValue" },
            { "collection", "CraftingUI", "m_disenchantValue" },
            { "collection", "ManaFilterTab", "m_manaID" },
            { "collection", "CollectibleDisplay", "m_setFilterTray" },
            { "collection", "CollectionPageManager", "m_classTabs" },
            { "collection", "CollectionPageManager", "m_currentClassContext" },
            { "collection", "DeckTrayDeckListContent", "m_deckOptionsMenu" },
            { "collection", "DeckTrayDeckListContent", "m_editingTraySection" },
            { "collection", "DeckTrayDeckListContent", "m_traySections" },
            { "collection", "ManaFilterTabManager", "m_tabs" },
            { "collection", "SetFilterTray", "m_selected" },
            { "collection", "VyranothCollectionCardHandler", "VyranothCardId" },
            { "collection", "CollectionPageDisplay", "m_heroPicker" },
            { "collection", "AbsHeroPickerButtons", "m_heroButtons" },
            { "collection", "CollectiblePageManager", "method:GetCurrentCollectiblePage" },
            { "collection", "BaconCollectionPageDisplay", "method:MarkFinisherSeen" },
            { "collection", "BaconCollectionPageDisplay", "method:GetOrCreateFinisherCollectionPageDataModel" },
            { "collection", "BaconCollectionDisplay", "method:ShowFinisherDetailsRendered" },
            { "collection", "BaconCollectionDisplay", "method:ShowFinisherDetailsDisplay" },
            { "collection", "BookPageManager", "method:GetCurrentPage" },
            { "collection", "CollectionDeckTray", "method:OnBackOutOfCollectionScreen" },
            { "collection", "CollectionDeckTray", "method:OnDeckTileSideboardButtonPressed" },
            { "collection", "CollectionManagerDisplay", "method:ShouldSeeFilterButton" },
            { "collection", "DeckOptionsMenu", "method:GetFormatTypesToConvert" },
            { "collection", "DeckOptionsMenu", "method:SwitchFormat" },
            { "arena", "DraftDisplay", "m_draftManager" },
            { "arena", "DraftDisplay", "m_deckCount" },
            { "arena", "DraftDisplay", "m_draggingCardId" },
            { "arena", "DraftDisplay", "m_draggingCardPremium" },
            { "arena", "DraftDisplay", "m_draggingOriginCardSlot" },
            { "arena", "DraftDisplay", "m_redraftCardSlots" },
            { "arena", "DraftDisplay", "m_zoomedHeroIndex" },
            { "arena", "DraftDisplay", "m_subclassHeroPowerActors" },
            { "arena", "DraftDisplay", "m_doneButton" },
            { "arena", "DraftDisplay", "m_playButton" },
            { "arena", "DraftDisplay", "m_choices" },
            { "arena", "DraftDisplay", "m_packageCardsPopup" },
            { "arena", "DraftDisplay", "m_rewardBoxesDisplay" },
            { "arena", "DraftDisplay+DraftChoice", "m_actor" },
            { "arena", "DraftDisplay+DraftChoice", "m_packageCardIds" },
            { "arena", "DraftDisplay", "method:OnEditDeckButtonReleased" },
            { "arena", "DraftDisplay", "method:ResetDragState" },
            { "arena", "DraftDisplay", "method:StartDragState" },
            { "arena", "DraftDisplay", "method:SwapCardFromDraftAndCollection" },
            { "arena", "DraftDisplay", "method:AddCardtoArenaDeck" },
            { "arena", "DraftDisplay", "method:SlotIndexValid" },
            { "arena", "DraftDisplay", "method:OnCardTileRelease" },
            { "arena", "ArenaLandingPageManager", "m_draftManager" },
            { "arena", "ArenaLandingPageManager", "m_arenaLandingPageDataModel" },
            { "arena", "ArenaLandingPageManager", "m_normalLandingPage" },
            { "arena", "ArenaLandingPageManager", "m_undergroundLandingPage" },
            { "arena", "ArenaLandingPageManager", "m_modeToggleButtonWidget" },
            { "arena", "ArenaLandingPageManager", "m_arenaRewardListPopupWidget" },
            { "arena", "ArenaLandingPageManager", "m_arenaNormalLandingPageDataModel" },
            { "arena", "ArenaLandingPageManager", "m_arenaUndergroundLandingPageDataModel" },
            { "arena", "ArenaLandingPageManager", "method:BackButtonPress" },
            { "arena", "ArenaLandingPage", "m_playButtonActiveRun" },
            { "arena", "ArenaLandingPage", "m_playButtonNoActiveRun" },
            { "arena", "PackageCardsPopup", "m_relatedCardsTray" },
            { "arena", "PackageCardsPopup", "m_chooseButtonVisualController" },
            { "arena", "RewardBoxesDisplay", "m_rewardPackageInstances" },
            { "arena", "RewardBoxesDisplay", "method:get_CurrentPageRewards" },
            { "arena", "RewardBoxesDisplay", "method:get_IsOnLastPage" },
            { "screens", "PackOpening", "m_lastOpenedBoosterId" },
            { "screens", "PackOpeningCard", "m_premium" },
            { "screens", "Game.PackOpening.HiddenCards", "m_cards" },
            { "screens", "MassPackOpeningHighlights", "m_numPacksOpened" },
            { "screens", "PackOpeningDirector", "m_useCatchupPackOpeningFlow" },
            { "screens", "PackOpeningDirector", "m_cardsPendingReveal" },
            { "screens", "PackOpeningDirector", "m_useMassPackOpeningFlow" },
            { "screens", "PackOpeningDirector", "m_massPackOpeningHighlights" },
            { "screens", "PackOpeningDirector", "m_massPackOpeningHiddenCards" },
            { "screens", "PackOpening", "method:GoBack" },
            { "screens", "PackOpening", "method:AutomaticallyOpenPack" },
            { "screens", "PackOpening", "method:OpenBooster" },
            { "screens", "PackOpening", "m_shown" },
            { "screens", "PackOpening", "m_director" },
            { "screens", "PackOpening", "m_draggedPack" },
            { "screens", "PackOpening", "method:PutBackBooster" },
            { "screens", "PackOpening", "method:DestroyDraggedPack" },
            { "screens", "PackOpening", "method:UpdateUIEvents" },
            { "screens", "TavernBrawlStore", "m_isUnderstood" },
            { "screens", "TavernBrawlStore", "m_bundle" },
            { "screens", "Store", "method:GetGoldButtonState" },
            { "screens", "Store", "method:GetVCButtonState" },
            { "screens", "AdventureStore", "m_bundle" },
            { "screens", "AdventureStore", "m_fullAdventureBundle" },
            { "screens", "PackOpeningDirector", "method:MassPackOpeningContinuePressed" },
            { "screens", "PackOpeningDirector", "method:MassPackOpeningRevealAllPressed" },
            { "screens", "PackOpeningDirector", "method:ForceRevealRandomCard" },
            { "screens", "PackOpeningDirector", "method:IsMassPackOpeningHighlightsContinueButtonShowing" },
            { "screens", "FriendListFrame", "m_addFriendFrame" },
            { "screens", "FriendListFrame", "m_removeFriendPopup" },
            { "screens", "FriendListFrame", "m_flyoutOpen" },
            { "screens", "BnetFriendMgr", "m_maxFriends" },
            { "screens", "BnetFriendMgr", "m_maxSentInvites" },
            { "screens", "BnetFriendMgr", "m_sentInvites" },
            { "screens", "FriendListFriendFrame", "m_friendListFrame" },
            { "screens", "FriendListFriendFrame", "m_player" },
            { "screens", "FriendListFriendFrame", "m_challengeButton" },
            { "screens", "FriendListFriendFrame", "m_friendDataModel" },
            { "screens", "FriendListFriendFrame", "m_rankedMedalInfo" },
            { "screens", "FriendListFriendFrame", "m_challengeButtonClickable" },
            { "screens", "FriendListChallengeButton", "m_flyoutMenuWidget" },
            { "screens", "Hearthstone.UI.Clickable", "m_pegUiElement" },
            { "screens", "ReportingPopup", "ReportReasons" },
            { "screens", "ReportingPopup", "ComplaintTypeLabels" },
            { "screens", "ReportingPopup", "SubcomplaintTypeLabels" },
            { "screens", "FriendListFrame", "method:UpdateFlyoutButtonGlow" },
            { "screens", "FriendListFrame", "method:GetRenderedItems" },
            { "screens", "FriendListFrame", "method:FindOrCreateHeader" },
            { "screens", "FriendListFrame", "method:DoesHeaderExist" },
            { "screens", "FriendListFrame", "method:GetFriendItems" },
            { "screens", "FriendListFriendFrame", "method:OnDeleteFriendButtonPressed" },
            { "screens", "ShopCardList", "m_dataModel" },
            { "screens", "ProductPage", "m_productSelection" },
            { "screens", "Shop", "m_shopData" },
            { "screens", "ProductPageContainer", "m_currentProductPage" },
            { "screens", "ProductPage", "m_container" },
            { "screens", "Shop", "m_productPageController" },
            { "screens", "Shop", "m_browser" },
            { "screens", "SellableDeckProductPage", "m_cardList" },
            { "screens", "MiniSetProductPage", "m_cardList" },
            { "screens", "Shop", "m_shopTabController" },
            { "screens", "StorePurchaseAuth", "m_okButton" },
            { "screens", "SellableDeckProductPage", "m_scrollbar" },
            { "screens", "MiniSetProductPage", "m_scrollbar" },
            { "screens", "StorePurchaseAuth", "m_failDetailsText" },
            { "screens", "StorePurchaseAuth", "m_failHeadlineText" },
            { "screens", "StorePurchaseAuth", "m_successHeadlineText" },
            { "screens", "StorePurchaseAuth", "m_waitingForAuthText" },
            { "screens", "StorePurchaseAuth", "m_showingSuccess" },
            { "screens", "ShopTabController", "m_tabs" },
            { "screens", "ShopTabController", "m_subTabs" },
            { "screens", "UIBScrollable", "m_scrollableItems" },
            { "screens", "StoreQuantityPrompt", "m_instructionText" },
            { "screens", "Hearthstone.UI.Clickable", "method:GetOrCreatePegUIElement" },
            { "screens", "ProductPage", "method:TryBuy" },
            { "screens", "StoreManager", "method:SetCanTapOutConfirmationUI" },
            { "screens", "ShopTab", "method:GetLocStrFromGamemodeStatus" },
            { "screens", "ShopTab", "method:GetDisplayableStringForGamemodeName" },
            { "screens", "SeasonEndDialog", "m_currentMode" },
            { "screens", "SeasonEndDialog", "m_seasonEndInfo" },
            { "screens", "SeasonEndDialog", "m_seasonBestMedalInfo" },
            { "screens", "SeasonEndDialog", "m_rewardProgress" },
            { "screens", "SeasonEndDialog", "m_currentMedalInfo" },
            { "screens", "SeasonEndDialog", "m_rewardChestLegacy" },
            { "screens", "SeasonEndDialog", "m_chestOpened" },
            { "screens", "SeasonEndDialog", "m_rankedRewardChestWidget" },
            { "screens", "SeasonEndDialog", "m_okayButton" },
            { "screens", "DialogManager", "m_currentDialog" },
            { "adventure", "AdventureDungeonCrawlDisplay", "m_dungeonCrawlDeck" },
            { "adventure", "AdventureDungeonCrawlDisplay", "m_retireButton" },
            { "adventure", "AdventureDungeonCrawlDisplay", "m_gameSaveDataServerKey" },
            { "adventure", "AdventureDungeonCrawlDisplay", "m_dungeonCrawlData" },
            { "adventure", "AdventureDungeonCrawlDisplay", "method:ShouldShowRunCompletedScreen" },
            { "adventure", "AdventureDungeonCrawlDisplay", "method:OnRetirePopupResponse" },
            { "adventure", "AdventureDungeonCrawlPlayMat", "m_numBossesDefeated" },
            { "adventure", "AdventureDungeonCrawlPlayMat", "m_bossesPerRun" },
            { "adventure", "AdventureDungeonCrawlPlayMat", "m_playButton" },
            { "adventure", "AdventureDungeonCrawlPlayMat", "m_treasureSatchelOptions" },
            { "adventure", "AdventureDungeonCrawlPlayMat", "m_rewardOptions" },
            { "adventure", "AdventureDungeonCrawlPlayMat", "m_shouldShowBossHeroPowerTooltip" },
            { "adventure", "AdventureOptionWidget", "m_databaseId" },
            { "adventure", "AdventureDungeonCrawlDeckTray", "m_deck" },
            { "adventure", "AdventureMissionDisplay", "m_SelectedCoin" },
            { "adventure", "AdventureMissionDisplay", "m_BossWings" },
            { "adventure", "AdventureMissionDisplay", "m_BossInfoCache" },
            { "adventure", "AdventureMissionDisplay", "m_DisableSelectionCount" },
            { "adventure", "AdventureMissionDisplay", "m_waitingOnExternalLock" },
            { "adventure", "AdventureMissionDisplay", "method:OnBackButtonPress" },
            { "adventure", "AdventureMissionDisplay", "method:UnselectBoss" },
            { "adventure", "AdventureWing", "m_BossCoins" },
            { "adventure", "AdventureWing+Boss", "m_MissionId" },
            { "adventure", "AdventureWing+Boss", "m_Coin" },
            { "adventure", "AdventureWingFrozenThroneHelper", "m_waitingForRuneAnimationEnd" },
            { "adventure", "AdventureWingFrozenThroneHelper", "m_frozenThroneEventTable" },
            { "adventure", "StateEventTable", "m_StateEventEndOnceListeners" },
            { "adventure", "AdventureBookPageDisplay", "m_pageDataModel" },
            { "adventure", "AdventureBookPageDisplay", "m_chapterButtonClickablesNameMap" },
            { "adventure", "AdventureBookPageDisplay", "m_chapterCompletionAnimFinished" },
            { "adventure", "AdventureBookPageDisplay", "m_needToShowChapterCompletionAnim" },
            { "screens", "TavernBrawlDisplay", "m_currentMission" },
            { "screens", "TavernBrawlDisplay", "m_currentlyShowingMode" },
            { "screens", "TavernBrawlDisplay", "method:ExitScene" },
            { "screens", "HeroicBrawlRewardDisplay", "m_Rewards" },
            { "screens", "BnetPresenceMgr", "s_instance" },
            { "screens", "BnetFriendMgr", "s_instance" },
            { "screens", "BnetRecentPlayerMgr", "s_instance" },
            { "screens", "BnetNearbyPlayerMgr", "s_instance" },
            { "screens", "CardListPopup", "m_info" },
            { "screens", "CardListPanel", "m_pageNum" },
            { "screens", "CardListPanel", "method:TurnPage" },
            { "screens", "ReconnectHelperDialog", "m_state" },
            { "screens", "EndGameTwoScoop", "m_xpBar" },
            { "screens", "HeroXPBar", "m_heroLevel" },
            { "screens", "Hearthstone.Progression.QuestXpReward", "m_questTileWidget" },
            { "screens", "Hearthstone.Progression.QuestXpReward", "m_dataModel" },
            { "screens", "Hearthstone.Progression.QuestXpReward", "method:CalculateIntroXpGained" },
            { "screens", "RankChangeTwoScoop_NEW", "m_currMedalInfo" },
            { "screens", "RankChangeTwoScoop_NEW", "m_prevMedalInfo" },
            { "screens", "RankChangeTwoScoop_NEW", "m_currMedalDataModel" },
            { "screens", "RankChangeTwoScoop_NEW", "m_prevMedalDataModel" },
            { "screens", "RankChangeTwoScoop_NEW", "m_isOnWinStreak" },
            { "screens", "RankChangeTwoScoop_NEW", "m_isRankChangeCheat" },
            { "screens", "Hearthstone.Progression.RewardScroll", "m_widget" },
            { "screens", "RewardTrackForgotRewardsPopup", "m_widget" },
            { "screens", "Hearthstone.Progression.RewardTrackChooseOneItemPopup", "m_widget" },
            { "screens", "Hearthstone.Progression.RewardTrackChooseOneItemPopup", "m_rewardListDataModel" },
            { "screens", "Hearthstone.Progression.RewardTrackChooseOneItemPopup", "m_numberOfItemsPerPage" },
            { "screens", "Hearthstone.Progression.RewardTrackChooseOneItemPopup", "m_pageInfo" },
            { "screens", "Hearthstone.Progression.RewardTrackChooseOneItemPopup", "method:SetPageData" },
            { "screens", "RewardTrackSeasonRoll", "m_currentForgotPopup" },
            { "screens", "RewardTrackSeasonRoll", "m_unclaimedRewardTrackNodeDataModels" },
            { "screens", "RewardTrackSeasonRoll", "m_widget" },
            { "screens", "RankedCardBackProgressDisplay", "m_medalInfo" },
            { "screens", "RankedCardBackProgressDisplay", "m_isDebugShow" },
            { "screens", "Hearthstone.Progression.CoinPreview", "method:BeginHideAnim" },
            { "screens", "BaconDisplay", "m_playButton" },
            { "screens", "BaconDisplay", "m_toggleWidget" },
            { "screens", "BaconDisplay", "method:OpenBattlegroundsCollection" },
            { "screens", "BasicScene", "m_sceneDisplay" },
            { "screens", "BaconParty", "m_memberInfo" },
            { "screens", "BaconParty+BaconPartyMemberInfo", "status" },
            { "screens", "BaconParty+BaconPartyMemberInfo", "playerGameAccountId" },
            { "screens", "BaconParty", "method:SpectatePlayerWithAnimations" },
            { "screens", "CardBackInfoManager", "m_animating" },
            { "screens", "CardBackInfoManager", "m_userActionVisualController" },
            { "screens", "CardBackInfoManager", "m_currentCardBackIdx" },
            { "screens", "BaseHeroSkinInfoManager", "m_desiredVisibilityState" },
            { "screens", "BaseHeroSkinInfoManager", "m_currentEntityDef" },
            { "screens", "BaseHeroSkinInfoManager", "m_currentHeroRecord" },
            { "screens", "BaseHeroSkinInfoManager", "m_userActionVisualController" },
            { "screens", "BaseHeroSkinInfoManager", "method:CanToggleFavorite" },
            { "screens", "TrialCardPeriodPopup", "m_headerTextField" },
            { "screens", "TrialCardPeriodPopup", "m_bodyTextField" },
            { "screens", "TrialCardPeriodPopup", "m_timeRemainingTextField" },
            { "screens", "LoanerDeckDisplay", "m_loanerDeckDetails" },
            { "screens", "PackOpeningDirector", "m_massPackOpeningSummary" },
            { "screens", "PackOpeningDirector", "m_massPackOpeningSummaryWidget" },
            { "screens", "ChooseDeckReward", "m_buttonDataModels" },
            { "screens", "RankedRewardDisplay", "m_doPositionForDebugShow" },
            { "screens", "RankedRewardDisplay", "method:SendPlayMakerDeath" },
            { "screens", "WelcomeQuests", "m_currentQuests" },
            { "screens", "QuestPopups", "SetIsShowing" },
            { "screens", "QuestPopups", "OnPopupShown" },
            { "screens", "ChatMgr", "m_isChatFeatureEnabled" },
            { "screens", "SocialToastMgr", "m_toastQueue" },
            { "screens", "SocialToastMgr+ToastArgs", "m_message" },
            { "screens", "SocialToastMgr+ToastArgs", "m_playSound" },
            { "screens", "AbsDeckPickerTrayDisplay", "m_heroButtons" },
            { "screens", "AbsDeckPickerTrayDisplay", "m_playButton" },
            { "screens", "AbsDeckPickerTrayDisplay", "m_selectedHeroButton" },
            { "screens", "JoustSpellController+Jouster", "m_card" },
            { "screens", "StarshipHUDManager", "m_starshipPiecesToShow" },
            { "screens", "StarshipHUDManager", "m_RevealCardsHUDSpell" },
            { "screens", "StarshipHUDManager", "m_pageCurrentIndex" },
            { "screens", "StarshipHUDManager", "m_launchButtonInactiveMesh" },
            { "screens", "StarshipHUDManager", "m_launchButton" },
            { "screens", "StarshipHUDManager", "m_abortLaunchButton" },
            { "screens", "StarshipHUDManager", "m_OpenCloseHudSpell" },
            { "screens", "AssembleUIManager", "m_assembleTarget" },
            { "screens", "AssembleUIManager", "m_assembleTargetTopHalfText" },
            { "screens", "AssembleUIManager", "m_assembleTargetBottomHalfText" },
            { "screens", "AssembleUIManager", "m_confirmAssembleChoiceButton" },
            { "screens", "AssembleUIManager", "m_currentAssembleChoice" },
            { "screens", "AssembleUIManager", "m_isPerformingOutroSequence" },
            { "screens", "AssembleUIManager", "m_cachedChoiceState" },
            { "screens", "AssembleUIManager", "m_assembleCardProperties" },
            { "screens", "AssembleUIManager", "m_choicesConcealed" },
            { "battlegrounds", "TB_BaconShop", "method:CountPlayersFinishedMulligan" },
            { "battlegrounds", "TB_BaconShop", "method:CountPlayersInGame" },
            { "battlegrounds", "TB_BaconShop", "method:GetGameModeButtonBySlot" },
            { "battlegrounds", "MulliganManager", "method:GetStartingCardIndexOfEntity" },
            { "battlegrounds", "MulliganManager", "method:OnMulliganButtonReleased" },
            { "battlegrounds", "MulliganManager", "m_handCardsMarkedForReplace" },
            { "battlegrounds", "MulliganManager", "m_mulliganTimer" },
            { "battlegrounds", "MulliganManager", "skipCardChoosing" },
            { "battlegrounds", "TeammateSecretViewer", "friendlySecentZone" },
            { "battlegrounds", "BaconTwoScoop", "m_RatingBanner" },
            { "battlegrounds", "BaconTwoScoop", "m_RatingChangeText" },
            { "battlegrounds", "BaconTwoScoop", "m_RatingText" },
            { "battlegrounds", "BaconTwoScoop", "m_newRating" },
            { "battlegrounds", "BaconTwoScoop", "m_ratingChange" },
            { "battlegrounds", "VictoryTwoScoop", "m_bannerLabel" },
            { "battlegrounds", "TeammateHeroSelectViewer", "m_chosenMulliganHero" },
            { "battlegrounds", "TeammateHeroSelectViewer", "m_mulliganHeroes" },
            { "battlegrounds", "TeammateGameModeButtonViewer", "m_darkDiscoveryButtonDummyActor" },
            { "battlegrounds", "TeammateGameModeButtonViewer", "m_freezeButtonDummyActor" },
            { "battlegrounds", "TeammateGameModeButtonViewer", "m_refreshButtonDummyActor" },
            { "battlegrounds", "TeammateGameModeButtonViewer", "m_tavernButtonDummyActor" },
            { "battlegrounds", "TeammateGameModeButtonViewer", "m_teammateGold" },
            { "battlegrounds", "TeammateGameModeButtonViewer", "m_teammateMaxGold" },
            { "battlegrounds", "TeammateDiscoverViewer", "m_discoverCardsState" },
            { "battlegrounds", "TeammateDiscoverViewer", "m_discoverChoicesShown" },
            { "battlegrounds", "TeammateDiscoverViewer", "m_discoverToggleButton" },
            { "battlegrounds", "PlayerLeaderboardPlayerOverlay", "m_recentCombatsPanel" },
            { "battlegrounds", "PlayerLeaderboardRecentCombatsPanel", "m_singleTribeWithCountName" },
            { "battlegrounds", "PlayerLeaderboardRecentCombatsPanel", "m_singleTribeWithCountNumber" },
            { "battlegrounds", "PlayerLeaderboardRecentCombatsPanel", "m_singleTribeWithCountWrapper" },
            { "battlegrounds", "PlayerLeaderboardRecentCombatsPanel", "m_singleTribeWithoutCountWrapper" },
            { "battlegrounds", "PlayerLeaderboardManager", "m_teams" },
            { "battlegrounds", "TeammateBoardViewer", "m_teammateViewers" },
            { "battlegrounds", "TeammateViewer", "m_entityActors" },
            { "battlegrounds", "TeammatePingWheelManager", "m_actorsWithPing" },
            { "screens", "LuckyDrawEventDialog", "m_data" },
            { "screens", "LuckyDrawEventDialog", "method:NavigateToLuckyDrawAndHidePopup" },
            { "classic", "InputManager", "method:HandleClickOnCard" },
            { "scenes", "SceneMgr", "GetMode" },
            { "scenes", "UniversalInputManager", "IsTextInputActive" },
        };

        private static List<Check> s_results;

        internal static List<Check> Run()
        {
            var results = new List<Check>();
            var assembly = typeof(GameState).Assembly;
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            for (int i = 0; i < s_names.GetLength(0); i++)
            {
                var check = new Check { Feature = s_names[i, 0], Type = s_names[i, 1], Member = s_names[i, 2] };
                try
                {
                    var type = assembly.GetType(check.Type);
                    var member = check.Member;
                    string kind = check.Feature == "classic" || check.Feature == "menus" || check.Feature == "collection" || check.Feature == "arena" || check.Feature == "screens" || check.Feature == "adventure" || check.Feature == "battlegrounds" ? "field" : null;
                    int colon = member.IndexOf(':');
                    if (colon > 0)
                    {
                        kind = member.Substring(0, colon);
                        member = member.Substring(colon + 1);
                        check.Member = member;
                    }
                    if (type == null)
                    {
                        check.Ok = false;
                    }
                    else if (kind == "field")
                    {
                        check.Ok = type.GetField(member, all) != null;
                    }
                    else if (kind == "property")
                    {
                        var prop = type.GetProperty(member, all);
                        check.Ok = prop != null && prop.CanWrite;
                    }
                    else if (kind == "method")
                    {
                        check.Ok = type.GetMember(member, MemberTypes.Method, all).Length > 0;
                    }
                    else
                    {
                        check.Ok = type.GetMember(member, all).Length > 0;
                    }
                }
                catch (Exception)
                {
                    check.Ok = false;
                }
                results.Add(check);
            }
            AddClassicNames(results, assembly, all);
            s_results = results;
            return results;
        }

        // Every name on classic-names.txt (the list build.sh checks, built into the mod) that the table above doesn't
        // have, as "classic" (2 December 2026: 218 of them, Mercenaries' among them, were checked only when the mod
        // was built, so a game update that removed one went unreported until a reader needed it)
        private static void AddClassicNames(List<Check> results, Assembly assembly, BindingFlags all)
        {
            string list;
            try
            {
                using (var stream = typeof(SelfTest).Assembly.GetManifestResourceStream("HearthstoneAccess.classic-names.txt"))
                {
                    if (stream == null)
                    {
                        return;
                    }
                    using (var reader = new System.IO.StreamReader(stream))
                    {
                        list = reader.ReadToEnd();
                    }
                }
            }
            catch (Exception e)
            {
                ModLog.Debug("self-test: reading classic-names.txt failed: " + e.Message);
                return;
            }
            var known = new HashSet<string>();
            foreach (var c in results)
            {
                known.Add(c.Type + "." + c.Member);
            }
            foreach (var raw in list.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }
                // method:Type.Name/2, property:Type.Name (writable), get:Type.Name (readable), Type.Name (a field);
                // nested types are written Outer/Inner
                string kind = "field";
                int colon = line.IndexOf(':');
                if (colon > 0)
                {
                    kind = line.Substring(0, colon);
                    line = line.Substring(colon + 1);
                }
                int parameterCount = -1;
                int slash = line.LastIndexOf('/');
                if (kind == "method" && slash > line.LastIndexOf('.') &&
                    int.TryParse(line.Substring(slash + 1), out int count))
                {
                    parameterCount = count;
                    line = line.Substring(0, slash);
                }
                int dot = line.LastIndexOf('.');
                if (dot <= 0)
                {
                    continue;
                }
                var check = new Check { Feature = "classic", Type = line.Substring(0, dot).Replace('/', '+'), Member = line.Substring(dot + 1) };
                string name = check.Type + "." + check.Member;
                // A broad declaration in the table above doesn't cover a required overload.
                if (!known.Add(parameterCount < 0 ? name : name + "/" + parameterCount))
                {
                    continue;
                }
                try
                {
                    // Up through the base classes, as the mod looks them up (ClassicGame.FindField, MenuGameExtensions.Call):
                    // a private member of a base class isn't found on the class itself
                    for (var type = assembly.GetType(check.Type); type != null && !check.Ok; type = type.BaseType)
                    {
                        var declared = all | BindingFlags.DeclaredOnly;
                        if (kind == "method")
                        {
                            foreach (MethodInfo method in type.GetMember(check.Member, MemberTypes.Method, declared))
                            {
                                if (parameterCount < 0 || method.GetParameters().Length == parameterCount)
                                {
                                    check.Ok = true;
                                    break;
                                }
                            }
                        }
                        else if (kind == "property" || kind == "get")
                        {
                            var prop = type.GetProperty(check.Member, declared);
                            check.Ok = prop != null && (kind == "get" ? prop.CanRead : prop.CanWrite);
                        }
                        else
                        {
                            check.Ok = type.GetField(check.Member, declared) != null;
                        }
                    }
                }
                catch (Exception)
                {
                    check.Ok = false;
                }
                if (parameterCount >= 0)
                {
                    check.Member += "/" + parameterCount;
                }
                results.Add(check);
            }
        }

        internal static bool FeatureOk(string feature, out string missing)
        {
            if (s_results == null)
            {
                Run();
            }
            var names = new List<string>();
            foreach (var c in s_results)
            {
                if (c.Feature == feature && !c.Ok)
                {
                    names.Add(c.Type + "." + c.Member);
                }
            }
            missing = string.Join(", ", names.ToArray());
            return names.Count == 0;
        }

        internal static void LogAll()
        {
            var results = Run();
            int failed = 0;
            foreach (var c in results)
            {
                if (!c.Ok)
                {
                    failed++;
                    ModLog.Error($"self-test: MISSING {c.Feature}: {c.Type}.{c.Member}");
                }
            }
            ModLog.Important($"self-test: {results.Count - failed} of {results.Count} game names found");
        }

        // Spoken verdict (F2)
        internal static string Verdict()
        {
            var results = Run();
            var broken = new List<string>();
            int failed = 0;
            foreach (var c in results)
            {
                if (!c.Ok)
                {
                    failed++;
                    if (!broken.Contains(c.Feature))
                    {
                        broken.Add(c.Feature);
                    }
                }
            }
            string text = failed == 0
                ? Text.Get("ACCESSIBILITY_REWRITE_SELFTEST_OK", "Self-test passed: all {0} game names found", results.Count)
                : Text.Get("ACCESSIBILITY_REWRITE_SELFTEST_FAILED", "Self-test: {0} of {1} game names missing. Affected: {2}", failed, results.Count, string.Join(", ", broken.ToArray()));
            text += ". " + Hooks.Status();
            text += ". " + Entry.Version + ", " + Entry.ProcessDescription();
            return text;
        }
    }
}
