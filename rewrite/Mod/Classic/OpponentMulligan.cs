using System;
using System.Collections.Generic;
using System.Linq;
using Text = HearthstoneAccess.Core.Text;

// New in the rewrite (not build 54): which of the opponent's starting cards they kept. Sighted players see the
// replaced cards go back into the deck. The opponent's dealt cards are remembered in hand order; once their mulligan is
// done, the ones still in hand were kept. It's said only after your own mulligan is done, so it never comes while
// you're still choosing. ClassicHooks.Frame runs it each frame in a match. Add-ons can read Kept and Replaced.
namespace Accessibility
{
    internal static class OpponentMulligan
    {
        private static readonly List<int> s_dealt = new List<int>();
        private static readonly HashSet<int> s_kept = new HashSet<int>();
        private static readonly HashSet<int> s_replaced = new HashSet<int>();
        private static bool s_resolved, s_announced;
        private static int s_gameId = -1;

        // The opponent's starting cards they kept and the ones they put back (entity IDs), once known
        internal static IReadOnlyCollection<int> Kept => s_kept;
        internal static IReadOnlyCollection<int> Replaced => s_replaced;
        internal static bool Resolved => s_resolved;

        // Where a kept card was in the opponent's starting hand ("first" to "tenth"; never more in a mulligan)
        private static string Ordinal(int i)
        {
            switch (i)
            {
                case 0: return Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MULLIGAN_FIRST", "first");
                case 1: return Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MULLIGAN_SECOND", "second");
                case 2: return Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MULLIGAN_THIRD", "third");
                case 3: return Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MULLIGAN_FOURTH", "fourth");
                case 4: return Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MULLIGAN_FIFTH", "fifth");
                case 5: return Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MULLIGAN_SIXTH", "sixth");
                case 6: return Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MULLIGAN_SEVENTH", "seventh");
                case 7: return Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MULLIGAN_EIGHTH", "eighth");
                case 8: return Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MULLIGAN_NINTH", "ninth");
                case 9: return Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MULLIGAN_TENTH", "tenth");
                default: return (i + 1).ToString();
            }
        }

        private static void Reset()
        {
            s_dealt.Clear();
            s_kept.Clear();
            s_replaced.Clear();
            s_resolved = s_announced = false;
        }

