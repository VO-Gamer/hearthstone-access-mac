using System.Collections.Generic;
using UnityEngine;

// Rewrite addition (22 November 2026): the victory screen after beating the Lich King in The Frozen Throne
// (VictoryScreenICCFinale). Build 54 didn't handle it and the game froze there for a screen reader user: Enter does
// nothing until Tirion's and your hero's lines have played, and then a postcard with your new death knight comes up
// that only its own Continue button closes. This says when Enter works, reads the postcard and lets Enter close it.
// The prologue's victory screens (beating the Lich King the first time) get the "Press Enter to continue" too, and on
// all three it's said only then (not also when the XP bar finishes, before Enter works).
// ClassicHooks.Frame runs it each frame.
namespace Accessibility
{
    internal static class IccFinaleScreen
    {
        private static EndGameScreen s_screen;
        private static bool s_saidContinue, s_readPostcard;

        // The victory screens that take Enter only once their lines have played (the finale, and the Lich King
        // prologue's: Jaina's or Finley's). They show their continue text at that moment, and Frame says so then, so the
        // end screen's usual "Press Enter to continue" (ClassicEndScreen, the two scoop) isn't said on them: it came
        // about 20 seconds before Enter did anything.
        internal static bool WaitsForLines(EndGameScreen screen) => screen is VictoryScreenICCFinale || screen is VictoryScreenICCPrologue || screen is VictoryScreenFinleyBubbleHearth;

        internal static void Frame()
        {
            var any = EndGameScreen.Get();
            if (!WaitsForLines(any))
            {
                s_screen = null;
                return;
            }
            if (any != s_screen)
            {
                s_screen = any;
                s_saidContinue = s_readPostcard = false;
            }
            var screen = any as VictoryScreenICCFinale;
            bool dismissed = screen != null && screen.Field<bool>("m_dismissedTwoScoops");
            if (!s_saidContinue && !dismissed && any.m_continueText != null && any.m_continueText.gameObject.activeInHierarchy)
            {
                // The victory lines have finished: Enter (the screen's hitbox) now moves on
                s_saidContinue = true;
                AccessibilityMgr.Output(AccessibleEndGameScreen.Get(), AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
            }
            if (screen != null && !s_readPostcard && dismissed && screen.m_HeroPostcard != null && screen.m_HeroPostcard.activeInHierarchy)
            {
                s_readPostcard = true;
                var lines = new List<string>();
                AddText(lines, screen.m_HeroNameText);
                AddText(lines, screen.m_HeroDescriptionText);
                var button = screen.m_ContinueButton;
                AccessibleEndGameScreen.Get().ShowOverlay(lines, () => button?.TriggerRelease());
            }
        }

        private static void AddText(List<string> lines, UberText text)
        {
            var value = text?.Text;
            if (!string.IsNullOrWhiteSpace(value))
            {
                lines.Add(value);
            }
        }
    }
}
