using System;
using System.Collections.Generic;
using PegasusShared;
using Blizzard.GameService.SDK.Client.Integration;

// The friends list's game additions from build 54: FriendListChallengeMenu's static challenge and spectate helpers (a
// class build 54 added to the game), the challenge button's state (FriendListChallengeButton block), and members it
// made internal or added in BnetFriendMgr, FriendListFriendFrame and FriendListFrame.
namespace Accessibility
{
    internal static class FriendListChallengeMenu
    {
        public static void ClickSpectateButton(FriendListChallengeButton m_challengeButton)
        {
            BnetPlayer player = m_challengeButton.GetPlayer();
            SpectatorManager.Get().SpectatePlayer(player);
            m_challengeButton?.CloseFriendsListMenu();
        }

	public static void ClickVirtualChallengeButton(BnetPlayer player, FormatType format)
    {
		// Only used by accessibility when the menu isn't even open
		if (!CollectionManager.Get().AccountHasValidDeck(format))
        {
			if (format == FormatType.FT_STANDARD)
			{
				FireNoStandardDeckPopup();
			}
			else if (format == FormatType.FT_CLASSIC)
			{
				FireNoClassicDeckPopup();
			}
			else
			{
				FireNoWildDeckPopup(); // Wild == all so good as a catch-all for players who might be using OCR for something else
			}
		}
		else
        {
			SendFriendlyChallenge(player, format);
        }
    }

    private static void FireNoStandardDeckPopup()
    {
        AlertPopup.PopupInfo info = new AlertPopup.PopupInfo
        {
            m_headerText = GameStrings.Get("GLOBAL_FRIEND_CHALLENGE_HEADER"),
            m_text = GameStrings.Format("GLOBAL_FRIENDLIST_CHALLENGE_CHALLENGER_NO_STANDARD_DECK"),
            m_showAlertIcon = true,
            m_responseDisplay = AlertPopup.ResponseDisplay.OK
        };
        DialogManager.Get().ShowPopup(info);
    }

	private static void FireNoWildDeckPopup()
	{
		AlertPopup.PopupInfo info = new AlertPopup.PopupInfo
		{
			m_headerText = GameStrings.Get("GLOBAL_FRIEND_CHALLENGE_HEADER"),
			m_text = GameStrings.Format("GLOBAL_FRIENDLIST_CHALLENGE_CHALLENGER_NO_DECK"),
			m_showAlertIcon = true,
			m_responseDisplay = AlertPopup.ResponseDisplay.OK
		};
		DialogManager.Get().ShowPopup(info);
	}

	private static void FireNoClassicDeckPopup()
	{
		AlertPopup.PopupInfo info = new AlertPopup.PopupInfo
		{
			m_headerText = GameStrings.Get("GLOBAL_FRIEND_CHALLENGE_HEADER"),
			m_text = GameStrings.Format("GLOBAL_FRIENDLIST_CHALLENGE_CHALLENGER_NO_CLASSIC_DECK"),
			m_showAlertIcon = true,
			m_responseDisplay = AlertPopup.ResponseDisplay.OK
		};
		DialogManager.Get().ShowPopup(info);
	}

    private static void SendFriendlyChallenge(BnetPlayer player, FormatType format)
    {
        FriendChallengeMgr.Get().SetChallengeMethod(FriendChallengeMgr.ChallengeMethod.FROM_FRIEND_LIST);
        FriendChallengeMgr.Get().SendChallenge(player, format, enableDeckShare: true);
    }
    }

    internal static class AccessibleChallengeButton
    {

	internal enum ChallengeButtonState
	{
		UNKNOWN,
		CHALLENGE,
		SPECTATE,
		KICK_SPECTATOR,
		REVEAL_CARDS_TO_OPPONENT_SPECTATOR,
		INVITE_PLAYER_TO_SPECTATE,
		INVITED_PLAYER_TO_SPECTATE,
		CANNOT_INTERACT,
	};

	internal class ChallengeButtonDataModel
    {
		internal string text;
		internal string text2;
		internal ChallengeButtonState state;
		internal bool canClickButton;

		internal ChallengeButtonDataModel(string text, string text2, ChallengeButtonState state, bool canClickButton)
        {
			this.text = text;
			this.text2 = text2;
			this.state = state;
			this.canClickButton = canClickButton;
        }
    }

