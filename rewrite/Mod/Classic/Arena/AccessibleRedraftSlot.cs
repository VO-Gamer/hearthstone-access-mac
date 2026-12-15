using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Accessibility
{
    internal class AccessibleRedraftSlot: AccessibleItem
{
        private int m_slotIndex = -1;
        private readonly AccessibleArenaDraftCard m_card = null;

        public AccessibleRedraftSlot(AccessibleComponent parent, int index, EntityDef entityDef=null) : base(parent)
        {
            m_slotIndex = index;
            if (entityDef != null)
            {
                m_card = new AccessibleArenaDraftCard(parent, entityDef);
            }
        }

        internal override List<string> GetLines()
        {
            if (m_card == null)
            {
                return new List<string>{LocalizationUtils.Format(LocalizationKey.ARENA_REDRAFT_EMPTY_SLOT, m_slotIndex+1)};
            }
            return m_card.GetLines();
        }

        public int GetSlotIndex()
        {
            return m_slotIndex;
        }
}
}