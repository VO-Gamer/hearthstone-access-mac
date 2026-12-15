using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;
using HearthstoneAccess.Game;
using HearthstoneAccess.Platform;

namespace HearthstoneAccess.Screens
{
    // The main menu (hub) for the first milestone: pick a mode and one of your decks, and start a game the way the
    // deck picker's Play button does. Up/Down move, Enter starts (or changes the mode), Backspace cancels a search.
    internal sealed class PlayScreen : IScreen
    {
        private readonly ISpeech m_speech;
        private readonly Navigator m_nav;
        private readonly PendingActions m_pending;
        private GameBinding.PlayMode m_mode = GameBinding.PlayMode.PracticeExpert;
        private List<GameBinding.DeckInfo> m_decks = new List<GameBinding.DeckInfo>();
        private bool m_finding;
        private float m_nextRefresh;

        internal PlayScreen(ISpeech speech)
        {
            m_speech = speech;
            m_nav = new Navigator(speech, BuildGroups) { Mode = Navigator.Layout.Menu };
            m_pending = new PendingActions(speech, UnityClock.Instance)
            {
                Logged = (name, state, message) => ModLog.Info($"verify {name}: {state} {message}")
            };
        }

        public string Name => "play";

        public void Enter()
        {
            m_finding = GameBinding.IsFindingGame();
            Reload();
            m_nav.FocusGroup("play", speak: false);
            // Until build 54's menus are ported, the game's own deck pickers (where it returns after a match) get
            // this list too, set to that picker's mode
            string title = Text.Get("ACCESSIBILITY_REWRITE_MAIN_MENU", "Main menu");
            var scene = SceneMgr.Get()?.GetMode();
            if (scene == SceneMgr.Mode.ADVENTURE || scene == SceneMgr.Mode.TOURNAMENT)
            {
                m_mode = scene == SceneMgr.Mode.TOURNAMENT ? GameBinding.PlayMode.Casual : GameBinding.PlayMode.PracticeExpert;
                Reload();
                m_nav.FocusGroup("play", speak: false);
                title = Text.Get("ACCESSIBILITY_REWRITE_DECK_PICKER", "Choose a deck");
            }
            m_speech.Say(title + ". " + Row(), false);
        }

        public void Leave()
        {
            m_pending.Clear();
        }

        private void Reload()
        {
            try
            {
                m_decks = GameBinding.Decks();
            }
            catch (Exception e)
            {
                ModLog.Error("couldn't read decks: " + e.Message);
                m_decks = new List<GameBinding.DeckInfo>();
            }
            m_nav.Rebuild();
        }

        public void Tick(float now)
        {
            if (now >= m_nextRefresh)
            {
                m_nextRefresh = now + 1f;
                bool finding = GameBinding.IsFindingGame();
                if (finding != m_finding)
                {
                    m_finding = finding;
                    m_nav.Rebuild();
                }
                if (m_decks.Count == 0)
                {
                    Reload();
                }
            }
            m_pending.Tick();
        }

        private string ModeName(GameBinding.PlayMode mode)
        {
            return mode == GameBinding.PlayMode.Casual
                ? Text.Get("ACCESSIBILITY_REWRITE_MODE_CASUAL", "Casual")
                : Text.Get("ACCESSIBILITY_REWRITE_MODE_PRACTICE", "Practice against the computer");
        }

