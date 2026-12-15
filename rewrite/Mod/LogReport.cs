using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HearthstoneAccess.Core;
using UnityEngine;

namespace HearthstoneAccess
{
    // Rewrite addition (6 December 2026, player request: "an option to upload your game logs to the github, so you can
    // view over them and find bugs"): "Send a bug report with your log" in the mod options (F3). The end of the log goes
    // on the clipboard, ready to paste into a new issue on the project's GitHub page, which opens in the browser
    // (AccessibleModOptions). Nothing is sent by the mod itself: the player reads the page, writes what happened, pastes
    // and submits it with their own GitHub account. Only lines written with other people's names, chat and typed text
    // left out are taken (LogPrivacy: after its marker), and they're cleaned again with the names the game knows now.
    // GitHub takes up to 65,536 characters in an issue, so: the versions, the errors seen, then as many of the last
    // lines as fit, leaving room for what the player writes.
    internal static class LogReport
    {
        // The project's repository on GitHub, where the releases are (the same as rewrite/app/update-repo.txt: build.sh
        // checks)
        internal const string Repository = "VO-Gamer/hearthstone-access-mac";

        // Read from the end of the log files; sent (UTF-8 bytes, so a log in any language fits)
        private const int ReadBytes = 2 * 1024 * 1024;
        private const int LogBytes = 50000;
        private const int ErrorBytes = 6000;
        private const int LongestEntry = 2000;

        internal static string IssuesPage => "https://github.com/" + Repository + "/issues";

        internal static string NewIssueAddress => IssuesPage + "/new?title=" + Uri.EscapeDataString("Bug report from the game (" + Entry.Version + ")");

        // The text to paste under what the player writes
        internal static string Build(out int lines)
        {
            ModLog.Tick(true);
            var entries = ReadEntries();

            // Each error once, with how often it was seen
            var errors = new List<string>();
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var entry in entries)
            {
                var key = LogText.ErrorKey(entry);
                if (key == null)
                {
                    continue;
                }
                if (counts.TryGetValue(key, out var seen))
                {
                    counts[key] = seen + 1;
                }
                else
                {
                    counts[key] = 1;
                    errors.Add(entry);
                }
            }

            var text = new StringBuilder();
            text.Append("\n\n---\n");
            text.Append("Hearthstone Access ").Append(Entry.Version).Append(", Hearthstone ").Append(Safe(() => Application.version))
                .Append(", ").Append(Safe(() => SystemInfo.operatingSystem)).Append('\n');
            text.Append("Sent from the mod options on ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm"))
                .Append(". Other people's names, chat messages and typed text are left out of the log.\n");

            if (errors.Count > 0)
            {
                text.Append("\n<details><summary>Errors (").Append(errors.Count).Append(")</summary>\n\n````text\n");
                int used = 0;
                foreach (var error in errors)
                {
                    var line = Shorten(LogPrivacy.CleanNames(error), 600);
                    if (counts.TryGetValue(LogText.ErrorKey(error), out var seen) && seen > 1)
                    {
                        line += $" [{seen} times]";
                    }
                    int size = Encoding.UTF8.GetByteCount(line) + 1;
                    if (used + size > ErrorBytes)
                    {
                        text.Append("(more errors left out)\n");
                        break;
                    }
                    text.Append(line).Append('\n');
                    used += size;
                }
                text.Append("````\n</details>\n");
            }

            // The last lines, as many as fit
            var tail = new List<string>();
            int bytes = 0;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var entry = Shorten(LogPrivacy.CleanNames(entries[i]), LongestEntry);
                int size = Encoding.UTF8.GetByteCount(entry) + 1;
                if (bytes + size > LogBytes)
                {
                    break;
                }
                tail.Add(entry);
                bytes += size;
            }
            tail.Reverse();
            text.Append("\n<details><summary>Log (last ").Append(tail.Count).Append(" lines)</summary>\n\n````text\n");
            foreach (var entry in tail)
            {
                text.Append(entry).Append('\n');
            }
            text.Append("````\n</details>\n");
            lines = tail.Count;
            return text.ToString();
        }

        private static string Safe(Func<string> get)
        {
            try
            {
                return get() ?? "unknown";
            }
            catch (Exception)
            {
                return "unknown";
            }
        }

        private static string Shorten(string text, int most) => text.Length <= most ? text : text.Substring(0, most) + " (cut)";

        // The log's last entries, oldest first: the current file, then the previous one if the window reaches into it.
        // A file that doesn't start with the privacy marker was written by an older version: nothing from it, or from
        // before it, is taken.
        private static List<string> ReadEntries()
        {
            var parts = new List<List<string>>();
            long left = ReadBytes;
            foreach (var path in new[] { Paths.Log, Paths.Log + ".1" })
            {
                if (left <= 0 || !File.Exists(path) || !ModLog.StartsWithPrivacyMarker(path))
                {
                    break;
                }
                var text = ReadEnd(path, left, out bool whole, out long read);
                left -= read;
                parts.Add(LogText.Entries(text, LogPrivacy.Marker));
                if (!whole)
                {
                    break;
                }
            }
            var all = new List<string>();
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                all.AddRange(parts[i]);
            }
            return all;
        }

        private static string ReadEnd(string path, long most, out bool whole, out long read)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long length = stream.Length;
                long start = Math.Max(0, length - most);
                stream.Seek(start, SeekOrigin.Begin);
                var bytes = new byte[length - start];
                int got = 0;
                while (got < bytes.Length)
                {
                    int n = stream.Read(bytes, got, bytes.Length - got);
                    if (n <= 0)
                    {
                        break;
                    }
                    got += n;
                }
                whole = start == 0;
                read = got;
                var text = Encoding.UTF8.GetString(bytes, 0, got);
                if (!whole)
                {
                    // The first line is cut
                    int newline = text.IndexOf('\n');
                    text = newline >= 0 ? text.Substring(newline + 1) : "";
                }
                return text;
            }
        }
    }
}
