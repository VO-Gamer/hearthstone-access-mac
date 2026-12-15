using System;
using Accessibility;

namespace HearthstoneAccess
{
    // Build 54's Tavern Brawl screen (Classic/Brawl) and two more of its popups (card lists, reconnecting), driven by
    // its calls in those game classes: the brawl-* and dialog-* hooks here. They're optional: one a game update breaks
    // only loses that action.
    internal static class ClassicBrawl
    {
        private static void Guard(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                ModLog.Error($"classic brawl {what} failed: {e}");
            }
        }

        private static void After(string id, Action<object, object[], object> handler) => Hooks.Postfix(id, (i, a, r) => Guard(id, () => handler(i, a, r)));

        private static void Before(string id, Action<object, object[]> handler) => Hooks.Prefix(id, (i, a) =>
        {
            Guard(id, () => handler(i, a));
            return false;
        });

        private static AccessibleTavernBrawlDisplay Brawl(object instance) => AccessibleTavernBrawlDisplay.Get().Attach(instance as TavernBrawlDisplay);

        private static bool s_activeBefore;
        // The brawl screen whose data has been filled in (RefreshDataBasedUI ran), and the one made the screen
        private static TavernBrawlDisplay s_refreshed, s_shown;

        // Every frame: the brawl screen becomes the screen once its data is in and its scene has loaded
        internal static void Frame()
        {
            // Rewrite addition: the sign-up screen of Heroic Brawl, Brawliseum and other session brawls
            Guard("brawl store", AccessibleTavernBrawlStore.Frame);
            var display = TavernBrawlDisplay.Get();
            if (display == null)
            {
                s_shown = null;
                return;
            }
            var scenes = SceneMgr.Get();
            if (display == s_shown || display != s_refreshed || scenes == null || scenes.IsTransitioning() || scenes.GetMode() != SceneMgr.Mode.TAVERN_BRAWL)
            {
                return;
            }
            s_shown = display;
            AccessibilityMgr.SetScreen(Brawl(display));
        }

        internal static void Register()
        {
            // Build 54 made the brawl screen the screen at the end of RefreshUIWhenReady (a coroutine Start starts),
            // right after RefreshDataBasedUI. That can all happen inside Start, and before the scene has finished
            // loading, so it's done each frame instead (Frame), once the data is in and the scene is loaded.
            After("brawl-refresh-data", (i, a, r) =>
            {
                // Build 54: a brawl that needs a ticket or is showing rewards is transitioning (not read yet)
                var status = TavernBrawlManager.Get()?.PlayerStatus;
                if (status == PegasusShared.TavernBrawlStatus.TB_STATUS_TICKET_REQUIRED || status == PegasusShared.TavernBrawlStatus.TB_STATUS_IN_REWARDS)
                {
                    Brawl(i).m_isTransitioning = true;
                }
                s_refreshed = i as TavernBrawlDisplay;
            });
            Before("brawl-active-screen", (i, a) => s_activeBefore = i.Field<PegasusShared.TavernBrawlStatus>("m_currentlyShowingMode") == PegasusShared.TavernBrawlStatus.TB_STATUS_ACTIVE);
            After("brawl-active-screen", (i, a, r) =>
            {
                // Only once the brawl is the screen (the first time, Frame reads it)
                if (!s_activeBefore && i == (object)s_shown)
                {
                    Brawl(i).OnActiveScreenShown();
                }
            });
            Before("brawl-create-deck", (i, a) => Brawl(i).m_isTransitioning = true);
            After("brawl-delete-response", (i, a, r) =>
            {
                if (a[0] is AlertPopup.Response response && response != AlertPopup.Response.CANCEL)
                {
                    Brawl(i).m_isTransitioning = true;
                }
                else
                {
                    AccessibleCollectionManager.Get().OnDeleteDeckCanceled();
                }
            });
            After("brawl-deck-created", (i, a, r) =>
            {
                var deck = TavernBrawlManager.Get()?.CurrentDeck();
                if (deck != null && (long)a[0] == deck.ID)
                {
                    var brawl = Brawl(i);
                    // Rewrite fix (6 December 2026, from the player's log): a deck pasted from the clipboard skips the
                    // class picker (the game closes it), so build 54's return to the brawl screen, when a class is
                    // chosen (gap-brawl-deck-hero), never ran. After Done in the deck editor, every key went to the
                    // closed class picker and failed, and nothing was read. The brawl screen takes over here instead:
                    // silently, as it's still transitioning, so Done reads it as after choosing a class.
                    if (!AccessibilityMgr.IsCurrentScreen(brawl))
                    {
                        AccessibilityMgr.SetScreen(brawl);
                    }
                    brawl.m_isTransitioning = false;
                }
            });

            // Rewrite addition: the rewards at the end of a Heroic Brawl run (Classic/Brawl/AccessibleHeroicBrawlRewardDisplay).
            // The brawl screen stays quiet under it (m_isTransitioning, build 54's TB_STATUS_IN_REWARDS); Done leaves the
            // brawl for the main menu.
            After("brawl-heroic-chest", (i, a, r) =>
            {
                if (i is HeroicBrawlRewardDisplay display)
                {
                    AccessibleHeroicBrawlRewardDisplay.For(display).ReadChest();
                }
            });
            After("brawl-heroic-ready", (i, a, r) =>
            {
                if (i is HeroicBrawlRewardDisplay display)
                {
                    AccessibleHeroicBrawlRewardDisplay.For(display).ReadRewards();
                }
            });
            Before("brawl-heroic-done", (i, a) => AccessibleHeroicBrawlRewardDisplay.Hide(i as HeroicBrawlRewardDisplay));
            Before("brawl-heroic-gone", (i, a) => AccessibleHeroicBrawlRewardDisplay.Hide(i as HeroicBrawlRewardDisplay));

            // Popups
            After("dialog-shown-CardListPopup", (i, a, r) => AccessibleDialog.OnShown(i as DialogBase));
            After("dialog-shown-LuckyDrawEventDialog", (i, a, r) => AccessibleDialog.OnShown(i as DialogBase));
            After("dialog-reconnect-state", (i, a, r) => DialogData.ReconnectState(i as DialogBase, () => AccessibleDialog.Safely(i as DialogBase, () => (AccessibleDialog.For(i as DialogBase) as AccessibleReconnectHelperDialog)?.ReadAccessibleDialog())));
            Before("dialog-reconnect-success", (i, a) => AccessibleDialog.Safely(i as DialogBase, () => (AccessibleDialog.For(i as DialogBase) as AccessibleReconnectHelperDialog)?.OnReconnected()));
        }
    }
}
