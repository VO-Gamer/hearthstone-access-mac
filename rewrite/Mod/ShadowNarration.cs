using System;
using System.Collections.Generic;
using HearthstoneAccess.Game;

namespace HearthstoneAccess
{
    // Roadmap Phase 7 step 3, shadow mode for narration: the rewrite's narrator (Game/Narrator.cs) runs beside build 54's
    // narration, log only. Each time build 54 compares the game's state (the end of a task list,
    // AccessiblePowerTaskListDescriber.SnapshotAndDescribeGameState), the narrator compares its own snapshot of that same
    // moment with the one before (Snapshot). Build 54's side is what its narration actually speaks (Said, from the
    // describer's output: plays, attacks, changes, the turn start with its mana, lines it held for the turn banner,
    // Battlegrounds combat, a Mercenaries ability's start). A turn's sentences from both are compared when the turn
    // changes, in any order (the two can place a sentence one task list apart: build 54 says the turn once the main step
    // is ready, the narrator as soon as the turn changes): "beside: narration turn 5: same (12 sentences)", or what only
    // one of them said. The new narrator's sentences are never spoken. Narration switches over only once a run of games
    // shows no differences.
    internal static class ShadowNarration
    {
        private static Narrator s_narrator;
        private static MatchSnapshot s_prev;
        private static object s_game;
        private static int s_turn;
        private static readonly List<string> s_old = new List<string>();
        private static readonly List<string> s_new = new List<string>();
        private static bool s_failed;

        // Build 54 is about to describe a task list: the new narrator describes the same moment
        internal static void Snapshot()
        {
            try
            {
                NewGame();
                var now = GameBinding.CaptureMatch(UnityEngine.Time.realtimeSinceStartup);
                if (now == null)
                {
                    return;
                }
                if (s_narrator == null)
                {
                    s_narrator = new Narrator(GameBinding.CaptureOne);
                }
                var said = s_narrator.Diff(s_prev, now);
                s_prev = now;
                if (now.Turn != s_turn)
                {
                    Flush();
                    s_turn = now.Turn;
                }
                s_new.AddRange(said);
            }
            catch (Exception e)
            {
                if (!s_failed)
                {
                    s_failed = true;
                    ModLog.Info("beside: narration: the new narrator failed (logged once a session): " + e);
                }
            }
        }

        // What build 54's narration says, as it's said
        internal static void Said(string text)
        {
            try
            {
                NewGame();
                if (!string.IsNullOrEmpty(text))
                {
                    s_old.Add(text);
                }
            }
            catch (Exception)
            {
                // Log only: never in the way of what build 54 says
            }
        }

        private static void NewGame()
        {
            var game = GameState.Get();
            if (!ReferenceEquals(game, s_game))
            {
                Flush();
                s_game = game;
                s_prev = null;
            }
        }

        // The turn's sentences from both, compared; also when a new game starts and when the game quits
        internal static void Flush()
        {
            if (s_old.Count == 0 && s_new.Count == 0)
            {
                return;
            }
            Beside.CompareNarration("narration", "turn " + s_turn, s_old, s_new);
            s_old.Clear();
            s_new.Clear();
        }
    }
}
