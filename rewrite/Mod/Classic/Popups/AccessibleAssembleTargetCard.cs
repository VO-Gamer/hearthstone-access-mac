using System.Text;

namespace Accessibility
{
    /// <summary>
    /// The only difference between this and <see cref="AccessibleTraditionalCard"/> is that we cannot rely on the card text updating in realtime, as the text is built via animation.
    /// </summary>
    class AccessibleAssembleTargetCard : AccessibleTraditionalCard
    {
        private string m_defaultTopText;

        private string m_defaultBottomText;

        private string m_replacementPartText;

        private AssembledPart? m_replacementPart;

        private string m_cachedCardText;

        internal AccessibleAssembleTargetCard(AccessibleComponent parent, Card card, string topText, string bottomText) : base(parent, card)
        {
            m_defaultTopText = topText;
            m_defaultBottomText = bottomText;
        }

        public void ApplyPart(string replacementText, AssembledPart part)
        {
            m_replacementPartText = replacementText;
            m_replacementPart = part;
            m_cachedCardText = null;
        }

        protected override string GetDescription()
        {
            if (m_cachedCardText != null)
            {
                return m_cachedCardText;
            }

            var sb = new StringBuilder();

            sb.Append(m_replacementPart == AssembledPart.TOP ? m_replacementPartText : m_defaultTopText);
            sb.Append(' ');
            sb.Append(m_replacementPart == AssembledPart.BOTTOM ? m_replacementPartText : m_defaultBottomText);
            return m_cachedCardText = sb.ToString();
        }

        public string GetText() => GetDescription();
    }

    enum AssembledPart
    {
        TOP,
        BOTTOM
    }
}