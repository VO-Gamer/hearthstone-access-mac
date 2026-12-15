using System;
using System.Collections.Generic;
using Accessibility;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

namespace HearthstoneAccess
{
    // Build 54's Mercenaries support (Classic/Mercenaries: the village, the tavern collection, the bounty map, the
    // tutorial popups and the experience screen; battles are AccessibleGameplayMercenaries in the match code), driven
    // by its calls in the Lettuce* game classes: the merc-* hooks and a watch each frame. Each hook is optional.
    internal static class ClassicMercenaries
    {
        private static void Guard(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                ModLog.Error($"classic mercenaries {what} failed: {e}");
            }
        }

        private static void After(string id, Action<object, object[], object> handler) => Hooks.Postfix(id, (i, a, r) => Guard(id, () => handler(i, a, r)));

        private static bool On => MercenariesAccessibilityUtils.IsSupportEnabled();

        private static Hearthstone.LettuceVillage s_villageRead;
        private static float s_nextVillageLook;

        // Children of the object a tutorial event fires on, before it adds its popup
        private static HashSet<Transform> s_childrenBefore;

        private static MercenariesExperienceTwoScoop s_readExperience;

        // Experience screens already closed (build 54 made OnClosed run once)
        private static readonly HashSet<MercenariesExperienceTwoScoop> s_closedScoops = new HashSet<MercenariesExperienceTwoScoop>();

        internal static void Register()
        {
            // The bounty map (LettuceMapDisplay.Start)
            After("merc-map-start", (i, a, r) =>
            {
                if (On)
                {
                    AccessibleMercenariesMap.Get().OnMapDisplayStarted(i as LettuceMapDisplay);
                }
            });
            // The tavern collection: build 54's call was at the end of WaitUntilReady (a coroutine)
            ClassicGaps.WrapCoroutine("merc-collection-ready", typeof(LettuceCollectionDisplay), "WaitUntilReady", null, null, (i, a) =>
            {
                if (On)
                {
                    AccessibleMercenariesCollection.Get().OnCollectionReady(i as LettuceCollectionDisplay);
                }
                return null;
            }, null);

            // Tutorial dialogs in Mercenaries games (LettuceMissionEntity.CreateTutorialDialog); they close themselves
            // through the notification's destroy callback (MercenariesTutorialPopups)
            After("merc-tutorial-dialog", (i, a, r) => MercenariesTutorialPopups.OnPopupShown(i.Field<Notification>("m_popupTutorialNotification") as TutorialNotification));
            // Tutorial popups from the village and the map (LettuceTutorialUtils.FireEvent adds a prefab under its object)
            Hooks.Prefix("merc-tutorial-event", (i, a) =>
            {
                Guard("tutorial event", () =>
                {
                    s_childrenBefore = null;
                    if (a[1] is GameObject parent && parent != null)
                    {
                        s_childrenBefore = new HashSet<Transform>();
                        foreach (Transform child in parent.transform)
                        {
                            s_childrenBefore.Add(child);
                        }
                    }
                });
                return false;
            });
            After("merc-tutorial-event", (i, a, r) =>
            {
                if (s_childrenBefore == null || !(a[1] is GameObject parent) || parent == null)
                {
                    return;
                }
                foreach (Transform child in parent.transform)
                {
                    if (!s_childrenBefore.Contains(child))
                    {
                        MercenariesTutorialPopups.OnPrefabPopupShown(child.gameObject);
                    }
                }
                s_childrenBefore = null;
            });

            // The experience each mercenary got after a fight
            After("merc-xp", (i, a, r) => ShowExperience(i as MercenariesExperienceTwoScoop));
            Hooks.Prefix("merc-xp-closed", (i, a) =>
            {
                var scoop = i as MercenariesExperienceTwoScoop;
                if (!AccessibilityMgr.IsAccessibilityEnabled() || !On || scoop == null)
                {
                    return false;
                }
                s_closedScoops.RemoveWhere(s => s == null);
                return !s_closedScoops.Add(scoop);
            });
        }

        // MercenariesExperienceTwoScoop.ShowAccessible (build 54's): read the experience each mercenary got and let Enter
        // close this screen
        private static void ShowExperience(MercenariesExperienceTwoScoop scoop)
        {
            // The game calls Bind both from Initialize and when the root widget is ready.
            if (scoop == null || scoop == s_readExperience || !AccessibilityMgr.IsAccessibilityEnabled() || !On ||
                !scoop.Field<bool>("m_initialized"))
            {
                return;
            }
            List<string> lines = new List<string>();
            lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_EXPERIENCE_GAINED", "Experience gained"));
            foreach (MercenaryExpRewardData reward in scoop.Field<List<MercenaryExpRewardData>>("m_mercenaryExpRewards") ?? new List<MercenaryExpRewardData>())
            {
                LettuceMercenary mercenary = CollectionManager.Get()?.GetMercenary(reward.MercenaryId);
                string name = mercenary?.m_mercName ?? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_UNKNOWN_NAME", "Mercenary");
                string line = reward.NumberOfLevelUps > 0
                    ? Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PLUS_EXPERIENCE_LEVEL_UP", "{0}: plus {1} experience, now level {2}", name, reward.Amount, GameUtils.GetMercenaryLevelFromExperience(reward.FinalExperience))
                    : Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_PLUS_EXPERIENCE", "{0}: plus {1} experience", name, reward.Amount);
                lines.Add(line);
            }
            s_readExperience = scoop;
            AccessibleEndGameScreen.Get().ShowOverlay(lines, delegate
            {
                MenuGameExtensions.Call(scoop, "OnClosed");
                if (scoop != null)
                {
                    scoop.gameObject.SetActive(false);
                }
            });
        }

