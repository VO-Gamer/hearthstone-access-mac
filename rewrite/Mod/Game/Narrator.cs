using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess.Game
{
    // Says what happened between two snapshots, in the old mod's "diff" wording: turns, attacks, plays, draws,
    // summons, damage, healing, deaths, status changes. Pure: snapshots in, sentences out, so it's tested without
    // the game (Tests/). Snapshots are taken as the game animates, so speech follows what a sighted player sees.
    // Only things visible on the board or derivable from it are said (ARCHITECTURE.md section 7): the opponent's
    // hidden cards are counted, never named.
    internal sealed class Narrator
    {
        // Looks up an entity that left the tracked areas (to learn where it went). Null in tests = unknown.
        private readonly Func<int, CardInfo> m_lookup;

        internal Narrator(Func<int, CardInfo> lookup)
        {
            m_lookup = lookup;
        }

        internal List<string> Diff(MatchSnapshot prev, MatchSnapshot cur)
        {
            var said = new List<string>();
            if (prev == null || cur == null)
            {
                return said;
            }

            // Turn changes first: everything after belongs to the new turn
            bool mulliganOver = prev.Mode == Mode.Mulligan && cur.Mode != Mode.Mulligan;
            if (cur.Turn != prev.Turn || cur.MyTurn != prev.MyTurn || mulliganOver)
            {
                if (cur.Mode != Mode.Mulligan && cur.Mode != Mode.GameOver)
                {
                    if (cur.MyTurn)
                    {
                        var turn = Text.Get("ACCESSIBILITY_GAMEPLAY_YOUR_TURN", "Your turn");
                        said.Add(turn + ". " + Text.Get("ACCESSIBILITY_GAMEPLAY_PLAYER_TURN_START_READ_MANA", "You have {0} mana", cur.Me.Mana));
                    }
                    else if (prev.MyTurn || mulliganOver)
                    {
                        said.Add(Text.Get("ACCESSIBILITY_GAMEPLAY_OPPONENT_TURN", "Opponent's turn"));
                    }
                }
            }

            // Attacks (the game entity's proposed attacker and defender)
            if (cur.ProposedAttacker != 0 && cur.ProposedDefender != 0 &&
                (cur.ProposedAttacker != prev.ProposedAttacker || cur.ProposedDefender != prev.ProposedDefender))
            {
                var attacker = cur.Get(cur.ProposedAttacker);
                var defender = cur.Get(cur.ProposedDefender);
                if (attacker != null && defender != null)
                {
                    said.Add(Text.Get("ACCESSIBILITY_GAMEPLAY_ENTITY_ATTACKED", "{0} attacked {1}", FullName(attacker), FullNameLower(defender)));
                }
            }

            PlaysAndMoves(prev, cur, said);
            HeroPowers(prev, cur, said);
            StatChanges(prev, cur, said);
            Draws(prev, cur, said, true);
            Draws(prev, cur, said, false);
            return said;
        }

        private static string FullName(CardInfo c) => Describe.FullName(c);

        // Second position in a sentence: "attacked your opponent's Hero"
        private static string FullNameLower(CardInfo c)
        {
            var name = Describe.FullName(c);
            return name.Length > 0 ? char.ToLowerInvariant(name[0]) + name.Substring(1) : name;
        }

        private void PlaysAndMoves(MatchSnapshot prev, MatchSnapshot cur, List<string> said)
        {
            var summonedMine = new List<CardInfo>();
            var summonedTheirs = new List<CardInfo>();
            var effects = new EffectGroups();

            // Things that left the hand
            foreach (var side in new[] { true, false })
            {
                var before = side ? prev.Me.Hand : prev.Them.Hand;
                foreach (var old in before)
                {
                    var now = cur.Get(old.Id);
                    if (now != null && now.Area == Area.Hand)
                    {
                        continue;
                    }
                    now = now ?? m_lookup?.Invoke(old.Id);
                    if (now == null)
                    {
                        continue;
                    }
                    switch (now.Area)
                    {
                        case Area.Board:
                        case Area.Weapon:
                        case Area.Hero:
                        case Area.Other:
                        case Area.Graveyard:
                            if (now.Area == Area.Graveyard && now.ZoneTag != old.ZoneTag && WasDiscard(now, cur))
                            {
                                effects.Add(now, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_DISCARDED", "was discarded"));
                                break;
                            }
                            said.Add(side
                                ? Text.Get("ACCESSIBILITY_GAMEPLAY_PLAYER_PLAYED_CARD", "You played {0}", Describe.Name(now))
                                : Text.Get("ACCESSIBILITY_GAMEPLAY_OPPONENT_PLAYED_CARD", "Your opponent played {0}", Describe.Name(now)));
                            break;
                        case Area.Secrets:
                            said.Add(side
                                ? Text.Get("ACCESSIBILITY_GAMEPLAY_PLAYER_CAST_SECRET", "You cast {0}", Describe.Name(now))
                                : Text.Get("ACCESSIBILITY_GAMEPLAY_OPPONENT_CAST_SECRET", "Your opponent cast 1 {0} secret", now.ClassName ?? ""));
                            break;
                        case Area.Deck:
                            if (prev.Mode == Mode.Mulligan || cur.Mode == Mode.Mulligan)
                            {
                                break; // mulligan replacements: the mulligan screen covers these
                            }
                            effects.Add(now, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_TO_ZONE", "moved to {0}",
                                now.Friendly ? Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_PLAYER_DECK", "your deck") : Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_OPPONENT_DECK", "your opponent's deck")));
                            break;
                    }
                }
            }

            // Things that left the board (or the weapon slot)
            foreach (var old in AllInPlay(prev))
            {
                var now = cur.Get(old.Id);
                if (now != null && now.Area == old.Area)
                {
                    continue;
                }
                now = now ?? m_lookup?.Invoke(old.Id);
                var area = now?.Area ?? Area.Graveyard;
                switch (area)
                {
                    case Area.Graveyard:
                    case Area.None:
                    case Area.Other:
                        if (old.Kind == CardKind.Weapon)
                        {
                            effects.Add(old, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_WEAPON_BROKE", "broke"));
                        }
                        else if (old.Kind == CardKind.Location)
                        {
                            effects.Add(old, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_LOCATION_WAS_DESTROYED", "was destroyed"));
                        }
                        else if (old.Kind == CardKind.Minion)
                        {
                            effects.Add(old, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_DIED", "died"));
                        }
                        break;
                    case Area.Hand:
                        effects.Add(old, now.Friendly
                            ? Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_ENTITY_RETURNED_TO_PLAYER_HAND", "returned to your hand")
                            : Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_ENTITY_RETURNED_TO_OPPONENT_HAND", "returned to your opponent's hand"));
                        break;
                    case Area.Deck:
                        effects.Add(old, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_TO_ZONE", "moved to {0}",
                            now.Friendly ? Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_PLAYER_DECK", "your deck") : Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_OPPONENT_DECK", "your opponent's deck")));
                        break;
                    case Area.Board:
                        if (now.Friendly != old.Friendly)
                        {
                            effects.Add(old, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_ENTITY_MOVED_FROM_ZONE_TO_ZONE", "moved from {0} to {1}",
                                old.Friendly ? Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_PLAYER_BATTLEFIELD", "your battlefield") : Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_OPPONENT_BATTLEFIELD", "your opponent's battlefield"),
                                now.Friendly ? Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_PLAYER_BATTLEFIELD", "your battlefield") : Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ZONE_OPPONENT_BATTLEFIELD", "your opponent's battlefield")));
                        }
                        break;
                }
            }

            // New on the board that didn't come from a hand: summoned
            foreach (var c in cur.Me.Board)
            {
                if (prev.Get(c.Id) == null || prev.Get(c.Id).Area != Area.Board)
                {
                    var before = prev.Get(c.Id);
                    if (before == null || before.Area != Area.Hand)
                    {
                        summonedMine.Add(c);
                    }
                }
            }
            foreach (var c in cur.Them.Board)
            {
                var before = prev.Get(c.Id);
                if (before == null || (before.Area != Area.Board && before.Area != Area.Hand))
                {
                    summonedTheirs.Add(c);
                }
            }
            if (summonedMine.Count > 0)
            {
                said.Add(summonedMine.Count == 1
                    ? Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_PLAYER_BATTLEFIELD", "1 {0} was summoned into your battlefield", Describe.Name(summonedMine[0]))
                    : Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_PLAYER_BATTLEFIELD", "{0} were summoned into your battlefield", Describe.CountedNames(summonedMine)));
            }
            if (summonedTheirs.Count > 0)
            {
                said.Add(summonedTheirs.Count == 1
                    ? Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_OPPONENT_BATTLEFIELD", "1 {0} was summoned into your opponent's battlefield", Describe.Name(summonedTheirs[0]))
                    : Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_OPPONENT_BATTLEFIELD", "{0} were summoned into your opponent's battlefield", Describe.CountedNames(summonedTheirs)));
            }

            // Weapons equipped from elsewhere than the hand (hand plays were said above)
            foreach (var side in new[] { true, false })
            {
                var w = side ? cur.Me.Weapon : cur.Them.Weapon;
                var pw = side ? prev.Me.Weapon : prev.Them.Weapon;
                if (w != null && (pw == null || pw.Id != w.Id))
                {
                    var before = prev.Get(w.Id);
                    if (before == null || before.Area != Area.Hand)
                    {
                        said.Add(side
                            ? Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_PLAYER_EQUIPPED_WEAPON", "your Hero equipped 1 {0}", Describe.Name(w))
                            : Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_OPPONENT_EQUIPPED_WEAPON", "your opponent's Hero equipped 1 {0}", Describe.Name(w)));
                    }
                }
            }
            said.AddRange(effects.Sentences());
        }

        // Discards: a card going from hand to graveyard on its own, not played (heuristic: it never reached play)
        private static bool WasDiscard(CardInfo now, MatchSnapshot cur) => now.Kind == CardKind.Minion || now.Kind == CardKind.Weapon;

        private static IEnumerable<CardInfo> AllInPlay(MatchSnapshot s)
        {
            foreach (var c in s.Me.Board) yield return c;
            foreach (var c in s.Them.Board) yield return c;
            if (s.Me.Weapon != null) yield return s.Me.Weapon;
            if (s.Them.Weapon != null) yield return s.Them.Weapon;
        }

        private static IEnumerable<CardInfo> Characters(MatchSnapshot s)
        {
            if (s.Me.Hero != null) yield return s.Me.Hero;
            foreach (var c in s.Me.Board) yield return c;
            if (s.Them.Hero != null) yield return s.Them.Hero;
            foreach (var c in s.Them.Board) yield return c;
        }

        private static void HeroPowers(MatchSnapshot prev, MatchSnapshot cur, List<string> said)
        {
            foreach (var side in new[] { true, false })
            {
                var hp = side ? cur.Me.HeroPower : cur.Them.HeroPower;
                var old = hp != null ? prev.Get(hp.Id) : null;
                if (hp != null && old != null && hp.Exhausted && !old.Exhausted && cur.Turn == prev.Turn)
                {
                    said.Add(side
                        ? Text.Get("ACCESSIBILITY_GAMEPLAY_PLAYER_USED_HERO_POWER", "You used {0}", Describe.Name(hp))
                        : Text.Get("ACCESSIBILITY_GAMEPLAY_OPPONENT_USED_HERO_POWER", "Your opponent used {0}", Describe.Name(hp)));
                }
            }
        }

        private static void StatChanges(MatchSnapshot prev, MatchSnapshot cur, List<string> said)
        {
            var effects = new EffectGroups();
            foreach (var c in Characters(cur))
            {
                var old = prev.Get(c.Id);
                if (old == null || old.Area != c.Area || !c.Revealed || !old.Revealed)
                {
                    continue;
                }
                if (old.CardId != c.CardId && c.Kind == CardKind.Minion)
                {
                    effects.Add(old, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_TRANSFORMED", "transformed into 1 {0}", Describe.Name(c)));
                    continue;
                }
                int damage = (old.Health + old.Armor) - (c.Health + c.Armor);
                bool maxChanged = old.MaxHealth != c.MaxHealth;
                if (damage > 0 && !maxChanged)
                {
                    effects.Add(c, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_TOOK_N_DAMAGE", "took {0} damage", damage));
                }
                else if (damage < 0 && !maxChanged && c.Armor == old.Armor)
                {
                    effects.Add(c, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_RECOVERED_N_HEALTH", "recovered {0} health", -damage));
                }
                else if (c.Armor > old.Armor && c.Health == old.Health)
                {
                    effects.Add(c, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_GAINED_STATS", "gained {0}",
                        Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_N_ARMOR", "{0} armor", c.Armor - old.Armor)));
                }

                // Buffs and debuffs to attack and maximum health
                var gained = new List<string>();
                var lost = new List<string>();
                if (c.Atk != old.Atk && c.Kind == CardKind.Minion)
                {
                    (c.Atk > old.Atk ? gained : lost).Add(Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_N_ATTACK", "{0} attack", Math.Abs(c.Atk - old.Atk)));
                }
                if (maxChanged && c.Kind == CardKind.Minion)
                {
                    (c.MaxHealth > old.MaxHealth ? gained : lost).Add(Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_N_HEALTH", "{0} health", Math.Abs(c.MaxHealth - old.MaxHealth)));
                }
                if (c.Taunt && !old.Taunt) gained.Add(Text.Get("ACCESSIBILITY_STATUS_TAUNT", "taunt"));
                if (!c.Taunt && old.Taunt && !c.Silenced) lost.Add(Text.Get("ACCESSIBILITY_STATUS_TAUNT", "taunt"));
                if (c.DivineShield && !old.DivineShield) gained.Add(Text.Get("ACCESSIBILITY_STATUS_DIVINE_SHIELD", "divine shield"));
                if (!c.DivineShield && old.DivineShield) lost.Add(Text.Get("ACCESSIBILITY_STATUS_DIVINE_SHIELD", "divine shield"));
                if (gained.Count > 0)
                {
                    effects.Add(c, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_GAINED_STATS", "gained {0}", Text.JoinAnd(gained)));
                }
                if (lost.Count > 0)
                {
                    effects.Add(c, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_LOST_STATS", "lost {0}", Text.JoinAnd(lost)));
                }

                if (c.Frozen && !old.Frozen) effects.Add(c, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_BECAME_FROZEN", "became frozen"));
                if (!c.Frozen && old.Frozen) effects.Add(c, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_NO_LONGER_FROZEN", "is no longer frozen"));
                if (c.Silenced && !old.Silenced) effects.Add(c, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_BECAME_SILENCED", "was silenced"));
                if (c.Stealth && !old.Stealth) effects.Add(c, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_BECAME_STEALTHED", "became stealthed"));
                if (c.Immune && !old.Immune) effects.Add(c, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_BECAME_IMMUNE", "became immune"));
                if (!c.Immune && old.Immune) effects.Add(c, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_NO_LONGER_IMMUNE", "is no longer immune"));
                if (c.Dormant && !old.Dormant) effects.Add(c, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_BECAME_DORMANT", "became dormant"));
                if (!c.Dormant && old.Dormant) effects.Add(c, Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_NO_LONGER_DORMANT", "is no longer dormant"));
            }
            said.AddRange(effects.Sentences());
        }

        private static void Draws(MatchSnapshot prev, MatchSnapshot cur, List<string> said, bool mine)
        {
            var hand = mine ? cur.Me.Hand : cur.Them.Hand;
            var prevSide = mine ? prev.Me : prev.Them;
            var drawn = new List<CardInfo>();
            var added = new List<CardInfo>();
            foreach (var c in hand)
            {
                if (prevSide.HandIds.Contains(c.Id))
                {
                    continue;
                }
                var before = prev.Get(c.Id);
                if (before != null && before.Area != Area.Hand && before.Area != Area.Deck)
                {
                    continue; // returned from the board: said by PlaysAndMoves
                }
                if (prevSide.DeckIds.Contains(c.Id))
                {
                    drawn.Add(c);
                }
                else
                {
                    added.Add(c);
                }
            }
            if (cur.Mode == Mode.Mulligan && prev.Mode != Mode.Mulligan && mine)
            {
                return; // the opening hand is read by the mulligan screen
            }
            if (mine)
            {
                if (drawn.Count > 0)
                {
                    said.Add(Text.Get("ACCESSIBILITY_GAMEPLAY_PLAYER_DREW_CARDS", "You drew {0}", Describe.CountedNames(drawn)));
                }
                if (added.Count > 0)
                {
                    said.Add(added.Count == 1
                        ? Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_PLAYER_HAND", "1 {0} was added to your hand", Describe.Name(added[0]))
                        : Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_PLAYER_HAND", "{0} were added to your hand", Describe.CountedNames(added)));
                }
            }
            else
            {
                if (drawn.Count > 0)
                {
                    said.Add(Text.Get("ACCESSIBILITY_GAMEPLAY_OPPONENT_DREW_CARDS", "Your opponent drew {0}", Describe.CountCards(drawn.Count)));
                }
                if (added.Count > 0)
                {
                    // Named only if the card is visible to the player (revealed, e.g. returned or a known copy)
                    bool allKnown = added.TrueForAll(c => c.Revealed);
                    if (allKnown)
                    {
                        said.Add(added.Count == 1
                            ? Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_OPPONENT_HAND", "1 {0} was added to your opponent's hand", Describe.Name(added[0]))
                            : Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_OPPONENT_HAND", "{0} were added to your opponent's hand", Describe.CountedNames(added)));
                    }
                    else
                    {
                        said.Add(added.Count == 1
                            ? Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_OPPONENT_HAND", "1 {0} was added to your opponent's hand", Text.Get("ACCESSIBILITY_GAMEPLAY_CARD", "card"))
                            : Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_OPPONENT_HAND", "{0} were added to your opponent's hand", Describe.CountCards(added.Count)));
                    }
                }
            }
        }

        // Groups entities that had the same effect: "Your Hero and your Raid Leader took 3 damage"
        private sealed class EffectGroups
        {
            private readonly List<string> m_order = new List<string>();
            private readonly Dictionary<string, List<CardInfo>> m_by = new Dictionary<string, List<CardInfo>>();

            public void Add(CardInfo c, string effect)
            {
                if (!m_by.TryGetValue(effect, out var list))
                {
                    list = new List<CardInfo>();
                    m_by[effect] = list;
                    m_order.Add(effect);
                }
                list.Add(c);
            }

            public IEnumerable<string> Sentences()
            {
                foreach (var effect in m_order)
                {
                    var names = new List<string>();
                    var list = m_by[effect];
                    for (int i = 0; i < list.Count; i++)
                    {
                        names.Add(i == 0 ? FullName(list[i]) : FullNameLower(list[i]));
                    }
                    yield return Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_ENTITY_SPEECHES_FORMAT", "{0} {1}", Text.JoinAnd(names), effect);
                }
            }
        }
    }
}
