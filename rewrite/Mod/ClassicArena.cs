using System;
using Accessibility;
using PegasusShared;
using Assets;
using PegasusUtil;

namespace HearthstoneAccess
{
    // Build 54's Arena (Classic/Arena): the landing page, the draft and redraft, the legendary package popup and the
    // reward boxes, driven by its calls in the game's Arena classes: the arena-* hooks. They're optional: one a game
    // update breaks only loses that action. Calls build 54 made inside coroutines are detected each frame (Frame).
    internal static class ClassicArena
    {
        private static void Guard(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                ModLog.Error($"classic arena {what} failed: {e}");
            }
        }

        private static void After(string id, Action<object, object[], object> handler) => Hooks.Postfix(id, (i, a, r) => Guard(id, () => handler(i, a, r)));

        private static void Before(string id, Action<object, object[]> handler) => Hooks.Prefix(id, (i, a) =>
        {
            Guard(id, () => handler(i, a));
            return false;
        });

        private static AccessibleDraftDisplay Draft(object instance) => AccessibleDraftDisplay.Get().Attach(instance as DraftDisplay);

        private static AccessibleArenaLandingPage Landing => AccessibleArenaLandingPage.Get().Attach(ArenaLandingPageManager.Get());

        private static ArenaSessionState s_stateBefore;

        internal static void Register()
        {
            // DraftDisplay
            Before("arena-hero-clicked", (i, a) => Draft(i).OnHeroClicked((int)a[0]));
            After("arena-edit-tray", (i, a, r) => Draft(i).OnEditDeckTraySetUp());
            After("arena-midrun", (i, a, r) => AccessibilityMgr.HideUI(Draft(i)));
            Before("arena-package-confirm", (i, a) =>
            {
                // Build 54 told the popup how many cards to wait for before reading it
                var display = i as DraftDisplay;
                int index = (int)a[0];
                if (display?.Field<object>("m_choices") is System.Collections.IList choices && index >= 0 && index < choices.Count)
                {
                    var popup = display.Field<PackageCardsPopup>("m_packageCardsPopup");
                    var ids = choices[index]?.Field<System.Collections.Generic.List<string>>("m_packageCardIds");
                    if (popup != null && ids != null)
                    {
                        AccessiblePackageCardsPopup.Get().Attach(popup).SetExpectedPackageSize(ids.Count);
                    }
                }
            });
            After("arena-remove-card", (i, a, r) =>
            {
                if (r is bool removed && removed)
                {
                    Draft(i).OnCardRemovedFromDeck();
                }
            });
            After("arena-reset-drag", (i, a, r) => Draft(i).OnDragStateReset());
            After("arena-choices-shown", (i, a, r) => Draft(i).SetupAccessibleChoices());
            After("arena-screen-event", (i, a, r) =>
            {
                if (a[0] as string == "REWARDCHEST_CLAIMED" && i.Field<RewardBoxesDisplay>("m_rewardBoxesDisplay") != null)
                {
                    Landing.SetProcessingRewardsPopupForAccessibility(true);
                }
            });
            Before("arena-rewards-done", (i, a) =>
            {
                if (i is DraftDisplay display && display != null)
                {
                    Landing.SetProcessingRewardsPopupForAccessibility(false);
                }
            });

            // ArenaLandingPageManager
            Before("arena-session-state", (i, a) => s_stateBefore = AccessibleArenaLandingPage.Get().Attach(i as ArenaLandingPageManager).StateBefore((bool)a[1]));
            After("arena-session-state", (i, a, r) => AccessibleArenaLandingPage.Get().Attach(i as ArenaLandingPageManager).OnSessionStateUpdated(s_stateBefore, (ArenaSessionState)a[0]));
            After("arena-toggle-underground", (i, a, r) =>
            {
                if (GameModeUtils.HasUnlockedMode(Global.UnlockableGameMode.UNDERGROUND_ARENA))
                {
                    AccessibleArenaLandingPage.Get().Attach(i as ArenaLandingPageManager).OnUndergroundToggled();
                }
            });
            // Build 54 skipped the Arena's first-time introductions (they can't be read): the coroutine checks these
            // options, so they're set before it runs. The game sets HAS_SEEN_FORGE itself right after.
            Before("arena-ftux", (i, a) =>
            {
                if (AccessibilityMgr.IsAccessibilityEnabled())
                {
                    Options.Get().SetBool(Option.HAS_SEEN_FORGE_REVAMP_UNDERGROUND, true);
                    Options.Get().SetBool(Option.HAS_SEEN_FORGE, true);
                }
            });

            // DraftManager.ShowArenaPopup_DualClass: build 54 skipped this popup ("broken popup") and went straight on
            Hooks.Prefix("arena-dual-class", (i, a) =>
            {
                if (!AccessibilityMgr.IsAccessibilityEnabled())
                {
                    return false;
                }
                Guard("dual class popup", () => (a[0] as Action)?.Invoke());
                return true;
            });

            // PackageCardsPopup
            After("arena-package-show", (i, a, r) => AccessiblePackageCardsPopup.Get().Attach(i as PackageCardsPopup).OnShowTray());
            After("arena-package-hide", (i, a, r) => AccessiblePackageCardsPopup.Get().Attach(i as PackageCardsPopup).OnHideTray());
            After("arena-package-add", (i, a, r) => AccessiblePackageCardsPopup.Get().Attach(i as PackageCardsPopup).OnAddCard(a[0] as string));

            // RewardBoxesDisplay
            Before("rewardboxes-animate", (i, a) => AccessibleRewardBoxesDisplay.Get().OnAnimateRewardsStarting(i as RewardBoxesDisplay));
            After("rewardboxes-animate", (i, a, r) => AccessibleRewardBoxesDisplay.Get().OnAnimateRewardsStarted(i as RewardBoxesDisplay));
            After("rewardboxes-landed", (i, a, r) => AccessibleRewardBoxesDisplay.Get().OnBoxLanded(i as RewardBoxesDisplay, a[0] as RewardBoxesDisplay.RewardBoxData));
            Before("rewardboxes-done", (i, a) => s_rewardsLastPage = i is RewardBoxesDisplay boxes && IsOnLastPage(boxes));
            After("rewardboxes-done", (i, a, r) =>
            {
                if (s_rewardsLastPage)
                {
                    s_rewardsLastPage = false;
                    AccessibleRewardBoxesDisplay.Get().OnClosed(i as RewardBoxesDisplay);
                }
            });
        }

