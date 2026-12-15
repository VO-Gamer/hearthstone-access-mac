using System;
using System.Collections.Generic;
using Hearthstone.DataModels;

namespace Accessibility
{
    class AccessibleScrollbarControl : AccessibleElement
    {
        private readonly ScrollbarControl m_scrollbar;

        private Action m_onDone;

        private string m_label;

        internal AccessibleScrollbarControl(AccessibleComponent parent, string label, ScrollbarControl scrollbar, Action onDone) : base(parent)
        {
            m_scrollbar = scrollbar;
            m_onDone = onDone;
            m_label = label;
        }

        public void HandleInput()
        {
			if (AccessibleKey.GLOBAL_LEFT.IsPressed())
            {
				Inc(-1);
            }
			else if (AccessibleKey.GLOBAL_RIGHT.IsPressed())
            {
				Inc(1);
            }
			else if (AccessibleKey.GLOBAL_BACK.IsPressed() || AccessibleKey.GLOBAL_CONFIRM.IsPressed())
            {
                m_onDone();
            }
        }

        private void Inc(int sign)
        {
            float val = sign >= 0 ? 0.1f : -0.1f;

            float target = m_scrollbar.GetValue() + val;

            m_scrollbar.SetValue(target);
            MenuGameExtensions.Call(m_scrollbar, "FireUpdateEvent");
            MenuGameExtensions.Call(m_scrollbar, "FireFinishEvent");

            Output(AccessibleSpeech.OPTIONS_SCROLLBAR_STATE(m_scrollbar.GetValue()));
        }

        internal string GetText()
        {
            return $"{m_label} {AccessibleSpeech.OPTIONS_SCROLLBAR_STATE(m_scrollbar.GetValue())}";
        }

    }
}
