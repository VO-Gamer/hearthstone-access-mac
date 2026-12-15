using System;
using System.Collections.Generic;
using Blizzard.T5.Core;

// Build 54's accessibility block from SoundOptionsMenu, moved into its own popup. Driven by the menu-sound-options-* hooks.
namespace Accessibility
{
internal class AccessibleSoundOptionsMenu : AccessibleUI
{
	private static readonly AccessibleSoundOptionsMenu s_instance = new AccessibleSoundOptionsMenu();

	internal static AccessibleSoundOptionsMenu Get() => s_instance;

	private SoundOptionsMenu m_menu;

	// SoundOptionsMenu.Show's ReadMenu
	internal void OnShown(SoundOptionsMenu menu)
	{
		m_menu = menu;
		ReadMenu();
	}

	// SoundOptionsMenu.Hide's HideUI
	internal void OnHidden()
	{
		AccessibilityMgr.HideUI(this);
	}

	private CheckBox m_backgroundSound => m_menu.Field<CheckBox>("m_backgroundSound");
	private CheckBox m_monoSound => m_menu.Field<CheckBox>("m_monoSound");
	private ScrollbarControl m_masterVolume => m_menu.Field<ScrollbarControl>("m_masterVolume");
	private ScrollbarControl m_musicVolume => m_menu.Field<ScrollbarControl>("m_musicVolume");
	private ScrollbarControl m_dialogVolume => m_menu.Field<ScrollbarControl>("m_dialogVolume");
	private ScrollbarControl m_soundEffectVolume => m_menu.Field<ScrollbarControl>("m_soundEffectVolume");
	private ScrollbarControl m_ambienceVolume => m_menu.Field<ScrollbarControl>("m_ambienceVolume");
	private UIBButton m_backButton => m_menu.Field<UIBButton>("m_backButton");
	private UIBButton m_resetDefaultsButton => m_menu.Field<UIBButton>("m_resetDefaultsButton");


	private AccessibleMenu m_accessibleMenu;

	private AccessibleScrollbarControl m_curAccessibleScrollbar;

	private enum AccessibleMenuState { MAIN_MENU, ADJUSTING_SLIDER };

	private AccessibleMenuState m_curState;

	private AccessibleCheckBox m_accessibleSoundInBackground;

	private AccessibleCheckBox m_accessibleSoundMono;

	private AccessibleScrollbarControl m_accessibleMasterVolume;

	private AccessibleScrollbarControl m_accessibleMusicVolume;

	private AccessibleScrollbarControl m_accessibleAmbienceVolume;

	private AccessibleScrollbarControl m_accessibleDialogVolume;

	private AccessibleScrollbarControl m_accessibleSoundEffectVolume;

	private void ReadMenu()
	{
		AccessibilityMgr.ShowUI(this);

		m_accessibleSoundInBackground = new AccessibleCheckBox(this, LocalizationUtils.Get(LocalizationKey.SOUND_OPTIONS_MENU_SOUND_IN_BACKGROUND_OPTION), m_backgroundSound);
		m_accessibleSoundMono = new AccessibleCheckBox(this, LocalizationUtils.Get(LocalizationKey.SOUND_OPTIONS_SOUND_MONO_OPTION), m_monoSound);
		m_accessibleMasterVolume = new AccessibleScrollbarControl(this, LocalizationUtils.Get(LocalizationKey.SOUND_OPTIONS_MENU_MASTER_VOLUME_OPTION), m_masterVolume, BackToMainMenu);
		m_accessibleMusicVolume = new AccessibleScrollbarControl(this, LocalizationUtils.Get(LocalizationKey.SOUND_OPTIONS_MENU_MUSIC_VOLUME_OPTION), m_musicVolume, BackToMainMenu);
		m_accessibleDialogVolume = new AccessibleScrollbarControl(this, LocalizationUtils.Get(LocalizationKey.SOUND_OPTIONS_MENU_DIALOG_VOLUME_OPTION), m_dialogVolume, BackToMainMenu);
		m_accessibleSoundEffectVolume = new AccessibleScrollbarControl(this, LocalizationUtils.Get(LocalizationKey.SOUND_OPTIONS_MENU_SOUND_EFFECT_VOLUME_OPTION), m_soundEffectVolume, BackToMainMenu);
		m_accessibleAmbienceVolume = new AccessibleScrollbarControl(this, LocalizationUtils.Get(LocalizationKey.SOUND_OPTIONS_AMBIENT_SOUNDS_VOLUME_OPTION), m_ambienceVolume, BackToMainMenu);

		SetupMainMenu();
	}

	private void SetupMainMenu()
	{
		m_curState = AccessibleMenuState.MAIN_MENU;
		m_accessibleMenu = new AccessibleMenu(this, LocalizationUtils.Get(LocalizationKey.SOUND_OPTIONS_MENU_TITLE), m_backButton.TriggerRelease, true);

		m_accessibleMenu.AddOption(m_accessibleMasterVolume.GetText, () => AdjustSlider(m_accessibleMasterVolume));
		m_accessibleMenu.AddOption(m_accessibleMusicVolume.GetText, () => AdjustSlider(m_accessibleMusicVolume));
		m_accessibleMenu.AddOption(m_accessibleDialogVolume.GetText, () => AdjustSlider(m_accessibleDialogVolume));
		m_accessibleMenu.AddOption(m_accessibleAmbienceVolume.GetText, () => AdjustSlider(m_accessibleAmbienceVolume));
		m_accessibleMenu.AddOption(m_accessibleSoundEffectVolume.GetText, () => AdjustSlider(m_accessibleSoundEffectVolume));
		// Some layouts (e.g. the phone-style menu the Mac build uses) don't have these checkboxes
		if (m_backgroundSound != null && m_backgroundSound.gameObject.activeInHierarchy)
		{
			m_accessibleMenu.AddOption(m_accessibleSoundInBackground.GetText, m_accessibleSoundInBackground.Toggle);
		}
		if (m_monoSound != null && m_monoSound.gameObject.activeInHierarchy)
		{
			m_accessibleMenu.AddOption(m_accessibleSoundMono.GetText, m_accessibleSoundMono.Toggle);
		}
		m_accessibleMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SOUND_OPTIONS_MENU_RESET_DEFAULTS_OPTION), m_resetDefaultsButton.TriggerRelease);

		m_accessibleMenu.StartReading();
	}

	private void BackToMainMenu()
	{
		m_curState = AccessibleMenuState.MAIN_MENU;
		m_accessibleMenu.ReadCurrentOption();
	}

	private void AdjustSlider(AccessibleScrollbarControl slider)
	{
		m_curAccessibleScrollbar = slider;
		m_curState = AccessibleMenuState.ADJUSTING_SLIDER;
		AccessibilityMgr.Output(this, LocalizedText.OPTIONS_MENU_ADJUST_VOLUME);
	}

	public void HandleAccessibleInput()
	{
		if (m_curState == AccessibleMenuState.MAIN_MENU)
		{
			m_accessibleMenu?.HandleAccessibleInput();
		}
		else if (m_curState == AccessibleMenuState.ADJUSTING_SLIDER)
		{
			m_curAccessibleScrollbar?.HandleInput();
		}
	}

	public string GetAccessibleHelp()
	{
		if (m_curState == AccessibleMenuState.MAIN_MENU)
		{
			return m_accessibleMenu?.GetHelp();
		}
		else if (m_curState == AccessibleMenuState.ADJUSTING_SLIDER)
		{
			return LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_ADJUST_VOLUME);
		}

		return "";
	}

	}
}
