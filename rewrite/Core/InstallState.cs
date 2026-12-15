using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace HearthstoneAccess.Core
{
    // Did the last update finish? (7 December 2026, a tester's log.) The mod's own file was 0.3.2, but Hearthstone still
    // had the game file an earlier version had prepared on 1 December, when Hearthstone updated: that version's hooks
    // only (415 of 420), and nothing said so. The installer puts the mod's own file in place itself, and leaves the new
    // game file in Accessibility/mod for the background helper to put into Hearthstone. When the helper can't (macOS
    // stops it from changing Hearthstone, it doesn't answer, or an automatic update had no one to ask), the new game file
    // waits there. Either sign is enough:
    // - the game file the installer prepared last (Accessibility/mod/installed-from.txt) is from an older version than
    //   this mod;
    // - the game file in Hearthstone is one the installer has replaced since (previous-mods.txt), not the one it prepared
    //   last (Assembly-CSharp.dll.md5). The original game file, which Battle.net may put back while the game runs, is
    //   neither: the helper deals with that as before.
    // No game or Unity here, so the tests check it (GameCheck runs it in the background at start-up).
    public static class InstallState
    {
        private static readonly Regex s_version = new Regex(@"Rewrite\s+(\d+(?:\.\d+){1,3})", RegexOptions.CultureInvariant);

        // What the game file in Hearthstone is from when the last update didn't put its own in: "Rewrite 0.2.3", or ""
        // when that isn't known. Null when it's the right file, or when there's nothing to go by.
        public static string UnfinishedUpdate(string accessibility, string gameFile, string modVersion)
        {
            if (string.IsNullOrEmpty(accessibility))
            {
                return null;
            }
            var helperMod = Path.Combine(accessibility, "mod");
            var label = FirstLine(Path.Combine(helperMod, "installed-from.txt"));
            var prepared = VersionIn(label);
            var own = VersionIn(modVersion);
            if (prepared != null && own != null && prepared < own)
            {
                return "Rewrite " + s_version.Match(label).Groups[1].Value;
            }
            var preparedSum = FirstLine(Path.Combine(helperMod, "Assembly-CSharp.dll.md5"));
            var previousPath = Path.Combine(helperMod, "previous-mods.txt");
            if (string.IsNullOrEmpty(preparedSum) || string.IsNullOrEmpty(gameFile) || !File.Exists(gameFile) || !File.Exists(previousPath))
            {
                return null;
            }
            var previous = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in File.ReadAllLines(previousPath))
            {
                var sum = line.Trim();
                if (sum.Length > 0)
                {
                    previous.Add(sum);
                }
            }
            if (previous.Count == 0)
            {
                return null;
            }
            var running = Md5(gameFile);
            return !string.Equals(running, preparedSum, StringComparison.OrdinalIgnoreCase) && previous.Contains(running) ? "" : null;
        }

        // The version in "Hearthstone Access Rewrite 0.3.2" or "Rewrite 0.3.2", or null
        public static Version VersionIn(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }
            var match = s_version.Match(text);
            return match.Success && Version.TryParse(match.Groups[1].Value, out var version) ? version : null;
        }

        // A file's checksum as the installer writes it (lower-case hex). Read without locking the file: it's the game's
        // own file, open in the game.
        public static string Md5(string path)
        {
            using (var md5 = MD5.Create())
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var hash = md5.ComputeHash(stream);
                var text = new StringBuilder(hash.Length * 2);
                foreach (var b in hash)
                {
                    text.Append(b.ToString("x2"));
                }
                return text.ToString();
            }
        }

        // The first line of a small text file the installer wrote (the Windows installer starts it with a byte-order mark)
        private static string FirstLine(string path)
        {
            if (!File.Exists(path))
            {
                return null;
            }
            var text = File.ReadAllText(path).TrimStart('﻿');
            var end = text.IndexOfAny(new[] { '\r', '\n' });
            return (end >= 0 ? text.Substring(0, end) : text).Trim();
        }
    }
}
