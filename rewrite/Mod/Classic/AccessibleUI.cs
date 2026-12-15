namespace Accessibility
{
    internal interface AccessibleUI : AccessibleComponent
    {
        void HandleAccessibleInput();

        string GetAccessibleHelp();
    }

    // Rewrite (7 December 2026): a popup that reads itself again when the popup on top of it closes
    // (AccessibilityMgr.OnUIPopped). Build 54 did that only for screens (AccessibleScreen.OnGainedFocus), so after an
    // adventure the reward scroll under the "Cleared!" banner stayed silent once the banner closed.
    internal interface AccessibleRefocusableUI : AccessibleUI
    {
        void OnGainedFocus();
    }
}