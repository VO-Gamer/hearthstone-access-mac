using System.Collections.Generic;

namespace Accessibility
{
    class AccessibleChapterButton : AccessibleItem
    {
        private string Name;
        private string Description;
        internal AccessibleChapterButton(AccessibleComponent parent, string Name, string description) : base(parent)
        {
            this.Name=Name;
            this.Description=description;
        }

        internal override List<string> GetLines()
        {
            var ret=new List<string>();
            ret.Add(Name);
            ret.Add(Description);
            return ret;
        }

    }
}
