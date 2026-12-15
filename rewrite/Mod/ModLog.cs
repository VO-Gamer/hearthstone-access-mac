using System;
using System.IO;
using System.Text;
using System.Threading;

namespace HearthstoneAccess
{
    // The only view into a speech mod (ARCHITECTURE.md section 12): every utterance, every commit and its
    // verification, every hook installation and execution. Accessibility/HearthstoneAccess/HearthstoneAccess.log,
    // rotated at 16 MB (one previous file kept). Important lines also go to the game's Player.log.
    internal static class ModLog
    {
        // The previous log is kept as HearthstoneAccess.log.1 when this fills up
        private const long MaxBytes = 16 * 1024 * 1024;

        // The log of the versions before other people's names were left out, kept as it was (Open)
        internal const string OlderLogName = "HearthstoneAccess (older version).log";
        private static readonly object s_lock = new object();
        private static StreamWriter s_writer;
        private static bool s_broken;
        private static int s_mainThread = -1;

        internal static bool Verbose;

        // Written to disk at most once a second (errors and important lines at once), so the detailed log of a busy
        // match doesn't mean a disk write for every line on the game's main thread
        private const int FlushEveryMs = 1000;
        private static int s_lastFlush;
        private static bool s_pending;

        internal static void Open()
        {
            lock (s_lock)
            {
                if (s_writer != null || s_broken)
                {
                    return;
                }
                try
                {
                    if (s_mainThread < 0)
                    {
                        s_mainThread = Thread.CurrentThread.ManagedThreadId;
                    }
                    Directory.CreateDirectory(Paths.ModFolder);
                    var path = Paths.Log;
                    var older = Path.Combine(Paths.ModFolder, OlderLogName);
                    if (File.Exists(path) && !StartsWithPrivacyMarker(path) && !File.Exists(older))
                    {
                        // Written before other people's names were left out (LogPrivacy), the first time this version
                        // runs: kept whole under its own name, and nothing is deleted (testers' logs of the days before
                        // can still be sent by hand). The bug report never reads it, nor a .log.1 from then.
                        File.Move(path, older);
                    }
                    else if (File.Exists(path) && (new FileInfo(path).Length > MaxBytes || !StartsWithPrivacyMarker(path)))
                    {
                        // Full (or an older version wrote to it after this one had set its log aside): a new file
                        var old = path + ".1";
                        if (File.Exists(old))
                        {
                            File.Delete(old);
                        }
                        File.Move(path, old);
                    }
                    s_writer = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite), new UTF8Encoding(false));
                    s_writer.AutoFlush = false;
                    s_lastFlush = Environment.TickCount;
                    Verbose = File.Exists(Path.Combine(Paths.ModFolder, "verbose-log.txt"));
                    // First in every file, and before each session's start line (LogReport sends only what follows it)
                    s_writer.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff") + " INFO " + LogPrivacy.Marker);
                    s_pending = true;
                }
                catch (Exception e)
                {
                    s_broken = true;
                    try { UnityEngine.Debug.Log("[HearthstoneAccess] log unavailable: " + e.Message); } catch (Exception) { }
                }
            }
        }

        // Whether a log file was written with other people's names left out (its first line is LogPrivacy.Marker)
        internal static bool StartsWithPrivacyMarker(string path)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    var first = reader.ReadLine();
                    return first == null || first.EndsWith(" INFO " + LogPrivacy.Marker, StringComparison.Ordinal);
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void Write(string level, string message, bool flushNow = false)
        {
            // Other people's names, chat, and what's typed never reach the file (LogPrivacy)
            try
            {
                message = LogPrivacy.Clean(level, message);
            }
            catch (Exception)
            {
                message = "[left out: names couldn't be checked]";
            }
            lock (s_lock)
            {
                if (s_writer == null)
                {
                    return;
                }
                try
                {
                    if (s_writer.BaseStream.Length > MaxBytes)
                    {
                        s_writer.Dispose();
                        s_writer = null;
                        Open();
                        if (s_writer == null)
                        {
                            return;
                        }
                    }
                    var thread = Thread.CurrentThread.ManagedThreadId == s_mainThread ? "" : " [t" + Thread.CurrentThread.ManagedThreadId + "]";
                    s_writer.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff") + " " + level + thread + " " + message);
                    s_pending = true;
                    if (flushNow || unchecked(Environment.TickCount - s_lastFlush) >= FlushEveryMs)
                    {
                        FlushLocked();
                    }
                }
                catch (Exception)
                {
                    // Never let logging break the game
                }
            }
        }

        private static void FlushLocked()
        {
            s_writer.Flush();
            s_pending = false;
            s_lastFlush = Environment.TickCount;
        }

        // Every frame: writes out lines that have waited a second; on quit, everything
        internal static void Tick(bool all = false)
        {
            if (!s_pending)
            {
                return;
            }
            lock (s_lock)
            {
                try
                {
                    if (s_writer != null && s_pending && (all || unchecked(Environment.TickCount - s_lastFlush) >= FlushEveryMs))
                    {
                        FlushLocked();
                    }
                }
                catch (Exception)
                {
                    // Never let logging break the game
                }
            }
        }

        internal static void Info(string message) => Write("INFO", message);

        internal static void Debug(string message)
        {
            if (Verbose)
            {
                Write("DBG ", message);
            }
        }

        internal static void Speech(string message, bool interrupt)
        {
            // The names to leave out of the log, gathered right before a spoken line (on the game's thread)
            if (Thread.CurrentThread.ManagedThreadId == s_mainThread)
            {
                LogPrivacy.BeforeSpeech();
            }
            Write(interrupt ? "SAY!" : "SAY ", message);
        }

        // How often each error has been seen (2 December 2026: a check that fails every frame wrote, flushed and copied
        // to Player.log the same error 60 times a second; that alone can slow the game down and fill the log)
        private static readonly System.Collections.Generic.Dictionary<string, int> s_errorCounts = new System.Collections.Generic.Dictionary<string, int>();

        internal static void Error(string message)
        {
            GameCheck.NoteError(message);
            int seen;
            lock (s_lock)
            {
                var key = message == null ? "" : message.Length > 400 ? message.Substring(0, 400) : message;
                s_errorCounts.TryGetValue(key, out seen);
                s_errorCounts[key] = ++seen;
                if (s_errorCounts.Count > 5000)
                {
                    s_errorCounts.Clear();
                }
            }
            // The same error again and again: the first five times, then every thousandth
            if (seen > 5 && seen % 1000 != 0)
            {
                return;
            }
            var text = seen > 5 ? message + $" (seen {seen} times)" : seen == 5 ? message + " (seen 5 times; from now on only every thousandth time is logged)" : message;
            Write("ERR ", text, true);
            try { UnityEngine.Debug.Log("[HearthstoneAccess] " + LogPrivacy.CleanNames(text)); } catch (Exception) { }
        }

        // Also in Player.log, for things that must be visible even if our log can't be written
        internal static void Important(string message)
        {
            Write("INFO", message, true);
            try { UnityEngine.Debug.Log("[HearthstoneAccess] " + LogPrivacy.CleanNames(message)); } catch (Exception) { }
        }
    }
}
