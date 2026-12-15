using System.Collections.Generic;

namespace Accessibility
{
    class AccessibleAssembleChoiceCard : AccessibleItem
    {
        private string m_name;

        private string m_topText;

        private string m_bottomText;

        private UIBButton m_topButton;

        private UIBButton m_bottomButton;

        public AccessibleAssembleChoiceCard(AccessibleComponent parent, string name, string topText, string bottomText, UIBButton topButton, UIBButton bottomButton) : base(parent)
        {
            m_name = name;
            m_topText = topText;
            m_bottomText = bottomText;
            m_topButton = topButton;
            m_bottomButton = bottomButton;
        }

        internal override List<string> GetLines()
        {
            var ret = new List<string>();

            ret.Add(m_name);
            ret.Add(m_topText);
            ret.Add(m_bottomText);
            return ret;
        }

        internal void SelectTop()
        {
            m_topButton.TriggerRelease();
        }

        internal void SelectBottom()
        {
            m_bottomButton.TriggerRelease();
        }
    }
}
