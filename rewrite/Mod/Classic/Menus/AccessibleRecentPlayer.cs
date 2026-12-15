using System;
using System.Collections.Generic;

namespace Accessibility
{
    class AccessibleRecentPlayer : AccessibleItem
    {
        private BnetPlayer m_player;

        internal AccessibleRecentPlayer(AccessibleComponent parent, BnetPlayer player) : base(parent)
        {
            m_player = player;
        }

        internal BnetPlayer GetPlayer()
        {
            return m_player;
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string>();
            ret.Add(m_player.GetBestName());
            ret.Add(BnetRecentPlayerMgr.Get().GetRecentReason(m_player));
            return ret;
        }
    }
}