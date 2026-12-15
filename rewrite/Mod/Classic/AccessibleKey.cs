using System;
using System.Collections.Generic;
using UnityEngine;

namespace Accessibility
{
    public class AccessibleKey
    {
        public static AccessibleKey CONFIRM = CreateKey(KeyCode.Return);
        public static AccessibleKey GLOBAL_CONFIRM = CreateGlobalKey(KeyCode.Return);
        public static AccessibleKey BACK = CreateKey(KeyCode.Backspace);
        public static AccessibleKey GLOBAL_BACK = CreateGlobalKey(KeyCode.Backspace);
        public static AccessibleKey OPEN_GAME_MENU = CreateGlobalKey(KeyCode.Escape);
        public static AccessibleKey HELP = CreateGlobalKey(KeyCode.F1);
        public static AccessibleKey OPEN_SOCIAL_MENU = CreateGlobalKey(KeyCode.F4);
        public static AccessibleKey TOGGLE_ACCESSIBILITY = CreateGlobalKey(KeyCode.F8);
        public static AccessibleKey SILENTLY_DISABLE_ACCESSIBILITY = CreateGlobalKey(KeyCode.F14, false, false, false, true);
        public static AccessibleKey SILENTLY_ENABLE_ACCESSIBILITY = CreateGlobalKey(KeyCode.F15, false, false, false, true);
        public static AccessibleKey READ_NEXT_LINE = CreateKey(KeyCode.DownArrow);
        public static AccessibleKey READ_PREV_LINE = CreateKey(KeyCode.UpArrow);
        public static AccessibleKey READ_CUR_LINE = CreateKey(KeyCode.UpArrow, true);
        public static AccessibleKey READ_TO_END = CreateKey(KeyCode.DownArrow, true);
        public static AccessibleKey READ_NEXT_ITEM = CreateKey(KeyCode.RightArrow);
        public static AccessibleKey READ_PREV_ITEM = CreateKey(KeyCode.LeftArrow);
        public static AccessibleKey READ_NEXT_VALID_ITEM = CreateKey(KeyCode.Tab);
        public static AccessibleKey READ_PREV_VALID_ITEM = CreateKey(KeyCode.Tab, true);
        public static AccessibleKey READ_FIRST_ITEM = CreateKey(KeyCode.Home);
        public static AccessibleKey READ_LAST_ITEM = CreateKey(KeyCode.End);
        public static AccessibleKey READ_FIRST_ITEM_GLOBAL = CreateKey(KeyCode.Home, true);
        public static AccessibleKey READ_LAST_ITEM_GLOBAL = CreateKey(KeyCode.End, true);
        public static AccessibleKey READ_NEXT_PAGE = CreateKey(KeyCode.PageDown);
        public static AccessibleKey READ_PREV_PAGE = CreateKey(KeyCode.PageUp);
        public static AccessibleKey SKIP_NOTIFICATION = CreateKey(KeyCode.Space);
        public static AccessibleKey SPACE = CreateKey(KeyCode.Space);
        public static AccessibleKey ESC = CreateKey(KeyCode.Escape);

        public static AccessibleKey GLOBAL_FIND = CreateKey(KeyCode.F, false, true);

        public static AccessibleKey DECREASE_GAME_SPEED = CreateKey(KeyCode.F11);
        public static AccessibleKey INCREASE_GAME_SPEED = CreateKey(KeyCode.F12);

        public static AccessibleKey GLOBAL_LEFT = CreateGlobalKey(KeyCode.LeftArrow);
        public static AccessibleKey GLOBAL_RIGHT = CreateGlobalKey(KeyCode.RightArrow);

