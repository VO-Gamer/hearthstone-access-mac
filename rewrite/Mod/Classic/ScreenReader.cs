using System;

namespace Accessibility
{
    // macOS port: speech goes through MacSpeech (VoiceOver or the system voice) instead of Tolk
    class ScreenReader
    {
        internal static bool Output(string text, bool interrupt=false)
        {
            if (text.Length == 0)
            {
                return false;
            }

            bool success = MacSpeech.Output(text, interrupt);

            AccessibilityUtils.LogDebug($"Output to screen reader (success={success}): {text}");

            return success;
        }

        internal static void Load()
        {
            MacSpeech.Load();
        }

        internal static void Unload()
        {
            MacSpeech.Unload();
        }

        internal static bool IsUsingSAPI()
        {
            return MacSpeech.IsUsingSystemVoice();
        }

        internal static void Interrupt()
        {
            MacSpeech.Interrupt();
        }
    }
}
