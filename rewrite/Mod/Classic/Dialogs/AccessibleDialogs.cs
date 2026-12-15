using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

// Build 54 made every game dialog (DialogBase) an AccessibleUI: DialogBase.Hide gave the focus back, and each dialog
// type read itself when shown. Here each game dialog gets its own popup object (one per dialog, so the focus stack can
// find it again), created by the dialog-* hooks (ClassicMenus.cs). Dialog types not ported yet stay with the
// rewrite's own dialog reader.
namespace Accessibility
{
    internal abstract class AccessibleDialog : AccessibleUI
    {
        private static readonly ConditionalWeakTable<DialogBase, AccessibleDialog> s_popups = new ConditionalWeakTable<DialogBase, AccessibleDialog>();

        private static readonly Dictionary<Type, Func<DialogBase, AccessibleDialog>> s_types = new Dictionary<Type, Func<DialogBase, AccessibleDialog>>
        {
            { typeof(AlertPopup), d => new AccessibleAlertPopup((AlertPopup)d) },
            { typeof(BasicPopup), d => new AccessibleBasicPopup((BasicPopup)d) },
            { typeof(SeasonEndDialog), d => new AccessibleSeasonEndDialog((SeasonEndDialog)d) },
            { typeof(FriendlyChallengeDialog), d => new AccessibleFriendlyChallengeDialog((FriendlyChallengeDialog)d) },
            { typeof(CompletedQuestsUpdatedPopup), d => new AccessibleCompletedQuestsUpdatedPopup((CompletedQuestsUpdatedPopup)d) },
            { typeof(RankedIntroPopup), d => new AccessibleRankedIntroPopup((RankedIntroPopup)d) },
            { typeof(RankedBonusStarsPopup), d => new AccessibleRankedBonusStarsPopup((RankedBonusStarsPopup)d) },
            { typeof(SetRotationRotatedBoostersPopup), d => new AccessibleSetRotationRotatedBoostersPopup((SetRotationRotatedBoostersPopup)d) },
            { typeof(OutstandingDraftTicketDialog), d => new AccessibleOutstandingDraftTicketDialog((OutstandingDraftTicketDialog)d) },
            { typeof(DeckArchetypesIntroPopup), d => new AccessibleDeckArchetypesIntroPopup((DeckArchetypesIntroPopup)d) },
            { typeof(BattlegroundsSuggestDialog), d => new AccessibleBattlegroundsSuggestDialog((BattlegroundsSuggestDialog)d) },
            { typeof(BattlegroundsInviteDialog), d => new AccessibleBattlegroundsInviteDialog((BattlegroundsInviteDialog)d) },
            { typeof(PrivacyFeaturesPopup), d => new AccessiblePrivacyFeaturesPopup((PrivacyFeaturesPopup)d) },
            { typeof(CardListPopup), d => new AccessibleCardListPopup((CardListPopup)d) },
            { typeof(ReconnectHelperDialog), d => new AccessibleReconnectHelperDialog((ReconnectHelperDialog)d) },
            { typeof(LuckyDrawEventDialog), d => new AccessibleLuckyDrawEventDialog((LuckyDrawEventDialog)d) },
            // Rewrite, 5 December 2026 (build 54 left these two unread; Mercenaries/AccessibleMercenariesDialogs.cs)
            { typeof(MercenariesSeasonRewardsDialog), d => new AccessibleMercenariesSeasonRewardsDialog((MercenariesSeasonRewardsDialog)d) },
            { typeof(MercenariesZoneUnlockDialog), d => new AccessibleMercenariesZoneUnlockDialog((MercenariesZoneUnlockDialog)d) },
        };

        internal static bool IsPorted(DialogBase dialog) => dialog != null && s_types.ContainsKey(dialog.GetType()) && !HasFailed(dialog);

        // Safety net (1 December 2026: after Hearthstone 37.2 the login "cards changed" popup's reader crashed, the popup
        // went unread and the game waited behind it). A dialog whose own reader throws is handed to the rewrite's
        // general dialog reader (Screens/DialogScreen: its text, its buttons, Backspace closes it) for as long as it's
        // open, so a popup can always be heard and closed.
        private static readonly ConditionalWeakTable<DialogBase, object> s_failed = new ConditionalWeakTable<DialogBase, object>();

        internal static bool HasFailed(DialogBase dialog) => dialog != null && s_failed.TryGetValue(dialog, out _);

        internal static void Fail(DialogBase dialog, Exception e)
        {
            if (dialog == null || HasFailed(dialog))
            {
                return;
            }
            s_failed.Add(dialog, null);
            HearthstoneAccess.ModLog.Error($"[MacDiag] the reader for {dialog.GetType().Name} failed; the general dialog reader takes it: {e}");
            if (s_popups.TryGetValue(dialog, out var popup))
            {
                s_live.Remove(popup);
                try
                {
                    AccessibilityMgr.HideUI(popup);
                }
                catch (Exception)
                {
                    // Gone already
                }
            }
        }

