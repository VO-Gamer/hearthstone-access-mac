using System;
using System.Collections.Generic;
using System.Reflection;
using Accessibility;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

namespace HearthstoneAccess
{
    // Roadmap phase 1 (14 December 2026): where a card the mod drops lands comes from what the player chose with the
    // keyboard (the board and its side, the deck for trading, the hero to buy...), not from where the simulated pointer
    // happens to be on the screen. The game decides that inside InputManager.DropHeldCard and the two methods it calls,
    // by asking the mouse: is it over the board (a raycast), is the card over the deck or the pass portal, which buy or
    // sell target is under it. The drop-* call hooks (hooks.txt) let the mod answer those questions, and only for the
    // drop it started itself with Enter: any other drop gets the game's own answers. Testers lost cards to this: a
    // minion went back to the hand when the pointer missed the board (screen size, window), and a trade missed the
    // deck when the card hadn't caught up with the pointer.
    //
    // When a drop of the mod's changes nothing (no move sent, no game message, no target or choice to make next), the
    // player hears the message the mod already says for a refused move, instead of nothing.
    internal static class ClassicDrops
    {
        internal enum Intent
        {
            Board,          // on the board: a minion or location on the chosen side, a spell, weapon or hero card
            Move,           // Battlegrounds: a minion to another place on your board (the place is still the pointer's)
            DeckAction,     // trade, forge or prepare
            ReverseTarget,  // the card onto what asked for it
            Pass,           // Battlegrounds Duos: to your teammate
            Buy,            // Battlegrounds: from the tavern
            Sell,           // Battlegrounds: to the tavern
        }

        private sealed class Drop
        {
            public Card Card;
            public Intent Intent;
            public Player.Side Side;
            public string Detail;
            public float Until;
            public int Frame;
            public float Started;
            public int SentBefore;
            public readonly List<string> Answers = new List<string>();
        }

        private static Drop s_pending; // Enter pressed, until the game drops that card
        private static Drop s_active;  // inside the game's DropHeldCard for that card
        private static int s_depth;    // DropHeldCard calls inside each other (counted per frame, so a call that threw
        private static int s_depthFrame = -1; // can't leave it wrong)
        private static int s_sent;     // moves this client sent (the game's options-sent event)
        private static WeakReference<GameState> s_listening;
        private static readonly FieldInfo s_hitPoint = typeof(RaycastHit).GetField("m_Point", BindingFlags.Instance | BindingFlags.NonPublic);

        // What each intent needs from the game file, for the mod to stop aiming the pointer for it
        private static string NeededHook(Intent intent)
        {
            switch (intent)
            {
                case Intent.Board:
                case Intent.Move:
                    return "drop-board-hit";
                case Intent.DeckAction:
                    return "drop-deck-area";
                case Intent.ReverseTarget:
                    return "drop-reverse-hit";
                case Intent.Pass:
                    return "drop-pass-area";
                default:
                    return "drop-hover-target";
            }
        }

        // Enter is about to drop the held card. True when the game file takes the mod's answers for this kind of drop
        // (then the pointer's place doesn't matter); false when the game decides by the pointer, as before.
        internal static bool Expect(Card card, Intent intent, Player.Side side, string detail)
        {
            s_pending = null;
            if (card == null)
            {
                return false;
            }
            if (!Hooks.CanSupplyResults || !Hooks.IsInstalled("drop-card"))
            {
                Fallbacks.Used("pointer drop", intent.ToString(), Hooks.CanSupplyResults ? "the drop-card hook is missing" : "the hooks can't answer");
                return false;
            }
            Listen();
            s_pending = new Drop
            {
                Card = card,
                Intent = intent,
                Side = side,
                Detail = detail,
                Until = Time.realtimeSinceStartup + 3f,
            };
            var hook = NeededHook(intent);
            if (!Hooks.IsInstalled(hook))
            {
                Fallbacks.Used("pointer drop", intent.ToString(), "the " + hook + " hook is missing");
                return false;
            }
            return true;
        }

        private static void Listen()
        {
            var gs = GameState.Get();
            if (gs == null || (s_listening != null && s_listening.TryGetTarget(out var listened) && listened == gs))
            {
                return;
            }
            try
            {
                gs.RegisterOptionsSentListener(OnOptionsSent);
                s_listening = new WeakReference<GameState>(gs);
            }
            catch (Exception e)
            {
                ModLog.Error("drop: couldn't listen for sent moves: " + e.Message);
            }
        }

        private static void OnOptionsSent(Network.Options.Option option, object userData) => s_sent++;

        // The drop the game is making now, if it's the mod's (the call hooks run only inside DropHeldCard, in that frame)
        private static Drop Active => s_active != null && s_active.Frame == Time.frameCount ? s_active : null;

