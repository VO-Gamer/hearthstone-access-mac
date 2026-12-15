using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;

namespace Accessibility
{
    public class AccessibleSpeechOptimizer
    {
        // TODO: Think about this whole thing re: localization

        public static void OptimizeText(QueuedText text, List<QueuedText> prevTexts)
        {
            try
            {
                if (text == null)
                {
                    return;
                }

                if (OptimizeAttackAndDiedText(text, prevTexts))
                {
                    return;
                }

                if (OptimizeAttackAndTookDamageText(text, prevTexts))
                {
                    return;
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        #region Attack and Died

        private static bool OptimizeAttackAndDiedText(QueuedText queuedText, List<QueuedText> prevTexts)
        {
            if (prevTexts.Count == 0)
            {
                return false;
            }

            var text = queuedText.GetText();
            var prevText = prevTexts[prevTexts.Count - 1].GetText();

            if (!SomeoneDied(text))
            {
                return false;
            }

            var xAttackedYMatch = Regex.Match(prevText, @"(.*) attacked (.*).");

            if (!xAttackedYMatch.Success)
            {
                return false;
            }

            var attacker = xAttackedYMatch.Groups[1].Value;
            var defender = xAttackedYMatch.Groups[2].Value;

            attacker = CleanUpOrderIfNeeded(attacker);
            defender = CleanUpOrderIfNeeded(defender);

            if (EqualsIgnoreCase(text, $"{attacker} and {defender} died.") ||
                EqualsIgnoreCase(text, $"{defender} and {attacker} died.") ||
                EqualsIgnoreCase(text, "All minions died."))
            {
                var entityTypes = "minions";

                if (IsHero(attacker) || IsHero(defender))
                {
                    entityTypes = "characters";
                }

                queuedText.UpdateText($"Both {entityTypes} died.");

                return true;
            }
            else if (EqualsIgnoreCase(text, $"{attacker} died."))
            {
                var simplifiedText = SimplifyEntityDiedText(attacker);
                queuedText.UpdateText(simplifiedText);

                return true;
            }
            else if (EqualsIgnoreCase(text, $"{defender} died."))
            {
                var simplifiedText = SimplifyEntityDiedText(defender);
                queuedText.UpdateText(simplifiedText);

                return true;
            }

            return false;
        }
        private static bool OptimizeAttackAndTookDamageText(QueuedText queuedText, List<QueuedText> prevTexts)
        {
            if (prevTexts.Count == 0)
            {
                return false;
            }

            var text = queuedText.GetText();
            var prevText = prevTexts[prevTexts.Count - 1].GetText();

            if (!SomeoneTookDamage(text))
            {
                return false;
            }

            var xAttackedYMatch = Regex.Match(prevText, @"(.*) attacked (.*).");

            if (!xAttackedYMatch.Success)
            {
                return false;
            }

            var attacker = xAttackedYMatch.Groups[1].Value;
            var defender = xAttackedYMatch.Groups[2].Value;

            var aAndBTookNDamageMatch = Regex.Match(text, $@"{attacker} and {defender} took (.*) damage.");
            string dmgTaken;

            if (aAndBTookNDamageMatch.Success)
            {
                dmgTaken = aAndBTookNDamageMatch.Groups[1].Value;
            }
            else
            {
                var bAndATookNDamageMatch = Regex.Match(text, $@"{defender} and {attacker} took (.*) damage.");

                if (!bAndATookNDamageMatch.Success)
                {
                    return false;
                }
                else
                {
                    dmgTaken = bAndATookNDamageMatch.Groups[1].Value;
                }
            }

            var entityTypes = "minions";

            if (IsHero(attacker) || IsHero(defender))
            {
                entityTypes = "characters";
            }
            queuedText.UpdateText($"Both {entityTypes} took {dmgTaken} damage.");

            return true;
        }

        private static string CleanUpOrderIfNeeded(string fullEntityName)
        {
            var parts = fullEntityName.Split(' ');

            if (parts.Length == 0)
            {
                return fullEntityName;
            }

            if (EqualsIgnoreCase(parts[0], "your"))
            {
                if (parts.Length >= 2 && EqualsIgnoreCase(parts[1], "opponent's"))
                {

                    if (parts.Length >= 3 && LocalizationUtils.IsOrdinalNumber(parts[2]))
                    {
                        return CreateNameWithoutOrder(parts, 2);
                    }
                }
                else if (parts.Length >= 2 && LocalizationUtils.IsOrdinalNumber(parts[1]))
                {
                    return CreateNameWithoutOrder(parts, 1);
                }
            }

            return fullEntityName;
        }

        private static string CreateNameWithoutOrder(string[] parts, int orderIndex)
        {
            var sb = new StringBuilder();

            for (int i = 0; i < parts.Length; i++)
            {
                if (i != orderIndex)
                {
                    if (i > 0)
                    {
                        sb.Append(' ');
                    }

                    sb.Append(parts[i]);
                }
            }

            return sb.ToString();
        }

        private static string SimplifyEntityDiedText(string entity)
        {
            if (IsHero(entity))
            {
                return $"{entity} died.";
            }
            else if (IsOpponentEntity(entity))
            {
                return "Your opponent's minion died.";
            }
            else if (IsPlayerEntity(entity))
            {
                return "Your minion died.";
            }

            AccLog.PrintWarning($"Failed to simplify entity died text: {entity}");
            return entity;
        }

        private static bool SomeoneDied(string text)
        {
            return Regex.Match(text, @"(.*) died.").Success;
        }

        private static bool SomeoneTookDamage(string text)
        {
            return Regex.Match(text, @"(.*) took .* damage.").Success;
        }

        #endregion

        private static bool IsOpponentEntity(string entity)
        {
            return StartsWithIgnoreCase(entity, "Your opponent's ");
        }

        private static bool IsPlayerEntity(string entity)
        {
            return StartsWithIgnoreCase(entity, "Your ");
        }

        private static bool StartsWithIgnoreCase(string s1, string s2)
        {
            return s1.ToLowerInvariant().StartsWith(s2.ToLowerInvariant());
        }

        private static bool IsHero(string entity)
        {
            return EqualsIgnoreCase(entity, "Your hero") || EqualsIgnoreCase(entity, "Your opponent's hero");
        }

        private static bool EqualsIgnoreCase(string a, string b)
        {
            return a.Equals(b, StringComparison.InvariantCultureIgnoreCase);
        }
    }
}