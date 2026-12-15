using Assets;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using static Accessibility.AccessibleSpeechUtils;

namespace Accessibility
{
    class EntityComparer : IEqualityComparer<Entity>
    {
        public bool Equals(Entity e1, Entity e2)
        {
            if (e1 == null || e2 == null)
            {
                // None of this should happen but..
                if (e1 == e2)
                {
                    return true; // Keep the hashCode contract
                }

                return false;
            }

            return e1.GetEntityId() == e2.GetEntityId();
        }

        public int GetHashCode(Entity e)
        {
            if (e == null)
            {
                return 0;
            }

            return e.GetEntityId().GetHashCode();
        }
    }
}
