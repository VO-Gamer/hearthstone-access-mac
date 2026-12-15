namespace Accessibility
{
    public class AccessibleElement
    {
        protected AccessibleComponent m_parent;

        public AccessibleElement(AccessibleComponent parent)
        {
            m_parent = parent;
        }

        protected void Output(string text)
        {
            AccessibilityMgr.Output(m_parent, text);
        }
    }
}