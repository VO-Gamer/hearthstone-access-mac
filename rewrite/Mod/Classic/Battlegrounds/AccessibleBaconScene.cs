using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Hearthstone.UI;

// Build 54's accessibility block from BaconScene (the Battlegrounds lobby: play, party, solo/duos, stats, options,
// Journal, collection, tutorial), moved into its own class beside the game object. The code is build 54's; the
// buttons it kept in fields it added to BaconDisplay are found the same way the game finds them. ClassicBattlegrounds.cs
// drives it.
namespace Accessibility
{
    internal class AccessibleBaconScene : AccessibleScreen
    {
        private static readonly AccessibleBaconScene s_instance = new AccessibleBaconScene();

        internal static AccessibleBaconScene Get() => s_instance;

        private BaconScene m_target;

        internal BaconScene Target => m_target;

        internal AccessibleBaconScene Attach(BaconScene target)
        {
            if (target != m_target)
            {
                ClassicGame.StartFresh(this);
                m_target = target;
                m_curState = State.LOADING;
            }
            return this;
        }

        // BaconDisplay.OnBackButtonReady's button (build 54 kept it in a field it added)
        private static readonly ConditionalWeakTable<BaconDisplay, UIBButton> s_backButtons = new ConditionalWeakTable<BaconDisplay, UIBButton>();

        internal static void OnBackButtonReady(BaconDisplay display, VisualController buttonVisualController)
        {
            var button = buttonVisualController?.gameObject.GetComponent<UIBButton>();
            if (display == null || button == null)
            {
                return;
            }
            s_backButtons.Remove(display);
            s_backButtons.Add(display, button);
        }

        private PlayButton PlayButtonOf(BaconDisplay display) => display.Field<PlayButton>("m_playButton");
        private UIBButton BackButtonOf(BaconDisplay display) => s_backButtons.TryGetValue(display, out var button) ? button : null;
        private UIBButton ToggleButtonOf(BaconDisplay display) => display.Field<Hearthstone.UI.Widget>("m_toggleWidget")?.gameObject.GetComponentInChildren<UIBButton>();
        private void OpenBattlegroundsCollection() => ClassicGame.PressOnce(this, () => MenuGameExtensions.Call(GetBaconDisplay(), "OpenBattlegroundsCollection"));

        // BaconLobbyMgr's game mode change (build 54 listened from BaconScene.Start)
        internal void OnBattlegroundsGameModeChanged(string gameMode, bool showPartyUI, object userData)
        {
            if (m_target != null && SceneMgr.Get()?.GetScene() == m_target)
            {
                ReadScreen();
            }
        }

        // Build 54's code from here

	private enum State { LOADING, MAIN_MENU, READING_STATS, OPTIONS_MENU }; // TODO: Help, tutorial, full stats maybe

	private State m_curState = State.LOADING;

	private AccessibleMenu m_curMenu;

	private AccessibleMultilineText m_accessibleStats;

	private AccessibleMenu m_optionsMenu;

