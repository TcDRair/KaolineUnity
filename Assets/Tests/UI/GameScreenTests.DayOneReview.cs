using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Kaoline.Tests
{
    public sealed partial class GameScreenTests
    {
        [UnityTest]
        public IEnumerator DayOneReviewCoversRejectAndEarlyReturn()
        {
            var panel = Object.FindAnyObjectByType<GameController>().Document.panelSettings;
            var original = panel.targetTexture;
            var target = new RenderTexture(1440, 1080, 24);
            var hints = DebugSettings.EnforceSlotTypeHint;
            panel.targetTexture = target;
            IEnumerator Snap(string name)
            {
                for (int i = 0; i < 5; i++) yield return null;
#if UNITY_EDITOR
                Capture(target, "WP6-" + name);
#endif
            }
            try
            {
                DebugSettings.SetEnforceSlotTypeHint(true);
                ReturningPlayer();
                yield return Snap("17");
                Press("play-day");
                yield return Snap("01");
                var feed = root.Q<ScrollView>("timeline");
                var doll = root.Q("post-R2");
                feed.ScrollTo(doll);
                yield return Snap("02");
                Press("toggle-cut-R2");
                yield return Snap("05");
                var photo = root.Q<Button>("connect-photo1");
                using (var submit = NavigationSubmitEvent.GetPooled())
                {
                    submit.target = photo;
                    photo.SendEvent(submit);
                }
                yield return new WaitForSecondsRealtime(.42f);
                yield return Snap("Cut");
                yield return new WaitForSecondsRealtime(.65f);
                yield return Snap("Flight");
                yield return new WaitForSecondsRealtime(.65f);
                yield return Snap("06");
                Assert.That(root.Q("remove-scrap-1"), Is.Not.Null);
                var rabbit = root.Q("post-R3");
                feed.ScrollTo(rabbit.Q("piece-photo2"));
                yield return Snap("03");
                var text = rabbit.Q<Button>("connect-R3-text-1-0");
                feed.ScrollTo(text);
                yield return new WaitForSecondsRealtime(.6f);
                yield return Snap("04");
                yield return new WaitForSecondsRealtime(1.1f);
                Press("toggle-cut-R3");
                Assert.That(text.ClassListContains("cut-mismatch"), Is.True);
                using (var down = PointerDownEvent.GetPooled(new Event
                    { type = EventType.MouseDown, mousePosition = text.worldBound.center, button = 0 }))
                {
                    down.target = root.panel.Pick(text.worldBound.center);
                    Assert.That(down.target, Is.SameAs(text));
                    text.SendEvent(down);
                }
                Assert.That(root.Q("cut-animation"), Is.Not.Null);
                Assert.That(root.Q("rejected-piece"), Is.Null);
                yield return new WaitForSecondsRealtime(.46f);
                Assert.That(root.Q("rejected-piece"), Is.Not.Null);
                yield return new WaitForSecondsRealtime(.45f);
                yield return Snap("08");
                yield return new WaitForSecondsRealtime(.85f);
                Assert.That(root.Q("remove-scrap-2"), Is.Null);
                Assert.That(root.Q("cut-animation"), Is.Null);
                Assert.That(root.Q<Image>("piece-R3-text-1-0").image, Is.Not.Null);
                Press("connect-photo2");
                Press("write-scraps");
                yield return new WaitForSecondsRealtime(1.15f);
                yield return Snap("09");
                Press("retry-now");
                yield return Snap("Return");
                Assert.That(root.Q("judgment"), Is.Null);
                Assert.That(root.Q("remove-scrap-1"), Is.Not.Null);
                Assert.That(root.Q("remove-scrap-2"), Is.Not.Null);
                Press("remove-scrap-2");
                Press("connect-photo3");
                yield return Snap("07");
                Press("write-scraps");
                yield return Snap("10");
                Press("judge-next");
                Press("face-BUN");
                yield return Snap("11");
                Press("submit-face");
                yield return Snap("12");
                Press("open-evening");
                yield return new WaitForSecondsRealtime(1.6f);
                Press("face-HAPPY");
                yield return Snap("13");
                var profile = root.Q("show-profile");
                var status = root.Q("show-status");
                var reply = root.Q("show-editor");
                Assert.That(reply.layout.x - status.layout.x, Is.EqualTo(status.layout.x - profile.layout.x).Within(1));
                Press("submit-face");
                yield return Snap("14");
                Press("today");
                yield return Snap("15");
                yield return new WaitForSecondsRealtime(.57f);
                yield return Snap("Tear");
                var pages = root.Q(className: "tear-pages");
                Assert.That(pages.parent.IndexOf(pages), Is.GreaterThan(pages.parent.IndexOf(root.Q(className: "art-ChartGrid"))));
                yield return new WaitForSecondsRealtime(.83f);
                yield return Snap("OverGraph");
                yield return new WaitForSecondsRealtime(.65f);
                Assert.That(root.Q("tear-paper"), Is.Null);
                Press("summary-next");
                Press("day-1");
                yield return Snap("16");
            }
            finally
            {
                DebugSettings.SetEnforceSlotTypeHint(hints);
                panel.targetTexture = original;
                target.Release();
                Object.Destroy(target);
            }
        }
    }

    public sealed class PaperMotionTests
    {
        [Test]
        public void EarlyFollowerGraphStartsAtZeroAndKeepsSixPositions()
        {
            var run = new StageRun(StageDefinition.Load(), null);
            var empty = System.Array.Empty<StageRun>();
            Assert.That(StatusView.FollowerValues(empty, run), Is.EqualTo(new[] { 0 }));
            foreach (var id in run.Stage.trend.clueIds) run.AddScrap(id);
            Assert.That(run.PublishSymbols(new string[0]), Is.True);
            Assert.That(StatusView.FollowerValues(empty, run), Is.EqualTo(new[] { 0, run.UploadChange.Followers }));
            for (int count = 2; count <= 6; count++)
            {
                Assert.That(StatusView.FollowerX(count - 1, count, true), Is.EqualTo(1));
                Assert.That(StatusView.FollowerX(count - 2, count, true), Is.EqualTo(.8f));
                Assert.That(StatusView.FollowerX(0, count, false), Is.Zero);
            }
        }

        [Test]
        public void AttachmentKeepsTopFixedAndTearReleasesTopFirst()
        {
            var pixels = Texture2D.whiteTexture;
            var page = new PaperBands(new Texture[] { pixels, pixels, pixels });
            foreach (var (beat, expected) in new[] { (1, 8), (3, -8), (5, 4), (6, 0) })
            {
                page.Bend(.5f + beat * .23f / 6);
                Assert.That(page[0].style.translate.value.x.value, Is.Zero);
                Assert.That(page[page.childCount - 1].style.translate.value.x.value, Is.EqualTo(expected));
            }
            page.Tear(.45f);
            Assert.That(page[0].style.translate.value.x.value, Is.LessThan(0));
            Assert.That(page[page.childCount - 1].style.translate.value.x.value, Is.Zero);
            page.Tear(0);
            Assert.That(page[0].style.translate.value.x.value, Is.Zero);
        }

        [Test]
        public void MissingReactionsFallBackToTimeOfDay()
        {
            var set = Object.Instantiate(Resources.Load<CharacterPortraits>("Kaoline/CharacterPortraits"));
            try
            {
                set.day = Texture2D.whiteTexture;
                set.night = Texture2D.blackTexture;
                set.wrong = set.match = Texture2D.grayTexture;
                set.super = set.miss = null;
                Assert.That(set.Resolve(false, Judgment.None, false), Is.SameAs(set.day));
                Assert.That(set.Resolve(false, Judgment.None, true), Is.SameAs(set.match));
                Assert.That(set.Resolve(true, Judgment.Super, null), Is.SameAs(set.night));
                Assert.That(set.Resolve(true, Judgment.Wrong, null), Is.SameAs(set.wrong));
            }
            finally { Object.Destroy(set); }
        }
    }
}