        // Runs one of a dialog reader's steps; a failure hands the dialog to the general reader
        internal static void Safely(DialogBase dialog, Action action)
        {
            if (HasFailed(dialog))
            {
                return;
            }
            try
            {
                action();
            }
            catch (Exception e)
            {
                Fail(dialog, e is System.Reflection.TargetInvocationException && e.InnerException != null ? e.InnerException : e);
            }
        }

        // The read method each simple type's Show ended with in build 54 (dialog-shown hooks)
        internal static void OnShown(DialogBase dialog)
        {
            Safely(dialog, () =>
            {
                var popup = For(dialog);
                popup?.GetType().GetMethod(ShownMethod(dialog.GetType()), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.Invoke(popup, null);
            });
        }

        private static string ShownMethod(Type type)
        {
            switch (type.Name)
            {
                case "FriendlyChallengeDialog": return "ReadPopup";
                case "CompletedQuestsUpdatedPopup": return "ReadPopup";
                case "RankedIntroPopup": return "ReadPopup";
                case "RankedBonusStarsPopup": return "ReadPopup";
                case "SetRotationRotatedBoostersPopup": return "ReadPopup";
                case "OutstandingDraftTicketDialog": return "ReadDialog";
                case "DeckArchetypesIntroPopup": return "ReadPopup";
                case "BattlegroundsSuggestDialog": return "ReadPopup";
                case "BattlegroundsInviteDialog": return "ReadPopup";
                case "PrivacyFeaturesPopup": return "ReadPopup";
                case "CardListPopup": return "ReadPopup";
                case "LuckyDrawEventDialog": return "ReadPopup";
                default: return "";
            }
        }

        internal static AccessibleDialog For(DialogBase dialog)
        {
            if (!IsPorted(dialog))
            {
                return null;
            }
            if (!s_popups.TryGetValue(dialog, out var popup))
            {
                try
                {
                    popup = s_types[dialog.GetType()](dialog);
                }
                catch (Exception e)
                {
                    Fail(dialog, e);
                    return null;
                }
                popup.m_target = dialog;
                s_popups.Add(dialog, popup);
            }
            if (!s_live.Contains(popup))
            {
                s_live.Add(popup);
            }
            return popup;
        }

        private DialogBase m_target;
        private int m_keyFailures;

        // A key for this dialog: a game mismatch (a missing game method, field or type) or three failures in a row hand
        // it to the general dialog reader; one stray error doesn't
        internal void HandleInputSafely()
        {
            try
            {
                HandleAccessibleInput();
                if (UnityEngine.Input.anyKeyDown)
                {
                    m_keyFailures = 0;
                }
            }
            catch (Exception e)
            {
                var inner = e is System.Reflection.TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                if (inner is MissingMemberException || inner is TypeLoadException || ++m_keyFailures >= 3)
                {
                    Fail(m_target, inner);
                    return;
                }
                throw;
            }
        }
        private static readonly List<AccessibleDialog> s_live = new List<AccessibleDialog>();

        // Safety net, every frame: a dialog that has gone (or hid itself without DialogBase.Hide, as some types'
        // own Hide did in build 54) gives the focus back, so the keys don't stay with a popup nobody can see
        internal static void PruneHidden()
        {
            for (int i = s_live.Count - 1; i >= 0; i--)
            {
                var popup = s_live[i];
                if (popup.m_target == null || !popup.m_target.IsShown())
                {
                    s_live.RemoveAt(i);
                    AccessibilityMgr.HideUI(popup);
                }
            }
        }

        // DialogBase.Hide
        internal static void OnHide(DialogBase dialog)
        {
            if (dialog != null && s_popups.TryGetValue(dialog, out var popup))
            {
                AccessibilityMgr.HideUI(popup);
            }
        }

        public abstract void HandleAccessibleInput();

        public abstract string GetAccessibleHelp();
    }

    // Build 54's AlertPopup block
    internal class AccessibleAlertPopup : AccessibleDialog
    {
        private readonly AlertPopup m_popup;

        internal AccessibleAlertPopup(AlertPopup popup)
        {
            m_popup = popup;
        }

        private UberText m_alertText => m_popup.Field<UberText>("m_alertText");
        private AlertPopup.PopupInfo m_popupInfo => m_popup.Field<AlertPopup.PopupInfo>("m_popupInfo");
        private UIBButton m_okayButton => m_popup.Field<UIBButton>("m_okayButton");
        private UIBButton m_confirmButton => m_popup.Field<UIBButton>("m_confirmButton");
        private UIBButton m_cancelButton => m_popup.Field<UIBButton>("m_cancelButton");
        private UberText m_headerText => m_popup.Field<object>("m_header")?.Field<UberText>("m_text");

        private AccessibleMenu m_accessibleMenu;

        private AlertPopup.ResponseDisplay m_lastPopupType; // Keep track of the latest popup type to eat any duplicate updates

        // AlertPopup.Show
        internal void ReadPopup()
        {
            m_lastPopupType = AlertPopup.ResponseDisplay.NONE;

            AccessibilityMgr.ShowUI(this);
            AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_ALERT_POPUP_TITLE), true);

