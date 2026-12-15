using System;
using System.Collections;
using Accessibility;
using UnityEngine;

namespace HearthstoneAccess
{
    // Build 54's tutorial (the three new-player fights, the screen between them and the welcome at login), driven by
    // its calls in Tutorial_Fight_001/002/003, Login and TutorialProgressScreen: the tut-* hooks. Its spoken
    // walkthrough is in Classic/Tutorial/AccessibleTutorialFights.cs and runs at the end of the game's own turn,
    // mission event and played-card scripts, as build 54's did. Each hook is optional.
    internal static class ClassicTutorial
    {
        private static void Guard(string what, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                ModLog.Error($"classic tutorial {what} failed: {e}");
            }
        }

        private static void After(string id, Action<object, object[], object> handler) => Hooks.Postfix(id, (i, a, r) => Guard(id, () => handler(i, a, r)));

        private static bool Is<T>(object instance) => instance != null && instance.GetType() == typeof(T);

        // Login.ChangeMode_Tutorial is running again after the "Game loaded" Enter (tut-login-tutorial)
        private static bool s_tutorialLoginConfirmed;

        // Build 54's RespondToPlayedCardWithTiming in the first and third fights waited for the card to be known and its
        // sound to finish before speaking
        private static IEnumerator AfterCardSound(object game, Entity entity, Func<Entity, IEnumerator> next)
        {
            while (entity.GetCardType() == TAG_CARDTYPE.INVALID)
            {
                yield return null;
            }
            if (MenuGameExtensions.Call(game, "WaitForEntitySoundToFinish", entity) is IEnumerator sound)
            {
                yield return sound;
            }
            var sequence = next(entity);
            if (sequence != null)
            {
                yield return sequence;
            }
        }

