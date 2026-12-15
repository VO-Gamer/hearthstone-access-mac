using System.Collections.Generic;

// Build 54's accessibility block from GuestHeroPickerTrayDisplay (choosing a hero in adventures and brawls that use
// guest heroes), moved into its own class beside the game object. The code is build 54's. ClassicPopups.cs drives it.
namespace Accessibility
{
    internal class AccessibleGuestHeroPickerTray : AccessibleScreen, AccessibleUI
    {
        private static readonly AccessibleGuestHeroPickerTray s_instance = new AccessibleGuestHeroPickerTray();

        internal static AccessibleGuestHeroPickerTray For(GuestHeroPickerTrayDisplay target)
        {
            if (target != s_instance.m_target)
            {
                s_instance.m_target = target;
                s_instance.m_curAccessibleState = AccessibleState.LOADING;
            }
            return s_instance;
        }

        private GuestHeroPickerTrayDisplay m_target;
        private List<HeroPickerButton> m_heroButtons => m_target.Field<List<HeroPickerButton>>("m_heroButtons");
        private PlayButton m_playButton => m_target.Field<PlayButton>("m_playButton");
        private void PressBackButton() => m_target.m_backButton.TriggerRelease();

        // Build 54's code from here

	private enum AccessibleState {
		LOADING,
		ADVENTURE_CHOOSING_HERO,
		ADVENTURE_HERO_CHOSEN,
	};

	private AccessibleState m_curAccessibleState;
	private AccessibleHorizontalMenu<AccessibleHeroPickerButton> m_accessibleHeroPickerButtons;

	internal void ReadPickerTrayDisplay()
	{
		if (SceneMgr.Get().GetMode() == SceneMgr.Mode.TAVERN_BRAWL)
		{
			AccessibilityMgr.ShowUI(this);
			OnGainedFocus();
		}
		else
		{
			AccessibilityMgr.SetScreen(this);
		}

		var menuTitle = LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_CHOOSE_ADVENTURER_TITLE);
		var accessibleHeroPickerButtons = new AccessibleHorizontalMenu<AccessibleHeroPickerButton>(this, menuTitle, PressBackButton);

		foreach (var hb in m_heroButtons)
        {
			accessibleHeroPickerButtons.AddOption(new AccessibleHeroPickerButton(this, hb), () => ChooseHero(hb));
        }

		m_accessibleHeroPickerButtons = accessibleHeroPickerButtons;
		m_accessibleHeroPickerButtons.StartReading();

		m_curAccessibleState = AccessibleState.ADVENTURE_CHOOSING_HERO;
	}

    private void ChooseHero(HeroPickerButton hb)
    {
		hb.TriggerRelease();
    }

    internal void OnChosenHero()
    {
        m_curAccessibleState = AccessibleState.ADVENTURE_HERO_CHOSEN;
        AccessibilityMgr.Output(this, AccessibleSpeech.PRESS_ENTER_TO_START);
    }

	public void HandleInput()
	{
		if (m_curAccessibleState == AccessibleState.LOADING)
		{
			return;
		}
		else if (m_curAccessibleState == AccessibleState.ADVENTURE_CHOOSING_HERO)
        {
            m_accessibleHeroPickerButtons?.HandleAccessibleInput();
        }
        else if (m_curAccessibleState == AccessibleState.ADVENTURE_HERO_CHOSEN)
        {
			if (AccessibleKey.CONFIRM.IsPressed())
            {
				m_playButton.TriggerRelease();
            }
			else if (AccessibleKey.BACK.IsPressed())
            {
				PressBackButton();
            }
        }
	}

	public string GetHelp()
	{
		if (m_curAccessibleState == AccessibleState.ADVENTURE_CHOOSING_HERO)
        {
			return m_accessibleHeroPickerButtons?.GetHelp();
        }
        else if (m_curAccessibleState == AccessibleState.ADVENTURE_HERO_CHOSEN)
        {
			return LocalizationUtils.Format(LocalizationKey.SCREEN_CHOOSE_ADVENTURER_SCREEN_HERO_CHOSEN_HELP, AccessibleKey.CONFIRM, AccessibleKey.BACK);
        }

		return "";
	}

	public void OnGainedFocus()
	{
		AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_CHOOSE_ADVENTURER_SCREEN_TITLE));
	}

	public void HandleAccessibleInput() => HandleInput();
	public string GetAccessibleHelp() => GetHelp();
    }
}