        #region Menu Controls
        public static AccessibleKey READ_NEXT_MENU_OPTION = CreateKey(KeyCode.DownArrow);
        public static AccessibleKey READ_PREV_MENU_OPTION = CreateKey(KeyCode.UpArrow);
        public static AccessibleKey READ_CUR_MENU_OPTION = CreateKey(KeyCode.UpArrow, true);
        public static AccessibleKey READ_NEXT_VALID_MENU_OPTION = CreateKey(KeyCode.Tab);
        public static AccessibleKey READ_PREV_VALID_MENU_OPTION = CreateKey(KeyCode.Tab, true);
        public static AccessibleKey READ_NEXT_GLOBAL_MENU_OPTION = CreateGlobalKey(KeyCode.DownArrow);
        public static AccessibleKey READ_PREV_GLOBAL_MENU_OPTION = CreateGlobalKey(KeyCode.UpArrow);
        public static AccessibleKey READ_CUR_GLOBAL_MENU_OPTION = CreateGlobalKey(KeyCode.UpArrow, true);
        public static AccessibleKey READ_NEXT_GLOBAL_VALID_MENU_OPTION = CreateGlobalKey(KeyCode.Tab);
        public static AccessibleKey READ_PREV_GLOBAL_VALID_MENU_OPTION = CreateGlobalKey(KeyCode.Tab, true);
    #endregion

    #region Hub
        public static AccessibleKey HUB_RANKED = CreateKey(KeyCode.R);
        public static AccessibleKey HUB_CASUAL = CreateKey(KeyCode.A);
        public static AccessibleKey HUB_SHOP = CreateKey(KeyCode.S);
        public static AccessibleKey HUB_MY_COLLECTION = CreateKey(KeyCode.C);
        public static AccessibleKey HUB_JOURNAL = CreateKey(KeyCode.J);
        public static AccessibleKey HUB_BATTLEGROUNDS = CreateKey(KeyCode.B);
        public static AccessibleKey HUB_MODES = CreateKey(KeyCode.M);
        public static AccessibleKey HUB_OPEN_PACKS = CreateKey(KeyCode.O);
        public static AccessibleKey HUB_TAVERN_BRAWL = CreateKey(KeyCode.T);
        public static AccessibleKey HUB_DARKMOON_FAIRE = CreateKey(KeyCode.D);
    #endregion

    #region My Collection
    public static AccessibleKey SEE_DECKS = CreateKey(KeyCode.D);
        public static AccessibleKey CREATE_DECK = CreateKey(KeyCode.N);
        public static AccessibleKey DELETE_DECK = CreateKey(KeyCode.Delete);
        public static AccessibleKey EDIT_DECK = CreateKey(KeyCode.E);
        public static AccessibleKey EDIT_DECK_ENTER_CRAFTING_MODE = CreateKey(KeyCode.Return, true);
        #endregion

        #region Quest Log
        public static AccessibleKey REROLL_QUEST = CreateKey(KeyCode.R);
        public static AccessibleKey ABANDON_QUEST = CreateKey(KeyCode.A);
        #endregion

        #region Pack Opening
        public static AccessibleKey PACK_OPENING_MASS_OPEN_PACK = CreateKey(KeyCode.Space);
        #endregion

