using System;
using System.Collections.Generic;

// Build 54's AccessibleTutorialProgressScreen (the screen between tutorial fights). Build 54 made the game's
// OnPlayButton and OnRewardChest internal to call them; here they're called by reflection. ClassicTutorial.cs drives it.
namespace Accessibility
{
    class AccessibleTutorialProgressScreen : AccessibleScreen
    {
        private static AccessibleTutorialProgressScreen s_instance = new AccessibleTutorialProgressScreen();

        internal static AccessibleTutorialProgressScreen Get()
        {
            return s_instance;
        }

        private enum AccessibleTutorialProgressScreenState {
            READY_TO_START,
            WAITING_FOR_ANIMATIONS,
            REWARD_CHEST_SHOWN
        }

        private AccessibleTutorialProgressScreenState m_curState;

        private (string, string) GetProgressMessage(TutorialProgress progress)
        {
            switch (progress)
            {
                case TutorialProgress.NOTHING_COMPLETE:
                return ("", LocalizationUtils.Get(LocalizationKey.NEW_TUTORIAL_NEXT_REXXAR));
                case TutorialProgress.REXXAR_COMPLETE:
                return (LocalizationUtils.Get(LocalizationKey.NEW_TUTORIAL_DEFEATED_REXXAR), LocalizationUtils.Get(LocalizationKey.NEW_TUTORIAL_NEXT_GARROSH));
                case TutorialProgress.GARROSH_COMPLETE:
                return (LocalizationUtils.Get(LocalizationKey.NEW_TUTORIAL_DEFEATED_GARROSH), LocalizationUtils.Get(LocalizationKey.NEW_TUTORIAL_NEXT_LICH_KING));
                case TutorialProgress.LICH_KING_COMPLETE:
                return (LocalizationUtils.Get(LocalizationKey.NEW_TUTORIAL_DEFEATED_LICH_KING), "");
                default:
                AccessibilityUtils.LogFatalError("Tutorial progress screen encountered an unknown tutorial progress state: " + Enum.GetName(typeof(TutorialProgress), progress));
                return ("", "");
            }
        }

        public void OnStartTutorial()
        {
            AccessibilityMgr.SetScreen(this);
            AccessibilityMgr.Output(this, LocalizedText.TUTORIAL_LOADING_TUTORIAL);
            AccessibilityMgr.Output(this, LocalizedText.GLOBAL_PLEASE_WAIT);
            AccessibilityMgr.TransitioningScreens();
        }

        public void OnUpdateProgress(TutorialProgress progress)
        {
            AccessibilityMgr.SetScreen(this);
            var msg = GetProgressMessage(progress);
            AccessibilityMgr.Output(this, msg.Item1);
            AccessibilityMgr.Output(this, msg.Item2);
            AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_CONTINUE, AccessibleKey.CONFIRM));
            m_curState = (progress == TutorialProgress.LICH_KING_COMPLETE) ? AccessibleTutorialProgressScreenState.REWARD_CHEST_SHOWN : AccessibleTutorialProgressScreenState.READY_TO_START;
            m_rewardChestScreen = null;
        }

        public void HandleInput()
        {
            if (AccessibleKey.CONFIRM.IsPressed() && m_curState == AccessibleTutorialProgressScreenState.READY_TO_START)
            {
                var screen = TutorialProgressScreen.Get();
                if (screen != null)
                {
                    // Rewrite fix: the game's handler looks for a game each time it's called (its play button is
                    // switched off only for clicks), so a second Enter while the game is being found waits instead
                    ClassicGame.PressOnce(this, () => MenuGameExtensions.Call(screen, "OnPlayButton", new object[] { null }));
                }
            }
            else if (AccessibleKey.CONFIRM.IsPressed() && m_curState == AccessibleTutorialProgressScreenState.REWARD_CHEST_SHOWN)
            {
                var screen = TutorialProgressScreen.Get();
                // Once only (a second Enter before the reward appears would open a second one), and not after the
                // screen has gone
                if (screen == null || !ReferenceEquals(m_rewardChestScreen, null))
                {
                    return;
                }
                m_rewardChestScreen = screen;
                MenuGameExtensions.Call(screen, "OnRewardChest", new object[] { null });
            }
        }

        // The screen whose reward chest was opened, until its reward (the Mage) is closed. The game goes on to the main
        // menu only on a click on the reward (OnRewardDismissed); build 54 gave the reward the same call for when it
        // closes, so closing it with Enter (AccessibleRewardScroll) goes on here. The screen is destroyed by then
        // (it hides itself as the reward opens), but its method only needs the end screen it was given.
        private TutorialProgressScreen m_rewardChestScreen;

        internal void OnRewardClosed()
        {
            var screen = m_rewardChestScreen;
            m_rewardChestScreen = null;
            if (!ReferenceEquals(screen, null) && SceneMgr.Get()?.GetMode() == SceneMgr.Mode.GAMEPLAY)
            {
                MenuGameExtensions.Call(screen, "OnRewardDismissed", new object[] { null });
            }
        }

        public string GetHelp()
        {
            switch (m_curState)
            {
                case AccessibleTutorialProgressScreenState.READY_TO_START:
                    return AccessibleSpeech.PRESS_ENTER_TO_START;
                case AccessibleTutorialProgressScreenState.REWARD_CHEST_SHOWN:
                return LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_CONTINUE, AccessibleKey.CONFIRM);
                default:
                    return "";
            }
        }

        public void OnGainedFocus()
        {
        }

    }
}
