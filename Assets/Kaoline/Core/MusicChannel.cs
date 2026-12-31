using UnityEngine;

namespace Kaoline
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class MusicChannel : MonoBehaviour
    {
        private AudioSource music;
        internal AudioClip Clip => music.clip;
        internal float Gain { get; private set; } = 1;

        internal void SetGain(float gain)
        {
            Gain = Mathf.Clamp01(gain);
            Apply(level);
        }

        internal void SetTrack(AudioClip clip, bool loop)
        {
            music.loop = loop;
            if (music.clip == clip) return;
            music.Stop();
            music.clip = clip;
            if (clip) music.Play();
        }

        private float level;
        private float baseVolume;
        private bool wasIndependent;

        private void OnEnable()
        {
            music = GetComponent<AudioSource>();
            baseVolume = music.volume;
            wasIndependent = music.ignoreListenerVolume;
            music.ignoreListenerVolume = true;
            SettingsView.MusicChanged += Apply;
            Apply(SettingsView.MusicVolume);
        }

        private void Apply(float value)
        {
            level = value;
            music.volume = baseVolume * level * Gain;
        }

        private void OnDisable()
        {
            SettingsView.MusicChanged -= Apply;
            if (!music) return;
            music.ignoreListenerVolume = wasIndependent;
            music.volume = baseVolume;
        }
    }
}