        #region Game Keys
        public static AccessibleKey MULLIGAN_MARK_CARD = CreateKey(KeyCode.Space);
        public static AccessibleKey SEE_PLAYER_HAND = CreateKey(KeyCode.C);
        public static AccessibleKey SEE_OPPONENT_HAND = CreateKey(KeyCode.C, true);
        public static AccessibleKey SEE_PLAYER_DECK = CreateKey(KeyCode.D);
        public static AccessibleKey SEE_OPPONENT_DECK = CreateKey(KeyCode.D, true);
        public static AccessibleKey SEE_PLAYER_MANA = CreateKey(KeyCode.A);
        public static AccessibleKey SEE_OPPONENT_MANA = CreateKey(KeyCode.A, true);
        public static AccessibleKey SEE_PLAYER_SECRETS = CreateKey(KeyCode.S);
        public static AccessibleKey SEE_OPPONENT_SECRETS = CreateKey(KeyCode.S, true);
        public static AccessibleKey SEE_PLAYER_MINIONS = CreateKey(KeyCode.B);
        public static AccessibleKey SEE_OPPONENT_MINIONS = CreateKey(KeyCode.G);
        public static AccessibleKey SEE_OPPONENT_HERO = CreateKey(KeyCode.F);
        public static AccessibleKey SEND_ALL_MINIONS_TO_FACE = CreateKey(KeyCode.F, true);
        public static AccessibleKey SEND_MINION_TO_FACE = CreateKey(KeyCode.F, false, true);
        public static AccessibleKey SEE_PLAYER_HERO = CreateKey(KeyCode.V);
        public static AccessibleKey SEE_PLAYER_HERO_POWER = CreateKey(KeyCode.R);
        public static AccessibleKey SEE_OPPONENT_HERO_POWER = CreateKey(KeyCode.R, true);
        public static AccessibleKey SEE_PLAYER_WEAPON = CreateKey(KeyCode.W);
        public static AccessibleKey SEE_OPPONENT_WEAPON = CreateKey(KeyCode.W, true);
        public static AccessibleKey SEE_HISTORY = CreateKey(KeyCode.Y);
        public static AccessibleKey END_TURN = CreateKey(KeyCode.E);
        public static AccessibleKey FORCE_END_TURN = CreateKey(KeyCode.E, true);
        public static AccessibleKey READ_TOOLTIP = CreateKey(KeyCode.I);
        public static AccessibleKey READ_ORIGINAL_CARD_STATS = CreateKey(KeyCode.K);
        public static AccessibleKey PERFORM_DECK_ACTION = CreateKey(KeyCode.T);
        public static AccessibleKey READ_ANOMALIES = CreateKey(KeyCode.O);
        public static AccessibleKey REWIND = CreateKey(KeyCode.U);
        public static AccessibleKey REWIND_KEEP = CreateKey(KeyCode.J);
        public static AccessibleKey REROLL_CHOICE = CreateKey(KeyCode.R);
        public static AccessibleKey SWITCH_TO_OPPOSING_SUMMONING_SIDE = CreateKey(KeyCode.UpArrow, false, true);
        public static AccessibleKey SWITCH_TO_FRIENDLY_SUMMONING_SIDE = CreateKey(KeyCode.DownArrow, false, true);
        // macOS port: Control+Up/Down open Mission Control and App Exposé, so Option+Up/Down do the same thing
        public static AccessibleKey SWITCH_TO_OPPOSING_SUMMONING_SIDE_MAC = CreateKey(KeyCode.UpArrow, false, false, true);
        public static AccessibleKey SWITCH_TO_FRIENDLY_SUMMONING_SIDE_MAC = CreateKey(KeyCode.DownArrow, false, false, true);
        // Rewrite addition: Page Up/Page Down (fn+Up/Down on a Mac keyboard) as well
        public static AccessibleKey SWITCH_TO_OPPOSING_SUMMONING_SIDE_PAGE = CreateKey(KeyCode.PageUp);
        public static AccessibleKey SWITCH_TO_FRIENDLY_SUMMONING_SIDE_PAGE = CreateKey(KeyCode.PageDown);

        public static AccessibleKey ASSEMBLE_VIEW_TARGET = CreateKey(KeyCode.Semicolon);
        public static AccessibleKey ASSEMBLE_SELECT_TOP = CreateKey(KeyCode.LeftBracket);
        public static AccessibleKey ASSEMBLE_SELECT_BOTTOM = CreateKey(KeyCode.RightBracket);
		#endregion

		#region Battlegrounds-specific Keys
        public static AccessibleKey SEE_TAVERN = CreateKey(KeyCode.T);
        public static AccessibleKey UPGRADE_TAVERN = CreateKey(KeyCode.U);
        public static AccessibleKey FREEZE_TAVERN = CreateKey(KeyCode.F);
        public static AccessibleKey REFRESH_TAVERN = CreateKey(KeyCode.R);

        public static AccessibleKey FORCE_UPGRADE_TAVERN = CreateKey(KeyCode.U, true);
        public static AccessibleKey FORCE_FREEZE_TAVERN = CreateKey(KeyCode.F, true);
        public static AccessibleKey FORCE_REFRESH_TAVERN = CreateKey(KeyCode.R, true);

        public static AccessibleKey BATTLEGROUNDS_SEE_PLAYER_HERO_POWER = CreateKey(KeyCode.P);
        public static AccessibleKey BATTLEGROUNDS_SEE_OPPONENT_HERO_POWER = CreateKey(KeyCode.P, true);

