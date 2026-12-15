using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;

// Stand-ins for the parts of the old mod (Hearthstone Access build 54) that the ported match code uses but that
// live outside a match, or that the old mod added to the game itself. The ported files in this folder are the old
// mod's own code, so the match sounds and behaves exactly as it did; only these pieces are new.
namespace Accessibility
{
    // The old mod's speech backend for the Mac, forwarded to the rewrite's copy of it
    internal static class MacSpeech
    {
        internal static string GetHearthstoneRoot() => HearthstoneAccess.Paths.GameRoot;

        internal static bool Output(string text, bool interrupt)
        {
            HearthstoneAccess.ModLog.Speech(text, interrupt);
            return HearthstoneAccess.Platform.MacSpeech.Output(text, interrupt);
        }

        internal static void Load() => HearthstoneAccess.Platform.MacSpeech.Load();

        // The speech options in build 54's mod options (F3)
        internal static string DescribeSpeech() => HearthstoneAccess.Platform.MacSpeech.DescribeSpeech();

        internal static void SwitchVoice() => HearthstoneAccess.Platform.MacSpeech.SwitchVoice();

        internal static bool SpeedChangesSystemVoice() => HearthstoneAccess.Platform.MacSpeech.SpeedChangesSystemVoice();

        internal static void ChangeSpeechSpeed(int direction) => HearthstoneAccess.Platform.MacSpeech.ChangeSpeechSpeed(direction);

        internal static bool Spawn(string path, params string[] args) => HearthstoneAccess.Platform.MacSpeech.Spawn(path, args);

        internal static void Unload() => HearthstoneAccess.Platform.MacSpeech.Unload();

        internal static bool IsUsingSystemVoice() => HearthstoneAccess.Platform.MacSpeech.IsUsingSystemVoice();

        internal static void Interrupt() => HearthstoneAccess.Platform.MacSpeech.Interrupt();
    }

    // The player's own wording (macos-phrases.txt), with the game's formatter for language rules
    internal static class MacPhrases
    {
        internal static string ApplySwaps(string text) => HearthstoneAccess.Platform.Phrases.ApplySwaps(text);

