using System;
using HearthstoneAccess.Core;

namespace HearthstoneAccess.Platform
{
    // The mod's speech: every utterance logged, the last one kept for repeat, delivered by MacSpeech.
    internal sealed class Speech : ISpeech
    {
        internal static readonly Speech Instance = new Speech();

        private string m_last;
        private string m_lastFrameText;
        private int m_lastFrame = -1;

        internal string Last => m_last;

        public void Say(string text, bool interrupt)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            // Two subsystems saying the same thing in the same frame: say it once (ARCHITECTURE.md section 12)
            int frame = UnityEngine.Time.frameCount;
            if (frame == m_lastFrame && text == m_lastFrameText)
            {
                ModLog.Debug("duplicate dropped: " + text);
                return;
            }
            m_lastFrame = frame;
            m_lastFrameText = text;
            m_last = text;
            ModLog.Speech(text, interrupt);
            try
            {
                MacSpeech.Output(text, interrupt);
            }
            catch (Exception e)
            {
                ModLog.Error("speech failed: " + e.Message);
            }
        }

        internal void Repeat()
        {
            if (m_last != null)
            {
                Say(m_last, true);
            }
        }
    }

    internal sealed class UnityClock : IClock
    {
        internal static readonly UnityClock Instance = new UnityClock();
        public float Now => UnityEngine.Time.realtimeSinceStartup;
    }
}
