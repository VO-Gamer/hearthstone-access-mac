using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Blizzard.GameService.SDK.Client.Integration;

namespace Accessibility
{
    class AccessibleFriendListFriendFrame : AccessibleItem, IEquatable<AccessibleFriendListFriendFrame>
    {
        private readonly FriendListFriendFrame m_frame;
        private readonly BnetPlayer m_player;

        internal AccessibleFriendListFriendFrame(AccessibleComponent parent, FriendListFriendFrame frame) : base(parent)
        {
            m_frame = frame;
            m_player = frame.GetFriend();
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string>();

            var friendDataModel = m_frame.Field<Hearthstone.DataModels.FriendDataModel>("m_friendDataModel");

            if (friendDataModel.IsOnline)
            {
                ret.Add(friendDataModel.PlayerName);
                AccessibleCardUtils.AddLineIfExists(AccessibleRankedUtils.GetBestRank(m_frame.Field<MedalInfoTranslator>("m_rankedMedalInfo")), ret);
                if (RankMgr.Get().GetBattlegroundsMedalFromRankPresenceField(m_frame.GetFriend()?.GetHearthstoneGameAccount(), out var bgRating, out var gameType))
                {
                    AccessibleCardUtils.AddLineIfExists(LocalizedText.HUB_BATTLEGROUNDS_OPTION + " " + bgRating, ret);
                }
            }
            else
            {
                var name = AccessibleSpeechUtils.CombineWordsWithComma(GameStrings.Get("GLOBAL_OFFLINE"), friendDataModel.PlayerName);
                ret.Add(name);
            }

            // Rewrite fix (29 November 2026, player request; 14 December 2026, player: "this recently chatted thing is
            // there that doesn't need to be"): for a recent player the game shows why they're recent ("Recently
            // chatted", "Recently spectated") in place of what they're doing. Say what they're doing instead.
            var player = m_frame.GetFriend();
            string recentReason = null;
            try
            {
                recentReason = player != null ? BnetRecentPlayerMgr.Get()?.GetRecentReason(player) : null;
            }
            catch (Exception)
            {
            }
            if (string.IsNullOrEmpty(recentReason) || friendDataModel.PlayerStatus != recentReason)
            {
                AccessibleCardUtils.AddLineIfExists(friendDataModel.PlayerStatus, ret);
            }
            else if (friendDataModel.IsOnline)
            {
                string activity = null;
                try
                {
                    activity = PresenceMgr.Get()?.GetStatusText(player);
                }
                catch (Exception e)
                {
                    HearthstoneAccess.ModLog.Info("friend activity: " + e.Message);
                }
                if (!string.IsNullOrEmpty(activity) && activity != recentReason)
                {
                    ret.Add(activity);
                }
            }

            return ret;
        }

        internal FriendListFriendFrame GetFriendListFriendFrame()
        {
            return m_frame;
        }

        public bool Equals(AccessibleFriendListFriendFrame other)
        {
            return other != null && m_player == other.m_player;
        }

        public override int GetHashCode()
        {
            return m_player?.GetHashCode() ?? 0;
        }
    }
}
