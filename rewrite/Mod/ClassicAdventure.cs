using System;
using Accessibility;

namespace HearthstoneAccess
{
    // Build 54's adventures (Classic/Adventure): dungeon runs (AdventureDungeonCrawlDisplay), the older adventures'
    // boss list (AdventureMissionDisplay) and book adventures (AdventureBookPageDisplay), driven by its calls in those
    // game classes: the adv-* hooks. They're optional: one a game update breaks only loses that action. Calls build 54
    // made inside coroutines are detected each frame (Frame) or at a method the coroutine calls.
    internal static class ClassicAdventure
    {
        private static void Guard(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                ModLog.Error($"classic adventure {what} failed: {e}");
            }
        }

        private static void After(string id, Action<object, object[], object> handler) => Hooks.Postfix(id, (i, a, r) => Guard(id, () => handler(i, a, r)));

        private static void Before(string id, Action<object, object[]> handler) => Hooks.Prefix(id, (i, a) =>
        {
            Guard(id, () => handler(i, a));
            return false;
        });

        private static AccessibleDungeonCrawlDisplay Crawl => AccessibleDungeonCrawlDisplay.Get().Attach(AdventureDungeonCrawlDisplay.Get());

        private static bool s_missionNeedsDeck;

        internal static void Register()
        {
            // Dungeon runs
            After("adv-crawl-initialized", (i, a, r) => AccessibleDungeonCrawlDisplay.Get().Attach(i as AdventureDungeonCrawlDisplay).OnInitialized());
            After("adv-crawl-loot-shown", (i, a, r) => Crawl.OnTreasureRewardChosen());
            After("adv-crawl-reward-selected", (i, a, r) => AccessibleDungeonCrawlDisplay.Get().Attach(i as AdventureDungeonCrawlDisplay).OnTreasureRewardChosen());
            // PlayRewardOptionAnimations (a coroutine) ended with build 54's calls; PlaySelectedOptionVO comes right after it
            Before("adv-crawl-options-shown", (i, a) =>
            {
                if (i is AdventureDungeonCrawlPlayMat playMat)
                {
                    Crawl.OnRewardOptionsShown(playMat.GetPlayMatOptionType());
                }
            });
            // Build 54 didn't create the boss hero power tooltip (a visual pointer) with accessibility on
            After("adv-crawl-tooltip", (i, a, r) =>
            {
                if (AccessibilityMgr.IsAccessibilityEnabled())
                {
                    i.SetField("m_shouldShowBossHeroPowerTooltip", false);
                }
            });

            // The older adventures' boss list
            Before("adv-mission-awake", (i, a) => AccessibleAdventureMissionDisplay.BeforeAwake(i as AdventureMissionDisplay));
            After("adv-mission-awake", (i, a, r) => AccessibleAdventureMissionDisplay.Get().Attach(i as AdventureMissionDisplay).OnAwake());
            After("adv-mission-wings", (i, a, r) => AccessibleAdventureMissionDisplay.ReverseWings(r));
            After("adv-mission-boss", (i, a, r) => AccessibleAdventureMissionDisplay.Get().Attach(i as AdventureMissionDisplay).OnBossFrameShown((ScenarioDbId)a[0]));
            Before("adv-mission-deck", (i, a) => s_missionNeedsDeck = AdventureConfig.Get().DoesSelectedMissionRequireDeck());
            After("adv-mission-deck", (i, a, r) =>
            {
                if (s_missionNeedsDeck)
                {
                    AccessibleAdventureMissionDisplay.Get().Attach(i as AdventureMissionDisplay).OnChoosingDeck();
                }
            });
            // Build 54 spoke a leftover test line ("Show adventure complete popup"); replaced with the player's agreement
            Before("adv-mission-complete", (i, a) => AccessibilityMgr.Output(null, LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_ADVENTURE_COMPLETE)));
            // Build 54's Mac port stopped waiting for the Frozen Throne rune animation, whose end never arrived
            After("adv-frozen-rune", (i, a, r) => i.SetField("m_waitingForRuneAnimationEnd", false));
            // ... and for the big chest's (all nine classes have beaten the Lich King), the same way: the coroutine waits
            // on a once-only listener for the chest animation's end, so it's run now and the reward popups come next
            After("adv-frozen-chest", (i, a, r) =>
            {
                var table = i.Field<FrozenThroneEventTable>("m_frozenThroneEventTable");
                var once = table?.Field<Blizzard.T5.Core.Map<string, System.Collections.Generic.List<StateEventTable.StateEventTrigger>>>("m_StateEventEndOnceListeners");
                if (once != null && once.TryGetValue("BigChestSecondaryOpen", out var listeners) && listeners != null && listeners.Count > 0)
                {
                    var waiting = listeners.ToArray();
                    listeners.Clear();
                    foreach (var listener in waiting)
                    {
                        listener(null);
                    }
                }
            });

            // Book adventures: ShowPageUpdateVisualsWhenReady (a coroutine) read the missions menu right after
            // starting AnimateChapterRewardsAndCompletionIfNecessary
            Before("adv-book-chapter-anim", (i, a) =>
            {
                var page = AccessibleAdventureBookPageDisplay.For(i as AdventureBookPageDisplay);
                if (page != null)
                {
                    page.m_waitingForChapterCompletion = i.Field<bool>("m_needToShowChapterCompletionAnim");
                    page.ReadMissionsMenu();
                }
            });
        }

        // Every frame
        internal static void Frame()
        {
            foreach (var page in AccessibleAdventureBookPageDisplay.All)
            {
                page.Watch();
            }
        }
    }
}
