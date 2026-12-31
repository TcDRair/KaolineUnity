using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Kaoline.Tests
{
    public sealed partial class GameScreenTests
    {
        [TestCase(Judgment.Super, "완벽해!!")]
        [TestCase(Judgment.Good, "나쁘지 않은걸~")]
        [TestCase(Judgment.Wrong, "감정을 이해하는 데에 실패했네")]
        public void ReplyLessonUsesFirstJudgment(Judgment grade, string expected) =>
            Assert.That(CampaignGuide.Reaction(grade), Does.StartWith(expected));

        private void TapLesson(string id)
        {
            Assert.That(root.Q("lesson-" + id), Is.Not.Null, id);
            var target = root.Q("desktop");
            using var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, button = 0 });
            down.target = target;
            target.SendEvent(down);
        }

        [UnityTest]
        public IEnumerator DebugDeleteRestoresFirstPlayWithoutChangingSettings()
        {
            var catalog = StageCatalog.Load();
            var last = catalog.OnDay(8);
            var panel = Object.FindAnyObjectByType<GameController>().Document.panelSettings;
            var original = panel.targetTexture;
            var target = new RenderTexture(1440, 1080, 24);
            panel.targetTexture = target;
            void Key(KeyCode code)
            {
                using var evt = KeyDownEvent.GetPooled('\0', code, EventModifiers.None);
                root.SendEvent(evt);
            }
            try
            {
                Press("start-run");
                Press("opening-skip");
                root.Q<TextField>("nickname-input").value = "테스트";
                Press("nickname-ok");
                Press("play-day");
                yield return null;
                TapLesson("intro");
                var before = PlayerPrefs.GetString(slot);
                Assert.That(before, Is.Not.Empty);
                var hint = DebugSettings.EnforceSlotTypeHint;
                float volume = PlayerPrefs.GetFloat(SettingsView.VolumeKey, -1);
                PlayerPrefs.SetString(SaveService.CompletedSlot(last), "old");
                PlayerPrefs.SetString(SaveService.LegacyThumbnailKey, "old");
                Assert.That(SaveService.MarkSceneSeen(last, NightOutcome.Special), Is.True);
                Key(KeyCode.F9);
                Press("debug-delete");
                Press("debug-delete-cancel");
                Assert.That(root.Q("lesson-intro-cut"), Is.Not.Null);
                Press("debug-delete");
                Key(KeyCode.Escape);
                Assert.That(root.Q("debug-delete-confirm"), Is.Null);
                Press("debug-delete");
                Key(KeyCode.F9);
                Key(KeyCode.F9);
                Assert.That(root.Q("debug-delete-confirm"), Is.Null);
                Assert.That(PlayerPrefs.GetString(slot), Is.EqualTo(before));
                Assert.That(PlayerPrefs.HasKey(SaveService.PlayedKey), Is.True);
                Press("debug-delete");
                for (int i = 0; i < 6; i++) yield return null;
#if UNITY_EDITOR
                Capture(target, "R13-Delete");
#endif
                Press("debug-delete-confirm");
                yield return null;
                Assert.That(root.Q("debug-settings-layer"), Is.Null);
                Assert.That(root.Q("load-game").enabledSelf, Is.False);
                Assert.That(SaveService.HasProgress(catalog), Is.False);
                Assert.That(PlayerPrefs.HasKey(SaveService.PlayedKey), Is.False);
                Assert.That(PlayerPrefs.HasKey(SaveService.LegacyThumbnailKey), Is.False);
                Assert.That(SaveService.SceneSeen(last, NightOutcome.Special), Is.False);
                Assert.That(DebugSettings.EnforceSlotTypeHint, Is.EqualTo(hint));
                Assert.That(PlayerPrefs.GetFloat(SettingsView.VolumeKey, -1), Is.EqualTo(volume));
                Press("start-run");
                Press("opening-skip");
                Press("nickname-ok");
                Press("play-day");
                yield return null;
                Assert.That(root.Q("lesson-intro"), Is.Not.Null);
                TapLesson("intro");
                Assert.That(root.Q("lesson-intro-cut"), Is.Not.Null);
            }
            finally
            {
                panel.targetTexture = original;
                target.Release();
                Object.Destroy(target);
            }
        }

        [UnityTest]
        public IEnumerator FirstPlayFollowsDollAndPersistsLessons()
        {
            var panel = Object.FindAnyObjectByType<GameController>().Document.panelSettings;
            var original = panel.targetTexture;
            var target = new RenderTexture(1440, 1080, 24);
            panel.targetTexture = target;
            IEnumerator Frame(string name)
            {
                for (int i = 0; i < 8; i++) yield return null;
#if UNITY_EDITOR
                Capture(target, "WP4-" + name);
#endif
            }
            try
            {
                Press("start-run");
                yield return Frame("Opening");
                Press("opening-next");
                Assert.That(root.Q("opening"), Is.Not.Null);
                Press("opening-next");
                var input = root.Q<TextField>("nickname-input");
                foreach (string invalid in new[] { "", "   ", "a b", "12345678901", "#", "{player}", "<b>", "a\nb", "@" })
                {
                    input.value = invalid;
                    Assert.That(root.Q("nickname-ok").enabledSelf, Is.False, invalid);
                }
                input.value = "  별빛_01  ";
                yield return Frame("Nickname");
                Press("nickname-ok");
                Assert.That(PlayerPrefs.HasKey(slot), Is.False);
                Press("play-day");
                yield return Frame("Intro");
                Assert.That(root.Q<Label>("player-account").text, Is.EqualTo("@별빛_01"));
                TapLesson("intro");
                yield return Frame("IntroCut");
                TapLesson("intro-cut");
                yield return Frame("Scissors");
                Assert.That(root.Q(className: "lesson-frame").worldBound.Contains(
                    root.Q("toggle-cut-R2").Q(className: "scissors").worldBound.center), Is.True);
                Assert.That(root.Q("desktop").worldBound.Contains(root.Q("lesson-copy").worldBound.center), Is.True);
                Press("start-menu");
                Assert.That(root.Q("menu-close"), Is.Null);
                var scissors = root.Q<Button>("toggle-cut-R2");
                Assert.That(scissors.enabledInHierarchy, Is.True);
                Assert.That(root.Q<ScrollView>("timeline").contentViewport.worldBound.Contains(scissors.worldBound.center), Is.True);
                Press(scissors.name);
                yield return Frame("Doll");
                Assert.That(root.Q("lesson-doll"), Is.Not.Null);
                Press("start-menu");
                Assert.That(root.Q("connect-photo1").enabledInHierarchy, Is.True);
                Press("connect-photo1");
                yield return Frame("Scrapped");
                TapLesson("scrapped");
                TapLesson("write");
                Press("start-menu");
                Press("to-title");
                Press("load-game");
                Press("play-day");
                yield return Frame("Resume");
                Assert.That(root.Q("lesson-intro"), Is.Null);
                Assert.That(root.Q("lesson-scissors"), Is.Null);
                Assert.That(root.Q("remove-scrap-1"), Is.Not.Null);
                Press("connect-photo0");
                Press("write-scraps");
                Assert.That(root.Q("lesson-miss"), Is.Not.Null);
                Press("retry-now");
                Press("remove-scrap-2");
                root.Q<ScrollView>("timeline").ScrollTo(root.Q("post-R3").Q("feed-comment-0"));
                yield return new WaitForSecondsRealtime(.55f);
                TapLesson("discovery");
                Press("connect-photo3");
                Press("write-scraps");
                Assert.That(root.Q("lesson-match"), Is.Not.Null);
                Press("judge-next");
                yield return Frame("Keyboard");
                TapLesson("keyboard");
                yield return Frame("Rabbit");
                TapLesson("rabbit");
                Press("face-BUN");
                Press("submit-face");
                yield return new WaitForSecondsRealtime(1.1f);
                Press("open-evening");
                TapLesson("night");
                TapLesson("emotion");
                yield return Frame("Natural");
                TapLesson("natural");
                TapLesson("copy");
                Press("face-HAPPY");
                Press("submit-face");
                Assert.That(root.Q<Label>("lesson-copy").text, Is.EqualTo("완벽해!!"));
                TapLesson("grade");
                TapLesson("end");
                Assert.That(SaveService.TryReadCalendar(StageCatalog.Load(), out var history, out var day2), Is.True);
                Assert.That(history[0].Upload.Author, Is.EqualTo("@별빛_01"));
                Assert.That(day2.Run.SeenTutorials.Contains("end"), Is.True);
                Press("today");
                Press("summary-next");
                Press("play-day");
                yield return Frame("Text");
                TapLesson("text");
                TapLesson("text-tip");
                Assert.That(root.Q("lesson-copy"), Is.Null);
                root.Clear();
                var catalog = StageCatalog.Load();
                var day3 = new GameSession(catalog.OnDay(3), day2.Run);
                new DesktopController(root, panel, catalog).Show(day3);
                yield return Frame("Tag");
                Assert.That(root.Q(className: "hashtag-token"), Is.Not.Null);
                TapLesson("tag");
                TapLesson("tag-tip");
                Assert.That(day3.Run.SeenTutorials.Contains("tag-tip"), Is.True);
            }
            finally
            {
                panel.targetTexture = original;
                target.Release();
                Object.Destroy(target);
            }
        }
    }
}
