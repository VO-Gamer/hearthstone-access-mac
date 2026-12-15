using System.Collections.Generic;

// Build 54's accessibility blocks from MatchingPopupDisplay (finding an opponent), LoadingPopupDisplay (loading a
// game) with their shared TransitionPopup helpers, and FatalErrorScreen, each moved into its own class beside the
// game object. The code is build 54's. ClassicPopups.cs drives them.
namespace Accessibility
{
    internal abstract class AccessibleTransitionPopup : AccessibleUI
    {
        protected TransitionPopup m_target;
        protected UberText m_title => m_target.m_title;
        protected UIBButton m_cancelButton => m_target.m_cancelButton;

        public abstract void HandleAccessibleInput();
        public abstract string GetAccessibleHelp();

        // MatchingPopupDisplay.Show / LoadingPopupDisplay.Show (build 54 added the latter's override)
        internal void OnShow()
        {
            AccessibilityMgr.ShowUI(this);
            var title = m_title.Text;
            var popup = m_target;
            HearthstoneAccess.Beside.Value("matchmaking", "title", title, () => HearthstoneAccess.MenuData.MatchingTitle(popup, title)); // roadmap Phase 6, log only
            AccessibilityMgr.Output(this, title, true);
            AccessibilityMgr.Output(this, LocalizedText.GLOBAL_PLEASE_WAIT);
        }

        // Build 54's TransitionPopup additions

	protected void HandleCancelButtonInput()
	{
		if (AccessibleKey.BACK.IsPressed() && m_cancelButton != null && m_cancelButton.isActiveAndEnabled)
		{
			m_cancelButton.TriggerRelease();
		}
	}

	protected string HandleCancelButtonHelp()
	{
		var lines = new List<string>();
		lines.Add(m_title.Text);

		if (m_cancelButton != null && m_cancelButton.isActiveAndEnabled)
		{
			lines.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_CANCEL_HELP, AccessibleKey.BACK));
		}
		else
		{
			lines.Add(LocalizedText.GLOBAL_PLEASE_WAIT);
		}

		return AccessibleSpeechUtils.CombineLines(lines);
	}
    }

    internal class AccessibleLoadingPopupDisplay : AccessibleTransitionPopup
    {
        private static readonly AccessibleLoadingPopupDisplay s_instance = new AccessibleLoadingPopupDisplay();

        internal static AccessibleLoadingPopupDisplay For(LoadingPopupDisplay target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

	public override void HandleAccessibleInput()
    {
		HandleCancelButtonInput();
    }

    public override string GetAccessibleHelp()
    {
		return HandleCancelButtonHelp();
    }
    }

    internal class AccessibleMatchingPopupDisplay : AccessibleTransitionPopup
    {
        private static readonly AccessibleMatchingPopupDisplay s_instance = new AccessibleMatchingPopupDisplay();

        internal static AccessibleMatchingPopupDisplay For(MatchingPopupDisplay target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        private MatchingQueueTab m_queueTab => m_target.m_queueTab;

	public override void HandleAccessibleInput()
	{
		if (AccessibleKey.BACK.IsPressed())
		{
			HandleCancelButtonInput();
		}
		else if (AccessibleKey.SPACE.IsPressed() && m_queueTab != null && m_queueTab.isActiveAndEnabled)
		{
			var lines = new List<string>();
			if (m_queueTab.m_waitTime.isActiveAndEnabled && !m_queueTab.m_waitTime.isHidden())
			{
				var tab = m_queueTab;
				HearthstoneAccess.Beside.Value("matchmaking", "time in queue", tab.m_waitTime.Text, () => HearthstoneAccess.MenuData.QueueWaitTime(tab)); // roadmap Phase 6, log only
				lines.Add($"{LocalizationUtils.Format(LocalizationKey.GLOBAL_GAME_QUEUE_WAIT_TIME)}: {m_queueTab.m_waitTime.Text}");
			}

			if (m_queueTab.m_waitTime.isActiveAndEnabled && !m_queueTab.m_queueTime.isHidden())
			{
				lines.Add($"{LocalizationUtils.Format(LocalizationKey.GLOBAL_GAME_QUEUE_TIME_IN_QUEUE)}: {m_queueTab.m_queueTime.Text}");
			}

			if (lines.Count != 0)
			{
				AccessibilityMgr.Output(this, AccessibleSpeechUtils.CombineLines(lines));
			}
		}
	}

	public override string GetAccessibleHelp()
	{
		var lines = new List<string>();
		lines.Add(m_title.Text);

		bool shouldShowPleaseWait = true;

		if (m_cancelButton != null && m_cancelButton.isActiveAndEnabled)
		{
			lines.Add(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_CANCEL_HELP, AccessibleKey.BACK));
			shouldShowPleaseWait = false;
		}

		if (m_queueTab != null && m_queueTab.isActiveAndEnabled)
		{
			lines.Add(LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_READ_DETAILS, AccessibleKey.SPACE));
			shouldShowPleaseWait = false;
		}

		if (shouldShowPleaseWait)
		{
			lines.Add(LocalizedText.GLOBAL_PLEASE_WAIT);
		}

		return AccessibleSpeechUtils.CombineLines(lines);
	}
    }

    internal class AccessibleFatalErrorScreen : AccessibleScreen
    {
        private static readonly AccessibleFatalErrorScreen s_instance = new AccessibleFatalErrorScreen();

        internal static AccessibleFatalErrorScreen For(FatalErrorScreen target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        private FatalErrorScreen m_target;
        private UberText m_closedSignTitle => m_target.m_closedSignTitle;
        private UberText m_closedSignText => m_target.m_closedSignText;

	internal void ReadScreen()
    {
		AccessibilityMgr.SetScreen(this);
		AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.SCREEN_FATAL_ERROR_SCREEN_TITLE));

		if (m_closedSignTitle != null && m_closedSignTitle.Text != null)
        {
			// FatalErrorScreen.Awake: the sign's title and the first error message, or "reconnecting" (roadmap Phase 6, log only)
			HearthstoneAccess.Beside.Value("error screen", "title", m_closedSignTitle.Text, () => GameStrings.Get("GLOBAL_SPLASH_CLOSED_SIGN_TITLE"));
			AccessibilityMgr.Output(this, m_closedSignTitle.Text);
        }

		if (m_closedSignText != null && m_closedSignText.Text != null)
        {
			var shown = m_closedSignText.Text;
			HearthstoneAccess.Beside.Value("error screen", "text", shown, () => HearthstoneAccess.MenuData.ClosedSignText(shown));
			AccessibilityMgr.Output(this, m_closedSignText.Text);
        }

        AccessibilityMgr.Output(this, GetHelp());
    }

    public void HandleInput()
    {
		if (AccessibleKey.CONFIRM.IsPressed())
        {
			Hearthstone.HearthstoneApplication.Get().Exit();
        }
    }

    public string GetHelp()
    {
		return LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_EXIT, AccessibleKey.CONFIRM);
    }

    public void OnGainedFocus()
    {
    }
    }
}
