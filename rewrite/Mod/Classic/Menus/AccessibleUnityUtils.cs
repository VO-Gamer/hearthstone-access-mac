using Hearthstone.UI;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Accessibility
{
    public class AccessibleUnityUtils
    {
        public static GameObject GetChildObject(GameObject go, string childObjectName)
        {
            if (go == null)
            {
                AccessibilityUtils.LogFatalError($"AccessibleUnityUtils.GetChildObject(null, {childObjectName})");
                return null;
            }
            // A path through the layout ("Root/Button_Framed/..."): logged once a session with what it found (roadmap Phase 4)
            var childObjectTransform = childObjectName != null && childObjectName.IndexOf('/') >= 0
                ? HearthstoneAccess.Fallbacks.ScenePath("widget path", go.transform, childObjectName)
                : go.transform.Find(childObjectName);

            if (childObjectTransform == null)
            {
                AccessibilityUtils.LogFatalError($"AccessibleUnityUtils.GetChildObject({go.name}, {childObjectName}) returned null transform");
                return null;
            }

            return childObjectTransform.gameObject;
        }

        #region Debugging

        public static void DebugGameObject(GameObject go)
        {
            if (!HearthstoneAccessConstants.DEV_MODE)
            {
                return;
            }
            AccessibilityUtils.LogDebug($"Debugging GameObject");
            AccessibilityUtils.LogDebug($"name: {GetObjectNameWithComponents(go)}");

            AccessibilityUtils.LogDebug($"childCount: {go.transform.childCount}");
            DebugChildren(go, 1);
        }

        private static string GetObjectNameWithComponents(GameObject go)
        {
            var sb = new StringBuilder();

            sb.Append(go.name);

            var components = go.GetComponents(typeof(Component));

            if (components.Length > 0)
            {
                sb.Append(" (");
                for (int i = 0; i < components.Length; i++)
                {
                    if (i > 0)
                    {
                        sb.Append(", ");
                    }
                    sb.Append(components[i].GetType());
                }
                sb.Append(")");
            }

            return sb.ToString();
        }

        private static void DebugChildren(GameObject go, int depth)
        {
            for (int i = 0; i < go.transform.childCount; i++)
            {
                var child = go.transform.GetChild(i).gameObject;
                var indent = new string('-', depth*3);
                AccessibilityUtils.LogDebug($"{indent} {GetObjectNameWithComponents(child)}");

                DebugChildren(child, depth + 1);
            }
        }

        internal static T GetComponent<T>(GameObject go)
        {
            var component = go.GetComponent<T>();

            if (component == null)
            {
                AccessibilityUtils.LogFatalError($"AccessibleUnityUtils.GetComponent<T>({go.name}) was null");
                return default;
            }

            return component;
        }

        internal static List<GameObject> GetChildren(GameObject go)
        {
            var ret = new List<GameObject>();

            for (int i = 0; i < go.transform.childCount; i++)
            {
                ret.Add(go.transform.GetChild(i).gameObject);
            }

            return ret;
        }

        #endregion
    }
}
