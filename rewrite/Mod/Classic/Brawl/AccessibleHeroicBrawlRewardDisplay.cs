using System.Collections.Generic;

// Rewrite addition (6 December 2026, player report: "Mod broke again on end of tavern brawl"): the rewards at the end of
// a Heroic Brawl run (HeroicBrawlRewardDisplay, shown by the brawl screen once the run is over). The game shows a chest
// to click, plays its opening, then shows the rewards with a Done button. Build 54 had nothing for this screen (its Mac
// port only acknowledged the chest's notice on the main menu, popup-brawl-rewards), so a finished run ended on a silent
// screen. The wording is build 54's, from its other reward chests (AccessibleChestRewardDisplay) and rewards
// (AccessibleRewardData). Driven by the brawl-heroic-* hooks (ClassicBrawl.cs).
namespace Accessibility
{
    internal class AccessibleHeroicBrawlRewardDisplay : AccessibleUI
    {
        private static readonly AccessibleHeroicBrawlRewardDisplay s_instance = new AccessibleHeroicBrawlRewardDisplay();

        internal static AccessibleHeroicBrawlRewardDisplay For(HeroicBrawlRewardDisplay target)
        {
            if (s_instance.m_target != target)
            {
                s_instance.m_target = target;
                s_instance.m_state = State.CHEST;
                s_instance.m_rewards = null;
            }
            return s_instance;
        }

        // The rewards inside the display are read here, all at once: each pack, bag of gold and bottle of dust its
        // opening shows on the way isn't a reward of its own (gap-reward-show leaves them alone)
        internal static bool Owns(Reward reward)
        {
            var display = HeroicBrawlRewardDisplay.Get();
            return reward != null && display != null && reward.transform.IsChildOf(display.transform);
        }

        internal static void Hide(HeroicBrawlRewardDisplay target)
        {
            if (target != null && target == s_instance.m_target)
            {
                AccessibilityMgr.HideUI(s_instance);
                s_instance.m_target = null;
            }
        }

        private enum State { CHEST, OPENING, REWARDS }

        private HeroicBrawlRewardDisplay m_target;
        private State m_state;
        private AccessibleMultilineText m_rewards;

        // ShowRewardChest: the chest, waiting to be opened
        internal void ReadChest()
        {
            m_state = State.CHEST;
            AccessibilityMgr.ShowUI(this);
            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_CHEST_REWARD_DISPLAY_TITLE), true);
            // "Rewards from your last Heroic Brawl", when the chest comes from a notice
            var desc = m_target.m_DescText;
            if (desc != null && desc.activeInHierarchy)
            {
                AccessibilityMgr.Output(this, desc.GetComponentInChildren<UberText>()?.Text);
            }
            AccessibilityMgr.Output(this, GetAccessibleHelp());
        }

        // OnDoneButtonShown: the rewards are out, and Done can be pressed
        internal void ReadRewards()
        {
            m_state = State.REWARDS;
            var lines = new List<string>();
            // "4 Wins!" (or "Reward Pack!" with none)
            var banner = m_target.m_BannerUberText?.Text;
            if (!string.IsNullOrEmpty(banner))
            {
                lines.Add(banner);
            }
            var rewards = m_target.Field<List<RewardData>>("m_Rewards");
            if (rewards != null)
            {
                foreach (var data in rewards)
                {
                    if (data != null)
                    {
                        lines.AddRange(new AccessibleRewardData(this, data).GetLines());
                    }
                }
            }
            if (lines.Count == 0)
            {
                lines.Add(LocalizationUtils.Get(LocalizationKey.UI_REWARD_TITLE));
            }
            m_rewards = new AccessibleMultilineText(this, lines);

            AccessibilityMgr.ShowUI(this);
            m_rewards.ReadAllLines();
            AccessibilityMgr.Output(this, AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
        }

        public void HandleAccessibleInput()
        {
            if (m_target == null)
            {
                return;
            }
            switch (m_state)
            {
                case State.CHEST:
                    if (AccessibleKey.CONFIRM.IsPressed())
                    {
                        m_state = State.OPENING;
                        m_target.m_HeroicRewardChest.TriggerRelease();
                    }
                    break;
                case State.OPENING:
                    if (AccessibleKey.CONFIRM.IsPressed())
                    {
                        AccessibilityMgr.Output(this, LocalizedText.GLOBAL_PLEASE_WAIT);
                    }
                    break;
                case State.REWARDS:
                    if (AccessibleKey.CONFIRM.IsPressed())
                    {
                        m_target.m_DoneButton.TriggerRelease();
                    }
                    else
                    {
                        m_rewards?.HandleAccessibleInput();
                    }
                    break;
            }
        }

        public string GetAccessibleHelp()
        {
            switch (m_state)
            {
                case State.CHEST:
                    return LocalizationUtils.Format(LocalizationKey.UI_CHEST_REWARD_DISPLAY_HELP, AccessibleKey.CONFIRM);
                case State.OPENING:
                    return LocalizedText.GLOBAL_PLEASE_WAIT;
                default:
                    return AccessibleSpeechUtils.CombineSentences(LocalizationUtils.Get(LocalizationKey.UI_REWARD_HELP), AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
            }
        }
    }
}
