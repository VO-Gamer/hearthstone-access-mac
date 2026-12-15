using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using UnityEngine;
using PegasusShared;
using Text = HearthstoneAccess.Core.Text;
using FriendListItem = FriendListFrame.FriendListItem;

// Build 54's accessibility block from FriendListFrame, moved into its own class beside the game object. The code is build 54's;
// the game's private members it used are read through the properties at the top.
namespace Accessibility
{
    internal class AccessibleFriendListFrame : AccessibleUI
    {
        private static readonly AccessibleFriendListFrame s_instance = new AccessibleFriendListFrame();

        internal static AccessibleFriendListFrame Get() => s_instance;

        private FriendListFrame m_target;

        internal AccessibleFriendListFrame Attach(FriendListFrame target)
        {
            if (target != null && target != m_target)
            {
                ClassicGame.StartFresh(this);
                WatchScrolling(target);
            }
            m_target = target;
            return this;
        }

        // Build 54 read the list again each time the game's list scrolled (its FriendListFrame.InitItems added that to
        // items.Scrolled). The game only makes rows for the friends on screen and two either side, so the friends further
        // down exist only after a scroll; without this the list stopped after the first screenful (5 December 2026, player
        // report: "once I get to friend 14 I can't go further").
        private TouchList m_watchedList;

        private void WatchScrolling(FriendListFrame target)
        {
            try
            {
                if (m_watchedList != null)
                {
                    m_watchedList.Scrolled -= OnListScrolled;
                }
                m_watchedList = target.items;
                if (m_watchedList != null)
                {
                    m_watchedList.Scrolled += OnListScrolled;
                }
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogDebug($"friends list: couldn't follow its scrolling: {e.Message}");
            }
        }

        private void OnListScrolled()
        {
            try
            {
                UpdateAccessibleFriends();
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogDebug($"friends list: reading it again after a scroll failed: {e.Message}");
            }
        }

        private List<FriendListFrame.FriendListItem> m_allItems => m_target.Field<List<FriendListFrame.FriendListItem>>("m_allItems");
        private bool m_flyoutOpen => m_target.Field<bool>("m_flyoutOpen");


	private enum State {
		LOADING,
		MAIN_MENU,
		READING_FRIEND_INVITES,
		READING_FRIEND_INVITE,
		READING_PROFILE,
		READING_FRIENDS_LIST,
		CHALLENGING_FRIEND,
		ADDING_FRIENDS,
		REMOVING_FRIENDS,
		INTERACTING_WITH_FRIEND,
		INTERACTING_WITH_RECENT,
		READING_NEARBY_LIST,
		READING_RECENT_LIST,
	}

	private State m_curState;

	private AccessibleMenu m_mainMenu;

	private AccessibleMenu m_interactWithFriendMenu;

	private AccessibleMenu m_interactWithRecentMenu;

	private AccessibleMenu m_challengeFriendMenu;

	private AccessibleMenu m_handleRequestMenu;

	private AccessibleListOfItems<AccessibleFriendListFriendFrame> m_accessibleFriends;

	private AccessibleListOfItems<AccessibleFriendListRequestFrame> m_accessibleRequests;

	private AccessibleListOfItems<AccessibleRecentPlayer> m_accessibleRecents;

	private AccessiblePlayerProfile m_accessibleProfile;

	private List<BnetPlayer> m_allFriends; // Needed so that indexes in the friend list can be calculated properly.

	private bool m_shouldGoToTop = false, m_shouldGoToBottom = false;

	internal void ReadFriendsMenu()
    {
		if (m_flyoutOpen)
        {
			m_target.CloseFlyoutMenu();
        }

		m_curState = State.LOADING;
		m_accessibleFriends = new AccessibleListOfItems<AccessibleFriendListFriendFrame>(this, new List<AccessibleFriendListFriendFrame>());
		m_accessibleFriends.onReadItem = OnReadFriend;
		m_accessibleRecents = new AccessibleListOfItems<AccessibleRecentPlayer>(this, new List<AccessibleRecentPlayer>());

		AccessibilityMgr.ShowUI(this);

		m_mainMenu = new AccessibleMenu(this, LocalizationUtils.Get(LocalizationKey.UI_SOCIAL_MENU_NAME), BnetBar.Get().m_friendButton.TriggerRelease);

		if ((bool)MenuGameExtensions.Call(m_target, "DoesHeaderExist", MobileFriendListItem.TypeFlags.Request))
        {
            var requestsHeader = (FriendListItemHeader)MenuGameExtensions.Call(m_target, "FindOrCreateHeader", MobileFriendListItem.TypeFlags.Request);
			// FriendListFrame: "Friend Requests (n)" counts the requests BnetFriendMgr has received (roadmap Phase 6, log only)
			HearthstoneAccess.Beside.Value("friends list", "requests header", requestsHeader.m_Text.Text, HearthstoneAccess.MenuData.RequestsHeader);
			m_mainMenu.AddOption(requestsHeader.m_Text.Text, ReadFriendRequests);
        }

		// Nearby Players stays off, as in build 54 (5 December 2026 review): the official mod's count left them out on
		// purpose (GetNearbyOrRecentPlayersCount skipped that one type, so the option never showed), and its nearby
		// reader below is marked broken since Hearthstone 23.0. ReadNearbyList is kept for when it's fixed.
		const bool nearbyPlayersReader = false;
		if (nearbyPlayersReader && (bool)MenuGameExtensions.Call(m_target, "DoesHeaderExist", MobileFriendListItem.TypeFlags.NearbyPlayer) && GetNearbyOrRecentItems(MobileFriendListItem.TypeFlags.NearbyPlayer).Count > 0)
        {
            var nearbyHeader = (FriendListItemHeader)MenuGameExtensions.Call(m_target, "FindOrCreateHeader", MobileFriendListItem.TypeFlags.NearbyPlayer);
			m_mainMenu.AddOption(nearbyHeader.m_Text.Text, ReadNearbyList);
        }

        int recentCount = BnetRecentPlayerMgr.Get().GetRecentPlayers().Count;
        if (recentCount > 0)
        {
			m_mainMenu.AddOption(GameStrings.Format("GLOBAL_FRIENDLIST_RECENT_PLAYERS_HEADER", recentCount), ReadRecentList);
        }

		var numFriends = BnetFriendMgr.Get().GetFriendCount();
		var haveFriends = numFriends > 0;
		// Build 54 hid "Add friends" when the friends list or the sent invites were full. The limits are set once from
		// Battle.net (BnetFriendMgr.InitMaximums) and the game itself never reads them; a limit of 0 made both look full
		// and hid the option for everyone (5 December 2026, player report). The game's own Add Friend button is always
		// there, so only a limit that's known and reached hides it now.
		int maxFriends = BnetFriendMgr.Get().GetMaxFriends();
		int maxSentInvites = BnetFriendMgr.Get().GetMaxSentInvites();
		int sentInvites = BnetFriendMgr.Get().GetSentInvites()?.Count ?? 0;
		var friendlistIsFull = maxFriends > 0 && numFriends >= maxFriends;
		var sentInvitesFull = maxSentInvites > 0 && sentInvites >= maxSentInvites;
		var canAddFriends = !friendlistIsFull && !sentInvitesFull;
		AccessibilityUtils.LogDebug($"friends menu: {numFriends} friends (limit {maxFriends}), {sentInvites} sent invites (limit {maxSentInvites})");

		if (haveFriends && !AreAllFriendsNearby())
        {
            m_mainMenu.AddOption(GetFriendsHeaderText(false), ReadFriendsList);
        }

        m_mainMenu.AddOption(GameStrings.Get("GLUE_PROGRESSION_PROFILE_TITLE"), ReadProfile);

		if (canAddFriends)
        {
            m_mainMenu.AddOption(GameStrings.Get("GLUE_FRIEND_LIST_ADD_FRIENDS"), AddFriend);
        }

        if (haveFriends)
        {
            m_mainMenu.AddOption(GameStrings.Get("GLUE_FRIEND_LIST_REMOVE_FRIENDS"), ReadRemoveFriendsMenu);
        }

		m_mainMenu.StartReading();

		m_curState = State.MAIN_MENU;
    }

