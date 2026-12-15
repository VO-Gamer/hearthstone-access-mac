using System;
using System.Collections.Generic;
using System.Reflection;
using Text = HearthstoneAccess.Core.Text;

namespace HearthstoneAccess
{
    // Install-time hooks (Patcher/Hooks.cs, Mod/hooks.txt): the patcher adds calls to
    // HearthstoneAccessBootstrap.CallPrefix/CallPostfix in the listed game methods. Here the mod plugs its handlers
    // into the bootstrap's Prefix/Postfix fields and dispatches by hook id. Every hook's installation (listed in the
    // bootstrap's Hooks constant) and first runs are logged; F2 reports them. A hook the game file doesn't have is
    // simply never called, so features stay usable without it.
    internal static class Hooks
    {
        // Prefix: return true to skip the game's original method
        private static readonly Dictionary<string, Func<object, object[], bool>> s_prefixes = new Dictionary<string, Func<object, object[], bool>>();
        private static readonly Dictionary<string, Action<object, object[], object>> s_postfixes = new Dictionary<string, Action<object, object[], object>>();
        private static readonly Dictionary<string, int> s_runs = new Dictionary<string, int>();
        private static readonly object s_lock = new object();
        private static string[] s_installed = new string[0];
        private static volatile bool s_connected;
        private static string s_problem;

        internal static IEnumerable<string> Installed => s_connected ? s_installed : Array.Empty<string>();

        // When the game last showed an error message on screen (spoken by the gameplay-error hook)
        internal static float LastGameErrorAt = -100f;

        internal static bool GameErrorJustSpoken => UnityEngine.Time.realtimeSinceStartup - LastGameErrorAt < 1f;

        // The mod's own handlers for the hooks in hooks.txt
        internal static void RegisterAll(Core.ISpeech speech)
        {
            Postfix("scene-next-mode", (instance, args, result) => ModLog.Info("game: next scene requested: " + args[0]));
            // The red error text the game shows in the middle of the screen ("Not enough mana", "Play rejected"...)
            Postfix("gameplay-error", (instance, args, result) =>
            {
                if (ClassicHooks.Active)
                {
                    // Exactly what the old mod did with the game's error messages
                    var text = args[0] as string;
                    // Build 54 (InputManager.OnOptionRejected): the game says "Too late! Your turn is over." for every
                    // move the server refuses; with time left on the turn clock, say what really happened
                    if (ClassicGaps.RejectedWhileTurnGoing && text == GameStrings.Get("GAMEPLAY_ERROR_PLAY_REJECTED"))
                    {
                        text = Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_NOT_ACCEPTED", "The game didn't accept that. Try again.");
                    }
                    ClassicGaps.RejectedWhileTurnGoing = false;
                    Accessibility.AccessibilityMgr.Output(Accessibility.AccessibleGameplay.Get(), text);
                    LastGameErrorAt = UnityEngine.Time.realtimeSinceStartup;
                    return;
                }
                var message = Game.GameBinding.CleanText(args[0] as string);
                if (!string.IsNullOrEmpty(message))
                {
                    LastGameErrorAt = UnityEngine.Time.realtimeSinceStartup;
                    speech.Say(message, true);
                }
            });
        }

        internal static bool IsInstalled(string id) => s_connected && Array.IndexOf(s_installed, id) >= 0;

        internal static int Runs(string id)
        {
            lock (s_lock)
            {
                return s_runs.TryGetValue(id, out var n) ? n : 0;
            }
        }

        internal static void Prefix(string id, Func<object, object[], bool> handler)
        {
            lock (s_lock)
            {
                s_prefixes[id] = handler;
            }
        }

        // The bootstrap's PrefixResult (bootstrap version 3): what a skipped non-void method returns
        private static FieldInfo s_prefixResult;

        // For a prefix handler: skip the game's method and have it return this value (of the method's return type).
        // Returns true, so a handler can end with "return Hooks.SkipWith(value);". Without the field (an older
        // bootstrap) the method still returns its type's default.
        internal static bool SkipWith(object value)
        {
            s_prefixResult?.SetValue(null, value);
            return true;
        }

        internal static bool CanSupplyResults => s_connected && s_prefixResult != null;

        internal static void Postfix(string id, Action<object, object[], object> handler)
        {
            lock (s_lock)
            {
                s_postfixes[id] = handler;
            }
        }

