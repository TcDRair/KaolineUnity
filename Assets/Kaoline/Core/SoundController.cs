using System;
using UnityEngine;

namespace Kaoline
{
    internal sealed class SoundController : MonoBehaviour
    {
        AudioCatalog catalog;
        MusicChannel current, outgoing;
        AudioSource effects, warning;
        float duration, elapsed, startGain, endGain;
        internal Bgm? Track { get; private set; }
        internal event Action<Sfx> EffectRequested;
        internal bool WarningActive => warning && warning.clip;

        internal void Initialize(AudioCatalog assets)
        {
            catalog = assets;
            if (current) return;
            AudioSource Source(string id)
            {
                var child = new GameObject(id);
                child.transform.SetParent(transform, false);
                var source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                return source;
            }
            current = Source("BGM A").gameObject.AddComponent<MusicChannel>();
            outgoing = Source("BGM B").gameObject.AddComponent<MusicChannel>();
            current.SetGain(0);
            outgoing.SetGain(0);
            effects = Source("Effects");
            warning = Source("Judgment warning");
        }

        internal static Bgm Phase(bool night, bool special) => special
            ? (night ? Bgm.NightSpecial : Bgm.DaySpecial)
            : (night ? Bgm.NightNormal : Bgm.DayNormal);

        internal void Music(Bgm track)
        {
            var clip = catalog ? catalog.Resolve(track) : null;
            if (Track == track && current.Clip == clip) return;
            bool loop = track != Bgm.Opening;
            bool initial = Track == null;
            Track = track;
            if (clip != current.Clip)
            {
                // Reverse a fade without restarting the previous track. For a third
                // track keep the louder voice and reuse the quieter one.
                if (outgoing.Clip == clip || current.Gain >= outgoing.Gain)
                    (current, outgoing) = (outgoing, current);
                if (current.Clip != clip) current.SetGain(0);
            }
            current.SetTrack(clip, loop);
            startGain = current.Gain;
            endGain = outgoing.Gain;
            duration = initial || !catalog ? 0 : Mathf.Max(0, catalog.crossfadeSeconds);
            elapsed = 0;
            Fade(0);
        }

        void Update()
        {
            if (duration > 0) Fade(Time.unscaledDeltaTime);
            if (WarningActive && !warning.isPlaying) warning.clip = null;
        }

        internal void Fade(float delta)
        {
            elapsed += delta;
            float t = duration > 0 ? Mathf.Clamp01(elapsed / duration) : 1;
            current.SetGain(current.Clip ? Mathf.Lerp(startGain, 1, t) : 0);
            outgoing.SetGain(endGain * (1 - t));
            if (t < 1) return;
            duration = 0;
            outgoing.SetTrack(null, false);
        }

        internal void Play(Sfx cue)
        {
            EffectRequested?.Invoke(cue);
            var clip = catalog ? catalog.Resolve(cue) : null;
            if (!clip) return;
            if (cue == Sfx.JudgeWrong)
            {
                warning.clip = clip;
                warning.Play();
            }
            else effects.PlayOneShot(clip);
        }

        internal void StopCancelableSfx()
        {
            if (!warning) return;
            warning.Stop();
            warning.clip = null;
        }
    }
}