	internal void OnFriendsChanged(FriendListFrame frame, bool requestsChanged, bool friendsChanged)
	{
		if (frame != m_target || !AccessibilityMgr.IsCurrentlyFocused(this))
		{
			return;
		}
		// The list's layout hooks already update visible friend rows. A background change must not
		// close an interaction menu or take focus from a dialog.
		if (((requestsChanged || friendsChanged) && m_curState == State.MAIN_MENU)
			|| (requestsChanged && (m_curState == State.READING_FRIEND_INVITES || m_curState == State.READING_FRIEND_INVITE)))
		{
			ReadFriendsMenu();
		}
	}

	private bool AreAllFriendsNearby()
	{
		var friends = BnetFriendMgr.Get().GetFriends();
		foreach (var friend in friends)
		{
			if (!BnetNearbyPlayerMgr.Get().IsNearbyPlayer(friend))
			{
				return false;
			}
		}

		return true;
	}

	private void AddFriend()
    {
		m_target.addFriendButton.TriggerRelease();
    }

    private void ReadRemoveFriendsMenu()
    {
		ReadRemoveFriendsList();
    }

    internal void ReadRemoveFriendsList()
    {
		m_curState = State.REMOVING_FRIENDS;
		ScrollToTop();
		UpdateAccessibleFriends();
		AddFriendListCallbacks();
		m_accessibleFriends.StartReadingFromIndex(0);

		if (m_accessibleFriends.Count == 0)
		{
			AccessibilityUtils.LogFatalError("ReadRemoveFriendsList() reached an empty list");
			return;
		}
    }

    private void ReadFriendRequests()
    {
		var requests = m_target.GetRenderedItems<FriendListRequestFrame>();

		var accessibleRequests = new List<AccessibleFriendListRequestFrame>();

		foreach(var request in requests)
        {
			accessibleRequests.Add(new AccessibleFriendListRequestFrame(this, request));
        }

		m_accessibleRequests = new AccessibleListOfItems<AccessibleFriendListRequestFrame>(this, accessibleRequests);
		RereadRequestsList();
    }

    private void RereadRequestsList()
    {
		m_accessibleRequests.StartReading();
		m_curState = State.READING_FRIEND_INVITES;
    }

    private void ReadFriendsList()
    {
		m_curState = State.READING_FRIENDS_LIST;
		// Sorted again in the order chosen in the mod options (fl-sort-compare), in case it was changed
		try
		{
			MenuGameExtensions.Call(m_target, "SortAndRefreshTouchList");
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogDebug($"friends list: couldn't sort: {e.Message}");
		}
		ScrollToTop();
		UpdateAccessibleFriends();
		AddFriendListCallbacks();
		m_accessibleFriends.StartReadingFromIndex(0);

		if (m_accessibleFriends.Count == 0)
		{
			return;
		}
    }

	private void OnReadFriend(AccessibleFriendListFriendFrame friend)
	{
		var item = friend.GetFriendListFriendFrame()?.GetComponent<MobileFriendListItem>();
		if (item != null)
		{
			ScrollIntoView(m_target.items, item);
		}
		AccessibilityUtils.LogDebug($"OnReadFriend: scroll value is now {m_target.items.ScrollValue}");
	}

