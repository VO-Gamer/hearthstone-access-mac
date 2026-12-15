using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    class AccessibleHistoryMgr
    {
        private List<string> m_entries = new List<string>();

        private int m_entryBeingReadIndex;

        private bool m_readingHistory;

        private static AccessibleHistoryMgr s_instance;

        internal static AccessibleHistoryMgr Get()
        {
            if (s_instance == null)
            {
                s_instance = new AccessibleHistoryMgr();
            }

            return s_instance;
        }

        internal void AddEntry(string entry)
        {
            if (entry == null || entry.Length == 0)
            {
                return;
            }
entry=entry.Replace("\n"," ");
            AccessibilityUtils.LogDebug($"HIST add entry: {entry}");
            AccessibilityUtils.LogDebug(Environment.StackTrace);
            m_entries.Add(entry);
        }

        internal void SaveToFile(string filePath) {
            if(m_entries.Count==0) return;
            string battleLogsPath=Path.Combine(MacSpeech.GetHearthstoneRoot(), "battle logs"); // macOS port: dataPath points inside Hearthstone.app
            var entries=new List<string>(m_entries);
            for(int i=0; i<entries.Count; i++) {
                entries[i]=AccessibilityUtils.CurateText(entries[i]);
            }
            try {
                if(!(Directory.Exists(battleLogsPath))) {
Directory.CreateDirectory(battleLogsPath);
                }
                File.WriteAllLines(Path.Combine(battleLogsPath, filePath), entries.ToArray(), new System.Text.UTF8Encoding(false)); // macOS port: the 2-argument overload is trimmed
            }
            catch (Exception e) {
AccessibilityMgr.Output(null, Text.Get("ACCESSIBILITY_REWRITE_HISTORY_SAVE_FAILED", "An error occurred when saving your battle log. {0} {1}", e.ToString(), e.Message));
            }
        }

            internal void Reset()
        {
            AccessibilityUtils.LogDebug("HIST Reset");
            m_entries.Clear();
            m_entryBeingReadIndex = -1;
            m_readingHistory = false;
        }

        internal bool HandleAccessibleInput()
        {
            if (AccessibleKey.SEE_HISTORY.IsPressed() && !m_readingHistory)
            {
                StartReadingHistory();
                return true;
            }
            else if (AccessibleKey.BACK.IsPressed() && m_readingHistory)
            {
                StopReadingHistory();
                return true;
            }
            else if (m_readingHistory && AccessibleKey.READ_NEXT_LINE.IsPressed())
            {
                ReadEntry(m_entryBeingReadIndex + 1);
            }
            else if (m_readingHistory && AccessibleKey.READ_PREV_LINE.IsPressed())
            {
                ReadEntry(m_entryBeingReadIndex - 1);
            }
            else if (m_readingHistory && AccessibleKey.READ_CUR_LINE.IsPressed())
            {
                ReadEntry(m_entryBeingReadIndex);
            }
            else if (m_readingHistory && AccessibleKey.READ_TO_END.IsPressed())
            {
                ReadToEnd();
            }

            return false;
        }

        private void ReadToEnd()
        {
            for (int i = m_entryBeingReadIndex; i < m_entries.Count; i++)
            {
                ReadEntry(i);
            }
        }

        private void StartReadingHistory()
        {
            if (m_entries.Count == 0)
            {
                AccessibilityMgr.Output(AccessibleGameplay.Get(),LocalizationUtils.Get(LocalizationKey.GAMEPLAY_HISTORY_LOG_EMPTY));
            }
            else
            {
                m_readingHistory = true;
                ReadEntry(m_entries.Count - 1);
            }
        }

        private void ReadEntry(int index)
        {
            if (index < 0 || index >= m_entries.Count)
            {
                return;
            }

            m_entryBeingReadIndex = index;

            var curEntry = m_entries[m_entryBeingReadIndex];
            AccessibilityMgr.Output(AccessibleGameplay.Get(), LocalizationUtils.Format(LocalizationKey.GAMEPLAY_HISTORY_LOG_ENTRY_FORMAT, m_entryBeingReadIndex + 1, m_entries.Count, curEntry));
        }

        internal bool IsReadingHistory()
        {
            return m_readingHistory;
        }

        internal void StopReadingHistory()
        {
            if (m_readingHistory)
            {
                AccessibilityMgr.Output(AccessibleGameplay.Get(),LocalizationUtils.Get(LocalizationKey.GAMEPLAY_HISTORY_LOG_CLOSE));
                m_entryBeingReadIndex = -1;
                m_readingHistory = false;
            }
        }
    }
}