	internal static ChallengeButtonDataModel GetChallengeButtonDataModel(this FriendListChallengeButton button)
    {
		string text = string.Empty;
		string text2 = string.Empty;
		ChallengeButtonState state = ChallengeButtonState.UNKNOWN;
		bool canClickButton = true;

		BnetGameAccountId hearthstoneGameAccountId = button.GetPlayer().GetHearthstoneGameAccountId();
		SpectatorManager spectatorManager = SpectatorManager.Get();
		bool flag = PartyManager.Get().IsInBattlegroundsParty() && !SceneMgr.Get().IsInGame() && !GameMgr.Get().IsFindingGame();
		if (ChatMgr.Get().FriendListFrame.EditMode != FriendListFrame.FriendListEditMode.REMOVE_FRIENDS)
		{
			if (flag && PartyManager.Get().CanInvite(hearthstoneGameAccountId))
			{
				text = "GLOBAL_FRIENDLIST_BATTLEGROUNDS_TOOLTIP_INVITE_HEADER";
				text2 = "GLOBAL_FRIENDLIST_BATTLEGROUNDS_TOOLTIP_INVITE_BODY";
				state = ChallengeButtonState.CHALLENGE;
				canClickButton = true;
			}
			else if (flag && PartyManager.Get().CanKick(hearthstoneGameAccountId))
			{
				text = "GLOBAL_FRIENDLIST_BATTLEGROUNDS_TOOLTIP_KICK_HEADER";
				text2 = "GLOBAL_FRIENDLIST_BATTLEGROUNDS_TOOLTIP_KICK_BODY";
				state = ChallengeButtonState.CANNOT_INTERACT;
				canClickButton = false;
			}
			else if (flag && !PartyManager.Get().IsPartyLeader() && BnetFriendMgr.Get().IsFriend(button.GetPlayer()))
			{
				text = "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_HEADER";
				text2 = "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_BATTLEGROUNDS_PARTY_MEMBER";
				state = ChallengeButtonState.CANNOT_INTERACT;
				canClickButton = false;
			}
			else if (spectatorManager.HasInvitedMeToSpectate(hearthstoneGameAccountId))
			{
				text = "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_AVAILABLE_HEADER";
				text2 = "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_RECEIVED_INVITE_TEXT";
				state = ChallengeButtonState.SPECTATE;
				canClickButton = true;
			}
			else if (!spectatorManager.CanSpectate(button.GetPlayer()))
			{
				if (spectatorManager.IsSpectatingMe(hearthstoneGameAccountId))
				{
					text = "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_KICK_HEADER";
					text2 = "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_KICK_TEXT";
					state = ChallengeButtonState.KICK_SPECTATOR;
                    canClickButton = true;
                }
                else if (spectatorManager.CanInviteToSpectateMyGame(hearthstoneGameAccountId))
				{
					if (spectatorManager.IsPlayerSpectatingMyGamesOpposingSide(hearthstoneGameAccountId))
					{
						text = "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_INVITE_OTHER_SIDE_HEADER";
						text2 = "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_INVITE_OTHER_SIDE_TEXT";
						state = ChallengeButtonState.REVEAL_CARDS_TO_OPPONENT_SPECTATOR;
                        canClickButton = true;
                    }
                    else
					{
						text = "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_INVITE_HEADER";
						text2 = "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_INVITE_TEXT";
						state = ChallengeButtonState.INVITE_PLAYER_TO_SPECTATE;
                        canClickButton = true;
					}
				}
				else if (spectatorManager.IsInvitedToSpectateMyGame(hearthstoneGameAccountId))
				{
					text = "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_INVITED_HEADER";
					text2 = "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_INVITED_TEXT";
					state = ChallengeButtonState.INVITED_PLAYER_TO_SPECTATE;
                    canClickButton = false;
                }
                else if (spectatorManager.IsSpectatingPlayer(hearthstoneGameAccountId))
				{
					text = "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_SPECTATING_HEADER";
					text2 = "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_SPECTATING_TEXT";
					state = ChallengeButtonState.CANNOT_INTERACT;
                    canClickButton = false;
				}
				else if (spectatorManager.HasPreviouslyKickedMeFromGame(hearthstoneGameAccountId, SpectatorManager.GetSpectatorGameHandleFromPlayer(button.GetPlayer())))
				{
					text = "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_PREVIOUSLY_KICKED_HEADER";
					text2 = "GLOBAL_FRIENDLIST_SPECTATE_TOOLTIP_PREVIOUSLY_KICKED_TEXT";
					state = ChallengeButtonState.SPECTATE;
                    canClickButton = false;
				}
				else
				{
                    text = "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_HEADER";

                    if (!FriendChallengeMgr.Get().AmIAvailable())
                    {
                        if (BnetPresenceMgr.Get().GetMyPlayer().IsAppearingOffline())
                        {
                            text2 = "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_IM_APPEARING_OFFLINE";
							state = ChallengeButtonState.CHALLENGE;
							canClickButton = false;
                        }
                        else
                        {
                            if (!flag || BnetFriendMgr.Get().IsFriend(button.GetPlayer()))
                            {
                                text2 = "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_IM_UNAVAILABLE";
                                state = ChallengeButtonState.CHALLENGE;
                                canClickButton = false;
                            }
                            else
                            {
                                text2 = "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_AVAILABLE";
								state = ChallengeButtonState.CHALLENGE;
								canClickButton = true;
                            }
                        }
                    }
                    else
                    {
                        if (!FriendChallengeMgr.Get().CanChallenge(button.GetPlayer()) && BnetFriendMgr.Get().IsFriend(button.GetPlayer()))
                        {
                            text2 = "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_THEYRE_UNAVAILABLE";
                            state = ChallengeButtonState.CHALLENGE;
                            canClickButton = false;
                        }
                        else
                        {
                            if ((!BnetRecentPlayerMgr.Get().IsCurrentOpponent(button.GetPlayer()) && !BnetRecentPlayerMgr.Get().IsRecentStranger(button.GetPlayer())) || BnetNearbyPlayerMgr.Get().IsNearbyStranger(button.GetPlayer()))
                            {
                                text2 = "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_AVAILABLE";
                                state = ChallengeButtonState.CHALLENGE;
                                canClickButton = true;
                            }
                            else
                            {
                                text2 = "GLOBAL_FRIENDLIST_CHALLENGE_BUTTON_UNAVAILABLE";
                                state = ChallengeButtonState.CHALLENGE;
                                canClickButton = false;
                            }
                        }
                    }
                }
            }
      else
      {
        state = ChallengeButtonState.SPECTATE;
        canClickButton = true;
      }
    }

		if (UniversalInputManager.Get().IsTouchMode())
		{
			if (GameStrings.HasKey(text + "_TOUCH"))
			{
				text += "_TOUCH";
			}
			if (GameStrings.HasKey(text2 + "_TOUCH"))
			{
				text2 += "_TOUCH";
			}
		}

		return new ChallengeButtonDataModel(text, text2, state, canClickButton);
    }

