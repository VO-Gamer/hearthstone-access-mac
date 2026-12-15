using System;
using System.Collections.Generic;

namespace HearthstoneAccess.Core
{
    // The Verify phase (ARCHITECTURE.md section 3). After a commit, the action is "requested" until a re-read of game
    // state confirms or refutes it. Only then is the outcome spoken. If nothing can be confirmed in time, the player
    // hears that it's still unconfirmed rather than a guess.
    public sealed class PendingActions
    {
        public enum State { Pending, Confirmed, Failed }

        public struct Result
        {
            public State State;
            public string Message; // spoken; null = say nothing (another subsystem announces it)

            public static Result Pending => new Result { State = State.Pending };
            public static Result Confirmed(string message) => new Result { State = State.Confirmed, Message = message };
            public static Result Failed(string message) => new Result { State = State.Failed, Message = message };
        }

        private sealed class Item
        {
            public string Name;
            public Func<Result> Check;
            public float Deadline;
            public string TimeoutText;
            public bool LoggedCheckError;
        }

        private readonly List<Item> m_items = new List<Item>();
        private readonly ISpeech m_speech;
        private readonly IClock m_clock;

        // Called with (name, outcome, message) for the log
        public Action<string, State, string> Logged;

        public PendingActions(ISpeech speech, IClock clock)
        {
            m_speech = speech;
            m_clock = clock;
        }

        public int Count => m_items.Count;

        public bool IsPending(string name) => m_items.Exists(i => i.Name == name);

        // Registers a request. check is polled each frame; timeoutText is spoken if neither outcome arrives.
        public void Add(string name, Func<Result> check, float timeoutSeconds, string timeoutText)
        {
            m_items.RemoveAll(i => i.Name == name);
            m_items.Add(new Item { Name = name, Check = check, Deadline = m_clock.Now + timeoutSeconds, TimeoutText = timeoutText });
        }

        public void Cancel(string name) => m_items.RemoveAll(i => i.Name == name);

        public void Clear() => m_items.Clear();

        public void Tick()
        {
            for (int i = m_items.Count - 1; i >= 0; i--)
            {
                if (i >= m_items.Count)
                {
                    continue;
                }
                var item = m_items[i];
                Result result;
                try
                {
                    result = item.Check();
                }
                catch (Exception e)
                {
                    // A failed check tells us nothing about whether the game accepted the request.
                    if (!item.LoggedCheckError)
                    {
                        item.LoggedCheckError = true;
                        Logged?.Invoke(item.Name, State.Pending, "check threw " + e.Message);
                    }
                    result = Result.Pending;
                }
                if (result.State == State.Pending)
                {
                    if (m_clock.Now >= item.Deadline)
                    {
                        m_items.RemoveAt(i);
                        Logged?.Invoke(item.Name, State.Pending, "timed out");
                        if (!string.IsNullOrEmpty(item.TimeoutText))
                        {
                            m_speech.Say(item.TimeoutText, false);
                        }
                    }
                    continue;
                }
                m_items.RemoveAt(i);
                Logged?.Invoke(item.Name, result.State, result.Message);
                if (!string.IsNullOrEmpty(result.Message))
                {
                    m_speech.Say(result.Message, false);
                }
            }
        }
    }
}
