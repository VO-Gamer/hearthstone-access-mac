using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using Text = HearthstoneAccess.Core.Text;

namespace Accessibility
{
    class AccessibleSpeechMgr : MonoBehaviour
    {
        private static int MAX_GAME_SPEED_WPM = 10000;

        class QueuedHSASpeech
        {
            internal HSASpeech Speech;
            internal bool Interruptable;
            internal Action OnFinishListener;

            internal void OnFinish()
            {
                if (OnFinishListener != null)
                {
                    OnFinishListener();
                }
            }
        }

        private Queue<QueuedHSASpeech> m_queuedNarrations = new Queue<QueuedHSASpeech>();
        private QueuedHSASpeech m_curNarration;

        private Queue<QueuedText> m_queuedTexts = new Queue<QueuedText>();
        private QueuedText m_curText;
        private List<QueuedText> m_prevTexts = new List<QueuedText>();

        private List<int> m_WPMSpeeds = new List<int>() { 100, 125, 150, 175, 200, 225, 250, 275, 300, MAX_GAME_SPEED_WPM };
        // Rewrite change (the player's decision, 12 December 2026, after testers waited about 4 seconds after each line
        // while the computer played): new players start at full speed (10: the game never waits for speech). Build 54
        // started at 3 (150 words a minute). A speed already chosen with F11 and F12 (or carried over from the official
        // mod's options) is kept.
        private int m_curGameSpeed = 10; // Index based: 10 = MAX_GAME_SPEED_WPM
        private int m_curCPS = CalcCPS(MAX_GAME_SPEED_WPM);
        private bool m_gameSpeedOptionLoaded;

        private static int MAX_GAME_SPEED_CPS = CalcCPS(MAX_GAME_SPEED_WPM);

        private void Update()
        {
            if (Input.anyKeyDown && m_curText != null)
            {
                InterruptTexts();
            }

            if (m_curText == null && m_curNarration == null)
            {
                if (m_queuedTexts.Count > 0)
                {
                    var nextText = m_queuedTexts.Dequeue();
                    AccessibleSpeechOptimizer.OptimizeText(nextText, m_prevTexts);
                    StartCoroutine(OutputText(nextText));
                }
                else if (m_queuedNarrations.Count > 0)
                {
                    StartCoroutine(Play(m_queuedNarrations.Dequeue()));
                }
            }
        }

        internal void InterruptTexts()
        {
            m_curText?.Interrupt();

            while (m_queuedTexts.Count > 0)
            {
                var queuedText = m_queuedTexts.Dequeue();

                if (queuedText != null && queuedText.IsNarration())
                {
                    return;
                }
                queuedText?.Interrupt();
            }
        }

        internal void Narrate(bool interruptable, Action onFinish, params HSASpeech[] speeches)
        {
            if (IsSpeechAudioAvailable())
            {
                foreach (var speech in speeches)
                {
                    m_queuedNarrations.Enqueue(new QueuedHSASpeech()
                    {
                        Speech = speech,
                        Interruptable = interruptable,
                        OnFinishListener = onFinish,
                    });
                }
            }
            else
            {
                foreach (var speech in speeches)
                {
                    OutputNarrationAsText(speech.GetLocalizedText());
                }
            }
        }

        internal void InterruptNarrations()
        {
            var source = GetAudioSource();

            if (m_curNarration != null)
            {
                if (m_curNarration.Interruptable)
                {
                    source?.Stop();
                }
                else
                {
                    return;
                }
            }

            while (m_queuedNarrations.Count > 0 && m_queuedNarrations.Peek().Interruptable)
            {
                var s = m_queuedNarrations.Dequeue();
                s?.OnFinish();
            }
        }

        internal void InterruptTextSpeeches()
        {
            InterruptTexts();
        }

        private AudioSource GetAudioSource()
        {
            return GetComponent<AudioSource>();
        }

