namespace Accessibility
{
    internal interface AccessibleScreen : AccessibleComponent
    {
        void HandleInput();

        string GetHelp();

        void OnGainedFocus();
    }
}