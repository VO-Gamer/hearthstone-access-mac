using System.Collections.Generic;
using UnityEngine;
using static RewardBoxesDisplay;

// Build 54's accessibility block from RewardBoxesDisplay (reward chests, such as the Arena's end-of-run rewards),
// moved into its own class beside the game object. Build 54 kept its own list of the boxes and a count of the ones
// still flying in; here the boxes are collected from RewardPackageOnComplete (which the game calls when a box lands)
// and a box counts as ready once its colliders are on again (what RewardPackageActivate does half a second later,
// right where build 54 counted it down). ClassicArena.Frame watches for that.
namespace Accessibility
{
    internal class AccessibleRewardBoxesDisplay : AccessibleUI
    {
        private static readonly AccessibleRewardBoxesDisplay s_instance = new AccessibleRewardBoxesDisplay();

        internal static AccessibleRewardBoxesDisplay Get() => s_instance;

        private RewardBoxesDisplay m_target;

        private List<RewardData> CurrentPageRewards => typeof(RewardBoxesDisplay).GetProperty("CurrentPageRewards", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.GetValue(m_target) as List<RewardData>;

        private List<RewardBoxData> m_rewardsBoxData = new List<RewardBoxData>();
        private int m_expectedBoxes;
        private int m_pendingAnimations;
        private bool m_waiting;

        // RewardBoxesDisplay.AnimateRewards, before it runs (build 54 showed the popup first)
        internal void OnAnimateRewardsStarting(RewardBoxesDisplay target)
        {
            m_target = target;
            m_rewardsBoxData.Clear();
            m_accessibleRewardPackages = null;
            m_expectedBoxes = 0;
            m_pendingAnimations = 0;
            m_waiting = false;
            AccessibilityMgr.ShowUI(this);
        }

        // ...and after it set the boxes flying: the ones with an animation (build 54 counted the same ones)
        internal void OnAnimateRewardsStarted(RewardBoxesDisplay target)
        {
            if (target != m_target)
            {
                return;
            }
            foreach (var instance in target.Field<List<GameObject>>("m_rewardPackageInstances") ?? new List<GameObject>())
            {
                if (instance != null && instance.GetComponent<PlayMakerFSM>() != null)
                {
                    m_expectedBoxes++;
                }
            }
            m_pendingAnimations = m_expectedBoxes;
            m_waiting = m_expectedBoxes > 0;
        }

        // RewardBoxesDisplay.RewardPackageOnComplete: a box landed
        internal void OnBoxLanded(RewardBoxesDisplay target, RewardBoxData boxData)
        {
            if (target == m_target && boxData != null && !m_rewardsBoxData.Contains(boxData))
            {
                m_rewardsBoxData.Add(boxData);
            }
        }

        // Every frame: boxes whose colliders are back on are ready to open
        internal void Watch()
        {
            if (!m_waiting || m_target == null)
            {
                return;
            }
            int ready = 0;
            foreach (var box in m_rewardsBoxData)
            {
                var collider = box?.m_GameObject != null ? box.m_GameObject.GetComponentInChildren<Collider>() : null;
                if (collider != null && collider.enabled)
                {
                    ready++;
                }
            }
            m_pendingAnimations = m_expectedBoxes - ready;
            if (m_pendingAnimations <= 0 && m_rewardsBoxData.Count == m_expectedBoxes)
            {
                m_waiting = false;
                m_pendingAnimations = 0;
                m_rewardsBoxData.Sort((a, b) => a.m_Index.CompareTo(b.m_Index));
                OnAllRewardPackagesActivated();
            }
        }

        // RewardBoxesDisplay.OnDoneButtonPressed on the last page
        internal void OnClosed(RewardBoxesDisplay target)
        {
            if (target == m_target)
            {
                m_waiting = false;
                AccessibilityMgr.HideUI(this);
            }
        }

        // Build 54's code from here (OnRewardPackageActivated, once the last box is ready)

	private AccessibleListOfItems<AccessibleRewardPackage> m_accessibleRewardPackages;

    private void OnAllRewardPackagesActivated()
    {
		var rewards = CurrentPageRewards;
		List<AccessibleRewardPackage> rewardPackages = new List<AccessibleRewardPackage>(m_rewardsBoxData.Count);
		m_rewardsBoxData.ForEach(r => rewardPackages.Add(new AccessibleRewardPackage(this, r, rewards[r.m_RewardPackage.m_RewardIndex])));
		m_accessibleRewardPackages = new AccessibleListOfItems<AccessibleRewardPackage>(this, rewardPackages);

		var numRewardPackages = m_rewardsBoxData.Count;

		AccessibilityMgr.Output(this, LocalizationUtils.Format(LocalizationKey.UI_REWARD_BOXES_DISPLAY_TITLE, numRewardPackages));
        m_accessibleRewardPackages.StartReading();
    }

    public void HandleAccessibleInput()
    {
		if (AccessibleKey.CONFIRM.IsPressed())
        {
			if (AllPackagesOpened())
            {
                var bonusNext = m_target.m_BonusLootNextButton;
                var advance = bonusNext != null && bonusNext.gameObject.activeInHierarchy
                    ? bonusNext
                    : m_target.m_DoneButton;
                if (advance != null && advance.gameObject.activeInHierarchy &&
                    m_target.Field<bool>("m_doneButtonFinishedShown"))
                {
                    // The game installs the release listener when it enables the button's colliders.
                    foreach (var collider in advance.GetComponentsInChildren<Collider>())
                    {
                        if (collider.enabled)
                        {
                            advance.TriggerRelease();
                            return;
                        }
                    }
                }
                AccessibilityMgr.Output(this, LocalizedText.GLOBAL_PLEASE_WAIT);
            }
			else
            {
                var focusedPackage = m_accessibleRewardPackages?.GetItemBeingRead();

                if (focusedPackage != null && !focusedPackage.Open)
                {
                    focusedPackage.RewardBoxData.m_RewardPackage.TriggerPress();
                    focusedPackage.Open = true;
                    focusedPackage.ReadAllLines();

                    OnRewardPackageOpened();
                }
            }
        }
		else
        {
			m_accessibleRewardPackages?.HandleAccessibleInput();
        }
    }

    private void OnRewardPackageOpened()
    {
		if (AllPackagesOpened())
        {
            AccessibilityMgr.Output(this, GetAccessibleHelp());
        }
    }

    public string GetAccessibleHelp()
    {
		if (m_pendingAnimations > 0)
        {
			return LocalizedText.GLOBAL_PLEASE_WAIT;
        }
		else if (AllPackagesOpened())
        {
			return AccessibleSpeech.PRESS_ENTER_TO_CONTINUE;
        }
        else
        {
			return LocalizationUtils.Format(LocalizationKey.UI_REWARD_BOXES_DISPLAY_HELP, AccessibleKey.CONFIRM);
        }
    }

	private bool AllPackagesOpened()
    {
		if (m_pendingAnimations > 0)
        {
			return false;
        }

		return GetNumOpenPackages() == m_rewardsBoxData.Count;
    }

    private int GetNumOpenPackages()
    {
        if (m_accessibleRewardPackages == null)
        {
			return 0;
        }
		else
        {
			var ret = 0;
			foreach (var package in m_accessibleRewardPackages.Items)
            {
				if (package.Open)
                {
					ret++;
                }
            }

			return ret;
        }
    }
    }
}
