using System;
using System.Collections.Generic;

namespace Accessibility
{
    class AccessibleGameplayUtils
    {
        internal static bool IsPlayingTutorial()
        {
            return GameState.Get().GetGameEntity() is Tutorial_MissionEntity;
        }

        internal static bool IsPlayingBattlegrounds()
        {
            return GameMgr.Get().IsPlayingBattlegrounds();
        }

        // Hearthstone Duos (the 2v2 Tavern Brawl, rewrite 9 December 2026): the game shows your ally's board by swapping
        // in their whole game, where you aren't a player. True while that's what the game holds (or the boards are being
        // swapped), so nothing from it is taken as your own game. See AccessibleGameplay.Track2v2Board.
        internal static bool IsAwayFromOwnBoardIn2v2()
        {
            var mgr = GameMgr.Get();
            var state = GameState.Get();
            return mgr != null && state != null && mgr.Is2v2Game() && !mgr.IsSpectator() && state.GetLocalSidePlayer() == null;
        }

        internal static bool IsInBattlegroundsShopPhase()
		{
			// Timewarped tavern happens between phases.
            return IsPlayingBattlegrounds() && (IsInBattlegroundsPhase(1) || ChoiceCardMgr.Get().IsFriendlyShopChoice());
		}

        internal static bool IsInBattlegroundsCombatPhase()
		{
            return IsPlayingBattlegrounds() && IsInBattlegroundsPhase(2);
		}

        private static bool IsInBattlegroundsPhase(int phaseId)
		{
            var gameEntity = GameState.Get().GetGameEntity() as TB_BaconShop;

            return gameEntity.GetCurPhase() == phaseId;
		}

		internal static bool IsFindingOrPlayingBattlegrounds()
		{
			if (GameMgr.Get().IsFindingGame())
			{
				return GameMgr.Get().IsPlayingBattlegrounds();
			}
            else
			{
				return IsPlayingBattlegrounds();
			}
		}

		private static HashSet<string> s_battlegroundsSpecialCards = new HashSet<string>()
		{
			"TB_BaconShopTechUp02_Button", "TB_BaconShopTechUp03_Button", "TB_BaconShopTechUp04_Button", "TB_BaconShopTechUp05_Button", "TB_BaconShopTechUp06_Button",
			"TB_BaconShopLockAll_Button", "TB_BaconShop_DragBuy", "TB_BaconShop_DragSell",
			"TB_BaconShop_1p_Reroll_Button", "TB_BaconShop_8p_Reroll_Button", "TB_BaconShop_DragBuy_Spell", // TODO: Check if there's others
		};

		internal static bool IsBattlegroundsSpecialCard(Entity card)
		{
			if (card == null)
			{
                return false;
			}

			return s_battlegroundsSpecialCards.Contains(card.GetCardId());
		}

		internal static bool ShouldNarrateBattlegroundsAttackPhase()
		{
			return HsaOptions.GetBool("ACCESSIBILITY_BATTLEGROUNDS_NARRATE_ATTACKS", true);
		}

		internal static bool ToggleBattlegroundsAttackPhaseNarration()
		{
			var curState = ShouldNarrateBattlegroundsAttackPhase();
			var newState = !curState;

			HsaOptions.Set("ACCESSIBILITY_BATTLEGROUNDS_NARRATE_ATTACKS", newState);

			return newState;
		}
	}
}
