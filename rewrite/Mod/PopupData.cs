using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Accessibility;
using Hearthstone.UI;
using HearthstoneAccess.Core;

namespace HearthstoneAccess
{
    // Roadmap Phase 3: popups from the game's data. Every dialog the game queues passes through
    // DialogManager.ProcessRequest with its type and its data (the dialog-request hook): the mod keeps them with the
    // dialog and logs what the data holds ("popup data: ..."), the raw material for each popup's data reader.
    // Data readers run beside the old ones for a release (Beside.cs): the old reader still speaks and has the keys, and
    // what the data reader would have said is logged next to it ("beside: ..."). A type switches once they match.
    // So far: the alert popup (every "Are you sure?" and error message).
    internal static class PopupData
    {
        internal sealed class Request
        {
            public string Type;     // DialogManager.DialogType
            public object Info;     // the request's data (AlertPopup.PopupInfo, a dialog's own Info...)
            public bool IsWidget;
            public IDataModel Model; // a widget popup's data model, when the request gives one
        }

        private static readonly ConditionalWeakTable<DialogBase, Request> s_requests = new ConditionalWeakTable<DialogBase, Request>();
        private static readonly ConditionalWeakTable<AlertPopup, AlertReader> s_alerts = new ConditionalWeakTable<AlertPopup, AlertReader>();

        internal static void Register()
        {
            Hooks.Prefix("dialog-request", (instance, args) =>
            {
                try
                {
                    Note(args[0] as DialogManager.DialogRequest, args[1] as DialogBase);
                }
                catch (Exception e)
                {
                    ModLog.Error("popup data: " + e.Message);
                }
                return false;
            });
        }

        internal static Request For(DialogBase dialog) => dialog != null && s_requests.TryGetValue(dialog, out var r) ? r : null;

        private static void Note(DialogManager.DialogRequest request, DialogBase dialog)
        {
            if (request == null || dialog == null)
            {
                return;
            }
            // (TryGetValue and Add only: the game's trimmed mscorlib has no GetValue, and Remove isn't needed)
            if (!s_requests.TryGetValue(dialog, out var r))
            {
                r = new Request();
                s_requests.Add(dialog, r);
            }
            r.Type = request.m_type.ToString();
            r.Info = request.m_info;
            r.IsWidget = request.m_isWidget;
            r.Model = request.m_dataModel;
            var parts = new List<string>();
            if (r.Info != null)
            {
                parts.Add(r.Info.GetType().Name + " " + Describe(r.Info));
            }
            if (r.Model != null)
            {
                parts.Add(DescribeModel(r.Model));
            }
            ModLog.Info($"popup data: {r.Type} ({dialog.GetType().Name}{(r.IsWidget ? ", widget" : "")}): {(parts.Count == 0 ? "no data" : string.Join("; ", parts.ToArray()))}");
        }

        // ---------- what the data holds (log only) ----------

        private static string Describe(object info)
        {
            var parts = new List<string>();
            foreach (var f in info.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                string v;
                try
                {
                    v = Value(f.GetValue(info));
                }
                catch (Exception)
                {
                    continue;
                }
                if (v != null && parts.Count < 16)
                {
                    parts.Add(f.Name + " " + v);
                }
            }
            return parts.Count == 0 ? "(nothing to say)" : string.Join(", ", parts.ToArray());
        }

        private static string DescribeModel(IDataModel model)
        {
            var parts = new List<string>();
            try
            {
                foreach (var p in model.Properties)
                {
                    if (parts.Count >= 16)
                    {
                        break;
                    }
                    if (model.GetPropertyValue(p.PropertyId, out var value))
                    {
                        var v = Value(value);
                        if (v != null)
                        {
                            parts.Add(p.PropertyDisplayName + " " + v);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                parts.Add("(couldn't read: " + e.Message + ")");
            }
            return model.DataModelDisplayName + " {" + string.Join(", ", parts.ToArray()) + "}";
        }

        // Things a popup could say: text, numbers, flags that are on, choices, how many items; not callbacks or objects
        private static string Value(object v)
        {
            switch (v)
            {
                case null:
                    return null;
                case string s:
                    s = s.Replace("\r", "").Replace("\n", " / ").Trim();
                    return s.Length == 0 ? null : "\"" + (s.Length > 160 ? s.Substring(0, 160) + "..." : s) + "\"";
                case bool b:
                    return b ? "yes" : null;
                case Enum e:
                    return e.ToString();
                case int i:
                    return i == 0 ? null : i.ToString(CultureInfo.InvariantCulture);
                case long l:
                    return l == 0 ? null : l.ToString(CultureInfo.InvariantCulture);
                case float f:
                    return f == 0 ? null : f.ToString("0.##", CultureInfo.InvariantCulture);
                case IDataModel m:
                    return m.DataModelDisplayName;
                case ICollection c:
                    return c.Count == 0 ? null : c.Count + " items";
                default:
                    return null;
            }
        }

        // ---------- the alert popup's data reader, beside build 54's ----------

        internal static void AlertShown(AlertPopup popup, Action oldReader)
        {
            HearthstoneAccess.Beside.Run("AlertPopup", "shown", oldReader,
                () => AlertReaderFor(popup).Shown(LocalizationUtils.Get(LocalizationKey.UI_ALERT_POPUP_TITLE), AlertDataOf(popup), Option),
                () => AccessibleDialog.HasFailed(popup));
        }

        internal static void AlertButtons(AlertPopup popup, Action oldReader)
        {
            HearthstoneAccess.Beside.Run("AlertPopup", "buttons", oldReader, () => AlertReaderFor(popup).ButtonsChanged(AlertDataOf(popup), Option),
                () => AccessibleDialog.HasFailed(popup));
        }

        private static AlertReader AlertReaderFor(AlertPopup popup)
        {
            if (!s_alerts.TryGetValue(popup, out var reader))
            {
                reader = new AlertReader();
                s_alerts.Add(popup, reader);
            }
            return reader;
        }

        internal static string Option(string label, int n, int count) => AccessibleSpeech.MENU_OPTION(label, n, count);

        // The words the game draws, from the info it draws them from (AlertPopup.UpdateTexts): the buttons' default
        // labels when the caller gave none, and the buttons the response display shows
        private static AlertReader.Data AlertDataOf(AlertPopup popup)
        {
            var info = popup.GetInfo();
            if (info == null)
            {
                return null;
            }
            var data = new AlertReader.Data { Header = info.m_headerText, Text = info.m_text, Display = info.m_responseDisplay.ToString() };
            var ok = info.m_okText ?? GameStrings.Get("GLOBAL_OKAY");
            var confirm = info.m_confirmText ?? GameStrings.Get("GLOBAL_CONFIRM");
            var cancel = info.m_cancelText ?? GameStrings.Get("GLOBAL_CANCEL");
            switch (info.m_responseDisplay)
            {
                case AlertPopup.ResponseDisplay.OK:
                    data.Buttons.Add(ok);
                    break;
                case AlertPopup.ResponseDisplay.CONFIRM:
                    data.Buttons.Add(confirm);
                    break;
                case AlertPopup.ResponseDisplay.CANCEL:
                    data.Buttons.Add(cancel);
                    break;
                case AlertPopup.ResponseDisplay.CONFIRM_CANCEL:
                    data.Buttons.Add(confirm);
                    data.Buttons.Add(cancel);
                    break;
            }
            return data;
        }
    }
}
