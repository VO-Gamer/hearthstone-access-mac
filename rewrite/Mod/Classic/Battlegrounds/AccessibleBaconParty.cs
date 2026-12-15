using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Blizzard.GameService.SDK.Client.Integration;

// Build 54's accessibility block from BaconParty (the Battlegrounds party: members, their status, spectate, kick) and
// its party announcements and member item, moved beside the game object. BaconParty's member info class is private
// in the game (build 54 made it public), so members are read by reflection. ClassicBattlegrounds.cs drives it.
namespace Accessibility
{
    internal class AccessibleBaconParty : AccessibleUI
    {
        private static readonly AccessibleBaconParty s_instance = new AccessibleBaconParty();

        internal static AccessibleBaconParty Get() => s_instance;

        private BaconParty m_target;

        internal AccessibleBaconParty Attach(BaconParty target)
        {
            if (target != m_target)
            {
                ClassicGame.StartFresh(this);
                m_target = target;
                m_accessibleMembers = null;
                m_curState = AccessibleState.VIEWING_MEMBERS;
            }
            return this;
        }

        private IList m_memberInfo => m_target.Field<IList>("m_memberInfo");

        private static bool CanKick(BnetGameAccountId gameAccountId)
        {
            return PartyManager.Get().IsPartyLeader() && DemoMgr.Get().GetMode() != DemoMode.BLIZZCON_BATTLEGROUNDS_DUOS && BattleNet.GetMyGameAccountId() != gameAccountId;
        }

        // GameMgr's find-game event (build 54 registered BaconParty for it in Start)
        internal bool OnFindGame(FindGameEventData evt, object userData)
        {
            if (evt.m_state == FindGameState.CLIENT_STARTED)
            {
                AccessibilityMgr.HideUI(this);
            }
            return false;
        }

        // Build 54's code from here

	private enum AccessibleState
	{
		VIEWING_MEMBERS,
		MEMBER_MENU
	}

	private AccessibleState m_curState = AccessibleState.VIEWING_MEMBERS;

	private AccessibleListOfItems<AccessibleBattlegroundsPartyMember> m_accessibleMembers;

	private AccessibleMenu m_memberMenu;

	internal void ReadParty()
	{
		if (m_target == null)
		{
			return;
		}
		m_curState = AccessibleState.VIEWING_MEMBERS;
		AccessibilityMgr.ShowUI(this);
		if (m_accessibleMembers == null)
		{
			m_accessibleMembers = new AccessibleListOfItems<AccessibleBattlegroundsPartyMember>(this, new List<AccessibleBattlegroundsPartyMember>());
			m_accessibleMembers.SetGoBackAction(OnGoBack);
		}
		UpdateAccessibleMembers();
		m_accessibleMembers.StartReading();
	}

	internal void UpdateAccessibleMembers()
	{
		if (m_accessibleMembers == null || m_target == null)
		{
			return;
		}
		var list = new List<AccessibleBattlegroundsPartyMember>();
		foreach (var member in m_memberInfo)
		{
			if (member != null && member.Field<BaconParty.Status>("status") != BaconParty.Status.Inactive)
			{
				list.Add(new AccessibleBattlegroundsPartyMember(this, member));
			}
		}
		m_accessibleMembers.UpdateItems(list, preserveFocus: true);
	}

	private void OnGoBack()
	{
		if (m_curState == AccessibleState.MEMBER_MENU)
		{
			m_curState = AccessibleState.VIEWING_MEMBERS;
			m_accessibleMembers.StartReading();
		}
		else
		{
			AccessibilityMgr.HideUI(this);
		}
	}

	// Rewrite fix: the game's own Spectate button switches on its click blocker first (its coroutine switches it off
	// again), so a second press can't start a second spectate. Build 54 called the coroutine directly, so a second
	// Enter could start another one, whose failure put up the "couldn't spectate" error over the first.
	private void Spectate(BnetGameAccountId accountId)
	{
		var blocker = m_target.m_ClickBlocker;
		if (blocker != null && blocker.activeSelf)
		{
			AccessibilityMgr.Output(this, LocalizedText.GLOBAL_PLEASE_WAIT);
			return;
		}
		ClassicGame.PressOnce(this, () =>
		{
			if (MenuGameExtensions.Call(m_target, "SpectatePlayerWithAnimations", accountId) is IEnumerator spectate)
			{
				if (blocker != null)
				{
					blocker.SetActive(true);
				}
				m_target.StartCoroutine(spectate);
			}
		});
	}

	private void SetupMenuForMember(object member)
	{
		if (member == null)
		{
			return;
		}
		var accountId = member.Field<BnetGameAccountId>("playerGameAccountId");
		m_memberMenu = new AccessibleMenu(this, null, OnGoBack);
		if (member.Field<BaconParty.Status>("status") == BaconParty.Status.Spectate)
		{
			m_memberMenu.AddOption(GameStrings.Get("GLOBAL_SPECTATE"), () => Spectate(accountId));
		}
		if (CanKick(accountId))
		{
			m_memberMenu.AddOption(GameStrings.Get("GLOBAL_FRIENDLIST_BATTLEGROUNDS_PARTY_KICK"), () => PartyManager.Get().KickPlayerFromParty(accountId));
		}
		if (m_memberMenu.GetNumItems() > 0)
		{
			m_curState = AccessibleState.MEMBER_MENU;
			m_memberMenu.StartReading();
		}
	}

