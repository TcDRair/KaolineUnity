using UnityEngine;

namespace Kaoline
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class MusicChannel : MonoBehaviour
    {
        private AudioSource music;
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

        private void Apply(float value) => music.volume = baseVolume * value;

        private void OnDisable()
        {
            SettingsView.MusicChanged -= Apply;
            if (!music) return;
            music.ignoreListenerVolume = wasIndependent;
            music.volume = baseVolume;
        }
    }
}
