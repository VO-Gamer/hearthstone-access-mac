using System;
using System.Collections.Generic;

namespace Accessibility
{
    public class GlobalAccessibleMenuUtils
    {
        public static bool ReadPrevIsPressed()
        {
            return AccessibleKey.READ_PREV_GLOBAL_MENU_OPTION.IsPressed() || AccessibleKey.READ_PREV_GLOBAL_VALID_MENU_OPTION.IsPressed();
        }

        public static bool ReadNextIsPressed()
        {
            return AccessibleKey.READ_NEXT_GLOBAL_MENU_OPTION.IsPressed() || AccessibleKey.READ_NEXT_GLOBAL_VALID_MENU_OPTION.IsPressed();
        }

        internal static bool ConfirmIsPressed()
        {
            return AccessibleKey.GLOBAL_CONFIRM.IsPressed();
        }

        internal static bool BackIsPressed()
        {
            return AccessibleKey.GLOBAL_BACK.IsPressed();
        }
    }
}
