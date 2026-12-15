using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace HearthstoneAccess.Platform
{
    // Unofficial macOS port: the player's own wording for Hearthstone Access messages.
    // <Hearthstone folder>/Accessibility/macos-phrases.txt holds one changed message per line, "KEY<tab>TEXT", in the
    // same format as ACCESSIBILITY.txt ({0} for the parts the game fills in, |4(card,cards) for plurals). An empty
    // TEXT makes the message silent. The Hearthstone Access app edits the file ("Change what the mod says"), and
    // updates never touch it. It's re-read within a second of changing, so edits apply while the game is running.
    // A changed message that doesn't format (for example a part number the message doesn't have) falls back to the
    // original wording.
    // Lines "SWAP<tab>FROM<tab>TO" are word swaps: FROM is replaced by TO in everything the mod says (whole words,
    // matching case, longest first). They reach phrases built from several messages, such as "Your opponent's Hero".
    // Ported from the Mac port's MacPhrases: same file, same format, so the player's changes carry over.
    internal static class Phrases
    {
        private static readonly Dictionary<string, string> s_phrases = new Dictionary<string, string>();
        private static readonly HashSet<string> s_reportedBroken = new HashSet<string>();
        private static readonly Dictionary<string, string> s_swaps = new Dictionary<string, string>();
        private static Regex s_swapPattern;
        private static DateTime s_lastWrite = DateTime.MinValue;
        private static bool s_hadFile;
        private static float s_nextCheck;

        private static string FilePath()
        {
            return Path.Combine(Paths.GameRoot, "Accessibility", "macos-phrases.txt");
        }

        private static void ReloadIfChanged()
        {
            float now;
            try
            {
                now = Time.realtimeSinceStartup;
            }
            catch (Exception)
            {
                now = 0f; // not on the main thread: use what's loaded
                if (s_nextCheck > 0f)
                {
                    return;
                }
            }
            if (now < s_nextCheck)
            {
                return;
            }
            s_nextCheck = now + 1f;

            try
            {
                var path = FilePath();
                if (!File.Exists(path))
                {
                    if (s_hadFile)
                    {
                        s_phrases.Clear();
                        s_swaps.Clear();
                        s_swapPattern = null;
                        s_hadFile = false;
                        s_lastWrite = DateTime.MinValue;
                        ModLog.Info("MacPhrases: no changed messages");
                    }
                    return;
                }
                var lastWrite = File.GetLastWriteTimeUtc(path);
                if (s_hadFile && lastWrite == s_lastWrite)
                {
                    return;
                }
                // Read before replacing the live settings. If the editor is replacing the file
                // or it can't be read right now, preserve the settings and retry next time.
                var lines = File.ReadAllLines(path);
                s_phrases.Clear();
                s_swaps.Clear();
                s_swapPattern = null;
                s_reportedBroken.Clear();
                foreach (var raw in lines)
                {
                    var line = raw.TrimEnd('\r');
                    if (line.Length == 0 || line.StartsWith("#"))
                    {
                        continue;
                    }
                    int tab = line.IndexOf('\t');
                    if (tab <= 0)
                    {
                        continue;
                    }
                    var key = line.Substring(0, tab).Trim();
                    var rest = line.Substring(tab + 1);
                    if (key == "SWAP")
                    {
                        int tab2 = rest.IndexOf('\t');
                        var from = (tab2 < 0 ? rest : rest.Substring(0, tab2)).Trim();
                        if (from.Length > 0)
                        {
                            s_swaps[from] = tab2 < 0 ? "" : rest.Substring(tab2 + 1).Trim();
                        }
                        continue;
                    }
                    s_phrases[key] = rest;
                }
                BuildSwapPattern();
                s_lastWrite = lastWrite;
                s_hadFile = true;
                ModLog.Info($"MacPhrases: {s_phrases.Count} changed message(s), {s_swaps.Count} word swap(s)");
            }
            catch (Exception e)
            {
                ModLog.Info($"MacPhrases: couldn't read the changed messages: {e.Message}");
            }
        }

        private static void BuildSwapPattern()
        {
            if (s_swaps.Count == 0)
            {
                return;
            }
            var froms = new List<string>(s_swaps.Keys);
            froms.Sort((a, b) => b.Length.CompareTo(a.Length)); // longest first, so "enemy Hero Power" beats "enemy Hero"
            var parts = new List<string>();
            foreach (var from in froms)
            {
                var start = char.IsLetterOrDigit(from[0]) ? @"\b" : "";
                var end = char.IsLetterOrDigit(from[from.Length - 1]) ? @"\b" : "";
                parts.Add(start + Regex.Escape(from) + end);
            }
            try
            {
                s_swapPattern = new Regex(string.Join("|", parts.ToArray()));
            }
            catch (Exception e)
            {
                s_swapPattern = null;
                ModLog.Info($"MacPhrases: couldn't use the word swaps: {e.Message}");
            }
        }

        // Word swaps for something about to be spoken
        internal static string ApplySwaps(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }
            ReloadIfChanged();
            if (s_swapPattern == null)
            {
                return text;
            }
            try
            {
                var swapped = s_swapPattern.Replace(text, m => s_swaps.TryGetValue(m.Value, out var to) ? to : m.Value);
                // Tidy up after swaps to nothing: doubled spaces, and spaces before punctuation
                swapped = Regex.Replace(swapped, @" {2,}", " ");
                swapped = Regex.Replace(swapped, @" +([.,;:!?])", "$1");
                return swapped.Trim();
            }
            catch (Exception)
            {
                return text;
            }
        }

        private static bool TryGetRaw(string key, out string text)
        {
            ReloadIfChanged();
            return s_phrases.TryGetValue(key, out text);
        }

        private static void ReportBroken(string key, Exception e)
        {
            if (s_reportedBroken.Add(key))
            {
                ModLog.Info($"MacPhrases: the changed wording for {key} doesn't work ({e.Message}), so the original is used");
            }
        }

        // The player's wording for a message tag, or null (Text.Override)
        internal static string Lookup(string key)
        {
            return TryGetRaw(key, out var text) ? text : null;
        }
    }
}