        internal static bool TryGet(string key, out string result)
        {
            result = null;
            var text = HearthstoneAccess.Platform.Phrases.Lookup(key);
            if (text == null)
            {
                return false;
            }
            try
            {
                result = GameStrings.ParseLanguageRules(text);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal static bool TryFormat(string key, object[] args, out string result)
        {
            result = null;
            var text = HearthstoneAccess.Platform.Phrases.Lookup(key);
            if (text == null)
            {
                return false;
            }
            try
            {
                result = GameStrings.FormatLocalizedString(text, args);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal static bool TryFormatPlurals(string key, GameStrings.PluralNumber[] pluralNumbers, object[] args, out string result)
        {
            result = null;
            var text = HearthstoneAccess.Platform.Phrases.Lookup(key);
            if (text == null)
            {
                return false;
            }
            try
            {
                result = GameStrings.FormatLocalizedStringWithPlurals(text, pluralNumbers, args);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    // The old mod loaded ACCESSIBILITY.txt as a game string category; here it comes from the rewrite's catalog
    internal static class DefaultGameStrings
    {
        // True when the rewrite's catalog has this message (build 54 checked GameStrings, where its catalog was loaded)
        internal static bool Has(string key) => Raw(key) != null;

        // Rewrite fix (24 November 2026): build 54 used these messages, but Hearthstone Access's catalog never had
        // them, so the key itself was spoken (choosing an adventure chapter said "ACCESSIBILITY_SCREEN_CHOOSE_CHAPTER_TITLE").
        // English text in the catalog's style; a catalog or the player's phrases still win.
        private static readonly Dictionary<string, string> s_missingFromCatalog = new Dictionary<string, string>
        {
            { "ACCESSIBILITY_SCREEN_CHOOSE_CHAPTER_TITLE", "Choose a chapter" },
            { "ACCESSIBILITY_MODES_TAVERN", "Tavern" },
            { "ACCESSIBILITY_ACHIEVEMENT_VIEW_COMPLETED", "Completed" },
        };

        private static string Raw(string key)
        {
            var text = HearthstoneAccess.Core.Text.Raw(key);
            if (text == null && key != null)
            {
                s_missingFromCatalog.TryGetValue(key, out text);
            }
            return text;
        }

        internal static string Get(string key)
        {
            var text = Raw(key);
            if (text == null)
            {
                return key;
            }
            try
            {
                return GameStrings.ParseLanguageRules(text);
            }
            catch (Exception)
            {
                return text;
            }
        }

        internal static string Format(string key, params object[] args)
        {
            var text = Raw(key);
            if (text == null)
            {
                return key;
            }
            return GameStrings.FormatLocalizedString(text, args);
        }

        internal static string FormatPlurals(string key, GameStrings.PluralNumber[] pluralNumbers, params object[] args)
        {
            var text = Raw(key);
            if (text == null)
            {
                return key;
            }
            return GameStrings.FormatLocalizedStringWithPlurals(text, pluralNumbers, args);
        }
    }

    // The old mod's settings that lived in the game's options (accessibilityGameSpeed=... in options.txt). The
    // clean game doesn't know these keys, so they're read from options.txt once, then kept in the rewrite's own file.
    internal static class HsaOptions
    {
        private static Dictionary<string, string> s_values;

        private static string FilePath => Path.Combine(HearthstoneAccess.Paths.ModFolder, "classic-options.txt");

        private static readonly Dictionary<string, string> s_optionsTxtKeys = new Dictionary<string, string>
        {
            { "ACCESSIBILITY_GAME_SPEED", "accessibilityGameSpeed" },
            { "ACCESSIBILITY_BACKGROUND_SPEECH", "accessibilityBackgroundSpeech" },
            { "ACCESSIBILITY_SAVE_BATTLE_LOGS", "accessibilitySaveBattleLogs" },
            { "ACCESSIBILITY_AUTO_ATTACK_SPEED", "accessibilityAutoAttackSpeed" },
            { "ACCESSIBILITY_BATTLEGROUNDS_NARRATE_ATTACKS", "accessibilityBattlegroundsNarrateAttacks" },
        };

        private static void Load()
        {
            if (s_values != null)
            {
                return;
            }
            s_values = new Dictionary<string, string>();
            try
            {
                if (File.Exists(FilePath))
                {
                    foreach (var line in File.ReadAllLines(FilePath))
                    {
                        int eq = line.IndexOf('=');
                        if (eq > 0)
                        {
                            s_values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                        }
                    }
                    return;
                }
                // First run: carry over the old mod's values from the game's options file
                var optionsTxt = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Library/Preferences/Blizzard/Hearthstone/options.txt");
                if (File.Exists(optionsTxt))
                {
                    var old = new Dictionary<string, string>();
                    foreach (var line in File.ReadAllLines(optionsTxt))
                    {
                        int eq = line.IndexOf('=');
                        if (eq > 0)
                        {
                            old[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                        }
                    }
                    foreach (var pair in s_optionsTxtKeys)
                    {
                        if (old.TryGetValue(pair.Value, out var v))
                        {
                            s_values[pair.Key] = v;
                        }
                    }
                    Save();
                    HearthstoneAccess.ModLog.Info($"classic options carried over from options.txt: {s_values.Count}");
                }
            }
            catch (Exception e)
            {
                HearthstoneAccess.ModLog.Error("classic options: " + e.Message);
            }
        }

        private static void Save()
        {
            try
            {
                Directory.CreateDirectory(HearthstoneAccess.Paths.ModFolder);
                var lines = new List<string>();
                foreach (var pair in s_values)
                {
                    lines.Add(pair.Key + "=" + pair.Value);
                }
                File.WriteAllText(FilePath, string.Join("\n", lines.ToArray()) + "\n");
            }
            catch (Exception e)
            {
                HearthstoneAccess.ModLog.Error("classic options save: " + e.Message);
            }
        }

        internal static bool GetBool(string key, bool defaultValue)
        {
            Load();
            return s_values.TryGetValue(key, out var v) && bool.TryParse(v, out var b) ? b : defaultValue;
        }

        internal static int GetInt(string key, int defaultValue)
        {
            Load();
            return s_values.TryGetValue(key, out var v) && int.TryParse(v, out var i) ? i : defaultValue;
        }

        internal static float GetFloat(string key, float defaultValue)
        {
            Load();
            return s_values.TryGetValue(key, out var v) && float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : defaultValue;
        }

        internal static void Set(string key, object value)
        {
            Load();
            s_values[key] = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
            Save();
        }
    }

    // Build 54's add-on interface (MacAddOns.cs). Add-ons are rebuilt against the rewrite (rewrite/AddOn) and loaded from
    // Accessibility/HearthstoneAccess/addons; build 54's own add-on (in Accessibility/addons) only works with build 54.
    // Public, so add-ons can override its methods (internal ones can't be overridden from another file)
    public abstract class MacAddOn
    {
        // A choice was sent ("sent") or the server processed one ("processed")
        public virtual void OnChoiceMade(Network.EntityChoices choices, int playerId, List<int> picked, string from) { }
        // An entity is about to be hidden (it's going back into a deck, say); zone is where it's going
        public virtual void OnEntityHidden(Entity entity, int zone) { }
        public virtual void OnWhisper(Blizzard.GameService.SDK.Client.Integration.BnetWhisper whisper) { }
        // At the end of every power task list the mod describes
        public virtual void OnTaskListEnded(PowerTaskList taskList) { }
        // A card was played (the source of a play block)
        public virtual void OnCardPlayed(Entity entity) { }
        // At the start of each turn of a game
        public virtual void OnTurnStarted() { }
        // Keys during a game, after the mod's own keys: true if the add-on used the key
        public virtual bool HandleGameplayKey() { return false; }
        // Keys on the end-of-game screen: true if used
        public virtual bool HandleEndGameKey() { return false; }
        // Added to the end-of-game screen's help
        public virtual string EndGameHelp() { return null; }
        // Every frame, before the mod's own keys that work everywhere: true if the add-on used the frame's keys
        public virtual bool HandleGlobalInput() { return false; }
        public virtual void AddFriendOptions(FriendListFrame frame, AccessibleMenu menu, FriendListFriendFrame friend) { }
        // Lines added to a Battlegrounds leaderboard entry
        public virtual void AddLeaderboardLines(Entity hero, List<string> lines) { }
        // Enter on a Battlegrounds leaderboard entry: a menu to show, or null
        public virtual AccessibleMenu LeaderboardMenu(AccessibleComponent parent, List<Entity> heroes, Action back) { return null; }
    }

    internal static class MacAddOns
    {
        private static readonly List<MacAddOn> s_addOns = new List<MacAddOn>();
        private static bool s_loaded;

        internal static int Count => s_addOns.Count;

        // Loads every add-on in Accessibility/HearthstoneAccess/addons (once)
        internal static void Load()
        {
            if (s_loaded)
            {
                return;
            }
            s_loaded = true;
            var folder = System.IO.Path.Combine(HearthstoneAccess.Paths.ModFolder, "addons");
            if (!System.IO.Directory.Exists(folder))
            {
                return;
            }
            foreach (var file in System.IO.Directory.GetFiles(folder, "*.dll"))
            {
                try
                {
                    var assembly = System.Reflection.Assembly.LoadFrom(file);
                    foreach (var type in assembly.GetTypes())
                    {
                        if (!type.IsAbstract && typeof(MacAddOn).IsAssignableFrom(type))
                        {
                            s_addOns.Add((MacAddOn)Activator.CreateInstance(type, true));
                            HearthstoneAccess.ModLog.Important($"add-on loaded: {type.FullName} from {System.IO.Path.GetFileName(file)}");
                        }
                    }
                }
                catch (Exception e)
                {
                    HearthstoneAccess.ModLog.Error($"add-on {System.IO.Path.GetFileName(file)} couldn't load: {e}");
                }
            }
        }

        private static void Failed(MacAddOn addOn, string what, Exception e) =>
            HearthstoneAccess.ModLog.Error($"add-on {addOn.GetType().Name}.{what} failed: {e}");

        // Calls every add-on, catching what they throw
        internal static void Each(string what, Action<MacAddOn> action)
        {
            foreach (var addOn in s_addOns)
            {
                try
                {
                    action(addOn);
                }
                catch (Exception e)
                {
                    Failed(addOn, what, e);
                }
            }
        }

        // True as soon as one add-on returns true
        internal static bool Any(string what, Func<MacAddOn, bool> check)
        {
            foreach (var addOn in s_addOns)
            {
                try
                {
                    if (check(addOn))
                    {
                        return true;
                    }
                }
                catch (Exception e)
                {
                    Failed(addOn, what, e);
                }
            }
            return false;
        }

        // The first non-null answer
        internal static T First<T>(string what, Func<MacAddOn, T> ask) where T : class
        {
            foreach (var addOn in s_addOns)
            {
                try
                {
                    var result = ask(addOn);
                    if (result != null)
                    {
                        return result;
                    }
                }
                catch (Exception e)
                {
                    Failed(addOn, what, e);
                }
            }
            return null;
        }
    }


    // What the old mod added to game classes, as extensions over the clean game (state the old mod kept in game
    // objects lives in weak tables here)
    internal static class ClassicGameExtensions
    {
        private sealed class Box<T> { public T Value; }

        private static readonly ConditionalWeakTable<PowerTaskList, Box<Action<PowerTaskList>>> s_completeCallbacks = new ConditionalWeakTable<PowerTaskList, Box<Action<PowerTaskList>>>();
        private static readonly ConditionalWeakTable<Entity, EntityDef> s_defBeforeHide = new ConditionalWeakTable<Entity, EntityDef>();

        internal static void SetGlobalCompleteCallback(this PowerTaskList taskList, Action<PowerTaskList> callback)
        {
            s_completeCallbacks.Remove(taskList);
            s_completeCallbacks.Add(taskList, new Box<Action<PowerTaskList>> { Value = callback });
        }

        internal static void FireCompleteEvent(this PowerTaskList taskList)
        {
            if (taskList != null && s_completeCallbacks.TryGetValue(taskList, out var box))
            {
                box.Value?.Invoke(taskList);
            }
        }

        internal static bool IsTradeBlock(this PowerTaskList taskList) => taskList.IsBlockType(PegasusGame.HistoryBlock.Type.DECK_ACTION);

        internal static IZone GetAccessibleZone(this Card card) => (IZone)BattlegroundsGameExtensions.GetVirtualZone(card) ?? ZoneAdapter.Of(card.GetZone());

        internal static void RememberDefBeforeHide(Entity entity)
        {
            try
            {
                s_defBeforeHide.Remove(entity);
                var def = entity.GetEntityDef();
                if (def != null)
                {
                    s_defBeforeHide.Add(entity, def);
                }
            }
            catch (Exception)
            {
                // Best effort, as in the old mod
            }
        }

        private static readonly System.Reflection.BindingFlags s_all = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;

        private static void Copy(Type type, string field, object from, object to, object value = null, bool useValue = false)
        {
            var f = type.GetField(field, s_all);
            if (f != null)
            {
                f.SetValue(to, useValue ? value : f.GetValue(from));
                return;
            }
            // In the clean game some of these are properties (EntityBase.m_cardId); build 54's patched file had fields
            var p = type.GetProperty(field, s_all);
            if (p == null || !p.CanWrite)
            {
                throw new MissingFieldException(type.Name, field);
            }
            p.SetValue(to, useValue ? value : p.GetValue(from, null), null);
        }

        // The old mod's Entity.CloneForAccessibility: a snapshot of an entity's tags and definition
        internal static Entity CloneForAccessibility(this Entity source)
        {
            var entity = new Entity();
            var def = source.GetEntityDef();
            if (def != null && !def.HasValidDisplayName() && s_defBeforeHide.TryGetValue(source, out var before))
            {
                def = before;
            }
            Copy(typeof(Entity), "m_duplicateForHistory", source, entity, true, true);
            Copy(typeof(Entity), "m_staticEntityDef", source, entity, def, true);
            Copy(typeof(Entity), "m_dynamicEntityDef", source, entity, null, true);
            Copy(typeof(Entity), "m_card", source, entity);
            Copy(typeof(EntityBase), "m_cardId", source, entity);
            entity.ReplaceTags(source.GetTags());
            Copy(typeof(Entity), "m_subCardIDs", source, entity);
            Copy(typeof(Entity), "m_loadState", source, entity);
            Copy(typeof(Entity), "m_displayedCreatorName", source, entity);
            Copy(typeof(Entity), "m_enchantmentCreatorCardIDForPortrait", source, entity);
            return entity;
        }
    }
}
