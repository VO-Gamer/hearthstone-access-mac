using System;
using System.IO;

// The app's own log (player, 30 November 2026: "the updater just hangs"): every step, so a problem can be found.
// In <Hearthstone>\Accessibility\HearthstoneAccess\app.log once the Hearthstone folder is known, before that (and if
// that folder can't be written) in the temporary folder, as "Hearthstone Access app.log". Past 1 MB it starts again.
namespace HearthstoneAccessApp
{
    internal static class AppLog
    {
        private static string s_path = Path.Combine(Path.GetTempPath(), "Hearthstone Access app.log");
        private static readonly object s_lock = new object();

        internal static void UseGameFolder(string gameFolder)
        {
            if (string.IsNullOrEmpty(gameFolder)) return;
            var dir = Path.Combine(gameFolder, "Accessibility", "HearthstoneAccess");
            if (Directory.Exists(dir)) s_path = Path.Combine(dir, "app.log");
        }

        internal static void Write(string text)
        {
            lock (s_lock)
            {
                try
                {
                    if (File.Exists(s_path) && new FileInfo(s_path).Length > 1024 * 1024) File.Delete(s_path);
                    File.AppendAllText(s_path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{System.Diagnostics.Process.GetCurrentProcess().Id}] {text}\r\n");
                }
                catch
                {
                    // A log that can't be written mustn't stop anything
                }
            }
        }
    }
}
