using Accessibility;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

class LocalizedText
{
    // Menus
    public static string GAME_MENU_TITLE => LocalizationUtils.Get(LocalizationKey.MENU_GAME_MENU_TITLE);
    public static string OPTIONS_MENU_ADJUST_VOLUME => LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_ADJUST_VOLUME);
    public static string MENU_NO_ITEMS => LocalizationUtils.Get(LocalizationKey.MENU_NO_ITEMS);

    // Hub
    public static string HUB_MAIN_MENU_TITLE => LocalizationUtils.Get(LocalizationKey.HUB_MAIN_MENU_TITLE);
    public static string HUB_BATTLEGROUNDS_OPTION => LocalizationUtils.Get(LocalizationKey.GLOBAL_BATTLEGROUNDS);
    public static string HUB_TAVERN_BRAWL_OPTION => GameStrings.Get("GLOBAL_TAVERN_BRAWL");
    public static string HUB_GAME_MODES_OPTION => LocalizationUtils.Get(LocalizationKey.GLOBAL_GAME_MODES);
    public static string HUB_MY_COLLECTION_OPTION => LocalizationUtils.Get(LocalizationKey.GLOBAL_MY_COLLECTION);
    public static string HUB_HELP_OPTION => LocalizationUtils.Get(LocalizationKey.GLOBAL_HELP);

    // Modes
    public static string MODES_MENU_TITLE => LocalizationUtils.Get(LocalizationKey.GLOBAL_CHOOSE_MODE);
    public static string MODES_SOLO_ADVENTURES_OPTION => LocalizationUtils.Get(LocalizationKey.GLOBAL_SOLO_ADVENTURES);
        public static string MODES_ARENA_OPTION => LocalizationUtils.Get(LocalizationKey.GLOBAL_ARENA);
        public static string MODES_TAVERN_OPTION => LocalizationUtils.Get(LocalizationKey.GLOBAL_TAVERN);

    // Global
    public static string GLOBAL_GAME_LOADED => LocalizationUtils.Get(LocalizationKey.GLOBAL_GAME_LOADED);
    public static string GLOBAL_LOADING => LocalizationUtils.Get(LocalizationKey.GLOBAL_LOADING);
    public static string GLOBAL_PLEASE_WAIT => LocalizationUtils.Get(LocalizationKey.GLOBAL_PLEASE_WAIT);
    public static string GLOBAL_CARD => LocalizationUtils.Get(LocalizationKey.GLOBAL_CARD);
    public static string GLOBAL_CARD_PLURAL => LocalizationUtils.Get(LocalizationKey.GLOBAL_CARD_PLURAL);
    public static string GLOBAL_RECONNECTED => LocalizationUtils.Get(LocalizationKey.GLOBAL_RECONNECTED);
    public static string GLOBAL_OPTIONS => LocalizationUtils.Get(LocalizationKey.GLOBAL_OPTIONS);
    public static string GLOBAL_PRESS_ENTER_TO_CONFIRM_OR_BACKSPACE_TO_CANCEL => AccessibleSpeech.TUTORIAL_HOGGER_2_5.GetLocalizedText();

    // Global keywords
    public static string GLOBAL_TAUNT => LocalizationUtils.Get(LocalizationKey.GLOBAL_TAUNT);
    public static string GLOBAL_DEATHRATTLE => LocalizationUtils.Get(LocalizationKey.GLOBAL_DEATHRATTLE);
    public static string GLOBAL_BATTLECRY => LocalizationUtils.Get(LocalizationKey.GLOBAL_BATTLECRY);
    public static string GLOBAL_CHARGE => LocalizationUtils.Get(LocalizationKey.GLOBAL_CHARGE);
    public static string GLOBAL_LIFESTEAL => LocalizationUtils.Get(LocalizationKey.GLOBAL_LIFESTEAL);
    public static string GLOBAL_RUSH => LocalizationUtils.Get(LocalizationKey.GLOBAL_RUSH);
    public static string GLOBAL_WINDFURY => LocalizationUtils.Get(LocalizationKey.GLOBAL_WINDFURY);
    public static string GLOBAL_DIVINE_SHIELD => LocalizationUtils.Get(LocalizationKey.GLOBAL_DIVINE_SHIELD);
    public static string GLOBAL_FREEZE => LocalizationUtils.Get(LocalizationKey.GLOBAL_FREEZE);
    public static string GLOBAL_FROZEN => LocalizationUtils.Get(LocalizationKey.GLOBAL_FROZEN);
    public static string GLOBAL_POISONOUS => LocalizationUtils.Get(LocalizationKey.GLOBAL_POISONOUS);
    public static string GLOBAL_VENOMOUS => LocalizationUtils.Get(LocalizationKey.GLOBAL_VENOMOUS);
    public static string GLOBAL_STEALTH => LocalizationUtils.Get(LocalizationKey.GLOBAL_STEALTH);
    public static string GLOBAL_IMMUNE => LocalizationUtils.Get(LocalizationKey.GLOBAL_IMMUNE);
    public static string GLOBAL_DORMANT => LocalizationUtils.Get(LocalizationKey.GLOBAL_DORMANT);
    public static string GLOBAL_REBORN => LocalizationUtils.Get(LocalizationKey.GLOBAL_REBORN);
    public static string GLOBAL_ENCHANTMENT => LocalizationUtils.Get(LocalizationKey.GLOBAL_ENCHANTMENT);
    public static string GLOBAL_SILENCE => LocalizationUtils.Get(LocalizationKey.GLOBAL_SILENCE);
    public static string GLOBAL_DARK_GIFT => LocalizationUtils.Get(LocalizationKey.GLOBAL_DARK_GIFT);
    public static string GLOBAL_ELUSIVE => LocalizationUtils.Get(LocalizationKey.GLOBAL_ELUSIVE);
    public static string GLOBAL_TIMEWARP => LocalizationUtils.Get(LocalizationKey.GLOBAL_TIMEWARP);

    // Gameplay
    public static string GAMEPLAY_YOUR_TURN => LocalizationUtils.Get(LocalizationKey.GAMEPLAY_YOUR_TURN);
    public static string GAMEPLAY_OPPONENT_TURN => LocalizationUtils.Get(LocalizationKey.GAMEPLAY_OPPONENT_TURN);
    public static string GAMEPLAY_TURN_ENDED => LocalizationUtils.Get(LocalizationKey.GAMEPLAY_TURN_ENDED);

    // UI
    public static string UI_POPUP => LocalizationUtils.Get(LocalizationKey.UI_POPUP);
    public static string UI_REWARDS_TITLE => LocalizationUtils.Get(LocalizationKey.UI_REWARDS_TITLE);

    // Screens
    public static string SCREEN_GO_BACK => LocalizationUtils.Get(LocalizationKey.SCREEN_GO_BACK);

    // Collectible cards
    public static string COLLECTION_CARD_NEW => LocalizationUtils.Get(LocalizationKey.COLLECTION_CARD_NEW).ToLower();

    // Tutorial
    public static string TUTORIAL_LOADING_TUTORIAL => LocalizationUtils.Get(LocalizationKey.TUTORIAL_LOADING_TUTORIAL);
}
