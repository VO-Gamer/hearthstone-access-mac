using System;
using System.Collections.Generic;
using System.IO;
using HearthstoneAccess.Core;

namespace HearthstoneAccess.Platform
{
    // Loads the message catalog (Hearthstone Access's ACCESSIBILITY.txt) and hooks up the player's own wording.
    // Looked for, in order: the game's Strings/<locale> folder (where the old mod installs it), then the copy the
    // rewrite ships in Accessibility/HearthstoneAccess/Strings/<locale>, then enUS. Without any file the English
    // fallbacks in the code are used.
    internal static class Strings
    {
        internal static string Source = "built-in English";

        internal static void Load()
        {
            Text.Override = Phrases.Lookup;
            Text.Formatter = GameFormat;
            try
            {
                string locale = Locale();
                foreach (var path in Candidates(locale))
                {
                    if (File.Exists(path))
                    {
                        Text.SetCatalog(Text.ParseCatalog(File.ReadAllLines(path)));
                        Source = path;
                        break;
                    }
                }
                ModLog.Info($"Messages: {Text.CatalogCount} from {Source}");
            }
            catch (Exception e)
            {
                ModLog.Error("Couldn't load messages: " + e.Message);
            }
        }

        private static IEnumerable<string> Candidates(string locale)
        {
            var locales = locale == "enUS" ? new[] { "enUS" } : new[] { locale, "enUS" };
            foreach (var l in locales)
            {
                yield return Path.Combine(Paths.GameRoot, "Strings", l, "ACCESSIBILITY.txt");
                yield return Path.Combine(Paths.ModFolder, "Strings", l, "ACCESSIBILITY.txt");
            }
        }

        private static string Locale()
        {
            try
            {
                return Localization.GetLocale().ToString();
            }
            catch (Exception)
            {
                return "enUS";
            }
        }

        // The game's own formatter knows every locale's plural and grammar rules
        private static string GameFormat(string template, object[] args)
        {
            return GameStrings.FormatLocalizedString(template, args);
        }
    }
}
