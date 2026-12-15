using Hearthstone.UI;
using System;
using System.Collections.Generic;
using PegasusShared;
using UnityEngine;

namespace Accessibility
{
    class AccessibleFormatTypePickerPopup : AccessibleUI
    {
        private readonly Widget m_formatTypePickerPopup;

		private AccessibleHorizontalMenu<AccessibleMultilineText> m_formatTypes;

		private static AccessibleFormatTypePickerPopup s_instance;

		public AccessibleFormatTypePickerPopup(Widget formatTypePickerPopup)
		{
			m_formatTypePickerPopup = formatTypePickerPopup;
		}

		internal static void Show(Widget formatTypePickerPopup)
		{
			if (s_instance != null)
			{
				// Should never happen but might as well protect against potential HS bugs
				Hide();
			}

			s_instance = new AccessibleFormatTypePickerPopup(formatTypePickerPopup);
			AccessibilityMgr.ShowUI(s_instance);
			s_instance.ReadPopup();
		}

		internal static void Hide()
		{
			AccessibilityMgr.HideUI(s_instance);
			s_instance = null;
		}

		private void ReadPopup()
		{
			var formatWrapper = AccessibleWidgetUtils.GetChildObject(m_formatTypePickerPopup, "Root/Controller Popup Bone/Controller/Popup/FormatWrapper");

			if (formatWrapper == null)
			{
				AccessibilityUtils.LogFatalError("AccessibleFormatTypePickerPopup: Could not find FormatWrapper");
				return;
			}

			var TwistFormatButton = AccessibleWidgetUtils.GetPegUIElement(formatWrapper, "TwistFormat");
			var standardFormatButton = AccessibleWidgetUtils.GetPegUIElement(formatWrapper, "StandardFormat");
			var wildFormatButton = AccessibleWidgetUtils.GetPegUIElement(formatWrapper, "WildFormat");
			var casualFormatButton = AccessibleWidgetUtils.GetPegUIElement(formatWrapper, "Casual");

			m_formatTypes = new AccessibleHorizontalMenu<AccessibleMultilineText>(this, LocalizationUtils.Get(LocalizationKey.GLOBAL_CHOOSE_FORMAT), null);

			AddFormatTypeIfActive(m_formatTypes, standardFormatButton, GameStrings.GetFormatName(FormatType.FT_STANDARD), "GLUE_TOURNAMENT_DESCRIPTION_STANDARD");
			AddFormatTypeIfActive(m_formatTypes, wildFormatButton, GameStrings.GetFormatName(FormatType.FT_WILD), "GLUE_TOURNAMENT_DESCRIPTION_WILD");
			AddFormatTypeIfActive(m_formatTypes, TwistFormatButton, GameStrings.GetFormatName(FormatType.FT_TWIST), "GLUE_TOURNAMENT_DESCRIPTION_TWIST");
			AddFormatTypeIfActive(m_formatTypes, casualFormatButton, GameStrings.Get("GLUE_TOURNAMENT_CASUAL"), "GLUE_TOURNAMENT_DESCRIPTION_CASUAL");

			if (m_formatTypes.GetNumItems() == 0)
			{
				AccessibilityUtils.LogFatalError("AccessibleFormatTypePickerPopup: Attempted to open a picker with no active formats");
				m_formatTypes = null; // Prevent access
				return;
			}

			m_formatTypes.StartReading();
		}

		private void AddFormatTypeIfActive(AccessibleHorizontalMenu<AccessibleMultilineText> formatTypes, PegUIElement formatButton, string formatName, string formatDescriptionKey)
		{
			if (formatButton == null || !formatButton.isActiveAndEnabled)
			{
				return;
			}

			var text = new AccessibleMultilineText(this, formatName, GameStrings.Get(formatDescriptionKey));
			formatTypes.AddOption(text, () => AccessibleWidgetUtils.ClickButton(formatButton), () => AccessibleInputMgr.MoveMouseTo(formatButton));
		}

		public string GetAccessibleHelp()
		{
			return m_formatTypes?.GetHelp();
		}

		public void HandleAccessibleInput()
		{
			m_formatTypes?.HandleAccessibleInput();
		}
	}
}
