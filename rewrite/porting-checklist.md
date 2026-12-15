# Porting checklist: every place build 54 made accessible

Made on 19 November 2026 by comparing build 54's source (branch `37.0.2.256589-HSA` of the private bundle) with the
plain decompiled game (`37.0.2.256589`), then checking each changed class against the rewrite (`Mod/hooks.txt` and the
rewrite's code). Rerun it after each slice with `rewrite/tools/port-inventory.py` (it prints class names and counts
only, never game code).

Build 54 changed **487 game classes**; **285** of them contain accessibility code. The rewrite now covers **115** of
those through hooks and **68** more by reading them directly; **102** are not ported. Build 54 also added **129** mod
files of its own; **95** are in the rewrite.

Rerun on 2 December 2026 (after the Store and CurrencyConversionPage ports): **175** hooked, **79** read directly,
**31** not found by name, and **117** of the 129 mod files. Of those 31, all but UserAttentionManager (6),
MercenariesZoneUnlockDialog (4, ticked under Mercenaries), MultiPagePopup (3) and AdventureLocationSelectBook (3) are
one or two changed lines or developer code (Not needed); the general popup reader now reads popups that have no reader
of their own.

The number after each name is how many of build 54's changed lines in that class are accessibility code (a rough
size).

## Not ported: menus and popups outside a match

Collection manager leftovers (missed by the collection slice):
- [x] CardBackInfoManager (11): card back details popup
- [x] BaseHeroSkinInfoManager (18): hero skin details popup
- [x] LoanerDeckDisplay (45): loaner (trial) decks screen
- [x] TrialCardPeriodPopup (14), RedundantNDEPopup (13): trial cards and duplicate-card popups

Finding a game, loading and errors:
- [x] MatchingPopupDisplay (16): the "finding opponent" popup
- [x] LoadingPopupDisplay (9), TransitionPopup (4)
- [x] FatalErrorScreen (10): the disconnected/fatal error screen

