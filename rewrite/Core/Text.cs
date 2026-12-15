using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace HearthstoneAccess.Core
{
    // Every message the mod speaks goes through here, keyed by the same tags as Hearthstone Access's
    // ACCESSIBILITY.txt, so the player's familiar wording, translations and their own changed messages
    // (macos-phrases.txt) all keep working. The fallback text is the English wording, used when no catalog has the key.
    public static class Text
    {
        // Tag -> template. Filled by the platform from ACCESSIBILITY.txt; the player's phrases override it.
        private static readonly Dictionary<string, string> s_catalog = new Dictionary<string, string>();

        // The player's own wording for a tag, or null. Checked before the catalog.
        public static Func<string, string> Override;

        // Replaces the built-in formatter with the game's own (language rules such as |4 plurals in every locale).
        public static Func<string, object[], string> Formatter;

        public static void SetCatalog(IDictionary<string, string> entries)
        {
            s_catalog.Clear();
            foreach (var pair in entries)
            {
                s_catalog[pair.Key] = pair.Value;
            }
        }

        public static int CatalogCount => s_catalog.Count;

        public static bool Has(string tag) => s_catalog.ContainsKey(tag);

        // The catalog's template for a tag (no player overrides, no formatting), or null
        public static string Raw(string tag) => s_catalog.TryGetValue(tag, out var t) ? t : null;

        public static string Get(string tag, string fallback, params object[] args)
        {
            string custom = null;
            try
            {
                custom = Override?.Invoke(tag);
            }
            catch (Exception)
            {
                custom = null;
            }
            if (custom != null)
            {
                try
                {
                    return Format(custom, args);
                }
                catch (Exception)
                {
                    // The player's wording doesn't format: fall through to the original
                }
            }
            if (!s_catalog.TryGetValue(tag, out var template))
            {
                template = fallback;
            }
            try
            {
                return Format(template, args);
            }
            catch (Exception)
            {
                return Format(fallback, args);
            }
        }

        public static string Format(string template, object[] args)
        {
            if (template == null)
            {
                return "";
            }
            if (Formatter != null)
            {
                try
                {
                    return Formatter(template, args ?? new object[0]);
                }
                catch (Exception)
                {
                    // Fall back to the built-in formatter
                }
            }
            string text = args == null || args.Length == 0 ? template : string.Format(CultureInfo.InvariantCulture, template, args);
            return ApplyPlurals(text);
        }

        // Hearthstone's "|4(singular,plural)" rule: picks by the last number before it.
        private static readonly Regex s_plural = new Regex(@"\|4\(([^,)]*),([^)]*)\)");

        public static string ApplyPlurals(string text)
        {
            if (text.IndexOf("|4(", StringComparison.Ordinal) < 0)
            {
                return text;
            }
            var sb = new StringBuilder();
            int last = 0;
            foreach (Match m in s_plural.Matches(text))
            {
                sb.Append(text, last, m.Index - last);
                long number = LastNumberBefore(text, m.Index);
                sb.Append(number == 1 ? m.Groups[1].Value : m.Groups[2].Value);
                last = m.Index + m.Length;
            }
            sb.Append(text, last, text.Length - last);
            return sb.ToString();
        }

        private static long LastNumberBefore(string text, int index)
        {
            int end = index - 1;
            while (end >= 0 && !char.IsDigit(text[end]))
            {
                end--;
            }
            if (end < 0)
            {
                return 0;
            }
            int start = end;
            while (start > 0 && char.IsDigit(text[start - 1]))
            {
                start--;
            }
            long.TryParse(text.Substring(start, end - start + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n);
            return n;
        }

        // Parses ACCESSIBILITY.txt: TAG<tab>TEXT<tab>COMMENT, first line is a header.
        public static Dictionary<string, string> ParseCatalog(IEnumerable<string> lines)
        {
            var result = new Dictionary<string, string>();
            bool first = true;
            foreach (var raw in lines)
            {
                if (first)
                {
                    first = false;
                    if (raw.StartsWith("TAG", StringComparison.Ordinal))
                    {
                        continue;
                    }
                }
                var line = raw.TrimEnd('\r');
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }
                var parts = line.Split('\t');
                if (parts.Length < 2 || parts[0].Length == 0)
                {
                    continue;
                }
                result[parts[0]] = parts[1];
            }
            return result;
        }

        // "a, b and c" for spoken lists
        public static string JoinAnd(IList<string> items)
        {
            if (items == null || items.Count == 0)
            {
                return "";
            }
            if (items.Count == 1)
            {
                return items[0];
            }
            var and = Get("ACCESSIBILITY_LIST_AND", "and");
            return string.Join(", ", Slice(items, 0, items.Count - 1)) + " " + and + " " + items[items.Count - 1];
        }

        private static string[] Slice(IList<string> items, int start, int count)
        {
            var result = new string[count];
            for (int i = 0; i < count; i++)
            {
                result[i] = items[start + i];
            }
            return result;
        }
    }
}
