using System;
using System.Collections.Generic;
using System.Linq;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Roadmap Phases 3 to 7: a screen rebuilt from the game's data runs beside build 54's reader first. While the old
    // reader runs, everything it says is recorded (Heard, from AccessibilityMgr's output); the data reader's words for
    // the same moment are logged next to it: "beside: <screen> <step>: same (n said)", or where the two part, with both
    // lists. Menus compare their items instead. The counts per screen are logged when the game quits. A screen switches
    // to its data reader only once players' logs say "same" (the maintainer's rule, 14 December 2026: keep what players
    // hear). Log only: the old reader keeps speaking and keeps the keys.
    internal static class Beside
    {
        private static List<string> s_heard;
        private static readonly Dictionary<string, int[]> s_verdicts = new Dictionary<string, int[]>(); // same, different, unreadable
        // The last words compared at each screen's step: a menu rebuilt with the same items isn't logged or counted again
        private static readonly Dictionary<string, string> s_last = new Dictionary<string, string>();

        internal static void Heard(string text)
        {
            s_heard?.Add(text);
        }

        // The old reader runs (and speaks); then the data reader's words for that moment are compared with what it said.
        // oldFailed: the old reader gave up (its words are no measure then).
        internal static void Run(string screen, string step, Action oldReader, Func<List<string>> dataReader, Func<bool> oldFailed = null)
        {
            var heard = new List<string>();
            var outer = s_heard;
            s_heard = heard;
            try
            {
                oldReader();
            }
            finally
            {
                s_heard = outer;
                outer?.AddRange(heard);
            }
            bool failed;
            try
            {
                failed = oldFailed != null && oldFailed();
            }
            catch (Exception)
            {
                failed = false;
            }
            if (failed)
            {
                ModLog.Info($"beside: {screen} {step}: the old reader failed, nothing to compare");
                return;
            }
            Compare(screen, step, heard, dataReader, "said");
        }

        // Two lists of words for the same thing (a menu's items, a screen's lines), the old one already known
        internal static void Compare(string screen, string step, IEnumerable<string> old, Func<List<string>> dataReader, string counted = "items")
        {
            List<string> data;
            try
            {
                data = dataReader();
            }
            catch (Exception e)
            {
                Count(screen, 2);
                ModLog.Info($"beside: {screen} {step}: the data couldn't be read: {e.GetType().Name}: {e.Message}");
                return;
            }
            if (data == null)
            {
                Log(screen, step, -1, $"beside: {screen} {step}: no data to compare", "");
                return;
            }
            var oldList = old as IList<string> ?? old?.ToList() ?? new List<string>();
            var verdict = PopupCompare.Describe(oldList, data);
            bool same = verdict == "same";
            Log(screen, step, same ? 0 : 1, same
                ? $"beside: {screen} {step}: same ({PopupCompare.Spoken(oldList).Count} {counted})"
                : $"beside: {screen} {step}: {verdict}; old: {Join(oldList)}; data: {Join(data)}", Join(oldList) + "\n" + Join(data));
        }

        // One value build 54 reads from drawn text (a count, a name), beside the same value from the game's data
        internal static void Value(string screen, string step, string drawn, Func<string> data)
        {
            Compare(screen, step, new[] { drawn }, () =>
            {
                var value = data();
                return value == null ? null : new List<string> { value };
            }, "value");
        }

        // A reader that says whatever is on screen (the general dialog reader): the texts are compared in any order
        internal static void CompareSets(string screen, string step, IEnumerable<string> onScreen, Func<List<string>> dataReader)
        {
            List<string> data;
            try
            {
                data = dataReader();
            }
            catch (Exception e)
            {
                Count(screen, 2);
                ModLog.Info($"beside: {screen} {step}: the data couldn't be read: {e.GetType().Name}: {e.Message}");
                return;
            }
            if (data == null)
            {
                Log(screen, step, -1, $"beside: {screen} {step}: no data to compare", "");
                return;
            }
            var screenList = onScreen?.ToList() ?? new List<string>();
            var verdict = PopupCompare.Overlap(screenList, data);
            Log(screen, step, verdict == null ? 0 : 1, verdict == null
                ? $"beside: {screen} {step}: same texts ({PopupCompare.Spoken(screenList).Count})"
                : $"beside: {screen} {step}: {verdict}", Join(screenList) + "\n" + Join(data));
        }

        // Narration (roadmap Phase 7 step 3): two narrators over the same stretch of a game (a turn), compared sentence
        // by sentence in any order (ShadowNarration)
        internal static void CompareNarration(string screen, string step, IEnumerable<string> old, IEnumerable<string> next)
        {
            var verdict = PopupCompare.Unmatched(old, next);
            Log(screen, step, verdict == null ? 0 : 1, verdict == null
                ? $"beside: {screen} {step}: same ({PopupCompare.Sentences(old).Count} sentences)"
                : $"beside: {screen} {step}: {verdict}", Join(old) + "\n" + Join(next));
        }

        // Logged and counted unless the screen's step just had the same words (a menu rebuilt in place, a popup that
        // reads itself again): which is 0 for same, 1 for different, -1 for not counted
        private static void Log(string screen, string step, int which, string line, string words)
        {
            var key = screen + "\n" + step;
            lock (s_verdicts)
            {
                if (s_last.TryGetValue(key, out var last) && last == words)
                {
                    return;
                }
                s_last[key] = words;
            }
            if (which >= 0)
            {
                Count(screen, which);
            }
            ModLog.Info(line);
        }

        private static void Count(string screen, int which)
        {
            lock (s_verdicts)
            {
                if (!s_verdicts.TryGetValue(screen, out var counts))
                {
                    s_verdicts[screen] = counts = new int[3];
                }
                counts[which]++;
            }
        }

        private static string Join(IEnumerable<string> said) => string.Join(" / ", PopupCompare.Spoken(said).ToArray());

        // When the game quits, with the fallbacks
        internal static void LogSummary()
        {
            string text;
            lock (s_verdicts)
            {
                text = s_verdicts.Count == 0 ? "nothing compared"
                    : string.Join("; ", s_verdicts.OrderBy(p => p.Key).Select(p => $"{p.Key} {p.Value[0]} same, {p.Value[1]} different"
                        + (p.Value[2] > 0 ? $", {p.Value[2]} unreadable" : "")).ToArray());
            }
            ModLog.Info("beside this session: " + text);
        }
    }
}
