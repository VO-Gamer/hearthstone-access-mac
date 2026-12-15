using System;
using System.Collections.Generic;
using System.Linq;
using Hearthstone.UI;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using UnityEngine;

// Build 54's accessibility blocks from these dialog types, each moved into its own popup (see AccessibleDialogs.cs).
// The game's private members they used are read through the properties at the top of each class.
namespace Accessibility
{
    // Build 54's FriendlyChallengeDialog block
    internal class AccessibleFriendlyChallengeDialog : AccessibleDialog
    {
        private readonly FriendlyChallengeDialog m_dialog;

        internal AccessibleFriendlyChallengeDialog(FriendlyChallengeDialog dialog)
        {
            m_dialog = dialog;
        }

        private UIBButton m_acceptButton => m_dialog.Field<UIBButton>("m_acceptButton");
        private UberText m_challengeText => m_dialog.Field<UberText>("m_challengeText");
        private UberText m_challengerName => m_dialog.Field<UberText>("m_challengerName");
        private UIBButton m_denyButton => m_dialog.Field<UIBButton>("m_denyButton");


	private AccessibleMenu m_accessibleMenu;

	internal void ReadPopup()
	{
        AccessibilityMgr.ShowUI(this);
        AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
        AccessibilityMgr.Output(this, $"{m_challengeText.Text} {m_challengerName.Text}");

		m_accessibleMenu = new AccessibleMenu(this, LocalizedText.GLOBAL_OPTIONS, null);
		m_accessibleMenu.AddOption(m_acceptButton.GetText(), m_acceptButton.TriggerRelease);
		m_accessibleMenu.AddOption(m_denyButton.GetText(), m_denyButton.TriggerRelease);
		m_accessibleMenu.StartReading();
	}

	public override void HandleAccessibleInput()
	{
		m_accessibleMenu?.HandleAccessibleInput();
	}

	public override string GetAccessibleHelp()
	{
		return m_accessibleMenu?.GetHelp();
	}

	
    }

    // Build 54's CompletedQuestsUpdatedPopup block
    internal class AccessibleCompletedQuestsUpdatedPopup : AccessibleDialog
    {
        private readonly CompletedQuestsUpdatedPopup m_dialog;

        internal AccessibleCompletedQuestsUpdatedPopup(CompletedQuestsUpdatedPopup dialog)
        {
            m_dialog = dialog;
        }

        private CompletedQuestsUpdatedPopup.Info m_info => m_dialog.Field<CompletedQuestsUpdatedPopup.Info>("m_info");
        private UIBButton m_okayButton => m_dialog.Field<UIBButton>("m_okayButton");


	private AccessibleListOfItems<AccessibleQuest> m_accessibleQuests;

	internal void ReadPopup()
	{
		var accessibleQuests = m_info.m_quests.Select((questId) => QuestManager.Get().CreateQuestDataModelById(questId)).Select((questDataModel) => new AccessibleQuest(this, questDataModel)).ToList();
		m_accessibleQuests = new AccessibleListOfItems<AccessibleQuest>(this, accessibleQuests);
		AccessibilityMgr.Output(this, GameStrings.Get("GLUE_QUEST_CHANGE_STARTING_POPUP"));
		m_accessibleQuests.StartReading();
	}

	public override void HandleAccessibleInput()
	{
		if (AccessibleKey.CONFIRM.IsPressed())
		{
			m_okayButton.TriggerRelease();
		}
		else
		{
			m_accessibleQuests.HandleAccessibleInput();
		}
	}

	public override string GetAccessibleHelp()
	{
		return m_accessibleQuests.GetHelp(false);
	}
	
    }

    // Build 54's RankedIntroPopup block
    internal class AccessibleRankedIntroPopup : AccessibleDialog
    {
        private readonly RankedIntroPopup m_dialog;

        internal AccessibleRankedIntroPopup(RankedIntroPopup dialog)
        {
            m_dialog = dialog;
        }

        private const string CLICK_BUTTON_EVENT_NAME = "Button_Framed_Clicked";

        private Hearthstone.UI.WidgetTemplate m_widget => m_dialog.Field<Hearthstone.UI.WidgetTemplate>("m_widget");


	internal void ReadPopup()
	{
		AccessibilityMgr.ShowUI(this);

		AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
		AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_RANKED_INTRO_POPUP));
		AccessibilityMgr.Output(this, AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
	}

