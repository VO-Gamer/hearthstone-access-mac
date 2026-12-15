using System;
using System.Linq;
using UnityEngine;

// Rewrite addition (22 November 2026): the older adventures' Class Challenges (Naxxramas, Blackrock Mountain, the
// League of Explorers, Karazhan; AdventureClassChallenge). Build 54 didn't list this mode. A menu of the unlocked
// challenges: its name, title and "completed"; Enter selects it (the game shows its description, which is said) and
// starts it, Backspace goes back. AccessibleAdventureScene.OnSubSceneLoaded opens it once the subscene has loaded.
namespace Accessibility
{
    internal class AccessibleClassChallenge : AccessibleScreen
    {
        private static readonly AccessibleClassChallenge s_instance = new AccessibleClassChallenge();

        internal static AccessibleClassChallenge Get() => s_instance;

        private AdventureClassChallenge m_target;
        private AccessibleMenu m_menu;

        internal void Open()
        {
            m_target = UnityEngine.Object.FindFirstObjectByType<AdventureClassChallenge>();
            if (m_target == null)
            {
                AccessibilityUtils.LogDebug("class challenge: screen not found");
                return;
            }
            AdventureConfig config = AdventureConfig.Get();
            string title = GameUtils.GetAdventureDataRecord((int)config.GetSelectedAdventure(), (int)config.GetSelectedMode())?.Name ?? "";
            m_menu = new AccessibleMenu(this, title, () => m_target?.m_BackButton?.TriggerRelease());
            var buttons = m_target.m_ChallengeButtonContainer.GetComponentsInChildren<AdventureClassChallengeButton>(true)
                .Where(b => b != null && b.gameObject.activeInHierarchy).ToList();
            int selected = 0;
            var last = (int)config.GetLastSelectedMission();
            foreach (var button in buttons)
            {
                var record = GameDbf.Scenario.GetRecord(button.m_ScenarioID);
                string label = record?.Name?.GetString() ?? button.m_Text?.Text ?? "";
                string shortName = button.m_Text?.Text;
                if (!string.IsNullOrEmpty(shortName) && shortName != label)
                {
                    label = shortName + ": " + label;
                }
                if (AdventureProgressMgr.Get().HasDefeatedScenario(button.m_ScenarioID))
                {
                    label += ", " + LocalizationUtils.Format(LocalizationKey.SCREEN_ADVENTURE_SCREEN_MISSION_COMPLETED);
                }
                if (button.m_ScenarioID == last)
                {
                    selected = m_menu.GetNumItems();
                }
                var b = button;
                m_menu.AddOption(label, () => Play(b));
            }
            AccessibilityMgr.SetScreen(this);
            m_menu.SetIndex(selected);
            m_menu.StartReading();
        }

        private void Play(AdventureClassChallengeButton button)
        {
            button.TriggerRelease();
            var challenge = m_target;
            HearthstoneAccess.Beside.Value("class challenge", "description", m_target.m_ChallengeDescription?.Text, () => HearthstoneAccess.MenuData.ChallengeDescription(challenge)); // roadmap Phase 6, log only
            AccessibilityMgr.Output(this, m_target.m_ChallengeDescription?.Text);
            if (m_target.m_PlayButton != null && m_target.m_PlayButton.IsEnabled())
            {
                m_target.m_PlayButton.TriggerRelease();
            }
        }

        public void HandleInput()
        {
            if (m_target == null)
            {
                return;
            }
            m_menu?.HandleAccessibleInput();
        }

        public string GetHelp() => m_menu?.GetHelp() ?? "";

        public void OnGainedFocus()
        {
            m_menu?.StartReading();
        }
    }
}
