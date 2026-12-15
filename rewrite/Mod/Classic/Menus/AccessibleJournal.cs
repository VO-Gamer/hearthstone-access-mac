using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using PegasusShared;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    class AccessibleJournal : AccessibleUI
    {
        private enum State
        {
            LOADING,
            MAIN_MENU,
            QUESTS_MENU,
            READING_DAILY_QUESTS,
            READING_WEEKLY_QUESTS,
            REWARDS_TRACK_MENU,
            CLAIMING_REWARD,
            CHOOSING_REWARD,
            BROWSING_CHOOSE_ONE_DECK_REWARD,
            CONFIRMING_DECK_CHOICE,
            ACHIEVEMENT_CATEGORY_MENU,
            ACHIEVEMENT_SUBCATEGORY_MENU,
            ACHIEVEMENT_LIST,
            VIEWING_ACHIEVEMENT,
            CLAIMING_ACHIEVEMENT,
            VIEWING_EVENT,
            EVENT_REWARD_TRACK,
            CHOOSING_EVENT_REWARD_TRACK,
            EVENT_QUESTS,
            CLAIMING_EVENT_REWARD
        };
        private int prevPage = -1;
        private State m_curState = State.LOADING;
        private Widget m_JournalWidget;

        private AccessibleMenu m_mainMenu;

        // Quests
        private AccessibleMenu m_questsMenu;
        private AccessibleListOfItems<AccessibleQuest> m_dailyQuests;
        private AccessibleListOfItems<AccessibleQuest> m_weeklyQuests;

        // Rewards Track
        private AccessibleMenu m_rewardsTrackMenu;
        private Assets.Global.RewardTrackType m_rewardTrackType;

        //achievement menus
        private AccessibleMenu m_achievementTabSelectorMenu;
        private AccessibleMenu m_achievementSubcategoryMenu;
        private AccessibleListOfItems<AccessibleMultilineText> m_achievementListMenu;
        private AccessibleMenu m_achievementViewer;

        //event menus
        private AccessibleMenu m_eventMenu;
        private AccessibleHorizontalMenu<AccessibleMultilineText> m_chooseRewardTrackMenu;
        private AccessibleListOfItems<AccessibleQuest> m_eventQuests;

        private static AccessibleJournal s_instance = new AccessibleJournal();

        internal static AccessibleJournal Get()
        {
            return s_instance;
        }

        public void OnJournalOpened(Widget widget, Assets.Global.RewardTrackType rewardTrackType)
        {
            m_rewardTrackType = rewardTrackType;

            Reset();

            m_JournalWidget = widget;

            AccessibilityMgr.ShowUI(this);

            ReadJournal();
        }

        private void Reset()
        {
            m_mainMenu = null;
            m_questsMenu = null;
            m_dailyQuests = null;
            m_weeklyQuests = null;
            m_curState = State.LOADING;
        }

        public void OnJournalClosed()
        {
            AccessibilityMgr.HideUI(this);
        }

        internal void ReadJournal()
        {
            if (m_rewardTrackType == Assets.Global.RewardTrackType.BATTLEGROUNDS)
            {
                ReadBattlegroundsRewardTrack();
            }
            else if (m_rewardTrackType == Assets.Global.RewardTrackType.APPRENTICE)
            {
                ReadApprenticeJournal();
            }
            else
            {
                ReadGlobalJournal();
            }
        }

        // The Battlegrounds journal: its quests and its season rewards track
        private void ReadBattlegroundsRewardTrack()
        {
            var buttonManager = GetButtonManager();
            var questButton = buttonManager != null ? AccessibleWidgetUtils.GetPegUIElement(buttonManager, "QuestButton/BattlegroundsJournalButtonTab/Root") : null;
            var rewardButton = buttonManager != null ? AccessibleWidgetUtils.GetPegUIElement(buttonManager, "RewardButton/BattlegroundsJournalButtonTab/Root") : null;

            m_mainMenu = new AccessibleMenu(this, LocalizationUtils.Get(LocalizationKey.GLOBAL_JOURNAL), CloseJournal);
            m_mainMenu.AddOption(GameStrings.Get("GLUE_PROGRESSION_QUESTS_TITLE"), () => SwitchToTab(JournalTrayDisplay.JournalTab.Quest, questButton));
            var rewardTrack = GetRewardTrack();
            if (rewardTrack != null && rewardTrack.IsValid)
            {
                m_mainMenu.AddOption(GameStrings.Get("GLUE_BACON_SEASONREWARDS_TITLE"), () =>
                {
                    // Back to the rewards tab first, if the quests tab is showing
                    var tray = m_JournalWidget?.GetComponentInChildren<JournalTrayDisplay>();
                    if (rewardButton != null && tray != null && tray.GetActiveJournalTab() != JournalTrayDisplay.JournalTab.Reward)
                    {
                        AccessibleWidgetUtils.ClickButton(rewardButton);
                    }
                    ReadRewardsTrack();
                });
            }
            ReadMainMenu();
        }

        // The Battlegrounds quest tab is laid out differently from the main journal's, so its quests are found by
        // looking for every quest tile showing in the journal, then sorted into daily and weekly
        private IEnumerator ReadBattlegroundsQuestsWhenShown()
        {
            m_curState = State.LOADING;
            // Real seconds: with the animations sped up, game seconds go by too fast for the quests to appear
            yield return new WaitForSecondsRealtime(1f);
            ReadBattlegroundsQuests();
        }

        private void ReadBattlegroundsQuests()
        {
            var tiles = new List<Hearthstone.Progression.QuestTile>();
            if (m_JournalWidget != null)
            {
                foreach (var tile in m_JournalWidget.GetComponentsInChildren<Hearthstone.Progression.QuestTile>(false))
                {
                    var data = tile.GetQuestDataModel();
                    if (data != null && data.QuestId > 0 && !tiles.Contains(tile))
                    {
                        tiles.Add(tile);
                    }
                }
            }

            var dailyTiles = tiles.FindAll(t => t.GetQuestDataModel().PoolType != Assets.QuestPool.QuestPoolType.WEEKLY);
            var weeklyTiles = tiles.FindAll(t => t.GetQuestDataModel().PoolType == Assets.QuestPool.QuestPoolType.WEEKLY);

            if (tiles.Count == 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_QUEST_LOG_NO_QUESTS));
                ReadMainMenu();
                return;
            }

            m_dailyQuests = new AccessibleListOfItems<AccessibleQuest>(this, CreateQuestsFromQuestTiles(dailyTiles));
            m_weeklyQuests = new AccessibleListOfItems<AccessibleQuest>(this, CreateQuestsFromQuestTiles(weeklyTiles));

            if (dailyTiles.Count == 0 || weeklyTiles.Count == 0)
            {
                m_questsMenu = null;
                ReadQuests(dailyTiles.Count > 0 ? m_dailyQuests : m_weeklyQuests,
                           dailyTiles.Count > 0 ? State.READING_DAILY_QUESTS : State.READING_WEEKLY_QUESTS);
                return;
            }

            m_questsMenu = new AccessibleMenu(this, "", ReadJournal);
            m_questsMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_QUESTS_DAILY", "Daily quests"), () => ReadQuests(m_dailyQuests, State.READING_DAILY_QUESTS));
            m_questsMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_QUESTS_WEEKLY", "Weekly quests"), () => ReadQuests(m_weeklyQuests, State.READING_WEEKLY_QUESTS));
            m_questsMenu.StartReading();
            m_curState = State.QUESTS_MENU;
        }

        private void ReadGlobalJournal()
        {
            var buttonManager = GetButtonManager();
            var questButton = AccessibleWidgetUtils.GetPegUIElement(buttonManager, "QuestButton/JournalButtonTab/Root");
            var rewardButton = AccessibleWidgetUtils.GetPegUIElement(buttonManager, "RewardButton/JournalButtonTab/Root");
            var achievementButton = AccessibleWidgetUtils.GetPegUIElement(buttonManager, "AchievementButton/JournalButtonTab/Root");
            var profileButton = AccessibleWidgetUtils.GetPegUIElement(buttonManager, "ProfileButton/JournalButtonTab/Root");
            var eventButton = AccessibleWidgetUtils.GetPegUIElement(buttonManager, "Events_WaxSeal");

            m_mainMenu = new AccessibleMenu(this, LocalizationUtils.Get(LocalizationKey.GLOBAL_JOURNAL), CloseJournal);
            if (SpecialEventManager.Get().GetCurrentSpecialEvent() != null)
            {
                m_mainMenu.AddOption(GameStrings.Get("GLUE_PROGRESSION_EVENT_TAB_TITLE"), () => SwitchToTab(JournalTrayDisplay.JournalTab.Event, eventButton));
            }

            m_mainMenu.AddOption(GameStrings.Get("GLUE_PROGRESSION_QUESTS_TITLE"), () => SwitchToTab(JournalTrayDisplay.JournalTab.Quest, questButton));
            m_mainMenu.AddOption(GameStrings.Get("GLUE_PROGRESSION_REWARDS_TITLE"), ReadRewardsTrack);
            m_mainMenu.AddOption(GameStrings.Get("GLUE_PROGRESSION_ACHIEVEMENTS_TITLE"), () => SwitchToTab(JournalTrayDisplay.JournalTab.Achievment, achievementButton));

            ReadMainMenu();
        }

        private void ReadApprenticeJournal()
        {
            var buttonManager = GetButtonManager();
            var tavernGuideButton = AccessibleWidgetUtils.GetPegUIElement(buttonManager, "TavernGuideButton/JournalButtonTab/Root");
            var questButton = AccessibleWidgetUtils.GetPegUIElement(buttonManager, "QuestButton/JournalButtonTab/Root");
            m_mainMenu = new AccessibleMenu(this, LocalizationUtils.Get(LocalizationKey.GLOBAL_JOURNAL), CloseJournal);
            if (CanSeeTavernGuide())
            {
                m_mainMenu.AddOption(GameStrings.Get("GLUE_PROGRESSION_TAVERN_GUIDE_TITLE"), () => SwitchToTab(JournalTrayDisplay.JournalTab.TavernGuide, tavernGuideButton));
            }
            else if (GameSaveDataManager.Get().GetSubkeyValue(GameSaveKeyId.PLAYER_FLAGS, GameSaveKeySubkeyId.PLAYER_FLAGS_HAS_COMPLETED_TAVERN_GUIDE, out long value) && value == 1)
            {
                m_mainMenu.AddOption(GameStrings.Get("GLUE_PROGRESSION_QUESTS_TITLE"), () =>  SwitchToTab(JournalTrayDisplay.JournalTab.Quest, questButton));
            }

            m_mainMenu.AddOption(GameStrings.Get("GLUE_PROGRESSION_REWARDS_TITLE"), ReadRewardsTrack);
            ReadMainMenu();
        }

        private void SwitchToTab(JournalTrayDisplay.JournalTab target, PegUIElement switchButton)
        {
            var currentTab = m_JournalWidget.GetComponentInChildren<JournalTrayDisplay>().GetActiveJournalTab();
            if (currentTab == target)
            {
                m_JournalWidget.StartCoroutine(OnTabChanged(m_JournalWidget.GetDataModel<JournalMetaDataModel>()));
                return;
            }
            AccessibleWidgetUtils.ClickButton(switchButton);
        }

        private bool CanSeeTavernGuide()
        {
            if (RewardTrackManager.Get().GetApprenticeTrackLevel() <= 2)
            {
                return !RewardTrackManager.Get().HasAnyUnclaimedApprenticeRewards();
            }
            return TavernGuideManager.Get().IsTavernGuideActive();
        }

        private void ReadMainMenu()
        {
            m_mainMenu.StartReading();
            m_curState = State.MAIN_MENU;
        }

        internal IEnumerator OnTabChanged(JournalMetaDataModel data)
        {
            if (prevPage == data.TabIndex) yield return null;
            prevPage = data.TabIndex;
            AccessibilityUtils.LogDebug($"AccessibleJournal.OnTabChanged({data.TabIndex})");
            if (data.TabIndex == 3) ReadAchievementCats();
            if (data.TabIndex == 1)
            {
                if (m_rewardTrackType == Assets.Global.RewardTrackType.BATTLEGROUNDS)
                {
                    yield return ReadBattlegroundsQuestsWhenShown();
                }
                else
                {
                    ReadQuestLog();
                }
            }
            if (data.TabIndex == 0)
            {
                m_curState = State.LOADING;
                yield return new WaitForSecondsRealtime(1.3f);
                ReadEventTab();

            }
            if (data.TabIndex == (int)JournalTrayDisplay.JournalTab.TavernGuide)
            {
                var tavernGuideDisplay = m_JournalWidget.GetComponentInChildren<TavernGuideTabDisplay>();
                if (tavernGuideDisplay != null) AccessibleTavernGuide.Get().Attach(tavernGuideDisplay).ReadTavernGuide();
            }
        }

        #region Quests

        private void ReadQuestLog()
        {
            var journalInnerTrayManager = GetJournalInnerTrayManager();
            var questLog = AccessibleUnityUtils.GetChildObject(journalInnerTrayManager, "Root/QuestLog/QuestLog");

            var dailySpecific = AccessibleUnityUtils.GetChildObject(questLog.gameObject, "Root/DailySpecific");
            var weeklySpecific = AccessibleUnityUtils.GetChildObject(questLog.gameObject, "Root/WeeklySpecific");

            var dailyQuestList = AccessibleUnityUtils.GetChildObject(dailySpecific, "DailyQuestList/QuestList/Root");
            var weeklyQuestList = AccessibleUnityUtils.GetChildObject(weeklySpecific, "WeeklyQuestList/QuestList/Root");

            var dailyTitle = AccessibleUnityUtils.GetChildObject(dailySpecific, "DailyTitle_Text");
            var weeklyTitle = AccessibleUnityUtils.GetChildObject(weeklySpecific, "WeeklyTitle_Text");

            var dailyQuestTiles = GetQuestTiles(dailyQuestList);
            var weeklyQuestTiles = GetQuestTiles(weeklyQuestList);

            var dailyQuests = CreateQuestsFromQuestTiles(dailyQuestTiles);
            var weeklyQuests = CreateQuestsFromQuestTiles(weeklyQuestTiles);

            if (dailyQuests.Count == 0 && weeklyQuests.Count == 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_QUEST_LOG_NO_QUESTS));
                return;
            }

            if (!dailyTitle.activeInHierarchy)
            {
                dailyQuests.AddRange(weeklyQuests);
                m_dailyQuests = new AccessibleListOfItems<AccessibleQuest>(this, dailyQuests);
                ReadQuests(m_dailyQuests, State.READING_DAILY_QUESTS);
            }
            else
            {
                m_dailyQuests = new AccessibleListOfItems<AccessibleQuest>(this, dailyQuests);
                m_weeklyQuests = new AccessibleListOfItems<AccessibleQuest>(this, weeklyQuests);

                m_questsMenu = new AccessibleMenu(this, "", ReadJournal);
                m_questsMenu.AddOption(GetQuestPoolName(dailyTitle), () => ReadQuests(m_dailyQuests, State.READING_DAILY_QUESTS));
                m_questsMenu.AddOption(GetQuestPoolName(weeklyTitle), () => ReadQuests(m_weeklyQuests, State.READING_WEEKLY_QUESTS));

                m_questsMenu.StartReading();
                m_curState = State.QUESTS_MENU;
            }
        }

        internal void OnQuestRerolled(Hearthstone.Progression.QuestTile questTile)
        {
            RereadQuestsAfterInteract();
        }

        private List<AccessibleQuest> CreateQuestsFromQuestTiles(List<Hearthstone.Progression.QuestTile> questTiles)
        {
            var ret = new List<AccessibleQuest>();

            foreach (var questTile in questTiles)
            {
                ret.Add(new AccessibleQuest(this, questTile.GetQuestDataModel(), questTile));
            }

            return ret;
        }

        private void ReadQuests(AccessibleListOfItems<AccessibleQuest> quests, State state)
        {
            quests.StartReading();
            m_curState = state;
        }

        private string GetQuestPoolName(GameObject titleGO)
        {
            var uberText = titleGO.GetComponent<UberText>();

            if (uberText != null)
            {
                return GameStrings.Get(uberText.Text);
            }

            return "";
        }

        private List<Hearthstone.Progression.QuestTile> GetQuestTiles(GameObject questList)
        {
            var ret = new List<Hearthstone.Progression.QuestTile>();

            if (questList == null)
            {
                return ret;
            }


            for (int i = 0; i < questList.transform.childCount; i++)
            {
                var child = questList.transform.GetChild(i);

                var questTileGO = child.Find("QuestTile");

                if (questTileGO != null)
                {
                    var questTile = questTileGO.GetComponentInChildren<Hearthstone.Progression.QuestTile>();

                    if (questTile != null)
                    {
                        ret.Add(questTile);
                    }
                }
            }

            return ret;
        }

        private void ReadQuestsOrJournal()
        {
            if (m_questsMenu != null)
            {
                m_questsMenu.StartReading();
                m_curState = State.QUESTS_MENU;
            }
            else
            {
                ReadJournal();
            }
        }

        internal void OnQuestAbandoned(Hearthstone.Progression.QuestTile questTile)
        {
            AccessibilityMgr.ShowUI(this); // Make it so we can output while the alert popup disappears
            if (RefreshMenuAfterAbandonIfNeeded(m_dailyQuests, questTile) && m_dailyQuests.Count == 0)
            {
                ReadJournal();
                return;
            }
            else if (RefreshMenuAfterAbandonIfNeeded(m_weeklyQuests, questTile) && m_weeklyQuests.Count == 0)
            {
                ReadJournal();
                return;
            }

            RereadQuestsAfterInteract();
        }

        private bool RefreshMenuAfterAbandonIfNeeded(AccessibleListOfItems<AccessibleQuest> quests, Hearthstone.Progression.QuestTile abandonedQuest)
        {
            if (quests == null)
            {
                return false;
            }

            var questsBeforeAbandon = quests.Items;

            var accessibleAbandonedQuest = questsBeforeAbandon.Find(q => q.GetQuestTile() == abandonedQuest);

            if (accessibleAbandonedQuest != null)
            {
                quests.RemoveItem(accessibleAbandonedQuest);
                return true;
            }

            return false;
        }

        internal void OnQuestAbandonCancel()
        {
            AccessibilityMgr.ShowUI(this); // Make it so we can output while the alert popup disappears
            RereadQuestsAfterInteract();
        }

        private void RereadQuestsAfterInteract()
        {
            if (m_curState == State.READING_DAILY_QUESTS)
            {
                m_dailyQuests.StartReading();
            }
            else if (m_curState == State.READING_WEEKLY_QUESTS)
            {
                m_weeklyQuests.StartReading();
            }
            else if (m_curState == State.EVENT_QUESTS)
            {
                m_eventQuests.StartReading();
            }
        }

        #endregion

        private GameObject GetJournalInnerTrayManager()
        {
            return HearthstoneAccess.Fallbacks.ScenePath("journal", m_JournalWidget.transform, "Root/JournalInnerTrayManager/JournalInnerTrayManager").gameObject;
        }

        private GameObject GetButtonManager()
        {
            return HearthstoneAccess.Fallbacks.ScenePath("journal", m_JournalWidget.transform, "Root/ButtonManager").gameObject;
        }

        private void CloseJournal()
        {
            m_JournalWidget.TriggerEvent("HIDE");
        }

        #region eventTab

        private void ReadEventTab(bool delay = true)
        {
            SpecialEventDataModel dataModel = SpecialEventManager.Get().GetEventDataModelForCurrentEvent();
            m_curState = State.VIEWING_EVENT;
            Transform t = HearthstoneAccess.Fallbacks.ScenePath("journal event", OverlayUI.Get().transform, "UICanvasHeightScale/Center/ClosedEnvelopeParent Popup Bone/ClosedEnvelopeParent/ClosedEnvelope/ClosedEnvelope/Clickable");
            if (t == null) eventMainMenu(dataModel);
            else
            {
                PegUIElement letter = t.GetComponent<PegUIElement>();
                if (letter != null)
                {
                    for (int x = 0; x < 6; x++)
                    { // you have to try to click repeatedly until it works, 6 is usually enough times
                        letter.TriggerRelease();
                        letter.TriggerPress();
                    }
                    OverlayUI.Get().StartCoroutine(ReadOpenLetter(dataModel, letter));
                }
                else
                {
                    eventMainMenu(dataModel);
                }
            }
        }
        private IEnumerator ReadOpenLetter(SpecialEventDataModel dataModel, PegUIElement oldLetter)
        {
            // The letter takes a moment to open; wait for it in real seconds (game seconds go by faster when the
            // animations are sped up), for up to 5 seconds
            Transform letterTransform = null;
            float waited = 0f;
            while (waited < 5f)
            {
                yield return new WaitForSecondsRealtime(0.25f);
                waited += 0.25f;
                letterTransform = HearthstoneAccess.Fallbacks.ScenePath("journal event", OverlayUI.Get()?.transform, "UICanvasHeightScale/Center/LetterContentsParent Popup Bone/LetterContentsParent/LetterContents/EventLetterContents");
                if (letterTransform != null && letterTransform.gameObject.activeInHierarchy && waited >= 1f)
                {
                    break;
                }
            }
            if (letterTransform != null)
            {
                GameObject letter = letterTransform.gameObject;
                var said = new List<string>();
                foreach (UberText t in letter.GetComponentsInChildren<UberText>())
                {
                    if (t != null && !string.IsNullOrEmpty(t.Text))
                    {
                        var line = GameStrings.Format(t.Text);
                        said.Add(line);
                        AccessibilityMgr.Output(null, line);
                    }
                }
                // Roadmap Phase 6, log only: the letter's texts beside the titles and texts bound to its widgets
                HearthstoneAccess.Beside.CompareSets("journal", "event letter", said, () => HearthstoneAccess.MenuData.WidgetWords(letter));
                yield return new WaitForSecondsRealtime(0.7f);
                foreach (PegUIElement b in letter.GetComponentsInChildren<PegUIElement>())
                {
                    for (var i = 0; i < 5; i++)
                    {
                        b.TriggerRelease();
                        b.TriggerPress();
                    }
                }
            }
            eventMainMenu(dataModel);
        }
        private void eventMainMenu(SpecialEventDataModel dataModel)
        {
            m_eventMenu = new AccessibleMenu(this, dataModel.Name, ReadJournal);
            if (dataModel.ChooseTrackPrompt != "" && dataModel.ActiveTrackId == 0)
            {
                m_eventMenu.AddOption(dataModel.ChooseTrackPrompt, () => ChooseEventTrack(dataModel.RewardTracks, dataModel.ChooseTrackPrompt));
            }
            else
            {
                m_eventMenu.AddOption(GameStrings.Get("GLUE_PROGRESSION_QUESTS_TITLE"), () => ReadEventQuests());
                m_eventMenu.AddOption(GameStrings.Get("GLUE_PROGRESSION_REWARDS_TITLE"), ReadRewardsTrack);
            }
            m_eventMenu.StartReading();

        }
        private void ChooseEventTrack(DataModelList<int> trackList, string prompt)
        {
            m_curState = State.CHOOSING_EVENT_REWARD_TRACK;
            List<int> tracks = trackList.ToList<int>();
            m_chooseRewardTrackMenu = new AccessibleHorizontalMenu<AccessibleMultilineText>(this, prompt, null);
            foreach (int track in tracks)
            {
                List<string> lines = new List<string>();
                EventRewardTrackDbfRecord eventRewardTrack = GameDbf.EventRewardTrack.GetRecord(track);
                RewardTrackDbfRecord rewardTrack = GameDbf.RewardTrack.GetRecord(track);
                if (rewardTrack == null) continue;
                lines.Add(rewardTrack.Name.GetString());
                foreach (RewardTrackLevelDbfRecord level in rewardTrack.Levels)
                {
                    string rewardDesc = "";
                    if (level.FreeRewardListRecord != null) rewardDesc = LocalizationUtils.Format(LocalizationKey.ACCESSIBILITY_JOURNAL_EVENT_REWARD_TRACK_DESC, level.FreeRewardListRecord.Description.GetString());
                    lines.Add(LocalizationUtils.Format(LocalizationKey.ACCESSIBILITY_JOURNAL_EVENT_REWARD_TRACK_PREVIEW, level.Level, level.XpNeeded) + rewardDesc);
                }

                AccessibleMultilineText item = new AccessibleMultilineText(this, lines);
                m_chooseRewardTrackMenu.AddOption(item, () => SelectTrack(track));

            }
            m_chooseRewardTrackMenu.StartReading();
        }

        public void SelectTrack(int id)
        {
            RewardTrackManager rewardTrackManager = RewardTrackManager.Get();
            if (rewardTrackManager == null)
            {
                Debug.LogError("[Journal] Attempting to activate a reward track without a valid RewardTrackManager.");
                return;
            }
            rewardTrackManager.SetActiveEventRewardTrack(id);
            ReadJournal();

        }

        private void ReadEventQuests()
        {
            var tiles = new List<Hearthstone.Progression.QuestTile>();
            var innerTrayManager = GetJournalInnerTrayManager();
            var questList = innerTrayManager != null ? HearthstoneAccess.Fallbacks.ScenePath("journal event", innerTrayManager.transform, "Root/EventTab/EventTab/Root/Event/Quests") : null;
            if (questList != null)
            {
                tiles = GetQuestTiles(questList.gameObject);
            }
            if (tiles.Count == 0)
            {
                // The event tab is laid out differently this time: take every event quest showing in it
                var eventTab = innerTrayManager != null ? HearthstoneAccess.Fallbacks.ScenePath("journal event", innerTrayManager.transform, "Root/EventTab") : null;
                var searchRoot = eventTab != null ? eventTab.gameObject : (m_JournalWidget != null ? m_JournalWidget.gameObject : null);
                if (searchRoot != null)
                {
                    foreach (var tile in searchRoot.GetComponentsInChildren<Hearthstone.Progression.QuestTile>(false))
                    {
                        var data = tile.GetQuestDataModel();
                        if (data != null && data.QuestId > 0 && !tiles.Contains(tile))
                        {
                            tiles.Add(tile);
                        }
                    }
                }
            }
            m_eventQuests = new AccessibleListOfItems<AccessibleQuest>(this, CreateQuestsFromQuestTiles(tiles));
            m_eventQuests.SetGoBackAction(() => ReadEventTab(false));
            m_curState = State.EVENT_QUESTS;
            if (tiles.Count == 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_QUEST_LOG_NO_QUESTS));
                ReadEventTab(false);
                return;
            }
            m_eventQuests.StartReading();
        }

        #endregion
        // Rewrite fix (player, 13 December 2026: "the battlegrounds rewards track broke"; log: Claim 3 rewards, Enter,
        // then silence and every key ignored until the journal was closed). While a claim waits for the game's answer
        // (the reward scroll, then OnTrackRewardAckd) the journal took no keys, and nothing ended the wait if the game
        // refused the claim (RewardTrack.ClaimReward returning false: already pending, not owned, level not reached) or
        // never answered. Now a refusal goes straight back to the track, and a key pressed after 3 seconds with no answer
        // says so and goes back too.
        private float m_claimStartedAt;

        private void StartClaim(bool sent, int level, PegasusShared.RewardTrackPaidType paidType)
        {
            m_claimStartedAt = Time.realtimeSinceStartup;
            AccessibilityUtils.LogDebug($"rewards track: claiming level {level} ({paidType}): {(sent ? "sent" : "refused by the game")}, claims pending={GetRewardTrack().IsRewardClaimPending}");
            if (!sent)
            {
                EndClaimWithoutAnswer();
            }
        }

        private void EndClaimWithoutAnswer()
        {
            AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_REWARDS_TRACK_CLAIM_NO_ANSWER", "The game didn't hand out that reward. Try claiming again."));
            if (m_curState == State.CLAIMING_EVENT_REWARD)
            {
                m_curState = State.VIEWING_EVENT;
            }
            ReadRewardsTrack();
        }

        public void HandleAccessibleInput()
        {
            if ((m_curState == State.CLAIMING_REWARD || m_curState == State.CLAIMING_EVENT_REWARD) && Input.anyKeyDown
                && Time.realtimeSinceStartup - m_claimStartedAt > 3f)
            {
                AccessibilityUtils.LogDebug($"rewards track: no answer to the claim after {Time.realtimeSinceStartup - m_claimStartedAt:0.0} s");
                EndClaimWithoutAnswer();
                return;
            }
            if ((m_curState == State.READING_DAILY_QUESTS || m_curState == State.READING_WEEKLY_QUESTS) && AccessibleKey.BACK.IsPressed())
            {
                // Everything else are menus so they handle their own BACKs
                {
                    ReadQuestsOrJournal();
                    return;
                }
            }

            if (m_curState == State.MAIN_MENU)
            {
                m_mainMenu?.HandleAccessibleInput();
            }
            else if (m_curState == State.EVENT_QUESTS)
            {
                m_eventQuests?.HandleAccessibleInput();
            }
            else if (m_curState == State.VIEWING_EVENT)
            {
                m_eventMenu?.HandleAccessibleInput();
            }
            else if (m_curState == State.CHOOSING_EVENT_REWARD_TRACK)
            {
                m_chooseRewardTrackMenu?.HandleAccessibleInput();
            }
            else if (m_curState == State.READING_DAILY_QUESTS)
            {
                m_dailyQuests?.HandleAccessibleInput();
            }
            else if (m_curState == State.READING_WEEKLY_QUESTS)
            {
                m_weeklyQuests?.HandleAccessibleInput();
            }
            else if (m_curState == State.QUESTS_MENU)
            {
                m_questsMenu?.HandleAccessibleInput();
            }
            else if (m_curState == State.REWARDS_TRACK_MENU || m_curState == State.EVENT_REWARD_TRACK)
            {
                m_rewardsTrackMenu?.HandleAccessibleInput();
            }
            else if (m_curState == State.ACHIEVEMENT_CATEGORY_MENU)
            {
                m_achievementTabSelectorMenu?.HandleAccessibleInput();
                return;
            }
            else if (m_curState == State.ACHIEVEMENT_SUBCATEGORY_MENU)
            {
                m_achievementSubcategoryMenu?.HandleAccessibleInput();
                return;
            }
            else if (m_curState == State.ACHIEVEMENT_LIST)
            {
                m_achievementListMenu?.HandleAccessibleInput();
                if (AccessibleKey.READ_NEXT_PAGE.IsPressed())
                {
                    m_achievementListMenu?.ReadNextItem(m_achievementListMenu.Count / 10);
                }
                else if (AccessibleKey.READ_PREV_PAGE.IsPressed())
                {
                    m_achievementListMenu?.ReadNextItem(m_achievementListMenu.Count / -10);
                }
                else if (AccessibleKey.CONFIRM.IsPressed() && m_achievementListMenu.GetItemBeingReadIndex() >= 0 && m_achievementListMenu.GetItemBeingReadIndex() < m_achievementListMenu.Count)
                {
                    ClaimAchievement(m_currentAchievementList[m_achievementListMenu.GetItemBeingReadIndex()].ID);
                }
                return;
            }
            else if (m_curState == State.CHOOSING_REWARD)
            {
                if (AccessibleKey.CONFIRM.IsPressed())
                {
                    if (m_chooseOneRewards.GetItemBeingRead().GetDataModel().ItemType == RewardItemType.DECK)
                    {
                        SetupDeckRewardForBrowsing(m_chooseOneRewards.GetItemBeingRead());
                        return;
                    }
                    if (m_achievementChooseOne) ClaimAchievementChooseOneReward(m_currentAchievement, m_chooseOneRewards.GetItemBeingRead());
                    else ClaimChooseOneReward(m_chooseOneRewards.GetItemBeingRead());
                    return;
                }
                m_chooseOneRewards?.HandleAccessibleInput();
                return;
            }
            else if (m_curState == State.BROWSING_CHOOSE_ONE_DECK_REWARD)
            {
                if (AccessibleKey.CONFIRM.IsPressed())
                {
                    AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.UI_REWARDS_TRACK_DECK_CHOICE_CONFIRMATION_PROMPT, AccessibleKey.CONFIRM, AccessibleKey.BACK));
                    m_curState = State.CONFIRMING_DECK_CHOICE;
                }
                else if (AccessibleKey.BACK.IsPressed())
                {
                    m_curState = State.CHOOSING_REWARD;
                    m_chooseOneRewards.StartReading();
                }
                else
                {
                    m_curDeck?.HandleAccessibleInput();
                }
            }
            else if (m_curState == State.CONFIRMING_DECK_CHOICE)
            {
                if (AccessibleKey.CONFIRM.IsPressed())
                {
                    ClaimChooseOneReward(m_chooseOneRewards.GetItemBeingRead());
                }
                else if (AccessibleKey.BACK.IsPressed())
                {
                    m_curState = State.BROWSING_CHOOSE_ONE_DECK_REWARD;
                    m_curDeck.StartReading();
                }
            }
        }

        public string GetAccessibleHelp()
        {
            if (m_curState == State.LOADING)
            {
                return LocalizedText.GLOBAL_LOADING;
            }
            else if (m_curState == State.MAIN_MENU)
            {
                return m_mainMenu?.GetHelp();
            }
            else if (m_curState == State.EVENT_QUESTS)
            {
                return m_eventQuests?.GetHelp(true);
            }
            else if (m_curState == State.VIEWING_EVENT)
            {
                return m_eventMenu?.GetHelp();
            }
            else if (m_curState == State.CHOOSING_EVENT_REWARD_TRACK)
            {
                return m_chooseRewardTrackMenu?.GetHelp();
            }
            else if (m_curState == State.READING_DAILY_QUESTS || m_curState == State.READING_WEEKLY_QUESTS)
            {
                return LocalizationUtils.Get(LocalizationKey.UI_QUEST_NOTIFICATION_POPUP_HELP);
            }
            else if (m_curState == State.READING_WEEKLY_QUESTS)
            {
                return m_weeklyQuests?.GetHelp(true);
            }
            else if (m_curState == State.QUESTS_MENU)
            {
                return m_questsMenu?.GetHelp();
            }
            else if (m_curState == State.REWARDS_TRACK_MENU)
            {
                return m_rewardsTrackMenu?.GetHelp();
            }
            else if (m_curState == State.ACHIEVEMENT_CATEGORY_MENU)
            {
                return m_achievementTabSelectorMenu?.GetHelp();
            }
            else if (m_curState == State.ACHIEVEMENT_SUBCATEGORY_MENU)
            {
                return m_achievementSubcategoryMenu?.GetHelp();
            }
            else if (m_curState == State.VIEWING_ACHIEVEMENT)
            {
                return m_achievementViewer?.GetHelp();
            }
            else if (m_curState == State.ACHIEVEMENT_LIST)
            {
                return AccessibleSpeech.MENU_ACHIEVEMENT_HELP;
            }
            else if (m_curState == State.CHOOSING_REWARD)
            {
                return m_chooseOneRewards.GetHelp(false);
            }
            else if (m_curState == State.BROWSING_CHOOSE_ONE_DECK_REWARD)
            {
                return LocalizationUtils.Format(LocalizationKey.UI_REWARDS_TRACK_BROWSE_DECK_HELP, AccessibleKey.CONFIRM, AccessibleKey.BACK);
            }
            else if (m_curState == State.CONFIRMING_DECK_CHOICE)
            {
                return LocalizationUtils.Format(LocalizationKey.UI_REWARDS_TRACK_DECK_CHOICE_CONFIRMATION_PROMPT, AccessibleKey.CONFIRM, AccessibleKey.BACK);
            }

            return "";
        }

        #region Rewards Track
        private void ReadRewardsTrack()
        {
            var numRewards = GetUnclaimedRewardsCount();
            Action backAction=ReadJournal;
if (m_rewardTrackType == Assets.Global.RewardTrackType.BATTLEGROUNDS) backAction=CloseJournal;
            m_rewardsTrackMenu = new AccessibleMenu(this, "", backAction);

            m_rewardsTrackMenu.AddOption(LocalizationUtils.Format(LocalizationKey.UI_REWARDS_TRACK_CLAIM_REWARDS, numRewards), ClaimRewardsTrackRewards);
            m_rewardsTrackMenu.AddOption(LocalizationUtils.Get(LocalizationKey.UI_REWARDS_TRACK_READ_LEVEL), ReadRewardsTrackLevel);

            m_rewardsTrackMenu.StartReading();
            if (m_curState == State.VIEWING_EVENT) m_curState = State.EVENT_REWARD_TRACK;
            else m_curState = State.REWARDS_TRACK_MENU;
        }

        private int GetCurrentTrackLevel()
        {
            if (AccessibleRewardsTrackTestingUtils.IsMockingRewardsTrack())
            {
                return AccessibleRewardsTrackTestingUtils.GetCurrentTrackLevel();
            }

            return GetRewardTrack().TrackDataModel.Level;
        }

        private int GetCurrentTrackXp()
        {
            return GetRewardTrack().TrackDataModel.Xp;
        }

        private int GetCurrentTrackXpNeeded()
        {
            return GetRewardTrack().TrackDataModel.XpNeeded;
        }

        private int GetCurrentTrackId()
        {
            if (AccessibleRewardsTrackTestingUtils.IsMockingRewardsTrack())
            {
                return AccessibleRewardsTrackTestingUtils.GetCurrentTrackId();
            }

            return GetRewardTrack().TrackDataModel.RewardTrackId;
        }

        private List<RewardTrackLevelDbfRecord> GetUnclaimedRewards()
        {
            var ret = new List<RewardTrackLevelDbfRecord>();

            int trackLevel = GetCurrentTrackLevel();
            int trackId = GetCurrentTrackId();
            int levelCap = Math.Max(GetRewardTrack().RewardTrackAsset.LevelCapSoft, GetRewardTrack().RewardTrackAsset.Levels.Count());
            foreach (var record in GetRewardTrack().RewardTrackAsset.Levels)
            {
                if (trackId == record.RewardTrackId && record.Level <= trackLevel && record.Level <= levelCap && GetRewardTrack().HasUnclaimedRewardsForLevel(record))
                {
                    ret.Add(record);
                }
            }

            ret.Sort((a, b) => a.Level - b.Level);

            return ret;
        }

        #endregion
        private void ClaimRewardsTrackRewards()
        {
            var unclaimedRewards = GetUnclaimedRewards();

            if (unclaimedRewards.Count == 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_REWARDS_TRACK_CLAIM_REWARDS_NO_REWARDS));
            }
            else
            {
                ClaimNextTrackReward();
            }
        }

        private void ClaimNextTrackReward()
        {
            var unclaimedRewards = GetUnclaimedRewards();

            if (unclaimedRewards.Count == 0)
            {
                return;
            }
            else
            {
                var nextReward = unclaimedRewards[0];
                var nextRewardLevel = nextReward.Level;
                var rewardState = GetRewardTrack().GetPlayerRewardTrackLevelState(nextRewardLevel);

                RewardTrackPaidType? paidType = null;
                foreach (var tier in ProgressUtils.AllValidRewardTrackPaidType)
                {
                    if (GetRewardTrack().HasUnclaimedRewardsForTier(nextReward, rewardState, tier))
                    {
                        paidType = tier;
                        break;
                        }
                }

                if (IsChooseOneReward(nextReward, paidType.Value))
                {
                    ReadChooseOneRewards(nextReward, paidType.Value);
                }
                else
                {
                    if (m_curState == State.EVENT_REWARD_TRACK) m_curState = State.CLAIMING_EVENT_REWARD;
                    else m_curState = State.CLAIMING_REWARD;
                    StartClaim(GetRewardTrack().ClaimReward(GetRewardTrack().RewardTrackId, nextReward.Level, paidType.Value), nextReward.Level, paidType.Value);
                }
            }
        }

        private AccessibleListOfItems<AccessibleRewardItemDataModel> m_chooseOneRewards;
        private AccessibleListOfItems<AccessibleEditingDeckCard> m_curDeck;

        private void ReadChooseOneRewards(RewardTrackLevelDbfRecord record, RewardTrackPaidType paidType)
        {
            var dbfRecord = ProgressUtils.GetRewardListRecord(record, paidType);
            m_achievementChooseOne = false;
            if (dbfRecord == null)
            {
                AccessibilityUtils.LogFatalError($"ReadChooseOneRewards() reached null dbfRecord: record.RewardTrackId={record.RewardTrackId} record.ID={record.ID} paidType={paidType}");
                return;
            }

            if (!dbfRecord.ChooseOne)
            {
                AccessibilityUtils.LogFatalError($"ReadChooseOneRewards() reached a non-choose one dbfRecord: record.RewardTrackId={record.RewardTrackId} record.ID={record.ID} paidType={paidType}");
                return;
            }
            ReadChooseOneRewards(dbfRecord);
        }

        private void ReadChooseOneRewards(RewardListDbfRecord record)
        {
            if (!record.ChooseOne)
            {
                return;
            }

            var choices = record.RewardItems;
            var isHeroSkinChoice = true;
            var isDeckChoice = true;
            foreach (var choice in choices)
            {
                if (choice.RewardType != Assets.RewardItem.RewardType.HERO_SKIN)
                {
                    isHeroSkinChoice = false;
                }
                if (choice.RewardType != Assets.RewardItem.RewardType.DECK)
                {
                    isDeckChoice = false;
                }
            }

            string menuTitle;
            if (isHeroSkinChoice)
            {
                menuTitle = GameStrings.Get("GLUE_PROGRESSION_REWARD_TRACK_POPUP_SKIN_CHOICE_TITLE");
            }
            else if (isDeckChoice)
            {
                menuTitle = GameStrings.Get("GLUE_STORE_SELLABLEDECKS_CHOOSE_A_DECK");
            }
            else
            {
                menuTitle = GameStrings.Get("GAMEPLAY_CHOOSE_ONE");
            }
            AccessibilityMgr.Output(this, menuTitle, true);

            var accessibleRewards = new List<AccessibleRewardItemDataModel>();

            foreach (var choice in choices)
            {
                // Note: subsets may return more than 1 but this seems very unlikely to ever happen since choose one is just hero skins or decks
                var rewardsItems = RewardFactory.CreateRewardItemDataModel(choice);
                var rewardItem = rewardsItems[0];
                if (isHeroSkinChoice && CollectionManager.Get().IsCardOwned(GameUtils.TranslateDbIdToCardId(GameDbf.RewardItem.GetRecord(rewardItem.AssetId).CardRecord.ID)))
                {
                    continue;
                }
                accessibleRewards.Add(new AccessibleRewardItemDataModel(this, rewardsItems[0], false));
            }

            if (accessibleRewards.Count == 0)
            {
                return;
            }

            m_chooseOneRewards = new AccessibleListOfItems<AccessibleRewardItemDataModel>(this, accessibleRewards);
            m_chooseOneRewards.StartReading();
            m_curState = State.CHOOSING_REWARD;
        }

        private void SetupDeckRewardForBrowsing(AccessibleRewardItemDataModel accessibleReward)
        {
            var reward = accessibleReward.GetDataModel();
            if (reward.ItemType != RewardItemType.DECK)
            {
                AccessibilityUtils.LogFatalError("SetupDeckRewardForBrowsing was called with a reward that is not a deck!");
                return;
            }
            var templateRecord = GameDbf.DeckTemplate.GetRecord(reward.DeckTemplateId);
            var deck = CollectionManager.Get().GetTemplateDeck(templateRecord.DeckId);
            var collectionDeck = new CollectionDeck();
            collectionDeck.FillFromTemplateDeck(deck);
            var accessibleCards = collectionDeck.GetSlots().Select((slot) => new AccessibleEditingDeckCard(this, slot, false)).ToList();
            m_curDeck = new AccessibleListOfItems<AccessibleEditingDeckCard>(this, accessibleCards);
            m_curState = State.BROWSING_CHOOSE_ONE_DECK_REWARD;
            m_curDeck.StartReading();
        }

        private void ClaimChooseOneReward(AccessibleRewardItemDataModel chosen)
        {
            var unclaimedRewards = GetUnclaimedRewards();

            if (unclaimedRewards.Count == 0)
            {
                AccessibilityUtils.LogFatalError("ClaimChooseOneReward reached invalid state: unclaimedRewards was empty");
                return;
            }
            else
            {
                var nextReward = unclaimedRewards[0];
                var nextRewardLevel = nextReward.Level;
                var rewardState = GetRewardTrack().GetPlayerRewardTrackLevelState(nextRewardLevel);
                RewardTrackPaidType? paidType = null;
                foreach (var tier in ProgressUtils.AllValidRewardTrackPaidType)
                {
                    if (GetRewardTrack().HasUnclaimedRewardsForTier(nextReward, rewardState, tier))
                    {
                        paidType = tier;
                        break;
                        }
                }

                if (IsChooseOneReward(nextReward, paidType.Value))
                {
                    m_curState = State.CLAIMING_REWARD;
                    StartClaim(GetRewardTrack().ClaimReward(nextReward.RewardTrackId, nextReward.Level, paidType.Value, chosen.GetDataModel().AssetId), nextReward.Level, paidType.Value);
                }
                else
                {
                    AccessibilityUtils.LogFatalError($"ClaimChooseOneReward reached invalid state: reward was not choose one. trackId={nextReward.RewardTrackId} trackLevel={nextReward.Level} paidType={paidType}");
                    return;
                }
            }
        }

        private bool IsChooseOneReward(RewardTrackLevelDbfRecord record, RewardTrackPaidType paidType)
        {
            var dbfRecord = ProgressUtils.GetRewardListRecord(record, paidType);

            if (dbfRecord == null)
            {
                return false;
            }

            return dbfRecord.ChooseOne;
        }

        private int GetUnclaimedRewardsCount()
        {
            var ret = 0;

            var unclaimedRewards = GetUnclaimedRewards();

            foreach (var unclaimedReward in unclaimedRewards)
            {
            foreach (var tier in ProgressUtils.AllValidRewardTrackPaidType)
            {
                var rewardState = GetRewardTrack().GetPlayerRewardTrackLevelState(unclaimedReward.Level);
                if (GetRewardTrack().HasUnclaimedRewardsForTier(unclaimedReward, rewardState, tier))
                {
                    ret++;
                    }
                }
            }

            return ret;
        }

        internal void OnTrackRewardAckd(int rewardTrackId, int level, RewardTrackPaidType paidType)
        {
            if (m_curState == State.CLAIMING_REWARD)
            {
                ReadRewardsTrack();
            }
            else if (m_curState == State.CLAIMING_EVENT_REWARD)
            {
                m_curState = State.VIEWING_EVENT;
                ReadRewardsTrack();
            }

        }

        private void ReadRewardsTrackLevel()
        {
            AccessibilityMgr.Output(this, $"{GetCurrentTrackLevel()}");
            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.UI_REWARDS_TRACK_XP_PROGRESS, GetCurrentTrackXp(), GetCurrentTrackXpNeeded()));
        }

        private RewardTrack GetRewardTrack()
        {
            if (m_curState == State.VIEWING_EVENT || m_curState == State.EVENT_REWARD_TRACK || m_curState == State.CLAIMING_EVENT_REWARD) return RewardTrackManager.Get().GetCurrentEventRewardTrack();
            return RewardTrackManager.Get().GetRewardTrack(m_rewardTrackType);
        }


        #region achievements
        private void ReadAchievementCats()
        {
            m_curState = State.ACHIEVEMENT_CATEGORY_MENU;
            if (m_achievementTabSelectorMenu == null)
            {
                m_achievementTabSelectorMenu = new AccessibleMenu(this, LocalizationUtils.Get(LocalizationKey.ACHIEVEMENT_CATEGORY_TITLE), () => ReadJournal());
                DataModelList<AchievementCategoryDataModel> cats = AchievementManager.Get().Categories.Categories;
                m_achievementTabSelectorMenu.AddOption(LocalizationUtils.Get(LocalizationKey.ACHIEVEMENT_CATEGORY_RECENT), ReadRecentAchievements);
                for (int i = 0; i < cats.Count; i++)
                {
                    var cat = cats[i];
                    m_achievementTabSelectorMenu.AddOption(LocalizationUtils.Format(LocalizationKey.ACHIEVEMENT_CATEGORY_ITEM, cats[i].Name, cats[i].Stats.Points, cats[i].Stats.AvailablePoints, cats[i].Stats.CompletionPercentage, cats[i].Stats.CompletedAchievements, cats[i].Stats.TotalAchievements), () => ReadAchievementCategory(cat));
                }
                m_achievementTabSelectorMenu.StartReading();
            }
            else
            {
                m_achievementTabSelectorMenu.StartReading(false);
            }
        }

        private void ReadRecentAchievements()
        {
            DataModelList<AchievementDataModel> allAchs = AchievementManager.Get().GetRecentlyCompletedAchievements().GetCurrentSortedAchievements()
                .SortByStatusThenClaimedDate()
                .Take(5)
                .ToDataModelList(); ;
            DataModelList<AchievementDataModel> recentAchieves = new DataModelList<AchievementDataModel>();
            m_currentCategory = null;
            m_currentSubcategory = null;
            for (int x = 0; x < allAchs.Count; x++)
            {
                recentAchieves.Add(allAchs[x]);
            }
            ReadAchievementList(recentAchieves, ReadAchievementCats);
        }
        private AchievementCategoryDataModel m_currentCategory;
        private AchievementSubcategoryDataModel m_currentSubcategory;
        private void ReadAchievementCategory(AchievementCategoryDataModel data)
        {
            AchievementManager.Get().SelectCategory(data);
            m_currentCategory = data;
            m_curState = State.ACHIEVEMENT_SUBCATEGORY_MENU;
            m_achievementSubcategoryMenu = new AccessibleMenu(this, data.Name, () => ReadAchievementCats());
            DataModelList<AchievementSubcategoryDataModel> cats = data.Subcategories.Subcategories;
            for (int i = 0; i < cats.Count; i++)
            {
                var cat = cats[i];
                m_achievementSubcategoryMenu.AddOption(LocalizationUtils.Format(LocalizationKey.ACHIEVEMENT_CATEGORY_ITEM, cats[i].Name, cats[i].Stats.Points, cats[i].Stats.AvailablePoints, cats[i].Stats.CompletionPercentage, cats[i].Stats.CompletedAchievements, cats[i].Stats.TotalAchievements), () => ReadAchievementSubcategory(cat));
            }
            m_achievementSubcategoryMenu.StartReading();

        }

        private void ReadAchievementSubcategory(AchievementSubcategoryDataModel data)
        {
            AchievementManager.Get().SelectSubcategory(data);
            DataModelList<AchievementSectionDataModel> sections = data.Sections.Sections;
            DataModelList<AchievementDataModel> achieves = new DataModelList<AchievementDataModel>();
            m_currentSubcategory = data;
            for (int i = 0; i < sections.Count; i++)
            {
                for (int j = 0; j < sections[i].Achievements.Achievements.Count; j++)
                {
                    achieves.Add(sections[i].Achievements.Achievements[j]);
                }
            }
            ReadAchievementList(achieves, () => ReadAchievementCategory(m_currentCategory));
        }
        DataModelList<AchievementDataModel> m_currentAchievementList = null;
        private void ReadAchievementList(DataModelList<AchievementDataModel> achievements, Action goBackAction, bool onlyIncompleteAchievements = false)
        {
            m_curState = State.ACHIEVEMENT_LIST;
            List<AccessibleMultilineText> items = new List<AccessibleMultilineText>();
            DataModelList<AchievementDataModel> achievementsCopy = new DataModelList<AchievementDataModel>();
            if (onlyIncompleteAchievements)
            {
                for (int i = 0; i < achievements.Count; i++)
                {
                    if (achievements[i].CompletionDate == "")
                    {
                        achievementsCopy.Add(achievements[i]);
                    }
                }
                AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.ACHIEVEMENT_SHOWING_INCOMPLETE, achievementsCopy.Count, achievements.Count));
            }
            else achievementsCopy = achievements;
            m_currentAchievementList = achievementsCopy;
            for (int i = 0; i < achievementsCopy.Count; i++)
            {
                List<string> lines = new List<string>();
                AchievementDataModel ach = achievementsCopy[i];
                lines.Add(ach.Name);
                if (!ProgressUtils.IsAchievementClaimed(ach.Status) && ach.CompletionDate != "") lines.Add(LocalizationUtils.Get(LocalizationKey.ACHIEVEMENT_CLAIMABLE));
                if (ach.MaxTier > 1) lines.Add(LocalizationUtils.Format(LocalizationKey.ACHIEVEMENT_VIEW_TIER, ach.Tier, ach.MaxTier));
                lines.Add(ach.Description);
                if (ach.Quota > 1) lines.Add(LocalizationUtils.Format(LocalizationKey.ACHIEVEMENT_VIEW_PROGRESS, ach.Progress, ach.Quota));
                if (ach.RewardSummary != "") lines.Add(ach.RewardSummary);
                if (ach.CompletionDate != "") lines.Add(ach.CompletionDate);
                items.Add(new AccessibleMultilineText(this, lines));
            }
            m_achievementListMenu = new AccessibleListOfItems<AccessibleMultilineText>(this, items);
            m_achievementListMenu.TabAction = () => ReadAchievementList(achievements, goBackAction, !onlyIncompleteAchievements);
            m_achievementListMenu.SetGoBackAction(goBackAction);
            m_achievementListMenu.StartReading();
        }

        private void ViewAchievement(AchievementDataModel ach)
        {
        }
        private bool m_achievementChooseOne = false;
        private int m_currentAchievement = 0;
        private void ClaimAchievement(int id)
        {
            m_currentAchievement = id;
            RewardListDbfRecord rewardList = GameDbf.Achievement.GetRecord(id).RewardListRecord;
            if (AchievementManager.Get().ClaimAchievementReward(id, 0))
            {
                if (rewardList != null && rewardList.ChooseOne)
                {
                    m_achievementChooseOne = true;
                    ReadChooseOneRewards(rewardList);
                }
                else AchievementManager.Get().ShowNextReward(OnAchievementClaimed);
            }
        }
        private void ClaimAchievementChooseOneReward(int achievementId, AccessibleRewardItemDataModel data)
        {
            Network.Get().ClaimAchievementReward(achievementId, data.GetDataModel().AssetId);
            OnAchievementClaimed();
        }

        internal void OnAchievementClaimed()
        {
            if (m_currentSubcategory == null) ReadRecentAchievements();
            //else ReadAchievementSubcategory(m_currentSubcategory);

        }
        private void GoBackToAchievementList()
        {
            m_curState = State.ACHIEVEMENT_LIST;
            m_achievementViewer = null;
            //m_achievementListMenu.StartReading(false);
        }
        #endregion
    }
}
