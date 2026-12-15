using System;
using System.Collections.Generic;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // Build 54's CardListPopup block (cards changed by a patch, and other card lists)
    internal class AccessibleCardListPopup : AccessibleDialog
    {
        private readonly CardListPopup m_dialog;

        internal AccessibleCardListPopup(CardListPopup dialog)
        {
            m_dialog = dialog;
        }

        private CardListPopup.Info m_info => m_dialog.Field<CardListPopup.Info>("m_info");
        private UIBButton m_okayButton => m_dialog.m_okayButton;
        // Build 54 remembered which container Show used; it's the one for the description style
        private CardListPanel m_curCardsContainer => m_info != null && m_info.m_useMultiLineDescription ? m_dialog.m_CardsContainer_MultiLineDescription : m_dialog.m_CardsContainer_SingleLineDescription;

    private AccessibleListOfItems<AccessibleCollectibleCard> m_accessibleCards;

	internal void ReadPopup()
    {
        var accessibleCards = new List<AccessibleCollectibleCard>();
        foreach (var cardDbId in m_info.m_cards)
        {
			var cardId = GameUtils.TranslateDbIdToCardId(cardDbId);
			CollectibleCard card = CardVariants.GetCard(cardId, TAG_PREMIUM.NORMAL);
            accessibleCards.Add(new AccessibleCollectibleCard(this, card, false, true));
        }

        m_accessibleCards = new AccessibleListOfItems<AccessibleCollectibleCard>(this, accessibleCards);

        AccessibilityMgr.ShowUI(this);
        AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
        AccessibilityMgr.Output(this, m_info.m_description);
		m_accessibleCards.StartReading();
    }

    public override void HandleAccessibleInput()
    {
        if (AccessibleKey.CONFIRM.IsPressed())
        {
            m_okayButton.TriggerRelease();
        }
        else
        {
			if (m_accessibleCards != null && m_accessibleCards.HandleAccessibleInput())
			{
				ChangePageIfNeeded();
			}
        }
    }

    private void ChangePageIfNeeded()
    {
		int curCardIndex = m_accessibleCards.GetItemBeingReadIndex();
		int cardsPerPage = 3; // CardListPanel.MAX_CARDS_PER_PAGE
		int curPage = m_curCardsContainer.Field<int>("m_pageNum");

		int realPage = curCardIndex / cardsPerPage;

		if (curPage < realPage)
        {
            MenuGameExtensions.Call(m_curCardsContainer, "TurnPage", true);
        }
		else if (curPage > realPage)
        {
			MenuGameExtensions.Call(m_curCardsContainer, "TurnPage", false);
        }
    }

    public override string GetAccessibleHelp()
    {
		var helpText = LocalizationUtils.Get(LocalizationKey.UI_CARD_LIST_POPUP_HELP);
		return AccessibleSpeechUtils.CombineSentences(helpText, AccessibleSpeech.PRESS_CONFIRM_ONCE_DONE);
    }
    }

    // Build 54's ReconnectHelperDialog block. Build 54 added the spoken text of each state to the game's private
    // Layout class; here it's chosen by the state's name, with build 54's texts.
    internal class AccessibleReconnectHelperDialog : AccessibleDialog
    {
        private readonly ReconnectHelperDialog m_dialog;

        internal AccessibleReconnectHelperDialog(ReconnectHelperDialog dialog)
        {
            m_dialog = dialog;
        }

        internal string State => m_dialog.Field<object>("m_state")?.ToString();
        internal bool InProgress => State == "IN_PROGRESS";
        private UIBButton m_continueButton => m_dialog.m_continueButton;
        private UIBButton m_choiceOneButton => m_dialog.m_choiceOneButton;
        private UIBButton m_choiceTwoButton => m_dialog.m_choiceTwoButton;

        internal string AccessibleMenuText
        {
            get
            {
                switch (State)
                {
                    case "PROMPT": return AccessibleSpeechUtils.CombineSentences(LocalizationUtils.Get(LocalizationKey.UI_RECONNECT_HELPER_DIALOG_OFFLINE), LocalizationUtils.Get(LocalizationKey.UI_RECONNECT_HELPER_DIALOG_RECONNECT_REQUIRED));
                    case "FAILURE": return LocalizationUtils.Get(LocalizationKey.UI_RECONNECT_HELPER_DIALOG_RECONNECT_FAILED);
                    case "WIFI_DISABLED": return LocalizationUtils.Get(LocalizationKey.UI_RECONNECT_HELPER_DIALOG_NO_INTERNET);
                    case "BAD_VERSION_CAN_RESET":
                    case "BAD_VERSION_USE_LAUNCHER":
                        return AccessibleSpeechUtils.CombineSentences(LocalizationUtils.Get(LocalizationKey.UI_RECONNECT_HELPER_DIALOG_BAD_VERSION_HEADER), LocalizationUtils.Get(LocalizationKey.UI_RECONNECT_HELPER_DIALOG_BAD_VERSION_RESET_BODY));
                    case "INACTIVE_TIMEOUT": return LocalizationUtils.Get(LocalizationKey.UI_RECONNECT_HELPER_DIALOG_INACTIVE_TIMEOUT);
                    case "RESTART_REQUIRED": return LocalizationUtils.Get(LocalizationKey.UI_RECONNECT_HELPER_DIALOG_RESTART_REQUIRED);
                    default: return Text.Get("ACCESSIBILITY_REWRITE_DIALOG_CONNECTION_LOST", "Connection lost");
                }
            }
        }

        // ReconnectHelperDialog.OnReconnectSuccess, before it hides
        internal void OnReconnected()
        {
            AccessibilityMgr.Output(this, LocalizedText.GLOBAL_RECONNECTED);
        }

	private AccessibleMenu m_accessibleMenu;

    internal void ReadAccessibleDialog()
    {
		if (InProgress)
        {
			AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_RECONNECT_HELPER_DIALOG_RECONNECTING));
			return;
        }

		m_accessibleMenu = new AccessibleMenu(this, LocalizedText.GLOBAL_OPTIONS, null, true);

		if (m_continueButton.gameObject.activeInHierarchy)
        {
			m_accessibleMenu.AddOption(m_continueButton.GetText(), () => m_continueButton.TriggerRelease());
        }

		if (m_choiceOneButton.gameObject.activeInHierarchy)
        {
			m_accessibleMenu.AddOption(m_choiceOneButton.GetText(), () => m_choiceOneButton.TriggerRelease());
        }

		if (m_choiceTwoButton.gameObject.activeInHierarchy)
        {
			m_accessibleMenu.AddOption(m_choiceTwoButton.GetText(), () => m_choiceTwoButton.TriggerRelease());
        }

		AccessibilityMgr.ShowUI(this);
		AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_RECONNECT_HELPER_DIALOG_TITLE), true);
		AccessibilityMgr.Output(this, AccessibleMenuText);
		m_accessibleMenu.StartReading();
    }

    public override void HandleAccessibleInput()
    {
		if (InProgress)
        {
			return;
        }

        m_accessibleMenu?.HandleAccessibleInput();
    }

    public override string GetAccessibleHelp()
    {
		if (InProgress)
        {
			return AccessibleSpeechUtils.CombineSentences(LocalizationUtils.Get(LocalizationKey.UI_RECONNECT_HELPER_DIALOG_RECONNECTING), LocalizedText.GLOBAL_PLEASE_WAIT);
        }

		return m_accessibleMenu?.GetHelp();
    }
    }
}

