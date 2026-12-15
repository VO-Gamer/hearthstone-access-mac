using System;
using System.Collections.Generic;
using HearthstoneAccess.Core;
using HearthstoneAccess.Game;
using HearthstoneAccess.Platform;

namespace HearthstoneAccess.Screens
{
    // A match, as one screen with groups (ARCHITECTURE.md section 6): the zones the old mod's keys jump to, plus the
    // current prompt (mulligan, choices, targets, minion position) as the first group while it lasts.
    //
    // Keys (the old mod's): C hand, Shift+C opponent's hand count, B your minions, G opponent's minions, V your hero,
    // F opponent's hero, R / Shift+R hero powers, W / Shift+W weapons, S / Shift+S secrets, A / Shift+A mana,
    // D / Shift+D decks, Left/Right between cards, Up/Down read the card, Home/End, Tab next card that can act,
    // Enter act, Space mark a mulligan card, Backspace cancel, E end turn (Shift+E without asking), I card details.
    internal sealed class MatchScreen : IScreen
    {
        private readonly ISpeech m_speech;
        private readonly Navigator m_nav;
        private readonly PendingActions m_pending;
        private readonly Narrator m_narrator;

        private MatchSnapshot m_snap;
        private MatchSnapshot m_prev;
        private float m_nextCapture;
        private Mode m_lastMode = Mode.None;
        private bool m_announcedStart;

        // Our own prompt: choosing where a minion goes
        private int m_placingId;
        // End turn asked for confirmation; the next key answers
        private bool m_confirmEndTurn;

        // Play history (Y): everything narrated this match, newest last
        private readonly List<string> m_history = new List<string>();
        private Navigator m_historyNav;
        private bool m_inHistory;

        // Listener state from the game (options sent / rejected)
        private GameState m_listenedTo;
        private int m_optionsSent;
        private int m_optionsRejected;

        internal MatchScreen(ISpeech speech)
        {
            m_speech = speech;
            m_nav = new Navigator(speech, BuildGroups) { Mode = Navigator.Layout.Zones, SpeakUnavailableOnMove = false };
            m_pending = new PendingActions(speech, UnityClock.Instance)
            {
                Logged = (name, state, message) => ModLog.Info($"verify {name}: {state} {message}")
            };
            m_narrator = new Narrator(GameBinding.CaptureOne);
        }

        public string Name => "match";

        public void Enter()
        {
            m_snap = null;
            m_prev = null;
            m_lastMode = Mode.None;
            m_announcedStart = false;
            m_placingId = 0;
            m_confirmEndTurn = false;
            m_pending.Clear();
            m_history.Clear();
            m_inHistory = false;
            ListenToGame();
            Refresh(UnityClock.Instance.Now, force: true);
        }

        public void Leave()
        {
            m_pending.Clear();
            StopListening();
        }

        // ---------- game listeners (the game's own events, no hooks) ----------

        private void ListenToGame()
        {
            var gs = GameState.Get();
            if (gs == null || gs == m_listenedTo)
            {
                return;
            }
            StopListening();
            try
            {
                gs.RegisterOptionsSentListener(OnOptionsSent);
                gs.RegisterOptionRejectedListener(OnOptionRejected);
                m_listenedTo = gs;
                ModLog.Info("match listeners registered");
            }
            catch (Exception e)
            {
                ModLog.Error("couldn't register match listeners: " + e.Message);
            }
        }

        private void StopListening()
        {
            if (m_listenedTo == null)
            {
                return;
            }
            try
            {
                m_listenedTo.UnregisterOptionsSentListener(OnOptionsSent);
                m_listenedTo.UnregisterOptionRejectedListener(OnOptionRejected);
            }
            catch (Exception)
            {
                // The game state is going away anyway
            }
            m_listenedTo = null;
        }

        private void OnOptionsSent(Network.Options.Option option, object userData)
        {
            m_optionsSent++;
            ModLog.Info("game: option sent " + option?.Type + " " + option?.Main?.ID);
        }

        private void OnOptionRejected(Network.Options.Option option, object userData)
        {
            m_optionsRejected++;
            ModLog.Info("game: option rejected " + option?.Main?.ID);
        }

        // ---------- refresh ----------

        public void Tick(float now)
        {
            ListenToGame();
            if (now >= m_nextCapture)
            {
                Refresh(now, force: false);
            }
            m_pending.Tick();
        }

        private void Refresh(float now, bool force)
        {
            m_nextCapture = now + 0.1f;
            MatchSnapshot snap;
            try
            {
                snap = GameBinding.CaptureMatch(now);
            }
            catch (Exception e)
            {
                ModLog.Error("capture failed: " + e);
                return;
            }
            if (snap == null)
            {
                return;
            }
            if (!force && m_snap != null && snap.Signature == m_snap.Signature)
            {
                return;
            }
            m_prev = m_snap;
            m_snap = snap;
            ModLog.Debug("snapshot: " + snap.Mode + " turn " + snap.Turn + (snap.MyTurn ? " mine" : " theirs"));

            // The minion being placed may have gone (played by a timeout, discarded...)
            if (m_placingId != 0 && (snap.Mode != Mode.Main || snap.Get(m_placingId)?.Area != Area.Hand))
            {
                m_placingId = 0;
            }

            var lines = m_narrator.Diff(m_prev, m_snap);
            foreach (var line in lines)
            {
                m_speech.Say(line, false);
                m_history.Add(line);
            }
            if (m_history.Count > 300)
            {
                m_history.RemoveRange(0, m_history.Count - 300);
            }

            bool moved = m_nav.Rebuild();
            if (snap.Mode != m_lastMode)
            {
                OnModeChanged(m_lastMode, snap.Mode);
                m_lastMode = snap.Mode;
            }
            else if (snap.Mode == Mode.Mulligan && !m_mulliganAnnounced)
            {
                AnnounceMulliganWhenReady();
            }
            else if (moved && lines.Count == 0)
            {
                // What the cursor was on is gone and nothing explained it: say where the cursor is now
                m_nav.SpeakCurrent();
            }
        }

