using System.Collections.Generic;
using HearthstoneAccess.Core;

namespace HearthstoneAccess.Game
{
    // Spoken descriptions of cards, composed from snapshot data with the old mod's wording.
    internal static class Describe
    {
        internal static string Name(CardInfo c)
        {
            if (c == null)
            {
                return "";
            }
            if (!c.Revealed || string.IsNullOrEmpty(c.Name))
            {
                if (c.Kind == CardKind.Secret || c.Area == Area.Secrets)
                {
                    return string.IsNullOrEmpty(c.ClassName)
                        ? Text.Get("ACCESSIBILITY_GAMEPLAY_UNKNOWN_SECRET", "Secret")
                        : Text.Get("ACCESSIBILITY_GLOBAL_SECRET", "{0} secret", c.ClassName);
                }
                return Text.Get("ACCESSIBILITY_GAMEPLAY_UNKNOWN_CARD", "Unknown card");
            }
            return c.Name;
        }

        // "Your Raid Leader" / "Your opponent's Raid Leader"; heroes are "Your Hero" / "Your opponent's Hero"
        internal static string FullName(CardInfo c)
        {
            string name = c.Kind == CardKind.Hero ? Text.Get("ACCESSIBILITY_GAMEPLAY_HERO", "Hero") : Name(c);
            return c.Friendly
                ? Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_PLAYER_ENTITY_FULL_NAME", "Your {0}", name)
                : Text.Get("ACCESSIBILITY_GAMEPLAY_DIFF_OPPONENT_ENTITY_FULL_NAME", "Your opponent's {0}", name);
        }

        internal static string Mana(int cost) => Text.Get("ACCESSIBILITY_READ_CARD_COST", "{0} mana", cost);

        internal static string Stats(CardInfo c)
        {
            switch (c.Kind)
            {
                case CardKind.Minion:
                    return Text.Get("ACCESSIBILITY_READ_CARD_ATK_HEALTH", "{0} {1}", c.Atk, c.Health);
                case CardKind.Weapon:
                    return Text.Get("ACCESSIBILITY_READ_CARD_ATK_DURABILITY", "{0} {1}", c.Atk, c.Durability);
                case CardKind.Location:
                    return Text.Get("ACCESSIBILITY_READ_CARD_DURABILITY", "{0} durability", c.Durability);
                case CardKind.Hero:
                    var parts = new List<string> { Text.Get("ACCESSIBILITY_READ_HERO_CARD_HEALTH", "{0} health", c.Health) };
                    if (c.Armor > 0)
                    {
                        parts.Add(Text.Get("ACCESSIBILITY_READ_HERO_CARD_ARMOR", "{0} armor", c.Armor));
                    }
                    if (c.Atk > 0)
                    {
                        parts.Add(Text.Get("ACCESSIBILITY_READ_HERO_CARD_ATK", "{0} attack", c.Atk));
                    }
                    return string.Join(", ", parts.ToArray());
                default:
                    return null;
            }
        }

        // Status words a sighted player sees on the card (glows, shields, frost...)
        internal static List<string> Statuses(CardInfo c, bool myTurn)
        {
            var list = new List<string>();
            if (c.Taunt) list.Add(Text.Get("ACCESSIBILITY_STATUS_TAUNT", "taunt"));
            if (c.DivineShield) list.Add(Text.Get("ACCESSIBILITY_STATUS_DIVINE_SHIELD", "divine shield"));
            if (c.Stealth) list.Add(Text.Get("ACCESSIBILITY_STATUS_STEALTH", "stealthed"));
            if (c.Frozen) list.Add(Text.Get("ACCESSIBILITY_STATUS_FROZEN", "frozen"));
            if (c.Immune) list.Add(Text.Get("ACCESSIBILITY_STATUS_IMMUNE", "immune"));
            if (c.Dormant) list.Add(Text.Get("ACCESSIBILITY_STATUS_DORMANT", "dormant"));
            if (c.Silenced) list.Add(Text.Get("ACCESSIBILITY_STATUS_SILENCED", "silenced"));
            if (c.Reborn) list.Add(Text.Get("ACCESSIBILITY_STATUS_REBORN", "reborn"));
            if (c.Windfury) list.Add(Text.Get("ACCESSIBILITY_STATUS_WINDFURY", "windfury"));
            if (c.Poisonous || c.Venomous) list.Add(Text.Get("ACCESSIBILITY_STATUS_POISONOUS", "poisonous"));
            if (c.Lifesteal) list.Add(Text.Get("ACCESSIBILITY_STATUS_LIFESTEAL", "lifesteal"));
            return list;
        }