        internal static void Register()
        {
            // ---------- The first fight ----------
            ClassicGaps.WrapCoroutine("tut-f1-turn", typeof(Tutorial_Fight_001), "HandleStartOfTurnWithTiming", null,
                (i, a) => AccessibilityMgr.ResetHelpSpeech(),
                (i, a) => AccessibleTutorialFights.Fight1StartOfTurn((int)a[0]), null);
            ClassicGaps.WrapCoroutine("tut-f1-event", typeof(Tutorial_Fight_001), "HandleMissionEventWithTiming", null, null, (i, a) =>
            {
                // Its visual popup is left out (tut-f1-show-notification): the text is spoken instead
                if ((int)a[0] == 652)
                {
                    AccessibleTutorialFights.Speak(GameStrings.Get("TUTR_HELPER_Fight_01_MinionsDestroyed"));
                }
                return null;
            }, null);
            // Build 54 left out every pointer popup of this fight ("We have speech for the important ones")
            Hooks.Prefix("tut-f1-show-notification", (i, a) => AccessibilityMgr.IsAccessibilityEnabled());
            After("tut-f1-minion-played", (i, a, r) => AccessibleTutorialFights.m_waitingForMinionSummoned = false);
            After("tut-f1-attacked", (i, a, r) => AccessibleTutorialFights.m_waitingForOpponentHeroAttacked = false);
            After("tut-f1-mulligan", (i, a, r) => AccessibleGameplay.Get().DisableManaCounters());
            After("tut-f1-end-turn", (i, a, r) =>
            {
                if (r is bool ended && ended)
                {
                    AccessibilityMgr.ResetHelpSpeech();
                }
            });
            After("tut-minion-died", (i, a, r) =>
            {
                if (Is<Tutorial_Fight_001>(i))
                {
                    AccessibleTutorialFights.m_waitingForMinionKilled = false;
                }
            });
            // Played cards in the first and third fights (build 54 gave them their own RespondToPlayedCardWithTiming;
            // the game's comes from Tutorial_MissionEntity, which runs first here)
            ClassicGaps.WrapCoroutine("tut-card-played", typeof(Tutorial_MissionEntity), "RespondToPlayedCardWithTiming",
                (i, a) => Is<Tutorial_Fight_001>(i) || Is<Tutorial_Fight_003>(i), null, (i, a) =>
                {
                    var entity = a[0] as Entity;
                    if (entity == null)
                    {
                        return null;
                    }
                    return Is<Tutorial_Fight_001>(i)
                        ? AfterCardSound(i, entity, AccessibleTutorialFights.Fight1CardPlayed)
                        : AfterCardSound(i, entity, AccessibleTutorialFights.Fight3CardPlayed);
                }, null);

            // ---------- The second fight ----------
            ClassicGaps.WrapCoroutine("tut-f2-turn", typeof(Tutorial_Fight_002), "HandleStartOfTurnWithTiming", null, null, (i, a) =>
            {
                if ((int)a[0] == 1)
                {
                    AccessibleTutorialFights.Fight2SeeMana();
                }
                return null;
            }, null);
            ClassicGaps.WrapCoroutine("tut-f2-event", typeof(Tutorial_Fight_002), "HandleMissionEventWithTiming", null, null, (i, a) =>
            {
                if ((int)a[0] == 651)
                {
                    AccessibleTutorialFights.Fight2HeroPower();
                }
                return null;
            }, null);
            // The hero power popup (build 54 left it out and spoke instead)
            Hooks.Prefix("tut-f2-show-notification", (i, a) => AccessibilityMgr.IsAccessibilityEnabled() && a[2] as string == "TUTR_HELPER_Fight_01_HeroPower");
            ClassicGaps.WrapCoroutine("tut-f2-card-played", typeof(Tutorial_Fight_002), "RespondToPlayedCardWithTiming", null, null,
                (i, a) => a[0] is Entity entity ? AccessibleTutorialFights.Fight2CardPlayed(entity) : null, null);
            // The start of each tutorial game: build 54's second fight began with a spoken introduction
            After("tut-mulligan", (i, a, r) =>
            {
                if (i is Tutorial_MissionEntity)
                {
                    if (!Is<Tutorial_Fight_001>(i))
                    {
                        AccessibleTutorialFights.Reset();
                    }
                    if (Is<Tutorial_Fight_002>(i))
                    {
                        Gameplay.Get()?.StartCoroutine(AccessibleTutorialFights.DoGarroshIntro());
                    }
                }
            });
            Hooks.Prefix("tut-f1-mulligan", (i, a) =>
            {
                Guard("first fight start", AccessibleTutorialFights.Reset);
                return false;
            });

            // ---------- The third fight ----------
            After("tut-f3-create", (i, a, r) => AccessibleGameplay.Get().DisableCorpseCounters());

            // ---------- Login and the screen between fights ----------
            Hooks.Prefix("tut-login-tutorial", (i, a) =>
            {
                if (!AccessibilityMgr.IsAccessibilityEnabled())
                {
                    return false;
                }
                bool skip = false;
                Guard("login tutorial", () =>
                {
                    // Build 54's Login.ChangeMode: before going to the tutorial at all, it said the game had loaded and
                    // waited for Enter (the game's only call to ChangeMode_Tutorial, so it's called again after Enter)
                    if (!s_tutorialLoginConfirmed)
                    {
                        AccessibilityMgr.Output(null, LocalizedText.GLOBAL_GAME_LOADED);
                        AccessibilityMgr.Output(null, AccessibleSpeech.PRESS_ENTER_TO_START);
                        AccessibilityMgr.WaitForForcedKey(AccessibleKey.CONFIRM, () =>
                        {
                            s_tutorialLoginConfirmed = true;
                            Guard("login tutorial after Enter", () => MenuGameExtensions.Call(i, "ChangeMode_Tutorial"));
                            s_tutorialLoginConfirmed = false;
                        });
                        skip = true;
                        return;
                    }
                    if (i.Field<int>("m_nextMissionId") == 5287)
                    {
                        // The very first fight: build 54 welcomed the player and waited for Enter
                        AccessibilityMgr.Output(null, LocalizationUtils.Get(LocalizationKey.WELCOME_TO_HEARTHSTONE));
                        AccessibilityMgr.Output(null, LocalizationUtils.Get(LocalizationKey.NEW_TUTORIAL_NARRATOR_INTRO));
                        AccessibilityMgr.Output(null, LocalizationUtils.Format(LocalizationKey.TUTORIAL_NARRATOR_HELP_KEYS, AccessibleKey.HELP));
                        AccessibilityMgr.Output(null, LocalizationUtils.Get(LocalizationKey.NEW_TUTORIAL_REXXAR_START));
                        AccessibilityMgr.Output(null, LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_START, AccessibleKey.CONFIRM));
                        AccessibilityMgr.WaitForForcedKey(AccessibleKey.CONFIRM, () => MenuGameExtensions.Call(i, "StartTutorial"));
                        skip = true;
                    }
                    else
                    {
                        AccessibilityMgr.Output(null, LocalizationUtils.Get(LocalizationKey.TUTORIAL_WELCOME_BACK));
                    }
                });
                return skip;
            });
            Hooks.Prefix("tut-login-start", (i, a) =>
            {
                Guard("tutorial start", () => AccessibleTutorialProgressScreen.Get().OnStartTutorial());
                return false;
            });
            RegisterBattlegrounds();
            After("tut-progress", (i, a, r) =>
            {
                var progress = NetCache.Get()?.GetNetObject<NetCache.NetCacheProfileProgress>()?.CampaignProgress;
                if (progress.HasValue)
                {
                    AccessibleTutorialProgressScreen.Get().OnUpdateProgress(progress.Value);
                }
            });
        }

        internal static void RegisterBattlegrounds()
        {
            // The tutorial's dialogs (buying and selling, combat)
            After("bgt-dialog", (i, a, r) => AccessibleBattlegroundsTutorial.OnDialog(r as TutorialNotification, a[2] as string));
            // Its mission events: freezing (build 54's call at the start of event 3) and, after a combat, the time help
            Hooks.Prefix("bgt-mission", (i, a) =>
            {
                Guard("battlegrounds tutorial event", () =>
                {
                    if (!ClassicHooks.Active || !(a[0] is int missionEvent))
                    {
                        return;
                    }
                    if (missionEvent == 3)
                    {
                        AccessibleGameplay.Get().OnFreezeOrUnfreezeEvent();
                    }
                    else if (missionEvent == 70)
                    {
                        AccessibleBattlegroundsTutorial.OutputReadTimeHelpNotification();
                    }
                });
                return false;
            });
        }

        // The first fight's pointer popups were left out by build 54: their texts aren't read either
        internal static bool SilencesPopups => GameState.Get()?.GetGameEntity() is Tutorial_Fight_001;
    }
}