        private void OnModeChanged(Mode from, Mode to)
        {
            ModLog.Info($"match mode {from} -> {to}");
            switch (to)
            {
                case Mode.Mulligan:
                    m_mulliganAnnounced = false;
                    AnnounceMulliganWhenReady();
                    break;
                case Mode.Target:
                    m_nav.FocusGroup("prompt", speak: false);
                    m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_CHOOSE_TARGET", "Choose a target") + ". " + RowNow(), false);
                    break;
                case Mode.SubOption:
                case Mode.Choice:
                    m_nav.FocusGroup("prompt", speak: false);
                    var source = m_snap.Get(m_snap.ChoiceSourceId);
                    var head = source != null && source.Revealed ? Describe.Name(source) + ". " : "";
                    m_speech.Say(head + Text.Get("ACCESSIBILITY_GAMEPLAY_CHOOSE_ONE", "Choose") + ". " + RowNow(), false);
                    break;
                case Mode.GameOver:
                    m_nav.FocusGroup("prompt", speak: false);
                    m_speech.Say(ResultText() + ". " + Text.Get("ACCESSIBILITY_PRESS_KEY_TO_CONTINUE", "Press {0} to continue", "Enter"), false);
                    break;
                case Mode.Main:
                    if (from == Mode.Target || from == Mode.SubOption || from == Mode.Choice || from == Mode.Mulligan)
                    {
                        // Back from a prompt: the cursor returns to where it was before (restored by tag)
                    }
                    if (!m_announcedStart)
                    {
                        m_announcedStart = true;
                        AnnounceStart();
                    }
                    break;
            }
        }

        // The starting cards are revealed a moment after the mulligan begins: wait for them, then read the first
        private bool m_mulliganAnnounced;

        private void AnnounceMulliganWhenReady()
        {
            if (m_mulliganAnnounced || m_snap.Mode != Mode.Mulligan || !m_snap.MulliganWaitingForInput || m_snap.Choices.Count == 0)
            {
                return;
            }
            foreach (var c in m_snap.Choices)
            {
                if (!c.Revealed)
                {
                    return;
                }
            }
            if (!m_announcedStart)
            {
                m_announcedStart = true;
                AnnounceStart();
            }
            m_mulliganAnnounced = true;
            m_nav.FocusGroup("prompt", speak: false);
            m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_MULLIGAN", "Mulligan") + ". " + RowNow(), false);
        }

        private string RowNow()
        {
            var row = m_nav.Current;
            var g = m_nav.CurrentGroup;
            if (row == null || g == null)
            {
                return "";
            }
            int index = g.Rows.IndexOf(row);
            return Text.Get("ACCESSIBILITY_MENU_OPTION_FORMAT", "{0} {1} of {2}", row.Label, index + 1, g.Rows.Count);
        }

        private void AnnounceStart()
        {
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(m_snap.Them.Name) && m_snap.Them.Hero != null)
            {
                parts.Add(Text.Get("ACCESSIBILITY_GAMEPLAY_VS_PLAYER_ANNOUNCEMENT", "You're playing against {0}, the {1}",
                    m_snap.Them.Name, m_snap.Them.Hero.ClassName ?? Describe.Name(m_snap.Them.Hero)));
            }
            if (m_snap.Mode == Mode.Mulligan && m_snap.FriendlyGoesFirst.HasValue)
            {
                parts.Add(m_snap.FriendlyGoesFirst.Value
                    ? Text.Get("ACCESSIBILITY_GAMEPLAY_YOU_GO_FIRST", "You go first")
                    : Text.Get("ACCESSIBILITY_GAMEPLAY_OPPONENT_GOES_FIRST", "Your opponent goes first"));
            }
            if (parts.Count > 0)
            {
                m_speech.Say(string.Join(". ", parts.ToArray()), false);
            }
        }

        private string ResultText()
        {
            switch (m_snap.Result)
            {
                case "won": return Text.Get("ACCESSIBILITY_GAMEPLAY_GAME_OVER_WON", "You win");
                case "lost": return Text.Get("ACCESSIBILITY_GAMEPLAY_GAME_OVER_LOST", "You lose");
                case "tied": return Text.Get("ACCESSIBILITY_GAMEPLAY_GAME_OVER_TIED", "You tied");
                default: return Text.Get("ACCESSIBILITY_GAMEPLAY_GAME_OVER_GENERIC", "Game over");
            }
        }

        // ---------- rows ----------

