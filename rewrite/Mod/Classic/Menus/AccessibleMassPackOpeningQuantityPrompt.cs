using System;
using UnityEngine;

namespace Accessibility
{
    class AccessibleMassPackOpeningQuantityPrompt
    {
        private static int s_maxQuantity;

        public delegate void OnValidInputSubmittedDelegate(int qty);

        private static OnValidInputSubmittedDelegate s_onValidInputSubmitted;

        private static Action s_onInputCanceled;

        public static void OnInputUpdated(string input)
        {
            AccessibilityMgr.Output(AccessiblePackOpening.Get(), input);
        }

        public static void onInputSubmitted(string input)
        {
            if (int.TryParse(input, out var quantity))
            {
                if (quantity > 1 && quantity <= s_maxQuantity)
                {
                    s_onValidInputSubmitted(quantity);
                    return;
                }
            }

            AccessibilityMgr.Output(AccessiblePackOpening.Get(), LocalizationUtils.Format(LocalizationKey.MASS_PACK_OPENING_QUANTITY_PROMPT_ERROR, 2, s_maxQuantity));
            if (s_onInputCanceled != null)
            {
                s_onInputCanceled();
            }
        }

        public static void OnInputCanceled(bool unused, GameObject unused2)
        {
            if (s_onInputCanceled != null)
            {
                s_onInputCanceled();
            }
        }

        public static void show(int maxQuantity, OnValidInputSubmittedDelegate onValidInputSubmitted, Action onInputCanceled)
        {
            s_maxQuantity = maxQuantity;
            s_onValidInputSubmitted = onValidInputSubmitted;
            s_onInputCanceled = onInputCanceled;

            var parms = new UniversalInputManager.TextInputParams {
                m_canceledCallback = OnInputCanceled,
                m_completedCallback = onInputSubmitted,
                m_maxCharacters = 2,
                m_number = true,
                m_owner = PackOpening.Get().gameObject,
                m_rect = new Rect(0, 0, Screen.width, Screen.height),
                m_updatedCallback = OnInputUpdated
            };

            UniversalInputManager.Get().UseTextInput(parms);
            AccessibilityMgr.AllowTextInput();
            AccessibilityMgr.Output(AccessiblePackOpening.Get(), LocalizationUtils.Format(LocalizationKey.MASS_PACK_OPENING_QUANTITY_PROMPT, 2, s_maxQuantity));
        }
    }
}
