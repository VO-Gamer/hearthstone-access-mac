using System;
using System.Collections.Generic;
using UnityEngine;

namespace Accessibility
{
    class AccessibleEndGameScreen : AccessibleScreen
    {
        private static AccessibleEndGameScreen s_instance = new AccessibleEndGameScreen();

        private PegUIElement m_continue;

        private AccessibleMultilineText s_curText;

        // macOS port: screens shown on top of the end game screen (e.g. Mercenaries experience) that Enter should close first
        private Action m_overlayContinue;

        internal void ShowOverlay(List<string> lines, Action onContinue)
        {
            m_overlayContinue = onContinue;
            AccessibilityMgr.SetScreen(this);
            foreach (var line in lines)
            {
                AccessibilityMgr.Output(this, line);
            }
            AccessibilityMgr.Output(this, AccessibleSpeech.PRESS_ENTER_TO_CONTINUE);
            SetupLines(lines);
        }

        internal static AccessibleEndGameScreen Get()
        {
            return s_instance;
        }

        internal void OnShow()
        {
            s_curText = null;
            AccessibilityMgr.SetScreen(this);
        }

        internal void OnShown(PegUIElement hitbox)
        {
            m_continue = hitbox;

            AccessibilityMgr.SetScreen(this);
        }

        // Build 54's help: an add-on can add its own line
        public string GetHelp()
        {
            var extra = MacAddOns.First("EndGameHelp", a => a.EndGameHelp());
            return extra != null ? $"{AccessibleSpeech.PRESS_ENTER_TO_CONTINUE} {extra}" : AccessibleSpeech.PRESS_ENTER_TO_CONTINUE;
        }

        public void HandleInput()
        {
            if (AccessibleKey.CONFIRM.IsPressed())
            {
                if (m_overlayContinue != null)
                {
                    var action = m_overlayContinue;
                    m_overlayContinue = null;
                    ClearLines();
                    action();
                    return;
                }
                m_continue?.TriggerRelease();
            }
            else if (MacAddOns.Any("HandleEndGameKey", a => a.HandleEndGameKey()))
            {
            }
            else
			{
                s_curText?.HandleAccessibleInput();
			}
        }

		public void OnGainedFocus()
        {
        }

		internal void OnDebugEndGameScreen(PegUIElement debugClickCatcher)
		{
            OnShown(debugClickCatcher);
		}

		internal void OnDebugEndGameScreenHide()
		{
            m_continue = null;

            AccessibilityMgr.SetScreen(AccessibleHub.Get());
		}

        public void SetupLines(List<string> lines)
		{
            // Allow components to set up accessible lines so players can reread
            // TODO: Refactor all of this once we start integrating reprompts
            s_curText = new AccessibleMultilineText(this, lines, lines.Count - 1);
		}

		public void ClearLines()
		{
            s_curText = null;
		}
	}
}
