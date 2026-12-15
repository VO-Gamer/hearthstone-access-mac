using Hearthstone.DataModels;
using System;
using System.Collections.Generic;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // Shared text helpers for the Mercenaries screens (macOS port addition)
    static class MercenariesAccessibilityUtils
    {
        private static bool? s_supportEnabled;

        // Mercenaries support is unfinished, so it's off unless Accessibility/enable-mercenaries.txt exists
        // Build 54 kept its unfinished Mercenaries support off unless Accessibility/enable-mercenaries.txt existed; the
        // rewrite has it on (Accessibility/disable-mercenaries.txt turns it off)
        internal static bool IsSupportEnabled()
        {
            if (!s_supportEnabled.HasValue)
            {
                try
                {
                    s_supportEnabled = !System.IO.File.Exists(System.IO.Path.Combine(MacSpeech.GetHearthstoneRoot(), "Accessibility", "disable-mercenaries.txt"));
                }
                catch (Exception)
                {
                    s_supportEnabled = true;
                }
            }
            return s_supportEnabled.Value;
        }

        internal static bool IsPlayingMercenaries()
        {
            try
            {
                return GameState.Get()?.GetGameEntity() is LettuceMissionEntity;
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal static string GetRoleName(TAG_ROLE role)
        {
            switch (role)
            {
                case TAG_ROLE.TANK:
                    return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ROLE_PROTECTOR", "Protector");
                case TAG_ROLE.FIGHTER:
                    return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ROLE_FIGHTER", "Fighter");
                case TAG_ROLE.CASTER:
                    return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ROLE_CASTER", "Caster");
                default:
                    return "";
            }
        }

        internal static string GetNodeStateName(object state)
        {
            switch (state?.ToString())
            {
                case "UNLOCKED":
                    return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NODE_AVAILABLE", "available");
                case "COMPLETE":
                    return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COMPLETED", "completed");
                case "LOCKED":
                    return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LOCKED", "locked");
                case "DEFEAT":
                    return Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_NODE_LOST", "lost");
                default:
                    return state?.ToString()?.ToLowerInvariant() ?? "";
            }
        }

        internal static string DescribeEntityDef(string cardId)
        {
            return AccessibleSpeechUtils.CombineLines(GetLinesForEntityDef(cardId));
        }

        // The same, a line each (the name first), for the lists you move through with left and right
        internal static List<string> GetLinesForEntityDef(string cardId)
        {
            if (string.IsNullOrEmpty(cardId))
            {
                return new List<string>();
            }
            var def = DefLoader.Get().GetEntityDef(cardId);
            if (def == null)
            {
                return new List<string>();
            }
            if (def.IsLettuceAbility() || def.IsLettuceEquipment())
            {
                return GetLinesForAbilityDef(def);
            }
            return AccessibleCardUtils.GetLinesForNormalEntityDef(def, TAG_PREMIUM.NORMAL);
        }

        // Rewrite fix (player, 1 December 2026: "the abilities have mana tags"): treasures and abilities outside a
        // battle went through the normal card reader ("Holy Ritual 0. 2 mana. ... Holy. UNKNOWN"). Read like an
        // ability in a battle instead (AccessibleTraditionalCard): the name without its tier number, the speed (an
        // ability's cost is its speed), the text, the cooldown and the school.
        private static List<string> GetLinesForAbilityDef(EntityDef def)
        {
            var lines = new List<string>();
            lines.Add(System.Text.RegularExpressions.Regex.Replace(def.GetName() ?? "", @"\s+\d+$", ""));
            var text = def.GetCardTextInHand();
            bool passive = def.GetCost() == 0 && text != null && text.TrimStart().StartsWith("Passive", StringComparison.OrdinalIgnoreCase);
            if (def.IsLettuceAbility() && !passive)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_SPEED", "Speed {0}", def.GetCost()));
            }
            AccessibleCardUtils.AddLineIfExists(text, lines);
            int cooldown = def.GetTag(GAME_TAG.LETTUCE_COOLDOWN_CONFIG);
            if (cooldown > 0)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_COOLDOWN", "Cooldown {0} |4(turn,turns)", cooldown));
            }
            AccessibleCardUtils.AddLineIfExists(def.GetRaceText(), lines);
            return lines;
        }

        internal static string DescribeCardDataModel(CardDataModel card)
        {
            return AccessibleSpeechUtils.CombineLines(GetLinesForCardDataModel(card));
        }

        internal static List<string> GetLinesForCardDataModel(CardDataModel card)
        {
            if (card == null)
            {
                return new List<string>();
            }

            try
            {
                var fromDef = GetLinesForEntityDef(card.CardId);
                if (!string.IsNullOrEmpty(AccessibleSpeechUtils.CombineLines(fromDef)))
                {
                    return fromDef;
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }

            var lines = new List<string>();
            if (!string.IsNullOrEmpty(card.Name)) lines.Add(card.Name);
            if (!string.IsNullOrEmpty(card.CardText)) lines.Add(card.CardText);
            return lines;
        }

        internal static string DescribeMercenaryDataModel(LettuceMercenaryDataModel merc, bool includeStats)
        {
            return AccessibleSpeechUtils.CombineLines(GetLinesForMercenaryDataModel(merc, includeStats));
        }

        internal static List<string> GetLinesForMercenaryDataModel(LettuceMercenaryDataModel merc, bool includeStats)
        {
            var lines = new List<string>();
            if (merc == null)
            {
                return lines;
            }

            string name = merc.MercenaryName;
            if (string.IsNullOrEmpty(name))
            {
                name = merc.Card?.Name ?? "";
            }
            lines.Add(name);

            if (merc.MercenaryLevel > 0)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_LEVEL_NUMBER", "Level {0}", merc.MercenaryLevel));
            }

            try
            {
                if (!string.IsNullOrEmpty(merc.Card?.CardId))
                {
                    var def = DefLoader.Get().GetEntityDef(merc.Card.CardId);
                    if (def != null)
                    {
                        string role = GetRoleName(def.GetTag<TAG_ROLE>(GAME_TAG.LETTUCE_ROLE));
                        if (!string.IsNullOrEmpty(role)) lines.Add(role);
                    }
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }

            if (includeStats && merc.Card != null && (merc.Card.Attack > 0 || merc.Card.Health > 0))
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_ATTACK_HEALTH", "{0} attack, {1} health", merc.Card.Attack, merc.Card.Health));
            }

            if (merc.DeadInMapRun)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_MERCENARIES_DEFEATED", "defeated"));
            }

            return lines;
        }
    }
}