        private static bool s_rewardsLastPage;

        private static bool IsOnLastPage(RewardBoxesDisplay boxes)
        {
            var property = typeof(RewardBoxesDisplay).GetProperty("IsOnLastPage", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            return property?.GetValue(boxes) is bool last && last;
        }

        private static ArenaLandingPageManager s_landingShown, s_landingWaiting;
        private static float s_landingWaitStart;

        // Rewrite fix (2 December 2026): the page switches some of its objects on only when the camera has arrived
        // (ArenaLandingPageManager.OnBoxFinishedAnim), and its menu lists only the buttons that are on, so it's read
        // once the camera has arrived (or after 3 seconds, whatever the camera does)
        private static bool CameraArrived(ArenaLandingPageManager landing)
        {
            if (landing != s_landingWaiting)
            {
                s_landingWaiting = landing;
                s_landingWaitStart = UnityEngine.Time.realtimeSinceStartup;
            }
            return !ClassicGame.CameraMoving() || UnityEngine.Time.realtimeSinceStartup - s_landingWaitStart > 3f;
        }

        // Every frame
        internal static void Frame()
        {
            // ArenaLandingPageManager.NotifySceneLoadedWhenReady (a coroutine) made the landing page the screen once
            // loading was complete
            var landing = ArenaLandingPageManager.Get();
            if (landing == null)
            {
                s_landingShown = null;
            }
            else if (landing != s_landingShown && landing.IsLoadingComplete() && CameraArrived(landing))
            {
                s_landingShown = landing;
                AccessibilityMgr.SetScreen(AccessibleArenaLandingPage.Get().Attach(landing));
            }
            AccessibleRewardBoxesDisplay.Get().Watch();
        }
    }
}