        internal IEnumerator Narrate(HSASpeech speech)
        {
            if (!IsSpeechAudioAvailable())
            {
                OutputNarrationAsText(speech.GetLocalizedText());
                yield break;
            }

            InterruptNarrations();

            var newSpeech = new QueuedHSASpeech
            {
                Interruptable = false,
                Speech = speech
            };

            m_queuedNarrations.Enqueue(newSpeech);

            while (m_curNarration != newSpeech)
            {
                yield return null;
            }

            while (m_curNarration == newSpeech)
            {
                yield return null;
            }
        }

        private IEnumerator Play(QueuedHSASpeech speech)
        {
            speech?.OnFinish();
            m_curNarration = null;
        yield return null;
        }

		internal void CalibrateScreenReaderSpeed(KeyCode key)
        {
            StartCoroutine(Calibrate(key));
        }

        private IEnumerator Calibrate(KeyCode key)
        {
            var text1 = Text.Get("ACCESSIBILITY_REWRITE_SPEECH_CALIBRATION_1", "Your turn.");
            var text2 = Text.Get("ACCESSIBILITY_REWRITE_SPEECH_CALIBRATION_2", "You draw Firelands.");
            var text3 = Text.Get("ACCESSIBILITY_REWRITE_SPEECH_CALIBRATION_3", "You draw Shadow Word: Death.");
            var text4 = Text.Get("ACCESSIBILITY_REWRITE_SPEECH_CALIBRATION_4", "Your River Crocolisk attacks your opponent's Gurubashi Berserker.");

            yield return RunCalibrationTest(text1, key);
            yield return RunCalibrationTest(text2, key);
            yield return RunCalibrationTest(text3, key);
            yield return RunCalibrationTest(text4, key);
        }

        private IEnumerator RunCalibrationTest(string text, KeyCode key)
        {
            ScreenReader.Output(Text.Get("ACCESSIBILITY_REWRITE_SPEECH_CALIBRATION_READY", "Ready?"));

            while (!InputCollection.GetKeyDown(key))
            {
                yield return null;
            }

            var stopwatch = new Stopwatch();
            stopwatch.Start();
            ScreenReader.Output(text);

            while (!InputCollection.GetKeyUp(key))
            {
                yield return null;
            }

            while (!InputCollection.GetKeyDown(key))
            {
                yield return null;
            }

            stopwatch.Stop();

            LogCalibrationTime(text, stopwatch.ElapsedMilliseconds);

            while (!InputCollection.GetKeyUp(key))
            {
                yield return null;
            }
        }

        private void LogCalibrationTime(string text, float elapsedMillis)
        {
            var cps = (1000 * text.Length) / elapsedMillis;
            var numWords = NumWords(text);
            var wpm = (1000*60 * numWords) / elapsedMillis;

            AccessibilityUtils.LogDebug($"CPS: {cps} / WPM: {wpm} ({numWords} words in {elapsedMillis}ms) text: {text}");
        }

        private int NumWords(string text)
        {
            var ret = 1;

            foreach (var c in text)
            {
                if (c == ' ')
                {
                    ret++;
                }
            }

            return ret;
        }

        #region TTS

        private IEnumerator OutputText(QueuedText text)
        {
            m_curText = text;

            text.Play();

            while (text.IsPlaying())
            {
                yield return null;
            }

            m_prevTexts.Add(m_curText);
            m_curText = null;
        }

        internal void OutputTextAndWait(string text, Action onStart=null, Action onEnd=null)
        {
            text = AccessibilityUtils.CurateText(text);

            if (text.Length == 0)
            {
                if (onStart != null) onStart();
                if (onEnd != null) onEnd();
                return;
            }

            m_queuedTexts.Enqueue(new QueuedText(text, onStart, onEnd));
        }

        internal void OutputNarrationAsText(string text)
        {
            text = AccessibilityUtils.CurateText(text);

            if (text.Length == 0)
            {
                return;
            }

            m_queuedTexts.Enqueue(new QueuedText(text, null, null, false, true, true));
        }

        internal void OutputText(string text)
        {
            text = AccessibilityUtils.CurateText(text);

            m_queuedTexts.Enqueue(new QueuedText(text, null, null, false, false));
        }