        // An answer for one of the game's questions (logged with the drop)
        private static bool Answer(Drop drop, string what, object value)
        {
            drop.Answers.Add(what);
            return Hooks.SkipWith(value);
        }

        private static bool Guarded(string id, Func<bool> handler)
        {
            try
            {
                return handler();
            }
            catch (Exception e)
            {
                ModLog.Error($"drop {id}: {e.Message}");
                return false;
            }
        }

        internal static void Register()
        {
            Hooks.Prefix("drop-card", (i, a) =>
            {
                if (s_depthFrame != Time.frameCount)
                {
                    s_depthFrame = Time.frameCount;
                    s_depth = 0;
                }
                s_depth++;
                if (s_depth > 1)
                {
                    return false;
                }
                s_active = null;
                var pending = s_pending;
                if (pending == null)
                {
                    return false;
                }
                bool cancelled = a.Length > 0 && a[0] is bool b && b;
                var held = (i as InputManager)?.GetHeldCard();
                if (cancelled || Time.realtimeSinceStartup > pending.Until || (held != null && held != pending.Card))
                {
                    s_pending = null;
                    return false;
                }
                if (held == null)
                {
                    return false;
                }
                s_pending = null;
                pending.Frame = Time.frameCount;
                pending.Started = Time.realtimeSinceStartup;
                pending.SentBefore = s_sent;
                s_active = pending;
                return false;
            });
            Hooks.Postfix("drop-card", (i, a, r) =>
            {
                if (s_depthFrame != Time.frameCount)
                {
                    s_depth = 0;
                    s_active = null;
                    return;
                }
                s_depth = Math.Max(0, s_depth - 1);
                if (s_depth > 0)
                {
                    return;
                }
                var drop = Active;
                s_active = null;
                if (drop != null)
                {
                    Finish(drop);
                }
            });

            // Over the board? (minions, locations and weapons; spells and hero cards; the card dragged in reverse target
            // mode). Yes for the mod's board drops, with the side the player chose (a card that may go to either side
            // goes by the hit's place), no for buying and selling (the card goes to a buy or sell target instead).
            Hooks.Prefix("drop-board-hit", (i, a) => Guarded("board hit", () => AnswerBoardHit(a)));
            Hooks.Prefix("drop-spell-hit", (i, a) => Guarded("spell hit", () => AnswerBoardHit(a)));
            Hooks.Prefix("drop-reverse-hit", (i, a) => Guarded("reverse hit", () =>
            {
                var drop = Active;
                return drop != null && drop.Intent == Intent.ReverseTarget && Answer(drop, "over the board", true);
            }));

            // Is the card over the deck (trade, forge, prepare) or the pass portal? Only when that's what the player chose,
            // so a card played next to the deck can't be traded by accident
            Hooks.Prefix("drop-deck-area", (i, a) => Guarded("deck area", () => AnswerArea(i, Intent.DeckAction, "deck")));
            Hooks.Prefix("drop-pass-area", (i, a) => Guarded("pass area", () => AnswerArea(i, Intent.Pass, "pass portal")));
            Hooks.Prefix("drop-alt-area", (i, a) => Guarded("alternate area", () => AnswerArea(i, Intent.Pass, "pass portal (board)")));

            // Battlegrounds: which buy or sell target the card was dropped on
            Hooks.Prefix("drop-hover-target", (i, a) => Guarded("hover target", () =>
            {
                var drop = Active;
                var card = a.Length > 0 ? a[0] as Card : null;
                if (drop == null || card == null || card != drop.Card || card.GetEntity() == null
                    || card.GetEntity().HasTag(GAME_TAG.IS_A_SHOP_CHOICE_CARD))
                {
                    return false;
                }
                if (drop.Intent != Intent.Buy && drop.Intent != Intent.Sell)
                {
                    return Answer(drop, "no buy or sell target", null);
                }
                var target = HoverTarget(card, drop.Intent, out string why);
                if (target == null)
                {
                    drop.Answers.Add("buy or sell target left to the pointer (" + why + ")");
                    return false;
                }
                return Answer(drop, (drop.Intent == Intent.Buy ? "buy" : "sell") + " target " + why, target);
            }));
        }

        private static bool AnswerBoardHit(object[] a)
        {
            var drop = Active;
            if (drop == null || a.Length < 3)
            {
                return false;
            }
            switch (drop.Intent)
            {
                case Intent.Board:
                case Intent.Move:
                    break;
                case Intent.Buy:
                case Intent.Sell:
                case Intent.Pass:
                case Intent.DeckAction:
                    return Answer(drop, "not over the board", false);
                default:
                    return false;
            }
            if (s_hitPoint == null)
            {
                drop.Answers.Add("board hit left to the pointer (no RaycastHit.m_Point)");
                return false;
            }
            var zone = ZoneMgr.Get()?.FindZoneOfType<ZonePlay>(drop.Side);
            var collider = zone != null ? zone.GetComponent<Collider>() : null;
            var point = collider != null ? collider.bounds.center : zone != null ? zone.transform.position : Vector3.zero;
            // The game takes a point with z below -4 as the friendly side (InputManager.IsOverFriendlyPlayZone)
            bool friendly = drop.Side == Player.Side.FRIENDLY;
            if ((point.z < -4f) != friendly)
            {
                point.z = friendly ? -5f : 0f;
            }
            object hit = a[2] ?? default(RaycastHit);
            s_hitPoint.SetValue(hit, point);
            a[2] = hit;
            return Answer(drop, $"over the {(friendly ? "friendly" : "opposing")} board", true);
        }