        private List<NavGroup> BuildGroups()
        {
            var g = new NavGroup { Id = "play", Name = Text.Get("ACCESSIBILITY_REWRITE_MAIN_MENU", "Main menu"),
                EmptyText = Text.Get("ACCESSIBILITY_REWRITE_NO_DECKS", "You have no decks") };
            if (m_finding)
            {
                g.Rows.Add(new NavRow
                {
                    Tag = "cancel",
                    Label = Text.Get("ACCESSIBILITY_REWRITE_SEARCHING", "Searching for a game. Press Enter to cancel"),
                    Commit = CancelSearch,
                });
            }
            g.Rows.Add(new NavRow
            {
                Tag = "mode",
                Label = Text.Get("ACCESSIBILITY_REWRITE_MODE", "Mode: {0}", ModeName(m_mode)),
                Commit = () =>
                {
                    m_mode = m_mode == GameBinding.PlayMode.Casual ? GameBinding.PlayMode.PracticeExpert : GameBinding.PlayMode.Casual;
                    m_nav.Rebuild();
                    m_nav.SpeakCurrent();
                },
            });
            foreach (var deck in m_decks)
            {
                var d = deck;
                g.Rows.Add(new NavRow
                {
                    Tag = "deck:" + d.Id,
                    Label = Text.Get("ACCESSIBILITY_REWRITE_DECK", "{0}, {1}, {2}", d.Name, d.HeroClass,
                        d.Standard ? Text.Get("ACCESSIBILITY_REWRITE_STANDARD", "Standard") : Text.Get("ACCESSIBILITY_REWRITE_WILD", "Wild")),
                    Commit = () => Start(d),
                    Unavailable = () => m_finding ? Text.Get("ACCESSIBILITY_REWRITE_ALREADY_SEARCHING", "Already searching for a game")
                        : !d.Valid ? Text.Get("ACCESSIBILITY_REWRITE_DECK_INCOMPLETE", "This deck isn't complete ({0} cards)", d.Cards) : null,
                });
            }
            return new List<NavGroup> { g };
        }

        private string Row()
        {
            var row = m_nav.Current;
            var g = m_nav.CurrentGroup;
            return row == null || g == null ? "" : Text.Get("ACCESSIBILITY_MENU_OPTION_FORMAT", "{0} {1} of {2}", row.Label, g.Rows.IndexOf(row) + 1, g.Rows.Count);
        }

        private void Start(GameBinding.DeckInfo deck)
        {
            try
            {
                GameBinding.FindGame(m_mode, deck);
            }
            catch (Exception e)
            {
                ModLog.Error("FindGame threw: " + e);
                m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_ACTION_FAILED", "That didn't work"), true);
                return;
            }
            ModLog.Info($"commit find game {m_mode} with deck {deck.Id}");
            m_speech.Say(Text.Get("ACCESSIBILITY_REWRITE_FIND_REQUESTED", "Looking for a game with {0}", deck.Name), true);
            m_pending.Add("find", () =>
            {
                if (GameBinding.CurrentScene() == GameBinding.Scene.Gameplay || GameBinding.IsTransitioning())
                {
                    return PendingActions.Result.Confirmed(Text.Get("ACCESSIBILITY_REWRITE_GAME_FOUND", "Game found. Loading"));
                }
                if (GameBinding.IsFindingGame())
                {
                    m_finding = true;
                    m_nav.Rebuild();
                    return PendingActions.Result.Confirmed(Text.Get("ACCESSIBILITY_REWRITE_SEARCHING_SHORT", "Searching"));
                }
                return PendingActions.Result.Pending;
            }, 8f, Text.Get("ACCESSIBILITY_REWRITE_FIND_NOT_STARTED", "The game didn't start searching. A message may be on screen"));
        }

        private void CancelSearch()
        {
            GameBinding.CancelFindGame();
            ModLog.Info("commit cancel find game");
            m_pending.Add("cancelfind", () => !GameBinding.IsFindingGame()
                ? PendingActions.Result.Confirmed(Text.Get("ACCESSIBILITY_REWRITE_SEARCH_CANCELLED", "Search cancelled"))
                : PendingActions.Result.Pending, 6f, Text.Get("ACCESSIBILITY_GAMEPLAY_NOT_CONFIRMED", "The game hasn't responded yet"));
        }

        public bool Handle(KeyPress key)
        {
            if (key.Is("Backspace") && m_finding)
            {
                CancelSearch();
                return true;
            }
            return m_nav.Handle(key);
        }

        public string Help()
        {
            return Text.Get("ACCESSIBILITY_MENU_HELP_NO_BACK_BUTTON", "Use the up and down arrow keys to navigate the menu. Press {0} to select an option", "Enter")
                + ". " + Text.Get("ACCESSIBILITY_REWRITE_PLAY_HELP", "Choose the mode, then a deck to start a game");
        }
    }
}
