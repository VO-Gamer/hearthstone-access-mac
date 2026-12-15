using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Hearthstone Access for Windows: the app (player request, 30 November 2026: "an interface like the Mac version").
// The same choices and wording as the Mac app (app/src/main/launch.sh): Install, or Repair, Check for a newer
// version, Change what the mod says, Remove and the read me when it's installed, and Update when this app or the
// release page has a newer version than the one installed. The installing is done by hsa-windows.ps1 in the files
// folder next to this app (status, install, remove), run hidden; this app shows its result.
// Started with an argument by the mod options in the game or by itself:
//   phrases            the message editor, then back to the game
//   check-from-game    the update check, from the mod options
//   update [restart]   install this version (an older app downloaded it); restart: start Hearthstone again after
// Install keeps a copy of this app (with its files folder) in <Hearthstone>\Accessibility\Hearthstone Access app.
namespace HearthstoneAccessApp
{
    internal static class Program
    {
        private const string ItemInstall = "Install Hearthstone Access";
        private const string ItemRepair = "Repair Hearthstone Access";
        private const string ItemRemove = "Remove Hearthstone Access";
        private const string ItemPhrases = "Change what the mod says";
        private const string ItemCheck = "Check for a newer version";
        private const string ItemReadMe = "Open the read me";
        private const string ItemQuit = "Quit";

        private static string AppDir => AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
        private static string KitDir => Directory.Exists(Path.Combine(AppDir, "files")) ? Path.Combine(AppDir, "files") : AppDir;
        private static string Script => Path.Combine(KitDir, "hsa-windows.ps1");
        private static string ReadMe => File.Exists(Path.Combine(AppDir, "README.txt")) ? Path.Combine(AppDir, "README.txt") : Path.Combine(KitDir, "README-Windows.txt");

        private static string KitLabel => "Hearthstone Access " + KitVersion();

