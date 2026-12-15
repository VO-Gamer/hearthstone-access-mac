using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace HearthstoneAccess.Core
{
    // Roadmap Phase 3: popups read from the game's data, not from the text they draw. For one release each data
    // reader only runs beside the old one: its words are logged next to what the old reader said for the same popup at
    // the same moment, and a popup type switches to its data reader once the two match in players' logs (the
    // maintainer's rule, 14 December 2026: keep what players hear).
    public static class PopupCompare
    {
        // Spacing and rich-text tags don't count (the speech drops tags); nothing else is forgiven
        public static string Normal(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }
            return Regex.Replace(Regex.Replace(text, "<[^>]*>", ""), @"\s+", " ").Trim();
        }

        // What reaches the ear: empty utterances are skipped by the speech
        public static List<string> Spoken(IEnumerable<string> said)
        {
            var spoken = new List<string>();
            if (said == null)
            {
                return spoken;
            }
            foreach (var s in said)
            {
                var n = Normal(s);
                if (n.Length > 0)
                {
                    spoken.Add(n);
                }
            }
            return spoken;
        }

        // "same", or where the two part: differs at 3: heard "Cancel 2 of 2" / data "Back 2 of 2"
        public static string Describe(IEnumerable<string> heard, IEnumerable<string> data)
        {
            var a = Spoken(heard);
            var b = Spoken(data);
            for (int i = 0; i < Math.Max(a.Count, b.Count); i++)
            {
                var x = i < a.Count ? a[i] : null;
                var y = i < b.Count ? b[i] : null;
                if (x != y)
                {
                    return $"differs at {i + 1}: heard {Quote(x)} / data {Quote(y)}";
                }
            }
            return "same";
        }

        private static string Quote(string s) => s == null ? "nothing" : "\"" + s + "\"";

        // Narration (roadmap Phase 7 step 3): each utterance split into sentences (both narrators join sentences with
        // ". "), without the final full stop; spacing and markup forgiven as above
        public static List<string> Sentences(IEnumerable<string> said)
        {
            // Cut after . ! or ? followed by a space (the game's own System library has no Regex.Split)
            var ret = new List<string>();
            foreach (var s in Spoken(said))
            {
                int start = 0;
                for (int i = 0; i < s.Length; i++)
                {
                    if ((s[i] == '.' || s[i] == '!' || s[i] == '?') && i + 1 < s.Length && char.IsWhiteSpace(s[i + 1]))
                    {
                        AddSentence(s.Substring(start, i + 1 - start), ret);
                        start = i + 1;
                    }
                }
                AddSentence(s.Substring(start), ret);
            }
            return ret;
        }

        private static void AddSentence(string part, List<string> ret)
        {
            var t = part.Trim().TrimEnd('.').Trim();
            if (t.Length > 0)
            {
                ret.Add(t);
            }
        }

        // Two narrators over the same stretch of a game, sentence by sentence, in any order and counting repeats. Null
        // when both said the same sentences; otherwise what only one said (at most 20 of each are quoted):
        // 9 of build 54's 11 sentences; build 54 only: "a" / "b"; new narrator only: "c"
        public static string Unmatched(IEnumerable<string> old, IEnumerable<string> next)
        {
            var a = Sentences(old);
            var onlyNew = Sentences(next);
            var onlyOld = new List<string>();
            foreach (var s in a)
            {
                if (!onlyNew.Remove(s))
                {
                    onlyOld.Add(s);
                }
            }
            if (onlyOld.Count == 0 && onlyNew.Count == 0)
            {
                return null;
            }
            var text = $"{a.Count - onlyOld.Count} of build 54's {a.Count} sentences";
            if (onlyOld.Count > 0)
            {
                text += "; build 54 only: " + QuoteSome(onlyOld);
            }
            if (onlyNew.Count > 0)
            {
                text += "; new narrator only: " + QuoteSome(onlyNew);
            }
            return text;
        }

        private static string QuoteSome(List<string> texts)
        {
            var shown = string.Join(" / ", texts.GetRange(0, Math.Min(20, texts.Count)).ConvertAll(Quote).ToArray());
            return texts.Count > 20 ? $"{shown} and {texts.Count - 20} more" : shown;
        }

        // For a reader that says whatever a popup shows (the general dialog reader, Game/PopupContent): the texts on
        // screen and the texts in the data, in any order. Null when they're the same set; otherwise what each has that
        // the other hasn't: data has 2 of the screen's 5 texts; on screen only: "a" / "b"; in the data only: "c"
        public static string Overlap(IEnumerable<string> screen, IEnumerable<string> data)
        {
            var a = Distinct(screen);
            var b = Distinct(data);
            var onlyScreen = a.FindAll(x => !b.Contains(x));
            var onlyData = b.FindAll(x => !a.Contains(x));
            if (onlyScreen.Count == 0 && onlyData.Count == 0)
            {
                return null;
            }
            var text = $"data has {a.Count - onlyScreen.Count} of the screen's {a.Count} texts";
            if (onlyScreen.Count > 0)
            {
                text += "; on screen only: " + string.Join(" / ", onlyScreen.ConvertAll(Quote).ToArray());
            }
            if (onlyData.Count > 0)
            {
                text += "; in the data only: " + string.Join(" / ", onlyData.ConvertAll(Quote).ToArray());
            }
            return text;
        }

        private static List<string> Distinct(IEnumerable<string> texts)
        {
            var list = new List<string>();
            foreach (var text in Spoken(texts))
            {
                if (!list.Contains(text))
                {
                    list.Add(text);
                }
            }
            return list;
        }
    }

    // Roadmap Phase 3 step 1: the words in a popup's data, found by the names the game gives its fields and data model
    // properties. Only titles and texts are spoken (they're what the popup shows, in the game's own words); everything
    // else is only logged, since a data model can hold more than the screen shows. Values come in as name and value
    // pairs: a string, a nested model (a list of pairs) or a collection of either.
    public static class PhraseTable
    {
        public enum Role { Title, Text, Other }

        // Names without case, underscores or the m_ prefix: m_headerText, HeaderText and header_text are one name
        private static readonly Dictionary<string, Role> s_roles = new Dictionary<string, Role>
        {
            { "header", Role.Title }, { "headertext", Role.Title }, { "title", Role.Title }, { "titletext", Role.Title },
            { "heading", Role.Title }, { "name", Role.Title }, { "displayname", Role.Title },
            { "text", Role.Text }, { "body", Role.Text }, { "bodytext", Role.Text }, { "description", Role.Text },
            { "descriptiontext", Role.Text }, { "desc", Role.Text }, { "message", Role.Text }, { "messagetext", Role.Text },
            { "subtitle", Role.Text }, { "subtitletext", Role.Text }, { "subheader", Role.Text }, { "info", Role.Text },
            { "infotext", Role.Text }, { "detail", Role.Text }, { "details", Role.Text }, { "summary", Role.Text },
        };

        public static string Normal(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "";
            }
            if (name.StartsWith("m_", StringComparison.Ordinal))
            {
                name = name.Substring(2);
            }
            return name.Replace("_", "").ToLowerInvariant();
        }

        public static Role RoleOf(string name) => s_roles.TryGetValue(Normal(name), out var role) ? role : Role.Other;

        public sealed class Found
        {
            public readonly List<string> Words = new List<string>();     // titles first, then texts, in the data's order
            public readonly List<string> Unspoken = new List<string>();  // name=value of everything else, for the log
        }

        private static readonly Regex s_key = new Regex(@"^[A-Z][A-Z0-9]*(_[A-Z0-9]+)+$");

        public static Found Words(IEnumerable<KeyValuePair<string, object>> values)
        {
            var found = new Found();
            var titles = new List<string>();
            var texts = new List<string>();
            Walk(values, "", titles, texts, found.Unspoken, 0);
            foreach (var word in titles)
            {
                Add(found.Words, word);
            }
            foreach (var word in texts)
            {
                Add(found.Words, word);
            }
            return found;
        }

        private static void Add(List<string> words, string word)
        {
            if (!words.Contains(word))
            {
                words.Add(word);
            }
        }

        private static void Walk(IEnumerable<KeyValuePair<string, object>> values, string path, List<string> titles, List<string> texts, List<string> unspoken, int depth)
        {
            if (values == null || depth > 3)
            {
                return;
            }
            foreach (var pair in values)
            {
                var name = path + pair.Key;
                switch (pair.Value)
                {
                    case null:
                        break;
                    case string s:
                        var text = PopupCompare.Normal(s);
                        if (text.Length == 0)
                        {
                            break;
                        }
                        var role = RoleOf(pair.Key);
                        if (role == Role.Other || s_key.IsMatch(text))
                        {
                            unspoken.Add(name + "=" + Short(text));
                        }
                        else
                        {
                            (role == Role.Title ? titles : texts).Add(text);
                        }
                        break;
                    case IEnumerable<KeyValuePair<string, object>> nested:
                        Walk(nested, name + ".", titles, texts, unspoken, depth + 1);
                        break;
                    case System.Collections.IEnumerable items:
                        int i = 0;
                        foreach (var item in items)
                        {
                            if (item is IEnumerable<KeyValuePair<string, object>> model)
                            {
                                Walk(model, name + "[" + i + "].", titles, texts, unspoken, depth + 1);
                            }
                            else if (item != null)
                            {
                                unspoken.Add(name + "[" + i + "]=" + Short(Convert.ToString(item, System.Globalization.CultureInfo.InvariantCulture)));
                            }
                            i++;
                        }
                        break;
                    default:
                        unspoken.Add(name + "=" + Short(Convert.ToString(pair.Value, System.Globalization.CultureInfo.InvariantCulture)));
                        break;
                }
            }
        }

        private static string Short(string s) => s == null ? "" : s.Length > 60 ? s.Substring(0, 60) + "..." : s;
    }

    // Build 54's alert popup reader (Classic/Dialogs AccessibleAlertPopup), with its words taken from the popup's data
    // (AlertPopup.PopupInfo) instead of its drawn text. When the popup shows: its title ("Alert"); then, once it knows
    // its buttons, the header, the message (the menu's name) and the first button with its position. A button update
    // that changes which buttons show says header, message and first button again; one that doesn't says nothing.
    public sealed class AlertReader
    {
        public sealed class Data
        {
            public string Header;  // the game puts its default header in when the caller gave none
            public string Text;
            public string Display; // which buttons: OK, CONFIRM, CANCEL, CONFIRM_CANCEL
            public List<string> Buttons = new List<string>(); // labels, in menu order; none while the game hasn't said
        }

        private string m_last; // build 54's m_lastPopupType (null: none yet)

        public List<string> Shown(string title, Data data, Func<string, int, int, string> option)
        {
            m_last = null;
            var said = new List<string> { title };
            said.AddRange(ButtonsChanged(data, option));
            return said;
        }

        public List<string> ButtonsChanged(Data data, Func<string, int, int, string> option)
        {
            var said = new List<string>();
            if (data == null)
            {
                return said;
            }
            if (data.Buttons.Count == 0)
            {
                m_last = null;
                return said;
            }
            if (m_last != data.Display)
            {
                if (!string.IsNullOrEmpty(data.Header))
                {
                    said.Add(data.Header);
                }
                if (!string.IsNullOrEmpty(data.Text))
                {
                    said.Add(data.Text);
                }
                said.Add(option(data.Buttons[0], 1, data.Buttons.Count));
            }
            m_last = data.Display;
            return said;
        }
    }
}
