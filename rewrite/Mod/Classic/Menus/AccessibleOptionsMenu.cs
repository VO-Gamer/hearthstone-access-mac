using System;
using System.Collections.Generic;
using Blizzard.T5.Core;

// Build 54's accessibility block from OptionsMenu, moved into its own popup. Driven by the menu-options-* hooks.
// Build 54's options in the game's own options (background speech, battle logs, auto-attack speed) are in HsaOptions.
namespace Accessibility
{
internal class AccessibleOptionsMenu : AccessibleUI
{
	private static readonly AccessibleOptionsMenu s_instance = new AccessibleOptionsMenu();

	internal static AccessibleOptionsMenu Get() => s_instance;

	private OptionsMenu m_menu;

	// OptionsMenu.Show's ReadMenu
	internal void OnShown(OptionsMenu menu)
	{
		m_menu = menu;
		ReadMenu();
	}

	// OptionsMenu.Hide's HideUI
	internal void OnHidden()
	{
		AccessibilityMgr.HideUI(this);
	}

	private DropdownControl m_graphicsRes => m_menu.Field<DropdownControl>("m_graphicsRes");
	private DropdownControl m_graphicsQuality => m_menu.Field<DropdownControl>("m_graphicsQuality");
	private DropdownControl m_graphicsFps => m_menu.Field<DropdownControl>("m_graphicsFps");
	private CheckBox m_screenShakeCheckbox => m_menu.Field<CheckBox>("m_screenShakeCheckbox");
	private CheckBox m_fullScreenCheckbox => m_menu.Field<CheckBox>("m_fullScreenCheckbox");
	private CheckBox m_spectatorOpenJoinCheckbox => m_menu.Field<CheckBox>("m_spectatorOpenJoinCheckbox");
	private UIBButton m_soundOptionsButton => m_menu.Field<UIBButton>("m_soundOptionsButton");

private Map<float, string> m_autoAttackSpeeds = new Map<float,string>();
	private AccessibleMenu m_accessibleMenu;

	private AccessibleDropdownControl m_curAccessibleDropdown;

	private AccessibleDropdownControl m_accessibleGraphicsQuality;

	private AccessibleDropdownControl m_accessibleGraphicsResolution;

	private AccessibleDropdownControl m_accessibleFrameRate;

	private AccessibleCheckBox m_speechInBackground;
private AccessibleCheckBox m_saveBattleLogs;
	private AccessibleCheckBox m_debugLogging;

	private AccessibleCheckBox m_accessibleFullScreen;

	private AccessibleCheckBox m_accessibleScreenShake;

	private AccessibleMenu m_autoAttackSpeedMenu;

	private AccessibleCheckBox m_accessibleAllowSpectators;

	private enum AccessibleMenuState { MAIN_MENU, ADJUSTING_DROPDOWN, AUTO_ATTACK_SPEED_MENU};

	private AccessibleMenuState m_curState;

	private void ReadMenu()
	{
		AccessibilityMgr.ShowUI(this);

		// OptionsMenu.Awake's speeds (build 54)
		m_autoAttackSpeeds.Clear();
		m_autoAttackSpeeds.Add(1.0f, LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_AUTO_ATTACK_SPEED_SLOW));
		m_autoAttackSpeeds.Add(0.8f, LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_AUTO_ATTACK_SPEED_MEDIUM));
		m_autoAttackSpeeds.Add(0.5f, LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_AUTO_ATTACK_SPEED_FAST));
		m_autoAttackSpeeds.Add(0.1f, LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_AUTO_ATTACK_SPEED_FASTEST));

		m_accessibleGraphicsResolution = new AccessibleDropdownControl(this, LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_GRAPHICS_RESOLUTION_OPTION), m_graphicsRes, BackToMainMenu);
		m_accessibleGraphicsQuality = new AccessibleDropdownControl(this, LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_GRAPHICS_QUALITY_OPTION), m_graphicsQuality, BackToMainMenu);
		m_accessibleFrameRate = new AccessibleDropdownControl(this, LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_FRAME_RATE_OPTION), m_graphicsFps, BackToMainMenu);

		m_speechInBackground = new AccessibleCheckBox(this, LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_SPEECH_IN_BACKGROUND_OPTION), OnToggleSpeechInBackground, GetSpeechinBackgroundState);
				m_saveBattleLogs = new AccessibleCheckBox(this, LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_SAVE_BATTLE_LOGS), OnToggleSaveBattleLogs, GetSaveBattleLogsState);
		m_debugLogging = new AccessibleCheckBox(this, LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_DEBUG_LOGGING_OPTION), AccessibilityUtils.DebugLoggingToggle, AccessibilityUtils.GetDebugLoggingState);
		m_accessibleScreenShake = new AccessibleCheckBox(this, LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_ENABLE_SCREEN_SHAKE_OPTION), m_screenShakeCheckbox);
		m_accessibleFullScreen = new AccessibleCheckBox(this, LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_FULLSCREEN_OPTION), m_fullScreenCheckbox);
		m_accessibleAllowSpectators = new AccessibleCheckBox(this, LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_ALLOW_SPECTATORS_OPTION), m_spectatorOpenJoinCheckbox);
