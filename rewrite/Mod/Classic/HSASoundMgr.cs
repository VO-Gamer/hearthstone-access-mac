using System;
using System.Collections;
using UnityEngine;

namespace Accessibility
{
    class HSASoundMgr : MonoBehaviour
    {
        private AudioSource m_audioSource;

        private static HSASoundMgr s_instance;

        private void Awake()
        {
            s_instance = this;
            m_audioSource = GetComponent<AudioSource>();
            HSASound.LoadAll();
            AudioSettings.OnAudioConfigurationChanged += OnAudioConfigurationChanged;
        }

        private void OnDestroy()
        {
            AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;
        }

        public static HSASoundMgr Get()
        {
            return s_instance;
        }

        public void Play(HSASound sound)
        {
            AccessibilityUtils.LogDebug($"HSASound: Playing {sound.FileName}");
            if (!sound.IsLoaded)
            {
                LoadAndPlay(sound);
                return;
            }
            m_audioSource.PlayOneShot(sound.AudioClip);
        }

        private void LoadAndPlay(HSASound sound)
        {
            sound.Load();
            if (sound.IsLoaded)
            {
                m_audioSource.PlayOneShot(sound.AudioClip);
            }
        }

        private void OnAudioConfigurationChanged(bool deviceChanged)
        {
            // Per Unity docs, any externally created audio clips are invalidated when the audio configuration changes.
            HSASound.LoadAll();
        }
    }
}