        private List<NavGroup> BuildGroups()
        {
            var groups = new List<NavGroup>();
            var s = m_snap;
            if (s == null)
            {
                return groups;
            }
            var prompt = BuildPrompt(s);
            if (prompt != null)
            {
                groups.Add(prompt);
            }
            groups.Add(Zone("hand", Text.Get("ACCESSIBILITY_GAMEPLAY_ZONE_PLAYER_HAND", "Hand"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_PLAYER_HAND_EMPTY", "Your hand is empty"), s.Me.Hand, s));
            groups.Add(Zone("mine", Text.Get("ACCESSIBILITY_GAMEPLAY_ZONE_PLAYER_MINIONS", "Minions"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_PLAYER_MINIONS_EMPTY", "You have no summoned minions"), s.Me.Board, s));
            groups.Add(Zone("theirs", Text.Get("ACCESSIBILITY_GAMEPLAY_ZONE_OPPONENT_MINIONS", "Opponent's minions"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_OPPONENT_MINIONS_EMPTY", "Your opponent has no summoned minions"), s.Them.Board, s));
            groups.Add(Single("hero", Text.Get("ACCESSIBILITY_GAMEPLAY_ZONE_PLAYER_HERO", "Your Hero"), null, s.Me.Hero, s));
            groups.Add(Single("theirhero", Text.Get("ACCESSIBILITY_GAMEPLAY_ZONE_OPPONENT_HERO", "Opponent's Hero"), null, s.Them.Hero, s));
            groups.Add(Single("power", Text.Get("ACCESSIBILITY_GAMEPLAY_ZONE_PLAYER_HERO_POWER", "Hero Power"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_PLAYER_HERO_POWER_EMPTY", "You have no Hero Power"), s.Me.HeroPower, s));
            groups.Add(Single("theirpower", Text.Get("ACCESSIBILITY_GAMEPLAY_ZONE_OPPONENT_HERO_POWER", "Opponent's Hero Power"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_OPPONENT_HERO_POWER_EMPTY", "Your opponent has no Hero Power"), s.Them.HeroPower, s));
            groups.Add(Single("weapon", Text.Get("ACCESSIBILITY_GAMEPLAY_ZONE_PLAYER_WEAPON", "Weapon"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_PLAYER_WEAPON_EMPTY", "You have no equipped weapon"), s.Me.Weapon, s));
            groups.Add(Single("theirweapon", Text.Get("ACCESSIBILITY_GAMEPLAY_ZONE_OPPONENT_WEAPON", "Opponent's weapon"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_OPPONENT_WEAPON_EMPTY", "Your opponent has no equipped weapon"), s.Them.Weapon, s));
            groups.Add(Zone("secrets", Text.Get("ACCESSIBILITY_GAMEPLAY_ZONE_PLAYER_SECRETS", "Secrets"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_PLAYER_SECRETS_EMPTY", "You have no secrets"), s.Me.Secrets, s));
            groups.Add(Zone("theirsecrets", Text.Get("ACCESSIBILITY_GAMEPLAY_ZONE_OPPONENT_SECRETS", "Opponent's secrets"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_OPPONENT_SECRETS_EMPTY", "Your opponent has no secrets"), s.Them.Secrets, s));
            return groups;
        }

        private NavGroup Zone(string id, string name, string empty, List<CardInfo> cards, MatchSnapshot s)
        {
            var g = new NavGroup { Id = id, Name = name, EmptyText = empty };
            foreach (var c in cards)
            {
                g.Rows.Add(CardRow(c, s));
            }
            return g;
        }

        private NavGroup Single(string id, string name, string empty, CardInfo card, MatchSnapshot s)
        {
            var g = new NavGroup { Id = id, Name = name, EmptyText = empty, Compact = true };
            if (card != null)
            {
                g.Rows.Add(CardRow(card, s));
            }
            return g;
        }

        private NavRow CardRow(CardInfo c, MatchSnapshot s)
        {
            int id = c.Id;
            var row = new NavRow
            {
                Tag = id,
                Label = Describe.Label(c, s),
                Lines = () => Describe.Lines(c, GameBinding.CardText),
                Detail = () => GameBinding.CardText(id),
            };
            switch (s.Mode)
            {
                case Mode.Target:
                    // Every character can be tried; the game says why an invalid one can't be chosen
                    if (c.Area == Area.Board || c.Area == Area.Hero || (c.Area == Area.Hand && c.IsTarget))
                    {
                        row.Commit = () => ChooseTarget(id);
                        row.Unavailable = () => c.IsTarget ? null : (GameBinding.TargetErrorText(id) ?? Text.Get("ACCESSIBILITY_GAMEPLAY_INVALID_TARGET", "Not a valid target"));
                    }
                    break;
                case Mode.Main:
                    if (c.Friendly && (c.Area == Area.Hand || c.Area == Area.Board || c.Area == Area.Hero || c.Area == Area.HeroPower))
                    {
                        row.Commit = () => Act(id);
                        row.Unavailable = () => WhyNot(c, s);
                    }
                    break;
            }
            return row;
        }

        private string WhyNot(CardInfo c, MatchSnapshot s)
        {
            if (c.CanAct)
            {
                return null;
            }
            if (!s.MyTurn)
            {
                return Text.Get("ACCESSIBILITY_GAMEPLAY_NOT_YOUR_TURN", "It's not your turn");
            }
            return GameBinding.PlayErrorText(c.Id) ?? Text.Get("ACCESSIBILITY_GAMEPLAY_CANT_DO_THAT_NOW", "You can't do that right now");
        }

        private NavGroup BuildPrompt(MatchSnapshot s)
        {
            switch (s.Mode)
            {
                case Mode.Mulligan:
                    {
                        var g = new NavGroup { Id = "prompt", Name = Text.Get("ACCESSIBILITY_GAMEPLAY_MULLIGAN", "Mulligan") };
                        var cards = s.Choices.Count > 0 ? s.Choices : s.Me.Hand;
                        foreach (var c in cards)
                        {
                            int id = c.Id;
                            var label = Describe.Label(c, s);
                            if (s.MulliganWaitingForInput)
                            {
                                label += ", " + (c.Chosen
                                    ? Text.Get("ACCESSIBILITY_GAMEPLAY_MULLIGAN_WILL_BE_REPLACED", "Will be replaced")
                                    : Text.Get("ACCESSIBILITY_GAMEPLAY_MULLIGAN_WILL_NOT_BE_REPLACED", "Will not be replaced"));
                            }
                            g.Rows.Add(new NavRow
                            {
                                Tag = id,
                                Label = label,
                                Lines = () => Describe.Lines(c, GameBinding.CardText),
                                Detail = () => GameBinding.CardText(id),
                                Secondary = () => ToggleMulligan(id),
                                Commit = ConfirmMulligan,
                                Unavailable = () => m_snap.MulliganWaitingForInput ? null
                                    : Text.Get("ACCESSIBILITY_GAMEPLAY_MULLIGAN_HELP_WAITING_FOR_GAME_TO_START", "The game is about to start. Please wait"),
                            });
                        }
                        return g;
                    }
                case Mode.Target:
                    {
                        var g = new NavGroup { Id = "prompt", Name = Text.Get("ACCESSIBILITY_GAMEPLAY_CHOOSE_TARGET", "Choose a target") };
                        // Opponent's side first, as the old mod's target list
                        var order = new List<CardInfo>();
                        if (s.Them.Hero != null) order.Add(s.Them.Hero);
                        order.AddRange(s.Them.Board);
                        order.AddRange(s.Me.Board);
                        if (s.Me.Hero != null) order.Add(s.Me.Hero);
                        order.AddRange(s.Me.Hand);
                        foreach (var c in order)
                        {
                            if (!c.IsTarget)
                            {
                                continue;
                            }
                            int id = c.Id;
                            g.Rows.Add(new NavRow
                            {
                                Tag = "target:" + id,
                                Label = Describe.FullName(c) + ", " + Describe.Label(c, s),
                                Lines = () => Describe.Lines(c, GameBinding.CardText),
                                Detail = () => GameBinding.CardText(id),
                                Commit = () => ChooseTarget(id),
                            });
                        }
                        return g;
                    }
                case Mode.SubOption:
                case Mode.Choice:
                    {
                        var g = new NavGroup { Id = "prompt", Name = Text.Get("ACCESSIBILITY_GAMEPLAY_CHOICES", "Choices") };
                        foreach (var c in s.Choices)
                        {
                            int id = c.Id;
                            var label = Describe.Name(c);
                            if (c.Revealed && c.Area != Area.Board)
                            {
                                var stats = Describe.Stats(c);
                                label += ", " + Describe.Mana(c.Cost) + (stats != null ? ", " + stats : "");
                            }
                            if (s.ChoiceMax > 1 && c.Chosen)
                            {
                                label += ", " + Text.Get("ACCESSIBILITY_STATUS_SELECTED", "selected");
                            }
                            g.Rows.Add(new NavRow
                            {
                                Tag = "choice:" + id,
                                Label = label,
                                Lines = () => Describe.Lines(c, GameBinding.CardText),
                                Detail = () => GameBinding.CardText(id),
                                Commit = () => Choose(id),
                            });
                        }
                        if (s.Mode == Mode.Choice && s.ChoiceMax > 1)
                        {
                            g.Rows.Add(new NavRow
                            {
                                Tag = "choice:confirm",
                                Label = Text.Get("ACCESSIBILITY_GAMEPLAY_CONFIRM_CHOICES", "Confirm"),
                                Commit = ConfirmChoices,
                                Unavailable = () => GameBinding.ChosenCount() < s.ChoiceMin
                                    ? Text.Get("ACCESSIBILITY_GAMEPLAY_CHOOSE_AT_LEAST", "Choose at least {0}", s.ChoiceMin) : null,
                            });
                        }
                        return g;
                    }
                case Mode.GameOver:
                    {
                        var g = new NavGroup { Id = "prompt", Name = ResultText(), Compact = true };
                        g.Rows.Add(new NavRow
                        {
                            Tag = "continue",
                            Label = ResultText() + ". " + Text.Get("ACCESSIBILITY_PRESS_KEY_TO_CONTINUE", "Press {0} to continue", "Enter"),
                            Commit = ContinueEnd,
                        });
                        return g;
                    }
                case Mode.Main:
                    if (m_placingId != 0)
                    {
                        return PlacementGroup(s);
                    }
                    return null;
                default:
                    return null;
            }
        }

        // ---------- minion placement ----------

        private NavGroup PlacementGroup(MatchSnapshot s)
        {
            var g = new NavGroup { Id = "prompt", Name = Text.Get("ACCESSIBILITY_GAMEPLAY_SUMMONING_CHOOSE_POSITION_HELP", "Use the left and right arrow keys to choose a position for this minion") };
            var board = s.Me.Board;
            for (int slot = 0; slot <= board.Count; slot++)
            {
                string label;
                if (board.Count == 0)
                {
                    label = Text.Get("ACCESSIBILITY_GAMEPLAY_QUERY_SUMMON_MINION", "Summon?");
                }
                else if (slot == 0)
                {
                    label = Text.Get("ACCESSIBILITY_GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_LEFT", "Summon at the left?");
                }
                else if (slot == board.Count)
                {
                    label = Text.Get("ACCESSIBILITY_GAMEPLAY_QUERY_SUMMON_MINION_AT_THE_RIGHT", "Summon at the right?");
                }
                else
                {
                    label = Text.Get("ACCESSIBILITY_GAMEPLAY_QUERY_SUMMON_MINION_BETWEEN", "Summon between {0} and {1}?",
                        Describe.Name(board[slot - 1]), Describe.Name(board[slot]));
                }
                int chosen = slot;
                g.Rows.Add(new NavRow { Tag = "slot:" + slot, Label = label, Commit = () => PlaceAt(chosen) });
            }
            return g;
        }

        // ---------- actions (commit, then verify) ----------

        private void Act(int id)
        {
            if (m_placingId != 0)
            {
                m_nav.FocusGroup("prompt");
                return;
            }

            var c = m_snap.Get(id);
            if (c == null)
            {
                return;
            }
            if (!GameBinding.InputAllowed())
            {
                m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_WAIT", "Please wait"), true);
                return;
            }
            if (c.Area == Area.Hand && (c.Kind == CardKind.Minion || c.Kind == CardKind.Location) && m_snap.Me.Board.Count > 0)
            {
                // Ask where it goes, like dragging it between minions
                m_placingId = id;
                m_nav.Rebuild();
                m_nav.FocusGroup("prompt", speak: false);
                m_nav.FocusTag("slot:" + m_snap.Me.Board.Count, speak: false);
                m_speech.Say(Describe.Name(c) + ". " + m_nav.Current.Label, true);
                return;
            }
            if (c.Area == Area.Hand && (c.Kind == CardKind.Minion || c.Kind == CardKind.Location))
            {
                Commit("play", id, () => GameBinding.PlayAtSlot(id, 0));
                return;
            }
            Commit(c.Area == Area.Hand ? "play" : c.Area == Area.HeroPower ? "power" : "attack", id, () => GameBinding.Respond(id));
        }

        private void PlaceAt(int slot)
        {
            int id = m_placingId;
            m_placingId = 0;
            Commit("play", id, () => GameBinding.PlayAtSlot(id, slot));
            m_nav.Rebuild();
        }

        private void Commit(string what, int id, Func<bool> action)
        {
            int sentBefore = m_optionsSent;
            int rejectedBefore = m_optionsRejected;
            var modeBefore = GameState.Get()?.GetResponseMode();
            bool ok;
            try
            {
                ok = action();
            }
            catch (Exception e)
            {
                ModLog.Error($"{what} {id} threw: {e}");
                m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_ACTION_FAILED", "That didn't work"), true);
                return;
            }
            ModLog.Info($"commit {what} {id}: game accepted the input = {ok}");
            if (!ok)
            {
                // The game refused locally and shows its own error message. If the gameplay-error hook already said
                // it, don't repeat; otherwise say the same reason from the game's error table.
                if (Hooks.GameErrorJustSpoken)
                {
                    return;
                }
                m_speech.Say(GameBinding.PlayErrorText(id) ?? Text.Get("ACCESSIBILITY_GAMEPLAY_CANT_DO_THAT_NOW", "You can't do that right now"), true);
                return;
            }
            // Verify: either the game moved into a prompt for this action (targets, choose one), or the option went
            // to the server and wasn't rejected. The narrator then says what actually happened.
            m_pending.Add(what + ":" + id, () =>
            {
                if (m_optionsRejected > rejectedBefore)
                {
                    return PendingActions.Result.Failed(Hooks.GameErrorJustSpoken ? null : Text.Get("ACCESSIBILITY_GAMEPLAY_PLAY_REJECTED", "The game rejected that play"));
                }
                var mode = GameState.Get()?.GetResponseMode();
                if (mode != modeBefore &&
                    (mode == GameState.ResponseMode.OPTION_TARGET || mode == GameState.ResponseMode.SUB_OPTION ||
                     mode == GameState.ResponseMode.OPTION_REVERSE_TARGET || mode == GameState.ResponseMode.CHOICE))
                {
                    return PendingActions.Result.Confirmed(null);
                }
                if (m_optionsSent > sentBefore)
                {
                    return PendingActions.Result.Confirmed(null);
                }
                return PendingActions.Result.Pending;
            }, 5f, Text.Get("ACCESSIBILITY_GAMEPLAY_NOT_CONFIRMED", "The game hasn't responded yet"));
        }

        private void ChooseTarget(int id)
        {
            var c = m_snap.Get(id);
            if (c == null || !c.IsTarget)
            {
                m_speech.Say(GameBinding.TargetErrorText(id) ?? Text.Get("ACCESSIBILITY_GAMEPLAY_INVALID_TARGET", "Not a valid target"), true);
                return;
            }
            Commit("target", id, () => GameBinding.Respond(id));
        }

        private void Choose(int id)
        {
            bool multi = m_snap.Mode == Mode.Choice && m_snap.ChoiceMax > 1;
            if (m_snap.Mode == Mode.SubOption)
            {
                Commit("suboption", id, () => GameBinding.Respond(id));
                return;
            }
            bool ok = GameBinding.Respond(id);
            ModLog.Info($"commit choice {id}: accepted = {ok}");
            if (!ok)
            {
                m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_CANT_DO_THAT_NOW", "You can't do that right now"), true);
                return;
            }
            if (multi)
            {
                // Toggled: re-read and say the new state of this choice
                Refresh(UnityClock.Instance.Now, force: true);
                m_nav.SpeakCurrent();
            }
            else
            {
                VerifyChoiceSent("choice:" + id);
            }
        }

        private void ConfirmChoices()
        {
            GameBinding.ConfirmChoices();
            ModLog.Info("commit confirm choices");
            VerifyChoiceSent("choices");
        }

        private void VerifyChoiceSent(string name)
        {
            m_pending.Add(name, () =>
            {
                var mode = GameState.Get()?.GetResponseMode();
                return mode != GameState.ResponseMode.CHOICE ? PendingActions.Result.Confirmed(null) : PendingActions.Result.Pending;
            }, 5f, Text.Get("ACCESSIBILITY_GAMEPLAY_NOT_CONFIRMED", "The game hasn't responded yet"));
        }

        private void ToggleMulligan(int id)
        {
            if (!m_snap.MulliganWaitingForInput)
            {
                m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_MULLIGAN_HELP_WAITING_FOR_GAME_TO_START", "The game is about to start. Please wait"), true);
                return;
            }
            bool ok = GameBinding.ToggleMulligan(id);
            ModLog.Info($"commit mulligan toggle {id}: {ok}");
            // Verify by re-reading the game's chosen set
            Refresh(UnityClock.Instance.Now, force: true);
            var c = m_snap.Get(id);
            if (c == null)
            {
                return;
            }
            m_speech.Say(c.Chosen
                ? Text.Get("ACCESSIBILITY_GAMEPLAY_MULLIGAN_WILL_BE_REPLACED", "Will be replaced")
                : Text.Get("ACCESSIBILITY_GAMEPLAY_MULLIGAN_WILL_NOT_BE_REPLACED", "Will not be replaced"), true);
        }

        private void ConfirmMulligan()
        {
            if (!GameBinding.MulliganButtonReady())
            {
                m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_MULLIGAN_HELP_WAITING_FOR_GAME_TO_START", "The game is about to start. Please wait"), true);
                return;
            }
            bool ok;
            try
            {
                ok = GameBinding.ConfirmMulligan();
            }
            catch (Exception e)
            {
                ModLog.Error("mulligan confirm threw: " + e);
                ok = false;
            }
            ModLog.Info("commit mulligan confirm: " + ok);
            if (!ok)
            {
                m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_ACTION_FAILED", "That didn't work"), true);
                return;
            }
            m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_MULLIGAN_CONFIRM_REQUESTED", "Confirming"), true);
            m_pending.Add("mulligan", () =>
            {
                var mode = GameState.Get()?.GetResponseMode();
                return mode != GameState.ResponseMode.CHOICE
                    ? PendingActions.Result.Confirmed(Text.Get("ACCESSIBILITY_GAMEPLAY_WAITING_FOR_OPPONENT", "Waiting for opponent"))
                    : PendingActions.Result.Pending;
            }, 8f, Text.Get("ACCESSIBILITY_GAMEPLAY_NOT_CONFIRMED", "The game hasn't responded yet"));
        }

        private void EndTurn(bool force)
        {
            m_confirmEndTurn = false;
            if (!m_snap.MyTurn || m_snap.Mode == Mode.Mulligan)
            {
                m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_NOT_YOUR_TURN", "It's not your turn"), true);
                return;
            }
            if (m_snap.Mode != Mode.Main || m_placingId != 0)
            {
                m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_FINISH_PROMPT_FIRST", "Finish or cancel the current action first"), true);
                return;
            }
            if (!force && HasPlaysLeft(out var question))
            {
                m_confirmEndTurn = true;
                m_speech.Say(question + " " + Text.Get("ACCESSIBILITY_GAMEPLAY_CONFIRM_END_TURN_HELP", "Press {0} or {1} to end your turn. Press any other key to cancel", "Enter", "E"), true);
                return;
            }
            if (!m_snap.EndTurnAvailable || !GameBinding.InputAllowed())
            {
                m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_WAIT", "Please wait"), true);
                return;
            }
            GameBinding.EndTurn();
            ModLog.Info("commit end turn");
            int turn = m_snap.Turn;
            m_pending.Add("endturn", () =>
            {
                var gs = GameState.Get();
                if (gs == null)
                {
                    return PendingActions.Result.Confirmed(null);
                }
                // The narrator says "Opponent's turn" when the turn actually changes
                return !gs.IsFriendlySidePlayerTurn() || gs.GetTurn() != turn ? PendingActions.Result.Confirmed(null) : PendingActions.Result.Pending;
            }, 6f, Text.Get("ACCESSIBILITY_GAMEPLAY_END_TURN_NOT_CONFIRMED", "The turn hasn't ended yet"));
        }

        private bool HasPlaysLeft(out string question)
        {
            question = null;
            bool attack = false, power = false, location = false, play = false;
            foreach (var c in m_snap.ById.Values)
            {
                if (!c.Friendly || !c.CanAct)
                {
                    continue;
                }
                if (c.Area == Area.Hand) play = true;
                else if (c.Area == Area.HeroPower) power = true;
                else if (c.Kind == CardKind.Location) location = true;
                else if (c.Area == Area.Board || c.Area == Area.Hero) attack = true;
            }
            if (play) question = Text.Get("ACCESSIBILITY_GAMEPLAY_QUERY_END_TURN_WHEN_VALID_PLAYS", "You still have valid plays. Are you sure?");
            else if (attack) question = Text.Get("ACCESSIBILITY_GAMEPLAY_QUERY_END_TURN_WHEN_CAN_ATK", "You can still attack. Are you sure?");
            else if (location) question = Text.Get("ACCESSIBILITY_GAMEPLAY_QUERY_END_TURN_WHEN_CAN_USE_LOCATION", "You can still activate locations. Are you sure?");
            else if (power) question = Text.Get("ACCESSIBILITY_GAMEPLAY_QUERY_END_TURN_WHEN_CAN_USE_HERO_POWER", "You can still use your Hero Power. Are you sure?");
            return question != null;
        }

        private void ContinueEnd()
        {
            bool ok = GameBinding.ContinueEndScreen();
            ModLog.Info("commit continue end screen: " + ok);
            if (!ok)
            {
                m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_WAIT", "Please wait"), true);
            }
        }

        private void Cancel()
        {
            if (m_placingId != 0)
            {
                m_placingId = 0;
                m_nav.Rebuild();
                m_nav.FocusGroup("hand", speak: false);
                m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_CANCELLED", "Cancelled"), true);
                return;
            }
            if (m_snap.Mode == Mode.Target || m_snap.Mode == Mode.SubOption)
            {
                bool ok = GameBinding.CancelTargeting();
                ModLog.Info("commit cancel targeting: " + ok);
                m_pending.Add("cancel", () =>
                {
                    var mode = GameState.Get()?.GetResponseMode();
                    return mode == GameState.ResponseMode.OPTION
                        ? PendingActions.Result.Confirmed(Text.Get("ACCESSIBILITY_GAMEPLAY_CANCELLED", "Cancelled"))
                        : PendingActions.Result.Pending;
                }, 3f, Text.Get("ACCESSIBILITY_GAMEPLAY_CANT_CANCEL", "This can't be cancelled"));
                return;
            }
            if (m_snap.Mode == Mode.Choice)
            {
                m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_CANT_CANCEL", "This can't be cancelled"), true);
            }
        }

        // ---------- keys ----------

        public bool Handle(KeyPress key)
        {
            if (m_snap == null)
            {
                m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_LOADING", "The game is loading"), true);
                return true;
            }
            if (m_inHistory)
            {
                if (key.Is("Backspace") || key.Is("Y") || key.Is("Escape"))
                {
                    m_inHistory = false;
                    Say(Text.Get("ACCESSIBILITY_REWRITE_HISTORY_CLOSED", "History closed"));
                    return true;
                }
                return m_historyNav.Handle(key) || true;
            }
            if (key.Is("Y"))
            {
                OpenHistory();
                return true;
            }
            if (m_confirmEndTurn)
            {
                m_confirmEndTurn = false;
                if (key.Is("Enter") || key.Is("E"))
                {
                    EndTurn(force: true);
                }
                else
                {
                    m_speech.Say(Text.Get("ACCESSIBILITY_GAMEPLAY_CANCELLED", "Cancelled"), true);
                }
                return true;
            }

            // Zone keys
            if (key.Is("C")) return Focus("hand");
            if (key.IsShift("C"))
            {
                Say(Text.Get("ACCESSIBILITY_GAMEPLAY_READ_OPPONENT_HAND", "Opponent's hand. {0} |4(card,cards)", m_snap.Them.HandCount));
                return true;
            }
            if (key.Is("B")) return Focus("mine");
            if (key.Is("G")) return Focus("theirs");
            if (key.Is("V")) return Focus("hero");
            if (key.Is("F")) return Focus("theirhero");
            if (key.Is("R")) return Focus("power");
            if (key.IsShift("R")) return Focus("theirpower");
            if (key.Is("W")) return Focus("weapon");
            if (key.IsShift("W")) return Focus("theirweapon");
            if (key.Is("S")) return Focus("secrets");
            if (key.IsShift("S"))
            {
                int n = m_snap.Them.Secrets.Count;
                if (n == 0)
                {
                    Say(Text.Get("ACCESSIBILITY_GAMEPLAY_SEE_ZONE_OPPONENT_SECRETS_EMPTY", "Your opponent has no secrets"));
                    return true;
                }
                return Focus("theirsecrets");
            }
            if (key.Is("A"))
            {
                Say(Mana(m_snap.Me, true));
                return true;
            }
            if (key.IsShift("A"))
            {
                Say(Mana(m_snap.Them, false));
                return true;
            }
            if (key.Is("D"))
            {
                Say(Text.Get("ACCESSIBILITY_GAMEPLAY_READ_PLAYER_DECK", "Deck. {0} |4(card,cards)", m_snap.Me.DeckCount));
                return true;
            }
            if (key.IsShift("D"))
            {
                Say(Text.Get("ACCESSIBILITY_GAMEPLAY_READ_OPPONENT_DECK", "Opponent's Deck. {0} |4(card,cards)", m_snap.Them.DeckCount));
                return true;
            }
            if (key.Is("E"))
            {
                EndTurn(force: false);
                return true;
            }
            if (key.IsShift("E"))
            {
                EndTurn(force: true);
                return true;
            }
            if (key.Is("I"))
            {
                m_nav.Info();
                return true;
            }
            if (key.Is("Backspace"))
            {
                Cancel();
                return true;
            }
            if (key.Is("Space"))
            {
                if (m_snap.Mode == Mode.Mulligan)
                {
                    if (m_nav.CurrentGroup?.Id != "prompt")
                    {
                        m_nav.FocusGroup("prompt");
                        return true;
                    }
                    m_nav.Secondary();
                    return true;
                }
                return false;
            }
            if (key.Is("Tab") && (m_snap.Mode == Mode.Choice || m_snap.Mode == Mode.SubOption || m_snap.Mode == Mode.Target || m_snap.Mode == Mode.Mulligan || m_placingId != 0))
            {
                // Back to the prompt from inspecting the board
                if (m_nav.CurrentGroup?.Id != "prompt")
                {
                    m_nav.FocusGroup("prompt");
                    return true;
                }
            }
            if (key.Is("Enter") && m_snap.Mode == Mode.GameOver)
            {
                ContinueEnd();
                return true;
            }
            return m_nav.Handle(key);
        }

        private void OpenHistory()
        {
            if (m_history.Count == 0)
            {
                Say(Text.Get("ACCESSIBILITY_REWRITE_HISTORY_EMPTY", "Nothing has happened yet"));
                return;
            }
            var snapshot = new List<string>(m_history);
            m_historyNav = new Navigator(m_speech, () =>
            {
                var g = new NavGroup { Id = "history", Name = Text.Get("ACCESSIBILITY_REWRITE_HISTORY", "History") };
                for (int i = 0; i < snapshot.Count; i++)
                {
                    g.Rows.Add(new NavRow { Tag = i, Label = snapshot[i] });
                }
                return new List<NavGroup> { g };
            }) { Mode = Navigator.Layout.Menu };
            m_historyNav.Rebuild();
            m_historyNav.FocusTag(snapshot.Count - 1, speak: false);
            m_inHistory = true;
            Say(Text.Get("ACCESSIBILITY_REWRITE_HISTORY", "History") + ". " +
                Text.Get("ACCESSIBILITY_MENU_OPTION_FORMAT", "{0} {1} of {2}", snapshot[snapshot.Count - 1], snapshot.Count, snapshot.Count));
        }

        private bool Focus(string group)
        {
            m_nav.FocusGroup(group);
            return true;
        }

        private void Say(string text) => m_speech.Say(text, true);

        private static string Mana(PlayerInfo p, bool mine)
        {
            string text = p.Mana == p.MaxMana
                ? (mine ? Text.Get("ACCESSIBILITY_GAMEPLAY_READ_PLAYER_MANA", "You have {0} mana", p.Mana)
                        : Text.Get("ACCESSIBILITY_GAMEPLAY_READ_OPPONENT_MANA", "Your opponent has {0} mana", p.Mana))
                : (mine ? Text.Get("ACCESSIBILITY_GAMEPLAY_READ_PLAYER_MANA_CURRENT_AND_TOTAL", "You have {0} out of {1} mana", p.Mana, p.MaxMana)
                        : Text.Get("ACCESSIBILITY_GAMEPLAY_READ_OPPONENT_MANA_CURRENT_AND_TOTAL", "Your opponent has {0} out of {1} mana", p.Mana, p.MaxMana));
            if (p.Overloaded > 0)
            {
                text += ", " + Text.Get("ACCESSIBILITY_GAMEPLAY_READ_OVERLOADED", "{0} overloaded", p.Overloaded);
            }
            return text;
        }

        public string Help()
        {
            if (m_snap == null)
            {
                return Text.Get("ACCESSIBILITY_GAMEPLAY_LOADING", "The game is loading");
            }
            if (m_inHistory)
            {
                return Text.Get("ACCESSIBILITY_GAMEPLAY_READ_HISTORY_HELP", "Use the up and down arrow keys to read the play history. Press {0} to close the history log", "Backspace");
            }
            switch (m_snap.Mode)
            {
                case Mode.Mulligan:
                    return Text.Get("ACCESSIBILITY_GAMEPLAY_MULLIGAN_HELP", "Use the arrow keys to go through your starting cards. Use {0} to mark the cards you'd like to replace. Press {1} once you're done", "Space", "Enter");
                case Mode.Target:
                    return Text.Get("ACCESSIBILITY_GAMEPLAY_CHOOSE_TARGET_HELP", "Use {0} or the Zone keys to go through your targets. Press {1} to choose a target or {2} to cancel", "Tab", "Enter", "Backspace");
                case Mode.Choice:
                case Mode.SubOption:
                    return Text.Get("ACCESSIBILITY_GAMEPLAY_CHOICE_MODE_HELP", "Use the arrow keys to go through your options. Press {0} to choose one. Press {1} to inspect the board", "Enter", "a zone key")
                        + ". " + Text.Get("ACCESSIBILITY_GAMEPLAY_HIDDEN_CHOICE_HELP", "Use the zone keys to inspect the state of the game board. Press {0} to return to the choices", "Tab");
                case Mode.GameOver:
                    return Text.Get("ACCESSIBILITY_PRESS_KEY_TO_CONTINUE", "Press {0} to continue", "Enter");
            }
            if (m_placingId != 0)
            {
                return Text.Get("ACCESSIBILITY_GAMEPLAY_SUMMONING_CHOOSE_POSITION_HELP", "Use the left and right arrow keys to choose a position for this minion")
                    + ". " + Text.Get("ACCESSIBILITY_GAMEPLAY_SUMMON_MINION_HELP", "Press {0} to summon this minion", "Enter")
                    + ". " + Text.Get("ACCESSIBILITY_GAMEPLAY_CANCEL_HELP", "Press {0} to cancel", "Backspace");
            }
            var parts = new[]
            {
                Text.Get("ACCESSIBILITY_GAMEPLAY_SEE_PLAYER_HAND_HELP", "Press {0} to look at your hand", "C"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_SEE_PLAYER_MINIONS_HELP", "Press {0} to look at your summoned minions", "B"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_SEE_OPPONENT_MINIONS_HELP", "Press {0} to look at your opponent's minions", "G"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_SEE_PLAYER_HERO_HELP", "Press {0} to look at your hero", "V"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_SEE_OPPONENT_HERO_HELP", "Press {0} to look at your opponent's hero", "F"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_READ_PLAYER_HERO_POWER_HELP", "Press {0} to read your hero power", "R"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_READ_PLAYER_WEAPON_HELP", "Press {0} to read your weapon", "W"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_SEE_PLAYER_SECRETS_HELP", "Press {0} to look at your secrets", "S"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_READ_PLAYER_MANA_HELP", "Press {0} to read your mana", "A"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_COUNT_PLAYER_DECK_HELP", "Press {0} to count the remaining cards in your deck", "D"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_COUNT_OPPONENT_HAND_HELP", "Press {0} to count the cards in your opponent's hand", "Shift C"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_READ_CARDS_HELP", "Use the up and down arrow keys to read cards"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_READ_CARD_TOOLTIP_HELP", "Press {0} to get a description of this card's abilities", "I"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_END_TURN_HELP", "Press {0} to end your turn", "E"),
                Text.Get("ACCESSIBILITY_GAMEPLAY_OPEN_HISTORY_LOG_HELP", "Press {0} to open the play history log", "Y"),
            };
            return string.Join(". ", parts);
        }
    }
}
