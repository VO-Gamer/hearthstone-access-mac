using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Accessibility;
using UnityEngine;

namespace HearthstoneAccess
{
    // Drives the old mod's match code (Mod/Classic, build 54's own files) from the clean game: the install-time
    // hooks below sit where the old mod edited the game (see "classic-*" in hooks.txt), and the few edits that were
    // inside coroutines are detected from game state each frame instead (the mulligan's dealing sequence).
    internal static class ClassicHooks
    {
        private static bool s_ready;

        // True while the old match code is the active screen (a traditional or Battlegrounds game)
        internal static bool Active => s_ready && (AccessibilityMgr.CurrentScreen is AccessibleGameplay || AccessibilityMgr.CurrentScreen is AccessibleEndGameScreen);

        internal static bool Ready => s_ready;

        // True while build 54's code has a screen or a popup (a match, or a menu once the menus are ported)
        internal static bool HasScreen => s_ready && (AccessibilityMgr.CurrentScreen != null || AccessibilityMgr.HasFocusedUI);

        // Set each frame by AccessBehaviour: build 54's code has the keys (no rewrite screen such as a dialog is up)
        internal static bool KeysToClassic;
        // A rewrite screen that stands in for build 54's (the F5 list, the general popup reader on a game popup) has the
        // keys: the game's own shortcuts stay off as they do under build 54's screens, so Escape doesn't also go back
        internal static bool SwallowGameKeys;

        // Every hook the old match code needs; the classic screen is only used when all are installed
        internal static readonly string[] Required =
        {
            "classic-create-task", "classic-task-start-realtime", "classic-task-start", "classic-task-start-concede",
            "classic-tasklist-ended", "classic-remove-queued", "classic-can-process", "classic-create-game",
            "classic-score-screen", "classic-gameplay-start", "classic-two-scoops", "classic-wait-opponent-mulligan",
            "classic-end-mulligan", "classic-coin-card", "classic-show-choices", "classic-custom-choice-reveal",
            "classic-sub-options", "classic-toggle-choices", "classic-draw-unknown", "classic-reveal-drawn",
            "classic-play-to-deck", "classic-show-big-card", "classic-played-big-card", "classic-triggered-big-card",
            "classic-show-emotes", "classic-enemy-emote", "classic-pending-choice-target", "classic-turn-timer",
            "classic-attack-sources", "classic-launch-attack", "classic-hide-entity", "classic-end-screen", "classic-two-scoop",
        };

        internal static bool AllInstalled(out string missing)
        {
            var list = new List<string>();
            foreach (var id in Required)
            {
                if (!Hooks.IsInstalled(id))
                {
                    list.Add(id);
                }
            }
            missing = string.Join(", ", list.ToArray());
            return list.Count == 0;
        }

        private sealed class Box<T> { public T Value; }

        private static readonly ConditionalWeakTable<PowerTask, PowerTaskList> s_taskOwners = new ConditionalWeakTable<PowerTask, PowerTaskList>();
        private static readonly ConditionalWeakTable<PowerTaskList, Box<bool>> s_started = new ConditionalWeakTable<PowerTaskList, Box<bool>>();
        private static readonly ConditionalWeakTable<AttackSpellController, AccessibleAttackSpellController> s_attacks = new ConditionalWeakTable<AttackSpellController, AccessibleAttackSpellController>();
        private static readonly ConditionalWeakTable<TurnTimer, Box<int>> s_timerSeconds = new ConditionalWeakTable<TurnTimer, Box<int>>();
        private static PowerTaskList s_endingTaskList;
        private static bool s_twoScoopsWereDisplayed;
        private static bool s_choicesWereShown;

        internal static void Initialize(GameObject root)
        {
            try
            {
                AccessibilityMgr.Initialize(root);
                root.AddComponent<AccessibleInputMgr>();
                // The old mod's simulated mouse goes first in the game's own input list, as the old mod put it
                var inputs = ClassicGame.StaticField<List<IInput>>(typeof(InputCollection), "m_Inputs");
                if (inputs != null && !inputs.Contains(AccessibleUnityInput.Get()))
                {
                    inputs.Insert(0, AccessibleUnityInput.Get());
                }
                ModLog.Info("classic: speech queue and simulated mouse ready (inputs: " + (inputs?.Count ?? -1) + ")");
                Register();
                ClassicMenus.RegisterKeyboard();
                s_ready = true;
            }
            catch (Exception e)
            {
                ModLog.Error("classic: initialization failed: " + e);
            }
        }

