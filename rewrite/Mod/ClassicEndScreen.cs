using System;
using System.Collections;
using System.Runtime.CompilerServices;
using Accessibility;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;

namespace HearthstoneAccess
{
    // Build 54's end-of-game additions: the hero XP bar (its level-up and "press Enter to continue" once the bar has
    // finished), the reward track XP popup (quest XP, XP gained, level-ups) and skipping the fixed rewards popup it
    // couldn't read. Optional end-* hooks.
    internal static class ClassicEndScreen
    {
        private static void Guard(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                ModLog.Error($"classic end screen {what} failed: {e}");
            }
        }

        private static void After(string id, Action<object, object[], object> handler) => Hooks.Postfix(id, (i, a, r) => Guard(id, () => handler(i, a, r)));

        private static void Before(string id, Action<object, object[]> handler) => Hooks.Prefix(id, (i, a) =>
        {
            Guard(id, () => handler(i, a));
            return false;
        });

        // Not on the Lich King's victory screens: Enter does nothing there until their lines have played, and
        // IccFinaleScreen says it then
        private static void SignalEnterToContinue()
        {
            if (!IccFinaleScreen.WaitsForLines(EndGameScreen.Get()))
            {
                AccessibilityMgr.Output(AccessibleEndGameScreen.Get(), AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
            }
        }

        // HeroXPBar: build 54 passed fromEndGameScreen=true only for the end screen's own bar
        private static bool IsEndScreenBar(object bar)
        {
            var twoScoop = EndGameScreen.Get()?.m_twoScoop;
            return bar != null && twoScoop != null && ReferenceEquals(twoScoop.Field<HeroXPBar>("m_xpBar"), bar);
        }

        private static bool s_rollHadRewards;

        private class XpState
        {
            internal int CurLevel;
            internal int IntroXpGained;
        }

        private static readonly ConditionalWeakTable<QuestXpReward, XpState> s_xp = new ConditionalWeakTable<QuestXpReward, XpState>();

        private static XpState StateFor(QuestXpReward reward)
        {
            if (!s_xp.TryGetValue(reward, out var state))
            {
                state = new XpState();
                s_xp.Add(reward, state);
            }
            return state;
        }

        internal static void Register()
        {
            // EndGameTwoScoop.Show: build 54 said "press Enter to continue" there only when there was no XP bar to
            // animate (the bar says it once it's done) and not at all for tutorials, spectating or no bar wanted.
            // This replaces the classic-two-scoop handler's unconditional message (ClassicHooks.TwoScoopSpeaks).
            if (Hooks.IsInstalled("end-xp-bar")) ClassicHooks.TwoScoopSpeaks = twoScoop =>
            {
                var mgr = GameMgr.Get();
                if (mgr.IsTraditionalTutorial() || mgr.IsSpectator())
                {
                    return false;
                }
                return twoScoop.Field<HeroXPBar>("m_xpBar") == null;
            };

            After("end-xp-bar", (i, a, r) =>
            {
                if (!ClassicHooks.Active || !IsEndScreenBar(i))
                {
                    return;
                }
                var heroLevel = a[0] as NetCache.HeroLevel;
                if (heroLevel == null)
                {
                    SignalEnterToContinue();
                    return;
                }
                if ((i as HeroXPBar).m_isAnimated && heroLevel.PrevLevel != null)
                {
                    if (heroLevel.PrevLevel.IsMaxLevel())
                    {
                        SignalEnterToContinue();
                    }
                    // Otherwise the bar animates (AnimateBar)
                    return;
                }
                SignalEnterToContinue();
            });
            After("end-xp-animate", (i, a, r) =>
            {
                var prev = a[0] as NetCache.HeroLevel.LevelInfo;
                var curr = a[1] as NetCache.HeroLevel.LevelInfo;
                if (ClassicHooks.Active && IsEndScreenBar(i) && prev != null && curr != null && prev.Level >= curr.Level)
                {
                    SignalEnterToContinue();
                }
            });
            // AnimatePostLevelUpXp (a coroutine) calls the end screen's PlayLevelUpEffect, then build 54 spoke
            After("end-level-up", (i, a, r) =>
            {
                var bar = i.Field<HeroXPBar>("m_xpBar");
                var level = bar?.Field<NetCache.HeroLevel>("m_heroLevel")?.CurrentLevel;
                if (ClassicHooks.Active && level != null)
                {
                    AccessibilityMgr.Output(AccessibleEndGameScreen.Get(), LocalizationUtils.Format(LocalizationKey.SCREEN_END_GAME_SCREEN_HERO_LEVEL_UP, level.Level));
                    SignalEnterToContinue();
                }
            });

            // The ranked stars screen (RankChangeTwoScoop_NEW)
            Before("end-rank-finished", (i, a) => AccessibleRankChangeTwoScoop.For(i as RankChangeTwoScoop_NEW).ReadCurrentRank());
            Before("end-rank-up", (i, a) => AccessibleRankChangeTwoScoop.For(i as RankChangeTwoScoop_NEW).ReadRankUp());
            Before("end-rank-down", (i, a) => AccessibleRankChangeTwoScoop.For(i as RankChangeTwoScoop_NEW).ReadRankDown());
            Before("end-rank-stars", (i, a) => AccessibleRankChangeTwoScoop.For(i as RankChangeTwoScoop_NEW).ReadStarChange((bool)a[0], (bool)a[1]));
            After("end-rank-stars", (i, a, r) =>
            {
                var rank = AccessibleRankChangeTwoScoop.For(i as RankChangeTwoScoop_NEW);
                if (rank.StarsUnchanged)
                {
                    rank.ReadCurrentRank();
                }
            });
            Before("end-rank-hide", (i, a) => AccessibleEndGameScreen.Get().ClearLines());
            After("end-rank-hide", (i, a, r) =>
            {
                if (i.Field<bool>("m_isRankChangeCheat"))
                {
                    AccessibleEndGameScreen.Get().OnDebugEndGameScreenHide();
                }
            });
            After("end-rank-debug", (i, a, r) => AccessibleEndGameScreen.Get().OnDebugEndGameScreen((i as RankChangeTwoScoop_NEW).m_debugClickCatcher));

            // Reward scrolls
            Before("end-scroll-show", (i, a) => AccessibleRewardScroll.For(i as RewardScroll)?.OnShow());
            Before("end-scroll-hide", (i, a) => AccessibilityMgr.HideUI(AccessibleRewardScroll.For(i as RewardScroll)));
            Before("end-scroll-destroy", (i, a) => AccessibilityMgr.HideUI(AccessibleRewardScroll.For(i as RewardScroll)));

            // The season roll: build 54 read its popups in the done-changing-states listeners Show and
            // ShowChooseOneRewardPickerPopup register; the same listeners are registered here, after the game's
            After("end-roll-show", (i, a, r) =>
            {
                var popup = i.Field<Widget>("m_currentForgotPopup");
                popup?.RegisterDoneChangingStatesListener(_ => Guard("forgot rewards popup", () =>
                    AccessibleRewardTrackForgotRewardsPopup.For(popup.GetComponentInChildren<RewardTrackForgotRewardsPopup>())?.ReadPopup()), null, true, true);
            });
            Before("end-roll-choose", (i, a) => s_rollHadRewards = (i.Field<object>("m_unclaimedRewardTrackNodeDataModels") as ICollection)?.Count > 0);
            After("end-roll-choose", (i, a, r) =>
            {
                if (!s_rollHadRewards || !(i is RewardTrackSeasonRoll roll))
                {
                    return;
                }
                roll.m_chooseOneItemPopupWidget?.RegisterDoneChangingStatesListener(_ => Guard("choose one reward popup", () =>
                    AccessibleRewardTrackChooseOneItemPopup.For(i.Field<Widget>("m_widget")?.GetComponentInChildren<RewardTrackChooseOneItemPopup>())?.ReadPopup()), null, true, true);
            });
            Before("end-roll-hide", (i, a) =>
            {
                var widget = i.Field<Widget>("m_widget");
                if (widget != null)
                {
                    AccessibilityMgr.HideUI(AccessibleRewardTrackForgotRewardsPopup.For(widget.GetComponentInChildren<RewardTrackForgotRewardsPopup>()));
                    AccessibilityMgr.HideUI(AccessibleRewardTrackChooseOneItemPopup.For(widget.GetComponentInChildren<RewardTrackChooseOneItemPopup>()));
                }
            });

            // The ranked card back progress after a game
            After("end-cardback-shown", (i, a, r) => AccessibleRankedCardBackProgress.ReadFooter(i as RankedCardBackProgressDisplay));
            After("end-cardback-hide", (i, a, r) =>
            {
                if (i.Field<bool>("m_isDebugShow"))
                {
                    AccessibleEndGameScreen.Get().OnDebugEndGameScreenHide();
                }
            });
            After("end-cardback-debug", (i, a, r) => AccessibleEndGameScreen.Get().OnDebugEndGameScreen((i as RankedCardBackProgressDisplay).m_debugClickCatcher));

            // The collection's coin preview
            After("coin-preview", (i, a, r) => AccessibleCoinPreview.For(i as CoinPreview).ReadCoinPreview(a[0] as CardDataModel));
            After("coin-preview-hidden", (i, a, r) => AccessibilityMgr.HideUI(AccessibleCoinPreview.For(i as CoinPreview)));

            // Build 54 left the fixed rewards popup out (it couldn't be read)
            Hooks.Prefix("end-fixed-rewards", (i, a) => AccessibilityMgr.IsAccessibilityEnabled());

            // The reward track XP popup
            Before("end-track-xp-init", (i, a) =>
            {
                if (i is QuestXpReward reward && a[0] is IEnumerable changes)
                {
                    foreach (var change in changes)
                    {
                        StateFor(reward).CurLevel = GetProperty<int>(change, "PrevLevel");
                        break;
                    }
                }
            });
            Before("end-track-xp-quest", (i, a) =>
            {
                var quest = i.Field<Widget>("m_questTileWidget")?.GetDataModel<QuestDataModel>();
                if (quest != null)
                {
                    AccessibilityMgr.OutputNotification(LocalizationUtils.Format(LocalizationKey.UI_TRACK_REWARD_XP_GAIN_FROM_QUEST, quest.RewardTrackXp));
                    AccessibilityMgr.OutputNotification(quest.Description);
                }
            });
            Before("end-track-xp-intro", (i, a) =>
            {
                if (i is QuestXpReward reward)
                {
                    StateFor(reward).IntroXpGained = (int)(MenuGameExtensions.Call(reward, "CalculateIntroXpGained") ?? 0);
                }
            });
            Before("end-track-xp-finished", (i, a) =>
            {
                if (!(i is QuestXpReward reward))
                {
                    return;
                }
                var state = StateFor(reward);
                var model = reward.Field<RewardTrackDataModel>("m_dataModel");
                if (model == null)
                {
                    return;
                }
                if (state.CurLevel < model.Level)
                {
                    AccessibilityMgr.OutputNotification(LocalizationUtils.Format(LocalizationKey.UI_TRACK_REWARD_LEVEL_UP, model.Level));
                }
                if (state.IntroXpGained > 0)
                {
                    AccessibilityMgr.OutputNotification(LocalizationUtils.Format(LocalizationKey.UI_TRACK_REWARD_XP_GAIN, state.IntroXpGained));
                    state.IntroXpGained = 0;
                }
                state.CurLevel = model.Level;
            });
        }

        private static T GetProperty<T>(object obj, string name)
        {
            var property = obj?.GetType().GetProperty(name);
            return property != null && property.GetValue(obj) is T value ? value : default(T);
        }
    }
}
