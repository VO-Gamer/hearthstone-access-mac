using Hearthstone.UI;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Accessibility
{
    public class AccessibleWidgetUtils
    {
        public static PegUIElement GetPegUIElement(GameObject go, string childObjectName)
        {
            if (go == null)
			{
                return null;
			}

            var childObject = AccessibleUnityUtils.GetChildObject(go, childObjectName);
            if (childObject == null)
            {
                return null;
            }

            var ret = childObject.GetComponent<PegUIElement>();
            if (ret == null)
            {
                AccessibilityUtils.LogFatalError($"GetPegUIElement({go.name}, {childObjectName}): object exists but doesn't have an attachedPegUIElement");
            }

            return ret;
        }

        public static PegUIElement GetPegUIElement(Widget widget, string childObjectName)
        {
            return GetPegUIElement(GetGameObject(widget), childObjectName);
        }

		public static GameObject GetChildObject(Widget widget, string childObjectName)
		{
            return AccessibleUnityUtils.GetChildObject(GetGameObject(widget), childObjectName);
		}

		public static WidgetInstance GetWidgetInstance(GameObject go, string childObjectName)
        {
            return AccessibleUnityUtils.GetChildObject(go, childObjectName).GetComponent<WidgetInstance>();
        }

        public static void ClickButton(PegUIElement button)
        {
            if (button == null)
            {
                AccessibilityUtils.LogFatalError("AccessibleWidgetUtils.ClickButton(null)");
                return;
            }

            button.TriggerPress();
            button.TriggerRelease();
        }

        public static void TriggerButtonClicked(Widget widget)
        {
            widget.TriggerEvent("BUTTON_CLICKED");
        }

        internal static UberText GetUberText(GameObject go, string childObjectName)
        {
            return AccessibleUnityUtils.GetChildObject(go, childObjectName).GetComponent<UberText>();
        }

        internal static UberText GetUberText(PegUIElement element, string childObjectName)
        {
            return GetUberText(element.gameObject, childObjectName);
        }

        internal static void DebugWidgetEventListener(string eventName)
        {
            AccessibilityUtils.LogDebug($"DebugWidgetEventListener({eventName})");
            AccessibilityUtils.LogDebug(Environment.StackTrace);
        }

        public static void DebugWidget(string friendlyName, Widget widget)
        {
            if (!HearthstoneAccessConstants.DEV_MODE)
            {
                return;
            }

            var widgetType = widget.GetType();

            AccessibilityUtils.LogDebug($"Debugging widget: {friendlyName}");
            AccessibilityUtils.LogDebug($"Widget type: {widgetType}");

            if (widgetType == typeof(WidgetInstance))
            {
                DebugWidgetInstance(widget as WidgetInstance);
            }
            else if (widgetType == typeof(WidgetTemplate))
            {
                DebugWidgetTemplate(widget as WidgetTemplate);
            }
        }

        private static void DebugWidgetInstance(WidgetInstance widget)
        {
            AccessibilityUtils.LogDebug($"m_prefabInstance: {widget.Field<Hearthstone.UI.PrefabInstance>("m_prefabInstance")}");
            AccessibilityUtils.LogDebug($"Widget: {widget.Widget}");
            AccessibilityUtils.LogDebug($"m_prefabInstance.Instance: {widget.Field<Hearthstone.UI.PrefabInstance>("m_prefabInstance").Instance}");
            AccessibilityUtils.LogDebug($"m_prefabInstance.Owner: {widget.Field<Hearthstone.UI.PrefabInstance>("m_prefabInstance").Owner}");
            AccessibilityUtils.LogDebug($"m_prefabInstance.Prefab: {widget.Field<Hearthstone.UI.PrefabInstance>("m_prefabInstance").Prefab}");

            DebugWidgetTemplate(widget.Widget);

            AccessibilityUtils.DebugGameObject(GetGameObject(widget));
        }

        private static void DebugWidgetTemplate(WidgetTemplate widgetTemplate)
        {
            AccessibilityUtils.LogDebug("Debugging WidgetTemplate");
            AccessibilityUtils.LogDebug($"name: {widgetTemplate.name}");

            DebugDataContext(widgetTemplate.DataContext);

            AccessibilityUtils.DebugGameObject(GetGameObject(widgetTemplate));
        }

        private static GameObject GetGameObject(Widget widget)
		{
            var widgetType = widget.GetType();

            if (widgetType == typeof(WidgetInstance))
            {
                return (widget as WidgetInstance).Field<Hearthstone.UI.PrefabInstance>("m_prefabInstance").Instance;
            }
            else if (widgetType == typeof(WidgetTemplate))
            {
				return widget.gameObject;
            }

            AccessibilityUtils.LogFatalError($"AccessibleWidgetUtils.GetGameObject - Unknown widget type: {widgetType}");
            return widget.gameObject;
		}

        private static void DebugDataContext(DataContext dataContext)
        {
            AccessibilityUtils.LogDebug($"Debugging DataContext");

            var dataModels = dataContext.GetDataModels();

            foreach(var dataModel in dataModels)
            {
                DebugDataModel(dataModel);
            }
        }

        private static void DebugDataModel(IDataModel dataModel)
        {
            AccessibilityUtils.LogDebug("Debugging Data Model");
            AccessibilityUtils.LogDebug($"DisplayName: {dataModel.DataModelDisplayName}");
            AccessibilityUtils.LogDebug($"DataModelId: {dataModel.DataModelId}");
            AccessibilityUtils.LogDebug($"Properties.Length: {dataModel.Properties.Length}");
        }
    }
}
