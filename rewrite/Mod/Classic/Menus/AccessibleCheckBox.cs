using System;

namespace Accessibility
{
    class AccessibleCheckBox : AccessibleElement
    {
        public bool state
        {
            get
            {
                if (m_checkBox != null)
                {
                    return m_checkBox.IsChecked();
                }
                else
                {
                    return m_getState != null && m_getState();
                }
            }
        }

        private readonly CheckBox m_checkBox;

        private Action m_onToggle;

        internal delegate bool GetState();

        private GetState m_getState;

        private string m_label;

        internal AccessibleCheckBox(AccessibleComponent parent, string label, CheckBox checkBox) : base(parent)
        {
            m_checkBox = checkBox;
            m_label = label;
        }

        internal AccessibleCheckBox(AccessibleComponent parent, string label, Action onToggle, GetState getState) : base(parent)
        {
            m_onToggle = onToggle;
            m_getState = getState;
            m_label = label;
        }

        public void Toggle()
        {
            if (m_checkBox != null)
            {
                m_checkBox.TriggerRelease();
            }
            else
            {
                m_onToggle?.Invoke();
            }
            ReadState();
        }

        private string GetStateString()
        {
            if (state)
            {
                return LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_CHECKBOX_CHECKED);
            }
            else
            {
                return LocalizationUtils.Get(LocalizationKey.OPTIONS_MENU_CHECKBOX_NOT_CHECKED);
            }
        }

        private void ReadState()
        {
            Output(GetStateString());
        }

        internal string GetText()
        {
            var baseText = LocalizationUtils.Format(LocalizationKey.OPTIONS_MENU_CHECKBOX_LABEL, m_label);
            return $"{baseText} {GetStateString()}";
        }
    }
}
