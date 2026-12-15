using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using UnityEngine;

// Build 54's accessibility blocks from RewardScroll (a reward shown after a quest, achievement or track level),
// RewardTrackForgotRewardsPopup and RewardTrackChooseOneItemPopup (the season roll's "you forgot rewards" popup and
// its choose-one reward picker), each moved into its own class beside the game object. The code is build 54's; the
// game's private members it used are read through the properties at the top. ClassicEndScreen.cs drives them.
namespace Accessibility
{
    internal class AccessibleRewardScroll : AccessibleRefocusableUI
    {
        private static readonly ConditionalWeakTable<RewardScroll, AccessibleRewardScroll> s_scrolls = new ConditionalWeakTable<RewardScroll, AccessibleRewardScroll>();

        internal static AccessibleRewardScroll For(RewardScroll scroll)
        {
            if (scroll == null)
            {
                return null;
            }
            if (!s_scrolls.TryGetValue(scroll, out var accessible))
            {
                accessible = new AccessibleRewardScroll { m_target = scroll };
                s_scrolls.Add(scroll, accessible);
            }
            return accessible;
        }

        private RewardScroll m_target;
        private Widget m_widget => m_target.Field<Widget>("m_widget");
        private const string HIDE = "CODE_HIDE";

        // Build 54 passed the data model into Initialize; it's the one bound to the scroll's widget (the game's own
        // favorite button reads it the same way)
        private RewardScrollDataModel m_dataModel => m_widget != null && m_widget.GetDataModel(257, out var model) ? model as RewardScrollDataModel : null;

        // RewardScroll.Show's start
        internal void OnShow() => ReadScroll();

        // A popup on top of it closed (AccessibilityMgr.OnUIPopped): after an adventure the "Cleared!" banner comes up
        // over the scroll and cuts its reading off, so it's read again once the banner closes (7 December 2026)
        public void OnGainedFocus()
        {
            if (m_target != null)
            {
                ReadContent();
            }
        }

        // Build 54's code from here (ReadContent split out of ReadScroll, for OnGainedFocus)

		private void ReadScroll()
        {
			AccessibilityMgr.ShowUI(this);
			ReadContent();
        }

		private void ReadContent()
        {
			if (m_dataModel == null)
			{
				// No data to read (build 54 went silent here, leaving no way to close it); Enter still closes it
				AccessibilityMgr.Output(this, AccessibleSpeechUtils.CombineSentences(LocalizedText.UI_POPUP, AccessibleSpeech.PRESS_ENTER_TO_CONTINUE));
				return;
			}

            AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);

            AccessibilityMgr.Output(this, m_dataModel.DisplayName);
			AccessibilityMgr.Output(this, m_dataModel.Description);

			ReadRewards();
        }

		private AccessibleListOfItems<AccessibleRewardItemDataModel> m_accessibleRewards;

		private AccessibleRewardItemDataModel m_accessibleReward;

        private void ReadRewards()
        {
            AccessibilityMgr.Output(this, LocalizedText.UI_REWARDS_TITLE);

			m_accessibleRewards = null; // Reset in case of reuse
			m_accessibleReward = null; // Reset in case of reuse

			var rewards = m_dataModel.RewardList.Items;
			var accessibleRewards = new List<AccessibleRewardItemDataModel>();

			foreach (var reward in rewards)
            {
				accessibleRewards.Add(new AccessibleRewardItemDataModel(this, reward));
            }
			if (accessibleRewards.Count == 0) {
				m_widget.TriggerEvent(HIDE);
				return;
			}
			m_accessibleRewards = new AccessibleListOfItems<AccessibleRewardItemDataModel>(this, accessibleRewards);

			if (m_accessibleRewards.Count == 1)
            {
				m_accessibleReward = m_accessibleRewards.Items[0];
				m_accessibleReward.ReadAllLines();
            }
			else
            {
                m_accessibleRewards.StartReading();
            }
        }

