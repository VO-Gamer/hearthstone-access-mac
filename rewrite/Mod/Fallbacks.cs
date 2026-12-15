using System.Collections.Generic;
using System.Linq;

namespace HearthstoneAccess
{
    // Roadmap Phase 2: one log line each time an old reader, or a reader that reads what the game draws instead of its
    // data, takes over ("fallback: <reader>: <what> (<why>)"), and how many times each was used when the game quits.
    // Grep a player's log for "fallback" to get the to-do list from real play. Log only: nothing the player hears
    // changes. Readers so far: the general dialog reader (Screens/DialogScreen, which reads a popup's drawn text), F5
    // (Screens/ScreenReview), the rewrite's own match and play screens when build 54's code isn't running, and a card
    // drop left to the pointer because a drop hook is missing. A screen rebuilt from data adds its old screen here.
    internal static class Fallbacks
    {
        private static readonly Dictionary<string, int> s_counts = new Dictionary<string, int>();
        private static readonly object s_lock = new object();

        internal static void Used(string reader, string what, string why = null)
        {
            var key = reader + ": " + what;
            lock (s_lock)
            {
                s_counts.TryGetValue(key, out var n);
                s_counts[key] = n + 1;
            }
            ModLog.Info("fallback: " + key + (string.IsNullOrEmpty(why) ? "" : " (" + why + ")"));
        }

        // Roadmap Phase 4: build 54 finds a few things by their path in the scene (prefab object names, not game classes,
        // so there's no typed field to swap in yet). The first time each path is used in a session, what it found and the
        // component types on it and above it are logged, to choose a typed replacement from players' logs.
        private static readonly HashSet<string> s_paths = new HashSet<string>();

        internal static UnityEngine.Transform ScenePath(string reader, UnityEngine.Transform root, string path)
        {
            var found = root != null ? root.Find(path) : null;
            try
            {
                lock (s_lock)
                {
                    if (!s_paths.Add(reader + "|" + path + "|" + (found != null)))
                    {
                        return found;
                    }
                }
                if (found == null)
                {
                    ModLog.Info($"scene path: {reader}: \"{path}\" found nothing");
                    return found;
                }
                var levels = new List<string>();
                var t = found;
                for (int i = 0; i < 6 && t != null; i++, t = t.parent)
                {
                    var types = t.GetComponents<UnityEngine.Component>().Where(c => c != null && !(c is UnityEngine.Transform))
                        .Select(c => c.GetType().Name).Distinct().ToArray();
                    levels.Add(t.name + (types.Length > 0 ? " (" + string.Join(", ", types) + ")" : ""));
                }
                ModLog.Info($"scene path: {reader}: \"{path}\" found " + string.Join(" < ", levels.ToArray()));
            }
            catch (System.Exception e)
            {
                ModLog.Debug("scene path log failed: " + e.Message);
            }
            return found;
        }

        internal static void LogSummary()
        {
            string text;
            lock (s_lock)
            {
                text = s_counts.Count == 0 ? "none"
                    : string.Join("; ", s_counts.OrderByDescending(p => p.Value)
                        .Select(p => p.Key + ", " + (p.Value == 1 ? "once" : p.Value + " times")).ToArray());
            }
            ModLog.Info("fallbacks this session: " + text);
        }
    }
}