        // The label spoken when the cursor lands on a card
        internal static string Label(CardInfo c, MatchSnapshot s)
        {
            var parts = new List<string> { Name(c) };
            switch (c.Area)
            {
                case Area.Hand:
                    if (c.Revealed)
                    {
                        parts.Add(Mana(c.Cost));
                        var stats = Stats(c);
                        if (stats != null)
                        {
                            parts.Add(stats);
                        }
                    }
                    if (c.Friendly && s.MyTurn && c.CanAct && s.Mode == Mode.Main)
                    {
                        parts.Add(Text.Get("ACCESSIBILITY_STATUS_PLAYABLE", "playable"));
                    }
                    break;
                case Area.HeroPower:
                    parts.Add(Mana(c.Cost));
                    if (c.Exhausted)
                    {
                        parts.Add(Text.Get("ACCESSIBILITY_STATUS_USED", "used"));
                    }
                    else if (c.Friendly && s.MyTurn && c.CanAct && s.Mode == Mode.Main)
                    {
                        parts.Add(Text.Get("ACCESSIBILITY_STATUS_USABLE", "usable"));
                    }
                    break;
                default:
                    {
                        var stats = Stats(c);
                        if (stats != null)
                        {
                            parts.Add(stats);
                        }
                        parts.AddRange(Statuses(c, s.MyTurn));
                        if (c.Friendly && s.MyTurn && c.CanAct && s.Mode == Mode.Main && (c.Kind == CardKind.Minion || c.Kind == CardKind.Hero))
                        {
                            parts.Add(Text.Get("ACCESSIBILITY_STATUS_CAN_ATTACK", "can attack"));
                        }
                        else if (c.Friendly && s.MyTurn && c.CanAct && s.Mode == Mode.Main && c.Kind == CardKind.Location)
                        {
                            parts.Add(Text.Get("ACCESSIBILITY_STATUS_USABLE", "usable"));
                        }
                        break;
                    }
            }
            if (s.Mode == Mode.Target && c.IsTarget)
            {
                parts.Add(Text.Get("ACCESSIBILITY_STATUS_VALID_TARGET", "target"));
            }
            return string.Join(", ", parts.ToArray());
        }

        // Up/Down lines: the card's text, then its cost and stats in full
        internal static IList<string> Lines(CardInfo c, System.Func<int, string> cardText)
        {
            var lines = new List<string>();
            if (!c.Revealed)
            {
                return lines;
            }
            var text = cardText(c.Id);
            if (!string.IsNullOrEmpty(text))
            {
                lines.Add(text);
            }
            if (c.Kind != CardKind.Hero)
            {
                lines.Add(Mana(c.Cost));
            }
            var stats = Stats(c);
            if (!string.IsNullOrEmpty(stats))
            {
                lines.Add(stats);
            }
            return lines;
        }

        internal static string CountCards(int n) => Text.Get("ACCESSIBILITY_GAMEPLAY_N_CARDS", "{0} |4(card,cards)", n);

        // "1 Murloc Raider and 2 Fireball"
        internal static string CountedNames(IList<CardInfo> cards)
        {
            var order = new List<string>();
            var counts = new Dictionary<string, int>();
            foreach (var c in cards)
            {
                var n = Name(c);
                if (!counts.ContainsKey(n))
                {
                    counts[n] = 0;
                    order.Add(n);
                }
                counts[n]++;
            }
            var parts = new List<string>();
            foreach (var n in order)
            {
                parts.Add(counts[n] + " " + n);
            }
            return Text.JoinAnd(parts);
        }
    }
}