        public static AccessibleKey BATTLEGROUNDS_READ_NEXT_OPPONENT_STATS = CreateKey(KeyCode.N);
        public static AccessibleKey BATTLEGROUNDS_READ_NEXT_OPPONENT_STATS_TO_END = CreateKey(KeyCode.N, true);
        public static AccessibleKey BATTLEGROUNDS_READ_MY_STATS = CreateKey(KeyCode.M);
        public static AccessibleKey BATTLEGROUNDS_READ_MY_STATS_TO_END = CreateKey(KeyCode.M, true);
        public static AccessibleKey BATTLEGROUNDS_READ_LEADERBOARD = CreateKey(KeyCode.L);
        public static AccessibleKey BATTLEGROUNDS_READ_RACES_IN_GAME = CreateKey(KeyCode.O);
        // Rewrite addition: the minion pool (Shift+O)
        public static AccessibleKey BATTLEGROUNDS_MINION_POOL = CreateKey(KeyCode.O, true);
        // Rewrite addition: the Battlegrounds type filter for Bob's Tavern
        public static AccessibleKey BATTLEGROUNDS_TYPE_FILTER = CreateKey(KeyCode.F, false, true);
        public static AccessibleKey BATTLEGROUNDS_TYPE_FILTER_PAUSE = CreateKey(KeyCode.F, true, true);
        public static AccessibleKey BATTLEGROUNDS_READ_HERO_BUDDY = CreateKey(KeyCode.D);
        public static AccessibleKey BATTLEGROUNDS_READ_TRINKETS = CreateKey(KeyCode.Q);
        public static AccessibleKey BATTLEGROUNDS_READ_OPPONENT_TRINKETS = CreateKey(KeyCode.Q, true);

        public static AccessibleKey BATTLEGROUNDS_DUOS_PASS_CARD = CreateKey(KeyCode.Space);
        public static AccessibleKey BATTLEGROUNDS_DUOS_SWITCH_TO_TEAMMATES_BOARD = CreateKey(KeyCode.Tab, false, true);
        // macOS port: macOS keeps Control+Tab for itself in some setups, so Option+Tab does the same thing
        public static AccessibleKey BATTLEGROUNDS_DUOS_SWITCH_TO_TEAMMATES_BOARD_MAC = CreateKey(KeyCode.Tab, false, false, true);

        public static AccessibleKey BATTLEGROUNDS_DUOS_READ_LAST_PINGED_CARD = CreateKey(KeyCode.Semicolon);
        public static AccessibleKey BATTLEGROUNDS_DUOS_JUMP_TO_LAST_PINGED_CARD = CreateKey(KeyCode.Semicolon, true);
        public static AccessibleKey BATTLEGROUNDS_DUOS_PING_CHECK = CreateKey(KeyCode.Equals, true);
        public static AccessibleKey BATTLEGROUNDS_DUOS_PING_CROSS = CreateKey(KeyCode.X, true);
        public static AccessibleKey BATTLEGROUNDS_DUOS_PING_WARP = CreateKey(KeyCode.Space, true);
        public static AccessibleKey BATTLEGROUNDS_DUOS_PING_QUESTION = CreateKey(KeyCode.Slash, true);

        public static AccessibleKey BATTLEGROUNDS_BUY_DARK_GIFT = CreateKey(KeyCode.J);
        public static AccessibleKey BATTLEGROUNDS_FORCE_BUY_DARK_GIFT = CreateKey(KeyCode.J, requiresShift: true);
        public static AccessibleKey BATTLEGROUNDS_ACTIVATE_MINION = CreateKey(KeyCode.Space, requiresCtrl: true);
        public static AccessibleKey BATTLEGROUNDS_ACTIVATE_MINION_ALT = CreateKey(KeyCode.Return, requiresCtrl: true);
        public static AccessibleKey ADDON_KEY = CreateKey(KeyCode.L);

        #endregion

        #region Arena
        public static AccessibleKey ARENA_TOGGLE_DRAFTING_DECK = CreateKey(KeyCode.D);
        public static AccessibleKey ARENA_VIEW_DRAFTING_CURVE = CreateKey(KeyCode.A);
        public static AccessibleKey ARENA_REDRAFTING_VIEW_DECK = CreateKey(KeyCode.D);
        public static AccessibleKey ARENA_REDRAFTING_VIEW_SLOTS = CreateKey(KeyCode.C);
        public static AccessibleKey ARENA_REDRAFT_START_DRAG = CreateKey(KeyCode.Space);
        public static AccessibleKey ARENA_REDRAFT_STOP_DRAG = CreateKey(KeyCode.Backspace);
        public static AccessibleKey ARENA_REDRAFT_DECK_COUNT = CreateKey(KeyCode.D, true);
        public static AccessibleKey ARENA_EXIT_REDRAFT = CreateKey(KeyCode.E);
        #endregion