        internal void OutputTextImmediately(string text)
        {
            text = AccessibilityUtils.CurateText(text);

            InterruptTexts();
            m_queuedTexts.Enqueue(new QueuedText(text, null, null, true, false));
        }

        internal void IncreaseSpeechRate()
        {
            IncWPM(1);
        }

        internal void DecreaseSpeechRate()
        {
            IncWPM(-1);
        }

        private void IncWPM(int inc)
        {
            if (!CanAdjustGameSpeed())
			{
                AccessibilityMgr.OutputNotification(LocalizationUtils.Get(LocalizationKey.GLOBAL_GAME_SPEED_CANNOT_ADJUST_VS_PLAYERS));
                return;
			}

            LoadGameSpeedOptionIfNecessary();

            var curIndex = m_curGameSpeed - 1;
            var targetIndex = curIndex + inc;

            if (targetIndex < 0 || targetIndex >= m_WPMSpeeds.Count)
            {
                return;
            }
            else
            {
                m_curGameSpeed = targetIndex + 1;
                UpdateCPS();
                SaveGameSpeed();
                var gameSpeedAdjustText = AccessibilityUtils.CurateText(LocalizationUtils.Format(LocalizationKey.GLOBAL_GAME_SPEED, m_curGameSpeed));
                ScreenReader.Output(gameSpeedAdjustText);

                foreach(var text in m_queuedTexts)
                {
                    text.UpdateSpeed();
                }
            }
        }

        // Rewrite fix (testers, 12 December 2026: long delays in Mercenaries fights). Build 54's list of games against
        // people left out Mercenaries PvP and friendly Mercenaries games, so there the game waited after every spoken
        // line at the paced game speed (150 words a minute unless changed with F11 and F12) while a turn timer ran.
        // Like every other game against a person, they now go at full speed. (Only here: the rest of IsInPvPGame's
        // uses, such as the "vs player" line at the start, stay as build 54 has them.)
        private static bool IsMercenariesVsPlayer()
        {
            if (SceneMgr.Get()?.GetMode() != SceneMgr.Mode.GAMEPLAY)
            {
                return false;
            }
            var gameType = GameMgr.Get()?.GetGameType();
            return gameType == PegasusShared.GameType.GT_MERCENARIES_PVP || gameType == PegasusShared.GameType.GT_MERCENARIES_FRIENDLY;
        }

		private bool CanAdjustGameSpeed()
		{
            return !AccessibilityUtils.IsInPvPGame() && !AccessibleGameplayUtils.IsPlayingBattlegrounds() && !IsMercenariesVsPlayer();
		}

		private void SaveGameSpeed()
        {
            HsaOptions.Set("ACCESSIBILITY_GAME_SPEED", m_curGameSpeed);
        }

        private void UpdateCPS()
        {
            var wpm = m_WPMSpeeds[m_curGameSpeed - 1];
            m_curCPS = CalcCPS(wpm);
        }

        private static int CalcCPS(int wpm)
        {
            return wpm * 6 / 60;
        }

        internal int GetCPS()
        {
            if (!CanAdjustGameSpeed())
			{
                return MAX_GAME_SPEED_CPS;
			}

            LoadGameSpeedOptionIfNecessary();

            return m_curCPS;
        }

        private void LoadGameSpeedOptionIfNecessary()
        {
            if (!m_gameSpeedOptionLoaded)
            {
                m_gameSpeedOptionLoaded = true;

                int gameSpeed = HsaOptions.GetInt("ACCESSIBILITY_GAME_SPEED", m_curGameSpeed);

                int wpmIndex = gameSpeed - 1;
                if (wpmIndex < 0 || wpmIndex >= m_WPMSpeeds.Count)
                {
                    SaveGameSpeed();
                    return;
                }

                m_curGameSpeed = gameSpeed;
                UpdateCPS();
            }
        }

        #endregion

        private bool IsSpeechAudioAvailable()
        {
            return false; // Prerecorded speech is no longer being used as of 27.6. Removal should be considered.
        }
    }
}
