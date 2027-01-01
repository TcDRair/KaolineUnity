using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Kaoline.Tests
{
    public sealed partial class GameScreenTests
    {
        [Test]
        public void Stages3To8MatchStage1To2DescendingPostOrder()
        {
            var catalog = StageCatalog.Load();
            for (int day = 3; day <= 8; day++)
            {
                var stage = catalog.OnDay(day);
                var ordered = stage.posts.OrderByDescending(p => p.time, System.StringComparer.Ordinal).ToArray();
                Assert.That(ordered.Length, Is.GreaterThanOrEqualTo(3), $"Day {day}");
                Assert.That(ordered[0].id, Does.EndWith("1"), $"Day {day} first post");
                Assert.That(ordered[1].id, Does.EndWith("2"), $"Day {day} second post");
                Assert.That(ordered[2].id, Does.EndWith("3"), $"Day {day} third post");
            }
        }

        [Test]
        public void DraftBackspaceRemovesLastSymbolAndTabPersistsAcrossReplies()
        {
            var catalog = StageCatalog.Load();
            var session = new ScenePreviewConfig { screen = ScenePreviewConfig.StartScreen.Day }.Start(catalog);
            var run = session.Run;
            var art = new StageArt();
            art.Bind(run.Stage);
            root.Clear();
            var draft = DraftView.Build(art, run, session.Reader, new Button(), () => { }, _ => { });
            root.Add(draft);
            var initial = run.Stage.faces.Where(f => !f.emoji && run.Available(f)).Take(2).ToArray();
            Assert.That(initial.Length, Is.EqualTo(2));
            var first = draft.Q<Button>("face-" + initial[0].id);
            var second = draft.Q<Button>("face-" + initial[1].id);
            Assert.That(first, Is.Not.Null);
            Assert.That(second, Is.Not.Null);
            using (var click = NavigationSubmitEvent.GetPooled()) { click.target = first; first.SendEvent(click); }
            using (var click = NavigationSubmitEvent.GetPooled()) { click.target = second; second.SendEvent(click); }
            Assert.That(session.Reader.Draft, Is.EqualTo(new[] { initial[0].id, initial[1].id }));

            using (var key = KeyDownEvent.GetPooled('\b', KeyCode.Backspace, EventModifiers.None))
            {
                key.target = draft;
                root.panel.visualTree.SendEvent(key);
            }
            Assert.That(session.Reader.Draft, Is.EqualTo(new[] { initial[0].id }));

            var tabSmile = draft.Q<Button>("tab-Smile");
            using (var click = NavigationSubmitEvent.GetPooled()) { click.target = tabSmile; tabSmile.SendEvent(click); }
            Assert.That(session.Reader.KaomojiTab, Is.EqualTo("Smile"));

            var nightSession = new ScenePreviewConfig { screen = ScenePreviewConfig.StartScreen.Night }.Start(catalog);
            nightSession.Reader.KaomojiTab = "Smile";
            var picker = new FacePicker(art).Build(nightSession.Run, nightSession.Reader.Letter,
                nightSession.Reader.ReplyTo(nightSession.Reader.Letter), new VisualElement(), () => { }, _ => { }, nightSession.Reader);
            Assert.That(picker.Q("tab-Smile").ClassListContains("selected-tab"), Is.True);
        }

        [UnityTest]
        public IEnumerator PublishedPostAppearsAtTopOfTimelineAndTaskbarUxWorks()
        {
            ReturningPlayer();
            Press("play-day");
            yield return null;
            yield return null;

            // Default focus is puzzle -> clicking show-puzzle toggles it closed
            var puzzle = root.Q("puzzle");
            var puzzleBtn = root.Q<Button>("show-puzzle");
            Assert.That(puzzle.ClassListContains("front"), Is.True);
            Assert.That(puzzleBtn.ClassListContains("task-focused"), Is.True);
            Press("show-puzzle");
            yield return null;
            Assert.That(puzzle.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(puzzleBtn.ClassListContains("task-closed"), Is.True);
            Press("show-puzzle");
            yield return null;
            Assert.That(puzzle.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(puzzleBtn.ClassListContains("task-focused"), Is.True);

            // Photo zoom uses art-Close sprite button
            Press("photo-Prototype0");
            yield return null;
            var closePhoto = root.Q<Button>("close-photo");
            Assert.That(closePhoto, Is.Not.Null);
            Assert.That(closePhoto.ClassListContains("art-Close"), Is.True);
            Assert.That(closePhoto.text, Is.Empty);
            Press("close-photo");
            yield return null;

            // Settings exposes scroll sensitivity slider (default 60%)
            PlayerPrefs.DeleteKey(SettingsView.ScrollSensitivityKey);
            Press("start-menu");
            yield return null;
            var scrollSlider = root.Q<SliderInt>("scroll-sensitivity");
            Assert.That(scrollSlider, Is.Not.Null);
            Assert.That(scrollSlider.value, Is.EqualTo(60));
            scrollSlider.value = 120;
            Assert.That(SettingsView.ScrollSensitivity, Is.EqualTo(1.2f).Within(0.01f));
            Press("menu-close");
            yield return null;

            // Entering draft keeps #sns visible but disabled
            Press("connect-photo1");
            Press("connect-photo3");
            Press("write-scraps");
            Press("judge-next");
            yield return null;
            var snsBtn = root.Q<Button>("sns");
            Assert.That(snsBtn.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(snsBtn.enabledSelf, Is.False);
            Assert.That(snsBtn.ClassListContains("task-disabled"), Is.True);

            // Publish and verify published-post is at index 0 of timeline after returning to feed
            Press("face-HAPPY");
            Press("submit-face");
            yield return new WaitForSecondsRealtime(1.1f);
            Press("open-evening");
            yield return null;
            var timeline = root.Q<ScrollView>("timeline");
            var published = timeline.Q("published-post");
            Assert.That(published, Is.Not.Null);
            Assert.That(timeline.contentContainer.IndexOf(published), Is.EqualTo(0));
        }

        [Test]
        public void StudioUsesPixelFontByDefaultAndMascotTooltipSupportsFourDirections()
        {
            var studio = Object.FindAnyObjectByType<StudioManager>();
            Assert.That(studio.font, Is.Not.Null);
            Assert.That(studio.font.name, Does.Contain("Galmuri"));

            var art = new StageArt();
            art.Bind(StageCatalog.Load().Default);
            var boxTex = art.Load("Art/Samples/Sample_MascotBubbleBox");
            var tailBottom = art.Load("Art/Samples/Sample_MascotTail_Bottom");
            var tailRight = art.Load("Art/Samples/Sample_MascotTail_Right");
            Assert.That(boxTex.width, Is.EqualTo(312));
            Assert.That(boxTex.height, Is.EqualTo(66));
            Assert.That(tailBottom.width, Is.EqualTo(22));
            Assert.That(tailBottom.height, Is.EqualTo(13));
            Assert.That(tailRight.width, Is.EqualTo(13));
            Assert.That(tailRight.height, Is.EqualTo(22));
            var bubble = MascotTooltip.Create(art, "테스트 말풍선", "test-tip", TooltipDirection.Right);
            Assert.That(bubble.ClassListContains("tail-right"), Is.True);
            MascotTooltip.SetDirection(bubble, art, TooltipDirection.Left);
            Assert.That(bubble.ClassListContains("tail-left"), Is.True);
            Assert.That(bubble.ClassListContains("tail-right"), Is.False);
            MascotTooltip.SetDirection(bubble, art, TooltipDirection.None);
            Assert.That(bubble.Q("mascot-tail").style.display.value, Is.EqualTo(DisplayStyle.None));

            // Stage 3-8 rewards match design doc (good: +8/-2, wrong: -8/+5)
            var catalog = StageCatalog.Load();
            for (int day = 3; day <= 8; day++)
            {
                var r = catalog.OnDay(day).rewards;
                Assert.That(r.goodReply.followers, Is.EqualTo(8), $"Day {day} goodReply.followers");
                Assert.That(r.goodReply.suspicion, Is.EqualTo(-2), $"Day {day} goodReply.suspicion");
                Assert.That(r.wrongReply.followers, Is.EqualTo(-8), $"Day {day} wrongReply.followers");
                Assert.That(r.wrongReply.suspicion, Is.EqualTo(5), $"Day {day} wrongReply.suspicion");
            }

            // Experimental pixel-font kaomoji toggle defaults to ON and switches StageArt.Load("Words/...")
            bool hadKey = PlayerPrefs.HasKey("Kaoline.pixelFontKaomoji");
            bool prev = DebugSettings.PixelFontKaomoji;
            try
            {
                PlayerPrefs.DeleteKey("Kaoline.pixelFontKaomoji");
                Assert.That(DebugSettings.PixelFontKaomoji, Is.True);
                DebugSettings.SetPixelFontKaomoji(false);
                var normalHappy = art.Load("Words/DemoHAPPY");
                var normalPost = art.Load("Words/DemoR1");
                DebugSettings.SetPixelFontKaomoji(true);
                var pixelHappy = art.Load("Words/DemoHAPPY");
                var pixelPost = art.Load("Words/DemoR1");
                Assert.That(pixelHappy, Is.Not.Null);
                Assert.That(pixelHappy, Is.Not.EqualTo(normalHappy));
                Assert.That(pixelHappy.height, Is.EqualTo(36));
                Assert.That(pixelPost, Is.Not.Null);
                Assert.That(pixelPost, Is.Not.EqualTo(normalPost));
            }
            finally
            {
                if (hadKey) DebugSettings.SetPixelFontKaomoji(prev);
                else PlayerPrefs.DeleteKey("Kaoline.pixelFontKaomoji");
            }
        }
    }
}