	internal void ReadScreen()
	{
		AccessibilityMgr.SetScreen(this);

		m_curMenu = new AccessibleMenu(this, LocalizationUtils.Get(LocalizationKey.GLOBAL_BATTLEGROUNDS), OnGoBackToHub);
		m_curMenu.AddOption(PlayButtonOf(GetBaconDisplay()).m_newPlayButtonText.Text, OnClickPlay);
		if (PartyManager.Get().IsInBattlegroundsParty())
		{
			m_curMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_BATTLEGROUNDS_SEE_PARTY), () => AccessibleBaconParty.Get().Attach(BaconParty.Get()).ReadParty());
		}
		if (!PartyManager.Get().IsInBattlegroundsParty() || PartyManager.Get().IsPartyLeader())
		{
			m_curMenu.AddOption(LocalizationUtils.Get(BaconLobbyMgr.Get().IsInDuosMode() ? LocalizationKey.SCREEN_BATTLEGROUNDS_SWITCH_TO_SOLO : LocalizationKey.SCREEN_BATTLEGROUNDS_SWITCH_TO_DUOS), OnClickSwitchMode);
		}
		m_curMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_BATTLEGROUNDS_READ_STATS), OnReadStats);
		m_curMenu.AddOption(GameStrings.Get("GLOBAL_OPTIONS"), OnClickOptions);
		if (!PartyManager.Get().IsInBattlegroundsParty())
		{
			m_curMenu.AddOption(LocalizationUtils.Get(LocalizationKey.GLOBAL_JOURNAL), OnClickJournal);
			m_curMenu.AddOption(LocalizedText.HUB_MY_COLLECTION_OPTION, OpenBattlegroundsCollection);
			m_curMenu.AddOption(GameStrings.Get("GLUE_BACON_INFO_POPUP_PLAY_TUTORIAL"), GetBaconDisplay().PlayBaconTutorial);
		}

		ReadMainMenu();
	}

    private void OnClickJournal()
    {
        var journalButton = GetBaconDisplay().GetComponentInChildren<Hearthstone.Progression.JournalButton>();
        var journalButtonWidget = journalButton.GetComponent<Hearthstone.UI.Widget>();
        AccessibleWidgetUtils.TriggerButtonClicked(journalButtonWidget);
    }

	private void ReadMainMenu()
	{
		m_curState = State.MAIN_MENU;
		m_curMenu.StartReading();
	}

	private void OnReadStats()
	{
		var baconLobbyDataModel = GetBaconDisplay().GetBaconLobbyDataModel();

		var firstPlaceCount = baconLobbyDataModel.FirstPlaceFinishes;
		var top4Count = baconLobbyDataModel.Top4Finishes;
		var rating = baconLobbyDataModel.Rating;

		var lines = new List<string>();

		lines.Add(AccessibleSpeechUtils.CombineWordsWithColon(GameStrings.Get("GLUE_BACON_FIRST_PLACE_LABEL"), $"{firstPlaceCount}"));
		lines.Add(AccessibleSpeechUtils.CombineWordsWithColon(GameStrings.Get("GLUE_BACON_TOP_4_LABEL"), $"{top4Count}"));
		lines.Add(AccessibleSpeechUtils.CombineWordsWithColon(GameStrings.Get("GLUE_BACON_RATING_LABEL"), $"{rating}"));

		m_accessibleStats = new AccessibleMultilineText(this, lines);
		m_accessibleStats.ReadAllLines();
		m_curState = State.READING_STATS;
	}

	private void OnClickOptions()
	{
		m_optionsMenu = new AccessibleMenu(this, "", ReadMainMenu);
        m_optionsMenu.AddOption(LocalizationUtils.Format(LocalizationKey.OPTIONS_MENU_CHECKBOX_LABEL, LocalizationUtils.Get(LocalizationKey.SCREEN_BATTLEGROUNDS_OPTIONS_NARRATE_ATTACKS)), OnToggleNarrateAttacks);

		m_curState = State.OPTIONS_MENU;
		m_optionsMenu.StartReading();
	}

	private void OnToggleNarrateAttacks()
	{
		var state = AccessibleGameplayUtils.ToggleBattlegroundsAttackPhaseNarration();

		if (state)
		{
			AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_CHECKBOX_CHECKED));
		}
		else
		{
			AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_CHECKBOX_NOT_CHECKED));
		}
	}

	private void OnClickPlay()
	{
		var btn=PlayButtonOf(GetBaconDisplay());
		if(!btn.enabled) {
			AccessibilityMgr.Output(this,btn.m_playButtonSecondaryText.Text);
			return;
		}
		btn.TriggerRelease();
	}

	private void OnClickSwitchMode()
	{
		ToggleButtonOf(GetBaconDisplay())?.TriggerRelease();
	}

	private void OnGoBackToHub()
	{
		// Rewrite fix: a second Backspace while the lobby is already closing found its button destroyed
		var button = BackButtonOf(GetBaconDisplay());
		if (button != null && button.gameObject != null)
		{
			button.TriggerRelease();
		}
	}

	public void HandleInput()
	{
		if (m_curState == State.MAIN_MENU)
		{
			m_curMenu?.HandleAccessibleInput();
		}
		else if (m_curState == State.OPTIONS_MENU)
		{
			m_optionsMenu?.HandleAccessibleInput();
		}
		else if (m_curState == State.READING_STATS)
		{
			if (AccessibleKey.BACK.IsPressed())
			{
				ReadMainMenu();
			}
			else
			{
				m_accessibleStats?.HandleAccessibleInput();
			}
		}
	}

	public string GetHelp()
	{
		if (m_curState == State.MAIN_MENU)
		{
			return m_curMenu?.GetHelp();
		}
		else if (m_curState == State.OPTIONS_MENU)
		{
			return m_optionsMenu?.GetHelp();
		}
		else if (m_curState == State.READING_STATS)
		{
			return AccessibleSpeech.PRESS_BACK_TO_GO_BACK;
		}

		return "";
	}

	public void OnGainedFocus()
	{
		if (m_curState == State.MAIN_MENU)
		{
			m_curMenu?.StartReading();
		}
		else if (m_curState == State.OPTIONS_MENU)
		{
			m_optionsMenu?.StartReading();
		}
		else if (m_curState == State.READING_STATS)
		{
			m_accessibleStats.ReadAllLines();
		}
	}

	private BaconDisplay GetBaconDisplay()
	{
		return (BaconDisplay) m_target.Field<AbsSceneDisplay>("m_sceneDisplay");
	}
    }
}
