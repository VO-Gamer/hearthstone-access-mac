// Build 54's accessibility block from CollectionManagerSpinnerPopup (the popup while a deck is saved, renamed or made
// from a code: waiting, then success or failure), moved into its own class beside the game object. ClassicGaps.cs
// drives it.
namespace Accessibility
{
    internal class AccessibleSpinnerPopup : AccessibleUI
    {
        private static readonly AccessibleSpinnerPopup s_instance = new AccessibleSpinnerPopup();

        internal static AccessibleSpinnerPopup Get() => s_instance;

        private CollectionManagerSpinnerPopup m_target;

        internal AccessibleSpinnerPopup Attach(CollectionManagerSpinnerPopup target)
        {
            m_target = target;
            return this;
        }

        // Success, Failure or Timeout: the OK button is up
        private bool Finished
        {
            get
            {
                var state = m_target?.Field<object>("m_currentState")?.ToString();
                return state == "Success" || state == "Failure" || state == "Timeout";
            }
        }

        // CollectionManagerSpinnerPopup.SetupPopupText and StartTimeoutState: fixed game strings, the failure's body
        // chosen by the popup's state (roadmap Phase 6, log only)
        internal void OnWaiting()
        {
            HearthstoneAccess.Beside.Value("deck code spinner", "waiting", m_target.m_waitingText.Text, () => GameStrings.Get("GLUE_COLLECTION_SPINNER_WAITING"));
            AccessibilityMgr.Output(this, m_target.m_waitingText.Text);
        }

        internal void OnSuccess()
        {
            HearthstoneAccess.Beside.Value("deck code spinner", "success", m_target.m_successHeadlineText.Text, () => GameStrings.Get("GLUE_COLLECTION_SPINNER_SUCCESS_HEADLINE"));
            AccessibilityMgr.Output(this, m_target.m_successHeadlineText.Text);
            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_CONTINUE, AccessibleKey.CONFIRM));
        }

        internal void OnFailure()
        {
            var timedOut = m_target.Field<object>("m_currentState")?.ToString() == "Timeout";
            HearthstoneAccess.Beside.Value("deck code spinner", "failure", m_target.m_failHeadlineText.Text, () => GameStrings.Get("GLUE_COLLECTION_SPINNER_FAIL_HEADLINE"));
            HearthstoneAccess.Beside.Value("deck code spinner", "failure details", m_target.m_failDetailsText.Text,
                () => GameStrings.Get(timedOut ? "GLUE_COLLECTION_SPINNER_TIMEOUT_BODY" : "GLUE_COLLECTION_SPINNER_FAIL_BODY"));
            AccessibilityMgr.Output(this, m_target.m_failHeadlineText.Text);
            AccessibilityMgr.Output(this, m_target.m_failDetailsText.Text);
            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_CONTINUE, AccessibleKey.CONFIRM));
        }

        public void HandleAccessibleInput()
        {
            if (Finished && AccessibleKey.CONFIRM.IsPressed())
            {
                m_target.m_okButton.TriggerRelease();
            }
        }

        public string GetAccessibleHelp()
        {
            return Finished ? LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_CONTINUE, AccessibleKey.CONFIRM) : LocalizedText.GLOBAL_LOADING;
        }
    }
}