	internal static string FormatHeadline(this FriendListChallengeButton button, string text)
    {
        return GameStrings.Get(text);
    }

	internal static string FormatBodytext(this FriendListChallengeButton button, string text2)
    {
        return GameStrings.Format(text2, button.GetPlayer().GetBestName());
    }

	internal static void CloseChallengeMenu(this FriendListChallengeButton button)
	{
		button.Field<Hearthstone.UI.Widget>("m_flyoutMenuWidget")?.TriggerEvent("CODE_FLYOUT_MENU_DISMISSED");
	}

	internal static void CloseFriendsListMenu(this FriendListChallengeButton button)
	{
		ChatMgr.Get().CloseFriendsList();
	}
  
    }

    internal static class FriendListGameExtensions
    {
        // BnetFriendMgr (added by build 54)
        internal static int GetMaxFriends(this BnetFriendMgr mgr) => mgr.Field<int>("m_maxFriends");

        internal static int GetMaxSentInvites(this BnetFriendMgr mgr) => mgr.Field<int>("m_maxSentInvites");

        internal static List<BnetInvitation> GetSentInvites(this BnetFriendMgr mgr) => mgr.Field<List<BnetInvitation>>("m_sentInvites");

        // FriendListFriendFrame.OpenChatWithFriend (added by build 54)
        internal static void OpenChatWithFriend(this FriendListFriendFrame friendFrame)
        {
            var friendListFrame = friendFrame.Field<FriendListFrame>("m_friendListFrame");
            var player = friendFrame.Field<BnetPlayer>("m_player");
            if (!(friendListFrame != null) || !friendListFrame.IsInEditMode)
            {
                FriendMgr.Get().SetSelectedFriend(player);
                if (BnetFriendMgr.Get().IsFriend(player.GetAccountId()))
                {
                    SoundManager.Get().LoadAndPlay("Small_Click.prefab:2a1c5335bf08dc84eb6e04fc58160681");
                    ChatMgr.Get().OnFriendListFriendSelected(player);
                }
            }
        }

        // FriendListFrame.GetRenderedItems<T> (private and generic in the game)
        internal static List<T> GetRenderedItems<T>(this FriendListFrame frame) where T : UnityEngine.MonoBehaviour
        {
            foreach (var m in typeof(FriendListFrame).GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public))
            {
                if (m.Name == "GetRenderedItems" && m.IsGenericMethodDefinition)
                {
                    return m.MakeGenericMethod(typeof(T)).Invoke(frame, null) as List<T>;
                }
            }
            return new List<T>();
        }

        // FriendListFrame.CloseFlyoutMenu (added by build 54)
        internal static void CloseFlyoutMenu(this FriendListFrame frame)
        {
            var flyoutMenu = frame.flyoutMenu;
            if (!(flyoutMenu == null))
            {
                frame.SetField("m_flyoutOpen", false);
                flyoutMenu.SetActive(value: false);
                MenuGameExtensions.Call(frame, "UpdateFlyoutButtonGlow");
                frame.FlyoutClosed?.Invoke();
            }
        }
    }
}
