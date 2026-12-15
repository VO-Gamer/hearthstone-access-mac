using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Accessibility
{
    class AccessibleFriendListRequestFrame : AccessibleItem
    {
        private readonly FriendListRequestFrame m_frame;

        internal AccessibleFriendListRequestFrame(AccessibleComponent parent, FriendListRequestFrame frame) : base(parent)
        {
            m_frame = frame;
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string>();

            AccessibleCardUtils.AddLineIfExists(m_frame.m_PlayerNameText.Text, ret);
            AccessibleCardUtils.AddLineIfExists(m_frame.m_TimeText.Text, ret);

            return ret;
        }

        internal FriendListRequestFrame GetFriendListRequestFrame()
        {
            return m_frame;
        }
    }
}
