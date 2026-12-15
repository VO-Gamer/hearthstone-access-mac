using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// "Change what the mod says" on Windows: the Mac app's message editor (app/src/main/phrases.js), ported to the
// Windows app with the same menus, wording and files. Changed messages go in <Hearthstone>\Accessibility\
// macos-phrases.txt ("KEY<tab>TEXT" in the mod's own format; the name is the Mac port's, kept so phrase files work on
// both), which the mod re-reads within a second, even while the game is running, and which updates never touch.
// In the dialogs, the parts the game fills in are shown as [minion name] and so on, and words that change between one
// and more than one as [card or cards]. Word swaps are "SWAP<tab>FROM<tab>TO" lines; phrase sets are saved in
// <Hearthstone>\Accessibility\phrase-sets ("Original wording" and "Short" are built in).
namespace HearthstoneAccessApp
{
    internal sealed class PhraseEditor
    {
        private sealed class Entry
        {
            public int N;
            public string K, S, T, O;
            public Dictionary<string, string> P = new Dictionary<string, string>();
            public bool Installed;
            public bool R; // the rewrite's own message: its wording is in the mod, not in ACCESSIBILITY.txt
        }

        private sealed class PhraseSet
        {
            public string Name;
            public bool BuiltIn;
            public string Path;
            public string Text;
        }

        private sealed class Parsed
        {
            public string Name;
            public Dictionary<string, string> Custom = new Dictionary<string, string>();
            public List<string[]> Swaps = new List<string[]>();
        }

        private const string Original = "Original wording";

        private readonly string m_strings, m_phrases, m_setsDir, m_shortSet, m_catalogPath;
        private List<Entry> m_catalog = new List<Entry>();
        private readonly Dictionary<string, Entry> m_byKey = new Dictionary<string, Entry>();
        private Dictionary<string, string> m_custom = new Dictionary<string, string>();
        private List<string[]> m_swaps = new List<string[]>();
        private string m_setName;

        internal PhraseEditor(string hearthstone, string kitDir)
        {
            m_strings = Path.Combine(hearthstone, "Strings", "enUS", "ACCESSIBILITY.txt");
            m_phrases = Path.Combine(hearthstone, "Accessibility", "macos-phrases.txt");
            m_setsDir = Path.Combine(hearthstone, "Accessibility", "phrase-sets");
            m_shortSet = Path.Combine(kitDir, "short-phrases.txt");
            m_catalogPath = Path.Combine(kitDir, "phrases-catalog.json");
        }

        private static string ReadFile(string path)
        {
            try
            {
                return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8).TrimStart('﻿') : null;
            }
            catch
            {
                return null;
            }
        }

