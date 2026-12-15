using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Rewrite addition (6 December 2026, player request: "an option to upload your game logs to the github, so you can
    // view over them and find bugs"). The log can be sent to the project's public Issues page from the mod options
    // (LogReport), so it never holds other people's names, chat, or what was typed. Every line is cleaned as it's
    // written (ModLog.Write), and again when it's sent:
    //   names: the player's own ([you]), friends' ([friend]: BattleTag and real name), friend requests, recent and
    //     nearby players, and every person in the current game ([player]: opponents, a Duos partner, the Battlegrounds
    //     lobby). They're gathered from the game once a second, and right before a spoken line is written
    //     (ModLog.Speech). A word shaped like a BattleTag (Name#1234) is replaced even when it isn't known. In Chinese,
    //     Japanese, Korean and Thai text a name counts as a word next to letters of those scripts too
    //     (LogText.ReplaceNames).
    //   chat: each message is registered before it's said (ClassicPopups.ReadWhisper), and becomes [chat message].
    //   typing: while a text box has the focus, and for a second after, what's said and the debug lines aren't
    //     written ([said while typing]). The echo says each character, so a chat message would be spelled out.
    //   the home folder's path (it holds the computer's user name) becomes ~.
    // Every log file starts with Marker, and each session's start line follows one, so LogReport sends only lines
    // written this way. The log an older version wrote is kept whole as "HearthstoneAccess (older version).log" the
    // first time (ModLog.Open), and never sent.
    internal static class LogPrivacy
    {
        internal const string Marker = "Log privacy: other people's names, chat messages and typed text are left out of this log";

        // The names by first character (LogText.Index). Replaced as a whole when a name is added, so the log can read
        // it from any thread.
        private static volatile Dictionary<char, LogText.Name[]> s_index = new Dictionary<char, LogText.Name[]>();
        private static readonly Dictionary<string, string> s_labels = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly object s_lock = new object();

        private static volatile bool s_typing;
        private static float s_typingUntil;
        private static float s_nextGather;
        private static bool s_gatherFailed;

        private static string s_home;
        private static bool s_homeLooked;

        // Audit fix (9 December 2026): the names are also gathered right before a spoken line is written (BeforeSpeech,
        // at most once a frame). Gathered only once a second, a name said in the same second the game first had it (a new
        // opponent's, a Battlegrounds lobby's, a spectator invite's) was written as it was, and a report sent in a later
        // session, when the game no longer lists that person, sent it. The frame they were last gathered in (-1: not yet).
        private static int s_gatheredFrame = -1;

        // Every frame (AccessBehaviour.Frame): whether a text box has the focus, and once a second the names
        internal static void Frame(float now)
        {
            // The same check the key routing makes each frame (never throws)
            bool typing = Game.GameBinding.IsTextInputActive();
            if (typing)
            {
                s_typingUntil = now + 1f;
            }
            s_typing = typing || now < s_typingUntil;

            if (now < s_nextGather)
            {
                return;
            }
            s_nextGather = now + 1f;
            TryGather();
        }

        // Right before a spoken line is written (ModLog.Speech, on the game's thread): the names, at most once a frame,
        // from the first gather on (Frame makes it)
        internal static void BeforeSpeech()
        {
            if (s_gatheredFrame >= 0 && s_gatheredFrame != UnityEngine.Time.frameCount)
            {
                TryGather();
            }
        }

        // On the game's thread only (Frame, BeforeSpeech)
        private static void TryGather()
        {
            s_gatheredFrame = UnityEngine.Time.frameCount;
            try
            {
                Gather();
            }
            catch (Exception e)
            {
                if (!s_gatherFailed)
                {
                    s_gatherFailed = true;
                    ModLog.Error("log privacy: couldn't gather the names to leave out: " + e.Message);
                }
            }
        }

        // A chat message about to be said (and the whole sentence saying it)
        internal static void HideChat(string message, string sentence)
        {
            var found = new List<LogText.Name>();
            Note(found, sentence, "[chat message]", 3);
            Note(found, message, "[chat message]", 3);
            Add(found);
        }

        // As a line is written: names, chat, and while typing, what's said
        internal static string Clean(string level, string text)
        {
            if (s_typing && (level == "SAY " || level == "SAY!" || level == "DBG "))
            {
                return "[said while typing]";
            }
            return CleanNames(text);
        }

        internal static string CleanNames(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }
            try
            {
                text = LogText.ReplaceNames(text, s_index);
                text = LogText.ReplaceBattleTags(text, "[player]");
                return LogText.ReplaceFolder(text, Home(), "~");
            }
            catch (Exception)
            {
                // Privacy first: a line that couldn't be checked isn't written
                return "[left out: names couldn't be checked]";
            }
        }

        private static string Home()
        {
            if (!s_homeLooked)
            {
                s_homeLooked = true;
                try
                {
                    var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    if (string.IsNullOrEmpty(home))
                    {
                        home = Environment.GetEnvironmentVariable("HOME");
                    }
                    home = home?.TrimEnd('/', '\\');
                    // Not a root folder ("/" or "C:"), which would turn every path into ~
                    if (!string.IsNullOrEmpty(home) && home.Length > 3)
                    {
                        s_home = home;
                    }
                }
                catch (Exception)
                {
                    // No home folder: nothing to replace
                }
            }
            return s_home;
        }

        // The names the game knows now. Read from the managers' own instances (s_instance), never through Get(), which
        // would create a manager before the game does.
        private static void Gather()
        {
            var found = new List<LogText.Name>();
            var presence = Accessibility.ClassicGame.StaticField<BnetPresenceMgr>(typeof(BnetPresenceMgr), "s_instance");
            NotePlayer(found, presence?.GetMyPlayer(), "[you]");
            var friends = Accessibility.ClassicGame.StaticField<BnetFriendMgr>(typeof(BnetFriendMgr), "s_instance");
            if (friends != null)
            {
                var list = friends.GetFriends();
                if (list != null)
                {
                    foreach (var friend in list)
                    {
                        NotePlayer(found, friend, "[friend]");
                    }
                }
                var invites = friends.GetReceivedInvites();
                if (invites != null)
                {
                    foreach (var invite in invites)
                    {
                        Note(found, invite?.GetTargetName(), "[player]", 2);
                    }
                }
            }
            var recent = Accessibility.ClassicGame.StaticField<BnetRecentPlayerMgr>(typeof(BnetRecentPlayerMgr), "s_instance")?.GetRecentPlayers();
            if (recent != null)
            {
                foreach (var player in recent)
                {
                    NotePlayer(found, player, "[player]");
                }
            }
            var nearby = Accessibility.ClassicGame.StaticField<BnetNearbyPlayerMgr>(typeof(BnetNearbyPlayerMgr), "s_instance")?.GetNearbyPlayers();
            if (nearby != null)
            {
                foreach (var player in nearby)
                {
                    NotePlayer(found, player, "[player]");
                }
            }
            // In a game: people's Battle.net names. Not the names on their banners (Player.GetName): some brawls and
            // bosses put a card's or hero's name there, and the computer's opponents have made-up names.
            var game = GameState.Get();
            if (game != null)
            {
                var players = game.GetPlayerMap();
                if (players != null)
                {
                    foreach (var player in players.Values)
                    {
                        if (player != null && player.IsHuman())
                        {
                            NotePlayer(found, player.GetBnetPlayer(), player.IsLocalUser() ? "[you]" : "[player]");
                        }
                    }
                }
                // The Battlegrounds lobby (the leaderboard's names)
                var lobby = game.GetPlayerInfoMap();
                if (lobby != null)
                {
                    string hidden = GameStrings.Get("GAMEPLAY_HIDDEN_PLAYER_NAME");
                    foreach (var info in lobby.Values)
                    {
                        var name = info?.GetName();
                        // Not "Player 3", the game's stand-in before the name is known, nor its word for a hidden name
                        if (name != null && name != hidden && !Regex.IsMatch(name, @"^Player \d+$"))
                        {
                            Note(found, name, "[player]", 2);
                        }
                    }
                }
            }
            Add(found);
        }

        private static void NotePlayer(List<LogText.Name> found, BnetPlayer player, string label)
        {
            if (player == null)
            {
                return;
            }
            // (GetBestName is one of these, or for the player's own the game's word for a hidden name)
            Note(found, player.GetBattleTag()?.GetName(), label, 2);
            Note(found, player.GetFullName(), label, 2);
        }

        private static void Note(List<LogText.Name> found, string text, string label, int minimum)
        {
            text = text?.Trim();
            if (string.IsNullOrEmpty(text) || text.Length < minimum)
            {
                return;
            }
            lock (s_lock)
            {
                if (s_labels.ContainsKey(text))
                {
                    return;
                }
            }
            found.Add(new LogText.Name { Text = text, Label = label });
        }

        // New names: the lists are rebuilt and swapped in whole (the first label a name gets stays)
        private static void Add(List<LogText.Name> found)
        {
            if (found.Count == 0)
            {
                return;
            }
            lock (s_lock)
            {
                bool added = false;
                foreach (var name in found)
                {
                    if (!s_labels.ContainsKey(name.Text))
                    {
                        s_labels[name.Text] = name.Label;
                        added = true;
                    }
                }
                if (!added)
                {
                    return;
                }
                s_index = LogText.Index(s_labels);
            }
        }
    }
}
