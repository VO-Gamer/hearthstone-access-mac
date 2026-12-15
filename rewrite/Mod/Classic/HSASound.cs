using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Accessibility
{
    class HSASound
    {
        // Battlegrounds hover
        public static HSASound BATTLEGROUNDS_HOVER_PAIR_CANDIDATE = CreateSound("BATTLEGROUNDS_HOVER_PAIR_CANDIDATE.wav");
        public static HSASound BATTLEGROUNDS_HOVER_TRIPLE_CANDIDATE = CreateSound("BATTLEGROUNDS_HOVER_TRIPLE_CANDIDATE.wav");
        public static HSASound BATTLEGROUNDS_HOVER_TEAMMATES_PAIR_CANDIDATE = CreateSound("BATTLEGROUNDS_HOVER_TEAMMATES_PAIR_CANDIDATE.wav");
        public static HSASound BATTLEGROUNDS_HOVER_TEAMMATES_TRIPLE_CANDIDATE = CreateSound("BATTLEGROUNDS_HOVER_TEAMMATES_TRIPLE_CANDIDATE.wav");

        // Battlegrounds Duos pings
        public static HSASound BATTLEGROUNDS_DUOS_PING_CHECK = CreateSound("BATTLEGROUNDS_DUOS_PING_CHECK.wav");
        public static HSASound BATTLEGROUNDS_DUOS_PING_CROSS = CreateSound("BATTLEGROUNDS_DUOS_PING_CROSS.wav");
        public static HSASound BATTLEGROUNDS_DUOS_PING_WARP = CreateSound("BATTLEGROUNDS_DUOS_PING_WARP.wav");
        public static HSASound BATTLEGROUNDS_DUOS_PING_QUESTION = CreateSound("BATTLEGROUNDS_DUOS_PING_QUESTION.wav");

        private static HashSet<HSASound> s_allSounds;

        public AudioClip AudioClip {get; private set;}

        public string FileName {get; private set;}

        public bool IsLoaded
        {
            get
            {
                return AudioClip != null;
            }
        }

        private HSASound(string fileName)
        {
            FileName = fileName;
        }

        private static HSASound CreateSound(string fileName)
        {
            var ret = new HSASound(fileName);
            if (s_allSounds == null)
            {
                s_allSounds = new HashSet<HSASound>();
            }
            s_allSounds.Add(ret);
            return ret;
        }

        public void Load()
        {
            if (AudioClip != null)
            {
                AccessibilityUtils.LogDebug($"HSASound Reloading {FileName}");
            }

            var hsDirectory = MacSpeech.GetHearthstoneRoot(); // macOS port: the working directory isn't the Hearthstone folder
            var fullPath = Path.Combine(hsDirectory, "Accessibility", "Sounds", FileName);
            try
            {
                var parser = new WavFileParser();
                parser.Load(fullPath);
                var clip = UnityEngine.AudioClip.Create(FileName, parser.Samples.Length / parser.Channels, parser.Channels, (int)parser.SampleRate, false);
                // Called by reflection: the reference libraries can't pick between SetData(float[]) and the ReadOnlySpan overload
                typeof(UnityEngine.AudioClip).GetMethod("SetData", new[] { typeof(float[]), typeof(int) }).Invoke(clip, new object[] { parser.Samples, 0 });
                AudioClip = clip;
            }
            catch (Exception x)
            {
                AccessibilityUtils.LogFatalError($"HSASound: Could not load clip {FileName}.\n{x}\n{x.StackTrace}");
            }
        }

        public static void LoadAll()
        {
            float start = Time.realtimeSinceStartup;
            int numLoaded = 0;
            foreach (var sound in s_allSounds)
            {
                sound.Load();
                if (sound.IsLoaded)
                {
                    numLoaded++;
                }
            }

            float totalTime = Time.realtimeSinceStartup - start;
            AccLog.Print("HSASound: Loaded {0} sounds in {1} seconds", numLoaded, totalTime);
        }
    }
}