using System;
using System.Collections.Generic;

namespace Accessibility
{
    class AccessibleCollectionCardBack : AccessibleCollectible
    {
        private readonly CollectionCardBack m_cardBack;

        internal AccessibleCollectionCardBack(AccessibleComponent parent, CollectionCardBack cardBack) : base(parent)
        {
            m_cardBack = cardBack;
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string>();

            ret.Add(GetName());

            if (m_cardBack.m_favoriteBanner?.activeInHierarchy ?? false)
			{
                ret.Add(GameStrings.Get("GLUE_COLLECTION_MANAGER_FAVORITE_CARD_BACK"));
			}

            var numCopies = 0;
            if (CardBackManager.Get()?.IsCardBackOwned(m_cardBack.GetCardBackId()) ?? false)
			{
                numCopies = 1;
			}
            AccessibleCardUtils.AddOwnedLine(ret, numCopies);

            return ret;
        }

        internal int GetCardBackId()
		{
            return m_cardBack.GetCardBackId();
		}

        internal override void Activate()
        {
            AccessibleInputMgr.ClickRightMouseButton();
        }

        internal override void UpdateMouse()
        {
            AccessibleInputMgr.MoveMouseTo(m_cardBack.GetComponent<Actor>());
        }

        internal override string GetName()
        {
            var id = m_cardBack.GetCardBackId();
            HearthstoneAccess.Beside.Value("collection", "card back name", m_cardBack.m_name.Text, () => HearthstoneAccess.MenuData.CardBackName(id)); // roadmap Phase 6, log only
            return m_cardBack.m_name.Text;
        }
    }
}