        internal static void Connect()
        {
            try
            {
                var boot = typeof(GameState).Assembly.GetType("HearthstoneAccessBootstrap");
                if (boot == null)
                {
                    s_problem = Text.Get("ACCESSIBILITY_REWRITE_SELFTEST_HOOKS_NO_BOOTSTRAP", "the game file has no bootstrap");
                    return;
                }
                var list = boot.GetField("Hooks", BindingFlags.Public | BindingFlags.Static)?.GetRawConstantValue() as string;
                s_installed = string.IsNullOrEmpty(list) ? new string[0] : list.Split(',');
                var prefixField = boot.GetField("Prefix", BindingFlags.Public | BindingFlags.Static);
                var postfixField = boot.GetField("Postfix", BindingFlags.Public | BindingFlags.Static);
                if (prefixField == null || postfixField == null)
                {
                    s_problem = Text.Get("ACCESSIBILITY_REWRITE_SELFTEST_HOOKS_OLD_BOOTSTRAP", "the game file's bootstrap is too old for hooks (reinstall the rewrite)");
                    ModLog.Info("hooks: " + s_problem);
                    return;
                }
                s_prefixResult = boot.GetField("PrefixResult", BindingFlags.Public | BindingFlags.Static);
                var prefixMethod = typeof(Hooks).GetMethod(nameof(OnPrefix), BindingFlags.NonPublic | BindingFlags.Static);
                var postfixMethod = typeof(Hooks).GetMethod(nameof(OnPostfix), BindingFlags.NonPublic | BindingFlags.Static);
                prefixField.SetValue(null, Delegate.CreateDelegate(prefixField.FieldType, prefixMethod));
                postfixField.SetValue(null, Delegate.CreateDelegate(postfixField.FieldType, postfixMethod));
                s_connected = true;
                ModLog.Important($"hooks connected: {s_installed.Length} installed ({string.Join(", ", s_installed)})");
            }
            catch (Exception e)
            {
                s_problem = Text.Get("ACCESSIBILITY_REWRITE_SELFTEST_HOOKS_COULDNT_CONNECT", "couldn't connect: {0}", e.Message);
                ModLog.Error("hooks: " + s_problem);
            }
        }

        private static T GetHandler<T>(Dictionary<string, T> handlers, string id, string counterId)
        {
            int n;
            T handler;
            lock (s_lock)
            {
                s_runs.TryGetValue(counterId, out n);
                s_runs[counterId] = ++n;
                handlers.TryGetValue(id, out handler);
            }
            if (n <= 3)
            {
                ModLog.Info($"hook {counterId} ran (run {n})");
            }
            return handler;
        }

        private static bool OnPrefix(string id, object instance, object[] args)
        {
            if (!s_connected)
            {
                return false;
            }
            var handler = GetHandler(s_prefixes, id, id + ":prefix");
            if (handler == null)
            {
                return false;
            }
            // A supplied result only ever reaches the method that's being skipped right now
            s_prefixResult?.SetValue(null, null);
            try
            {
                bool skip = handler(instance, args);
                if (!skip)
                {
                    s_prefixResult?.SetValue(null, null);
                }
                return skip;
            }
            catch (Exception e)
            {
                s_prefixResult?.SetValue(null, null);
                ModLog.Error($"hook {id} prefix failed: {e}");
                return false;
            }
        }

        private static void OnPostfix(string id, object instance, object[] args, object result)
        {
            if (!s_connected)
            {
                return;
            }
            var handler = GetHandler(s_postfixes, id, id);
            if (handler == null)
            {
                return;
            }
            try
            {
                handler(instance, args, result);
            }
            catch (Exception e)
            {
                ModLog.Error($"hook {id} postfix failed: {e}");
            }
        }

        internal static string Status()
        {
            if (!s_connected)
            {
                return Text.Get("ACCESSIBILITY_REWRITE_SELFTEST_HOOKS_UNAVAILABLE", "Hooks not available: {0}", s_problem ?? Text.Get("ACCESSIBILITY_REWRITE_SELFTEST_HOOKS_NOT_CONNECTED", "not connected"));
            }
            int ran = 0;
            foreach (var id in s_installed)
            {
                if (Runs(id) > 0 || Runs(id + ":prefix") > 0)
                {
                    ran++;
                }
            }
            return Text.Get("ACCESSIBILITY_REWRITE_SELFTEST_HOOKS", "{0} hooks installed, {1} have run", s_installed.Length, ran);
        }
    }
}