        private static LettuceBountyBoardDisplay s_boardShown;
        private static LettuceBountyTeamSelectDisplay s_teamsShown;
        private static LettucePlayDisplay s_pvpShown;
        private static LettuceFriendlyDisplay s_friendlyShown;
        private static float s_nextTravelLook;

        // The bounty board and the team picker become the screen once they've loaded (new in the rewrite)
        private static void WatchTravel(SceneMgr scenes)
        {
            var mode = scenes.GetMode();
            if (mode != SceneMgr.Mode.LETTUCE_BOUNTY_BOARD)
            {
                s_boardShown = null;
            }
            if (mode != SceneMgr.Mode.LETTUCE_BOUNTY_TEAM_SELECT)
            {
                s_teamsShown = null;
            }
            if (mode != SceneMgr.Mode.LETTUCE_PLAY)
            {
                s_pvpShown = null;
            }
            if (mode != SceneMgr.Mode.LETTUCE_FRIENDLY)
            {
                s_friendlyShown = null;
            }
            if ((mode != SceneMgr.Mode.LETTUCE_BOUNTY_BOARD && mode != SceneMgr.Mode.LETTUCE_BOUNTY_TEAM_SELECT && mode != SceneMgr.Mode.LETTUCE_PLAY &&
                 mode != SceneMgr.Mode.LETTUCE_FRIENDLY) ||
                scenes.IsTransitioning() || Time.realtimeSinceStartup < s_nextTravelLook)
            {
                return;
            }
            s_nextTravelLook = Time.realtimeSinceStartup + 0.25f;
            if (mode == SceneMgr.Mode.LETTUCE_BOUNTY_BOARD && s_boardShown == null)
            {
                var board = UnityEngine.Object.FindFirstObjectByType<LettuceBountyBoardDisplay>();
                if (board != null && board.m_initialized)
                {
                    s_boardShown = board;
                    AccessibilityMgr.SetScreen(AccessibleMercenariesBountyBoard.Get().Attach(board));
                }
            }
            else if (mode == SceneMgr.Mode.LETTUCE_FRIENDLY && s_friendlyShown == null)
            {
                var friendly = UnityEngine.Object.FindFirstObjectByType<LettuceFriendlyDisplay>();
                if (friendly != null && AccessibleMercenariesFriendly.IsReady(friendly))
                {
                    s_friendlyShown = friendly;
                    AccessibilityMgr.SetScreen(AccessibleMercenariesFriendly.Get().Attach(friendly));
                }
            }
            else if (mode == SceneMgr.Mode.LETTUCE_PLAY && s_pvpShown == null)
            {
                var pvp = UnityEngine.Object.FindFirstObjectByType<LettucePlayDisplay>();
                if (pvp != null && AccessibleMercenariesPvP.IsReady(pvp))
                {
                    s_pvpShown = pvp;
                    AccessibilityMgr.SetScreen(AccessibleMercenariesPvP.Get().Attach(pvp));
                }
            }
            else if (mode == SceneMgr.Mode.LETTUCE_BOUNTY_TEAM_SELECT && s_teamsShown == null)
            {
                var teams = UnityEngine.Object.FindFirstObjectByType<LettuceBountyTeamSelectDisplay>();
                if (teams != null && AccessibleMercenariesTeamSelect.IsReady(teams))
                {
                    s_teamsShown = teams;
                    AccessibilityMgr.SetScreen(AccessibleMercenariesTeamSelect.Get().Attach(teams));
                }
            }
        }

        // Every frame: the village becomes the screen once it's ready (build 54's call inside WaitForVillageToBeReady,
        // a coroutine)
        internal static void Frame()
        {
            if (!On)
            {
                return;
            }
            var scenes = SceneMgr.Get();
            if (scenes == null)
            {
                return;
            }
            WatchTravel(scenes);
            if (scenes.GetMode() != SceneMgr.Mode.LETTUCE_VILLAGE)
            {
                s_villageRead = null;
                return;
            }
            // Looked up a few times a second, not every frame
            if (Time.realtimeSinceStartup < s_nextVillageLook && s_villageRead != null)
            {
                return;
            }
            s_nextVillageLook = Time.realtimeSinceStartup + 0.25f;
            var village = UnityEngine.Object.FindFirstObjectByType<Hearthstone.LettuceVillage>();
            if (village == null)
            {
                s_villageRead = null;
                return;
            }
            if (village != s_villageRead && village.VillageIsReady)
            {
                s_villageRead = village;
                AccessibleMercenariesVillage.Get().OnVillageReady(village);
            }
        }
    }
}