        private static bool AnswerArea(object instance, Intent area, string name)
        {
            var drop = Active;
            if (drop == null || !(instance is Card card) || card != drop.Card)
            {
                return false;
            }
            bool yes = drop.Intent == area;
            return Answer(drop, (yes ? "over the " : "not over the ") + name, yes);
        }

        // The game's buy and sell targets (Battlegrounds): hidden cards on the friendly side whose move option takes the
        // held card. The one whose option is valid for this card (a tavern minion can be bought, a board minion sold);
        // else the nearest to the hero the pointer was aimed at before, so the game says what's wrong (not enough Gold).
        private static MoveMinionHoverTarget HoverTarget(Card held, Intent intent, out string why)
        {
            why = "no targets";
            var gs = GameState.Get();
            var zones = ZoneMgr.Get()?.FindZonesOfType<ZoneMoveMinionHoverTarget>(Player.Side.FRIENDLY);
            if (gs == null || zones == null)
            {
                return null;
            }
            var options = gs.GetOptionsPacket()?.List;
            int heldId = held.GetEntity().GetEntityId();
            var hero = intent == Intent.Buy ? gs.GetFriendlySidePlayer()?.GetHeroCard() : gs.GetOpposingSidePlayer()?.GetHeroCard();
            Card best = null;
            bool bestValid = false;
            float bestDistance = float.MaxValue;
            foreach (var zone in zones)
            {
                foreach (var card in zone.GetCards())
                {
                    if (card == null || card.GetEntity() == null)
                    {
                        continue;
                    }
                    int id = card.GetEntity().GetEntityId();
                    bool valid = false;
                    if (options != null)
                    {
                        foreach (var option in options)
                        {
                            if (option != null && option.Type == Network.Options.Option.OptionType.POWER && option.Main != null
                                && option.Main.ID == id && option.Main.IsValidTarget(heldId))
                            {
                                valid = true;
                                break;
                            }
                        }
                    }
                    float distance = hero != null ? Vector3.Distance(card.transform.position, hero.transform.position) : 0f;
                    if (best == null || (valid && !bestValid) || (valid == bestValid && distance < bestDistance))
                    {
                        best = card;
                        bestValid = valid;
                        bestDistance = distance;
                    }
                }
            }
            if (best == null)
            {
                return null;
            }
            var actor = best.GetActor();
            var target = actor != null ? actor.GetComponent<MoveMinionHoverTarget>() : null;
            if (target == null)
            {
                target = best.GetComponentInChildren<MoveMinionHoverTarget>();
            }
            why = target == null ? "the target has no MoveMinionHoverTarget" : bestValid ? "(takes this card)" : "(nearest; doesn't take this card)";
            return target;
        }

        // After the game's drop: logged, and when nothing came of it, the player hears so
        private static void Finish(Drop drop)
        {
            var gs = GameState.Get();
            bool sent = s_sent > drop.SentBefore;
            bool error = Hooks.LastGameErrorAt >= drop.Started;
            bool next = gs != null && (gs.IsInTargetMode() || gs.IsInSubOptionMode() || gs.IsInChoiceMode());
            string name = drop.Card != null && drop.Card.GetEntity() != null ? drop.Card.GetEntity().GetName() : "?";
            string result = sent ? "move sent" : error ? "the game said why not" : next ? "the game asks for more" : "nothing happened";
            if (drop.Intent == Intent.Move && sent)
            {
                // The place the game sent, next to the one the player chose (Battlegrounds still aims at it with the pointer)
                var last = gs?.Field<object>("m_lastSelectedOption");
                result += $"; the game sent position {last?.Field<int>("m_position").ToString() ?? "?"}";
            }
            ModLog.Info($"drop: {drop.Intent} {name} ({drop.Detail}): {(drop.Answers.Count > 0 ? string.Join(", ", drop.Answers) : "no answers")}; {result}");
            // A Battlegrounds move to the place the minion is already in sends nothing either: only the others are told
            if (!sent && !error && !next && drop.Intent != Intent.Move)
            {
                AccessibilityMgr.Output(AccessibleGameplay.Get(), Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_NOT_ACCEPTED", "The game didn't accept that. Try again."));
            }
        }
    }
}