	// Friends and Remove friends start from the top (5 December 2026): the list may have been left scrolled down, and build
	// 54 started from whichever friend the game had made first
	private void ScrollToTop()
	{
		try
		{
			var list = m_target.items;
			if (list != null && list.ScrollableAmount > 0f && !Mathf.Approximately(list.ScrollValue, 0f))
			{
				list.ScrollValue = 0f;
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogDebug($"friends list: couldn't scroll to the top: {e.Message}");
		}
	}

	// What TouchList.ScrollToItem means to do: bring the row fully into view. The game's ScrollToItem moves the list's
	// content in world units, which on this scaled list goes the wrong way and further each time (5 December 2026 log:
	// scroll values 0, -0.16, -1.2, -6.8 ... -13,700,000 once past the first screenful). This measures what it measures
	// (the row and the list's visible area, both in the content's own space, where the rows run along the list's
	// direction) and moves with ScrollValue, which keeps the list in range, makes the rows that come into view and
	// raises Scrolled (the list is read again then).
	private static void ScrollIntoView(TouchList list, MobileFriendListItem item)
	{
		var content = item.transform.parent;
		var clip = list.GetComponent<Collider>();
		float scrollable = list.ScrollableAmount;
		if (content == null || clip == null || scrollable <= 0f)
		{
			return;
		}
		int d = list.orientation == TouchList.Orientation.Vertical ? (list.layoutPlane == TouchList.LayoutPlane.XY ? 1 : 2) : 0;
		float scale = Mathf.Abs(item.transform.localScale[d]);
		float itemMin = item.transform.localPosition[d] + item.LocalBounds.min[d] * scale;
		float itemMax = item.transform.localPosition[d] + item.LocalBounds.max[d] * scale;
		Vector3 a = content.InverseTransformPoint(clip.bounds.min);
		Vector3 b = content.InverseTransformPoint(clip.bounds.max);
		float clipMin = Mathf.Min(a[d], b[d]);
		float clipMax = Mathf.Max(a[d], b[d]);
		float position = content.localPosition[d];
		if (itemMax > clipMax)
		{
			position -= itemMax - clipMax;
		}
		else if (itemMin < clipMin)
		{
			position += clipMin - itemMin;
		}
		float value = Mathf.Clamp01(-position / scrollable);
		if (!Mathf.Approximately(value, list.ScrollValue))
		{
			list.ScrollValue = value;
		}
	}

	// The friends list order, the player's choice in the mod options (14 December 2026): the game's own (friends in
	// Hearthstone first, then other games, then online, then offline; the default, and "the old way should still
	// exist"), alphabetical, or the ones you last played with,
	// spectated or chatted with first (TimeLastAddedToRecentPlayers, the time the game keeps for its Recent players
	// section), then alphabetical (mod options). The friends come before the Recent players section. Null: the
	// game's own order.
	internal static int? CompareItems(FriendListFrame.FriendListItem item1, FriendListFrame.FriendListItem item2)
	{
		var type1 = item1.SubType;
		var type2 = item2.SubType;
		if (type1 != type2)
		{
			if (type1 == MobileFriendListItem.TypeFlags.Friend && type2 == MobileFriendListItem.TypeFlags.RecentPlayer)
			{
				return -1;
			}
			if (type1 == MobileFriendListItem.TypeFlags.RecentPlayer && type2 == MobileFriendListItem.TypeFlags.Friend)
			{
				return 1;
			}
			return null;
		}
		if (type1 != MobileFriendListItem.TypeFlags.Friend || item1.IsHeader || item2.IsHeader
			|| AccessibleModOptions.FriendsOrder == AccessibleModOptions.FriendsOrderKind.Game)
		{
			return null;
		}
		var friend1 = item1.GetFriend();
		var friend2 = item2.GetFriend();
		if (friend1 == null || friend2 == null)
		{
			return null;
		}
		if (AccessibleModOptions.FriendsOrder == AccessibleModOptions.FriendsOrderKind.Recent)
		{
			int recent = friend2.TimeLastAddedToRecentPlayers.CompareTo(friend1.TimeLastAddedToRecentPlayers);
			if (recent != 0)
			{
				return recent;
			}
		}
		int byName = string.Compare(SortName(friend1), SortName(friend2), StringComparison.CurrentCultureIgnoreCase);
		return byName != 0 ? byName : string.CompareOrdinal(friend1.GetBattleTag()?.GetString() ?? "", friend2.GetBattleTag()?.GetString() ?? "");
	}

	private static string SortName(BnetPlayer player)
	{
		try
		{
			return FriendUtils.GetFriendListName(player, addColorTags: false) ?? player.GetBestName() ?? "";
		}
		catch (Exception)
		{
			return player.GetBestName() ?? "";
		}
	}

	private int GetIndexOfFriend(AccessibleFriendListFriendFrame item)
	{
		return m_allFriends.IndexOf(item.GetFriendListFriendFrame().GetFriend()) + 1;
	}

	private void AddFriendListCallbacks()
	{
		m_accessibleFriends.getItemIndex = GetIndexOfFriend;
		m_accessibleFriends.SetCountOverride(m_allFriends.Count);
	}

	private void RemoveFriendListCallbacks()
	{
		m_accessibleFriends.getItemIndex = null;
		m_accessibleFriends.SetCountOverride(-1);
	}

	internal void UpdateAccessibleFriends()
	{
		AccessibilityUtils.LogDebug($"UpdateAccessibleFriends: Current scroll value is {m_target.items.ScrollValue}");
		if (m_accessibleFriends != null && (m_curState == State.READING_FRIENDS_LIST || m_curState == State.REMOVING_FRIENDS))
		{
			var renderedFriends = m_target.GetRenderedItems<FriendListFriendFrame>();
			var addedFriends = new HashSet<BnetPlayer>();

			var accessibleFriends = new List<AccessibleFriendListFriendFrame>();

			foreach (var rf in renderedFriends)
			{
				var bnetPlayer = rf.GetFriend();

				// Nearby/recents are also "friends" but we don't want to traverse through them. A friend you recently
				// played or chatted with has a second row in the game's Recent players section: only the friends
				// section's row counts (14 December 2026, player: "sometimes people show up twice")
				if (BnetFriendMgr.Get().IsFriend(bnetPlayer) && !addedFriends.Contains(bnetPlayer) && !rf.Field<bool>("m_isRecentPlayerFrame"))
				{
					accessibleFriends.Add(new AccessibleFriendListFriendFrame(this, rf));
					addedFriends.Add(bnetPlayer);
				}
			}

			m_allFriends = new List<BnetPlayer>();
			foreach (var listItem in m_allItems)
			{
				var friend = listItem.GetFriend();
				if (friend != null)
				{
					m_allFriends.Add(friend);
				}
			}

			m_accessibleFriends.UpdateItems(accessibleFriends, true);
			m_accessibleFriends.SetCountOverride(m_allFriends.Count);
			if (m_shouldGoToTop)
			{
				m_accessibleFriends.StartReadingFromIndex(0);
				m_shouldGoToTop = false;
			}
			else if (m_shouldGoToBottom)
			{
				m_accessibleFriends.StartReadingFromIndex(m_accessibleFriends.Items.Count - 1);
				m_shouldGoToBottom = false;
			}
		}
	}

    private void RereadFriendsList()
    {
		UpdateAccessibleFriends();
		if (m_accessibleFriends.Count == 0)
		{
			ReadFriendsMenu();
			return;
		}

		m_accessibleFriends.StartReading();
		m_curState = State.READING_FRIENDS_LIST;
    }

    internal void RereadRemoveFriendsList()
    {
		UpdateAccessibleFriends();
		if (m_accessibleFriends.Count == 0)
		{
			ReadFriendsMenu();
			return;
		}

		m_accessibleFriends.StartReading();
		m_curState = State.REMOVING_FRIENDS;
    }

    private void ReadNearbyList()
    {
		var nearbyPlayers = GetNearbyFriends();
		var renderedFriends = m_target.GetRenderedItems<FriendListFriendFrame>();

		var addedFriends = new HashSet<BnetPlayer>();

		var nearbyFriendListFrames = new List<FriendListFriendFrame>();
		foreach (var rf in renderedFriends)
		{
			var bnetFriend = rf.GetFriend();

			// TODO: Review this since the dedupe broke with 23.0
			if (nearbyPlayers.Contains(bnetFriend) && !addedFriends.Contains(bnetFriend))
			{
				nearbyFriendListFrames.Add(rf);
				addedFriends.Add(bnetFriend);
			}
		}

		var accessibleNearbyPlayers = new List<AccessibleFriendListFriendFrame>();

		foreach(var player in nearbyFriendListFrames)
        {
			accessibleNearbyPlayers.Add(new AccessibleFriendListFriendFrame(this, player));
        }

		m_accessibleFriends.UpdateItems(accessibleNearbyPlayers);
		RemoveFriendListCallbacks();
		m_accessibleFriends.StartReadingFromIndex(0);

		if (m_accessibleFriends.Count == 0)
		{
			return;
		}

		m_curState = State.READING_NEARBY_LIST;
    }

    internal void ReadRecentList()
    {
		var recents = BnetRecentPlayerMgr.Get().GetRecentPlayers();

		var accessibleRecentPlayers = new List<AccessibleRecentPlayer>();

		foreach(var player in recents)
        {
			accessibleRecentPlayers.Add(new AccessibleRecentPlayer(this, player));
        }

		m_accessibleRecents.UpdateItems(accessibleRecentPlayers);
		m_accessibleRecents.StartReadingFromIndex(0);

		m_curState = State.READING_RECENT_LIST;
    }

	private void RereadRecentList()
	{
		m_accessibleRecents.StartReading();
		m_curState = State.READING_RECENT_LIST;
	}

    private void RereadNearbyList()
    {
		if (m_accessibleFriends.Count == 0)
		{
			ReadFriendsMenu();
			return;
		}

		m_accessibleFriends.StartReading();
		m_curState = State.READING_NEARBY_LIST;
    }

	private void InteractWithRecent(AccessibleRecentPlayer recent)
	{
		SetupInteractWithRecentMenu(recent.GetPlayer());
	}

	private void SetupInteractWithRecentMenu(BnetPlayer recent)
	{
		m_interactWithRecentMenu = new AccessibleMenu(this, "", RereadRecentList);

		if (BnetFriendMgr.Get().IsFriend(recent))
		{
			m_interactWithRecentMenu.AddOption(LocalizationUtils.Get(LocalizationKey.UI_SOCIAL_CHAT_SEND_MESSAGE), () => ChatWithRecentPlayer(recent));
		}
		else if (!BnetRecentPlayerMgr.Get().IsCurrentOpponent(recent))
		{
			m_interactWithRecentMenu.AddOption(GameStrings.Get("GLOBAL_ADDFRIEND_BUTTON"), () => AddRecentPlayerAsFriend(recent));
		}
		m_interactWithRecentMenu.AddOption(GameStrings.Get("GLOBAL_FRIENDLIST_CHALLENGE_MENU_REPORT_BUTTON"), () => ReportRecentPlayer(recent));
		m_interactWithRecentMenu.StartReading();
		m_curState = State.INTERACTING_WITH_RECENT;
	}

	private void ChatWithRecentPlayer(BnetPlayer recent)
	{
		ChatMgr.Get().OnFriendListFriendSelected(recent);
	}

	private void AddRecentPlayerAsFriend(BnetPlayer recent)
	{
		BnetFriendMgr.Get().SendInviteByBattleTag(recent.GetBattleTag().GetString());
		ReadRecentList();
	}

	private void ReportRecentPlayer(BnetPlayer recent)
	{
		AccessibleReportingPopup.show(recent, RereadRecentList, () => SetupInteractWithRecentMenu(recent));
	}

    private void ReadProfile()
    {
		m_accessibleProfile = new AccessiblePlayerProfile(this, m_target.me);
		m_accessibleProfile.ReadLine();
		m_curState = State.READING_PROFILE;
    }

    private void OnDisable()
    {
		AccessibilityMgr.HideUI(this);
    }

    private string GetFriendsHeaderText(bool useXOfY=true)
    {
		List<FriendListItem> friendItems = (List<FriendListItem>)MenuGameExtensions.Call(m_target, "GetFriendItems");
		int num = 0;
		foreach (FriendListItem item in friendItems)
		{
			BnetPlayer friend = item.GetFriend();
			if (friend.IsOnline())
			{
				num++;
			}
		}
		int count = friendItems.Count;

        return (useXOfY && num != count) ? GameStrings.Format("GLOBAL_FRIENDLIST_FRIENDS_HEADER", num, count) : GameStrings.Format("GLOBAL_FRIENDLIST_FRIENDS_HEADER_ALL_ONLINE", num);
    }

	private List<FriendListItem> GetNearbyOrRecentItems(MobileFriendListItem.TypeFlags typeFlag)
	{
		List<FriendListItem> list = new List<FriendListItem>();
		foreach (FriendListItem allItem in m_allItems)
		{
			if (allItem.ItemMainType == typeFlag)
			{
				list.Add(allItem);
			}
		}
		return list;
	}

	private List<BnetPlayer> GetNearbyFriends()
	{
		var ret = new List<BnetPlayer>();

		var nearbyItems = GetNearbyOrRecentItems(MobileFriendListItem.TypeFlags.NearbyPlayer);

		foreach (var item in nearbyItems)
		{
			ret.Add(item.GetNearbyPlayer());
		}

		return ret;
	}

    public void HandleAccessibleInput()
    {
		if (m_curState == State.MAIN_MENU)
		{
			m_mainMenu?.HandleAccessibleInput();
		}
		else if (m_curState == State.READING_FRIENDS_LIST)
        {
            if (AccessibleKey.CONFIRM.IsPressed())
            {
				var curFriend = m_accessibleFriends.GetItemBeingRead()?.GetFriendListFriendFrame();
				if (curFriend == null)
				{
					m_accessibleFriends.StartReading();
				}
				else
				{
					InteractWithFriend(curFriend);
				}
			}
			else if (AccessibleKey.BACK.IsPressed())
            {
				ReadFriendsMenu();
            }
			else
            {
				if (m_accessibleFriends?.HandleAccessibleInput() ?? false)
				{
					var curFriend = m_accessibleFriends.GetItemBeingRead()?.GetFriendListFriendFrame();
					if (curFriend != null && !curFriend.gameObject.activeSelf)
					{
						// Activate challenge buttons since we depend on it (even though they're hidden)
						curFriend.gameObject.SetActive(true);
					}
				}
			}
        }
		else if (m_curState == State.CHALLENGING_FRIEND)
		{
			m_challengeFriendMenu?.HandleAccessibleInput();
		}
		else if (m_curState == State.READING_NEARBY_LIST)
        {
            if (AccessibleKey.CONFIRM.IsPressed())
            {
				var curPlayer = m_accessibleFriends.GetItemBeingRead()?.GetFriendListFriendFrame();
				if (curPlayer == null)
				{
					m_accessibleFriends.StartReading();
				}
				else
				{
					InteractWithNearbyPlayer(curPlayer);
				}
            }
			else if (AccessibleKey.BACK.IsPressed())
            {
				ReadFriendsMenu();
            }
			else
            {
                m_accessibleFriends?.HandleAccessibleInput();
            }
        }
		else if (m_curState == State.REMOVING_FRIENDS)
        {
            if (AccessibleKey.CONFIRM.IsPressed())
            {
				var curFriend = m_accessibleFriends.GetItemBeingRead()?.GetFriendListFriendFrame();
				if (curFriend != null)
				{
					MenuGameExtensions.Call(curFriend, "OnDeleteFriendButtonPressed");
				}
				else
				{
					m_accessibleFriends.StartReading();
				}
            }
			else if (AccessibleKey.BACK.IsPressed())
            {
				ReadFriendsMenu();
            }
			else
            {
                m_accessibleFriends?.HandleAccessibleInput();
            }
        }
		else if (m_curState == State.READING_PROFILE)
        {
			if (AccessibleKey.CONFIRM.IsPressed())
            {
				m_accessibleProfile.CopyBattleTagToClipboard();
            }
			else if (AccessibleKey.BACK.IsPressed())
            {
				ReadFriendsMenu();
            }
			else
            {
                m_accessibleProfile?.HandleAccessibleInput();
            }
        }
		else if (m_curState == State.INTERACTING_WITH_FRIEND)
        {
			m_interactWithFriendMenu?.HandleAccessibleInput();
        }
		else if (m_curState == State.READING_FRIEND_INVITES)
        {
            if (AccessibleKey.CONFIRM.IsPressed())
            {
				var curRequest = m_accessibleRequests.GetItemBeingRead()?.GetFriendListRequestFrame();
				if (curRequest != null)
				{
					ReadFriendInvite(curRequest);
				}
				else
				{
					m_accessibleRequests.StartReading();
				}
            }
			else if (AccessibleKey.BACK.IsPressed())
            {
				ReadFriendsMenu();
            }
			else
            {
                m_accessibleRequests?.HandleAccessibleInput();
            }
        }
		else if (m_curState == State.READING_FRIEND_INVITE)
		{
			m_handleRequestMenu?.HandleAccessibleInput();
		}
		else if (m_curState == State.READING_RECENT_LIST)
		{
			if (AccessibleKey.CONFIRM.IsPressed())
			{
				var currentRecent = m_accessibleRecents.GetItemBeingRead();
				if (currentRecent != null)
				{
					InteractWithRecent(currentRecent);
				}
				else
				{
					m_accessibleRecents.StartReading();
				}
			}
			else if (AccessibleKey.BACK.IsPressed())
			{
				ReadFriendsMenu();
			}
			else
			{
				m_accessibleRecents?.HandleAccessibleInput();
			}
		}
		else if (m_curState == State.INTERACTING_WITH_RECENT)
		{
			m_interactWithRecentMenu?.HandleAccessibleInput();
			}
    }

	private void InteractWithFriend(FriendListFriendFrame curFriend)
    {
		InteractWithFriendOrNearbyPlayer(curFriend, RereadFriendsList);
    }

	private void InteractWithNearbyPlayer(FriendListFriendFrame curPlayer)
    {
		InteractWithFriendOrNearbyPlayer(curPlayer, RereadNearbyList);
    }

	private void InteractWithFriendOrNearbyPlayer(FriendListFriendFrame curFriend, Action goBackAction)
    {
		m_interactWithFriendMenu = new AccessibleMenu(this, "", goBackAction);

		if (BnetFriendMgr.Get().IsFriend(curFriend.GetFriend()))
		{
			// Nearby "friends" aren't necessarily friends and you can't challenge them
			SetupInteractWithFriendMenu(m_interactWithFriendMenu, curFriend);
		}
		else
		{
			SetupInteractWithNearbyPlayerMenu(m_interactWithFriendMenu, curFriend);
		}

        m_interactWithFriendMenu.StartReading();

		m_curState = State.INTERACTING_WITH_FRIEND;
    }

	private void SetupInteractWithNearbyPlayerMenu(AccessibleMenu friendMenu, FriendListFriendFrame player)
	{
		friendMenu.AddOption(GameStrings.Get("GLOBAL_ADDFRIEND_BUTTON"), () => AddNearbyPlayerAsFriend(player));
	}

	private void AddNearbyPlayerAsFriend(FriendListFriendFrame player)
	{
		var bnetPlayer = player.GetFriend();

		if (bnetPlayer.IsCheatPlayer)
		{
			string message = GameStrings.Get("GLOBAL_ADDFRIEND_SENT_CONFIRMATION");
			UIStatus.Get().AddInfo(message);
			return;
		}
		else
		{
			BnetFriendMgr.Get().SendInvite(bnetPlayer.GetBattleTag().GetString());
		}
	}

	private void SetupInteractWithFriendMenu(AccessibleMenu friendMenu, FriendListFriendFrame friend)
	{
		if (GameUtils.IsTraditionalTutorialComplete())
		{
			var challengeFriendButton = friend.Field<FriendListChallengeButton>("m_challengeButton");
			BnetPlayer player=friend.GetFriend();
			bool flag = FriendChallengeMgr.Get().CanChallenge(player);
			bool flag2 = !flag || PartyManager.Get().IsInBattlegroundsParty();
						NetCache.NetCacheFeatures netObject = NetCache.Get().GetNetObject<NetCache.NetCacheFeatures>();
			var dataModel = challengeFriendButton.GetChallengeButtonDataModel();
			switch (dataModel.state)
			{
				case AccessibleChallengeButton.ChallengeButtonState.CHALLENGE:
					friendMenu.AddOption(GameStrings.Format(dataModel.text,player.GetBestName()), () => ChallengeFriend(friend));
					break;
				case AccessibleChallengeButton.ChallengeButtonState.CANNOT_INTERACT:
					friendMenu.AddOption(LocalizationUtils.Format(LocalizationKey.UI_SOCIAL_FRIEND_NO_CHALLENGE,friend.Field<Hearthstone.DataModels.FriendDataModel>("m_friendDataModel").PlayerName), () => ClickFriendChallengeButton(friend));
					break;
				case AccessibleChallengeButton.ChallengeButtonState.SPECTATE:
				case AccessibleChallengeButton.ChallengeButtonState.INVITED_PLAYER_TO_SPECTATE: // Doesn't really matter since it's just text
					friendMenu.AddOption(GameStrings.Get("GLOBAL_SPECTATE"), () => ClickFriendChallengeButton(friend));
					break;
				case AccessibleChallengeButton.ChallengeButtonState.KICK_SPECTATOR:
					friendMenu.AddOption(challengeFriendButton.FormatBodytext(dataModel.text2), () => ClickFriendChallengeButton(friend)); // meh
					break;
				case AccessibleChallengeButton.ChallengeButtonState.REVEAL_CARDS_TO_OPPONENT_SPECTATOR:
					friendMenu.AddOption(challengeFriendButton.FormatBodytext(dataModel.text2), () => ClickFriendChallengeButton(friend)); // meh
					break;
				case AccessibleChallengeButton.ChallengeButtonState.INVITE_PLAYER_TO_SPECTATE:
					friendMenu.AddOption(challengeFriendButton.FormatBodytext(dataModel.text2), () => ClickFriendChallengeButton(friend));
					break;
				default:
					AccessibilityUtils.LogFatalError($"FriendListFrame.InteractWithFriend() reached unknown state: {dataModel.state}");
					friendMenu.AddOption(GameStrings.Get("GLOBAL_CHAT_CHALLENGE"), () => ClickFriendChallengeButton(friend));
					break;
			}
			if (flag)
			{
				bool response = CanBrawlPlayer(friend.GetFriend(), out string reason);
				if ((response) || (!response && reason != null))
				{
					friendMenu.AddOption(LocalizationUtils.Format(LocalizationKey.UI_SOCIAL_INVITE_TO_BRAWL), () => InviteToTavernBrawl(friend));
				}
			}

			if (netObject.Games.BattlegroundsFriendlyChallenge && !flag2 && player.GetHearthstoneGameAccount().GetBattlegroundsTutorialComplete() && GameUtils.IsBattleGroundsTutorialComplete())
				friendMenu.AddOption(LocalizationUtils.Format(LocalizationKey.UI_SOCIAL_INVITE_FRIEND_TO_BG), () => InviteToBgParty(friend));

			// A Mercenaries friendly match (new in the rewrite): what the challenge menu's Mercenaries button does
			if (MercenariesAccessibilityUtils.IsSupportEnabled() && FriendChallengeMgr.Get().IsMercenariesFriendlyChallengeAvailable(player))
			{
				friendMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_CHALLENGE_MERCENARIES", "Challenge to a Mercenaries match"), () =>
				{
					PartyManager.Get().StartMercenariesFriendlyChallengeEntry(player);
					friend.Field<FriendListChallengeButton>("m_challengeButton")?.CloseFriendsListMenu();
				});
			}
		}
		friendMenu.AddOption(LocalizationUtils.Get(LocalizationKey.UI_SOCIAL_CHAT_SEND_MESSAGE), () => friend.OpenChatWithFriend());

		var friendPlayer = friend.GetFriend();
		if (friendPlayer != null && SpectatorManager.Get().IsSpectatingPlayer(friendPlayer.GetHearthstoneGameAccountId()))
		{
			friendMenu.AddOption(Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_STOP_SPECTATING", "Stop spectating"), ConfirmStopSpectating);
		}

		// Options from add-ons (sending decks, the decks friends sent you...)
		MacAddOns.Each("AddFriendOptions", a => a.AddFriendOptions(m_target, friendMenu, friend));
	}

	// For add-ons: shows a menu in place of the friends list (back to the list with ShowFriendsListAgain)
	internal void ShowAddOnMenu(AccessibleMenu menu)
	{
		m_challengeFriendMenu = menu;
		m_challengeFriendMenu.StartReading();
		m_curState = State.CHALLENGING_FRIEND;
	}

	internal void ShowFriendsListAgain()
	{
		RereadFriendsList();
	}

	private void ReadFriendInvite(FriendListRequestFrame curRequest)
	{
		m_handleRequestMenu = new AccessibleMenu(this, "", RereadRequestsList);

		var acceptRequestButton = curRequest.m_AcceptButton;
		var declineRequestButton = curRequest.m_DeclineButton;

		m_handleRequestMenu.AddOption(GameStrings.Get("GLOBAL_FRIEND_CHALLENGE_ACCEPT"), acceptRequestButton.TriggerRelease);
		m_handleRequestMenu.AddOption(GameStrings.Get("GLOBAL_FRIEND_CHALLENGE_DECLINE"), declineRequestButton.TriggerRelease);

        m_handleRequestMenu.StartReading();

		m_curState = State.READING_FRIEND_INVITE;
	}

	private bool CanBrawlPlayer(BnetPlayer player, out string reason)
	{
		reason = null;
		if (!FriendChallengeMgr.Get().IsHearthstoneFriendlyChallengeAvailable(player) || !AccessibilityUtils.CanChallengeToTavernBrawl())
		{
			return false;
		}
		else if (!TavernBrawlManager.Get().HasUnlockedTavernBrawl(BrawlType.BRAWL_TYPE_TAVERN_BRAWL))
		{
			reason = "GLOBAL_FRIENDLIST_CHALLENGE_CHALLENGER_TAVERN_BRAWL_LOCKED";
			return false;
		}
		else if (!TavernBrawlManager.Get().IsTavernBrawlActive(BrawlType.BRAWL_TYPE_TAVERN_BRAWL))
		{
			reason = "GLOBAL_FRIENDLIST_CHALLENGE_TOOLTIP_NO_TAVERN_BRAWL";
			return false;
		}
		else if (!TavernBrawlManager.Get().CanChallengeToTavernBrawl(BrawlType.BRAWL_TYPE_TAVERN_BRAWL))
		{
			reason = "GLOBAL_FRIENDLIST_CHALLENGE_TOOLTIP_TAVERN_BRAWL_NOT_CHALLENGEABLE";
			return false;
		}
		else if (TavernBrawlManager.Get().GetMission(BrawlType.BRAWL_TYPE_TAVERN_BRAWL).canCreateDeck && !TavernBrawlManager.Get().HasValidDeck(BrawlType.BRAWL_TYPE_TAVERN_BRAWL))
		{
			reason = "GLOBAL_FRIENDLIST_CHALLENGE_CHALLENGER_NO_TAVERN_BRAWL_DECK";
			return false;
		}
		else
		{
			return true;
		}
	}

	private void InviteToTavernBrawl(FriendListFriendFrame friend)
	{
		BnetPlayer player = friend.GetFriend();
		if (!CanBrawlPlayer(player, out string reason))
		{
			if (reason != null)
			{
				AccessibilityMgr.Output(this, GameStrings.Format(reason, player.GetBestName()));
			}
			return;
		}
		else
		{
			TavernBrawlManager.Get().CurrentBrawlType = BrawlType.BRAWL_TYPE_TAVERN_BRAWL;
			FriendChallengeMgr.Get().SendTavernBrawlChallenge(player, BrawlType.BRAWL_TYPE_TAVERN_BRAWL, TavernBrawlManager.Get().CurrentMission().seasonId, TavernBrawlManager.Get().CurrentMission().SelectedBrawlLibraryItemId);
			friend.CloseFriendsListMenu();
			FollowBrawlInvite();
		}
	}

	// Rewrite fix (11 December 2026, player's log): a 2v2 brawl invite sent from anywhere but the brawl screen left you
	// behind when your friend accepted. The game takes the friend who accepts to the brawl screen (AcceptChallenge), but
	// the one who invited is only set up there by the brawl screen itself (TavernBrawlDisplay), so the friend waited
	// alone and cancelled. When they accept, you're taken to the brawl screen too; it picks the challenge up as it loads.
	private static bool s_followingBrawlInvite;

	private static void FollowBrawlInvite()
	{
		var mission = TavernBrawlManager.Get().CurrentMission();
		if (mission == null || !GameUtils.Is2v2Scenario(mission.missionId) || SceneMgr.Get().GetMode() == SceneMgr.Mode.TAVERN_BRAWL || s_followingBrawlInvite)
		{
			return;
		}
		s_followingBrawlInvite = FriendChallengeMgr.Get().AddChangedListener(OnBrawlInviteChanged);
	}

	private static void OnBrawlInviteChanged(FriendChallengeEvent challengeEvent, BnetPlayer player, FriendlyChallengeData challengeData, object userData)
	{
		switch (challengeEvent)
		{
			case FriendChallengeEvent.OPPONENT_ACCEPTED_CHALLENGE:
				StopFollowingBrawlInvite();
				var scenes = SceneMgr.Get();
				if (scenes.GetMode() != SceneMgr.Mode.TAVERN_BRAWL && !scenes.IsModeRequested(SceneMgr.Mode.TAVERN_BRAWL) && !scenes.IsInGame())
				{
					HearthstoneAccess.ModLog.Info("brawl invite accepted: going to the brawl screen");
					scenes.SetNextMode(SceneMgr.Mode.TAVERN_BRAWL);
				}
				break;
			case FriendChallengeEvent.OPPONENT_DECLINED_CHALLENGE:
			case FriendChallengeEvent.OPPONENT_RESCINDED_CHALLENGE:
			case FriendChallengeEvent.OPPONENT_CANCELED_CHALLENGE:
			case FriendChallengeEvent.I_RESCINDED_CHALLENGE:
			case FriendChallengeEvent.QUEUE_CANCELED:
			case FriendChallengeEvent.OPPONENT_REMOVED_FROM_FRIENDS:
				StopFollowingBrawlInvite();
				break;
		}
	}

	private static void StopFollowingBrawlInvite()
	{
		FriendChallengeMgr.Get().RemoveChangedListener(OnBrawlInviteChanged);
		s_followingBrawlInvite = false;
	}


	// Rewrite fix (29 November 2026): the steps the game's own Battlegrounds invite takes (FriendListFlyoutMenu:
	// OnBattlegroundsButtonReleased and OnInviteToPartyButtonReleased). Build 54 skipped them and always sent the invite
	// and switched scenes, even when you were already in a party, weren't its leader or the invite wasn't possible.
	private void InviteToBgParty(FriendListFriendFrame friend)
	{
		BnetPlayer player = friend.GetFriend();
		var challengeFriendButton = friend.Field<FriendListChallengeButton>("m_challengeButton");
		var party = PartyManager.Get();
		HearthstoneAccess.ModLog.Info($"[MacDiag] Battlegrounds invite: in party {party.IsInBattlegroundsParty()}, leader {party.IsPartyLeader()}, size {party.GetCurrentPartySize()}");
		if (party.IsInBattlegroundsParty())
		{
			if (!party.IsPartyLeader())
			{
				party.SendInviteSuggestion(Blizzard.GameService.SDK.Client.Integration.PartyType.BATTLEGROUNDS_PARTY, player.GetBestGameAccountId());
			}
			else if (party.GetCurrentPartySize() >= party.GetBattlegroundsMaxRankedPartySize() && !party.IsInPrivateBattlegroundsParty())
			{
				ShowBattlegroundsPrivatePartyDialog(player);
				return;
			}
			else
			{
				party.SendInvite(Blizzard.GameService.SDK.Client.Integration.PartyType.BATTLEGROUNDS_PARTY, player.GetBestGameAccountId());
			}
			challengeFriendButton?.CloseFriendsListMenu();
			return;
		}
		if (!FriendChallengeMgr.Get().IsBattlegroundsFriendlyChallengeAvailable(player, requireLocalGameData: false))
		{
			HearthstoneAccess.ModLog.Info("[MacDiag] Battlegrounds invite: not available for this friend");
			AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_CANT_INVITE_BATTLEGROUNDS", "You can't invite {0} to Battlegrounds right now", player.GetBestName()));
			return;
		}
		GameMgr.Get().SetPendingAutoConcede(pendingAutoConcede: true);
		if (CollectionManager.Get().IsInEditMode())
		{
			CollectionManager.Get().GetEditedDeck()?.SendChanges(CollectionDeck.ChangeSource.NavigateToSceneForPartyChallenge);
		}
		SceneMgr.Get().SetNextMode(SceneMgr.Mode.BACON);
		party.SendInvite(Blizzard.GameService.SDK.Client.Integration.PartyType.BATTLEGROUNDS_PARTY, player.GetBestGameAccountId());
		challengeFriendButton?.CloseFriendsListMenu();
	}

	private void ShowBattlegroundsPrivatePartyDialog(BnetPlayer player)
	{
		var info = new AlertPopup.PopupInfo
		{
			m_headerText = GameStrings.Get("GLUE_BACON_PRIVATE_PARTY_TITLE"),
			m_text = GameStrings.Format("GLUE_BACON_PRIVATE_PARTY_WARNING", PartyManager.Get().GetBattlegroundsMaxRankedPartySize()),
			m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL,
			m_confirmText = GameStrings.Get("GLUE_COLLECTION_DECK_COMPLETE_POPUP_CONFIRM"),
			m_cancelText = GameStrings.Get("GLUE_COLLECTION_DECK_COMPLETE_POPUP_CANCEL"),
			m_responseCallback = (response, userData) =>
			{
				if (response == AlertPopup.Response.CONFIRM)
				{
					PartyManager.Get().SetBattlegroundsPrivateParty(isPrivate: true);
					PartyManager.Get().SendInvite(Blizzard.GameService.SDK.Client.Integration.PartyType.BATTLEGROUNDS_PARTY, player.GetBestGameAccountId());
				}
				RereadFriendsList();
			},
		};
		DialogManager.Get().ShowPopup(info);
	}
    private void ChallengeFriend(FriendListFriendFrame curFriend)
    {
		var challengeFriendButton = curFriend.Field<FriendListChallengeButton>("m_challengeButton");
		var dataModel = challengeFriendButton.GetChallengeButtonDataModel();

		if (!dataModel.canClickButton)
        {
			AccessibilityUtils.LogDebug($"ChallengeFriend canClickButton=false");
			var text = challengeFriendButton.FormatBodytext(dataModel.text2);
			AccessibilityMgr.Output(this, text);
        }
		else
        {
			bool flag = PartyManager.Get().IsInBattlegroundsParty() && !SceneMgr.Get().IsInGame() && !GameMgr.Get().IsFindingGame();
			if(!flag) SetupChallengeFriendMenu(curFriend);
			else InviteToBgParty(curFriend);
        }
    }

	private void SetupChallengeFriendMenu(FriendListFriendFrame curFriend)
	{
		m_challengeFriendMenu = new AccessibleMenu(this, "", RereadFriendsList);

		AccessibilityUtils.LogDebug($"SetupChallengeFriendMenu");

		m_challengeFriendMenu.AddOption(LocalizationUtils.Get(LocalizationKey.GLOBAL_STANDARD), () => ClickVirtualChallengeButton(curFriend, FormatType.FT_STANDARD));

		if (CollectionManager.Get().ShouldAccountSeeStandardWild())
		{
			m_challengeFriendMenu.AddOption(LocalizationUtils.Get(LocalizationKey.GLOBAL_WILD), () => ClickVirtualChallengeButton(curFriend, FormatType.FT_WILD));
			m_challengeFriendMenu.AddOption(LocalizationUtils.Get(LocalizationKey.GLOBAL_TWIST), () => ClickVirtualChallengeButton(curFriend, FormatType.FT_TWIST));
		}

		m_challengeFriendMenu.StartReading();
		m_curState = State.CHALLENGING_FRIEND;
	}

	private void ClickVirtualChallengeButton(FriendListFriendFrame friend, FormatType format)
	{
		var challengeFriendButton = friend.Field<FriendListChallengeButton>("m_challengeButton");

		FriendListChallengeMenu.ClickVirtualChallengeButton(friend.GetFriend(), format);

		challengeFriendButton.CloseFriendsListMenu();
	}

	private void ClickFriendChallengeButton(FriendListFriendFrame curFriend)
	{
		var challengeFriendButton = curFriend.Field<FriendListChallengeButton>("m_challengeButton");
		var dataModel = challengeFriendButton.GetChallengeButtonDataModel();
		var challengeFriendButtonClickable = curFriend.Field<Hearthstone.UI.Clickable>("m_challengeButtonClickable");
		var friend = curFriend.GetFriend();

		if (!dataModel.canClickButton)
		{
			AccessibilityUtils.LogDebug($"ClickFriendChallengeButton canClickButton=false state={dataModel.state}");
			AccessibilityMgr.Output(this, challengeFriendButton.FormatBodytext(dataModel.text2));
			return;
		}

		// The button does different things depending on its state; act on that state directly rather than clicking
		// the hidden button, which (for example) didn't remove spectators
		AccessibilityUtils.LogDebug($"ClickFriendChallengeButton state={dataModel.state}");
		switch (dataModel.state)
		{
			case AccessibleChallengeButton.ChallengeButtonState.KICK_SPECTATOR:
				ConfirmKickSpectator(friend);
				break;
			case AccessibleChallengeButton.ChallengeButtonState.REVEAL_CARDS_TO_OPPONENT_SPECTATOR:
			case AccessibleChallengeButton.ChallengeButtonState.INVITE_PLAYER_TO_SPECTATE:
				SpectatorManager.Get().InviteToSpectateMe(friend);
				AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_INVITED_TO_WATCH", "Invited {0} to watch your games", friend.GetBestName()));
				break;
			case AccessibleChallengeButton.ChallengeButtonState.SPECTATE:
				FriendListChallengeMenu.ClickSpectateButton(challengeFriendButton);
				break;
			default:
				challengeFriendButtonClickable?.Field<PegUIElement>("m_pegUiElement")?.TriggerRelease();
				break;
		}
	}

	private void ConfirmKickSpectator(BnetPlayer player)
	{
		if (!SpectatorManager.Get().IsSpectatingMe(player.GetHearthstoneGameAccountId()))
		{
			AccessibilityMgr.Output(this, Text.Get("ACCESSIBILITY_REWRITE_FRIENDS_NOT_WATCHING", "{0} isn't watching you any more", player.GetBestName()));
			return;
		}
		var info = new AlertPopup.PopupInfo
		{
			m_headerText = GameStrings.Get("GLOBAL_SPECTATOR_KICK_PROMPT_HEADER"),
			m_text = GameStrings.Format("GLOBAL_SPECTATOR_KICK_PROMPT_TEXT", FriendUtils.GetUniqueName(player)),
			m_showAlertIcon = true,
			m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL,
			m_responseUserData = player,
			m_responseCallback = (response, userData) =>
			{
				HearthstoneAccess.ModLog.Info($"[MacDiag] remove spectator prompt answered: {response}");
				if (response == AlertPopup.Response.CONFIRM)
				{
					SpectatorManager.Get().KickSpectator((BnetPlayer)userData, regenerateSpectatorPassword: true);
				}
				RereadFriendsList();
			},
		};
		DialogManager.Get().ShowPopup(info);
	}

	private void ConfirmStopSpectating()
	{
		if (GameMgr.Get().IsFindingGame() || SceneMgr.Get().IsTransitioning() || GameMgr.Get().IsTransitionPopupShown())
		{
			return;
		}
		var info = new AlertPopup.PopupInfo
		{
			m_headerText = GameStrings.Get("GLOBAL_SPECTATOR_LEAVE_PROMPT_HEADER"),
			m_text = GameStrings.Get("GLOBAL_SPECTATOR_LEAVE_PROMPT_TEXT"),
			m_showAlertIcon = true,
			m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL,
			m_responseCallback = (response, userData) =>
			{
				if (response == AlertPopup.Response.CONFIRM)
				{
					SpectatorManager.Get().LeaveSpectatorMode();
					ChatMgr.Get().CloseFriendsList();
				}
				else
				{
					RereadFriendsList();
				}
			},
		};
		DialogManager.Get().ShowPopup(info);
	}

    public string GetAccessibleHelp()
    {
		if (m_curState == State.MAIN_MENU)
		{
			return m_mainMenu?.GetHelp();
		}
		else if (m_curState == State.READING_FRIENDS_LIST)
        {
			return AccessibleSpeech.MENU_HORIZONTAL_HELP(true);
		}
		else if (m_curState == State.READING_NEARBY_LIST)
        {
			return AccessibleSpeech.MENU_HORIZONTAL_HELP(true);
		}
		else if (m_curState == State.REMOVING_FRIENDS)
        {
			return AccessibleSpeech.MENU_HORIZONTAL_HELP(true);
        }
		else if (m_curState == State.READING_PROFILE)
        {
			return AccessibleSpeech.PRESS_BACK_TO_GO_BACK;
        }
		else if (m_curState == State.INTERACTING_WITH_FRIEND)
        {
			return m_interactWithFriendMenu?.GetHelp();
        }
		else if (m_curState == State.CHALLENGING_FRIEND)
		{
			return m_interactWithFriendMenu?.GetHelp();
		}
		else if (m_curState == State.READING_FRIEND_INVITES)
        {
			return AccessibleSpeech.MENU_HORIZONTAL_HELP(true);
        }
		else if (m_curState == State.READING_FRIEND_INVITE)
		{
			return m_handleRequestMenu?.GetHelp();
		}
		else if (m_curState == State.READING_RECENT_LIST)
		{
			return m_accessibleRecents?.GetHelp(true);
		}
		else if (m_curState == State.INTERACTING_WITH_RECENT)
		{
			return m_interactWithRecentMenu?.GetHelp();
		}

		return "";
    }

    
    }
}
