namespace Accessibility
{
abstract class AccessibleCollectible : AccessibleItem
{
        protected AccessibleCollectible(AccessibleComponent parent) : base(parent)
        {
        }

        internal abstract void Activate();
        internal abstract void UpdateMouse();
        internal abstract string GetName();
}
}