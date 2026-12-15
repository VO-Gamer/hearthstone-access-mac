using System.Collections.Generic;

// Build 54's accessibility block from Reward (a reward shown on its own: after a game, from a chest or a quest), moved
// into its own class beside the game object. Reward.Show read it; its hides closed it. ClassicGaps.cs drives it.
namespace Accessibility
{
    internal class AccessibleRewardPopup : AccessibleUI
    {
        private static readonly Dictionary<Reward, AccessibleRewardPopup> s_popups = new Dictionary<Reward, AccessibleRewardPopup>();

        internal static AccessibleRewardPopup For(Reward reward)
        {
            if (reward == null)
            {
                return null;
            }
            foreach (var dead in new List<Reward>(s_popups.Keys))
            {
                if (dead == null)
                {
                    s_popups.Remove(dead);
                }
            }
            if (!s_popups.TryGetValue(reward, out var popup))
            {
                popup = new AccessibleRewardPopup { m_reward = reward };
                s_popups[reward] = popup;
            }
            return popup;
        }

        // Only the ones already made (hiding a reward that was never read does nothing)
        internal static AccessibleRewardPopup Existing(Reward reward) => reward != null && s_popups.TryGetValue(reward, out var popup) ? popup : null;

        private Reward m_reward;

        // Build 54's code from here

	private AccessibleRewardData m_accessibleReward;

	internal void ReadReward()
	{
		AccessibilityMgr.ShowUI(this);

		m_accessibleReward = new AccessibleRewardData(this, m_reward.Data);

		AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_REWARD_TITLE));
		m_accessibleReward.ReadAllLines();
	}

	public void HandleAccessibleInput()
	{
		if (AccessibleKey.CONFIRM.IsPressed())
		{
			var endGameScreen = m_reward.GetComponentInParent<EndGameScreen>();
			if (endGameScreen != null)
			{
				endGameScreen.m_hitbox.TriggerRelease();
			}
			else
			{
				AccessibleInputMgr.ClickCenterOfScreen();
			}
		}
		else
		{
			m_accessibleReward?.HandleAccessibleInput();
		}
	}

	public string GetAccessibleHelp()
	{
		var helpText = LocalizationUtils.Get(LocalizationKey.UI_REWARD_HELP);
		var continueHelp = AccessibleSpeech.PRESS_ENTER_TO_CONTINUE;

		return AccessibleSpeechUtils.CombineSentences(helpText, continueHelp);
	}
    }
}
