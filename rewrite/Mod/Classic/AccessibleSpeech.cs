using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using static Accessibility.HSASpeech;

namespace Accessibility
{
    public class AccessibleSpeech
    {
        #region Global
        public static string PRESS_ENTER_TO_START => LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_START, AccessibleKey.CONFIRM);
        public static string PRESS_ENTER_TO_CONTINUE => LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_CONTINUE, AccessibleKey.CONFIRM);
        public static string PRESS_CONFIRM_ONCE_DONE => LocalizationUtils.Format(LocalizationKey.PRESS_KEY_ONCE_DONE, AccessibleKey.CONFIRM);
        public static string PRESS_BACK_ONCE_DONE => LocalizationUtils.Format(LocalizationKey.PRESS_KEY_ONCE_DONE, AccessibleKey.BACK);
        public static string PRESS_BACK_TO_GO_BACK => LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_GO_BACK, AccessibleKey.BACK);

        public static HSASpeech PRESS_ENTER_TO_START_VOICE = CreateSpeech(L10N.Of(LocalizationKey.PRESS_KEY_TO_START, AccessibleKey.CONFIRM), $"Press {AccessibleKey.CONFIRM.ToEnglishString()} to start");
        #endregion

        #region Menus
        private static string MENU_HELP_NO_BACK_BUTTON => LocalizationUtils.Format(LocalizationKey.MENU_HELP_NO_BACK_BUTTON, AccessibleKey.CONFIRM);
        private static string MENU_HELP_WITH_BACK_BUTTON => LocalizationUtils.Format(LocalizationKey.MENU_HELP_WITH_BACK_BUTTON, AccessibleKey.CONFIRM, AccessibleKey.BACK);
        private static string MENU_HORIZONTAL_HELP_NO_BACK_BUTTON => LocalizationUtils.Format(LocalizationKey.MENU_HORIZONTAL_HELP_NO_BACK_BUTTON, AccessibleKey.CONFIRM);
        public static string MENU_ACHIEVEMENT_HELP => LocalizationUtils.Format(LocalizationKey.ACHIEVEMENT_LIST_HELP, AccessibleKey.CONFIRM, AccessibleKey.BACK, AccessibleKey.READ_NEXT_VALID_MENU_OPTION);
        private static string MENU_HORIZONTAL_HELP_WITH_BACK_BUTTON => LocalizationUtils.Format(LocalizationKey.MENU_HORIZONTAL_HELP_WITH_BACK_BUTTON, AccessibleKey.CONFIRM, AccessibleKey.BACK);
        public static string MENU_HELP(bool hasBackButton) => hasBackButton ? MENU_HELP_WITH_BACK_BUTTON : MENU_HELP_NO_BACK_BUTTON;
        public static string MENU_HORIZONTAL_HELP(bool hasBackButton) => hasBackButton ? MENU_HORIZONTAL_HELP_WITH_BACK_BUTTON : MENU_HORIZONTAL_HELP_NO_BACK_BUTTON;
        public static string MENU_OPTION(string optionName, int optionNumber, int optionsCount) => LocalizationUtils.Format(LocalizationKey.MENU_OPTION_FORMAT, optionName, optionNumber, optionsCount);
        public static string MENU_NO_ITEMS_HELP => AccessibleSpeechUtils.CombineSentences(LocalizedText.MENU_NO_ITEMS, PRESS_BACK_TO_GO_BACK);
        public static string OPTIONS_SCROLLBAR_STATE(float val) => $"{(int)Math.Round(val*100)}";
        #endregion

        #region Tutorial Progress Screen
        public static HSASpeech TUTORIAL_WELCOME_BACK = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_WELCOME_BACK), "Welcome back to the tutorial");
        #endregion

        #region Gameplay Help Speeches
        public static HSASpeech GAMEPLAY_SEE_PLAYER_HERO_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_SEE_PLAYER_HERO_HELP, AccessibleKey.SEE_PLAYER_HERO), $"Press {AccessibleKey.SEE_PLAYER_HERO.ToEnglishString()} to look at your hero");
        public static HSASpeech GAMEPLAY_SEE_OPPONENT_HERO_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_SEE_OPPONENT_HERO_HELP, AccessibleKey.SEE_OPPONENT_HERO), $"Press {AccessibleKey.SEE_OPPONENT_HERO.ToEnglishString()} to look at your opponent's hero");
        public static HSASpeech GAMEPLAY_READ_CARDS_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_READ_CARDS_HELP), "Use the up and down arrow keys to read cards");
        public static HSASpeech GAMEPLAY_CONFIRM_TO_ATTACK_TARGET = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_CONFIRM_TO_ATTACK_TARGET, AccessibleKey.CONFIRM), $"Press {AccessibleKey.CONFIRM.ToEnglishString()} to attack this target");

        public static HSASpeech GAMEPLAY_PRESS_ENTER_TO_SUMMON_THIS_MINION = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_PRESS_ENTER_TO_SUMMON_THIS_MINION, AccessibleKey.CONFIRM), $"Press {AccessibleKey.CONFIRM.ToEnglishString()} to summon this minion");

        // General gameplay ones
        public static HSASpeech GAMEPLAY_OPPONENT_TURN_VOICE = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_OPPONENT_TURN), $"Your opponent is playing");
        public static HSASpeech GAMEPLAY_CONFIRM_END_TURN_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_CONFIRM_END_TURN_HELP, AccessibleKey.CONFIRM, AccessibleKey.END_TURN), $"Press {AccessibleKey.CONFIRM.ToEnglishString()} or {AccessibleKey.END_TURN.ToEnglishString()} to end your turn. Press any other key to cancel");
        public static HSASpeech GAMEPLAY_SEE_VALID_OPTIONS = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_SEE_VALID_OPTIONS, AccessibleKey.READ_NEXT_VALID_ITEM), $"Use {AccessibleKey.READ_NEXT_VALID_ITEM.ToEnglishString()} to go through your valid options");
        public static HSASpeech GAMEPLAY_SEE_PLAYER_HAND_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_SEE_PLAYER_HAND_HELP, AccessibleKey.SEE_PLAYER_HAND), $"Press {AccessibleKey.SEE_PLAYER_HAND.ToEnglishString()} to look at your hand");
        public static HSASpeech GAMEPLAY_COUNT_OPPONENT_HAND_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_COUNT_OPPONENT_HAND_HELP, AccessibleKey.SEE_OPPONENT_HAND), $"Press {AccessibleKey.SEE_OPPONENT_HAND.ToEnglishString()} to count the cards in your opponent's hand");
        public static HSASpeech GAMEPLAY_SEE_PLAYER_MINIONS_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_SEE_PLAYER_MINIONS_HELP, AccessibleKey.SEE_PLAYER_MINIONS), $"Press {AccessibleKey.SEE_PLAYER_MINIONS.ToEnglishString()} to look at your summoned minions");
        public static HSASpeech GAMEPLAY_SEE_OPPONENT_MINIONS_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_SEE_OPPONENT_MINIONS_HELP, AccessibleKey.SEE_OPPONENT_MINIONS), $"Press {AccessibleKey.SEE_OPPONENT_MINIONS.ToEnglishString()} to look at your opponent's minions");
        public static HSASpeech GAMEPLAY_SEE_PLAYER_SECRETS_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_SEE_PLAYER_SECRETS_HELP, AccessibleKey.SEE_PLAYER_SECRETS), $"Press {AccessibleKey.SEE_PLAYER_SECRETS.ToEnglishString()} to look at your secrets");
        public static HSASpeech GAMEPLAY_COUNT_OPPONENT_SECRETS_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_COUNT_OPPONENT_SECRETS_HELP, AccessibleKey.SEE_OPPONENT_SECRETS), $"Press {AccessibleKey.SEE_OPPONENT_SECRETS.ToEnglishString()} to count your opponent's secrets");
        public static HSASpeech GAMEPLAY_READ_PLAYER_WEAPON_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_READ_PLAYER_WEAPON_HELP, AccessibleKey.SEE_PLAYER_WEAPON), $"Press {AccessibleKey.SEE_PLAYER_WEAPON.ToEnglishString()} to read your weapon");
        public static HSASpeech GAMEPLAY_READ_OPPONENT_WEAPON_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_READ_OPPONENT_WEAPON_HELP, AccessibleKey.SEE_OPPONENT_WEAPON), $"Press {AccessibleKey.SEE_OPPONENT_WEAPON.ToEnglishString()} to read your opponent's weapon");
        public static HSASpeech GAMEPLAY_READ_PLAYER_HERO_POWER_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_READ_PLAYER_HERO_POWER_HELP, AccessibleKey.SEE_PLAYER_HERO_POWER), $"Press {AccessibleKey.SEE_PLAYER_HERO_POWER.ToEnglishString()} to read your hero power");
        public static HSASpeech GAMEPLAY_READ_OPPONENT_HERO_POWER_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_READ_OPPONENT_HERO_POWER_HELP, AccessibleKey.SEE_OPPONENT_HERO_POWER), $"Press {AccessibleKey.SEE_OPPONENT_HERO_POWER.ToEnglishString()} to read your opponent's hero power");
        public static HSASpeech GAMEPLAY_COUNT_PLAYER_DECK_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_COUNT_PLAYER_DECK_HELP, AccessibleKey.SEE_PLAYER_DECK), $"Press {AccessibleKey.SEE_PLAYER_DECK.ToEnglishString()} to count the remaining cards in your deck");
        public static HSASpeech GAMEPLAY_COUNT_OPPONENT_DECK_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_COUNT_OPPONENT_DECK_HELP, AccessibleKey.SEE_OPPONENT_DECK), $"Press {AccessibleKey.SEE_OPPONENT_DECK.ToEnglishString()} to count the remaining cards in your opponent's deck");
        public static HSASpeech GAMEPLAY_READ_PLAYER_MANA_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_READ_PLAYER_MANA_HELP, AccessibleKey.SEE_PLAYER_MANA), $"Press {AccessibleKey.SEE_PLAYER_MANA.ToEnglishString()} to read your mana");
        public static HSASpeech GAMEPLAY_READ_OPPONENT_MANA_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_READ_OPPONENT_MANA_HELP, AccessibleKey.SEE_OPPONENT_MANA), $"Press {AccessibleKey.SEE_OPPONENT_MANA.ToEnglishString()} to read your opponent's mana");
        public static HSASpeech GAMEPLAY_READ_CARD_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_READ_CARD_HELP), "Use the up and down arrow keys to read this card");
        public static HSASpeech GAMEPLAY_READ_CARD_TOOLTIP_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_READ_CARD_TOOLTIP_HELP, AccessibleKey.READ_TOOLTIP), $"Press {AccessibleKey.READ_TOOLTIP.ToEnglishString()} to get a description of this card's abilities");
        public static HSASpeech GAMEPLAY_PLAY_CARD_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_PLAY_CARD_HELP, AccessibleKey.CONFIRM), $"Press {AccessibleKey.CONFIRM.ToEnglishString()} to play this card");
        public static HSASpeech GAMEPLAY_TRADE_CARD_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_TRADE_CARD_HELP, AccessibleKey.PERFORM_DECK_ACTION), $"Press {AccessibleKey.PERFORM_DECK_ACTION.ToEnglishString()} to trade this card");
        public static HSASpeech GAMEPLAY_FORGE_CARD_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_FORGE_CARD_HELP, AccessibleKey.PERFORM_DECK_ACTION), $"Press {AccessibleKey.PERFORM_DECK_ACTION.ToEnglishString()} to forge this card");
        public static HSASpeech GAMEPLAY_PREPARE_CARD_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_PREPARE_CARD_HELP, AccessibleKey.PERFORM_DECK_ACTION), $"Press {AccessibleKey.PERFORM_DECK_ACTION.ToEnglishString()} to prepare this card");
        public static HSASpeech GAMEPLAY_SUMMON_MINION_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_SUMMON_MINION_HELP, AccessibleKey.CONFIRM), $"Press {AccessibleKey.CONFIRM.ToEnglishString()} to summon this minion");
        public static HSASpeech GAMEPLAY_POSITION_LOCATION_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_POSITION_LOCATION_HELP, AccessibleKey.CONFIRM), $"Press {AccessibleKey.CONFIRM.ToEnglishString()} to place this location");
        public static HSASpeech GAMEPLAY_CHOICE_MODE_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_CHOICE_MODE_HELP, AccessibleKey.CONFIRM, AccessibleKey.READ_NEXT_VALID_ITEM), $"Use the arrow keys to go through your options. Press {AccessibleKey.CONFIRM.ToEnglishString()} to choose one");
        public static HSASpeech GAMEPLAY_CHOOSE_TARGET_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_CHOOSE_TARGET_HELP, AccessibleKey.READ_NEXT_VALID_ITEM, AccessibleKey.CONFIRM, AccessibleKey.BACK), $"Use {AccessibleKey.READ_NEXT_VALID_ITEM.ToEnglishString()} or the Zone keys to go through your targets. Press {AccessibleKey.CONFIRM.ToEnglishString()} to choose a target or {AccessibleKey.BACK.ToEnglishString()} to cancel");
        public static HSASpeech GAMEPLAY_ATTACK_WITH_MINION_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_ATTACK_WITH_MINION_HELP, AccessibleKey.CONFIRM), $"Press {AccessibleKey.CONFIRM.ToEnglishString()} to attack with this minion");
        public static HSASpeech GAMEPLAY_ATTACK_WITH_HERO_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_ATTACK_WITH_HERO_HELP, AccessibleKey.CONFIRM), $"Press {AccessibleKey.CONFIRM.ToEnglishString()} to attack with your hero");
        public static HSASpeech GAMEPLAY_USE_HERO_POWER_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_USE_HERO_POWER_HELP, AccessibleKey.CONFIRM), $"Press {AccessibleKey.CONFIRM.ToEnglishString()} to use your hero power");
        public static HSASpeech GAMEPLAY_READ_THROUGH_VALID_TARGETS = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_READ_THROUGH_VALID_TARGETS, AccessibleKey.READ_NEXT_VALID_ITEM), $"Use {AccessibleKey.READ_NEXT_VALID_ITEM.ToEnglishString()} to read through your valid targets");
        public static HSASpeech GAMEPLAY_ATTACK_THIS_MINION_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_ATTACK_THIS_MINION_HELP, AccessibleKey.CONFIRM), $"Press {AccessibleKey.CONFIRM.ToEnglishString()} to attack this minion");
        public static HSASpeech GAMEPLAY_CANCEL_ATTACK_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_CANCEL_ATTACK_HELP, AccessibleKey.BACK), $"Press {AccessibleKey.BACK.ToEnglishString()} to cancel the attack");
        public static HSASpeech GAMEPLAY_CANCEL_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_CANCEL_HELP, AccessibleKey.BACK), $"Press {AccessibleKey.BACK.ToEnglishString()} to cancel");
        public static HSASpeech GAMEPLAY_SUMMONING_CHOOSE_POSITION_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_SUMMONING_CHOOSE_POSITION_HELP), $"Use the left and right arrow keys to choose a position for this minion");
        public static HSASpeech GAMEPLAY_OPEN_HISTORY_LOG_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_OPEN_HISTORY_LOG_HELP, AccessibleKey.SEE_HISTORY), $"Press {AccessibleKey.SEE_HISTORY.ToEnglishString()} to open the play history log");
        public static HSASpeech GAMEPLAY_READ_HISTORY_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_READ_HISTORY_HELP, AccessibleKey.BACK), $"Use the up and down arrow keys to read the play history. Press {AccessibleKey.BACK.ToEnglishString()} to close the history log");
        public static HSASpeech GAMEPLAY_END_TURN_HELP = CreateSpeech(L10N.Of(LocalizationKey.GAMEPLAY_END_TURN_HELP, AccessibleKey.END_TURN), $"Press {AccessibleKey.END_TURN.ToEnglishString()} to end your turn");
        #endregion

        #region Tutorials
        public static HSASpeech WELCOME_TO_HEARTHSTONE = CreateSpeech(L10N.Of(LocalizationKey.WELCOME_TO_HEARTHSTONE), "Welcome to Hearthstone");
        public static HSASpeech TUTORIAL_NARRATOR_INTRO = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_NARRATOR_INTRO), $"I'll be teaching you how to play through a set of six tutorial games");
        public static HSASpeech TUTORIAL_NARRATOR_HELP_KEYS = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_NARRATOR_HELP_KEYS, AccessibleKey.HELP), $"If you ever feel lost, press {AccessibleKey.HELP.ToEnglishString()}. Even after the tutorial or when navigating menus, you can always use {AccessibleKey.HELP.ToEnglishString()} whenever you need help");
        public static HSASpeech TUTORIAL_NARRATOR_INTRO_END = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_NARRATOR_INTRO_END), "Alright, let's get on with it");
        public static HSASpeech TUTORIAL_FREE_STARTING_PACK = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_FREE_STARTING_PACK, AccessibleKey.CONFIRM), $"Here's a basic Mage pack of cards to get you started. Press {AccessibleKey.CONFIRM.ToEnglishString()} to open it");

        public static HSASpeech TUTORIAL_NICE_WORK = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_NICE_WORK), "Nice work");
        public static HSASpeech TUTORIAL_NICE_JOB = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_NICE_JOB), "Nice job");
        public static HSASpeech TUTORIAL_NICE_ONE = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_NICE_ONE), "Nice one");
        public static HSASpeech TUTORIAL_GOOD_JOB = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_GOOD_JOB), "Good job");
        public static HSASpeech TUTORIAL_YOU_GOT_IT = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_YOU_GOT_IT), "You got it!");
        public static HSASpeech TUTORIAL_REMEMBER_HOW_TO_DO_IT = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_REMEMBER_HOW_TO_DO_IT), "Remember how to do it?");
        public static HSASpeech TUTORIAL_REMEMBER_HOW_TO_DO_THAT = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_REMEMBER_HOW_TO_DO_THAT), "Remember how to do that?");
        public static HSASpeech TUTORIAL_TRY_IT_OUT = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_TRY_IT_OUT), "Try it out!");
        public static HSASpeech TUTORIAL_ALL_RIGHT = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_ALL_RIGHT), "All right!");
        public static HSASpeech TUTORIAL_LETS_LEARN_HOW = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_LETS_LEARN_HOW), "Let's learn how");
        public static HSASpeech TUTORIAL_CAN_YOU_DO_IT = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_CAN_YOU_DO_IT), "Can you do it?");
        public static HSASpeech TUTORIAL_THINK_YOU_CAN_DO_IT = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_THINK_YOU_CAN_DO_IT), "Think you can do it?");
        public static HSASpeech TUTORIAL_GOT_IT = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_GOT_IT), "Got it");

        // General tutorial notifications
        public static HSASpeech TUTORIAL_NO_ENDTURN_ATK = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_NO_ENDTURN_ATK), "Not yet! You can still attack");
        public static HSASpeech TUTORIAL_NO_ENDTURN = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_NO_ENDTURN), "Not yet! You have more cards to play!");
        public static HSASpeech TUTORIAL_NO_ENDTURN_HP = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_NO_ENDTURN_HP, AccessibleKey.SEE_PLAYER_HERO_POWER), $"Not yet! Use your Hero Power. Press {AccessibleKey.SEE_PLAYER_HERO_POWER.ToEnglishString()} to select it");

        #region Hogger
        public static HSASpeech TUTORIAL_HOGGER_START = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_START), $"Your first opponent is a gnoll named Hogger. You will be playing as the powerful mage Jaina Proudmoore");

        // Notifications
        public static HSASpeech TUTORIAL01_HELP_07 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL01_HELP_07), "Save that for the enemy!");
        public static HSASpeech TUTORIAL01_HELP_08 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL01_HELP_08), "Ignore the puny gnoll and finish off Hogger");
        public static HSASpeech TUTORIAL_HOGGER_FORCE_CARD_READ = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_FORCE_CARD_READ), $"Use the up and down arrow keys to read this card first");
        public static HSASpeech TUTORIAL_HOGGER_SUMMON_MINION_FIRST = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_SUMMON_MINION_FIRST), $"Summon the minion you just got first");
        public static HSASpeech TUTORIAL_HOGGER_FORCE_LOOK_AT_OPPONENT_MINIONS_FIRST = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_FORCE_LOOK_AT_OPPONENT_MINIONS_FIRST, AccessibleKey.SEE_OPPONENT_MINIONS), $"Use {AccessibleKey.SEE_OPPONENT_MINIONS.ToEnglishString()} and the arrow keys to read your opponent's minions first");

        // Turn 2
        public static HSASpeech TUTORIAL_HOGGER_2_0 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_2_0), $"When a turn starts, you always begin by drawing a card from your deck. Let's see the one we just drew");
        public static HSASpeech TUTORIAL_HOGGER_2_1 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_2_1, AccessibleKey.SEE_PLAYER_HAND), $"Press  {AccessibleKey.SEE_PLAYER_HAND.ToEnglishString()} to look at the cards in your hand");
        // Use the arrow keys to read this card
        public static HSASpeech TUTORIAL_HOGGER_2_2 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_2_2), $"Ok, so... This card is a minion named Murloc Raider");
        public static HSASpeech TUTORIAL_HOGGER_2_2B = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_2_2B), $"Minions are creatures that you can summon onto the battlefield to fight for your Hero");
        public static HSASpeech TUTORIAL_HOGGER_2_2D = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_2_2D), $"This one costs 1 mana to summon and has 2 attack and 1 health");
        public static HSASpeech TUTORIAL_HOGGER_2_3 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_2_3), $"Let's start by summoning this minion");
        public static HSASpeech TUTORIAL_HOGGER_2_4 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_2_4, AccessibleKey.CONFIRM), $"Press {AccessibleKey.CONFIRM.ToEnglishString()} to do so");
        public static HSASpeech TUTORIAL_HOGGER_2_5 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_2_5, AccessibleKey.CONFIRM, AccessibleKey.BACK), $"Press {AccessibleKey.CONFIRM.ToEnglishString()} to confirm or {AccessibleKey.BACK.ToEnglishString()} to cancel");
        public static HSASpeech TUTORIAL_HOGGER_2_6 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_2_6), $"Minions must wait a turn to attack once they're summoned, so we have nothing left to do");
        // Press E to end your turn

        // Turn 3
        public static HSASpeech TUTORIAL_HOGGER_3_0 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_3_0), "Your opponent's minion attacked your Hero so you took some damage");
        public static HSASpeech TUTORIAL_HOGGER_3_1 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_3_1), "Let's see how much health we have left");
        // Press V to look at your Hero
        public static HSASpeech TUTORIAL_HOGGER_3_2 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_3_2), $"Use the up and down arrow keys to read your hero card");
        public static HSASpeech TUTORIAL_HOGGER_3_2_HELP = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_3_2_HELP, AccessibleKey.SEE_PLAYER_HERO), $"Use {AccessibleKey.SEE_PLAYER_HERO.ToEnglishString()} and the arrow keys to find out how much health your Hero has");
        public static HSASpeech TUTORIAL_HOGGER_3_3 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_3_3), $"If your Hero runs out of health, you lose. 28 health is still plenty though");
        public static HSASpeech TUTORIAL_HOGGER_3_4 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_3_4, AccessibleKey.SEE_OPPONENT_HERO), $"Let's look at your opponent's hero now. Press {AccessibleKey.SEE_OPPONENT_HERO.ToEnglishString()}");
        public static HSASpeech TUTORIAL_HOGGER_3_5 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_3_5), $"Can you find how much health he has?");
        public static HSASpeech TUTORIAL_HOGGER_3_5_HELP = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_3_5_HELP), $"Use the up and down arrow keys to read your opponent's hero card");
        // Ues the arrow keys to read cards
        // Nice job
        public static HSASpeech TUTORIAL_HOGGER_3_6 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_3_6), $"Once your opponent's Hero runs out of health, you win");
        public static HSASpeech TUTORIAL_HOGGER_3_7 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_3_7), $"Let's carry on");

        // Turn 4
        public static HSASpeech TUTORIAL_HOGGER_4_1 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_1), $"Looks like you got another minion. Can you summon this one yourself?");
        public static HSASpeech TUTORIAL_HOGGER_4_1_HELP = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_1_HELP, AccessibleKey.SEE_PLAYER_HAND, AccessibleKey.CONFIRM), $"Use {AccessibleKey.SEE_PLAYER_HAND.ToEnglishString()} and {AccessibleKey.CONFIRM.ToEnglishString()} to summon your minion");
        public static HSASpeech TUTORIAL_HOGGER_4_2 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_2), $"When you already have minions on the battlefield, you can use the left and right arrow keys to select where the new minion will be placed");
        // Try it out
        public static HSASpeech TUTORIAL_HOGGER_4_4 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_4), $"You now have two minions on the battlefield. This one was just summoned so it must wait a turn to attack");
        public static HSASpeech TUTORIAL_HOGGER_4_5 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_5), "Let's learn how to navigate the battlefield");
        // Press B to look at your summoned minions
        public static HSASpeech TUTORIAL_HOGGER_4_6 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_6), $"Use the left and right arrow keys to navigate your minions");
        public static HSASpeech TUTORIAL_HOGGER_4_6_HELP = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_6_HELP, AccessibleKey.SEE_PLAYER_MINIONS), $"Use {AccessibleKey.SEE_PLAYER_MINIONS.ToEnglishString()} and the arrow keys to navigate your summoned minions");
        public static HSASpeech TUTORIAL_HOGGER_4_8 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_8, AccessibleKey.SEE_OPPONENT_MINIONS), $"Let's look at your opponent's minions now. Press {AccessibleKey.SEE_OPPONENT_MINIONS.ToEnglishString()} to do so");
        public static HSASpeech TUTORIAL_HOGGER_4_9 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_9), $"Can you read this minion by yourself?");
        public static HSASpeech TUTORIAL_HOGGER_4_9_HELP = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_9_HELP), $"Use the up and down arrow keys to read your opponent's minions");
        // You got it
        public static HSASpeech TUTORIAL_HOGGER_4_10 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_10), $"Let's try to attack this minion now");
        public static HSASpeech TUTORIAL_HOGGER_4_11 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_11), $"Select the Murloc Raider you summoned last turn");
        public static HSASpeech TUTORIAL_HOGGER_4_11_HELP = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_11_HELP, AccessibleKey.SEE_PLAYER_MINIONS, AccessibleKey.CONFIRM), $"Use {AccessibleKey.SEE_PLAYER_MINIONS.ToEnglishString()} to get to your minion and {AccessibleKey.CONFIRM.ToEnglishString()} to launch an attack");
        public static HSASpeech TUTORIAL_HOGGER_4_12 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_12, AccessibleKey.CONFIRM), $"Press {AccessibleKey.CONFIRM.ToEnglishString()} to attack with this minion");
        public static HSASpeech TUTORIAL_HOGGER_4_13 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_13), $"Can you attack your opponent's minion?");
        public static HSASpeech TUTORIAL_HOGGER_4_13_HELP = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_13_HELP, AccessibleKey.SEE_OPPONENT_MINIONS, AccessibleKey.CONFIRM), $"Use {AccessibleKey.SEE_OPPONENT_MINIONS.ToEnglishString()} and {AccessibleKey.CONFIRM.ToEnglishString()} to attack your opponent's minion");
        // Press G to look at your opponent's minions and enter to attack
        // Nice one
        public static HSASpeech TUTORIAL_HOGGER_4_16 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_16), $"Both minions had 2 attack and 1 health so they killed each other");
        public static HSASpeech TUTORIAL_HOGGER_4_17 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_4_17), $"Your other minion is still exhausted so there's nothing left to do. Remember how to end your turn?");

        // Turn 6
        public static HSASpeech TUTORIAL_HOGGER_6_1 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_1), $"Looks like you got another minion");
        public static HSASpeech TUTORIAL_HOGGER_6_2 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_2), $"This means you have two possible options right now");
        public static HSASpeech TUTORIAL_HOGGER_6_3 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_3), $"You can either summon the minion you just got, or use the one you summoned last turn to launch an attack");
        public static HSASpeech TUTORIAL_HOGGER_6_4 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_4, AccessibleKey.SEE_PLAYER_HAND, AccessibleKey.SEE_PLAYER_MINIONS), $"One way to do this would be using keys such as {AccessibleKey.SEE_PLAYER_HAND.ToEnglishString()} to look at your hand or {AccessibleKey.SEE_PLAYER_MINIONS.ToEnglishString()} to look at your summoned minions");
        public static HSASpeech TUTORIAL_HOGGER_6_5 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_5), $"However, there's an easier way to do it");
        // Let's learn how
        public static HSASpeech TUTORIAL_HOGGER_6_6 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_6, AccessibleKey.READ_NEXT_VALID_ITEM), $"Press {AccessibleKey.READ_NEXT_VALID_ITEM.ToEnglishString()}");
        public static HSASpeech TUTORIAL_HOGGER_6_7 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_7), $"You're now looking at your first option, which would be to summon the minion you just got");
        public static HSASpeech TUTORIAL_HOGGER_6_8 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_8, AccessibleKey.READ_NEXT_VALID_ITEM), $"Try pressing {AccessibleKey.READ_NEXT_VALID_ITEM.ToEnglishString()} again");
        public static HSASpeech TUTORIAL_HOGGER_6_9 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_9), $"You're now looking at your second option, which would be to attack with the minion you summoned last turn");
        public static HSASpeech TUTORIAL_HOGGER_6_10 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_10, AccessibleKey.READ_NEXT_VALID_ITEM), $"You can always use {AccessibleKey.READ_NEXT_VALID_ITEM.ToEnglishString()} to go through your valid options, so make sure to remember this key!");
        public static HSASpeech TUTORIAL_HOGGER_6_12 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_12), $"Alright. Let's begin by summoning the minion we just got");
        // Can you do it?
        public static HSASpeech TUTORIAL_HOGGER_6_12_HELP = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_12_HELP, AccessibleKey.READ_NEXT_VALID_ITEM, AccessibleKey.SEE_PLAYER_HAND, AccessibleKey.CONFIRM), $"Use {AccessibleKey.READ_NEXT_VALID_ITEM.ToEnglishString()} or {AccessibleKey.SEE_PLAYER_HAND.ToEnglishString()} and {AccessibleKey.CONFIRM.ToEnglishString()} to summon your minion");
        // Nice job
        public static HSASpeech TUTORIAL_HOGGER_6_13 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_13), $"Let's try to attack with our other minion now");
        // Think you can do it?
        public static HSASpeech TUTORIAL_HOGGER_6_13_HELP = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_13_HELP, AccessibleKey.READ_NEXT_VALID_ITEM, AccessibleKey.SEE_PLAYER_MINIONS, AccessibleKey.CONFIRM), $"Use {AccessibleKey.READ_NEXT_VALID_ITEM.ToEnglishString()} or {AccessibleKey.SEE_PLAYER_MINIONS.ToEnglishString()} to find your minion and {AccessibleKey.CONFIRM.ToEnglishString()} to launch an attack");
        public static HSASpeech TUTORIAL_HOGGER_6_14 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_14), $"You now have another choice to make. You can either attack one of your opponent's minions, or your opponent's hero himself");
        public static HSASpeech TUTORIAL_HOGGER_6_15 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_15, AccessibleKey.READ_NEXT_VALID_ITEM, AccessibleKey.SEE_OPPONENT_MINIONS, AccessibleKey.SEE_OPPONENT_HERO), $"You can either use {AccessibleKey.READ_NEXT_VALID_ITEM.ToEnglishString()} to go through your valid targets or select your target directly using {AccessibleKey.SEE_OPPONENT_MINIONS.ToEnglishString()} or {AccessibleKey.SEE_OPPONENT_HERO.ToEnglishString()}");
        public static HSASpeech TUTORIAL_HOGGER_6_16 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_16), $"Go ahead and choose a target to attack");
        public static HSASpeech TUTORIAL_HOGGER_6_16_HELP = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_16_HELP, AccessibleKey.READ_NEXT_VALID_ITEM, AccessibleKey.CONFIRM), $"Use {AccessibleKey.READ_NEXT_VALID_ITEM.ToEnglishString()} and {AccessibleKey.CONFIRM.ToEnglishString()} to launch an attack");
        // Nice work
        public static HSASpeech TUTORIAL_HOGGER_6_21 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_6_21), $"We're ready to end our turn!");

        // Turn 8
        public static HSASpeech TUTORIAL_HOGGER_8_1 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HOGGER_8_1), $"I'll let you continue playing by yourself. Just let me know if you need anything");

        #endregion

        #region Millhouse
        public static HSASpeech TUTORIAL_02_HELP_01 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL02_HELP_01), "You gain a Mana Crystal every turn");
        public static HSASpeech TUTORIAL02_HELP_03 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL02_HELP_03), "Your used Mana Crystals refill each turn");
        public static HSASpeech TUTORIAL02_HELP_06 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL02_HELP_06), "Get Millhouse!");
        public static HSASpeech TUTORIAL02_HELP_07 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL02_HELP_07), "Expend your Mana each turn to crush this annoying gnome!");

        public static HSASpeech TUTORIAL_RAID_LEADER_DESCRIPTION = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_RAID_LEADER_DESCRIPTION), "This minion has a power that lasts until he dies");
        public static HSASpeech TUTORIAL_ARCANE_INTELLECT_DESCRIPTION = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_ARCANE_INTELLECT_DESCRIPTION), "You can have 10 cards in your hand");

        // Turn 1
        public static HSASpeech TUTORIAL_MILLHOUSE_SEE_MANA_HELP = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_MILLHOUSE_SEE_MANA_HELP, AccessibleKey.SEE_PLAYER_MANA), $"Press {AccessibleKey.SEE_PLAYER_MANA.ToEnglishString()} at any time to see how much mana you have");
        #endregion

        #region Lorewalker Cho
        public static HSASpeech TUTORIAL06_HELP_03 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL06_HELP_03), "Minions with Battlecry do something special when you summon them");
        public static HSASpeech TUTORIAL_CHO_1 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_CHO_1), "This Voodoo Doctor healed your opponent's Hero");
        public static HSASpeech TUTORIAL06_HELP_02 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL06_HELP_02), "When minions fight each other, they both take damage");
        public static HSASpeech TUTORIAL06_HELP_04 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL06_HELP_04), "Kill enemy minions before they become a problem!");
        #endregion

        #region King Mukla
        public static HSASpeech TUTORIAL_MUKLA_START = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_MUKLA_START), "In this game, you'll see some cards with abilities you haven't seen before");
        public static HSASpeech TUTORIAL_MUKLA_START_B = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_MUKLA_START_B, AccessibleKey.READ_TOOLTIP), $"If you run into something you don't understand when reading a card such as Charge or Taunt, press {AccessibleKey.READ_TOOLTIP.ToEnglishString()} to get more information");
        public static HSASpeech TUTORIAL_MUKLA_START_C = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_MUKLA_START_C, AccessibleKey.CONFIRM), $"Press {AccessibleKey.CONFIRM.ToEnglishString()} whenever you're ready to start");
        public static HSASpeech TUTORIAL_MUKLA_TAUNT_HELP = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_MUKLA_TAUNT_HELP), $"This gorilla your opponent just summoned has an ability named Taunt");
        public static HSASpeech TUTORIAL_MUKLA_TAUNT_HELP_B = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_MUKLA_TAUNT_HELP_B), $"Minions with Taunt must always be killed before you can attack anyone else");
        public static HSASpeech TUTORIAL_MUKLA_TAUNT_HELP_C = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_MUKLA_TAUNT_HELP_C), $"Taunt is an important ability as it can be used to protect your Hero");
        #endregion

        #region Nesingwary
        public static HSASpeech TUTORIAL04_HELP_14 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL04_HELP_14), $"Welcome to the Jungle");
        public static HSASpeech TUTORIAL04_HELP_15 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL04_HELP_15), $"Kill his minions or he'll overwhelm you!");
        public static HSASpeech TUTORIAL04_HELP_16 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL04_HELP_16), $"Subdue minions with your hero power and spells!");
        public static HSASpeech TUTORIAL04_HELP_02 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL04_HELP_02), $"Sheep it!");
        public static HSASpeech TUTORIAL04_HELP_03 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL04_HELP_03), $"Save that for the Fen Creeper!");

        public static HSASpeech TUTORIAL_HEMET_HERO_POWER_HELP = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HEMET_HERO_POWER_HELP), $"From now on, your Hero and your opponent's Hero will normally have a Hero Power");
        public static HSASpeech TUTORIAL_HEMET_HERO_POWER_HELP_B = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HEMET_HERO_POWER_HELP_B), $"Every Hero has its own Hero Power and you can use it once per turn");
        public static HSASpeech TUTORIAL_HEMET_HERO_POWER_HELP_C = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_HEMET_HERO_POWER_HELP_C, AccessibleKey.SEE_PLAYER_HERO_POWER, AccessibleKey.SEE_OPPONENT_HERO_POWER), $"You can always press {AccessibleKey.SEE_PLAYER_HERO_POWER.ToEnglishString()} to see your Hero Power and {AccessibleKey.SEE_OPPONENT_HERO_POWER.ToEnglishString()} to see your opponent's Hero Power");
        // Try it out!
        #endregion

        #region Illidan
        public static HSASpeech TUTORIAL05_HELP_03 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL05_HELP_03), $"This fight is totally not fair. Blame the terrible game designers");
        public static HSASpeech TUTORIAL05_HELP_04 = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL05_HELP_04), $"Your Taunt minions can protect you from attacks!");
        public static HSASpeech TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP), $"It looks like your opponent equipped a weapon");
        public static HSASpeech TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_B = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_B), $"Weapons are special cards which can be equipped by heroes");
        public static HSASpeech TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_C = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_C), $"Each weapon has some attack and some durability");
        public static HSASpeech TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_D = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_D), $"Once equipped, heroes can attack other characters during their turn");
        public static HSASpeech TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_E = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_E), $"Your opponent equipped Warglaive of Azzinoth: a weapon with 2 attack and 2 durability");
        public static HSASpeech TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_F = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_F), $"This means your opponent's Hero will have 2 attack during his turn, and will be able to attack any of your characters");
        public static HSASpeech TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_G = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_G), $"Mages don't often use weapons, but you'll be able to play with some later on once you've unlocked other classes");
        public static HSASpeech TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_H = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_ILLIDAN_WEAPON_EQUIPPED_HELP_H, AccessibleKey.SEE_PLAYER_WEAPON, AccessibleKey.SEE_OPPONENT_WEAPON), $"You can press {AccessibleKey.SEE_PLAYER_WEAPON.ToEnglishString()} at any time to see your weapon or {AccessibleKey.SEE_OPPONENT_WEAPON.ToEnglishString()} to see your opponent's one");

        public static HSASpeech TUTORIAL_ILLIDAN_WEAPON_DURABILITY_HELP = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_ILLIDAN_WEAPON_DURABILITY_HELP), $"Hear that sound? Weapons lose durability every time their Hero attacks");
        public static HSASpeech TUTORIAL_ILLIDAN_WEAPON_DURABILITY_HELP_B = CreateSpeech(L10N.Of(LocalizationKey.TUTORIAL_ILLIDAN_WEAPON_DURABILITY_HELP_B), $"Once they reach 0 durability, they break and the Hero can no longer attack");
        #endregion

        #endregion

        #region In-game "Tutorials"
        public static HSASpeech IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME = CreateSpeech(L10N.Of(LocalizationKey.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME), $"Every normal game starts with the mulligan phase");
        public static HSASpeech IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_B = CreateSpeech(L10N.Of(LocalizationKey.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_B), $"In this phase, both players can replace cards in their starting hand with random ones from their deck");
        public static HSASpeech IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_C = CreateSpeech(L10N.Of(LocalizationKey.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_C, AccessibleKey.READ_NEXT_VALID_ITEM), $"Use the arrow keys or {AccessibleKey.READ_NEXT_VALID_ITEM.ToEnglishString()} to go through your starting hand");
        public static HSASpeech IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_D = CreateSpeech(L10N.Of(LocalizationKey.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_D, AccessibleKey.MULLIGAN_MARK_CARD), $"If you see a card you don't like, press {AccessibleKey.MULLIGAN_MARK_CARD.ToEnglishString()} to mark it for replacement");
        public static HSASpeech IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_E = CreateSpeech(L10N.Of(LocalizationKey.IN_GAME_TUTORIAL_MULLIGAN_FIRST_TIME_E, AccessibleKey.CONFIRM), $"Once you've marked all cards you'd like to replace, press {AccessibleKey.CONFIRM.ToEnglishString()} to draw new ones and start the game");
        #endregion

        private static List<HSASpeech> s_speeches;
        private static Dictionary<string, HSASpeech> s_speechDict;

        private static HSASpeech CreateSpeech(L10N l10n, string value, [CallerMemberName] string key=null)
        {
            if (key == null)
            {
                throw new ArgumentException($"Invoked CreateSpeech in an invalid context");
            }

            var newSpeech = new HSASpeech(key, value, l10n);
            if (s_speeches == null)
            {
                s_speeches = new List<HSASpeech>();
            }

            if (s_speechDict == null)
            {
                s_speechDict = new Dictionary<string, HSASpeech>();
            }

            if (s_speechDict.ContainsKey(key))
            {
                throw new ArgumentException($"Fatal error initializing accessible speeches. Found duplicate speech: {key}");
            }

            s_speeches.Add(newSpeech);
            s_speechDict.Add(key, newSpeech);

            return newSpeech;
        }

        public static List<HSASpeech> GetAllSpeeches()
        {
            return s_speeches;
        }
    }
}
