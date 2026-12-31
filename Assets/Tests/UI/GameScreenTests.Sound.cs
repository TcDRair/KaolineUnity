using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Kaoline.Tests
{
    public sealed partial class GameScreenTests
    {
        [UnityTest]
        public IEnumerator SoundFollowsDesktopActionsAndCancelsOnlyTheWrongAnswer()
        {
            var sound = Object.FindAnyObjectByType<GameController>().GetComponent<SoundController>();
            Assert.That(sound.Track, Is.EqualTo(Bgm.Title));
            var cues = new List<Sfx>();
            sound.EffectRequested += cues.Add;
            var assets = ScriptableObject.CreateInstance<AudioCatalog>();
            var clip = AudioClip.Create("Silent warning test", 44100, 1, 44100, false);
            try
            {
                assets.JudgeWrong = assets.Click = clip;
                sound.Initialize(assets);
                PlayerPrefs.SetInt(SaveService.PlayedKey, 1);
                Press("start-run");
                Assert.That(sound.Track, Is.EqualTo(Bgm.Opening));
                Press("opening-skip");
                Assert.That(sound.Track, Is.EqualTo(Bgm.Title));
                Press("nickname-ok");
                Press("play-day");
                yield return null;
                yield return null;
                Assert.That(sound.Track, Is.EqualTo(Bgm.DayNormal));
                Press("connect-photo1");
                Press("connect-photo0");
                Press("write-scraps");
                Assert.That(sound.WarningActive, Is.True);
                sound.Play(Sfx.Click);
                Assert.That(sound.WarningActive, Is.True);
                Press("retry-now");
                Assert.That(sound.WarningActive, Is.False);
                Press("remove-scrap-2");
                Press("connect-photo3");
                Press("write-scraps");
                Press("judge-next");
                Press("face-HAPPY");
                Press("submit-face");
                Press("open-evening");
                Assert.That(sound.Track, Is.EqualTo(Bgm.NightNormal));
                Press("face-TEAR");
                Press("submit-face");
                Press("today");
                Assert.That(cues.Count(c => c == Sfx.Scrap), Is.EqualTo(3));
                Assert.That(cues.Count(c => c == Sfx.KaomojiSelect), Is.EqualTo(2));
                CollectionAssert.IsSubsetOf(new[] { Sfx.Click, Sfx.WindowOpen, Sfx.WindowClose, Sfx.JudgeMatch,
                    Sfx.JudgeWrong, Sfx.FollowerUp, Sfx.FollowerDown, Sfx.PhaseSwitch, Sfx.DayTear }, cues);
                Press("summary-next");
                Assert.That(sound.Track, Is.EqualTo(Bgm.Title));
            }
            finally
            {
                sound.EffectRequested -= cues.Add;
                sound.Initialize(Resources.Load<AudioCatalog>("Kaoline/AudioCatalog"));
                Object.Destroy(clip);
                Object.Destroy(assets);
            }
        }
    }

    public sealed class SoundControllerTests
    {
        [Test]
        public void EverySlotMapsToAnInspectorField()
        {
            var catalog = Resources.Load<AudioCatalog>("Kaoline/AudioCatalog");
            Assert.That(catalog, Is.Not.Null);
            var assets = ScriptableObject.CreateInstance<AudioCatalog>();
            var clip = AudioClip.Create("Silent slot test", 4410, 1, 44100, false);
            try
            {
                void Check<T>(Func<T, AudioClip> resolve, int count) where T : Enum
                {
                    var values = Enum.GetValues(typeof(T));
                    Assert.That(values.Length, Is.EqualTo(count));
                    foreach (T cue in values)
                    {
                        var field = typeof(AudioCatalog).GetField(cue.ToString());
                        Assert.That(resolve(cue), Is.Null);
                        field.SetValue(assets, clip);
                        Assert.That(resolve(cue), Is.SameAs(clip), cue.ToString());
                        field.SetValue(assets, null);
                    }
                }
                Check<Bgm>(assets.Resolve, 7);
                Check<Sfx>(assets.Resolve, 11);
                Assert.That(SoundController.Phase(false, true), Is.EqualTo(Bgm.DaySpecial));
                Assert.That(SoundController.Phase(true, true), Is.EqualTo(Bgm.NightSpecial));
            }
            finally
            {
                Object.Destroy(assets);
                Object.Destroy(clip);
            }
        }

        [Test]
        public void CrossfadeReversesWithoutRestartAndAnEmptyTrackFadesToSilence()
        {
            var host = new GameObject("Audio test");
            var sound = host.AddComponent<SoundController>();
            var assets = ScriptableObject.CreateInstance<AudioCatalog>();
            assets.Title = AudioClip.Create("Silent A", 44100, 1, 44100, false);
            assets.Opening = AudioClip.Create("Silent B", 44100, 1, 44100, false);
            try
            {
                assets.crossfadeSeconds = 1;
                sound.Initialize(assets);
                sound.Music(Bgm.Title);
                var channels = host.GetComponentsInChildren<MusicChannel>();
                Assert.That(channels.Length, Is.EqualTo(2));
                var title = channels.Single(c => c.Clip == assets.Title);
                sound.Music(Bgm.Opening);
                var opening = channels.Single(c => c.Clip == assets.Opening);
                Assert.That(opening.GetComponent<AudioSource>().loop, Is.False);
                sound.Fade(.25f);
                Assert.That(title.Gain, Is.EqualTo(.75f));
                Assert.That(opening.Gain, Is.EqualTo(.25f));
                sound.Music(Bgm.Opening);
                sound.Fade(.25f);
                Assert.That(opening.Gain, Is.EqualTo(.5f));
                sound.Music(Bgm.Title);
                Assert.That(title.Gain, Is.EqualTo(.5f));
                sound.Fade(1);
                Assert.That(opening.Clip, Is.Null);
                Assert.That(title.Gain, Is.EqualTo(1));
                sound.Music(Bgm.Ending);
                sound.Fade(1);
                Assert.That(channels.All(c => c.Clip == null && c.Gain == 0), Is.True);
            }
            finally
            {
                Object.Destroy(host);
                Object.Destroy(assets.Title);
                Object.Destroy(assets.Opening);
                Object.Destroy(assets);
            }
        }
    }
}