	public void HandleAccessibleInput()
	{
		if (m_curState == AccessibleState.VIEWING_MEMBERS)
		{
			if (AccessibleKey.CONFIRM.IsPressed())
			{
				SetupMenuForMember(m_accessibleMembers.GetItemBeingRead()?.GetMemberInfo());
			}
			else
			{
				m_accessibleMembers.HandleAccessibleInput();
			}
		}
		else if (m_curState == AccessibleState.MEMBER_MENU)
		{
			m_memberMenu.HandleAccessibleInput();
		}
	}

	public string GetAccessibleHelp()
	{
		if (m_curState == AccessibleState.VIEWING_MEMBERS)
		{
			return m_accessibleMembers.GetHelp(true);
		}
		else if (m_curState == AccessibleState.MEMBER_MENU)
		{
			return m_memberMenu.GetHelp();
		}
		return "";
	}
    }

    // Build 54's AccessibleBattlegroundsPartyAnnouncements (called from BaconParty.OnPartyChanged)
    internal static class AccessibleBattlegroundsPartyAnnouncements
    {
        public static void AnnounceEvent(PartyManager.PartyInviteEvent inviteEvent, BnetGameAccountId playerGameAccountId)
        {
            string name = PartyManager.Get().GetPartyMemberName(playerGameAccountId);
            LocalizationKey localizationStr = null;
            switch (inviteEvent)
            {
                case PartyManager.PartyInviteEvent.FRIEND_ACCEPTED_INVITE:
                    localizationStr = LocalizationKey.BATTLEGROUNDS_PARTY_PLAYER_JOINED;
                    break;
                case PartyManager.PartyInviteEvent.FRIEND_DECLINED_INVITE:
                    localizationStr = LocalizationKey.BATTLEGROUNDS_PARTY_PLAYER_DECLINED_INVITE;
                    break;
                case PartyManager.PartyInviteEvent.INVITE_EXPIRED:
                case PartyManager.PartyInviteEvent.FRIEND_LEFT:
                    localizationStr = LocalizationKey.BATTLEGROUNDS_PARTY_PLAYER_LEFT;
                    break;
            }
            if (localizationStr != null)
            {
                AccessibilityMgr.Output(null, LocalizationUtils.Format(localizationStr, name));
            }
        }
    }

    // Build 54's AccessibleBattlegroundsPartyMember (the member info object is the game's private class)
    internal class AccessibleBattlegroundsPartyMember : AccessibleItem, IEquatable<AccessibleBattlegroundsPartyMember>
    {
        private readonly object m_memberInfo;

        internal AccessibleBattlegroundsPartyMember(AccessibleComponent parent, object info) : base(parent)
        {
            m_memberInfo = info;
        }

        private BnetGameAccountId AccountId => m_memberInfo.Field<BnetGameAccountId>("playerGameAccountId");

        public bool Equals(AccessibleBattlegroundsPartyMember other)
        {
            return other != null && this.AccountId == other.AccountId;
        }

        public override int GetHashCode()
        {
            return AccountId?.GetHashCode() ?? 0;
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string>();
            ret.Add(PartyManager.Get().GetPartyMemberName(AccountId));
            var status = m_memberInfo.Field<BaconParty.Status>("status");
            switch (status)
            {
                case BaconParty.Status.Waiting:
                    ret.Add(LocalizationUtils.Get(LocalizationKey.SCREEN_BATTLEGROUNDS_PARTY_MEMBER_WAITING));
                    break;
                case BaconParty.Status.Ready:
                    ret.Add(LocalizationUtils.Get(LocalizationKey.SCREEN_BATTLEGROUNDS_PARTY_MEMBER_READY));
                    break;
                case BaconParty.Status.NotReady:
                    ret.Add(LocalizationUtils.Get(LocalizationKey.SCREEN_BATTLEGROUNDS_PARTY_MEMBER_NOT_READY));
                    break;
                case BaconParty.Status.Leader:
                    ret.Add(LocalizationUtils.Get(LocalizationKey.SCREEN_BATTLEGROUNDS_PARTY_MEMBER_LEADER));
                    break;
                case BaconParty.Status.Spectate:
                    ret.Add(LocalizationUtils.Get(LocalizationKey.SCREEN_BATTLEGROUNDS_PARTY_MEMBER_SPECTATE));
                    break;
                default:
                    AccessibilityUtils.LogDebug($"AccessibleBattlegroundsPartyMember: unhandled status {status}");
                    break;
            }
            return ret;
        }

        internal object GetMemberInfo()
        {
            return m_memberInfo;
        }
    }
}
