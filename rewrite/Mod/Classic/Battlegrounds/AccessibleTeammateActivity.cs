using System;
using System.Collections.Generic;
using System.Linq;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    // Rewrite addition (player request, 29 November 2026): what your Duos partner does in their shop. The game only
    // shows it on the partner's board (TeammateBoardViewer, updated from the server several times a second while they
    // shop); the mod said nothing. After each update the partner's hand, board and tavern are compared with the last
    // ones, and while you're looking at their board the changes are said: bought, played, sold, a refresh (with what
    // appeared), cards they got, their tavern tier, and what they choose. Their trinket options are the choice cards on
    // their board (AccessibleBattlegroundsGameplay); nothing about them is said from your own board.
    internal static class AccessibleTeammateActivity
    {
        private enum Where { Hand, Board, Tavern }

        private struct Seen
        {
            internal Where Zone;
            internal string Name;
            internal bool Golden;
        }

        private static Dictionary<int, Seen> s_last;
        private static int s_lastTurn = -1;
        private static int s_lastTier = -1;
        private static object s_game;

        private static bool InShop => AccessibleGameplayUtils.IsInBattlegroundsShopPhase();

        // TeammateBoardViewer.UpdateTeammateEntities, after it has updated every viewer
        internal static void OnBoardUpdated(TeammateBoardViewer board, bool viewingTeammate)
        {
            var now = Snapshot(board);
            int turn = GameState.Get()?.GetTurn() ?? -1;
            int tier = board.GetTeammatePlayerTags()?.GetTag(GAME_TAG.PLAYER_TECH_LEVEL) ?? -1;
            var game = GameState.Get()?.GetGameEntity();
            bool sameShop = s_last != null && ReferenceEquals(game, s_game) && turn == s_lastTurn && InShop;
            var lines = sameShop && viewingTeammate ? Describe(s_last, now) : new List<string>();
            if (sameShop && viewingTeammate && tier > 0 && s_lastTier > 0 && tier != s_lastTier)
            {
                lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_TIER", "Your teammate's tavern is now tier {0}", tier));
            }
            s_last = now;
            s_lastTurn = turn;
            s_lastTier = tier;
            s_game = game;
            if (lines.Count > 0)
            {
                var text = string.Join(". ", lines);
                HearthstoneAccess.ModLog.Debug("[MacDiag] teammate activity: " + text);
                AccessibilityMgr.Output(null, text);
            }
        }

        private static Dictionary<int, Seen> Snapshot(TeammateBoardViewer board)
        {
            var seen = new Dictionary<int, Seen>();
            int friendly = GameState.Get()?.GetFriendlyPlayerId() ?? -1;
            void Add(TeammateViewer viewer, Func<Entity, Where?> zoneOf)
            {
                var actors = viewer?.GetEntityActors();
                if (actors == null)
                {
                    return;
                }
                foreach (var pair in actors)
                {
                    var entity = pair.Value?.GetEntity();
                    var zone = entity == null ? null : zoneOf(entity);
                    if (zone != null && !seen.ContainsKey(pair.Key))
                    {
                        seen[pair.Key] = new Seen { Zone = zone.Value, Name = AccessibleSpeechUtils.GetEntityName(entity), Golden = entity.GetPremiumType() != TAG_PREMIUM.NORMAL };
                    }
                }
            }
            Add(board.GetViewer<TeammateHandViewer>(), e => Where.Hand);
            Add(board.GetViewer<TeammateMinionViewer>(), e => e.GetTag(GAME_TAG.CONTROLLER) == friendly ? Where.Board : Where.Tavern);
            return seen;
        }

        private static List<string> Describe(Dictionary<int, Seen> before, Dictionary<int, Seen> after)
        {
            var bought = new List<string>();
            var played = new List<string>();
            var sold = new List<string>();
            var got = new List<string>();
            var appeared = new List<string>();
            int tavernGone = 0;
            foreach (var pair in after)
            {
                if (!before.TryGetValue(pair.Key, out var was))
                {
                    if (pair.Value.Zone == Where.Tavern) appeared.Add(pair.Value.Name);
                    else if (pair.Value.Zone == Where.Hand) got.Add(pair.Value.Name);
                    continue;
                }
                if (was.Zone == Where.Tavern && pair.Value.Zone != Where.Tavern) bought.Add(pair.Value.Name);
                else if (was.Zone == Where.Hand && pair.Value.Zone == Where.Board) played.Add(pair.Value.Name);
            }
            // A golden copy made from copies on the board or in the hand isn't a sale
            var newGolden = after.Where(p => !before.ContainsKey(p.Key) && p.Value.Golden).Select(p => p.Value.Name).ToList();
            foreach (var pair in before)
            {
                if (after.ContainsKey(pair.Key))
                {
                    continue;
                }
                if (pair.Value.Zone == Where.Tavern)
                {
                    tavernGone++;
                }
                else if (pair.Value.Zone == Where.Board && !newGolden.Any(g => g.Contains(pair.Value.Name)))
                {
                    sold.Add(pair.Value.Name);
                }
            }

            var lines = new List<string>();
            if (bought.Count > 0) lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_BOUGHT", "Your teammate bought {0}", And(bought)));
            if (played.Count > 0) lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_PLAYED", "Your teammate played {0}", And(played)));
            if (sold.Count > 0) lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_SOLD", "Your teammate sold {0}", And(sold)));
            if (got.Count > 0) lines.Add(Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_GOT", "Your teammate got {0}", And(got)));
            if (appeared.Count > 0)
            {
                var tavern = AccessibleSpeechUtils.FormatZoneMovementText(appeared,
                    LocalizationKey.BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARD_ADDED_TO_TAVERN,
                    LocalizationKey.BATTLEGROUNDS_GAMEPLAY_DIFF_MOVEMENT_CARDS_ADDED_TO_TAVERN);
                // Most of the tavern replaced at once: a refresh
                lines.Add(tavernGone > 0 && appeared.Count >= tavernGone ? Text.Get("ACCESSIBILITY_REWRITE_BATTLEGROUNDS_TEAMMATE_REFRESHED", "Your teammate refreshed. {0}", tavern) : tavern);
            }
            return lines;
        }

        private static string And(List<string> names)
        {
            return Text.JoinAnd(names);
        }

        // TeammateDiscoverViewer.ChooseEntitySelected: what the partner chose (a trinket, a discover), only while you're
        // on their board (player, 30 November 2026: nothing about the partner's choices from your own board)
        internal static void OnChoiceMade(TeammateDiscoverViewer viewer, bool viewingTeammate)
        {
            if (!viewingTeammate)
            {
                return;
            }
            var entity = viewer.GetChosenActor()?.GetEntity();
            if (entity == null)
            {
                return;
            }
            AccessibilityMgr.Output(null, LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_DUOS_GAMEPLAY_TEAMMATE_CHOSE_HERO, AccessibleSpeechUtils.GetEntityName(entity)));
        }
    }
}
