using System;
using System.Collections.Generic;

namespace Accessibility
{
    class AccessibleUnopenedPack : AccessibleItem
    {
        private readonly UnopenedPack m_pack;

        internal AccessibleUnopenedPack(AccessibleComponent parent, UnopenedPack pack) : base(parent)
        {
            m_pack = pack;
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string>();

            ret.Add(LocalizationUtils.Format(LocalizationKey.UI_REWARD_N_CARD_PACKS, m_pack.GetCount()));

            AccessibleCardUtils.AddLineIfExists(GetLockedRibbonText(), ret);
            AccessibleCardUtils.AddLineIfExists(GetPackName(), ret);

            return ret;
        }

        public string GetLockedRibbonText()
        {
            if (m_pack.CanOpenPack())
            {
                return null;
            }

            return GameStrings.Get(m_pack.m_LockedRibbonText?.Text);
        }

        private string GetPackName()
        {
            return AccessibleCardUtils.GetCardPackName(m_pack.GetBoosterId());
        }

        public bool IsLocked()
        {
            return !m_pack.CanOpenPack();
        }

        public UnopenedPack GetUnopenedPack()
        {
            return m_pack;
        }
    }
}
