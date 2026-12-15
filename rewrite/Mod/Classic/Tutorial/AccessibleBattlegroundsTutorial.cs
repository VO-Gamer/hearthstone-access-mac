using System.Collections.Generic;

// Build 54's Battlegrounds tutorial (its changes to TB_BaconShop_Tutorial and FormatBuyMinionsMessage in TB_BaconShop),
// moved out of the game class. Build 54 passed keyboard wording to the tutorial's popups and dialogs instead of the
// game's mouse wording ("drag a minion..."); here each popup's text is swapped as it appears (the game's text is
// recognised), so it's read with the keys and F1 repeats it. ClassicTutorial.cs drives it.
namespace Accessibility
{
    internal static class AccessibleBattlegroundsTutorial
    {
        internal static bool InTutorial => GameState.Get()?.GetGameEntity() is TB_BaconShop_Tutorial;

        // The popup on screen now (build 54's m_curDisplayedNotification), for F1
        private static Notification s_current;

        // TB_BaconShop.FormatBuyMinionsMessage
        private static string FormatBuyMinionsMessage() =>
            LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TUTORIAL_DRAGBUY_TUTORIAL_OVERRIDE, AccessibleKey.SEE_OPPONENT_MINIONS, AccessibleKey.CONFIRM);

        // The game's text for each popup build 54 reworded, and its wording
        private static Dictionary<string, string> Overrides()
        {
            var map = new Dictionary<string, string>();
            void Add(string key, string text)
            {
                var game = GameStrings.Get(key);
                if (!string.IsNullOrEmpty(game) && game != key)
                {
                    map[game] = text;
                }
            }
            Add("GAMEPLAY_BACON_DRAGBUY_TUTORIAL", FormatBuyMinionsMessage());
            Add("GAMEPLAY_BACON_RECRUIT_REMINDER_TUTORIAL", FormatBuyMinionsMessage());
            var refresh = LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TUTORIAL_REFRESH_TUTORIAL_OVERRIDE, AccessibleKey.REFRESH_TAVERN, AccessibleKey.CONFIRM);
            Add("GAMEPLAY_BACON_REFRESH_TUTORIAL", refresh);
            Add("GAMEPLAY_BACON_REFRESH_UPGRADE_TUTORIAL", refresh);
            Add("GAMEPLAY_BACON_MINION_UPGRADE_TAVERN_TUTORIAL", LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TUTORIAL_MINION_UPGRADE_TAVERN_TUTORIAL_OVERRIDE, AccessibleKey.UPGRADE_TAVERN, AccessibleKey.CONFIRM));
            Add("GAMEPLAY_BACON_MINION_MOVE_TUTORIAL", LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TUTORIAL_MINION_MOVE_TUTORIAL_OVERRIDE, AccessibleKey.SEE_PLAYER_MINIONS, AccessibleKey.SPACE));
            Add("GAMEPLAY_BACON_DRAGSELL_TUTORIAL", LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TUTORIAL_DRAGSELL_TUTORIAL_OVERRIDE, AccessibleKey.SEE_PLAYER_MINIONS, AccessibleKey.CONFIRM));
            Add("GAMEPLAY_BACON_FREEZE_TUTORIAL", LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TUTORIAL_FREEZE_TUTORIAL_OVERRIDE, AccessibleKey.FREEZE_TAVERN, AccessibleKey.CONFIRM));
            return map;
        }

        // A popup appeared in the tutorial: build 54's wording, and it's the one F1 repeats
        internal static void OnPopup(Notification notification)
        {
            if (!InTutorial || notification == null || notification.speechUberText == null)
            {
                return;
            }
            if (Overrides().TryGetValue(notification.speechUberText.Text ?? "", out var text))
            {
                notification.ChangeText(text);
            }
            s_current = notification;
        }

        // TB_BaconShop_Tutorial.GetHelp (F1)
        internal static string GetHelp(TB_BaconShop_Tutorial tutorial)
        {
            if (s_current != null && s_current.gameObject.activeInHierarchy && s_current.speechUberText != null)
            {
                return s_current.speechUberText.Text;
            }
            if (tutorial.Field<bool>("m_shouldShowHandBounceArrow"))
            {
                return LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TUTORIAL_SUMMON_MINION_HELP, AccessibleKey.SEE_PLAYER_HAND, AccessibleKey.CONFIRM);
            }
            return "";
        }

        // TB_BaconShop_Tutorial.CreateTutorialDialog: build 54 reworded two of its bodies, and read the dialog
        internal static void OnDialog(TutorialNotification dialog, string bodyKey)
        {
            if (dialog == null)
            {
                return;
            }
            if (bodyKey == "GAMEPLAY_BACON_DRAGBUY_BODY_TUTORIAL")
            {
                dialog.speechUberText.Text = LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TUTORIAL_DRAGBUY_BODY_TUTORIAL_OVERRIDE, AccessibleKey.SEE_OPPONENT_MINIONS, AccessibleKey.CONFIRM);
            }
            else if (bodyKey == "GAMEPLAY_BACON_DRAGSELL_BODY_TUTORIAL")
            {
                dialog.speechUberText.Text = LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TUTORIAL_DRAGSELL_BODY_TUTORIAL_OVERRIDE, AccessibleKey.SEE_PLAYER_MINIONS, AccessibleKey.CONFIRM);
            }
            AccessibleTutorialDialog.For(dialog).Show();
        }

        // Mission event 70 (after a combat): how to hear the time left
        internal static void OutputReadTimeHelpNotification()
        {
            var msg = LocalizationUtils.Format(LocalizationKey.BATTLEGROUNDS_TUTORIAL_READ_TIME_REMAINING, AccessibleKey.END_TURN);
            AccessibilityMgr.OutputNotification(msg);
        }
    }

    // Build 54's accessibility block from TutorialNotification (a tutorial dialog with a button), moved into its own
    // class beside the game object
    internal class AccessibleTutorialDialog : AccessibleUI
    {
        private static readonly Dictionary<TutorialNotification, AccessibleTutorialDialog> s_dialogs = new Dictionary<TutorialNotification, AccessibleTutorialDialog>();

        internal static AccessibleTutorialDialog For(TutorialNotification dialog)
        {
            foreach (var dead in new List<TutorialNotification>(s_dialogs.Keys))
            {
                if (dead == null)
                {
                    s_dialogs.Remove(dead);
                }
            }
            if (!s_dialogs.TryGetValue(dialog, out var accessible))
            {
                accessible = new AccessibleTutorialDialog { m_target = dialog };
                s_dialogs[dialog] = accessible;
            }
            return accessible;
        }

        private TutorialNotification m_target;

        // Build 54's code from here

	private AccessibleMultilineText m_accessibleNotification;

	public string GetAccessibleHelp()
	{
		return LocalizationUtils.Format(LocalizationKey.PRESS_KEY_TO_CONTINUE, AccessibleKey.CONFIRM);
	}

	public void HandleAccessibleInput()
	{
		if (AccessibleKey.CONFIRM.IsPressed())
		{
			if (m_target != null && m_target.m_ButtonStart != null)
			{
				m_target.m_ButtonStart.TriggerRelease();
			}
			// Build 54 closed it from the button's handler, which the game's own handler replaces here
			Hide();
		}
		else
		{
			m_accessibleNotification?.HandleAccessibleInput();
		}
	}

	internal void Hide()
	{
		AccessibilityMgr.HideUI(this);
	}

	// macOS port: Mercenaries tutorial popups whose texts aren't in headline/speech
	internal void ShowWithLines(List<string> lines)
	{
		AccessibilityMgr.ShowUI(this);
		AccessibilityMgr.Output(this, LocalizedText.UI_POPUP);
		m_accessibleNotification = new AccessibleMultilineText(this, lines);
		m_accessibleNotification.ReadAllLines();
	}

	internal void Show()
	{
		AccessibilityMgr.ShowUI(this);
		AccessibilityMgr.Output(this, LocalizedText.UI_POPUP);

		var headline = m_target.headlineUberText.Text;
		var body = m_target.speechUberText.Text;

		m_accessibleNotification = new AccessibleMultilineText(this, headline, body, GetAccessibleHelp());
		m_accessibleNotification.ReadAllLines();
	}
    }
}
