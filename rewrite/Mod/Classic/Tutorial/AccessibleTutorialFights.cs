using System;
using System.Collections;
using UnityEngine;

// Build 54's spoken walkthrough for the three tutorial fights (its additions to Tutorial_Fight_001/002/003 and the
// Speak helpers it added to Tutorial_Dungeon), moved out of the game classes. Each part ran at the end of a turn's,
// mission event's or played card's script; ClassicTutorial.cs runs it there (the game's script first, then this,
// inside the same coroutine, so the game waits for it as it did). The fields build 54 added to the fights are here.
// Rewrite fix (12 December 2026): the pauses between the tutorial's
// lines are in real seconds (WaitForSecondsRealtime). Build 54's WaitForSeconds follows the game's clock, which can run
// faster than real time, so the lines could come one on top of the other.
namespace Accessibility
{
    internal static class AccessibleTutorialFights
    {
        // Tutorial_Dungeon's helpers
        private static void Speak(LocalizationKey key) => Speak(LocalizationUtils.Get(key));

        private static void Speak(LocalizationKey key, params object[] args) => Speak(LocalizationUtils.Format(key, args));

        internal static void Speak(string text) => AccessibilityMgr.Output(AccessibleGameplay.Get(), text);

        private static void SpeakAndSetHelp(LocalizationKey key)
        {
            string text = LocalizationUtils.Get(key);
            Speak(text);
            AccessibilityMgr.OverrideHelpSpeech(text);
        }

        private static void SpeakAndSetHelp(LocalizationKey key, params object[] args)
        {
            string text = LocalizationUtils.Format(key, args);
            Speak(text);
            AccessibilityMgr.OverrideHelpSpeech(text);
        }

        // Tutorial_Fight_001's fields (reset for each game)
        internal static bool m_waitingForCardRead;
        internal static bool m_waitingForMinionSummoned;
        internal static bool m_waitingForMinionKilled;
        internal static bool m_waitingForOpponentHeroAttacked;
        private static bool m_hasSeenChargeHint;
        // Tutorial_Fight_002: the Frostwolf Warlord's taunt help, once
        private static bool m_hasSpokenTauntHelp;

        internal static void Reset()
        {
            m_waitingForCardRead = m_waitingForMinionSummoned = m_waitingForMinionKilled = m_waitingForOpponentHeroAttacked = false;
            m_hasSeenChargeHint = m_hasSpokenTauntHelp = false;
        }

        // ---------- Tutorial_Fight_001 (Rexxar) ----------

        // The end of HandleStartOfTurnWithTiming's case for this turn
        internal static IEnumerator Fight1StartOfTurn(int turn)
        {
            switch (turn)
            {
                case 1:
                    return Fight1Turn1();
                case 3:
                    return Fight1Turn3();
                case 5:
                    return Fight1Turn5();
            }
            return null;
        }

	private static IEnumerator Fight1Turn1()
	{
			Speak(LocalizationKey.TUTORIAL_HOGGER_2_0);	// When a turn starts, you always begin by drawing a card from your deck. Let's see the one we just drew
			SpeakAndSetHelp(LocalizationKey.TUTORIAL_HOGGER_2_1, AccessibleKey.SEE_PLAYER_HAND);	// Press C to look at the cards in your hand

			var ManaWyrm = GameState.Get().GetFriendlySidePlayer().GetHandZone().GetFirstCard();
			AccessibleCard accessibleManaWyrm = null;
			bool waitingForCardSelected = true;

			AccessibleGameplay.Get().RegisterCardSelectedListener(ManaWyrm, delegate (AccessibleCard ac) {
				accessibleManaWyrm = ac;
				waitingForCardSelected = false;
			});
			yield return new WaitWhile(() => waitingForCardSelected);
			yield return new WaitForSecondsRealtime(3f);

			SpeakAndSetHelp(LocalizationKey.GAMEPLAY_READ_CARD_HELP);	// Use the up and down arrow keys to read this card
			m_waitingForCardRead = true;
			accessibleManaWyrm.RegisterFinishReadListener(delegate {
				m_waitingForCardRead = false;
			});
			yield return new WaitWhile(() => m_waitingForCardRead);
			yield return new WaitForSecondsRealtime(1f);

			Speak(LocalizationKey.NEW_TUTORIAL_REXXAR_2_2);	// Ok, so... This card is a minion named Mana Wyrm
			Speak(LocalizationKey.TUTORIAL_HOGGER_2_2B);	// Minions are creatures that you can summon onto the battlefield to fight for your Hero
			Speak(LocalizationKey.NEW_TUTORIAL_REXXAR_2_2D);	// This one has 1 attack and 2 health
			Speak(LocalizationKey.TUTORIAL_HOGGER_2_3);	// Let's start by summoning this minion
			Speak(LocalizationKey.TUTORIAL_HOGGER_2_4, AccessibleKey.CONFIRM);	// Press Enter to do so
			AccessibilityMgr.OverrideHelpSpeech(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PRESS_ENTER_TO_SUMMON_THIS_MINION, AccessibleKey.CONFIRM));

