using System.Collections.Generic;

namespace Accessibility
{
    class AccessiblePracticeAIButton : AccessibleItem
    {
        private readonly PracticeAIButton m_button;

        internal AccessiblePracticeAIButton(AccessibleComponent parent, PracticeAIButton button) : base(parent)
        {
            m_button = button;
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string>();

            // Name
            ret.Add(m_button.m_name.Text);

            // Undefeated label
            if (m_button.m_questBang.activeInHierarchy)
            {
                ret.Add(LocalizationUtils.Get(LocalizationKey.SCREEN_CHOOSE_OPPONENT_MENU_UNDEFEATED_OPPONENT_LABEL));
            }

            return ret;
        }
    }
}