        public void HandleAccessibleInput()
        {
			if (AccessibleKey.CONFIRM.IsPressed())
            {
				m_widget.TriggerEvent(HIDE);
				// The tutorial's last reward (the Mage, from the chest after the Lich King): on to the main menu
				AccessibleTutorialProgressScreen.Get().OnRewardClosed();
            }
			else
            {
				if (m_accessibleReward != null)
                {
					m_accessibleReward.HandleAccessibleInput();
                }
				else
                {
                    m_accessibleRewards?.HandleAccessibleInput();
                }
            }
        }

        public string GetAccessibleHelp()
        {
			var helpText = LocalizationUtils.Get(LocalizationKey.UI_REWARD_SCROLL_HELP);
			var continueHelp = AccessibleSpeech.PRESS_ENTER_TO_CONTINUE;

			return AccessibleSpeechUtils.CombineSentences(helpText, continueHelp);
        }
    }

    internal class AccessibleRewardTrackForgotRewardsPopup : AccessibleUI
    {
        private static readonly ConditionalWeakTable<RewardTrackForgotRewardsPopup, AccessibleRewardTrackForgotRewardsPopup> s_popups = new ConditionalWeakTable<RewardTrackForgotRewardsPopup, AccessibleRewardTrackForgotRewardsPopup>();

        internal static AccessibleRewardTrackForgotRewardsPopup For(RewardTrackForgotRewardsPopup popup)
        {
            if (popup == null)
            {
                return null;
            }
            if (!s_popups.TryGetValue(popup, out var accessible))
            {
                accessible = new AccessibleRewardTrackForgotRewardsPopup { m_target = popup };
                s_popups.Add(popup, accessible);
            }
            return accessible;
        }

        private RewardTrackForgotRewardsPopup m_target;
        private UberText m_headerText => m_target.m_headerText;
        private UberText m_bodyText => m_target.m_bodyText;
        private Widget m_widget => m_target.Field<Widget>("m_widget");

        // Build 54's code from here

	private AccessibleMenu m_accessibleMenu;

	public void ReadPopup()
	{
		AccessibilityMgr.ShowUI(this);
		AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_POPUP), true);

		var root = m_target.gameObject;
		if (m_headerText.gameObject.activeInHierarchy)
        {
            var header = m_headerText.Text;
            HearthstoneAccess.Beside.Value("forgotten rewards", "header", header, () => HearthstoneAccess.MenuData.FromWidgetData(root, header)); // roadmap Phase 6, log only
            AccessibilityMgr.Output(this, header);
        }

		if (m_bodyText.gameObject.activeInHierarchy)
        {
            var body = m_bodyText.Text;
            HearthstoneAccess.Beside.Value("forgotten rewards", "body", body, () => HearthstoneAccess.MenuData.FromWidgetData(root, body));
            AccessibilityMgr.Output(this, body);
        }

		var okButton = AccessibleWidgetUtils.GetPegUIElement(m_widget, "Root/Button_Framed/Button_Framed/ButtonFramed");
		var okButtonText = AccessibleWidgetUtils.GetUberText(okButton, "Button/ButtonText");

		m_accessibleMenu = new AccessibleMenu(this, "", null);
		m_accessibleMenu.AddOption(GameStrings.Get(okButtonText.Text), () => AccessibleWidgetUtils.ClickButton(okButton));

		m_accessibleMenu.StartReading();
	}

    public void HandleAccessibleInput()
    {
		m_accessibleMenu?.HandleAccessibleInput();
    }

    public string GetAccessibleHelp()
    {
		return m_accessibleMenu?.GetHelp();
    }
    }

    internal class AccessibleRewardTrackChooseOneItemPopup : AccessibleUI
    {
        private static readonly ConditionalWeakTable<RewardTrackChooseOneItemPopup, AccessibleRewardTrackChooseOneItemPopup> s_popups = new ConditionalWeakTable<RewardTrackChooseOneItemPopup, AccessibleRewardTrackChooseOneItemPopup>();

        internal static AccessibleRewardTrackChooseOneItemPopup For(RewardTrackChooseOneItemPopup popup)
        {
            if (popup == null)
            {
                return null;
            }
            if (!s_popups.TryGetValue(popup, out var accessible))
            {
                accessible = new AccessibleRewardTrackChooseOneItemPopup { m_target = popup };
                s_popups.Add(popup, accessible);
                // Build 54 added this event to the popup's own handler
                popup.Field<WidgetTemplate>("m_widget")?.RegisterEventListener(eventName =>
                {
                    if (eventName == "SHOW_POPUP_AFTER_CONFIRM")
                    {
                        accessible.ChooseHeroSkin();
                    }
                });
            }
            return accessible;
        }

        private RewardTrackChooseOneItemPopup m_target;
        private GameObject gameObject => m_target.gameObject;
        private RewardListDataModel m_rewardListDataModel => m_target.Field<RewardListDataModel>("m_rewardListDataModel");
        private int m_numberOfItemsPerPage => m_target.Field<int>("m_numberOfItemsPerPage");
        private PageInfoDataModel m_pageInfo => m_target.Field<PageInfoDataModel>("m_pageInfo");
        private void SetPageData(int page) => MenuGameExtensions.Call(m_target, "SetPageData", page);

        // Build 54's code from here

		private enum State { LOADING, CHOOSING_SKIN, CONFIRMING };

		private State m_curState;

        private AccessibleListOfItems<AccessibleRewardItemDataModel> m_accessibleRewards;

        public void ReadPopup()
        {
			m_curState = State.LOADING;

            AccessibilityMgr.ShowUI(this);
            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_POPUP), true);

			var text = AccessibleWidgetUtils.GetUberText(gameObject, "Root/ItemTitle_Text");

            if (text.gameObject.activeInHierarchy)
            {
                var title = GameStrings.Get(text.Text);
                var root = gameObject;
                HearthstoneAccess.Beside.Value("reward track choice", "item title", title, () => HearthstoneAccess.MenuData.FromWidgetData(root, title)); // roadmap Phase 6, log only
                AccessibilityMgr.Output(this, title);
            }

			var accessibleRewards = new List<AccessibleRewardItemDataModel>();

			foreach (var item in m_rewardListDataModel.Items)
            {
				accessibleRewards.Add(new AccessibleRewardItemDataModel(this, item, false));
            }

			m_accessibleRewards = new AccessibleListOfItems<AccessibleRewardItemDataModel>(this, accessibleRewards);

			ChooseHeroSkin();
        }

        private void ChooseHeroSkin()
        {
            AccessibilityMgr.ShowUI(this);

			m_accessibleRewards?.StartReading();

			m_curState = State.CHOOSING_SKIN;
        }

        public void HandleAccessibleInput()
        {
			if (m_curState == State.LOADING)
            {
				return;
            }

			if (m_curState == State.CHOOSING_SKIN)
            {
                if (m_accessibleRewards?.HandleAccessibleInput() ?? false)
                {
                    var itemBeingReadIndex = m_accessibleRewards.GetItemBeingReadIndex();

                    TurnPageIfNeeded(itemBeingReadIndex);
                }
                else if (AccessibleKey.CONFIRM.IsPressed())
                {
                    ChooseReward(m_accessibleRewards.GetItemBeingReadIndex());
                }
            }
			else if (m_curState == State.CONFIRMING)
            {
				if (AccessibleKey.CONFIRM.IsPressed())
                {
                    ClickClaimButton();
                }
				else if (AccessibleKey.BACK.IsPressed())
                {
					m_curState = State.CHOOSING_SKIN;
					m_accessibleRewards.StartReading();
                }
            }
        }

        private void ChooseReward(int rewardIndex)
        {
			var rewardLayout = AccessibleUnityUtils.GetChildObject(gameObject, "Root/PageContainer/RewardLayout/");

			if (rewardLayout == null)
            {
				return;
            }

			var rewardElements = new List<PegUIElement>();
			foreach (var child in AccessibleUnityUtils.GetChildren(rewardLayout))
            {
				rewardElements.Add(AccessibleWidgetUtils.GetPegUIElement(child, "RewardTrackSkinChoiceItem/Root/Clickables/RegularHover_Clickable"));
            }

			var rewardInPageIndex = rewardIndex % m_numberOfItemsPerPage;
			AccessibleWidgetUtils.ClickButton(rewardElements[rewardInPageIndex]);

			m_curState = State.CONFIRMING;
			AccessibilityMgr.Output(this, GetAccessibleHelp());
        }

        private void ClickClaimButton()
        {
			var bottomContent = AccessibleUnityUtils.GetChildObject(gameObject, "Root/BottomContent");

			if (bottomContent != null)
            {
				var button = bottomContent.GetComponentInChildren<PegUIElement>();

				AccessibleWidgetUtils.ClickButton(button);
            }
        }

        private void TurnPageIfNeeded(int curItemIndex)
        {
			var pageIndex = Mathf.CeilToInt(curItemIndex / m_numberOfItemsPerPage);
            var page = Mathf.Clamp(pageIndex + 1, 1, m_pageInfo.TotalPages);
            SetPageData(page);
        }

        public string GetAccessibleHelp()
        {
			if (m_curState == State.CHOOSING_SKIN)
            {
                return m_accessibleRewards?.GetHelp(false);
            }
			else if (m_curState == State.CONFIRMING)
            {
				return LocalizedText.GLOBAL_PRESS_ENTER_TO_CONFIRM_OR_BACKSPACE_TO_CANCEL;
            }

			return "";
        }
    }
}

