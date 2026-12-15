using System.Collections.Generic;

// Build 54's accessibility blocks from AddFriendFrame, BannerPopup and WelcomeQuests (the old quest log shown at
// login), each moved into its own class beside the game object. The code is build 54's. ClassicPopups.cs drives them.
namespace Accessibility
{
    internal class AccessibleAddFriendFrame : AccessibleUI
    {
        private static readonly AccessibleAddFriendFrame s_instance = new AccessibleAddFriendFrame();

        internal static AccessibleAddFriendFrame Get() => s_instance;

    internal void ReadFrame()
    {
		AccessibilityMgr.ShowUI(this);
		AccessibilityMgr.Output(this, GameStrings.Get("GLOBAL_ADDFRIEND_INSTRUCTION"));
    }

    public void HandleAccessibleInput()
    {
		return;
    }

    public string GetAccessibleHelp()
    {
		// This is actually overridden by the text box for entering BTag or email
		return "";
    }
    }

    internal class AccessibleBannerPopup : AccessibleRefocusableUI
    {
        private static readonly AccessibleBannerPopup s_instance = new AccessibleBannerPopup();

        internal static AccessibleBannerPopup For(BannerPopup target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        private BannerPopup m_target;
        private UberText m_header => m_target.m_header;
        private UberText m_text => m_target.m_text;
        private UIBButton m_dismissButton => m_target.m_dismissButton;

	internal void ReadPopup()
    {
		AccessibilityMgr.ShowUI(this);
		ReadContent();
    }

    // Rewrite (7 December 2026): read again when a popup on top of it closes (AccessibilityMgr.OnUIPopped), as the
    // reward scroll is when the banner over it closes
    public void OnGainedFocus()
    {
        if (m_target != null)
        {
            ReadContent();
        }
    }

	private void ReadContent()
    {
		AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);

		if (m_header != null && m_header.Text != null)
		{
			AccessibilityMgr.Output(this, GameStrings.Format(m_header.Text));
		}

		if (m_text != null && m_text.Text != null)
		{
			AccessibilityMgr.Output(this, GameStrings.Format(m_text.Text));
		}

		AccessibilityMgr.Output(this, GetAccessibleHelp());
    }

    public void HandleAccessibleInput()
    {
		if (AccessibleKey.CONFIRM.IsPressed())
        {
			if (m_dismissButton != null)
            {
                m_dismissButton?.TriggerRelease();
            }
			else
            {
				AccessibleInputMgr.ClickCenterOfScreen();
            }
        }
    }

    public string GetAccessibleHelp()
    {
        return AccessibleSpeech.PRESS_ENTER_TO_CONTINUE;
    }
    }

    internal class AccessibleWelcomeQuests : AccessibleUI
    {
        private static readonly AccessibleWelcomeQuests s_instance = new AccessibleWelcomeQuests();

        internal static AccessibleWelcomeQuests For(WelcomeQuests target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        private WelcomeQuests m_target;
        private Banner m_headlineBanner => m_target.m_headlineBanner;
        private PegUIElement m_clickCatcher => m_target.m_clickCatcher;
        private List<QuestTile> m_currentQuests => m_target.Field<List<QuestTile>>("m_currentQuests");

	private AccessibleListOfItems<AccessibleQuestTile> m_accessibleQuests;

	private AccessibleQuestTile m_accessibleQuestTile;

	internal void ReadQuests()
    {
		m_accessibleQuestTile = null;
		m_accessibleQuests = null;

        AccessibilityMgr.ShowUI(this);
        AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
        var welcome = m_target;
        HearthstoneAccess.Beside.Value("welcome quests", "headline", m_headlineBanner.m_headline.Text, () => HearthstoneAccess.MenuData.WelcomeQuestsHeadline(welcome)); // roadmap Phase 6, log only
        AccessibilityMgr.Output(this, m_headlineBanner.m_headline.Text);

		if (m_currentQuests.Count == 1)
        {
			m_accessibleQuestTile = new AccessibleQuestTile(this, m_currentQuests[0]);
			m_accessibleQuestTile.ReadAllLines();
        }
		else
        {
            var accessibleQuests = new List<AccessibleQuestTile>();
            foreach (var quest in m_currentQuests)
            {
                accessibleQuests.Add(new AccessibleQuestTile(this, quest));
            }

            m_accessibleQuests = new AccessibleListOfItems<AccessibleQuestTile>(this, accessibleQuests);
            m_accessibleQuests.StartReading();
        }
    }

    public void HandleAccessibleInput()
    {
        if (AccessibleKey.CONFIRM.IsPressed())
        {
			m_clickCatcher.TriggerRelease();
        }
        else
        {
			m_accessibleQuestTile?.HandleAccessibleInput();
            m_accessibleQuests?.HandleAccessibleInput();
        }
    }

    public string GetAccessibleHelp()
    {
		if (m_accessibleQuests != null)
        {
            GameStrings.PluralNumber[] pluralNumbers = new GameStrings.PluralNumber[1]
            {
                new GameStrings.PluralNumber
                {
                    m_index = 0,
                    m_number = 2 // Doesn't really matter as long as it's not 1
                }
            };

			var text = LocalizationUtils.FormatPlurals(LocalizationKey.UI_WELCOME_QUESTS_HELP, pluralNumbers);
			var confirmText = AccessibleSpeech.PRESS_CONFIRM_ONCE_DONE;

			return AccessibleSpeechUtils.CombineSentences(text, confirmText);
        }
		else if (m_accessibleQuestTile != null)
        {
            GameStrings.PluralNumber[] pluralNumbers = new GameStrings.PluralNumber[1]
            {
                new GameStrings.PluralNumber
                {
                    m_index = 0,
                    m_number = 1
                }
            };

			var text = LocalizationUtils.FormatPlurals(LocalizationKey.UI_WELCOME_QUESTS_HELP, pluralNumbers);
			var confirmText = AccessibleSpeech.PRESS_CONFIRM_ONCE_DONE;

			return AccessibleSpeechUtils.CombineSentences(text, confirmText);
        }

		return AccessibleSpeech.PRESS_ENTER_TO_CONTINUE;
    }
    }
}
