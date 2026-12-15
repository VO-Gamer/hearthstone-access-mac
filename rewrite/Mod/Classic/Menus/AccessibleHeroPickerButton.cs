using System.Collections.Generic;

namespace Accessibility
{
    class AccessibleHeroPickerButton : AccessibleItem
    {
        private readonly HeroPickerButton m_button;

        private bool m_inCreateDeckMode;

        internal AccessibleHeroPickerButton(AccessibleComponent parent, HeroPickerButton button, bool inCreateDeckMode=false) : base(parent)
        {
            m_button = button;
            m_inCreateDeckMode = inCreateDeckMode;
        }

        internal override List<string> GetLines()
        {
            if (m_inCreateDeckMode)
            {
                return GetLinesForCreateDeckMode();
            }
            else
            {
                return GetLinesForAdventureMode();
            }
        }

        private List<string> GetLinesForCreateDeckMode()
        {
            var ret = new List<string>();

            var heroClass = GameStrings.GetClassName(m_button.GetEntityDef().GetClass());

            if (heroClass != null && heroClass.Length > 0)
            {
                ret.Add(heroClass);
            }

            return ret;
        }

        private List<string> GetLinesForAdventureMode()
        {
            var ret = new List<string>();

            var heroName = m_button.GetEntityDef()?.GetName();

            if (heroName != null && heroName.Length > 0)
            {
                ret.Add(heroName);
            }

            if (m_button.m_crown.activeInHierarchy)
            {
                ret.Add(LocalizationUtils.Get(LocalizationKey.SCREEN_ADVENTURE_SCREEN_ADVENTURE_COMPLETE));
            }

            return ret;
        }

        internal HeroPickerButton GetHeroPickerButton()
        {
            return m_button;
        }
    }
}