        #region Dev Utils
        public static AccessibleKey DEV_1 = CreateKey(KeyCode.Alpha1);
        public static AccessibleKey DEV_2 = CreateKey(KeyCode.Alpha2);
        #endregion

        #region duels
        public static AccessibleKey READ_DECK = CreateKey(KeyCode.D);
        public static AccessibleKey READ_LOOT_FORWARDS = CreateKey(KeyCode.Tab, false);
        public static AccessibleKey READ_LOOT_BACKWARDS = CreateKey(KeyCode.Tab, true);
        public static AccessibleKey TAKE_LOOT = CreateKey(KeyCode.Return);
        public static AccessibleKey TAKE_LOOT_ALT = CreateKey(KeyCode.KeypadEnter);
        #endregion

        private bool m_requiresShift;

        private bool m_requiresCtrl;

        private bool m_requiresAlt;

        private bool m_ignoreAllModifierKeys; // Takes precedence over the previous 3

        private KeyCode m_keyCode;

        private bool m_enabled;

		private AccessibleKey(KeyCode keyCode, bool requiresShift = false, bool requiresCtrl = false, bool requiresAlt = false, bool ignoreAllModifierKeys = false)
		{
			m_keyCode = keyCode;
            m_requiresShift = requiresShift;
            m_requiresCtrl = requiresCtrl;
            m_requiresAlt = requiresAlt;
            m_ignoreAllModifierKeys = ignoreAllModifierKeys;
            if (ignoreAllModifierKeys)
            {
                m_requiresShift = false;
                m_requiresCtrl = false;
                m_requiresAlt = false;
            }
            m_enabled = true;
        }

        public bool IsPressed()
        {
            var ret = IsPressedInternal();

            if (ret)
            {
                AccessibilityUtils.LogDebug($"Pressed key: {m_keyCode}");
            }

            return ret;
        }

        private bool IsPressedInternal()
        {
            if (!m_enabled)
            {
                if (IsKeyDown(m_keyCode))
                {
                    AccessibilityUtils.LogDebug($"ZYY Tried to press {m_keyCode} but it was disabled");
                }
                return false;
            }

            if (m_ignoreAllModifierKeys)
			{
                return IsKeyDown(m_keyCode);
			}
            else if (m_requiresShift && m_requiresCtrl && m_requiresAlt)
            {
                return IsHoldingShift() && IsHoldingCtrl() && IsHoldingAlt() && IsKeyDown(m_keyCode);
            }
            else if (m_requiresShift && m_requiresCtrl && !m_requiresAlt)
            {
                return IsHoldingShift() && IsHoldingCtrl() && !IsHoldingAlt() && IsKeyDown(m_keyCode);
            }
            else if (m_requiresShift && !m_requiresCtrl && m_requiresAlt)
            {
                return IsHoldingShift() && !IsHoldingCtrl() && IsHoldingAlt() && IsKeyDown(m_keyCode);
            }
            else if (m_requiresShift && !m_requiresCtrl && !m_requiresAlt)
            {
                return IsHoldingShift() && !IsHoldingCtrl() && !IsHoldingAlt() && IsKeyDown(m_keyCode);
            }
            else if (!m_requiresShift && m_requiresCtrl && m_requiresAlt)
            {
                return !IsHoldingShift() && IsHoldingCtrl() && IsHoldingAlt() && IsKeyDown(m_keyCode);
            }
            else if (!m_requiresShift && m_requiresCtrl && !m_requiresAlt)
            {
                return !IsHoldingShift() && IsHoldingCtrl() && !IsHoldingAlt() && IsKeyDown(m_keyCode);
            }
            else if (!m_requiresShift && !m_requiresCtrl && m_requiresAlt)
            {
                return !IsHoldingShift() && !IsHoldingCtrl() && IsHoldingAlt() && IsKeyDown(m_keyCode);
            }
            else // No modifier keys are being pressed
            {
                return !IsHoldingShift() && !IsHoldingCtrl() && !IsHoldingAlt() && IsKeyDown(m_keyCode);
            }
        }