namespace Accessibility
{
    // The Lucky Draw event popup ("Darkmoon Faire Treasures"). Build 54 left it unread ("unknown dialog"), which left
    // players stuck behind it at the main menu; new in the rewrite: its text and rewards, then go to the Lucky Draw or
    // close. (Going there opens build 54's Lucky Draw screen, whose roll only spends Runestones you already have.)
    internal class AccessibleLuckyDrawEventDialog : AccessibleDialog
    {
        private readonly LuckyDrawEventDialog m_dialog;

        internal AccessibleLuckyDrawEventDialog(LuckyDrawEventDialog dialog)
        {
            m_dialog = dialog;
        }

        private AccessibleMenu m_menu;

        internal void ReadPopup()
        {
            AccessibilityMgr.ShowUI(this);
            AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
            AccessibilityMgr.Output(this, GameStrings.Get("GLUE_LUCKY_DRAW_TITLE"));
            var data = m_dialog.Field<LuckyDrawEventDialog.DialogData>("m_data");
            if (!string.IsNullOrEmpty(data?.DescriptionText))
            {
                AccessibilityMgr.Output(this, data.DescriptionText);
            }
            m_menu = new AccessibleMenu(this, null, Close);
            if (data?.RewardList?.Items != null)
            {
                foreach (var reward in data.RewardList.Items)
                {
                    var item = new AccessibleRewardItemDataModel(this, reward);
                    var lines = item.GetLines();
                    string text = lines.Count > 0 ? string.Join(", ", lines) : null;
                    if (!string.IsNullOrEmpty(text))
                    {
                        m_menu.AddOption(text, () => AccessibilityMgr.Output(this, text));
                    }
                }
            }
            m_menu.AddOption(GameStrings.Get("GLUE_LUCKY_DRAW_TITLE"), () => MenuGameExtensions.Call(m_dialog, "NavigateToLuckyDrawAndHidePopup"));
            m_menu.AddOption(GameStrings.Get("GLOBAL_BUTTON_CLOSE"), Close);
            m_menu.StartReading();
        }

        private void Close()
        {
            m_dialog.Hide();
        }

        public override void HandleAccessibleInput()
        {
            m_menu?.HandleAccessibleInput();
        }

        public override string GetAccessibleHelp()
        {
            return m_menu?.GetHelp();
        }
    }
}