namespace Accessibility
{
    // Build 54's CoinPreview block (the collection's coin preview: flavor text, favorite)
    internal class AccessibleCoinPreview : AccessibleUI
    {
        private static readonly AccessibleCoinPreview s_instance = new AccessibleCoinPreview();

        internal static AccessibleCoinPreview For(CoinPreview target)
        {
            s_instance.m_target = target;
            return s_instance;
        }

        private CoinPreview m_target;
        private UIBButton m_favoriteButton => m_target.m_favoriteButton;
        private void BeginHideAnim() => MenuGameExtensions.Call(m_target, "BeginHideAnim");

        // Build 54's code from here

        private AccessibleMenu m_accessibleMenu;

        internal void ReadCoinPreview(CardDataModel cardDataModel)
        {
            AccessibilityMgr.ShowUI(this);

            m_accessibleMenu = new AccessibleMenu(this, cardDataModel.Name, BeginHideAnim);
            m_accessibleMenu.AddOption(LocalizationUtils.Get(LocalizationKey.SCREEN_COLLECTION_MANAGER_CRAFTING_READ_FLAVOR), () => AccessibilityMgr.Output(this, cardDataModel.FlavorText));

            if (m_favoriteButton.IsEnabled())
            {
                m_accessibleMenu.AddOption(m_favoriteButton.GetText(), m_favoriteButton.TriggerRelease);
            }

            m_accessibleMenu.StartReading();
        }

