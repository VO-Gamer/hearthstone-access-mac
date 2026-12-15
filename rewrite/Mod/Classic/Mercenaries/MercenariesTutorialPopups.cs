using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Accessibility
{
    // Mercenaries tutorial popups (macOS port addition): read them and let Enter press their button
    static class MercenariesTutorialPopups
    {
        private static readonly HashSet<TutorialNotification> s_shown = new HashSet<TutorialNotification>();

        internal static void OnPopupShown(TutorialNotification notification)
        {
            if (notification == null || !AccessibilityMgr.IsAccessibilityEnabled() || !MercenariesAccessibilityUtils.IsSupportEnabled())
            {
                return;
            }
            try
            {
                notification.StartCoroutine(ShowWhenTextReady(notification));
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        internal static void OnPrefabPopupShown(GameObject popup)
        {
            if (popup == null || !AccessibilityMgr.IsAccessibilityEnabled() || !MercenariesAccessibilityUtils.IsSupportEnabled())
            {
                return;
            }
            try
            {
                var notification = popup.GetComponentInChildren<TutorialNotification>(true);
                if (notification == null)
                {
                    AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries tutorial popup {popup.name} has no TutorialNotification");
                    var reader = popup.AddComponent<MercenariesPopupTextReader>();
                    return;
                }
                if (notification.m_ButtonStart != null)
                {
                    notification.m_ButtonStart.AddEventListener(UIEventType.RELEASE, delegate
                    {
                        OnPopupClosed(notification);
                    });
                }
                OnPopupShown(notification);
            }
            catch (Exception e)
            {
                AccessibilityUtils.LogFatalError(e);
            }
        }

        internal static void OnPopupClosed(TutorialNotification notification)
        {
            if (notification == null)
            {
                return;
            }
            if (s_shown.Remove(notification))
            {
                AccessibleTutorialDialog.For(notification).Hide();
            }
        }

        // Prefab texts can still be the game's text keys (GLUE_LETTUCE_TUTORIAL_TREASURE_TITLE...), which the game
        // looks up when it draws them: look them up here too
        private static readonly System.Text.RegularExpressions.Regex s_key = new System.Text.RegularExpressions.Regex("^[A-Z][A-Z0-9]*(_[A-Z0-9]+)+$");

        internal static string Localize(string text)
        {
            if (text == null)
            {
                return null;
            }
            var trimmed = text.Trim();
            return s_key.IsMatch(trimmed) ? GameStrings.Get(trimmed) : text;
        }

        internal static List<string> GetTexts(GameObject root)
        {
            var lines = new List<string>();
            foreach (var text in root.GetComponentsInChildren<UberText>(false))
            {
                var t = Localize(text.Text);
                if (string.IsNullOrWhiteSpace(t) || lines.Contains(t))
                {
                    continue;
                }
                lines.Add(t);
            }
            return lines;
        }

        private static IEnumerator ShowWhenTextReady(TutorialNotification notification)
        {
            // Texts in prefabs are filled in a frame or two after the popup appears
            yield return new WaitForSecondsRealtime(0.3f);
            if (notification == null || s_shown.Contains(notification))
            {
                yield break;
            }

            var lines = new List<string>();
            if (notification.headlineUberText != null && !string.IsNullOrWhiteSpace(notification.headlineUberText.Text))
            {
                lines.Add(Localize(notification.headlineUberText.Text));
            }
            if (notification.speechUberText != null && !string.IsNullOrWhiteSpace(notification.speechUberText.Text))
            {
                lines.Add(Localize(notification.speechUberText.Text));
            }
            foreach (var line in GetTexts(notification.gameObject))
            {
                if (!lines.Contains(line))
                {
                    lines.Add(line);
                }
            }
            string help = AccessibleTutorialDialog.For(notification).GetAccessibleHelp();
            lines.Add(help);

            AccessibilityUtils.LogDebug($"[MacDiag] Mercenaries tutorial popup: {string.Join(" | ", lines)}");
            s_shown.Add(notification);
            notification.OnDestroyCallback = (Action<Notification>)Delegate.Combine(notification.OnDestroyCallback, new Action<Notification>(n => OnPopupClosed(notification)));
            AccessibleTutorialDialog.For(notification).ShowWithLines(lines);
        }
    }

    // Reads popups that have no button: just speak their text once
    class MercenariesPopupTextReader : MonoBehaviour
    {
        private IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(0.3f);
            var lines = MercenariesTutorialPopups.GetTexts(gameObject);
            var root = gameObject;
            // Roadmap Phase 6, log only: the texts swept from the popup beside the titles and texts bound to its widgets
            HearthstoneAccess.Beside.CompareSets("Mercenaries popup", root.name, lines, () => HearthstoneAccess.MenuData.WidgetWords(root));
            foreach (var line in lines)
            {
                AccessibilityMgr.OutputNotification(line);
            }
        }
    }
}
