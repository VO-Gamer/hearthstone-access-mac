using System;
using Text = HearthstoneAccess.Core.Text;

// Build 54's accessibility block from TavernBrawlDisplay (the Tavern Brawl screen: description, play, create or edit
// the brawl deck, wins), moved into its own class beside the game object. The code is build 54's; the game's members
// it used are read through the properties at the top. ClassicBrawl.cs drives it (m_isTransitioning is kept here and
// set from the same places build 54 set it).
namespace Accessibility
{
    internal class AccessibleTavernBrawlDisplay : AccessibleScreen
    {
        private static readonly AccessibleTavernBrawlDisplay s_instance = new AccessibleTavernBrawlDisplay();

        internal static AccessibleTavernBrawlDisplay Get() => s_instance;

        private TavernBrawlDisplay m_target;

        internal AccessibleTavernBrawlDisplay Attach(TavernBrawlDisplay target)
        {
            if (target != m_target)
            {
                ClassicGame.StartFresh(this);
                m_target = target;
                m_isTransitioning = false;
                m_mainMenu = null;
                m_curState = State.MAIN_MENU;
            }
            return this;
        }

        private UberText m_chalkboardHeader => m_target.m_chalkboardHeader;
        private UberText m_chalkboardInfo => m_target.m_chalkboardInfo;
        private UberText m_chalkboardEndInfo => m_target.m_chalkboardEndInfo;
        private UberText m_numWins => m_target.m_numWins;
        private PlayButton m_playButton => m_target.m_playButton;
        private UIBButton m_createDeckButton => m_target.m_createDeckButton;
        private UIBButton m_editDeckButton => m_target.m_editDeckButton;
        private TavernBrawlMission m_currentMission => m_target.Field<TavernBrawlMission>("m_currentMission");
        private void ExitScene() => ClassicGame.PressOnce(this, () => MenuGameExtensions.Call(m_target, "ExitScene"));

        internal bool m_isTransitioning;

        internal void OnActiveScreenShown()
        {
            m_isTransitioning = false;
            ReadScreen();
        }

        // Build 54's code from here

	private enum State {MAIN_MENU, READING_DESCRIPTION}

	private State m_curState;

	private AccessibleMenu m_mainMenu;
	private AccessibleMultilineText m_accessibleDescription;

	private void ReadScreen()
	{
		if (m_isTransitioning)
		{
			return;
		}

		BuildDescription();
		var brawl = m_target;
		HearthstoneAccess.Beside.Value("Tavern Brawl", "name", m_chalkboardHeader.Text, () => HearthstoneAccess.MenuData.BrawlName(brawl)); // roadmap Phase 6, log only
		m_mainMenu = new AccessibleMenu(this, m_chalkboardHeader.Text, ExitScene);
		m_mainMenu.AddOption(LocalizationUtils.Get(LocalizationKey.UI_SHOP_ITEM_READ_DESCRIPTION), ReadInfo);
		if (m_playButton != null && m_playButton.isActiveAndEnabled && m_playButton.IsEnabled())
		{
			m_mainMenu.AddOption(m_playButton.m_newPlayButtonText.Text, m_playButton.TriggerRelease);
		}
		// Rewrite (11 December 2026): a 2v2 brawl's invite slot, which build 54 didn't have. As in the game, it opens the
		// friends list, where "Invite to Tavern Brawl" on a friend makes the two of you a team.
		if (m_currentMission != null && GameUtils.Is2v2Scenario(m_currentMission.missionId) && !FriendChallengeMgr.Get().IsChallengeTavernBrawl())
		{
			m_mainMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_BRAWL_INVITE_FRIEND", "Invite a friend to be your ally"), () => BnetBar.Get()?.ToggleFriendListShowing());
		}
		if (m_createDeckButton != null && m_createDeckButton.isActiveAndEnabled && m_createDeckButton.IsEnabled())
		{
			m_mainMenu.AddOption(m_createDeckButton.GetText(), m_createDeckButton.TriggerRelease);
		}
		if (m_editDeckButton != null && m_editDeckButton.isActiveAndEnabled && m_editDeckButton.IsEnabled())
		{
			m_mainMenu.AddOption(m_editDeckButton.GetText(), m_editDeckButton.TriggerRelease);
		}

		if (m_currentMission?.IsSessionBased == true)
		{
			int wins = TavernBrawlManager.Get().GamesWon;
			int losses = TavernBrawlManager.Get().GamesLost;
			AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.ARENA_WINS_LOSSES, wins, losses));
		}

		m_mainMenu.StartReading();
		m_curState = State.MAIN_MENU;
	}

	private void BuildDescription()
	{
		m_accessibleDescription = new AccessibleMultilineText(this, m_chalkboardHeader, m_chalkboardInfo, m_chalkboardEndInfo);
		if (m_numWins != null && m_numWins.isActiveAndEnabled && !m_numWins.isHidden())
		{
			HearthstoneAccess.Beside.Value("Tavern Brawl", "wins", m_numWins.Text, HearthstoneAccess.MenuData.BrawlWins); // roadmap Phase 6, log only
			m_accessibleDescription.AddLine($"{LocalizationUtils.Get(LocalizationKey.GLUE_WINS)}: {m_numWins.Text}");
		}
	}

	private void ReadInfo()
	{
		// Rewrite fix: taken again now, as its texts may not have been showing yet when the screen was read
		BuildDescription();
		m_accessibleDescription.ReadAllLines();
		m_curState = State.READING_DESCRIPTION;
	}

	public void HandleInput()
	{
		switch (m_curState)
		{
			case State.MAIN_MENU:
			m_mainMenu?.HandleAccessibleInput();
			break;
			case State.READING_DESCRIPTION:
			if (AccessibleKey.BACK.IsPressed())
			{
				ReadScreen();
			}
			else
			{
				m_accessibleDescription?.HandleAccessibleInput();
			}
			break;
		}
	}

	public string GetHelp()
	{
		// Build 54 threw NotImplementedException here; the menu's help is given instead
		return m_curState == State.MAIN_MENU ? m_mainMenu?.GetHelp() : AccessibleSpeech.PRESS_BACK_TO_GO_BACK;
	}

	public void OnGainedFocus()
	{
		ReadScreen();
	}
    }
}