        public void HandleAccessibleInput()
        {
            m_accessibleMenu?.HandleAccessibleInput();
        }

        public string GetAccessibleHelp()
        {
            return m_accessibleMenu?.GetHelp();
        }
    }

    // Build 54's RankedCardBackProgressDisplay block (wins toward the season's card back, after a ranked game)
    internal static class AccessibleRankedCardBackProgress
    {
        internal static void ReadFooter(RankedCardBackProgressDisplay display)
        {
            var medalInfo = display.Field<MedalInfoTranslator>("m_medalInfo");
            if (medalInfo.GetSeasonCardBackWinsRemaining() == 0)
            {
                // Not incredible but given that this is a card back it's not worth it to keep a translation
                Output(GameStrings.Get("GLOBAL_REWARD_CARD_BACK_HEADLINE"));
            }
            else
            {
                // RankedCardBackProgressDisplay: the wins left for the season's card back (roadmap Phase 6, log only)
                HearthstoneAccess.Beside.Value("end of game", "card back wins", display.m_footerText.Text,
                    () => GameStrings.Format("GLOBAL_REMINDER_CARDBACK_SEASON_END_DIALOG", medalInfo.GetSeasonCardBackWinsRemaining()));
                Output(display.m_footerText.Text);
            }
        }

        private static void Output(string text)
        {
            AccessibilityMgr.Output(AccessibleEndGameScreen.Get(), text);
        }
    }
}