        private static bool WriteFile(string path, string text)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var tmp = path + ".hsa-new";
                File.WriteAllText(tmp, text, new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
                return true;
            }
            catch
            {
                return false;
            }
        }

        // ---- loading

        private void Load()
        {
            var json = ReadFile(m_catalogPath);
            if (json != null)
            {
                var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                foreach (var item in serializer.Deserialize<List<Dictionary<string, object>>>(json))
                {
                    var e = new Entry
                    {
                        N = Convert.ToInt32(item["n"]),
                        K = (string)item["k"],
                        S = (string)item["s"],
                        T = (string)item["t"],
                        O = (string)item["o"],
                        R = item.ContainsKey("r"),
                    };
                    if (item.TryGetValue("p", out var p) && p is Dictionary<string, object> parts)
                    {
                        foreach (var part in parts) e.P[part.Key] = Convert.ToString(part.Value);
                    }
                    m_catalog.Add(e);
                    m_byKey[e.K] = e;
                }
            }
            // The installed wording is the original: it can be newer than the catalog after a Hearthstone Access update
            var strings = ReadFile(m_strings);
            if (strings != null)
            {
                int next = m_catalog.Count;
                foreach (var raw in strings.Split('\n'))
                {
                    var line = raw.TrimEnd('\r');
                    if (line.Length == 0 || line.StartsWith("TAG\t")) continue;
                    var f = line.Split('\t');
                    if (f.Length < 2) continue;
                    if (m_byKey.TryGetValue(f[0], out var e))
                    {
                        e.O = f[1];
                        e.Installed = true;
                    }
                    else
                    {
                        e = new Entry
                        {
                            N = ++next,
                            K = f[0],
                            S = "Other",
                            T = Regex.Replace(f[0], "^ACCESSIBILITY_", "").Replace('_', ' ').ToLowerInvariant(),
                            O = f[1],
                            Installed = true,
                        };
                        m_catalog.Add(e);
                        m_byKey[e.K] = e;
                    }
                }
                m_catalog = m_catalog.Where(e => e.Installed || e.R).ToList();
            }
            // Parts the catalog doesn't name get plain numbers
            foreach (var e in m_catalog)
            {
                foreach (Match m in Regex.Matches(e.O, @"\{(\d+)\}"))
                {
                    var n = m.Groups[1].Value;
                    if (!e.P.ContainsKey(n)) e.P[n] = "part " + (int.Parse(n) + 1);
                }
            }
        }

        // Phrase set text <-> name, changes and swaps
        private static Parsed ParseSet(string text)
        {
            var result = new Parsed();
            foreach (var raw in (text ?? "").Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                var m = Regex.Match(line, @"^#\s*Set:\s*(.+)$");
                if (m.Success) { result.Name = m.Groups[1].Value.Trim(); continue; }
                if (line.Length == 0 || line[0] == '#') continue;
                var f = line.Split('\t');
                if (f[0] == "SWAP")
                {
                    if (f.Length >= 2 && f[1].Trim() != "") result.Swaps.Add(new[] { f[1].Trim(), (f.Length > 2 ? f[2] : "").Trim() });
                }
                else if (f.Length >= 2 && f[0].Trim() != "")
                {
                    result.Custom[f[0].Trim()] = string.Join(" ", f.Skip(1));
                }
            }
            return result;
        }

        private string Serialize(string name, Dictionary<string, string> custom, List<string[]> swaps)
        {
            var keys = custom.Keys.OrderBy(k => m_byKey.TryGetValue(k, out var e) ? e.N : 1000000000).ToList();
            var lines = new List<string>();
            if (name != null) lines.Add("# Set: " + name);
            lines.Add("# Wording for Hearthstone Access messages, made with the Hearthstone Access app (\"Change what the mod says\").");
            lines.Add("# Each line: a message name, a tab, then the wording. SWAP lines replace words in everything the mod says.");
            foreach (var k in keys) lines.Add(k + "\t" + custom[k]);
            foreach (var s in swaps) lines.Add("SWAP\t" + s[0] + "\t" + s[1]);
            return string.Join("\n", lines) + "\n";
        }

        // The same wording, whatever the name or order
        private static string Fingerprint(Dictionary<string, string> custom, List<string[]> swaps)
        {
            var a = string.Join("\u0001", custom.Keys.OrderBy(k => k, StringComparer.Ordinal).Select(k => k + "\u0002" + custom[k]));
            var b = string.Join("\u0001", swaps.Select(s => s[0] + "\u0002" + s[1]).OrderBy(s => s, StringComparer.Ordinal));
            return a + "\u0003" + b;
        }

        private bool IsEmpty() => m_custom.Count == 0 && m_swaps.Count == 0;

        private bool Save()
        {
            if (IsEmpty() && (m_setName == null || m_setName == Original))
            {
                try
                {
                    if (File.Exists(m_phrases)) File.Delete(m_phrases);
                    return true;
                }
                catch
                {
                    return false;
                }
            }
            return WriteFile(m_phrases, Serialize(m_setName, m_custom, m_swaps));
        }

        // ---- phrase sets

        private List<PhraseSet> BuiltInSets() => new List<PhraseSet>
        {
            new PhraseSet { Name = Original, BuiltIn = true, Text = "" },
            new PhraseSet { Name = "Short", BuiltIn = true, Text = ReadFile(m_shortSet) ?? "" },
        };

        private static string SafeName(string name)
        {
            var s = Regex.Replace(name ?? "", @"[\\/:*?""<>|]", "-");
            s = Regex.Replace(s, @"^\.+", "").Trim();
            return s.Length > 80 ? s.Substring(0, 80) : s;
        }

        private List<PhraseSet> SavedSets()
        {
            var list = new List<PhraseSet>();
            if (!Directory.Exists(m_setsDir)) return list;
            foreach (var path in Directory.GetFiles(m_setsDir, "*.txt").OrderBy(p => Path.GetFileName(p), StringComparer.Ordinal))
            {
                list.Add(new PhraseSet { Name = Path.GetFileNameWithoutExtension(path), Path = path, Text = ReadFile(path) ?? "" });
            }
            return list;
        }

        private List<PhraseSet> AllSets()
        {
            var builtIn = BuiltInSets();
            var names = builtIn.Select(s => s.Name.ToLowerInvariant()).ToList();
            return builtIn.Concat(SavedSets().Where(s => !names.Contains(s.Name.ToLowerInvariant()))).ToList();
        }

        private PhraseSet MatchingSet()
        {
            var mine = Fingerprint(m_custom, m_swaps);
            return AllSets().FirstOrDefault(s => { var p = ParseSet(s.Text); return Fingerprint(p.Custom, p.Swaps) == mine; });
        }

        // What the current wording is called, for the menus
        private string CurrentSetLabel()
        {
            var match = MatchingSet();
            if (match != null)
            {
                // Prefer the set it came from when several match (Original and an empty saved set, say)
                if (m_setName != null && AllSets().Any(s => { var p = ParseSet(s.Text); return s.Name == m_setName && Fingerprint(p.Custom, p.Swaps) == Fingerprint(m_custom, m_swaps); }))
                {
                    return m_setName;
                }
                return match.Name;
            }
            if (m_setName != null) return m_setName + ", with your changes";
            return IsEmpty() ? Original : "your own wording";
        }

        private string UseSet(PhraseSet set)
        {
            if (MatchingSet() == null)
            {
                var answer = Ui.Ask($"Your current wording ({CurrentSetLabel()}) isn't saved as a phrase set. Save it before switching to {set.Name}?", "Save First", "Don't Save", "Cancel");
                if (answer == null || answer == "Cancel") return "";
                if (answer == "Save First" && SaveAsSet() == null) return "";
            }
            var p = ParseSet(set.Text);
            m_custom = p.Custom;
            m_swaps = p.Swaps;
            m_setName = set.Name;
            return Save() ? $"Now using {set.Name}." : "Couldn't switch.";
        }

        // Asks for a name and saves the current wording as a phrase set. Returns the name, or null.
        private string SaveAsSet(string suggested = null)
        {
            var defaultName = suggested ?? (m_setName != null && m_setName != Original && m_setName != "Short" ? m_setName : "My wording");
            while (true)
            {
                var result = Ui.AskText("Name for this phrase set:", defaultName, "Save", "Cancel");
                if (result == null) return null;
                var name = SafeName(result.Item2);
                if (name == "") continue;
                defaultName = name;
                if (string.Equals(name, Original, StringComparison.OrdinalIgnoreCase) || string.Equals(name, "short", StringComparison.OrdinalIgnoreCase))
                {
                    Ui.Message($"\"{name}\" is the name of a built-in set. Choose another name.");
                    continue;
                }
                var path = Path.Combine(m_setsDir, name + ".txt");
                if (File.Exists(path) && Ui.Ask($"There's already a phrase set called {name}. Replace it?", "Replace", "Cancel") != "Replace")
                {
                    continue;
                }
                m_setName = name;
                if (!WriteFile(path, Serialize(name, m_custom, m_swaps)) || !Save())
                {
                    Ui.Message("The phrase set couldn't be saved.");
                    return null;
                }
                return name;
            }
        }

        private string ExportSet()
        {
            var name = CurrentSetLabel();
            using (var dialog = new SaveFileDialog
            {
                Title = $"Export the current wording ({name}) to a file",
                FileName = SafeName(name) + ".txt",
                Filter = "Text files (*.txt)|*.txt",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            })
            {
                if (dialog.ShowDialog() != DialogResult.OK) return "";
                var path = dialog.FileName;
                if (!path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) path += ".txt";
                return WriteFile(path, Serialize(m_setName ?? SafeName(name), m_custom, m_swaps)) ? $"Exported to {path}." : "Couldn't export.";
            }
        }

        private string ImportSet()
        {
            string path;
            using (var dialog = new OpenFileDialog { Title = "Choose a phrase set file to import", Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*" })
            {
                if (dialog.ShowDialog() != DialogResult.OK) return "";
                path = dialog.FileName;
            }
            var text = ReadFile(path);
            var p = ParseSet(text);
            if (text == null || (p.Custom.Count == 0 && p.Swaps.Count == 0))
            {
                Ui.Message("That file doesn't contain any phrase set wording.");
                return "";
            }
            int unknown = p.Custom.Keys.Count(k => !m_byKey.ContainsKey(k));
            var suggested = p.Name ?? Path.GetFileNameWithoutExtension(path);
            var oldCustom = m_custom; var oldSwaps = m_swaps; var oldName = m_setName;
            m_custom = p.Custom; m_swaps = p.Swaps; m_setName = null;
            var name = SaveAsSet(SafeName(suggested));
            if (name == null)
            {
                m_custom = oldCustom; m_swaps = oldSwaps; m_setName = oldName;
                Save();
                return "";
            }
            var note = unknown > 0 ? $" {unknown} of its messages don't exist in this version of Hearthstone Access and are ignored." : "";
            return $"Imported {name} and switched to it.{note}";
        }

        private string DeleteSet()
        {
            var sets = SavedSets();
            if (sets.Count == 0) return "There are no saved phrase sets to delete.";
            var picked = Ui.Choose(sets.Select(s => s.Name).ToArray(), "Delete which phrase set? Built-in sets can't be deleted.", "Delete", "Back");
            if (picked == null) return "";
            if (Ui.Ask($"Delete the phrase set {picked}? Your current wording stays as it is.", "Delete", "Cancel") != "Delete") return "";
            var set = sets.First(s => s.Name == picked);
            try
            {
                File.Delete(set.Path);
            }
            catch
            {
                return $"Couldn't delete {picked}.";
            }
            return $"Deleted {picked}.";
        }

        private string SetsMenu()
        {
            var status = "";
            while (true)
            {
                var sets = AllSets();
                var items = sets.Select(s => "Use " + s.Name + (s.BuiltIn ? " (built in)" : "")).ToList();
                items.Add("Save the current wording as a phrase set");
                items.Add("Export the current wording to a file");
                items.Add("Import a phrase set from a file");
                if (SavedSets().Count > 0) items.Add("Delete a saved phrase set");
                var picked = Ui.Choose(items.ToArray(), (status != "" ? status + " " : "") + "Phrase sets. Now using: " + CurrentSetLabel() + ".", "Choose", "Back");
                status = "";
                if (picked == null) return "";
                var index = items.IndexOf(picked);
                if (index < sets.Count)
                {
                    return UseSet(sets[index]);
                }
                else if (picked.StartsWith("Save the current"))
                {
                    var name = SaveAsSet();
                    if (name != null) status = $"Saved as {name}.";
                }
                else if (picked.StartsWith("Export"))
                {
                    status = ExportSet();
                }
                else if (picked.StartsWith("Import"))
                {
                    var result = ImportSet();
                    if (result != "") return result;
                }
                else if (picked.StartsWith("Delete"))
                {
                    status = DeleteSet();
                }
            }
        }

        // ---- word swaps

        private void SwapsMenu()
        {
            var status = "";
            while (true)
            {
                var items = m_swaps.Select(s => s[0] + " becomes " + (s[1] != "" ? s[1] : "(nothing)")).ToList();
                items.Insert(0, "Add a word swap");
                var picked = Ui.Choose(items.ToArray(), (status != "" ? status + " " : "") +
                    "Word swaps replace words in everything the mod says, including names built from several messages, like \"enemy Hero\". Choose one to change or remove it.",
                    "Choose", "Back");
                status = "";
                if (picked == null) return;
                var index = items.IndexOf(picked) - 1;
                var current = index >= 0 ? m_swaps[index] : new[] { "", "" };
                var from = Ui.AskText("Replace these words (matching capital letters, whole words only):", current[0],
                    index >= 0 ? new[] { "Next", "Remove", "Cancel" } : new[] { "Next", "Cancel" });
                if (from == null) continue;
                if (from.Item1 == "Remove")
                {
                    m_swaps.RemoveAt(index);
                    status = Save() ? "Removed." : "Couldn't save.";
                    continue;
                }
                var fromText = from.Item2.Replace('\t', ' ').Trim();
                if (fromText == "") continue;
                var to = Ui.AskText($"Replace \"{fromText}\" with (leave empty to remove the words):", current[1], "Save", "Cancel");
                if (to == null) continue;
                var entry = new[] { fromText, to.Item2.Replace('\t', ' ').Trim() };
                var existing = m_swaps.FindIndex(s => s[0] == fromText);
                if (index >= 0) m_swaps[index] = entry;
                else if (existing >= 0) m_swaps[existing] = entry;
                else m_swaps.Add(entry);
                status = Save() ? "Saved." : "Couldn't save.";
            }
        }

        // ---- converting between the mod's format and the friendly one

        private static string ToFriendly(string text, Entry e)
        {
            text = Regex.Replace(text, @"\{(\d+)\}", m => "[" + (e.P.TryGetValue(m.Groups[1].Value, out var name) ? name : "part " + (int.Parse(m.Groups[1].Value) + 1)) + "]");
            return Regex.Replace(text, @"\|4\(([^,()]*),([^()]*)\)", m => "[" + m.Groups[1].Value + " or " + m.Groups[2].Value + "]");
        }

        // The mod's format, or null with the problem in error
        private static string FromFriendly(string friendly, Entry e, out string error)
        {
            error = null;
            if (Regex.IsMatch(friendly, "[{}]"))
            {
                error = "Curly braces can't be used in a message. Use the parts in square brackets instead.";
                return null;
            }
            var names = new Dictionary<string, string>();
            foreach (var p in e.P) names[p.Value.ToLowerInvariant()] = p.Key;
            string problem = null;
            var text = Regex.Replace(friendly, @"\[([^\]]*)\]", m =>
            {
                var inner = m.Groups[1].Value;
                var name = inner.Trim().ToLowerInvariant();
                if (names.TryGetValue(name, out var n)) return "{" + n + "}";
                // [card or cards]; the singular can be empty, as in [ or copies of 1]
                if (Regex.IsMatch(inner, @"^\s*or\s+")) return "|4(," + Regex.Replace(inner, @"^\s*or\s+", "").Trim() + ")";
                var pair = Regex.Match(inner.Trim(), "^(.*?) or (.*)$");
                if (pair.Success) return "|4(" + pair.Groups[1].Value + "," + pair.Groups[2].Value + ")";
                problem = problem ?? inner;
                return m.Value;
            });
            if (problem != null)
            {
                error = $"I don't recognise the part [{problem}]." + PartsSentence(e);
                return null;
            }
            if (Regex.IsMatch(text, @"[\[\]]"))
            {
                error = "There's a square bracket that isn't part of a pair." + PartsSentence(e);
                return null;
            }
            return Regex.Replace(text, @"[\t\n\r]+", " ");
        }

        private static string PartsSentence(Entry e)
        {
            var parts = e.P.OrderBy(p => int.Parse(p.Key)).Select(p => "[" + p.Value + "]").ToList();
            if (parts.Count == 0) return " This message has no parts filled in by the game.";
            return " The parts this message can use are: " + string.Join(", ", parts) + ".";
        }

        private string Current(Entry e) => m_custom.TryGetValue(e.K, out var text) ? text : e.O;

        // True when most of the description's words are already in the wording, so it would only repeat it
        private static bool RepeatsWording(string description, string wording)
        {
            var words = Regex.Split(description.ToLowerInvariant(), "[^a-z0-9]+").Where(w => w.Length > 0).ToList();
            if (words.Count == 0) return true;
            var have = " " + Regex.Replace(wording.ToLowerInvariant(), "[^a-z0-9]+", " ") + " ";
            int found = words.Count(w => have.Contains(" " + (w.Length > 4 ? w.Substring(0, w.Length - 1) : w)));
            return (double)found / words.Count >= 0.6;
        }

        // How a message is listed: what it says now first, then what it's for when that isn't obvious from the wording
        private string Label(Entry e)
        {
            var now = Current(e);
            var preview = now == "" ? "Silent" : ToFriendly(now, e);
            if (preview.Length > 100) preview = preview.Substring(0, 97) + "...";
            var text = preview;
            var description = Regex.Replace(e.T.ToLowerInvariant(), "^(gameplay|query|ui|screen) ", "");
            if (preview.Length < 40 && !RepeatsWording(description, ToFriendly(e.O, e) + " " + preview))
            {
                text += " (" + description + ")";
            }
            if (m_custom.ContainsKey(e.K)) text += ", changed";
            return text;
        }

        // Labels for a list, made unique (the list returns the label that was picked)
        private List<string> Labels(List<Entry> entries)
        {
            var seen = new Dictionary<string, int>();
            return entries.Select(e =>
            {
                var l = Label(e);
                if (seen.TryGetValue(l, out var count))
                {
                    seen[l] = count + 1;
                    l += " (" + (count + 1) + ")";
                }
                else
                {
                    seen[l] = 1;
                }
                return l;
            }).ToList();
        }

        // Edits one message. Returns a short status for the list it came from.
        private string Edit(Entry e)
        {
            var original = ToFriendly(e.O, e);
            var hints = new List<string>();
            if (e.P.Count > 0) hints.Add("Parts in square brackets are filled in by the game.");
            if (e.O.Contains("|4(")) hints.Add("[card or cards] picks the right word for the number before it.");
            hints.Add("An empty box makes the message silent.");
            var text = ToFriendly(Current(e), e);
            while (true)
            {
                var message = "Original: " + (original != "" ? original : "(nothing)") + "\n\n" + string.Join(" ", hints);
                var buttons = m_custom.ContainsKey(e.K) ? new[] { "Save", "Use Original", "Cancel" } : new[] { "Save", "Cancel" };
                var result = Ui.AskText(message, text, buttons);
                if (result == null) return "";
                if (result.Item1 == "Use Original")
                {
                    m_custom.Remove(e.K);
                    return Save() ? "Back to the original wording." : "Couldn't save.";
                }
                text = result.Item2;
                var converted = FromFriendly(text.Trim(), e, out var error);
                if (converted == null)
                {
                    Ui.Message(error);
                    continue;
                }
                if (converted == e.O) m_custom.Remove(e.K);
                else m_custom[e.K] = converted;
                if (!Save())
                {
                    Ui.Message($"Your change couldn't be saved in {m_phrases}.");
                    return "";
                }
                return converted == "" ? "Saved: that message is now silent." : "Saved.";
            }
        }

        // A list of messages to pick from and edit, until Back
        private void Browse(Func<List<Entry>> getEntries, string heading)
        {
            var status = "";
            Entry lastPicked = null;
            while (true)
            {
                var entries = getEntries();
                if (entries.Count == 0)
                {
                    Ui.Message(heading + ": none.");
                    return;
                }
                var list = Labels(entries);
                var prompt = (status != "" ? status + " " : "") + heading + ", " + entries.Count + (entries.Count == 1 ? " message" : " messages") + ". Choose one to change it.";
                var selected = lastPicked != null ? Math.Max(0, entries.IndexOf(lastPicked)) : 0;
                var picked = Ui.Choose(list.ToArray(), prompt, "Change", "Back", selected);
                if (picked == null) return;
                var e = entries[list.IndexOf(picked)];
                lastPicked = e;
                status = Edit(e);
            }
        }

        private void Search()
        {
            var result = Ui.AskText("Search for words in a message (what it says now, or its description):", "", "Search", "Cancel");
            if (result == null) return;
            var words = result.Item2.Trim().ToLowerInvariant();
            if (words == "") return;
            Browse(() => m_catalog.Where(e => (e.T + " " + ToFriendly(Current(e), e) + " " + ToFriendly(e.O, e)).ToLowerInvariant().Contains(words)).ToList(),
                $"Messages with \"{words}\"");
        }

        internal void Run()
        {
            if (!File.Exists(m_strings))
            {
                Ui.Message("Hearthstone Access's messages weren't found. Install Hearthstone Access first, then try again.");
                return;
            }
            Load();
            var active = ParseSet(ReadFile(m_phrases));
            m_custom = active.Custom;
            m_swaps = active.Swaps;
            m_setName = active.Name;

            var sections = new List<string>();
            foreach (var e in m_catalog) if (!sections.Contains(e.S)) sections.Add(e.S);
            const string intro = "Change what the mod says. Changes apply within a couple of seconds, even while you're playing.";
            var status = "";
            while (true)
            {
                var changed = m_catalog.Where(e => m_custom.ContainsKey(e.K)).ToList();
                var items = new List<string> { "Search for a message" };
                if (changed.Count > 0) items.Add("Messages you've changed, " + changed.Count);
                foreach (var s in sections) items.Add(s + ", " + m_catalog.Count(e => e.S == s) + " messages");
                items.Add("Word swaps, " + m_swaps.Count);
                items.Add("Phrase sets, using " + CurrentSetLabel());
                if (!IsEmpty()) items.Add("Go back to the original wording");
                var picked = Ui.Choose(items.ToArray(), (status != "" ? status + " " : "") + intro, "Open", "Done");
                status = "";
                if (picked == null) return;
                if (picked.StartsWith("Phrase sets"))
                {
                    status = SetsMenu();
                }
                else if (picked.StartsWith("Word swaps"))
                {
                    SwapsMenu();
                }
                else if (picked.StartsWith("Messages you've changed"))
                {
                    Browse(() => m_catalog.Where(e => m_custom.ContainsKey(e.K)).ToList(), "Messages you've changed");
                }
                else if (picked == "Search for a message")
                {
                    Search();
                }
                else if (picked == "Go back to the original wording")
                {
                    if (Ui.Ask("Go back to the original wording? Your changes and word swaps are cleared (saved phrase sets are kept).", "Go Back", "Cancel") == "Go Back")
                    {
                        status = UseSet(BuiltInSets()[0]);
                    }
                }
                else
                {
                    var section = sections.FirstOrDefault(s => picked.StartsWith(s + ", ") && picked.EndsWith("messages"));
                    if (section != null)
                    {
                        Browse(() => m_catalog.Where(e => e.S == section).ToList(), section);
                    }
                }
            }
        }
    }
}
