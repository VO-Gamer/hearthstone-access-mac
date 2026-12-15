using System.Collections.Generic;

// Build 54's accessibility block from DeckTemplatePicker (choosing a recommended deck or a custom deck when you make a
// new deck), moved into its own class beside the game object. Build 54 read it from inside Show (a coroutine); here it
// is read when Show finishes. ClassicGaps.cs drives it.
namespace Accessibility
{
    internal class AccessibleDeckTemplatePicker : AccessibleScreen
    {
        private static readonly AccessibleDeckTemplatePicker s_instance = new AccessibleDeckTemplatePicker();

        internal static AccessibleDeckTemplatePicker Get() => s_instance;

        private DeckTemplatePicker m_target;

        internal AccessibleDeckTemplatePicker Attach(DeckTemplatePicker target)
        {
            if (target != null && target != m_target)
            {
                ClassicGame.StartFresh(this);
            }
            m_target = target;
            return this;
        }

        private UberText m_pageHeaderText => m_target.m_pageHeaderText;
        private List<DeckTemplatePickerButton> m_pickerButtons => m_target.Field<List<DeckTemplatePickerButton>>("m_pickerButtons");
        private DeckTemplatePickerButton m_customDeckButton => m_target.m_customDeckButton;
        private PlayButton m_chooseButton => m_target.m_chooseButton;

        // Build 54's code from here

	private enum State { LOADING, CHOOSING_TEMPLATE, TEMPLATE_CHOSEN, CUSTOM_DECK_CHOSEN };

	private State m_curState;

	private AccessibleHorizontalMenu<AccessibleDeckTemplatePickerButton> m_accessibleButtons;

	internal void ReadDeckTemplatePicker()
	{
		m_curState = State.LOADING;

		AccessibilityMgr.SetScreen(this);

		SetupChooseTemplateMenu();
	}

	private void SetupChooseTemplateMenu()
	{
		m_accessibleButtons = new AccessibleHorizontalMenu<AccessibleDeckTemplatePickerButton>(this, m_pageHeaderText.Text, () => AccessibilityUtils.GoBackToHub());

		foreach (var deck in m_pickerButtons)
		{
			m_accessibleButtons.AddOption(new AccessibleDeckTemplatePickerButton(this, deck), () => deck.TriggerRelease());
		}

		m_accessibleButtons.AddOption(new AccessibleDeckTemplatePickerButton(this, m_customDeckButton, true), () => m_customDeckButton.TriggerRelease());

		m_accessibleButtons.StartReading();

		m_curState = State.CHOOSING_TEMPLATE;
	}

	internal void OnAccessibleDeckTemplateChosen(bool isCustomDeck)
	{
		if (m_curState == State.CHOOSING_TEMPLATE)
		{
			// Race conditions on preselect. It doesn't make sense to say this out loud unless we're choosing though
			if (isCustomDeck)
			{
				SetupCustomDeckChosen();
			}
			else
			{
				SetupTemplateChosen();
			}
		}
	}

	private void SetupCustomDeckChosen()
	{
		AccessibilityMgr.Output(this, GetCustomDeckChooseHelpMessage());
		m_curState = State.CUSTOM_DECK_CHOSEN;
	}

	private void SetupTemplateChosen()
	{
		AccessibilityMgr.Output(this, GetTemplateChooseHelpMessage());
		m_curState = State.TEMPLATE_CHOSEN;
	}

	public void HandleInput()
	{
		if (m_curState == State.CHOOSING_TEMPLATE)
		{
			m_accessibleButtons?.HandleAccessibleInput();
		}
		else if (m_curState == State.TEMPLATE_CHOSEN || m_curState == State.CUSTOM_DECK_CHOSEN)
		{
			if (AccessibleKey.CONFIRM.IsPressed())
			{
				m_chooseButton?.TriggerRelease();
			}
			else if (AccessibleKey.BACK.IsPressed())
			{
				SetupChooseTemplateMenu();
			}
		}
	}

	public string GetHelp()
	{
		if (m_curState == State.TEMPLATE_CHOSEN)
		{
			return GetTemplateChooseHelpMessage();
		}
		else if (m_curState == State.CUSTOM_DECK_CHOSEN)
		{
			return GetCustomDeckChooseHelpMessage();
		}
		else if (m_curState == State.CHOOSING_TEMPLATE)
		{
			return m_accessibleButtons?.GetHelp();
		}

		return "";
	}

	private string GetCustomDeckChooseHelpMessage()
	{
		return LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_CUSTOM_DECK_CHOOSE_HELP, AccessibleKey.CONFIRM, AccessibleKey.BACK);
	}

	private string GetTemplateChooseHelpMessage()
	{
		return LocalizationUtils.Format(LocalizationKey.SCREEN_COLLECTION_MANAGER_RECIPE_CHOOSE_HELP, AccessibleKey.CONFIRM, AccessibleKey.BACK);
	}

	public void OnGainedFocus()
	{
		if (m_curState == State.TEMPLATE_CHOSEN)
		{
			AccessibilityMgr.Output(this, GetTemplateChooseHelpMessage());
		}
		else if (m_curState == State.CUSTOM_DECK_CHOSEN)
		{
			AccessibilityMgr.Output(this, GetCustomDeckChooseHelpMessage());
		}
		else if (m_curState == State.CHOOSING_TEMPLATE)
		{
			m_accessibleButtons?.StartReading();
		}
	}
    }
}