        private static string s_gameFolder;

        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                Run(args);
            }
            catch (Exception e)
            {
                AppLog.Write("problem: " + e);
                Ui.Message("Hearthstone Access had a problem: " + e.Message);
            }
            AppLog.Write("closed");
        }

        private static string KitVersion()
        {
            try
            {
                return File.ReadAllText(Path.Combine(KitDir, "VERSION")).Trim();
            }
            catch
            {
                return "";
            }
        }

        private sealed class Status
        {
            public bool NotFound, ModInGame, GameUpdated, Paused;
            public string From;
            public bool Installed => ModInGame || (GameUpdated && From != null && !Paused);
        }

        private static Status ReadStatus(List<string> lines)
        {
            var status = new Status
            {
                NotFound = lines.Any(l => l.StartsWith("Not done: Hearthstone wasn't found")),
                ModInGame = lines.Contains("Hearthstone Access is installed in the game."),
                GameUpdated = lines.Any(l => l.StartsWith("The game file isn't one this script knows")),
                Paused = lines.Any(l => l.StartsWith("The helper is paused")),
                From = Value(lines, "Helper installs: "),
            };
            s_gameFolder = Value(lines, "Hearthstone folder: ") ?? s_gameFolder;
            AppLog.UseGameFolder(s_gameFolder);
            return status;
        }

        // This copy was installed in <Hearthstone>\Accessibility\Hearthstone Access app: the Hearthstone folder without
        // asking the script
        private static string GameFolderFromAppDir()
        {
            var accessibility = Path.GetDirectoryName(AppDir);
            if (accessibility != null && Path.GetFileName(accessibility).Equals("Accessibility", StringComparison.OrdinalIgnoreCase))
            {
                return Path.GetDirectoryName(accessibility);
            }
            return null;
        }

        private static void Run(string[] args)
        {
            if (!File.Exists(Script))
            {
                Ui.Message("Hearthstone Access's files are missing. Unzip the whole download again, then open Hearthstone Access from the unzipped folder.");
                return;
            }
            var command = args.Length > 0 ? args[0] : "";
            AppLog.UseGameFolder(GameFolderFromAppDir() ?? Environment.GetEnvironmentVariable("HSA_GAME_FOLDER"));
            AppLog.Write($"started {KitLabel} from {AppDir}{(args.Length > 0 ? " with " + string.Join(" ", args) : "")}");

            if (command == "phrases")
            {
                s_gameFolder = GameFolderFromAppDir() ?? ReadGameFolder();
                if (s_gameFolder != null)
                {
                    new PhraseEditor(s_gameFolder, KitDir).Run();
                }
                BackToGame();
                return;
            }

            if (command == "update")
            {
                bool restart = args.Length > 1 && args[1] == "restart";
                // "fresh": a first install, from an older download that found this newer version
                bool fresh = args.Length > 1 && args[1] == "fresh";
                var result = fresh ? InstallNow(false, updating: false) : InstallNow(true, updating: true);
                if (restart && result)
                {
                    StartGame();
                }
                return;
            }

            if (command == "check-from-game")
            {
                CheckFromGame();
                return;
            }

            Release release = null;
            var status = Ui.Wait("Checking Hearthstone Access", () =>
            {
                var s = ReadStatus(RunScript("status").Lines);
                // A newer version on the release page, when this app has nothing newer itself; on a first install,
                // newer than this download (player request, 1 December 2026)
                if (!s.NotFound && (s.Installed ? !UpdateHere(s) && !OlderThanInstalled(s) : true) && Updater.OffReason(KitDir, s_gameFolder) == null)
                {
                    try
                    {
                        var found = Updater.Fetch(Updater.Repo(KitDir), s.Installed ? s.From ?? KitLabel : KitLabel);
                        if (found != null && found.Newer && found.Assets.ContainsKey(Updater.Asset)) release = found;
                    }
                    catch
                    {
                        // No internet: the menu as usual
                    }
                }
                return s;
            });
            if (status.NotFound)
            {
                Ui.Message("Hearthstone wasn't found. Install it with Battle.net first, then open Hearthstone Access again.");
                return;
            }

            // An older copy of the app (one unzipped earlier) mustn't put its older version back with Repair: as the
            // Mac app does, it offers the newer copy the installer keeps in the Accessibility folder (player, 30
            // November 2026: "it said updated, then went back to 0.26")
            if (status.Installed && OlderThanInstalled(status))
            {
                var installedApp = s_gameFolder != null ? Path.Combine(s_gameFolder, "Accessibility", "Hearthstone Access app", "Hearthstone Access.exe") : null;
                if (installedApp != null && File.Exists(installedApp))
                {
                    if (Ui.Ask($"This copy of the Hearthstone Access app ({KitVersion()}) is older than the Hearthstone Access you have installed ({status.From.Replace("Hearthstone Access ", "")}). Open the newer copy, in the Accessibility folder inside the Hearthstone folder?", "Open It", "Cancel") == "Open It")
                    {
                        AppLog.Write("older copy; opening " + installedApp);
                        Process.Start(new ProcessStartInfo(installedApp) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(installedApp) });
                    }
                }
                else
                {
                    Ui.Message($"This copy of the Hearthstone Access app ({KitVersion()}) is older than the Hearthstone Access you have installed ({status.From.Replace("Hearthstone Access ", "")}). Use the newer copy instead.");
                }
                return;
            }

            string choice = null;
            if (status.Installed)
            {
                var describe = Describe(status);
                if (UpdateHere(status))
                {
                    var answer = Ui.Ask($"{describe}\n\nThis app has {KitLabel}. Update now? Hearthstone needs to be closed first.", "Update", "More Options");
                    if (answer == "Update") choice = ItemRepair;
                    else if (answer != "More Options") return;
                }
                else if (release != null)
                {
                    var answer = Ui.Ask(Offer(release, status.From) + "\n\nDownload and install it now? It takes a minute. Hearthstone needs to be closed first.", "Update", "More Options");
                    if (answer == "Update")
                    {
                        DownloadAndUpdate(release, false);
                        return;
                    }
                    if (answer != "More Options") return;
                }
                if (choice == null)
                {
                    choice = Ui.Choose(new[] { ItemRepair, ItemCheck, ItemPhrases, ItemRemove, ItemReadMe }, describe + " What would you like to do?", "Choose", ItemQuit);
                }
            }
            else
            {
                if (release != null)
                {
                    var notes = release.Notes != "" ? "\n\nWhat's new:\n" + release.Notes : "";
                    var offer = Ui.Ask($"Hearthstone Access Rewrite {release.Version} is available. This download has {KitVersion()}.{notes}\n\nDownload and install the newer version instead? It takes a minute. Hearthstone needs to be closed first.",
                        "Download Newer", "Install This Version", ItemQuit);
                    if (offer == "Download Newer")
                    {
                        DownloadAndUpdate(release, false, fresh: true);
                        return;
                    }
                    if (offer != "Install This Version") return;
                }
                var intro = $"Hearthstone Access for Windows, {KitVersion()}.\n\nThis is an unofficial version of Hearthstone Access, the screen reader mod for Hearthstone. It isn't made or supported by the Hearthstone Access team or by Blizzard.\n\nInstall Hearthstone Access now? Hearthstone needs to be closed first.";
                var answer = Ui.Ask(intro, "Install", "More Options", ItemQuit);
                if (answer == "Install") choice = ItemInstall;
                else if (answer == "More Options") choice = Ui.Choose(new[] { ItemInstall, ItemReadMe }, "What would you like to do?", "Choose", ItemQuit);
                else return;
            }

            switch (choice)
            {
                case ItemInstall:
                case ItemRepair:
                    InstallNow(status.Installed, updating: choice == ItemRepair && UpdateHere(status));
                    break;
                case ItemRemove:
                    Remove();
                    break;
                case ItemPhrases:
                    if (s_gameFolder != null) new PhraseEditor(s_gameFolder, KitDir).Run();
                    break;
                case ItemCheck:
                    Check(status);
                    break;
                case ItemReadMe:
                    Open("notepad.exe", ReadMe);
                    break;
            }
        }

        private static string Describe(Status status)
        {
            if (status.GameUpdated) return "Hearthstone has been updated, and Hearthstone Access couldn't get ready for it on its own. Choose Repair Hearthstone Access.";
            return status.From != null ? $"Hearthstone Access is installed: {status.From}." : "Hearthstone Access is installed.";
        }

        // This app has a newer version than the one installed
        private static bool UpdateHere(Status status)
        {
            if (status.GameUpdated || status.From == null) return false;
            var mine = Updater.Number(KitLabel);
            var installed = Updater.Number(status.From);
            return mine != null && installed != null && mine > installed;
        }

        // The installed version is newer than this app's
        private static bool OlderThanInstalled(Status status)
        {
            if (status.From == null) return false;
            var mine = Updater.Number(KitLabel);
            var installed = Updater.Number(status.From);
            return mine != null && installed != null && mine < installed;
        }

        private static string Offer(Release release, string installedLabel)
        {
            var have = (installedLabel ?? KitLabel).Replace("Hearthstone Access ", "");
            var notes = release.Notes != "" ? "\n\nWhat's new:\n" + release.Notes : "";
            return $"Hearthstone Access Rewrite {release.Version} is available. You have {have}.{notes}";
        }

        private static string ReadGameFolder()
        {
            var status = Ui.Wait("Checking Hearthstone Access", () => ReadStatus(RunScript("status").Lines));
            if (status.NotFound)
            {
                Ui.Message("Hearthstone wasn't found. Install it with Battle.net first, then open Hearthstone Access again.");
                return null;
            }
            return s_gameFolder;
        }

        // ---------- installing and removing ----------

        private static bool InstallNow(bool wasInstalled, bool updating)
        {
            if (!EnsureGameClosed())
            {
                return false;
            }
            var what = updating ? "Updating Hearthstone Access" : wasInstalled ? "Repairing Hearthstone Access" : "Installing Hearthstone Access";
            var result = Ui.Wait(what, () => RunScript("install"));
            var done = result.Lines.LastOrDefault(l => l.StartsWith("Done: "));
            if (result.ExitCode == 0 && done != null)
            {
                Ui.Message(updating ? $"Hearthstone Access is updated: {KitLabel}." : done.Substring("Done: ".Length));
                return true;
            }
            ShowFailure(result, updating ? "Hearthstone Access couldn't be updated" : wasInstalled ? "Hearthstone Access couldn't be repaired" : "Hearthstone Access couldn't be installed");
            return false;
        }

        private static void Remove()
        {
            var answer = Ui.Ask("Remove Hearthstone Access? This puts Hearthstone's original game file back, removes everything it added and turns off the background helper. Your Hearthstone Access settings are kept.", "Remove", "Cancel");
            if (answer != "Remove" || !EnsureGameClosed())
            {
                return;
            }
            var result = Ui.Wait("Removing Hearthstone Access", () => RunScript("remove"));
            if (result.ExitCode == 0 && result.Lines.Any(l => l.StartsWith("Done:")))
            {
                Ui.Message("Hearthstone Access is removed, and Hearthstone is back to normal.");
            }
            else
            {
                ShowFailure(result, "Hearthstone Access couldn't be removed");
            }
        }

        // The script's "Not done: ..." reason, with a way to the log
        private static void ShowFailure(ScriptResult result, string heading)
        {
            var reason = result.Lines.LastOrDefault(l => l.StartsWith("Not done: "));
            var text = reason != null
                ? $"{heading}: {reason.Substring("Not done: ".Length)}"
                : $"{heading}. {string.Join(" ", result.Lines.Where(l => l.Trim() != "").Reverse().Take(3).Reverse())}".Trim();
            var log = s_gameFolder != null ? Path.Combine(s_gameFolder, "Accessibility", "HearthstoneAccess", "install.log") : null;
            if (log != null && File.Exists(log))
            {
                if (Ui.Ask(text, "OK", "Open Log") == "Open Log")
                {
                    Open("notepad.exe", log);
                }
            }
            else
            {
                Ui.Message(text);
            }
        }

        private static bool EnsureGameClosed()
        {
            while (GameRunning())
            {
                if (Ui.Ask("Hearthstone is running. Quit Hearthstone, then choose Try Again.", "Try Again", "Cancel") != "Try Again")
                {
                    return false;
                }
            }
            return true;
        }

        private static bool GameRunning() => Process.GetProcessesByName("Hearthstone").Length > 0;

        // ---------- updates of Hearthstone Access ----------

        private static void Check(Status status)
        {
            var off = Updater.OffReason(KitDir, s_gameFolder);
            if (off != null)
            {
                Ui.Message(off);
                return;
            }
            Release release = null;
            try
            {
                release = Ui.Wait("Checking for a newer version", () => Updater.Fetch(Updater.Repo(KitDir), status.From ?? KitLabel));
            }
            catch
            {
            }
            var have = (status.From ?? KitLabel).Replace("Hearthstone Access ", "");
            if (release == null)
            {
                Ui.Message("Couldn't check for a newer version. Check your internet connection and try again.");
            }
            else if (!release.Newer)
            {
                Ui.Message($"You have the newest version of Hearthstone Access ({have}).");
            }
            else if (Ui.Ask(Offer(release, status.From) + "\n\nDownload and install it now? It takes a minute. Hearthstone needs to be closed first.", "Update", "Not Now") == "Update")
            {
                DownloadAndUpdate(release, false);
            }
        }

        // From the mod options in the game: Hearthstone is running
        private static void CheckFromGame()
        {
            s_gameFolder = GameFolderFromAppDir() ?? s_gameFolder;
            var installedFile = s_gameFolder != null ? Path.Combine(s_gameFolder, "Accessibility", "mod", "installed-from.txt") : null;
            string installed = null;
            try
            {
                if (installedFile != null && File.Exists(installedFile)) installed = File.ReadAllText(installedFile).Trim();
            }
            catch
            {
            }
            var off = Updater.OffReason(KitDir, s_gameFolder);
            if (off != null)
            {
                Ui.Message(off);
                BackToGame();
                return;
            }
            Release release = null;
            try
            {
                release = Ui.Wait("Checking for a newer version", () => Updater.Fetch(Updater.Repo(KitDir), installed ?? KitLabel));
            }
            catch
            {
            }
            var have = (installed ?? KitLabel).Replace("Hearthstone Access ", "");
            if (release == null)
            {
                Ui.Message("Couldn't check for a newer version. Check your internet connection and try again.");
            }
            else if (!release.Newer)
            {
                Ui.Message($"You have the newest version of Hearthstone Access ({have}).");
            }
            else if (Ui.Ask(Offer(release, installed) + "\n\nUpdate now? It downloads the update, closes Hearthstone, installs it and starts Hearthstone again. It takes a minute or two.", "Update", "Not Now") == "Update")
            {
                DownloadAndUpdate(release, true);
                if (GameRunning()) BackToGame();
                return;
            }
            BackToGame();
        }

        // Downloads the release, then the new app installs it (it's the one with the new files). fromGame: Hearthstone
        // is closed once the download is ready and started again after.
        private static void DownloadAndUpdate(Release release, bool fromGame, bool fresh = false)
        {
            string exe;
            try
            {
                exe = Ui.Wait($"Downloading Hearthstone Access {release.Version}", () => Updater.Download(release));
            }
            catch (Exception e)
            {
                Ui.Message($"Couldn't download Hearthstone Access {release.Version}. {e.Message} Check your internet connection and try again, or download it from the project's release page: {release.Page}");
                return;
            }
            if (fromGame)
            {
                if (!Ui.Wait("Closing Hearthstone to install the update", QuitGame))
                {
                    Ui.Message("Hearthstone didn't close, so the update isn't installed yet. Quit Hearthstone, then open the Hearthstone Access app and choose Update.");
                    return;
                }
            }
            else if (!EnsureGameClosed())
            {
                return;
            }
            try
            {
                AppLog.Write($"starting the new app to install it: {exe}");
                var info = new ProcessStartInfo(exe, fromGame ? "update restart" : fresh ? "update fresh" : "update") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) };
                // The new app runs from the download folder: tell it where the game is, so its log goes to app.log
                // next to this one (13 December 2026: its steps were missing from the log)
                var gameFolder = s_gameFolder ?? GameFolderFromAppDir();
                if (gameFolder != null) info.EnvironmentVariables["HSA_GAME_FOLDER"] = gameFolder;
                Process.Start(info);
            }
            catch (Exception e)
            {
                Ui.Message($"Couldn't open the new Hearthstone Access app: {e.Message}");
            }
        }

        // Asks Hearthstone to close, as closing its window does; if it's still there after 10 seconds, ends it (the
        // player chose Update, and the game keeps nothing on this PC that ending it loses: a match in progress
        // reconnects). True once it's gone. (Player, 14 December 2026: "the game doesn't close properly"; the 13
        // December log: 31 seconds of asking, then "Hearthstone didn't close".)
        private static bool QuitGame()
        {
            AppLog.Write("asking Hearthstone to close");
            // The mod closes the game its own way when it sees this file (checked once a second), as on the Mac
            string request = null;
            var gameFolder = s_gameFolder ?? GameFolderFromAppDir();
            if (gameFolder != null)
            {
                try
                {
                    request = Path.Combine(gameFolder, "Accessibility", ".quit-game-request");
                    File.WriteAllText(request, "");
                }
                catch (Exception e)
                {
                    AppLog.Write("couldn't leave the quit request: " + e.Message);
                    request = null;
                }
            }
            foreach (var p in Process.GetProcessesByName("Hearthstone"))
            {
                try { p.CloseMainWindow(); } catch { }
            }
            bool closed = WaitForGameToClose(10);
            if (request != null) { try { File.Delete(request); } catch { } }
            if (closed) return true;
            AppLog.Write("Hearthstone didn't close in 10 seconds; ending it");
            foreach (var p in Process.GetProcessesByName("Hearthstone"))
            {
                try { p.Kill(); } catch (Exception e) { AppLog.Write("couldn't end Hearthstone: " + e.Message); }
            }
            if (WaitForGameToClose(15)) return true;
            AppLog.Write("Hearthstone is still running");
            return false;
        }

        private static bool WaitForGameToClose(int seconds)
        {
            for (int i = 0; i < seconds * 4; i++)
            {
                if (!GameRunning()) return true;
                System.Threading.Thread.Sleep(250);
            }
            return !GameRunning();
        }

        // Starts Hearthstone through Battle.net, as pressing Play does (so it signs in)
        private static void StartGame()
        {
            var candidates = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Battle.net", "Battle.net.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Battle.net", "Battle.net.exe"),
            };
            try
            {
                var bnet = candidates.FirstOrDefault(File.Exists);
                if (bnet != null) Process.Start(bnet, "--exec=\"launch WTCG\"");
                else Process.Start("battlenet://WTCG");
            }
            catch
            {
                Ui.Message("Start Hearthstone from Battle.net as usual.");
            }
        }

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr window);

        // Back to the game, when it's running (after the editor or a check opened from the mod options)
        private static void BackToGame()
        {
            try
            {
                var game = Process.GetProcessesByName("Hearthstone").FirstOrDefault();
                if (game != null && game.MainWindowHandle != IntPtr.Zero) SetForegroundWindow(game.MainWindowHandle);
            }
            catch
            {
            }
        }

        // ---------- the script ----------

        private sealed class ScriptResult
        {
            public int ExitCode;
            public List<string> Lines = new List<string>();
        }

        private static ScriptResult RunScript(string command)
        {
            var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
            var powershell = Path.Combine(system, @"WindowsPowerShell\v1.0\powershell.exe");
            if (!File.Exists(powershell))
            {
                powershell = "powershell.exe";
            }
            var info = new ProcessStartInfo(powershell, $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{Script}\" {command}")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = KitDir,
            };
            var result = new ScriptResult();
            AppLog.Write($"running hsa-windows.ps1 {command} from {KitDir}");
            using (var process = Process.Start(info))
            {
                var output = process.StandardOutput.ReadToEndAsync();
                var errors = process.StandardError.ReadToEndAsync();
                // 15 minutes at most: a script that never ends mustn't leave the app waiting for good
                if (!process.WaitForExit(15 * 60 * 1000))
                {
                    AppLog.Write($"hsa-windows.ps1 {command} didn't finish in 15 minutes; stopped");
                    try { process.Kill(); } catch { }
                    result.ExitCode = 1;
                    result.Lines.Add("Not done: it didn't finish within 15 minutes, so it was stopped.");
                    return result;
                }
                result.ExitCode = process.ExitCode;
                // The output ends when the script does, unless something it started keeps it open: wait 10 seconds at most
                if (output.Wait(10000)) result.Lines.AddRange(Split(output.Result));
                if (errors.Wait(10000)) result.Lines.AddRange(Split(errors.Result));
            }
            AppLog.Write($"hsa-windows.ps1 {command} finished (exit {result.ExitCode}): {string.Join(" | ", result.Lines)}");
            return result;
        }

        private static IEnumerable<string> Split(string text) =>
            (text ?? "").Replace("\r", "").Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0);

        private static string Value(IEnumerable<string> lines, string prefix)
        {
            var line = lines.FirstOrDefault(l => l.StartsWith(prefix));
            return line == null ? null : line.Substring(prefix.Length).Trim();
        }

        private static void Open(string program, string file)
        {
            try
            {
                Process.Start(program, "\"" + file + "\"");
            }
            catch (Exception e)
            {
                Ui.Message($"Couldn't open {file}: {e.Message}");
            }
        }
    }
}