m_autoAttackSpeedMenu=new AccessibleMenu(this, "", BackToMainMenu);
foreach(float k in m_autoAttackSpeeds.Keys) {
	m_autoAttackSpeedMenu.AddOption(m_autoAttackSpeeds[k],() => SetAutoAttackSpeed(k));
}
		SetupMainMenu();
	}

	private void SetupMainMenu()
	{
		m_curState = AccessibleMenuState.MAIN_MENU;
		m_accessibleMenu = new AccessibleMenu(this, LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_TITLE), () => m_menu.Hide(), true);

		m_accessibleMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SOUND_OPTIONS_MENU_TITLE), m_soundOptionsButton.TriggerRelease);
		m_accessibleMenu.AddOption(m_speechInBackground.GetText, m_speechInBackground.Toggle);
		m_accessibleMenu.AddOption(getAutoAttackSpeedText, setAutoAttackSpeed);
		m_accessibleMenu.AddOption(m_saveBattleLogs.GetText, m_saveBattleLogs.Toggle);
		m_accessibleMenu.AddOption(m_accessibleGraphicsResolution.GetText, () => OnClickDropdown(m_accessibleGraphicsResolution));
		m_accessibleMenu.AddOption(m_accessibleGraphicsQuality.GetText, () => OnClickDropdown(m_accessibleGraphicsQuality));
		m_accessibleMenu.AddOption(m_accessibleFrameRate.GetText, () => OnClickDropdown(m_accessibleFrameRate));
		m_accessibleMenu.AddOption(m_accessibleFullScreen.GetText, m_accessibleFullScreen.Toggle);
		m_accessibleMenu.AddOption(m_accessibleAllowSpectators.GetText, m_accessibleAllowSpectators.Toggle);
		m_accessibleMenu.AddOption(m_accessibleScreenShake.GetText, m_accessibleScreenShake.Toggle);
		m_accessibleMenu.AddOption(m_debugLogging.GetText, m_debugLogging.Toggle);

		m_accessibleMenu.StartReading();
	}
private string getAutoAttackSpeedText() {
		string curSpeed="";
		m_autoAttackSpeeds.TryGetValue(HsaOptions.GetFloat("ACCESSIBILITY_AUTO_ATTACK_SPEED", 1.0f),out curSpeed);
	return LocalizationUtils.Format(LocalizationKey.OPTIONS_MENU_AUTO_ATTACK_SPEED,curSpeed);

}
	private void setAutoAttackSpeed() {
	m_curState=AccessibleMenuState.AUTO_ATTACK_SPEED_MENU;
	m_autoAttackSpeedMenu.StartReading();
}

private void SetAutoAttackSpeed(float speed) {
	HsaOptions.Set("ACCESSIBILITY_AUTO_ATTACK_SPEED", speed);
	BackToMainMenu();
}
	private void BackToMainMenu()
	{
		m_curState = AccessibleMenuState.MAIN_MENU;
		m_accessibleMenu.ReadCurrentOption();
	}

	private void OnClickDropdown(AccessibleDropdownControl dropdown)
	{
		m_curAccessibleDropdown = dropdown;
		m_curState = AccessibleMenuState.ADJUSTING_DROPDOWN;
		dropdown.StartReading();
	}

	private void OnToggleSpeechInBackground()
	{
				HsaOptions.Set("ACCESSIBILITY_BACKGROUND_SPEECH", !HsaOptions.GetBool("ACCESSIBILITY_BACKGROUND_SPEECH", false));
	}


	private bool GetSpeechinBackgroundState()
	{
		return HsaOptions.GetBool("ACCESSIBILITY_BACKGROUND_SPEECH", false);
	}
	private void OnToggleSaveBattleLogs()
	{
				HsaOptions.Set("ACCESSIBILITY_SAVE_BATTLE_LOGS", !HsaOptions.GetBool("ACCESSIBILITY_SAVE_BATTLE_LOGS", false));
	}


	private bool GetSaveBattleLogsState()
	{
		return HsaOptions.GetBool("ACCESSIBILITY_SAVE_BATTLE_LOGS", false);
	}


	public void HandleAccessibleInput()
	{
		if (m_curState == AccessibleMenuState.MAIN_MENU)
		{
			m_accessibleMenu?.HandleAccessibleInput();
		}
		else if (m_curState == AccessibleMenuState.ADJUSTING_DROPDOWN)
		{
			m_curAccessibleDropdown?.HandleInput();
		}
				else if (m_curState == AccessibleMenuState.AUTO_ATTACK_SPEED_MENU)
		{
			m_autoAttackSpeedMenu?.HandleAccessibleInput();
		}

	}

	public string GetAccessibleHelp()
	{
		if (m_curState == AccessibleMenuState.MAIN_MENU)
		{
			return m_accessibleMenu?.GetHelp();
		}

		return "";
	}

	}
}