			bool waitingForStartSummon = true;
			AccessibleGameplay.Get().RegisterSummoningCardListener(ManaWyrm, delegate {
				waitingForStartSummon = false;
			});
			yield return new WaitWhile(() => waitingForStartSummon);
			yield return new WaitForSecondsRealtime(1f);

			SpeakAndSetHelp(LocalizationKey.TUTORIAL_HOGGER_2_5, AccessibleKey.CONFIRM, AccessibleKey.BACK);	// Press Enter to confirm or Backspace to cancel
			m_waitingForMinionSummoned = true;
			yield return new WaitWhile(() => m_waitingForMinionSummoned);
			yield return new WaitForSecondsRealtime(1f);
			Speak(LocalizationKey.TUTORIAL_HOGGER_2_6);	// Minions must wait a turn to attack once they're summoned, so we have nothing left to do
			SpeakAndSetHelp(LocalizationKey.GAMEPLAY_END_TURN_HELP, AccessibleKey.END_TURN);	// Press E to end your turn
	}

	private static IEnumerator Fight1Turn3()
	{
			Speak(LocalizationKey.NEW_TUTORIAL_REXXAR_4_0);	// You've got another card! Can you find out what it does?
			// Rewrite fix (2 December 2026): build 54 named Enter here; the hand is C, as this message says everywhere else
			AccessibilityMgr.OverrideHelpSpeech(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_SEE_PLAYER_HAND_HELP, AccessibleKey.SEE_PLAYER_HAND));
			bool waitingForArcaneBoltRead = true;
			AccessibleGameplay.Get().RegisterCardSelectedListener(GameState.Get().GetFriendlySidePlayer().GetHandZone().GetFirstCard(), delegate(AccessibleCard ac) {
				AccessibilityMgr.OverrideHelpSpeech(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_READ_CARD_HELP));
				ac.RegisterFinishReadListener(delegate {
					waitingForArcaneBoltRead = false;
				});
			});
			yield return new WaitWhile(() => waitingForArcaneBoltRead);
			yield return new WaitForSecondsRealtime(1f);

			Speak(LocalizationKey.NEW_TUTORIAL_REXXAR_4_1, AccessibleKey.CONFIRM);	// This spell is perfect for dealing with Huffer! Press enter to play it
			AccessibilityMgr.OverrideHelpSpeech(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_PLAY_CARD_HELP, AccessibleKey.CONFIRM));
			yield return new WaitUntil(GameState.Get().IsInTargetMode);
			yield return new WaitForSecondsRealtime(1f);
			Speak(LocalizationKey.NEW_TUTORIAL_REXXAR_4_2, AccessibleKey.CONFIRM);	// Select the enemy minion and press enter to target it
			AccessibilityMgr.OverrideHelpSpeech(LocalizationUtils.Format(LocalizationKey.NEW_TUTORIAL_REXXAR_4_2_HELP, AccessibleKey.SEE_OPPONENT_MINIONS, AccessibleKey.CONFIRM));
			m_waitingForMinionKilled = true;
			yield return new WaitWhile(() => m_waitingForMinionKilled);
			AccessibilityMgr.ResetHelpSpeech();
			yield return new WaitForSecondsRealtime(3f);

			Speak(LocalizationKey.TUTORIAL_NICE_JOB);
			Speak(LocalizationKey.NEW_TUTORIAL_REXXAR_4_3);	// Now, let's learn how to check your health
			SpeakAndSetHelp(LocalizationKey.GAMEPLAY_SEE_PLAYER_HERO_HELP, AccessibleKey.SEE_PLAYER_HERO);
			bool waitingForFriendlyHeroSelected = true;
			bool waitingForFriendlyHeroRead = true;
			AccessibleGameplay.Get().RegisterCardSelectedListener(GameState.Get().GetFriendlySidePlayer().GetHeroCard(), delegate(AccessibleCard ac) {
				waitingForFriendlyHeroSelected = false;
				ac.RegisterFinishReadListener(delegate {
					waitingForFriendlyHeroRead = false;
				});
			});
			yield return new WaitWhile(() => waitingForFriendlyHeroSelected);
			yield return new WaitForSecondsRealtime(1f);

			SpeakAndSetHelp(LocalizationKey.TUTORIAL_HOGGER_3_2);	// Use the up and down arrow keys to read your hero card
			yield return new WaitWhile(() => waitingForFriendlyHeroRead);
			yield return new WaitForSecondsRealtime(1f);
			Speak(LocalizationKey.NEW_TUTORIAL_REXXAR_4_5);	// If your Hero runs out of health, you lose
			Speak(LocalizationKey.TUTORIAL_HOGGER_3_4, AccessibleKey.SEE_OPPONENT_HERO);	// Let's look at your opponent's hero now. Press F
			AccessibilityMgr.OverrideHelpSpeech(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_SEE_OPPONENT_HERO_HELP, AccessibleKey.SEE_OPPONENT_HERO));
			bool waitingForOpponentHeroSelected = true;
			bool waitingForOpponentHeroRead = true;
			AccessibleGameplay.Get().RegisterCardSelectedListener(GameState.Get().GetOpposingSidePlayer().GetHeroCard(), delegate(AccessibleCard ac) {
				waitingForOpponentHeroSelected = false;
				ac.RegisterFinishReadListener(delegate {
					waitingForOpponentHeroRead = false;
				});
			});
			yield return new WaitWhile(() => waitingForOpponentHeroSelected);
			yield return new WaitForSecondsRealtime(1f);

			Speak(LocalizationKey.TUTORIAL_HOGGER_3_5);	// Can you find how much health he has?
			AccessibilityMgr.OverrideHelpSpeech(LocalizationUtils.Get(LocalizationKey.TUTORIAL_HOGGER_3_5_HELP));
			yield return new WaitWhile(() => waitingForOpponentHeroRead);
			yield return new WaitForSecondsRealtime(1f);
			Speak(LocalizationKey.TUTORIAL_HOGGER_3_6);	// Once your opponent's Hero runs out of health, you win
			AccessibilityMgr.ResetHelpSpeech();
			yield return new WaitForSecondsRealtime(3f);

			Speak(LocalizationKey.NEW_TUTORIAL_REXXAR_4_9, AccessibleKey.CONFIRM);	// Your mana wyrm is now ready to attack. Select it and press enter.
			AccessibilityMgr.OverrideHelpSpeech(LocalizationUtils.Format(LocalizationKey.TUTORIAL_HOGGER_4_11_HELP, AccessibleKey.SEE_PLAYER_MINIONS, AccessibleKey.CONFIRM));
			yield return new WaitUntil(GameState.Get().IsInTargetMode);
			yield return new WaitForSecondsRealtime(1f);
			Speak(LocalizationKey.NEW_TUTORIAL_REXXAR_4_10);	// Can you attack your opponent's hero?
			AccessibilityMgr.OverrideHelpSpeech(LocalizationUtils.Format(LocalizationKey.NEW_TUTORIAL_REXXAR_4_10_HELP, AccessibleKey.SEE_OPPONENT_HERO, AccessibleKey.CONFIRM));
			m_waitingForOpponentHeroAttacked = true;
			yield return new WaitWhile(() => m_waitingForOpponentHeroAttacked);
			yield return new WaitForSecondsRealtime(3f);
			Speak(LocalizationKey.TUTORIAL_NICE_ONE);
			Speak(LocalizationKey.NEW_TUTORIAL_REXXAR_4_11);	// Remember how to end your turn?
			AccessibilityMgr.OverrideHelpSpeech(LocalizationUtils.Format(LocalizationKey.GAMEPLAY_END_TURN_HELP, AccessibleKey.END_TURN));
	}

	private static IEnumerator Fight1Turn5()
	{
			Speak(LocalizationKey.TUTORIAL_HOGGER_6_1);	// Looks like you got another minion
			Speak(LocalizationKey.TUTORIAL_HOGGER_6_2);	// This means you have two possible options right now
			Speak(LocalizationKey.NEW_TUTORIAL_REXXAR_6_3);	// You can either summon the minion you just got, or use the one you already have on the batlefield to launch an attack
			Speak(LocalizationKey.TUTORIAL_HOGGER_6_4, AccessibleKey.SEE_PLAYER_HAND, AccessibleKey.SEE_PLAYER_MINIONS);	// One way to do this would be using keys such as C to look at your hand or B to look at your summoned minions
			Speak(LocalizationKey.TUTORIAL_HOGGER_6_5);	// However, there's an easier way to do it
			SpeakAndSetHelp(LocalizationKey.TUTORIAL_HOGGER_6_6, AccessibleKey.READ_NEXT_VALID_ITEM);	// Press tab

			bool waitingForArcaneServantSelected = true;
			Card arcaneServant = GameState.Get().GetFriendlySidePlayer().GetHandZone().GetFirstCard();
			AccessibleGameplay.Get().RegisterCardSelectedListener(arcaneServant, delegate(AccessibleCard ac) {
				waitingForArcaneServantSelected = false;
			});
			yield return new WaitWhile(() => waitingForArcaneServantSelected);
			yield return new WaitForSecondsRealtime(3f);

			Speak(LocalizationKey.TUTORIAL_HOGGER_6_7);	// You're now looking at your first option, which would be to summon the minion you just got
			Speak(LocalizationKey.TUTORIAL_HOGGER_6_8, AccessibleKey.READ_NEXT_VALID_ITEM);	// Try pressing tab again
			bool waitingForManaWyrmSelected = true;
			AccessibleGameplay.Get().RegisterCardSelectedListener(GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetFirstCard(), delegate(AccessibleCard ac) {
				waitingForManaWyrmSelected = false;
			});
			yield return new WaitWhile(() => waitingForManaWyrmSelected);
			yield return new WaitForSecondsRealtime(3f);

			Speak(LocalizationKey.NEW_TUTORIAL_REXXAR_6_9);	// You're now looking at your second option, which would be to attack with the minion you have on the battlefield
			Speak(LocalizationKey.TUTORIAL_HOGGER_6_10, AccessibleKey.READ_NEXT_VALID_ITEM);	// You can always use tab to go through your valid options, so make sure to remember this key!
			AccessibilityMgr.ResetHelpSpeech();
			yield return new WaitForSecondsRealtime(3f);

			Speak(LocalizationKey.TUTORIAL_HOGGER_6_12);	// Alright. Let's begin by summoning the minion we just got
			bool waitingForSummoningMinion = true;
			AccessibilityMgr.OverrideHelpSpeech(LocalizationUtils.Format(LocalizationKey.TUTORIAL_HOGGER_6_12_HELP, AccessibleKey.READ_NEXT_VALID_ITEM, AccessibleKey.SEE_PLAYER_HAND, AccessibleKey.CONFIRM));
			AccessibleGameplay.Get().RegisterSummoningCardListener(arcaneServant, delegate {
				waitingForSummoningMinion = false;
				AccessibilityMgr.ResetHelpSpeech();
			});
			yield return new WaitWhile(() => waitingForSummoningMinion);
			yield return new WaitForSecondsRealtime(1f);
			Speak(LocalizationKey.TUTORIAL_HOGGER_4_2);	// When you already have minions on the battlefield, you can use the left and right arrow keys to select where the new minion will be placed
			m_waitingForMinionSummoned = true;
			yield return new WaitWhile(() => m_waitingForMinionSummoned);
			yield return new WaitForSecondsRealtime(3f);

			Speak(LocalizationKey.TUTORIAL_HOGGER_6_13);	// Let's try to attack with our other minion now
			AccessibilityMgr.OverrideHelpSpeech(LocalizationUtils.Format(LocalizationKey.TUTORIAL_HOGGER_6_13_HELP, AccessibleKey.READ_NEXT_VALID_ITEM, AccessibleKey.SEE_PLAYER_MINIONS, AccessibleKey.CONFIRM));
			m_waitingForOpponentHeroAttacked = true;
			yield return new WaitWhile(() => m_waitingForOpponentHeroAttacked);
			AccessibilityMgr.ResetHelpSpeech();
			yield return new WaitForSecondsRealtime(3f);

			Speak(LocalizationKey.TUTORIAL_HOGGER_8_1);	// I'll let you continue playing by yourself. Just let me know if you need anything
	}

        // Build 54's RespondToPlayedCardWithTiming for the first fight (after the game's own response)
        internal static IEnumerator Fight1CardPlayed(Entity entity)
        {
            if (entity.GetCardId() == "TUTR_NEW1_034")
            {
                return DoBattlefieldTutorial(entity.GetCard());
            }
            if (entity.GetCardId() == "TUTR_CS2_171t2" && !m_hasSeenChargeHint)
            {
                return DoChargeHint();
            }
            return null;
        }

	private static IEnumerator DoBattlefieldTutorial(Card huffer)
	{
		GameState.Get().SetBusy(busy: true);
		yield return new WaitForSecondsRealtime(1f);
		Speak(LocalizationKey.NEW_TUTORIAL_REXXAR_3_0);	// Your opponent has summoned a minion of his own
		Speak(LocalizationKey.TUTORIAL_HOGGER_4_5);	// Let's learn how to navigate the battlefield
		Speak(LocalizationKey.NEW_TUTORIAL_REXXAR_3_2, AccessibleKey.SEE_OPPONENT_MINIONS);	// Press G to look at your opponent's minions
		AccessibilityMgr.OverrideHelpSpeech(LocalizationUtils.Format(LocalizationKey.NEW_TUTORIAL_REXXAR_3_2, AccessibleKey.SEE_OPPONENT_MINIONS));
		bool waitingForHufferSelected = true;
		AccessibleCard accessibleHuffer = null;
		AccessibleGameplay.Get().RegisterCardSelectedListener(huffer, delegate(AccessibleCard ac) {
			waitingForHufferSelected = false;
			accessibleHuffer = ac;
		});
		yield return new WaitWhile(() => waitingForHufferSelected);
		AccessibilityMgr.ResetHelpSpeech();
		yield return new WaitForSecondsRealtime(3f);

		Speak(LocalizationKey.TUTORIAL_HOGGER_4_9);	// Can you read this minion by yourself?
		AccessibilityMgr.OverrideHelpSpeech(LocalizationUtils.Get(LocalizationKey.GAMEPLAY_READ_CARD_HELP));
		bool waitingForCardRead = true;
		accessibleHuffer.RegisterFinishReadListener(delegate {
			waitingForCardRead = false;
		});
		yield return new WaitWhile(() => waitingForCardRead);
		AccessibilityMgr.ResetHelpSpeech();
		yield return new WaitForSecondsRealtime(1f);

		Speak(LocalizationKey.NEW_TUTORIAL_REXXAR_3_4, AccessibleKey.SEE_PLAYER_MINIONS);	// Now let's look at your minions. Press B to do so
		AccessibilityMgr.OverrideHelpSpeech(LocalizationUtils.Format(LocalizationKey.NEW_TUTORIAL_REXXAR_3_4, AccessibleKey.SEE_PLAYER_MINIONS));
		bool waitingForManaWyrmSelected = true;
		AccessibleGameplay.Get().RegisterCardSelectedListener(GameState.Get().GetFriendlySidePlayer().GetBattlefieldZone().GetFirstCard(), delegate(AccessibleCard ac) {
			waitingForManaWyrmSelected = false;
		});
		yield return new WaitWhile(() => waitingForManaWyrmSelected);
		AccessibilityMgr.ResetHelpSpeech();
		yield return new WaitForSecondsRealtime(3f);
		Speak(LocalizationKey.NEW_TUTORIAL_REXXAR_3_5);	// When there is more than one minion, you can use the left and right arrow keys to move between them
		yield return new WaitForSecondsRealtime(3f);
		Speak(LocalizationKey.TUTORIAL_HOGGER_3_7);	// Let's carry on
		GameState.Get().SetBusy(busy: false);
	}

	private static IEnumerator DoChargeHint()
	{
		GameState.Get().SetBusy(busy: true);
		yield return new WaitForSecondsRealtime(1f);
		Speak(LocalizationKey.NEW_TUTORIAL_REXXAR_7_0);
		yield return new WaitForSecondsRealtime(3f);
		m_hasSeenChargeHint = true;
		GameState.Get().SetBusy(busy: false);
	}

        // ---------- Tutorial_Fight_002 (Garrosh) ----------

        // HandleMissionEventWithTiming 651: the hero power (its visual popup is left out, ClassicTutorial.cs)
        internal static void Fight2HeroPower()
        {
					Speak(LocalizationKey.TUTORIAL_HEMET_HERO_POWER_HELP);  // From now on, your Hero and your opponent's Hero will normally have a Hero Power
					Speak(LocalizationKey.TUTORIAL_HEMET_HERO_POWER_HELP_B);    // Every Hero has its own Hero Power and you can use it once per turn
					Speak(LocalizationKey.TUTORIAL_HEMET_HERO_POWER_HELP_C, AccessibleKey.SEE_PLAYER_HERO_POWER, AccessibleKey.SEE_OPPONENT_HERO_POWER);
        }

        // HandleStartOfTurnWithTiming, turn 1: after the mana popup
        internal static void Fight2SeeMana()
        {
					Speak(LocalizationKey.TUTORIAL_MILLHOUSE_SEE_MANA_HELP, AccessibleKey.SEE_PLAYER_MANA);
        }

        // RespondToPlayedCardWithTiming: the opponent's Frostwolf Warlord, the first time (the game was kept busy)
        internal static IEnumerator Fight2CardPlayed(Entity entity)
        {
            if (entity.GetCardId() != "TUTR_OG_218" || m_hasSpokenTauntHelp)
            {
                return null;
            }
            m_hasSpokenTauntHelp = true;
            return Fight2TauntHelp();
        }

        private static IEnumerator Fight2TauntHelp()
        {
            GameState.Get().SetBusy(busy: true);
					yield return new WaitForSecondsRealtime(3f);
					Speak(LocalizationKey.NEW_TUTORIAL_GARROSH_TAUNT_HELP); // This frostwolf warmaster your opponent just summoned has an ability named Taunt
					Speak(LocalizationKey.TUTORIAL_MUKLA_TAUNT_HELP_B); // Minions with Taunt must always be killed before you can attack anyone else
					Speak(LocalizationKey.TUTORIAL_MUKLA_TAUNT_HELP_C); // Taunt is an important ability as it can be used to protect your Hero
					yield return new WaitForSecondsRealtime(7f);
            GameState.Get().SetBusy(busy: false);
        }

	internal static IEnumerator DoGarroshIntro()
	{
		GameState.Get().SetBusy(busy: true);
		yield return new WaitForSecondsRealtime(10f);
		Speak(LocalizationKey.TUTORIAL_MUKLA_START);    // In this game, you'll see some cards with abilities you haven't seen before
		Speak(LocalizationKey.TUTORIAL_MUKLA_START_B, AccessibleKey.READ_TOOLTIP);  // If you run into something you don't understand when reading a card such as Charge or Taunt, press {0} to get more information
		Speak(LocalizationKey.TUTORIAL_MUKLA_START_C, AccessibleKey.CONFIRM);   // Press enter whenever you're ready to start
		bool waitingForEnter = true;
		AccessibilityMgr.WaitForForcedKey(AccessibleKey.CONFIRM, delegate
		{
			waitingForEnter = false;
		});
		yield return new WaitWhile(() => waitingForEnter);
		GameState.Get().SetBusy(busy: false);
	}

        // ---------- Tutorial_Fight_003 (the Lich King) ----------

        // Build 54's RespondToPlayedCardWithTiming for the third fight (after the game's own response): a weapon
        internal static IEnumerator Fight3CardPlayed(Entity entity)
        {
            return entity.GetCardType() == TAG_CARDTYPE.WEAPON ? Fight3Weapon() : null;
        }

        private static IEnumerator Fight3Weapon()
        {
			GameState.Get().SetBusy(busy: true);
			yield return new WaitForSecondsRealtime(3f);
			Speak(LocalizationKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP);	// It looks like your opponent equipped a weapon
			Speak(LocalizationKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_B);	// Weapons are special cards which can be equipped by heroes
			Speak(LocalizationKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_C);	// Each weapon has some attack and some durability
			Speak(LocalizationKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_D);	// Once equipped, heroes can attack other characters during their turn
			Speak(LocalizationKey.NEW_TUTORIAL_LICH_KING_WEAPON_EQUIPPED_HELP_E);	// Your opponent equipped Frostmourne, a weapon with 3 attack and 5 durability
			Speak(LocalizationKey.NEW_TUTORIAL_LICH_KING_WEAPON_EQUIPPED_HELP_F);	// This means your opponent's Hero will have 3 attack during his turn, and will be able to attack any of your characters
			Speak(LocalizationKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_G);	// Mages don't often use weapons, but you'll be able to play with some later on once you've unlocked other classes
			Speak(LocalizationKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_H, AccessibleKey.SEE_PLAYER_WEAPON, AccessibleKey.SEE_OPPONENT_WEAPON);	// You can press W at any time to see your weapon or Shift+W to see your opponent's one
			yield return new WaitForSecondsRealtime(17f);
			GameState.Get().SetBusy(busy: false);
        }
    }
}