	public override void HandleAccessibleInput()
	{
		if (m_widget != null && AccessibleKey.CONFIRM.IsPressed())
		{
			m_widget.TriggerEvent(CLICK_BUTTON_EVENT_NAME);
		}
	}

	public override string GetAccessibleHelp()
	{
		return AccessibleSpeech.PRESS_ENTER_TO_CONTINUE;
	}

	
    }

    // Build 54's RankedBonusStarsPopup block
    internal class AccessibleRankedBonusStarsPopup : AccessibleDialog
    {
        private readonly RankedBonusStarsPopup m_dialog;

        internal AccessibleRankedBonusStarsPopup(RankedBonusStarsPopup dialog)
        {
            m_dialog = dialog;
        }

        // Build 54 kept the widget's data model in a field when the widget was ready (OnWidgetReady)
        private RankedPlayDataModel m_rankedPlayDataModel
        {
            get
            {
                IDataModel model = null;
                m_dialog.Field<Widget>("m_widget")?.GetDataModel(123, out model);
                return model as RankedPlayDataModel;
            }
        }

        private const string CLICK_BUTTON_EVENT_NAME = "Button_Framed_Clicked";

        private Hearthstone.UI.WidgetTemplate m_widget => m_dialog.Field<Hearthstone.UI.WidgetTemplate>("m_widget");


	internal void ReadPopup()
    {
		if (m_rankedPlayDataModel == null)
        {
			return;
        }

		AccessibilityMgr.ShowUI(this);
		AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
		AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.UI_RANKED_BONUS_STARS_POPUP, m_rankedPlayDataModel.StarMultiplier));
		AccessibilityMgr.Output(this, AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
    }

    public override void HandleAccessibleInput()
    {
        if (m_widget != null && AccessibleKey.CONFIRM.IsPressed())
        {
			m_widget.TriggerEvent(CLICK_BUTTON_EVENT_NAME);
        }
    }

    public override string GetAccessibleHelp()
    {
		return AccessibleSpeech.PRESS_ENTER_TO_CONTINUE;
    }

	
    }

    // Build 54's SetRotationRotatedBoostersPopup block
    internal class AccessibleSetRotationRotatedBoostersPopup : AccessibleDialog
    {
        private readonly SetRotationRotatedBoostersPopup m_dialog;

        internal AccessibleSetRotationRotatedBoostersPopup(SetRotationRotatedBoostersPopup dialog)
        {
            m_dialog = dialog;
        }

        // Build 54 kept the pack list it bound to the widget in a field
        private PackListDataModel m_packListDataModel => m_dialog.Field<Widget>("m_widget")?.GetDataModel<PackListDataModel>();

        private const string CLICK_BUTTON_EVENT_NAME = "Button_Framed_Clicked";

        private Hearthstone.UI.Widget m_widget => m_dialog.Field<Hearthstone.UI.Widget>("m_widget");


	internal void ReadPopup()
    {
		if (m_widget == null || m_packListDataModel == null)
        {
			return;
        }

		var packNames = new List<string>();

		foreach (var pack in m_packListDataModel.Packs)
		{
			packNames.Add(pack.BoosterName);
		}

		var packNamesList = AccessibleSpeechUtils.HumanizeList(packNames);

		AccessibilityMgr.ShowUI(this);
		AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
		AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_SET_ROTATION_ROTATED_BOOSTERS_POPUP_TITLE));
		AccessibilityMgr.Output(this, packNamesList);
		AccessibilityMgr.Output(this, AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
    }

    public override void HandleAccessibleInput()
    {
        if (m_widget != null && AccessibleKey.CONFIRM.IsPressed())
        {
			m_widget.TriggerEvent(CLICK_BUTTON_EVENT_NAME);
        }
    }

    public override string GetAccessibleHelp()
    {
		return AccessibleSpeech.PRESS_ENTER_TO_CONTINUE;
    }

	
    }

    // Build 54's OutstandingDraftTicketDialog block
    internal class AccessibleOutstandingDraftTicketDialog : AccessibleDialog
    {
        private readonly OutstandingDraftTicketDialog m_dialog;

        internal AccessibleOutstandingDraftTicketDialog(OutstandingDraftTicketDialog dialog)
        {
            m_dialog = dialog;
        }

        private UIBButton m_cancelButton => m_dialog.Field<UIBButton>("m_cancelButton");
        private UberText m_description => m_dialog.Field<UberText>("m_description");
        private UIBButton m_enterButton => m_dialog.Field<UIBButton>("m_enterButton");

	private AccessibleMenu m_accessibleMenu;
	internal void ReadDialog()
	{
		AccessibilityMgr.ShowUI(this);
		m_accessibleMenu = new AccessibleMenu(this, m_description.Text, null);
		m_accessibleMenu.AddOption(GameStrings.Get(m_enterButton.m_ButtonText.Text), () => m_enterButton.TriggerRelease());
		m_accessibleMenu.AddOption(GameStrings.Get(m_cancelButton.m_ButtonText.Text), () => m_cancelButton.TriggerRelease());
		m_accessibleMenu.StartReading();
	}
	public override void HandleAccessibleInput()
	{
		m_accessibleMenu?.HandleAccessibleInput();
	}

	public void onGainedFocus() {

	}
	public override string GetAccessibleHelp()
	{
		return m_accessibleMenu.GetHelp();
	}
	
    }

    // Build 54's DeckArchetypesIntroPopup block
    internal class AccessibleDeckArchetypesIntroPopup : AccessibleDialog
    {
        private readonly DeckArchetypesIntroPopup m_dialog;

        internal AccessibleDeckArchetypesIntroPopup(DeckArchetypesIntroPopup dialog)
        {
            m_dialog = dialog;
        }

        private const string HIDE_EVENT_NAME = "OKAY_CLICKED";

        private Hearthstone.UI.WidgetTemplate m_widget => m_dialog.Field<Hearthstone.UI.WidgetTemplate>("m_widget");

	private AccessibleListOfItems<AccessibleMultilineText> m_accessibleArchetypes;

	internal void ReadPopup()
	{
		AccessibilityMgr.ShowUI(this);
		AccessibilityMgr.Output(this, GameStrings.Get("GLUE_PROGRESSION_APPRENTICE_DECK_POPUP_SUBTITLE"));
		var archetypes = new List<AccessibleMultilineText>();
		archetypes.Add(new AccessibleMultilineText(this, GameStrings.Get("GLUE_PROGRESSION_APPRENTICE_DECK_POPUP_AGGRO"), GameStrings.GetClassName(TAG_CLASS.HUNTER), GameStrings.Get("GLUE_PROGRESSION_APPRENTICE_DECK_POPUP_AGGRO_DESC")));
		archetypes.Add(new AccessibleMultilineText(this, GameStrings.Get("GLUE_PROGRESSION_APPRENTICE_DECK_POPUP_CONTROL"), GameStrings.GetClassName(TAG_CLASS.MAGE), GameStrings.Get("GLUE_PROGRESSION_APPRENTICE_DECK_POPUP_CONTROL_DESC")));
		m_accessibleArchetypes = new AccessibleListOfItems<AccessibleMultilineText>(this, archetypes);
		m_accessibleArchetypes.StartReading();
	}

	public override void HandleAccessibleInput()
	{
		if (AccessibleKey.CONFIRM.IsPressed())
		{
			m_widget.TriggerEvent(HIDE_EVENT_NAME);
		}
		else
		{
			m_accessibleArchetypes.HandleAccessibleInput();
		}
	}

	public override string GetAccessibleHelp()
	{
		return LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_CONTINUE, AccessibleKey.CONFIRM);
	}

	
    }

    // Build 54's BattlegroundsSuggestDialog block
    internal class AccessibleBattlegroundsSuggestDialog : AccessibleDialog
    {
        private readonly BattlegroundsSuggestDialog m_dialog;

        internal AccessibleBattlegroundsSuggestDialog(BattlegroundsSuggestDialog dialog)
        {
            m_dialog = dialog;
        }

        private UIBButton m_acceptButton => m_dialog.Field<UIBButton>("m_acceptButton");
        private UIBButton m_denyButton => m_dialog.Field<UIBButton>("m_denyButton");
        private UberText m_playerToInviteName => m_dialog.Field<UberText>("m_playerToInviteName");
        private UberText m_suggestionText => m_dialog.Field<UberText>("m_suggestionText");


	private AccessibleMenu m_accessibleMenu;

	internal void ReadPopup()
	{
        AccessibilityMgr.ShowUI(this);
        AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
        AccessibilityMgr.Output(this, $"{m_suggestionText.Text} {m_playerToInviteName.Text}");

		m_accessibleMenu = new AccessibleMenu(this, LocalizedText.GLOBAL_OPTIONS, null);
		m_accessibleMenu.AddOption(m_acceptButton.GetText(), m_acceptButton.TriggerRelease);
		m_accessibleMenu.AddOption(m_denyButton.GetText(), m_denyButton.TriggerRelease);
		m_accessibleMenu.StartReading();
	}

	public override void HandleAccessibleInput()
	{
		m_accessibleMenu?.HandleAccessibleInput();
	}

	public override string GetAccessibleHelp()
	{
		return m_accessibleMenu?.GetHelp();
	}

	
    }

    // Build 54's BattlegroundsInviteDialog block
    internal class AccessibleBattlegroundsInviteDialog : AccessibleDialog
    {
        private readonly BattlegroundsInviteDialog m_dialog;

        internal AccessibleBattlegroundsInviteDialog(BattlegroundsInviteDialog dialog)
        {
            m_dialog = dialog;
        }

        private UIBButton m_acceptButton => m_dialog.Field<UIBButton>("m_acceptButton");
        private UberText m_challengerName => m_dialog.Field<UberText>("m_challengerName");
        private UIBButton m_denyButton => m_dialog.Field<UIBButton>("m_denyButton");


	private AccessibleMenu m_accessibleMenu;

	internal void ReadPopup()
	{
        AccessibilityMgr.ShowUI(this);
        AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
        AccessibilityMgr.Output(this, $"{GameStrings.Get("GLOBAL_FRIEND_CHALLENGE_BODY_BACON")} {m_challengerName.Text}");

		m_accessibleMenu = new AccessibleMenu(this, LocalizedText.GLOBAL_OPTIONS, null);
		m_accessibleMenu.AddOption(m_acceptButton.GetText(), m_acceptButton.TriggerRelease);
		m_accessibleMenu.AddOption(m_denyButton.GetText(), m_denyButton.TriggerRelease);
		m_accessibleMenu.StartReading();
	}

	public override void HandleAccessibleInput()
	{
		m_accessibleMenu?.HandleAccessibleInput();
	}

	public override string GetAccessibleHelp()
	{
		return m_accessibleMenu?.GetHelp();
	}

	
    }

    // Build 54's PrivacyFeaturesPopup block
    internal class AccessiblePrivacyFeaturesPopup : AccessibleDialog
    {
        private readonly PrivacyFeaturesPopup m_dialog;

        internal AccessiblePrivacyFeaturesPopup(PrivacyFeaturesPopup dialog)
        {
            m_dialog = dialog;
        }

        private UIBButton m_choiceOneButton => m_dialog.Field<UIBButton>("m_choiceOneButton");
        private UIBButton m_choiceTwoButton => m_dialog.Field<UIBButton>("m_choiceTwoButton");
        private UIBButton m_continueButton => m_dialog.Field<UIBButton>("m_continueButton");
        private UberText m_searchText => m_dialog.Field<UberText>("m_searchText");
        private UberText m_successText => m_dialog.Field<UberText>("m_successText");
        private UberText m_titleText => m_dialog.Field<UberText>("m_titleText");


    private AccessibleMenu m_accessibleMenu;

    internal void ReadPopup()
    {
        m_accessibleMenu = new AccessibleMenu(this, LocalizedText.GLOBAL_OPTIONS, null, true);

        if (m_choiceOneButton != null && m_choiceOneButton.isActiveAndEnabled)
        {
            m_accessibleMenu.AddOption(m_choiceOneButton.GetText(), () => m_choiceOneButton.TriggerRelease());
        }

        if (m_choiceTwoButton != null && m_choiceTwoButton.isActiveAndEnabled)
        {
            m_accessibleMenu.AddOption(m_choiceTwoButton.GetText(), () => m_choiceTwoButton.TriggerRelease());
        }

        if (m_continueButton != null && m_continueButton.isActiveAndEnabled)
        {
            m_accessibleMenu.AddOption(m_choiceTwoButton.GetText(), () => m_choiceTwoButton.TriggerRelease());
        }

        AccessibilityMgr.ShowUI(this);
        AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
        AccessibilityMgr.Output(this, GameStrings.Get(m_titleText.Text));
        AccessibilityMgr.Output(this, GameStrings.Get(m_searchText.Text));
        AccessibilityMgr.Output(this, GameStrings.Get(m_successText.Text));

        m_accessibleMenu.StartReading();
    }

    public override void HandleAccessibleInput()
    {
        m_accessibleMenu?.HandleAccessibleInput();
    }

    public override string GetAccessibleHelp()
    {
        return m_accessibleMenu?.GetHelp();
    }

    
    }
}