Login and start of session:
- [x] Login screen (build 54's AccessibleLoginScreen was never called; LoginPopupSequencePopup left to the dialog reader) (mod file AccessibleLoginScreen, 43 lines), LoginManager (2), LoginPopups (2),
      LoginPopupSequencePopup (5), SplashScreen (2), SplashLoadingText (2)
- [x] WelcomeQuests (27): the old welcome quest log
- [x] BannerPopup (14), MultiPagePopup (3, nothing to port)
- [x] ReturningPlayerMgr (2, China only), SetRotationManager (2)
- [x] UserAttentionManager (6): nothing to port (build 54 only marked call sites)

Rewards:
- [x] ChestRewardDisplay (22), RankedRewardDisplay (6), RewardPopups (4), ChooseDeckReward (12), QuestToast (5)
- [x] QuestPopups (2)
- [x] MassPackOpeningSummary (20): the summary after opening many packs

Social:
- [x] AddFriendFrame (8): add a friend by BattleTag
- [x] ChatBubbleFrame (4), QuickChatFrame (3), SocialToastMgr (2): whispers and chat
- [x] ChatUtils (6): deck sending from the clipboard (with the add-ons)

Shops that can take real money (port only with the shop slice's safety rules, or not at all):
- [x] Store (19), TavernBrawlStore (18), CurrencyConversionPage (18): 2 December 2026. Store (an adventure's wings or
      book; 37.2 no longer opens the Arena's): the product's title and description, then Buy with Gold after a
      confirmation, never real money or Runestones. TavernBrawlStore has the rewrite's own reader (22 November).
      CurrencyConversionPage (Arcane Orbs, China): the amount with Left and Right, Home and End; Enter buys only with a
      currency you own.

Tavern Brawl / guest heroes:
- [x] GuestHeroPickerTrayDisplay (28): hero picker for brawls with guest heroes

## Not ported: in a traditional match

- [x] AssembleUIManager (39) with AccessibleAssembleTargetCard and AccessibleAssembleChoiceCard: assembling (e.g.
      starships)
- [x] StarshipHUDManager (18): starship launch screen
- [x] JoustSpellController (8): Joust reveals
- [x] MulliganTimer (6)
- [x] Anomaly intro
- [x] F8 (turning accessibility off and on)

## Not ported: tutorials

- [x] Tutorial_Fight_001 (93), Tutorial_Fight_002 (15), Tutorial_Fight_003 (11), Tutorial_Dungeon (9),
      TutorialNotification (16), TutorialProgressScreen (2, mod file AccessibleTutorialProgressScreen 89 lines)

## Not ported: Battlegrounds match

- [x] Mod files: AccessibleBattlegroundsGameplay (2,523 lines), AccessibleBattlegroundsCard (382),
      BattlegroundsCardEffectInterpreter (290), AccessibleBattlegroundsLeaderboardMgr (185),
      AccessiblePlayerLeaderboardTeam/Solo/Duos (244), AccessibleBattlegroundsChooseHeroCard (46),
      AccessibleBattlegroundsHeroBuddyCard (28), AccessibleBattlegroundsPowerTaskListDescriber (12)
- [x] Game classes (TB_BaconShop_Tutorial, the Battlegrounds tutorial, ported 20 November): BaconTwoScoop (8), PlayerLeaderboardManager (1),
      PlayerLeaderboardCard (1), PlayerLeaderboardRecentCombatsPanel (3), BattlegroundsShopChoice (1),
      CollectibleBattlegroundsBoard (2), CollectibleBattlegroundsEmote (2), the duos teammate viewers
      (TeammateDiscoverViewer, TeammateHeroSelectViewer, TeammateHeroViewer, TeammateMinionViewer, TeammateHandViewer,
      TeammateBoardViewer, TeammateGameModeButtonViewer, TeammatePingWheelManager; 1 to 3 each)

## Not ported: Mercenaries (last, as agreed)

- [x] Mod files: AccessibleMercenariesCollection (528), AccessibleMercenariesVillage (376), AccessibleMercenariesMap
      (372), MercenariesAccessibilityUtils (181), MercenariesTutorialPopups (133)
- [x] Game classes: LettuceMapDisplay (27), LettuceVillage (15), LettuceVillageWorkshop (6),
      LettuceVillagePopupManager (4), LettuceVillageTaskBoard (2), LettuceVillageTaskBoardManager (2), LettuceMap (2),
      LettuceMissionEntity (2), LettuceCollectionDisplay (1), MercenariesExperienceTwoScoop (5),
      MercenariesZoneUnlockDialog (4)

## Found later inside covered classes

Build 54 edits in classes already counted as covered, found on 2 December 2026 by checking every "Not ported" note
in plan.md against the code:
- [x] MulliganManager: the first mulligan of an account is explained (five lines) instead of the innkeeper's tip
- [x] Login.ChangeMode: "Game loaded. Press Enter to start" before the tutorial
- [x] TutorialProgressScreen: closing the last reward (the Mage) with Enter goes on to the main menu
- [x] AdventureWingFrozenThroneHelper: no waiting for the big chest's animation (as for the runes)
- [x] The Lich King's victory screens: "Press Enter to continue" only once Enter works (a rewrite fix; build 54 froze
      there)

## Not needed

- Developer and testing code: HSADevTools, InGameSystemTests, CheatMgr, AccessibleQuestsTestingUtils,
  AccessibleCraftingTestingUtils, OptionDataTables, ClientOption.
- Log lines only: AdventureLocationSelectBook (3).
- Left out on purpose: build 54's default of true for BnetFriendMgr.m_isFriendInviteFeatureEnabled (the game sets it
  from the account's privacy status).
- Already done another way in the rewrite: MacPhrases, the speech settings, HSASound/HSASoundMgr/WavFileParser
  (now ported, for the Battlegrounds sound cues), DefaultGameStrings (the rewrite ships the message catalog), AccessibleHearthstoneApplication.
- Add-ons (MacAddOns): the hooks the mod calls them from are kept (20 November 2026).

## Covered

The other 183 classes with accessibility code are hooked or read directly: the main menu, game modes, practice and
adventures, deck pickers, the Escape and options menus, dialogs, notifications and quests, the Journal and Tavern
Guide, the collection manager, pack opening, the friends list, the shop, the season-end popup, the Arena, adventures
and dungeon runs, Tavern Brawl, the end of a game, the Battlegrounds lobby and party, and the traditional match.
"Read directly" can still hide a missed call, so each area is confirmed by play-testing.
