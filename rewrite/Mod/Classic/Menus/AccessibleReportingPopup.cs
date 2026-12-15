using System;
using System.Collections.Generic;
using System.Linq;
using Blizzard.GameService.SDK.Client.Integration;

namespace Accessibility
{
    class AccessibleReportingPopup : AccessibleUI
    {
        private enum State
        {
            COMPLAINT_MENU,
            SUBCOMPLAINT_MENU
        }

        private State m_curState;

        private BnetPlayer m_player;

        private AccessibleMenu m_complaintMenu;

        private ReportType.ComplaintType? m_selectedComplaint;

        private AccessibleMenu m_subcomplaintMenu;

        private List<AccessibleCheckBox> m_subcomplaintCheckboxes;

        private HashSet<ReportType.SubcomplaintType> m_selectedSubcomplaints;

        private Action m_onReportSubmitted;

        private Action m_onReportCanceled;

        private AccessibleReportingPopup(BnetPlayer player, Action onReportSubmitted = null, Action onReportCanceled = null)
        {
            m_player = player;
            m_selectedSubcomplaints = new HashSet<ReportType.SubcomplaintType>();
            m_onReportSubmitted = onReportSubmitted;
            m_onReportCanceled = onReportCanceled;
        }

        internal static void show(BnetPlayer player, Action onReportSubmitted, Action onReportCanceled)
        {
            var popup = new AccessibleReportingPopup(player, onReportSubmitted, onReportCanceled);
            popup.ReadPopup();
        }

        private void ReadPopup()
        {
            AccessibilityMgr.ShowUI(this);
            AccessibilityMgr.Output(this, GameStrings.Format("GLOBAL_FRIENDLIST_REPORT_SELECT_HEADER_NONFRIEND", m_player.GetBestName()));
            SetupComplaintMenu();
            ReadComplaintMenu();
        }

        private void HidePopup(bool reportSubmitted)
        {
            AccessibilityMgr.HideUI(this);
            if (reportSubmitted && m_onReportSubmitted != null)
            {
                m_onReportSubmitted();
            }
            else if (!reportSubmitted && m_onReportCanceled != null)
            {
                m_onReportCanceled();
            }
        }

        private void SetupComplaintMenu()
        {
            m_complaintMenu = new AccessibleMenu(this, GameStrings.Get("GLOBAL_FRIENDLIST_REPORT_SELECT_REASON"), () => HidePopup(false));
            foreach (var complaint in ClassicGame.StaticField<Dictionary<ReportType.ComplaintType, List<ReportType.SubcomplaintType>>>(typeof(ReportingPopup), "ReportReasons"))
            {
                m_complaintMenu.AddOption(GameStrings.Get(ClassicGame.StaticField<Dictionary<ReportType.ComplaintType, string>>(typeof(ReportingPopup), "ComplaintTypeLabels")[complaint.Key]), () => SelectComplaint(complaint.Key, complaint.Value));
            }
        }

        private void SelectComplaint(ReportType.ComplaintType complaint, List<ReportType.SubcomplaintType> subcomplaints)
        {
            m_selectedComplaint = complaint;
            m_selectedSubcomplaints.Clear();
            m_subcomplaintCheckboxes = new List<AccessibleCheckBox>();
            foreach (var subcomplaint in subcomplaints)
            {
                m_subcomplaintCheckboxes.Add(new AccessibleCheckBox(this, GameStrings.Get(ClassicGame.StaticField<Dictionary<ReportType.SubcomplaintType, string>>(typeof(ReportingPopup), "SubcomplaintTypeLabels")[subcomplaint]), () => ToggleSubcomplaintSelection(subcomplaint), () => m_selectedSubcomplaints.Contains(subcomplaint)));
            }

            m_subcomplaintMenu = new AccessibleMenu(this, GameStrings.Get("GLOBAL_FRIENDLIST_REPORT_SELECT_OPTIONS"), ReadComplaintMenu);
            foreach (var checkbox in m_subcomplaintCheckboxes)
            {
                m_subcomplaintMenu.AddOption(checkbox.GetText, checkbox.Toggle);
            }

            m_subcomplaintMenu.AddOption(GameStrings.Get("GLOBAL_BUTTON_SUBMIT"), SubmitReport);
            m_subcomplaintMenu.StartReading();
            m_curState = State.SUBCOMPLAINT_MENU;
        }

        private void ToggleSubcomplaintSelection(ReportType.SubcomplaintType subcomplaint)
        {
            if (!m_selectedSubcomplaints.Remove(subcomplaint))
            {
                m_selectedSubcomplaints.Add(subcomplaint);
            }
        }

        private void SubmitReport()
        {
            if (m_selectedSubcomplaints.Count == 0)
            {
                AccessibilityMgr.Output(this, LocalizationUtils.Get(LocalizationKey.UI_REPORTING_POPUP_NO_SUBCOMPLAINTS_SELECTED));
                return;
            }

            AccessibilityUtils.LogDebug($"Reporting player {m_player.GetBestName()}: complaint type = {Enum.GetName(typeof(ReportType.ComplaintType), m_selectedComplaint.Value)}, subcomplaints = {String.Join(", ", m_selectedSubcomplaints.Select((s) => Enum.GetName(typeof(ReportType.SubcomplaintType), s)))}");
            BattleNet.Get().SubmitReport(m_player.GetAccountId(), m_selectedComplaint.Value, new List<ReportType.SubcomplaintType>(m_selectedSubcomplaints));
            AccessibilityMgr.Output(this, GameStrings.Get("GLOBAL_FRIENDLIST_REPORT_SELECT_COMPLETE"));
            HidePopup(true);
        }

        private void ReadComplaintMenu()
        {
            m_complaintMenu.StartReading();
            m_curState = State.COMPLAINT_MENU;
        }

        public string GetAccessibleHelp()
        {
            switch (m_curState)
            {
                case State.COMPLAINT_MENU:
                return m_complaintMenu.GetHelp();
                case State.SUBCOMPLAINT_MENU:
                return m_subcomplaintMenu.GetHelp();
                default:
                return "";
            }
        }

        public void HandleAccessibleInput()
        {
            switch (m_curState)
            {
                case State.COMPLAINT_MENU:
                m_complaintMenu?.HandleAccessibleInput();
                break;
                case State.SUBCOMPLAINT_MENU:
                m_subcomplaintMenu?.HandleAccessibleInput();
                break;
            }
        }

        }
    }