            ReadPopupOptions();
        }

        // AlertPopup.UpdateButtons
        internal void ReadPopupOptions()
        {
            try
            {
                var info = m_popupInfo;
                if (info == null)
                {
                    return;
                }
                var accessibleMenu = new AccessibleMenu(this, m_alertText?.Text, null);

                switch (info.m_responseDisplay)
                {
                    case AlertPopup.ResponseDisplay.OK:
                        AddAccessibleOption(accessibleMenu, m_okayButton);
                        break;
                    case AlertPopup.ResponseDisplay.CONFIRM:
                        AddAccessibleOption(accessibleMenu, m_confirmButton);
                        break;
                    case AlertPopup.ResponseDisplay.CANCEL:
                        AddAccessibleOption(accessibleMenu, m_cancelButton);
                        break;
                    case AlertPopup.ResponseDisplay.CONFIRM_CANCEL:
                        AddAccessibleOption(accessibleMenu, m_confirmButton);
                        AddAccessibleOption(accessibleMenu, m_cancelButton);
                        break;
                    default:
                        // ResponseDisplay will come as part of an update
                        m_lastPopupType = AlertPopup.ResponseDisplay.NONE;
                        return;
                }

                if (m_lastPopupType != info.m_responseDisplay)
                {
                    m_accessibleMenu = accessibleMenu;
                    if (m_headerText?.Text != null)
                    {
                        AccessibilityMgr.Output(this, m_headerText.Text);
                    }

                    m_accessibleMenu.StartReading();
                }

                m_lastPopupType = info.m_responseDisplay;
            }
            catch (Exception e)
            {
                Fail(m_popup, e);
            }
        }

        private void AddAccessibleOption(AccessibleMenu menu, UIBButton button)
        {
            menu.AddOption(button.GetText(), () =>
            {
                HearthstoneAccess.ModLog.Info($"[MacDiag] alert popup: chose '{button.GetText()}' ({(button == m_confirmButton ? "confirm" : button == m_cancelButton ? "cancel" : "ok")} button)");
                button.TriggerRelease();
            });
        }

        public override void HandleAccessibleInput()
        {
            m_accessibleMenu?.HandleAccessibleInput();
        }

        public override string GetAccessibleHelp()
        {
            return m_accessibleMenu?.GetHelp();
        }
    }

    // Build 54's BasicPopup block. Build 54 gave every BasicPopup.PopupInfo an accessible text, which its callers
    // made from the header and body (AccessibleSpeechUtils.CombineSentences); the clean game has no such field, so
    // it's made here the same way.
    internal class AccessibleBasicPopup : AccessibleDialog
    {
        private readonly BasicPopup m_popup;

        internal AccessibleBasicPopup(BasicPopup popup)
        {
            m_popup = popup;
        }

        private AccessibleMenu m_accessibleMenu;

        private string AccessibleText
        {
            get
            {
                // The popups at login (news, events) keep their text in their own info; build 54 read it from
                // LoginPopupSequencePopup.SetUpPopup (rewrite fix, 29 November 2026: it said "Unknown popup")
                if (m_popup is LoginPopupSequencePopup loginPopup)
                {
                    var loginInfo = loginPopup.Field<LoginPopupSequencePopup.Info>("m_info");
                    if (loginInfo != null && (!string.IsNullOrEmpty(loginInfo.m_headerText) || !string.IsNullOrEmpty(loginInfo.m_bodyText)))
                    {
                        return AccessibleSpeechUtils.CombineSentences(loginInfo.m_headerText, loginInfo.m_bodyText);
                    }
                }
                var info = m_popup.Field<BasicPopup.PopupInfo>("m_popupInfo");
                if (info == null)
                {
                    return LocalizationUtils.Get(LocalizationKey.UI_UNKNOWN_POPUP);
                }
                return AccessibleSpeechUtils.CombineSentences(info.m_headerText, info.m_bodyText);
            }
        }

        // BasicPopup.Show
        internal void ReadBasicPopup()
        {
            m_accessibleMenu = new AccessibleMenu(this, LocalizedText.GLOBAL_OPTIONS, null, true);

            if (m_popup.m_customButton != null)
            {
                m_accessibleMenu.AddOption(m_popup.m_customButton.GetText(), () => m_popup.m_customButton.TriggerRelease());
            }

            if (m_popup.m_cancelButton != null)
            {
                m_accessibleMenu.AddOption(m_popup.m_cancelButton.GetText(), () => m_popup.m_cancelButton.TriggerRelease());
            }

            AccessibilityMgr.ShowUI(this);
            AccessibilityMgr.Output(this, LocalizedText.UI_POPUP, true);
            AccessibilityMgr.Output(this, AccessibleText);

            m_accessibleMenu.StartReading();
        }

        public override void HandleAccessibleInput()
        {
            m_accessibleMenu?.HandleAccessibleInput();
        }

        public override string GetAccessibleHelp()
        {
            return m_accessibleMenu?.GetHelp();
        }
    }
}
