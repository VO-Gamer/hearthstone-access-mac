using System;
using System.Collections.Generic;

namespace HearthstoneAccess.Core
{
    // Where speech requests go. The platform supplies the real one (VoiceOver on the Mac); tests use a recorder.
    public interface ISpeech
    {
        void Say(string text, bool interrupt);
    }

    public interface IClock
    {
        float Now { get; }
    }

    // Records everything said, for tests and for the "repeat last" key.
    public sealed class SpeechRecorder : ISpeech
    {
        public readonly List<string> Said = new List<string>();
        public readonly List<bool> Interrupts = new List<bool>();
        public ISpeech Inner;

        public void Say(string text, bool interrupt)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            Said.Add(text);
            Interrupts.Add(interrupt);
            Inner?.Say(text, interrupt);
        }

        public string Last => Said.Count > 0 ? Said[Said.Count - 1] : null;

        public void Clear()
        {
            Said.Clear();
            Interrupts.Clear();
        }
    }

    public sealed class ManualClock : IClock
    {
        public float Now { get; set; }
    }
}
