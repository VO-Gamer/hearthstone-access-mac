using System;
using System.Collections.Generic;
using Hearthstone.DataModels;
using Hearthstone.UI;
using PegasusShared;
using Assets;

// Build 54's accessibility block from AdventureBookPageDisplay (book adventures such as Book of Heroes: the chapter and
// mission menus), moved into its own class beside the game object. The code is build 54's; the game's private members
// it used are read through the properties at the top. ClassicAdventure.cs drives it.
namespace Accessibility
{
    internal class AccessibleAdventureBookPageDisplay : AccessibleScreen
    {
        private static readonly Dictionary<AdventureBookPageDisplay, AccessibleAdventureBookPageDisplay> s_pages = new Dictionary<AdventureBookPageDisplay, AccessibleAdventureBookPageDisplay>();

        internal static AccessibleAdventureBookPageDisplay For(AdventureBookPageDisplay target)
        {
            if (target == null)
            {
                return null;
            }
            foreach (var dead in new List<AdventureBookPageDisplay>(s_pages.Keys))
            {
                if (dead == null)
                {
                    s_pages.Remove(dead);
                }
            }
            if (!s_pages.TryGetValue(target, out var page))
            {
                page = new AccessibleAdventureBookPageDisplay { m_target = target };
                s_pages[target] = page;
            }
            return page;
        }

        internal static IEnumerable<AccessibleAdventureBookPageDisplay> All => s_pages.Values;

        private AdventureBookPageDisplay m_target;

        internal AdventureBookPageDisplay Target => m_target;

        private AdventureBookPageDataModel m_pageDataModel => m_target.Field<AdventureBookPageDataModel>("m_pageDataModel");
        // m_chapterButtonClickablesNameMap (the game's Map<string, Clickable>), in its own order
        private List<KeyValuePair<string, Clickable>> ChapterButtons
        {
            get
            {
                var buttons = new List<KeyValuePair<string, Clickable>>();
                var map = m_target.Field<object>("m_chapterButtonClickablesNameMap");
                if (map?.GetType().GetProperty("Keys")?.GetValue(map) is System.Collections.IEnumerable keys)
                {
                    foreach (var key in keys)
                    {
                        buttons.Add(new KeyValuePair<string, Clickable>(key as string, MenuGameExtensions.Call(map, "get_Item", key) as Clickable));
                    }
                }
                return buttons;
            }
        }

        // AnimateChapterRewardsAndCompletionIfNecessary (a coroutine) read the chapter menu at its end, which it only
        // reaches after a chapter completion animation: watched each frame (ClassicAdventure.Frame)
        internal bool m_waitingForChapterCompletion;

        internal void Watch()
        {
            if (!m_waitingForChapterCompletion || m_target == null)
            {
                return;
            }
            if (m_target.Field<bool>("m_chapterCompletionAnimFinished") && !NotificationManager.Get().IsQuotePlaying)
            {
                m_waitingForChapterCompletion = false;
                ReadBookPageDisplay();
            }
        }

        // Build 54's code from here

	private AccessibleElement m_curMenu;
	private enum AccessState {MISSION_MENU, CHAPTER_MENU};
	private AccessState State=AccessState.CHAPTER_MENU;
	private int ChapterIndex;

	private AccessibleHorizontalMenu<AccessibleChapterButton> ChaptersList;
	private void ReadBookPageDisplay() {
		State=AccessState.CHAPTER_MENU;
		AccessibilityUtils.LogDebug("Read book page display");

		var menuTitle = LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_CHOOSE_CHAPTER_TITLE);
		ChaptersList = new AccessibleHorizontalMenu<AccessibleChapterButton>(this, menuTitle,GoBack);
		m_curMenu=ChaptersList;
		int i=0;
		AccessibilityMgr.SetScreen(this);
		foreach(var pair in ChapterButtons) {
			var btn=pair.Value;
			ChaptersList.AddOption(new AccessibleChapterButton(this, pair.Key, "desc"), () => ClickChapter(btn, i));
			i++;
		}
		ChaptersList.StartReading();
	}

