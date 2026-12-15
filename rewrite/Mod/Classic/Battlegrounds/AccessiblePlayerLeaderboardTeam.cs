using System;
using System.Collections.Generic;
using UnityEngine;

namespace Accessibility
{
    public abstract class AccessiblePlayerLeaderboardTeam : AccessibleItem
    {
        protected PlayerLeaderboardTeam m_team;

        internal AccessiblePlayerLeaderboardTeam(AccessibleComponent parent, PlayerLeaderboardTeam team) : base(parent)
        {
            m_team = team;
        }

        protected void AddCombatInfoLines(Entity heroEntity, List<string> ret)
        {
            var playerId = heroEntity.GetTag(GAME_TAG.PLAYER_ID);
            var combatHistory = PlayerLeaderboardManager.Get().GetRecentCombatHistoryForPlayer(playerId);

            if (combatHistory == null || combatHistory.Count == 0)
            {
                return;
            }

            var lastCombat = combatHistory[combatHistory.Count - 1];
            var winStreak = lastCombat.winStreak;
            var winStreakLabel = GameStrings.Get("GAMEPLAY_BACON_WIN_STREAK_ICON");
            ret.Add(AccessibleSpeechUtils.CombineWordsWithColon(winStreakLabel, winStreak.ToString()));

            var lastCombatToRead = Math.Max(0, combatHistory.Count - BattlegroundsGameExtensions.MAX_VISIBLE_COMBATS_PER_PANEL);

            for (int i = combatHistory.Count - 1; i >= lastCombatToRead; i--)
            {
                var combat = combatHistory[i];
                var combatSummary = FormatCombatSummary(combat);
                AccessibleCardUtils.AddLineIfExists(combatSummary, ret);
            }
        }

        protected string FormatCombatSummary(PlayerLeaderboardRecentCombatsPanel.RecentCombatInfo combat)
        {
            var opponentTile = PlayerLeaderboardManager.Get().GetTileForPlayerId(combat.opponentId);

            if (opponentTile == null)
            {
                // Can happen at the start of the game and during the tutorial
                AccessibilityUtils.LogDebug($"Attempted to format combat against null opponent. ownerId={combat.ownerId} opponentId={combat.opponentId} isDefeated={combat.isDefeated}");
                return null;
            }

            var opponentHeroName = opponentTile.GetHeroName();

            if (combat.damageTarget == combat.ownerId)
            {
                return LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_LEADERBOARDS_PLAYER_STATS_TOOK_DAMAGE, combat.damage, opponentHeroName);
            }
            else if (combat.damageTarget == combat.opponentId)
            {
                return LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_LEADERBOARDS_PLAYER_STATS_DEALT_DAMAGE, combat.damage, opponentHeroName);
            }
            else
            {
                return LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_LEADERBOARDS_PLAYER_STATS_TIED, opponentHeroName);
            }
        }

        protected string GetName(Entity heroEntity)
        {
            var playerId = heroEntity.GetTag(GAME_TAG.PLAYER_ID);
            var playerName = GameState.Get().GetGameEntity().GetBestNameForPlayer(playerId);
            var asHeroText = GameStrings.Format("GAMEPLAY_BACON_ALTERNATE_PLAYER_NAME", heroEntity.GetName());

            return $"{playerName} {asHeroText}";
        }

        protected string GetPlace()
        {
            int place = 8;
            foreach (var member in m_team.Members)
            {
                if (member != null && member.Entity != null)
                {
                    place = Math.Min(place, member.Entity.GetRealTimePlayerLeaderboardPlace());
                }
            }

            return BaconShopHelpers.GetPlaceString(place);
        }

        protected void AddHealthAndArmorLines(Entity heroEntity, List<string> ret)
        {
            if (heroEntity == null)
            {
                return;
            }

            // Note: Kel'Thuzad sometimes has negative health for a while which is just weird
            var health = Math.Max(0, heroEntity.GetCurrentHealth());

            ret.Add(LocalizationUtils.Format(LocalizationKey.READ_HERO_CARD_HEALTH, health));

            var armor = heroEntity.GetArmor();

            if (armor > 0)
            {
                ret.Add(LocalizationUtils.Format(LocalizationKey.READ_HERO_CARD_ARMOR, armor));
            }
        }

		internal List<Entity> GetHeroes()
		{
			List<Entity> list = new List<Entity>();
			if (m_team == null)
			{
				return list;
			}
			foreach (PlayerLeaderboardCard member in m_team.Members)
			{
				if (member != null && member.Entity != null)
				{
					list.Add(member.Entity);
				}
			}
			return list;
		}

        protected string GetTavernTier(Entity heroEntity)
        {
            var tier = heroEntity?.GetRealTimePlayerTechLevel() ?? 0;

            if (tier == 0)
            {
                return "";
            }

            return LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_READ_CARD_TIER, tier);
        }

        protected string GetRacesText(PlayerLeaderboardPlayerOverlay overlay)
        {
            var text = overlay?.RecentCombatsPanel()?.AccessibleRacesCounter();
            // Roadmap Phase 7, log only: the tribe as the panel picks it from the overlay's counts (Mod/MatchData.cs)
            HearthstoneAccess.Beside.Value("battlegrounds leaderboard", "main tribe", text, () => HearthstoneAccess.MatchData.MainTribe(overlay));
            return text;
        }

        protected string GetTriplesText(Entity heroEntity)
        {
            var triples = heroEntity.GetTag(GAME_TAG.PLAYER_TRIPLES);
            var triplesCreatedLabel = LocalizationUtils.Get(LocalizationKey.BATTLEGROUNDS_GAMEPLAY_LEADERBOARD_STATS_PLAYER_TRIPLES_CREATED);

            return AccessibleSpeechUtils.CombineWordsWithColon(triplesCreatedLabel, triples.ToString());
        }

        internal PlayerLeaderboardTeam Team => m_team;

        internal PlayerLeaderboardCard GetCard()
        {
            if (m_team == null)
            {
                return null;
            }
            foreach (var member in m_team.Members)
            {
                if (member != null && member.Entity != null)
                {
                    return member;
                }
            }
            return null;
        }
    }
}
