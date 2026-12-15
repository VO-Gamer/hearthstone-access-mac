using Hearthstone.UI;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Accessibility
{
    public class AccessiblePlayMakerUtils
    {
        #region Debugging

        public static void DebugFSM(string name, PlayMakerFSM fsm)
        {
            if (!HearthstoneAccessConstants.DEV_MODE)
            {
                return;
            }
            AccessibilityUtils.LogDebug($"Debugging FSM {name}");
            AccessibilityUtils.LogDebug($"States:");
            foreach (var state in fsm.FsmStates)
			{
                AccessibilityUtils.LogDebug($"--- {state.Name} - {state.Description}");
			}
        }

        #endregion
    }
}