        internal static void Frame()
        {
            var state = GameState.Get();
            if (state == null)
            {
                return;
            }
            // A new game: GameState is a new object each game
            int gameId = state.GetHashCode();
            if (gameId != s_gameId)
            {
                s_gameId = gameId;
                Reset();
            }
            if (s_announced || GameMgr.Get().IsBattlegrounds() || state.GetBooleanGameOption(GameEntityOption.MULLIGAN_HAS_HERO_LOBBY))
            {
                return;
            }
            var opponent = state.GetOpposingSidePlayer();
            var me = state.GetFriendlySidePlayer();
            if (opponent == null || me == null)
            {
                return;
            }
            var theirState = (TAG_MULLIGAN)opponent.GetTag(GAME_TAG.MULLIGAN_STATE);
            // Remember the dealt cards in hand order, once, when your own choice starts: everything is dealt by then and
            // the game applies the opponent's replacements only when the mulligan ends (it gives them the Coin and the
            // new cards before taking the old ones back, so a list kept up to date would count those as kept). The
            // Coin is never one of them.
            if (s_dealt.Count == 0)
            {
                var mm = MulliganManager.Get();
                if (s_resolved || mm == null || !mm.IsMulliganActive() || !mm.Field<bool>("m_waitingForUserInput"))
                {
                    return;
                }
                var hand = opponent.GetHandZone()?.GetCards();
                if (hand == null || hand.Count == 0)
                {
                    return;
                }
                // The opponent's Coin is hidden from you, so its card ID can't tell; the game's mulligan screen knows
                // which of their starting cards it is (the last one, when you go first)
                Entity gameCoin = null;
                int coinIndex = mm.Field<int>("m_coinCardIndex");
                var startingOpp = mm.Field<List<Card>>("m_startingOppCards");
                if (coinIndex >= 0 && startingOpp != null && coinIndex < startingOpp.Count)
                {
                    gameCoin = startingOpp[coinIndex]?.GetEntity();
                }
                s_dealt.AddRange(hand.Select(c => c.GetEntity()).Where(e => e != null && e != gameCoin && !IsCoin(e))
                    .OrderBy(e => e.GetZonePosition()).Select(e => e.GetEntityId()));
                HearthstoneAccess.ModLog.Info($"opponent mulligan: {s_dealt.Count} dealt cards remembered ({string.Join(", ", s_dealt)})");
                return;
            }
            if (!s_resolved && theirState != TAG_MULLIGAN.DONE)
            {
                return;
            }
            if (s_dealt.Count == 0)
            {
                return;
            }
            if (!s_resolved)
            {
                foreach (var id in s_dealt)
                {
                    var entity = state.GetEntity(id);
                    if (entity != null && entity.GetZone() == TAG_ZONE.HAND)
                    {
                        s_kept.Add(id);
                    }
                    else
                    {
                        s_replaced.Add(id);
                    }
                }
                s_resolved = true;
                HearthstoneAccess.ModLog.Info($"opponent mulligan: kept {string.Join(", ", s_kept)}, replaced {string.Join(", ", s_replaced)}");
            }
            // Not while you're still choosing your own
            if ((TAG_MULLIGAN)me.GetTag(GAME_TAG.MULLIGAN_STATE) != TAG_MULLIGAN.DONE && state.IsMulliganPhase())
            {
                return;
            }
            s_announced = true;
            AccessibilityMgr.Output(AccessibleGameplay.Get(), Describe());
        }

        private static string s_coinName;

        // The Coin (any of its cosmetic versions): visible to both players
        private static bool IsCoin(Entity entity)
        {
            var cardId = entity.IsHidden() ? null : entity.GetCardId();
            if (string.IsNullOrEmpty(cardId))
            {
                return false;
            }
            if (cardId.StartsWith("GAME_005"))
            {
                return true;
            }
            if (s_coinName == null)
            {
                s_coinName = DefLoader.Get().GetEntityDef("GAME_005")?.GetName() ?? "";
            }
            return s_coinName.Length > 0 && DefLoader.Get().GetEntityDef(cardId)?.GetName() == s_coinName;
        }

        internal static string Describe()
        {
            if (s_replaced.Count == 0)
            {
                return s_dealt.Count == 1 ? Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MULLIGAN_OPPONENT_KEPT_CARD", "Your opponent kept their card.") : Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MULLIGAN_OPPONENT_KEPT_ALL", "Your opponent kept all {0} cards.", s_dealt.Count);
            }
            if (s_kept.Count == 0)
            {
                return s_dealt.Count == 1 ? Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MULLIGAN_OPPONENT_REPLACED_CARD", "Your opponent replaced their card.") : Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MULLIGAN_OPPONENT_REPLACED_ALL", "Your opponent replaced all {0} cards.", s_dealt.Count);
            }
            var positions = new List<string>();
            for (int i = 0; i < s_dealt.Count; i++)
            {
                if (s_kept.Contains(s_dealt[i]))
                {
                    positions.Add(Ordinal(i));
                }
            }
            return positions.Count == 1
                ? Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MULLIGAN_OPPONENT_KEPT_ONE", "Your opponent kept their {0} card.", AccessibleSpeechUtils.HumanizeList(positions))
                : Text.Get("ACCESSIBILITY_REWRITE_GAMEPLAY_MULLIGAN_OPPONENT_KEPT_SOME", "Your opponent kept their {0} cards.", AccessibleSpeechUtils.HumanizeList(positions));
        }
    }
}