	private void ClickChapter(Clickable btn, int index) {
		btn.PegUIElement().TriggerRelease();
		ChapterIndex=index;
	}
	// One menu per frame (rewrite): a key that switched menus must not also act in the other one
	public void HandleInput() {
		if(State==AccessState.MISSION_MENU) MissionsList?.HandleAccessibleInput();
		else if(State==AccessState.CHAPTER_MENU) ChaptersList?.HandleAccessibleInput();
	}

	public string GetHelp() {
		if(State==AccessState.MISSION_MENU) return MissionsList?.GetHelp();
		return ChaptersList?.GetHelp();
	}
	public void OnGainedFocus()
	{
		if(State==AccessState.MISSION_MENU) MissionsList?.StartReading();
		if(State==AccessState.CHAPTER_MENU) ChaptersList?.StartReading();
	}

	private void GoBack() {
		Navigation.GoBack();
	}
	AccessibleMenu MissionsList;
	internal void ReadMissionsMenu() {
		State=AccessState.MISSION_MENU;
		AccessibilityUtils.LogDebug("Read missions menu");

		var menuTitle = LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_CHOOSE_MISSION_TITLE);
		MissionsList = new AccessibleMenu(this, menuTitle,GoBack);
		m_curMenu=MissionsList;
		int i=1;
		foreach(var k in m_pageDataModel.ChapterData.Missions) {
			string StateStr="";
			switch(k.MissionState) {
				case AdventureMissionState.LOCKED:
				StateStr=LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_MISSION_LOCKED);
				break;
				case AdventureMissionState.UNLOCKED:
				StateStr=LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_MISSION_AVAILABLE);
				break;
				case AdventureMissionState.COMPLETED:
				StateStr=LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_MISSION_COMPLETED);
				break;
			}
			MissionsList.AddOption(LocalizationUtils.Format(LocalizationKey.SCREEN_ADVENTURE_SCREEN_CHOOSE_MISSION_OPTION,i,StateStr),() => PlayMission(k.ScenarioId,k.MissionState));
			i++;
		}
		bool alreadyCurrent = AccessibilityMgr.IsCurrentScreen(this);
		AccessibilityMgr.SetScreen(this);
		if (alreadyCurrent && AccessibilityMgr.IsCurrentlyFocused(this) && DialogManager.Get()?.GetNumQueuedDialogs() == 0)
		{
			MissionsList.StartReading();
		}
	}
	private void PlayMission(ScenarioDbId MissionNum,AdventureMissionState MissionState) {
		if(MissionState==AdventureMissionState.LOCKED)  {
			AccessibilityMgr.Output(this,LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_PLAYING_MISSION_LOCKED));
			return;
		}
		AdventureBossDef bossDef = AdventureConfig.Get().GetBossDef(MissionNum);
		AccessibilityUtils.LogDebug("Play button pressed, playing mission "+MissionNum);
		if (bossDef != null && bossDef.m_IntroLinePlayTime == AdventureBossDef.IntroLinePlayTime.MissionStart)
		{
			AdventureUtils.PlayMissionQuote(bossDef, NotificationManager.DEFAULT_CHARACTER_POS);
		}
		AdventureConfig.Get().SetMission(MissionNum);
		if (AdventureConfig.DoesMissionRequireDeck(MissionNum))
		{
			AdventureData.Adventuresubscene subscene = ((!GameUtils.DoesAdventureModeUseDungeonCrawlFormat(AdventureConfig.Get().GetSelectedMode()) || AdventureConfig.Get().IsHeroSelectedBeforeDungeonCrawlScreenForSelectedAdventure()) ? AdventureConfig.Get().SubSceneForPickingHeroForCurrentAdventure() : AdventureData.Adventuresubscene.DUNGEON_CRAWL);
			AdventureConfig.Get().ChangeSubScene(subscene);
		}
		else
		{
			GameMgr.Get().FindGame(GameType.GT_VS_AI, FormatType.FT_WILD, (int)MissionNum, 0, 0L, null, null, restoreSavedGameState: false, null, null, 0L);
		}
	}
    }
}
