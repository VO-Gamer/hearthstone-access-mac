using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Accessibility
{
    public class QueuedText
    {
        private string m_text;

        private bool m_playing;

        private Stopwatch m_stopwatch;

        private float m_playTimeMs;

        private Action m_onStart, m_onEnd;

        private bool m_interrupt;
        private bool m_wait;

        private bool m_narration;

        public QueuedText(string text, Action onStart, Action onEnd, bool interrupt=false, bool wait=true, bool narration=false)
        {
            m_wait = wait; // Needs to be set first so we handle all text updates properly

            UpdateText(text);
            m_stopwatch = new Stopwatch();

            m_onStart = onStart;
            m_onEnd = onEnd;

            m_interrupt = interrupt;

            m_narration = narration;

            //AccLog.Print($"SPS New QueuedText({text}) / PlayTime={m_playTimeMs}");
        }

        internal void UpdateText(string text)
        {
            if (m_playing)
            {
                return;
            }

            m_text = text;
            m_playTimeMs = EstimatePlayTimeMs();
        }

        internal void UpdateSpeed()
        {
            if (m_playing)
            {
                return;
            }

            m_playTimeMs = EstimatePlayTimeMs();
        }

        private float EstimatePlayTimeMs()
        {
            // Was like this when testing initially vv
            // Normal english speaking person rate = somewhere between 140~160. 150 seems like a good baseline
            // Normal characters per word in english is ~4.5/wordl 5 seems like a good rate
            // So 150WPM * 5Chars = 12.5CPS -> seems like a good baseline
            // <100WPM is slow. JFK's speech was ~95WPM
            // 100WPM is 8CPS
            //int cps = 15; // This assumes 5/word + random spaces/punctuation = 1/word = 150WPM*6/60 = 15 CPS

            //float safetyNet = 500;
            //float safetyNet = 0;

            if (!m_wait)
            {
                // Used for menus, popups, etc
                return 0;
            }

            return (m_text.Length) / AccessibilityMgr.GetCPS() * 1000;
        }

        internal bool IsNarration()
        {
            return m_narration;
        }

        internal void Play()
        {
            if (!ScreenReader.Output(m_text, m_interrupt))
            {
                // e.g. optimized text which became empty
                OnStartPlaying();
                OnEndPlaying();
            }
            else
            {
                OnStartPlaying();
            }
        }

        private void OnStartPlaying()
        {
            m_playing = true;
            m_stopwatch.Start();

            if (m_onStart != null)
            {
                AccessibilityUtils.LogDebug($"SPS OnStartPlaying {m_text}");
                m_onStart();
            }
        }

        internal void Interrupt()
        {
            OnEndPlaying();
        }

        private void OnEndPlaying()
        {
            m_playing = false;
            m_stopwatch.Stop();

            if (m_onEnd != null)
            {
                AccessibilityUtils.LogDebug($"SPS OnEndPlaying {m_text}");
                m_onEnd();
            }
        }

        internal bool IsPlaying()
        {
            if (m_stopwatch.ElapsedMilliseconds >= m_playTimeMs)
            {
                OnEndPlaying();
            }

            return m_playing;
        }

        public string GetText()
        {
            return m_text;
        }
    }
}