        private static void Guard(string what, Action action)
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                action();
            }
            catch (Exception e)
            {
                ModLog.Error($"classic {what}: {e}");
            }
            LogIfSlow(what, start);
        }

        // Lag spikes (player, 12 December 2026: "look for lag spikes in the mod"): the mod's own work that held a frame
        // up noticeably goes into the log with what it was
        internal static void LogIfSlow(string what, long start)
        {
            long ms = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000 / System.Diagnostics.Stopwatch.Frequency;
            if (ms >= 50)
            {
                ModLog.Info($"[timing] the mod's {what} took {ms} ms");
            }
        }

        private static bool InGame => s_ready && GameState.Get() != null;

        private static void StartTaskList(PowerTask task)
        {
            if (!InGame || task == null || !s_taskOwners.TryGetValue(task, out var list))
            {
                return;
            }
            if (s_started.TryGetValue(list, out var started) && started.Value)
            {
                return;
            }
            s_started.Remove(list);
            s_started.Add(list, new Box<bool> { Value = true });
            Guard("task list start", () => AccessiblePowerTaskListDescriber.Get().OnPowerTaskListStart(list));
        }

        private static void Register()
        {
            // Power task lists: start (the first task of a list starts) and end (just before the game removes the
            // entities queued for removal, where the old mod fired its complete event)
            Hooks.Postfix("classic-create-task", (instance, args, result) =>
            {
                if (result is PowerTask task && instance is PowerTaskList list)
                {
                    s_taskOwners.Remove(task);
                    s_taskOwners.Add(task, list);
                }
            });
            Hooks.Prefix("classic-task-start-realtime", (instance, args) => { StartTaskList(instance as PowerTask); return false; });
            Hooks.Prefix("classic-task-start", (instance, args) => { StartTaskList(instance as PowerTask); return false; });
            Hooks.Prefix("classic-task-start-concede", (instance, args) => { StartTaskList(instance as PowerTask); return false; });
            Hooks.Prefix("classic-tasklist-ended", (instance, args) => { s_endingTaskList = args[0] as PowerTaskList; return false; });
            Hooks.Prefix("classic-remove-queued", (instance, args) =>
            {
                var list = s_endingTaskList;
                s_endingTaskList = null;
                if (list != null && InGame)
                {
                    Guard("task list end", () => list.FireCompleteEvent());
                }
                return false;
            });

            // The game waits while the old narration is still speaking (game speed)
            Hooks.Prefix("classic-can-process", (instance, args) =>
                Active && (AccessiblePowerTaskListDescriber.Get().IsBusy() || AccessiblePlayDescriber.Get().IsBusy()));
            Hooks.Prefix("classic-create-game", (instance, args) =>
            {
                // Entity ids start again in every game
                ClassicGame.ForgetBigCardOrigins();
                if (s_ready && ClassicMatchAllowed)
                {
                    Guard("game start", () => AccessiblePowerTaskListDescriber.Get().OnGameStart());
                }
                return false;
            });
            // The score screens of some modes aren't accessible: skip them, as the old mod did
            Hooks.Prefix("classic-score-screen", (instance, args) => Active);

            Hooks.Prefix("classic-gameplay-start", (instance, args) =>
            {
                if (s_ready && ClassicMatchAllowed)
                {
                    Guard("gameplay start", () =>
                    {
                        ResetMulligan();
                        AccessibleGameplay.Get().OnGameplayScreenStart();
                    });
                }
                return false;
            });

            Hooks.Prefix("classic-two-scoops", (instance, args) =>
            {
                s_twoScoopsWereDisplayed = instance.Field<bool>("m_twoScoopsDisplayed");
                return false;
            });
            Hooks.Postfix("classic-two-scoops", (instance, args, result) =>
            {
                if (Active && !s_twoScoopsWereDisplayed && instance.Field<TurnStartIndicator>("m_turnStartInstance") != null)
                {
                    Guard("turn start", () => AccessibleGameplay.Get().OnTurnStart());
                }
            });

            // Build 54's call was the first line of the coroutine: said when the game starts it (it makes it twice)
            ClassicGaps.AtCoroutineStart("classic-wait-opponent-mulligan", typeof(MulliganManager), "WaitForOpponentToFinishMulligan", (instance, args) =>
            {
                if (Active) Guard("waiting for mulligan", () => AccessibleGameplay.Get().WaitingForOpponentToFinishMulligan());
            });
            Hooks.Prefix("classic-end-mulligan", (instance, args) =>
            {
                if (Active) Guard("end mulligan", () => AccessibleGameplay.Get().EndMulligan());
                return false;
            });
            Hooks.Prefix("classic-coin-card", (instance, args) =>
            {
                if (Active) Guard("coin card", () => AccessibleGameplay.Get().OnCoinCard());
                return false;
            });

            // Choices (Discover, Choose One, sub-options)
            Hooks.Postfix("classic-show-choices", (instance, args, result) =>
            {
                if (Active && args[1] is bool friendly && friendly && args[0] is ChoiceCardMgr.ChoiceState state)
                {
                    Guard("choices", () => AccessibleGameplay.Get().OnChoice(state.m_cards, instance.Field<Banner>("m_choiceBanner"), state.m_isMagicItemDiscover));
                }
            });
            Hooks.Postfix("classic-custom-choice-reveal", (instance, args, result) =>
            {
                if (Active && args[1] is ChoiceCardMgr.ChoiceState state && state.m_isFriendly)
                {
                    Guard("custom choices", () => AccessibleGameplay.Get().OnChoice(state.m_cards, instance.Field<Banner>("m_choiceBanner"), state.m_isMagicItemDiscover));
                }
            });
            Hooks.Postfix("classic-sub-options", (instance, args, result) =>
            {
                if (Active && result is bool shown && shown && args[1] is ChoiceCardMgr.ChoiceState state && state.m_isFriendly)
                {
                    var subState = instance.Field<object>("m_subOptionState");
                    var cards = subState.Field<List<Card>>("m_cards");
                    if (cards != null)
                    {
                        Guard("sub-options", () => AccessibleGameplay.Get().OnSubOption(cards));
                    }
                }
            });
            Hooks.Prefix("classic-toggle-choices", (instance, args) =>
            {
                s_choicesWereShown = instance.Field<bool>("m_friendlyChoicesShown");
                return false;
            });
            Hooks.Postfix("classic-toggle-choices", (instance, args, result) =>
            {
                if (Active && s_choicesWereShown && !instance.Field<bool>("m_friendlyChoicesShown"))
                {
                    Guard("choices hidden", () => AccessibleGameplay.Get().OnChoicesHidden());
                }
            });

            // Cards moving: the old mod's calls were the first lines of these coroutines, which start when created
            Hooks.Prefix("classic-draw-unknown", (instance, args) =>
            {
                if (Active) Guard("draw unknown", () => AccessibleGameplay.Get().OnDrawUnknownOpponentCard(instance as Card));
                return false;
            });
            Hooks.Prefix("classic-reveal-drawn", (instance, args) =>
            {
                if (Active) Guard("reveal drawn", () => AccessibleGameplay.Get().OnRevealDrawnOpponentCard(instance as Card));
                return false;
            });
            Hooks.Prefix("classic-play-to-deck", (instance, args) =>
            {
                if (Active) Guard("card to deck", () => AccessibleGameplay.Get().OnCardToDeck(instance as Card));
                return false;
            });

            // Big cards (what was played or triggered), with the task list that caused them
            Hooks.Prefix("classic-played-big-card", (instance, args) =>
            {
                ClassicGame.RememberBigCardOrigin(args[0] as Entity, ClassicGame.CurrentTaskList());
                return false;
            });
            Hooks.Prefix("classic-triggered-big-card", (instance, args) =>
            {
                ClassicGame.RememberBigCardOrigin(args[0] as Entity, ClassicGame.CurrentTaskList());
                return false;
            });
            Hooks.Postfix("classic-show-big-card", (instance, args, result) =>
            {
                var card = instance as HistoryCard;
                if (Active && card != null && card.GetEntity() != null)
                {
                    Guard("big card", () => AccessibleGameplay.Get().OnShowBigCard(card));
                }
            });

            Hooks.Postfix("classic-show-emotes", (instance, args, result) =>
            {
                if (Active) Guard("emotes", () => AccessibleGameplay.Get().OnEmotesShown(instance.Field<List<EmoteOption>>("m_availableEmotes")));
            });
            Hooks.Postfix("classic-enemy-emote", (instance, args, result) =>
            {
                if (Active && args[0] != null)
                {
                    var text = args[0].Field<UberText>("m_SquelchEmoteText");
                    Guard("enemy emote", () => AccessibleGameplay.Get().OnEnemyEmotesShown(text != null ? text.Text : ""));
                }
            });
            Hooks.Postfix("classic-pending-choice-target", (instance, args, result) =>
            {
                if (Active) Guard("choice target", () => AccessibleGameplay.Get().ForceAnnounceChooseTarget());
            });

            // The turn timer's "10 seconds remaining"
            Hooks.Postfix("classic-turn-timer", (instance, args, result) =>
            {
                var timer = instance as TurnTimer;
                if (!Active || timer == null)
                {
                    return;
                }
                if (!s_timerSeconds.TryGetValue(timer, out var prev))
                {
                    prev = new Box<int>();
                    s_timerSeconds.Add(timer, prev);
                }
                int cur = Mathf.RoundToInt(timer.ComputeCountdownRemainingSec());
                AccessibilityUtils.OutputTimerIfNecessary(cur, prev.Value);
                prev.Value = cur;
            });

            // Attacks
            Hooks.Postfix("classic-attack-sources", (instance, args, result) =>
            {
                if (instance is AttackSpellController controller && args[0] is PowerTaskList list)
                {
                    s_attacks.Remove(controller);
                    s_attacks.Add(controller, new AccessibleAttackSpellController(list));
                }
            });
            Hooks.Prefix("classic-launch-attack", (instance, args) =>
            {
                if (Active && instance is AttackSpellController controller && s_attacks.TryGetValue(controller, out var acc))
                {
                    Guard("attack", () => acc.OnLaunchAttack());
                }
                return false;
            });

            // The end of the game: the old mod's end screen (Enter continues)
            Hooks.Prefix("classic-end-screen", (instance, args) =>
            {
                if (Active) Guard("end screen", () => AccessibleEndGameScreen.Get().OnShow());
                return false;
            });
            Hooks.Postfix("classic-end-screen", (instance, args, result) =>
            {
                if (Active) Guard("end screen shown", () => AccessibleEndGameScreen.Get().OnShown(instance.Field<PegUIElement>("m_hitbox")));
            });
            Hooks.Postfix("classic-two-scoop", (instance, args, result) =>
            {
                // Build 54 said this only when no XP bar animates (ClassicEndScreen decides when its hooks are there)
                // (not on the Lich King's victory screens, where Enter works only later: IccFinaleScreen says it then)
                if (Active && !IccFinaleScreen.WaitsForLines(EndGameScreen.Get())
                    && (TwoScoopSpeaks == null || (instance is EndGameTwoScoop twoScoop && !(args.Length > 0 && args[0] is bool showXpBar && !showXpBar) && TwoScoopSpeaks(twoScoop))))
                {
                    Guard("two scoop", () => AccessibilityMgr.Output(AccessibleEndGameScreen.Get(), AccessibleSpeech.PRESS_ENTER_TO_CONTINUE));
                }
            });

            Hooks.Prefix("classic-hide-entity", (instance, args) =>
            {
                if (instance is Entity entity)
                {
                    ClassicGameExtensions.RememberDefBeforeHide(entity);
                    // Build 54's add-on call (Entity.OnHideEntity): the card is about to be hidden. Not from your
                    // ally's game in the 2v2 Tavern Brawl (its cards aren't yours)
                    if (args[0] is Network.HistHideEntity hide && !AccessibleGameplayUtils.IsAwayFromOwnBoardIn2v2())
                    {
                        MacAddOns.Each("OnEntityHidden", a => a.OnEntityHidden(entity, hide.Zone));
                    }
                }
                return false;
            });
        }

        // Set by ClassicEndScreen when its XP bar hooks are installed
        internal static Func<EndGameTwoScoop, bool> TwoScoopSpeaks;

        // The old match code's attack controller for a game attack controller (Battlegrounds finishers)
        internal static AccessibleAttackSpellController AttackFor(AttackSpellController controller) => controller != null && s_attacks.TryGetValue(controller, out var attack) ? attack : null;

        // Build 54's match code runs in Battlegrounds (AccessibleBattlegroundsGameplay) and in Mercenaries
        // (AccessibleGameplayMercenaries) when its Mercenaries support is on
        internal static bool ClassicMatchAllowed => !IsMercenaries() || MercenariesAccessibilityUtils.IsSupportEnabled();

        internal static bool IsMercenaries()
        {
            var mgr = GameMgr.Get();
            return mgr != null && mgr.IsMercenaries();
        }

        // ---------- the mulligan's dealing sequence (inside a coroutine in the game, so watched each frame) ----------

        private static bool s_sentStartingHand, s_sentCoin, s_sentDealt, s_sentChoiceStart;

        private static void ResetMulligan()
        {
            s_sentStartingHand = s_sentCoin = s_sentDealt = s_sentChoiceStart = false;
        }

        private static void WatchMulligan()
        {
            var mm = MulliganManager.Get();
            if (mm == null || !mm.IsMulliganActive())
            {
                return;
            }
            var cards = mm.Field<List<Card>>("m_startingCards");
            if (cards == null || cards.Count == 0)
            {
                return;
            }
            var gameplay = AccessibleGameplay.Get();
            // Battlegrounds' hero lobby (ShowMultiplayerWaitingArea, a coroutine): build 54 announced the waiting area
            // where the game starts waiting for the player's choice; the normal mulligan steps don't happen there
            if (GameState.Get().GetBooleanGameOption(GameEntityOption.MULLIGAN_HAS_HERO_LOBBY))
            {
                if (!s_sentChoiceStart && mm.Field<bool>("m_waitingForUserInput") && !mm.Field<bool>("skipCardChoosing") && !NotificationManager.Get().IsQuotePlaying)
                {
                    s_sentChoiceStart = true;
                    var entity = GameState.Get().GetGameEntity();
                    var lobbyButton = mm.Field<NormalButton>("mulliganButton");
                    Guard("hero lobby", () => gameplay.OnEnterMultiplayerWaitingArea(cards, entity.GetMulliganBannerText(), entity.GetMulliganBannerSubtitleText(), lobbyButton));
                }
                return;
            }
            if (!s_sentStartingHand)
            {
                s_sentStartingHand = true;
                Guard("starting hand", () => gameplay.OnStartingHand(cards));
            }
            var coin = mm.Field<GameObject>("coinObject");
            if (!s_sentCoin && coin != null && coin.activeInHierarchy)
            {
                s_sentCoin = true;
                var me = GameState.Get()?.GetFriendlySidePlayer();
                bool first = me != null && me.HasTag(GAME_TAG.FIRST_PLAYER);
                Guard("coin result", () => gameplay.OnCoinResult(first));
            }
            if (!s_sentChoiceStart && mm.Field<bool>("m_waitingForUserInput"))
            {
                if (!s_sentDealt)
                {
                    s_sentDealt = true;
                    Guard("cards dealt", () => gameplay.OnMulliganCardsDealt(cards));
                }
                s_sentChoiceStart = true;
                var button = mm.Field<NormalButton>("mulliganButton");
                Guard("mulligan choice", () => gameplay.OnMulliganChoiceStart(cards, button));
            }
        }

        // Every frame: the mulligan watch, the menus' watches, and the old key handling when the game file has no
        // keyboard hook (otherwise the keys are handled inside the game's input update, as build 54 did)
        internal static void Frame()
        {
            if (!s_ready)
            {
                return;
            }
            if (Active)
            {
                Guard("mulligan watch", WatchMulligan);
                Guard("opponent mulligan", OpponentMulligan.Frame);
                Guard("frozen throne finale", IccFinaleScreen.Frame);
            }
            ClassicMenus.Frame();
            Guard("missed speech", AccessibilityMgr.SayMissedOnReturn);
            if (KeysToClassic && !Hooks.IsInstalled("classic-keyboard"))
            {
                Guard("input", AccessibilityMgr.HandleKeyboardInput);
            }
        }

        internal static void Leave()
        {
            if (AccessibilityMgr.CurrentScreen != null)
            {
                AccessibilityMgr.ClearScreen(AccessibilityMgr.CurrentScreen);
            }
        }
    }
}