        private bool IsKeyDown(KeyCode keyCode)
        {
            if (keyCode == KeyCode.Return && Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                // Quick fix as some players asked for this
                return true;
            }

            return Input.GetKeyDown(keyCode);
        }

        public bool IsDown()
        {
            if (!m_enabled)
            {
                return false;
            }

            if (m_requiresShift)
            {
                return IsHoldingShift() && Input.GetKey(m_keyCode);
            }
            else
            {
                return !IsHoldingShift() && Input.GetKey(m_keyCode);
            }
        }

        private static bool IsHoldingShift()
        {
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        }

        private static bool IsHoldingCtrl()
        {
            return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        }

        private static bool IsHoldingAlt()
        {
            return Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
        }

        public override string ToString()
        {
            if (m_requiresCtrl)
			{
                return LocalizationUtils.Format(LocalizationKey.INPUT_COMMAND_WITH_CTRL_FORMAT, ReadKey(m_keyCode));
			}
            else if (m_requiresShift)
            {
                return LocalizationUtils.Format(LocalizationKey.INPUT_COMMAND_WITH_MODIFIER_FORMAT, ReadKey(m_keyCode));
            }
            else
            {
                return ReadKey(m_keyCode);
            }
        }

        public string ToEnglishString()
        {
            // Used for narrations only (a vs. eh)
            if (m_requiresCtrl)
			{
                return $"Ctrl + {ReadKeyInEnglish(m_keyCode)}";
			}
            else if (m_requiresShift)
            {
                return $"Shift + {ReadKeyInEnglish(m_keyCode)}";
            }
            else
            {
                return ReadKeyInEnglish(m_keyCode);
            }
        }

        private string ReadKeyInEnglish(KeyCode keyCode)
        {
            switch (keyCode)
            {
                case KeyCode.Return:
                    return "Enter";
                case KeyCode.A:
                    return "eh";
                case KeyCode.I:
                    return "eye";
                default:
                    return keyCode.ToString();
            }
        }

        private string ReadKey(KeyCode keyCode)
        {
            if (LocalizationUtils.HasOverrideForKey(keyCode))
            {
                return LocalizationUtils.GetOverrideForKey(keyCode);
            }

            return keyCode.ToString();
        }

        public void Enable()
        {
            m_enabled = true;
        }

        public void Disable()
        {
            m_enabled = false;
        }

        #region Key Registration
        private static HashSet<AccessibleKey> s_allKeys;
        private static HashSet<AccessibleKey> s_nonGlobalKeys;
        private static HashSet<AccessibleKey> s_globalKeys;

        private static AccessibleKey CreateKey(KeyCode keyCode, bool requiresShift=false, bool requiresCtrl = false, bool requiresAlt = false, bool ignoreAllModifierKeys = false)
        {
            InitializeKeySetsIfNeeded();

            var newKey = new AccessibleKey(keyCode, requiresShift, requiresCtrl, requiresAlt, ignoreAllModifierKeys);
            s_allKeys.Add(newKey);
            s_nonGlobalKeys.Add(newKey);

            return newKey;
        }

        private static AccessibleKey CreateGlobalKey(KeyCode keyCode, bool requiresShift=false, bool requiresCtrl = false, bool requiresAlt = false, bool ignoreAllModifierKeys = false)
        {
            InitializeKeySetsIfNeeded();

            var newKey = new AccessibleKey(keyCode, requiresShift, requiresCtrl, requiresAlt, ignoreAllModifierKeys);
            s_allKeys.Add(newKey);
            s_globalKeys.Add(newKey);

            return newKey;
        }

        private static void InitializeKeySetsIfNeeded()
        {
            if (s_allKeys == null)
            {
                s_allKeys = new HashSet<AccessibleKey>();
            }

            if (s_nonGlobalKeys == null)
            {
                s_nonGlobalKeys = new HashSet<AccessibleKey>();
            }

            if (s_globalKeys == null)
            {
                s_globalKeys = new HashSet<AccessibleKey>();
            }
        }

        public static HashSet<AccessibleKey> GetAllKeys(bool includeGlobals=true)
        {
            if (includeGlobals)
            {
                return s_allKeys;
            }
            else
            {
                return s_nonGlobalKeys;
            }
        }

        #endregion
    }
}
