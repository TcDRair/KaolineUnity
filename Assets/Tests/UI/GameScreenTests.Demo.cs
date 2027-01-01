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
        public void DesktopLayersKeepIndependentFocusAndSuspicion()
        {
            var layout = SnsLayout.Find("twitter");
            var frame = layout.Create(layout.desktop, "desktop-frame");
            var windows = new DesktopWindows(frame, 2);
            var back = frame.Q("layer-back-decor");
            var mid = frame.Q("layer-mid-windows");
            var front = frame.Q("layer-front-surveillance");
            Assert.That(frame.IndexOf(back), Is.LessThan(frame.IndexOf(mid)));
            Assert.That(frame.IndexOf(mid), Is.LessThan(frame.IndexOf(front)));
            Assert.That(frame.IndexOf(front), Is.LessThan(frame.IndexOf(frame.Q("taskbar"))));
            var app = mid.Q("app");
            Assert.That(app.IndexOf(app.Q(className: "frame-art")), Is.LessThan(app.IndexOf(app.Q("desk-workspace"))));
            DesktopWindows.Raise(app);
            DesktopWindows.Raise(back.Q("note"));
            DesktopWindows.Raise(front.Q("watch-eye-1"));
            Assert.That(app.ClassListContains("front"), Is.True);
            foreach (var (score, count) in new[] { (49, 0), (50, 2), (60, 3), (65, 4), (70, 5),
                                                  (75, 6), (85, 7), (92, 8), (64, 3), (0, 0) })
            {
                windows.SetSuspicion(score);
                Assert.That(front.Children().Count(x => x.style.display.value == DisplayStyle.Flex), Is.EqualTo(count));
            }
            windows.Show(true, false);
            Assert.That(app.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(mid.Q("puzzle").style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(mid.Q("editor").ClassListContains("front"), Is.True);
            Assert.That(mid.Children().Count(x => x.ClassListContains("front")), Is.EqualTo(1));
            windows.Show(false, false);
            Assert.That(app.style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }

        [UnityTest]
        public IEnumerator DecorationsDragInsideTheirOwnLayers()
        {
            ReturningPlayer();
            Press("play-day");
            for (int i = 0; i < 6; i++) yield return null;
            var frame = root.Q("desktop-frame");
            var app = frame.Q("app");
            var note = frame.Q("note");
            var eye = frame.Q("watch-eye-1");
            var puzzle = frame.Q("puzzle");
            Assert.That(puzzle.ClassListContains("front"), Is.True);
            yield return DragWindow(note, new Vector2(-53, -29));
            Assert.That(note.layout.x, Is.LessThan(1216));
            Assert.That(note.style.left.value.value % 2, Is.Zero);
            Assert.That(puzzle.ClassListContains("front"), Is.True);
            eye.style.display = DisplayStyle.Flex;
            yield return null;
            yield return DragWindow(eye, new Vector2(2500, 2500));
            Assert.That(eye.layout.xMax, Is.EqualTo(1440).Within(2f));
            Assert.That(eye.layout.yMax, Is.EqualTo(1024).Within(2f));
            Assert.That(puzzle.ClassListContains("front"), Is.True);
            DesktopWindows.Raise(app);
            yield return null;
            yield return DragWindow(frame.Q("resize"), new Vector2(-500, -500));
            Assert.That(app.layout.width, Is.EqualTo(600).Within(2f));
            Assert.That(app.layout.height, Is.EqualTo(540).Within(2f));
            Assert.That(frame.Q("desk-workspace").layout.y, Is.EqualTo(46).Within(2f));
            Assert.That(app.ClassListContains("front"), Is.True);
        }

        [Test]
        public void SpriteNumbersFormatGroupedAndSignedCounts()
        {
            Assert.That(SpriteNumber.Format(9999), Is.EqualTo("9,999"));
            Assert.That(SpriteNumber.Format(40, true), Is.EqualTo("+40"));
            Assert.That(SpriteNumber.Format(-8), Is.EqualTo("-8"));
            var digits = new SpriteNumber();
            digits.Set(SpriteNumber.Format(1000000));
            Assert.That(digits.ElementAt(3).ClassListContains("art-Digits-Man"), Is.True);
            digits.Set(SpriteNumber.Format(8200000000L));
            Assert.That(digits.ElementAt(2).ClassListContains("art-Digits-Eok"), Is.True);
        }

        [UnityTest]
        public IEnumerator ModalBackgroundDoesNotDismissSettings()
        {
            Press("title-settings");
            yield return null;
            var overlay = root.Q("dialog-overlay");
            Assert.That(overlay.resolvedStyle.backgroundColor.a, Is.Zero);
            Assert.That(root.Q("title-screen").ClassListContains("modal-dim"), Is.True);
            using (var click = ClickEvent.GetPooled())
            {
                click.target = overlay;
                overlay.SendEvent(click);
            }
            Assert.That(root.Q("dialog-overlay"), Is.SameAs(overlay));
            Press("menu-close");
            Assert.That(root.Q("title-screen").ClassListContains("modal-dim"), Is.False);
            Assert.That(root.Q("title-screen").enabledSelf, Is.True);
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator SurveillanceStaysAboveWorkingWindows([ValueSource(nameof(CampaignWidths))] int width)
        {
            var panel = Object.FindAnyObjectByType<GameController>().Document.panelSettings;
            var original = panel.targetTexture;
            var target = new RenderTexture(width, width == 960 ? 720 : 1080, 24);
            try
            {
                panel.targetTexture = target;
                var catalog = StageCatalog.Load();
                var preview = new ScenePreviewConfig
                {
                    screen = ScenePreviewConfig.StartScreen.Day, suspicion = 92, followers = 9999
                };
                root.Clear();
                new DesktopController(root, panel, catalog).Show(preview.Start(catalog));
                for (int i = 0; i < 6; i++) yield return null;
                var front = root.Q("layer-front-surveillance");
                Assert.That(front.Children().Count(x => x.resolvedStyle.display == DisplayStyle.Flex), Is.EqualTo(8));
                Capture(target, "Surveillance-" + width);
                DesktopWindows.Raise(root.Q("app"));
                var watch = root.Q("watch-alert-1");
                yield return DragWindow(watch, new Vector2(32, 164));
                Assert.That(watch.layout.y, Is.GreaterThan(100));
                Assert.That(root.Q("app").ClassListContains("front"), Is.True);
                Assert.That(root.panel.Pick(watch.worldBound.center), Is.SameAs(watch));
            }
            finally
            {
                panel.targetTexture = original;
                Object.Destroy(target);
            }
        }
#endif

        [Test]
        public void WindowResetHonorsInlineBuilderOverrides()
        {
            var layout = SnsLayout.Find("twitter");
            var frame = layout.Create(layout.desktop, "desktop-frame");
            var window = frame.Q("app");
            window.style.left = 624;
            var windows = new DesktopWindows(frame, 2);
            Assert.That(window.style.left.value.value, Is.EqualTo(624));
            window.style.left = 36;
            windows.Reset();
            Assert.That(window.style.left.value.value, Is.EqualTo(624));
        }

        [Test]
        public void RabbitRetainsDraftAndSelection()
        {
            var stage = StageDefinition.Load();
            var game = new GameSession(stage);
            foreach (string id in stage.trend.clueIds) game.Run.AddScrap(id);
            game.Reader.Draft.AddRange(new[] { "HAPPY", "Emoji09_Berry" });
            game.Reader.EmojiGuideSeen = true;
            var saved = JsonUtility.FromJson<StageSaveData>(SaveService.Encode(game));
            Assert.That(saved.saveVersion, Is.EqualTo(SaveService.FormatVersion));
            Assert.That(SaveService.TryDecode(JsonUtility.ToJson(saved), stage, out var restored), Is.True);
            Assert.That(restored.Reader.Draft, Is.EqualTo(new[] { "HAPPY", "Emoji09_Berry" }));
            Assert.That(restored.Reader.EmojiGuideSeen, Is.True);
            Assert.That(restored.Run.Scraps.Items.Select(piece => piece.id), Is.EqualTo(stage.trend.clueIds));
        }

        [UnityTest]
        public IEnumerator DiscoveryQueueShowsOneGuideAndRefreshesAnOpenDraft()
        {
            root.Clear();
            var game = new ScenePreviewConfig { screen = ScenePreviewConfig.StartScreen.Day, showGuide = true }
                .Start(StageCatalog.Load());
            var stage = game.Run.Stage;
            var run = game.Run;
            var post = stage.FindPost("R3");
            post.reveals = new[] { "BUN", "JOY" };
            foreach (var id in stage.trend.clueIds) run.AddScrap(id);
            var art = new StageArt();
            art.Bind(stage);
            var draft = DraftView.Build(art, run, game.Reader, new Button(), () => { }, _ => { });
            root.Add(draft);
            Assert.That(draft.Q<Button>("face-BUN"), Is.Null);
            Assert.That(run.PublishSymbols(new[] { "BUN" }), Is.False);
            var layer = new VisualElement();
            root.Add(layer);
            run.Witness(post);
            var bun = draft.Q<Button>("face-BUN");
            Assert.That(bun, Is.Not.Null);
            Assert.That(bun.enabledSelf, Is.True);
            DiscoveryEffect.ShowNext(layer, run, art);
            DiscoveryEffect.ShowNext(layer, run, art);
            Assert.That(layer.Query("discovery-notice").ToList().Count, Is.EqualTo(1));
            Assert.That(layer.Q("discovery-notice").userData, Is.EqualTo("BUN"));
            Assert.That(layer.Q("discovery-guide"), Is.Not.Null);
            Press("discovery-next");
            Assert.That(layer.Q("discovery-notice").userData, Is.EqualTo("JOY"));
            Assert.That(layer.Q("discovery-guide"), Is.Null);
            yield return new WaitForSecondsRealtime(2.7f);
            Assert.That(layer.Q("discovery-notice"), Is.Null);
            Assert.That(run.DiscoveryNotices, Is.Empty);
        }

        [Test]
        public void NightPickerShowsMissedDayFacesAndRestoredProgressSkipsTheGuide()
        {
            var catalog = StageCatalog.Load();
            var game = new ScenePreviewConfig { screen = ScenePreviewConfig.StartScreen.Night }.Start(catalog);
            var letter = game.Reader.Letter;
            var art = new StageArt();
            art.Bind(game.Run.Stage);
            game.Run.Witness(letter);
            var picker = new FacePicker(art).Build(game.Run, letter, game.Reader.ReplyTo(letter),
                new VisualElement(), () => { }, _ => { });
            Assert.That(picker.Q<Button>("face-BUN"), Is.Null);
            Assert.That(picker.Q<Button>("face-JOY").enabledSelf, Is.True);
            Assert.That(game.Run.Reply(letter.id, "BUN"), Is.EqualTo(Judgment.None));

            var day = new GameSession(catalog.Default);
            day.Run.Witness(day.Run.Stage.FindPost("R3"));
            Assert.That(SaveService.TryDecode(SaveService.Encode(day), day.Run.Stage, out var saved), Is.True);
            foreach (var id in saved.Run.Stage.trend.clueIds) saved.Run.AddScrap(id);
            Assert.That(saved.Run.PublishSymbols(new[] { "BUN" }), Is.True);
            Assert.That(saved.Run.OpenEvening(), Is.True);
            saved.Run.Witness(saved.Reader.Letter);
            Assert.That(saved.Run.DiscoveryNotices.Single().tutorial, Is.False);
        }

        [Test]
        public void ClueIdsAreUnambiguousAcrossSaveVersions()
        {
            var catalog = StageCatalog.Load();
            var stage = catalog.Default;
            var game = new GameSession(stage);
            Assert.That(stage.faces.Count(face => !face.emoji && game.Run.Available(face)), Is.EqualTo(4));
            Assert.That(stage.faces.Count(face => face.emoji && face.sortOrder > 0 && game.Run.Available(face)), Is.EqualTo(10));
            game.Run.Witness(stage.FindPost("R3"));
            Assert.That(game.Run.AddScrap("photo2"), Is.EqualTo(Connection.Partial));
            var data = JsonUtility.FromJson<StageSaveData>(SaveService.Encode(game));
            Assert.That(SaveService.TryDecode(JsonUtility.ToJson(data), stage, out var copy), Is.True);
            Assert.That(copy.Run.Scraps.At(0).id, Is.EqualTo("photo2"));
            Assert.That(copy.Run.Available(stage.FindFace("BUN")), Is.True);
            Assert.That(copy.Run.DiscoveryNotices, Is.Empty);
            data.saveVersion = 5;
            data.scraps[0] = "R3";
            Assert.That(SaveService.TryDecode(JsonUtility.ToJson(data), stage, out _), Is.False);
            data.scraps[0] = "R2";
            Assert.That(SaveService.TryDecode(JsonUtility.ToJson(data), stage, out copy), Is.True);
            Assert.That(copy.Run.Scraps.At(0).id, Is.EqualTo("photo1"));
            Assert.That(copy.Run.AddScrap("photo3"), Is.EqualTo(Connection.Found));
            Assert.That(copy.Run.PublishSymbols(new[] { "BUN" }), Is.True);
            Assert.That(copy.Run.Upload.Media, Is.EqualTo("Prototype4"));
            var second = new StageRun(catalog.OnDay(2), copy.Run);
            Assert.That(second.AddScrap("photo5"), Is.EqualTo(Connection.Invalid));
            Assert.That(second.AddScrap("berry"), Is.EqualTo(Connection.Found));
            Assert.That(second.Available(second.Stage.FindFace("BUN")), Is.True);
        }

        [UnityTest]
        public IEnumerator PostToggleCutsOnlyWholeInlineTokensAndRestoresHoles()
        {
            var panel = Object.FindAnyObjectByType<GameController>().Document.panelSettings;
            var originalTarget = panel.targetTexture;
            var target = new RenderTexture(1440, 1080, 24);
            try
            {
                panel.targetTexture = target;
                yield return ExerciseInlinePost(target);
            }
            finally
            {
                panel.targetTexture = originalTarget;
                Object.Destroy(target);
            }
        }

        private IEnumerator ExerciseInlinePost(RenderTexture target)
        {
            var catalog = StageCatalog.Load();
            var stage = catalog.Default;
            var post = stage.FindPost("R1");
            var copy = stage.FindPost("R2");
            post.body = copy.body;
            post.words = copy.words;
            var comment = copy.comments[0];
            post.comments = new[] { comment };
            var face = stage.FindFace("HAPPY");
            stage.faces = stage.faces.Append(new Face
            {
                id = "SUN_PRAYER", body = comment.body, words = comment.words, tone = "기도", locked = true
            }).ToArray();
            post.reveals = new[] { "SUN_PRAYER" };
            post.clues = post.clues.Concat(new[]
            {
                new Clue { id = "happy", kind = ScrapKind.Text, anchor = ClueAnchor.Body,
                    tokenText = face.body, words = face.words },
                new Clue { id = "prayer", kind = ScrapKind.Text, anchor = ClueAnchor.Comment,
                    tokenText = comment.body, words = comment.words }
            }).ToArray();
            stage.trend.slots = null;
            catalog.Initialize(new[] { stage });
            root.Clear();
            new DesktopController(root, Object.FindAnyObjectByType<GameController>().Document.panelSettings, catalog).Show();
            ReturningPlayer();
            Press("play-day");
            for (int i = 0; i < 6; i++) yield return null;
            var row = root.Q("post-R1");
            var scroll = root.Q<ScrollView>("timeline");
            var token = row.Q<Image>("piece-prayer");
            var original = token.image;
            var width = token.layout.width;
            Assert.That(row.Query(className: "post-cut-toggle").ToList().Count, Is.EqualTo(1));
            Assert.That(row.Query(className: "text-scrap-target").ToList().Count, Is.EqualTo(2));
            Assert.That(row.Q("connect-prayer").enabledSelf, Is.False);
            Press("minimize");
            yield return new WaitForSecondsRealtime(.35f);
            Assert.That(root.Q("discover-SUN_PRAYER"), Is.Null);
            Press("sns");
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(root.Q("discover-SUN_PRAYER"), Is.Not.Null);
            Assert.That(row.Q("connect-prayer").enabledSelf, Is.False);
            var photo = row.Q<Button>("photo-Prototype0");
            Assert.That(photo.Contains(root.panel.Pick(photo.worldBound.center)) ||
                root.panel.Pick(photo.worldBound.center) == photo, Is.True, "idle photo zoom");
            Press("toggle-cut-R1");
            using (var blank = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, button = 0 }))
            {
                blank.target = row;
                row.SendEvent(blank);
            }
            Assert.That(row.ClassListContains("cut-mode"), Is.False);
            Press("toggle-cut-R1");
            yield return null;
            yield return null;
#if UNITY_EDITOR
            Capture(target, "Inline-Highlights");
#endif
            foreach (string id in new[] { "happy", "prayer", "photo0" })
            {
                Assert.That(row.Q("piece-" + id).Q("cut-preview").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex), id);
                var button = row.Q("connect-" + id);
                Assert.That(button.enabledSelf, Is.True, id);
                var hit = root.panel.Pick(button.worldBound.center);
                Assert.That(hit == button || button.Contains(hit), Is.True, id + " hit test");
            }
            var textTarget = row.Q<Button>("connect-prayer");
            Assert.That(textTarget.resolvedStyle.backgroundColor.a, Is.Zero);
            using (var enter = PointerEnterEvent.GetPooled())
            {
                enter.target = textTarget;
                textTarget.SendEvent(enter);
            }
            Assert.That(textTarget.ClassListContains("cut-hover"), Is.True);
            {
                using var escape = KeyDownEvent.GetPooled('\0', KeyCode.Escape, EventModifiers.None);
                escape.target = row;
                row.SendEvent(escape);
            }
            Assert.That(row.ClassListContains("cut-mode"), Is.False);
            Press("toggle-cut-R1");
            scroll.ScrollTo(root.Q("piece-photo1"));
            yield return null;
            Press("toggle-cut-R2");
            Assert.That(row.ClassListContains("cut-mode"), Is.False);
            Assert.That(root.Q("post-R2").ClassListContains("cut-mode"), Is.True);
            scroll.scrollOffset = Vector2.zero;
            yield return null;
            Press("connect-prayer");
            yield return null;
            Assert.That(row.ClassListContains("cut-mode"), Is.False);
            Assert.That(token.ClassListContains("scrap-hole"), Is.True);
            Assert.That(token.layout.width, Is.EqualTo(width).Within(1));
            yield return null;
#if UNITY_EDITOR
            Capture(target, "Inline-Hole");
#endif
            Assert.That(root.Q("remove-scrap-1"), Is.Not.Null);
            Press("start-menu");
            Press("to-title");
            Press("load-game");
            Press("play-day");
            yield return null;
            token = root.Q<Image>("piece-prayer");
            yield return new WaitForSecondsRealtime(.38f);
            Assert.That(root.Q("discover-SUN_PRAYER"), Is.Null);
            Assert.That(token.ClassListContains("scrap-hole"), Is.True);
            Press("remove-scrap-1");
            Assert.That(token.image, Is.SameAs(original));
            Assert.That(token.ClassListContains("scrap-hole"), Is.False);
        }

        [UnityTest]
        public IEnumerator DiscoveryRequiresContinuousCommentExposureAndReachesKeyboard()
        {
            ReturningPlayer();
            Press("play-day");
            for (int i = 0; i < 6; i++) yield return null;
            var scroll = root.Q<ScrollView>("timeline");
            var comment = root.Q("post-R3").Q("feed-comment-0");
            scroll.ScrollTo(comment);
            yield return new WaitForSecondsRealtime(.08f);
            scroll.scrollOffset = Vector2.zero;
            yield return new WaitForSecondsRealtime(.32f);
            Assert.That(root.Q("discover-BUN"), Is.Null);
            Press("profile-minimize");
            scroll.ScrollTo(comment);
            yield return new WaitForSecondsRealtime(.36f);
            var orb = root.Q("discover-BUN");
            Assert.That(orb, Is.Not.Null);
            Assert.That(orb.pickingMode, Is.EqualTo(PickingMode.Ignore));
            Assert.That(root.Q("desktop-frame").enabledInHierarchy, Is.True);
            yield return new WaitUntil(() => root.Q("discover-BUN") == null);
            Assert.That(root.Q("discover-BUN"), Is.Null);
            Assert.That(root.Q("keyboard-indicator").ClassListContains("absorb-pulse"), Is.True);
            var outline = root.Q("discover-outline");
            Assert.That(comment.Contains(outline), Is.True);
            var before = outline.worldBound.center;
            scroll.scrollOffset = Vector2.zero;
            yield return null;
            Assert.That(outline.worldBound.center, Is.Not.EqualTo(before));
            scroll.ScrollTo(comment);
            yield return new WaitForSecondsRealtime(.55f);
            Assert.That(root.Q("keyboard-indicator").ClassListContains("absorb-pulse"), Is.False);
            Assert.That(root.Q("discover-BUN"), Is.Null);
        }

        [UnityTest]
        public IEnumerator ScissorsFinishWithoutSkippingAndReleaseOnExit()
        {
            ReturningPlayer();
            Press("play-day");
            for (int i = 0; i < 5; i++) yield return null;
            Press("toggle-cut-R1");
            var button = root.Q<Button>("connect-photo0");
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
            Assert.That(root.Q("cut-animation"), Is.Not.Null);
            Assert.That(root.Q<Button>("skip-cut").text, Is.Empty);
            yield return null;
            yield return null;
            var frame = root.Q("desktop-frame");
            Assert.That(frame.enabledInHierarchy, Is.False);
            Assert.That(frame.resolvedStyle.opacity, Is.EqualTo(1f));
            Assert.That(root.Q("photo-Prototype0").resolvedStyle.opacity, Is.EqualTo(1f));
            Assert.That(root.Q("toggle-cut-R1").resolvedStyle.opacity, Is.EqualTo(1f));
            Assert.That(root.Q("start-menu").enabledInHierarchy, Is.False);
            Assert.That(root.Q("skip-cut").enabledInHierarchy, Is.True);
            yield return new WaitForSecondsRealtime(
                MotionProfile.Load(StudioMotion.Cut).Total + MotionProfile.Load(StudioMotion.Attach).Total + .15f);
            Assert.That(root.Q("cut-animation"), Is.Null);
            Assert.That(frame.enabledInHierarchy, Is.True);
            Assert.That(frame.ClassListContains("cut-blocked"), Is.False);
            Assert.That(button.enabledSelf, Is.False);
            button = ToggleFor(button);
            Assert.That(button.Q(className: "scissors").resolvedStyle.visibility, Is.EqualTo(Visibility.Hidden));
            Assert.That(button.Q(className: "art-CutLine").resolvedStyle.visibility, Is.EqualTo(Visibility.Visible));
            Assert.That(button.resolvedStyle.opacity, Is.EqualTo(1f));
            var paper = root.Q("remove-scrap-1").Q<Image>().image;
            Assert.That(paper != null, Is.True);
            Press("start-menu");
            Press("to-title");
            yield return null;
            Assert.That(paper.name, Is.EqualTo("1-1-1-piece"));
        }

        private static void AssertLatestMarker(VisualElement chart)
        {
            var dots = chart.Query(className: "follower-dot").ToList();
            Assert.That(dots.Count, Is.EqualTo(1));
            var dot = dots[0];
            Assert.That(dot.style.left.value, Is.EqualTo(Length.Percent(100)));
            if (dot.layout.width > 0)
                Assert.That(dot.resolvedStyle.backgroundColor.a, Is.GreaterThan(0f));
        }

        private static void VerifyMask(Texture original, Texture hole, Texture paper)
        {
            Color32 Pixel(Texture source, int x, int y)
            {
                var previous = RenderTexture.active;
                var buffer = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
                var copy = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                try
                {
                    Graphics.Blit(source, buffer);
                    RenderTexture.active = buffer;
                    copy.ReadPixels(new Rect(x, y, 1, 1), 0, 0, false);
                    return copy.GetPixels32()[0];
                }
                finally
                {
                    RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(buffer);
                    Object.Destroy(copy);
                }
            }
            Assert.That(Pixel(paper, 0, 0).a, Is.Zero);
            Assert.That(Pixel(paper, 10, paper.height - 10).a, Is.Zero);
            Assert.That(Pixel(paper, paper.width / 2, paper.height / 2).a, Is.EqualTo(255));
            Assert.That(Pixel(hole, 12, 12), Is.EqualTo(Pixel(original, 12, 12)));
            // ReadPixels counts from the bottom. The cloud sits at (250, 85) from the top.
            var center = Pixel(hole, 250, hole.height - 1 - 85);
            Assert.That(center, Is.Not.EqualTo(Pixel(original, 250, original.height - 1 - 85)));
            Assert.That(Pixel(hole, 250, 90), Is.EqualTo(Pixel(original, 250, 90)));
            Assert.That(center.r, Is.GreaterThan(230));
            Assert.That(center.b, Is.GreaterThan(230));
        }

        private static readonly int[] CampaignWidths = { 960, 1440, 1920 };

        [UnityTest]
        public IEnumerator RabbitAndBerryFinishInOrder([ValueSource(nameof(CampaignWidths))] int width)
        {
            var catalog = StageCatalog.Load();
#if UNITY_EDITOR
            var panel = Object.FindAnyObjectByType<GameController>().Document.panelSettings;
            var original = panel.targetTexture;
            var target = new RenderTexture(width, width == 960 ? 720 : 1080, 24);
            panel.targetTexture = target;
#endif
            IEnumerator Frame(string name)
            {
                for (int i = 0; i < 6; i++) yield return null;
#if UNITY_EDITOR
                Capture(target, $"Demo-{width}-{name}");
#endif
            }
            try
            {
                ReturningPlayer();
                Press("play-day");
                yield return new WaitForSecondsRealtime(.12f);
                yield return Frame("Rain");
                var firstCut = root.Q<Button>("toggle-cut-R1");
                Assert.That(firstCut.worldBound.yMax, Is.LessThanOrEqualTo(root.Q("piece-photo0").worldBound.yMin));
                Assert.That(root.Q("connect-photo3").enabledSelf, Is.False);
                Assert.That(root.Q("app-bar").tooltip, Is.Null.Or.Empty);
                using (var hover = PointerEnterEvent.GetPooled())
                {
                    hover.target = firstCut;
                    firstCut.SendEvent(hover);
                }
                Assert.That(root.Q("piece-photo0").Q("cut-preview").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Press("toggle-cut-R1");
                yield return Frame("CutPreview");
                Assert.That(root.Q("piece-photo0").Q("cut-preview").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                var originalPhoto = root.Q<Image>("piece-photo0").image;
                Assert.That(root.Q("write-scraps").enabledSelf, Is.False);
                // Let one full cut and attachment play. Press() fast-forwards subsequent cuts.
                var cloud = root.Q<Button>("connect-photo0");
                using (var submit = NavigationSubmitEvent.GetPooled())
                {
                    submit.target = cloud;
                    cloud.SendEvent(submit);
                }
                Assert.That(root.Q("cut-animation"), Is.Not.Null);
                Assert.That(root.Q("remove-scrap-1"), Is.Null);
                float cutTime = MotionProfile.Load(StudioMotion.Cut).Total;
                float flightTime = MotionProfile.Load(StudioMotion.Attach).Total;
                yield return new WaitForSecondsRealtime(cutTime * .5f);
#if UNITY_EDITOR
                Capture(target, $"Demo-{width}-Cutting");
#endif
                yield return new WaitForSecondsRealtime(cutTime * .5f + flightTime * .35f);
#if UNITY_EDITOR
                Capture(target, $"Demo-{width}-Attaching");
#endif
                yield return new WaitForSecondsRealtime(flightTime * .65f + .12f);
                Assert.That(root.Q("cut-animation"), Is.Null);
                Assert.That(root.Q("desktop-frame").enabledSelf, Is.True);
                var hole = root.Q<Image>("piece-photo0").image;
                Assert.That(hole, Is.Not.SameAs(originalPhoto));
                Assert.That(hole.width, Is.EqualTo(originalPhoto.width));
                var paper = root.Q("remove-scrap-1").Q<Image>().image;
                Assert.That(paper.width, Is.LessThan(originalPhoto.width));
                Assert.That(paper.filterMode, Is.EqualTo(FilterMode.Point));
                VerifyMask(originalPhoto, hole, paper);
                yield return new WaitForSecondsRealtime(.08f);
                yield return Frame("FirstPiece");
                Assert.That(root.Q("lesson-copy"), Is.Null);
                Press("remove-scrap-1");
                Assert.That(root.Q<Image>("piece-photo0").image, Is.SameAs(originalPhoto));
                Press("connect-photo1");
                Press("connect-photo0");
                Assert.That(root.Q<Image>("piece-photo0").image, Is.SameAs(hole));
                Assert.That(root.Q("judgment"), Is.Null);
                yield return new WaitForSecondsRealtime(.75f);
                Assert.That(root.Q("remove-scrap-2"), Is.Not.Null);
                Press("write-scraps");
                yield return Frame("Miss");
                var judged = root.Q(className: "judgment-board");
                Assert.That(judged.ElementAt(1).ClassListContains("falling"), Is.True);
                Assert.That(judged.ElementAt(0).ClassListContains("falling"), Is.False);
                var drop = MotionProfile.Load(StudioMotion.Drop);
                yield return new WaitForSecondsRealtime(drop.Total + .12f);
                Assert.That(root.Query(className: "miss-heart-half").ToList().Count, Is.EqualTo(2));
                var falling = judged.ElementAt(1);
                var imageStyle = falling.Q(className: "paper-image").style;
                var tapeStyle = falling.Q(className: "paper-tape").style;
                Assert.That(imageStyle.translate.value.y.value,
                    Is.EqualTo(Mathf.Round(126 - falling.Q(className: "paper-image").layout.height / 2)));
                Assert.That(imageStyle.translate.value.x.value, Is.EqualTo(76));
                Assert.That(tapeStyle.translate.value.y.value, Is.Zero);
                Assert.That(imageStyle.rotate.value.angle.value, Is.Zero);
                Press("retry-now");
                Assert.That(root.Q("remove-scrap-2"), Is.Not.Null);
                Assert.That(root.Q("remove-scrap-1"), Is.Not.Null);
                Press("remove-scrap-2");
                Assert.That(root.Q("write-scraps").enabledSelf, Is.False);
                var timeline = root.Q<ScrollView>("timeline");
                timeline.ScrollTo(root.Q("toggle-cut-R3"));
                yield return null;
                Assert.That(root.Q("connect-photo3").enabledSelf, Is.False);
                timeline.ScrollTo(root.Q("piece-photo3"));
                yield return null;
                Assert.That(firstCut.enabledSelf, Is.False);
                Press("toggle-cut-R3");
                Assert.That(root.Q("connect-photo3").enabledSelf, Is.True);
                Press("toggle-cut-R3");
                timeline.ScrollTo(root.Q("post-R3").Q("feed-comment-0"));
                yield return new WaitForSecondsRealtime(.48f);
                Assert.That(root.Q("discover-BUN"), Is.Not.Null);
                yield return Frame("Rabbit");
                yield return new WaitUntil(() => root.Q("discover-BUN") == null);
                Assert.That(root.Q("keyboard-indicator").ClassListContains("absorb-pulse"), Is.True);
                yield return Frame("Absorb");
                yield return DragWindow(root.Q("puzzle-bar"), new Vector2(-264, 130));
                yield return new WaitForSecondsRealtime(.08f);
                yield return Frame("Moved");
                Assert.That(root.Q(className: "tutorial-outline"), Is.Null);
                Assert.That(root.Q("puzzle").parent.name, Is.EqualTo("layer-mid-windows"));
                Press("connect-photo3");
                Assert.That(root.Q("judgment"), Is.Null);
                Press("write-scraps");
                yield return Frame("Match");
                Assert.That(root.Q<Image>(className: "judgment-result").image.name, Is.EqualTo("Draft_S01_Result"));
                Assert.That(root.Q(className: "judgment-board").layout.width, Is.EqualTo(540).Within(1));
                Assert.That(root.Q(className: "art-JudgeHeart").layout.height, Is.EqualTo(82).Within(1));
                Press("judge-next");
                Press("face-BUN");
                yield return Frame("Draft");
                Assert.That(root.Q("lesson-copy"), Is.Null);
                Press("submit-face");
                yield return new WaitForSecondsRealtime(1.1f);
                yield return Frame("Upload");
                Assert.That(root.Q("tutorial-layer"), Is.Null);
                Assert.That(root.Q("letter-L10"), Is.Null);
                Press("open-evening");
                yield return new WaitForSecondsRealtime(.2f);
                Assert.That(root.Q("discover-JOY"), Is.Not.Null);
                yield return Frame("NightDiscovery");
                Press("face-HAPPY");
                Press("submit-face");
                Assert.That(root.Q("today"), Is.Not.Null);
                Press("today");
                Assert.That(root.Q(className: "art-TearFront"), Is.Not.Null);
                yield return Frame("SummaryDay1");
                AssertLatestMarker(root.Q(className: "art-ChartGrid"));
                Assert.That(root.Q(className: "art-ChartGrid").Q(className: "follower-dot").layout.width, Is.GreaterThan(0));
                yield return new WaitForSecondsRealtime(2.2f);
                Assert.That(root.Q("summary-next"), Is.Not.Null);
                Assert.That(root.Q(className: "art-TearFront"), Is.Null);
                Assert.That(root.Q("desktop-frame").enabledInHierarchy, Is.False);
                Press("summary-next");
                Assert.That(root.Q("play-date").Q(className: "art-Digits-2"), Is.Not.Null);
                Assert.That(root.Q(className: "art-StatArrow"), Is.Null);
                Press("play-day");
                yield return Frame("Cafe");
                AssertLatestMarker(root.Q("history"));
                var cafe = root.Q("post-S1");
                Assert.That(cafe.Q("links").worldBound.yMax, Is.LessThanOrEqualTo(cafe.Q(className: "feed-replies").worldBound.yMin));
                Assert.That(cafe.Q("feed-comment-1").Q("piece-berry"), Is.Not.Null);
                Assert.That(cafe.Q(className: "text-reply"), Is.Null);
                Assert.That(root.Q("scrap-1").Q(className: "art-SlotTextEmpty"), Is.Not.Null);
                Assert.That(root.Q("puzzle").layout.height, Is.EqualTo(316).Within(2));
                var slotArea = root.Q("scrap-slots").worldBound;
                Assert.That(root.Q("scrap-1").worldBound.center.y, Is.EqualTo(slotArea.center.y).Within(1));
                Assert.That(root.Q("connect-photo5").enabledSelf, Is.False);
                timeline = root.Q<ScrollView>("timeline");
                timeline.ScrollTo(root.Q("post-S2").Q("feed-comment-1"));
                yield return new WaitForSecondsRealtime(.4f);
                Assert.That(root.Q("discover-SOB"), Is.Not.Null);
                Assert.That(root.Q("discover-YUM"), Is.Not.Null);
                timeline.scrollOffset = Vector2.zero;
                yield return null;
                timeline.ScrollTo(root.Q("connect-berry"));
                Press("toggle-cut-S1");
                Assert.That(root.Q("connect-photo5").enabledSelf, Is.False);
                Assert.That(root.Q("connect-berry").enabledSelf, Is.True);
                yield return Frame("Berry");
                Press("connect-berry");
                Press("write-scraps");
                Press("judge-next");
                Assert.That(root.Q("tab-Recent").ClassListContains("selected-tab"), Is.True);
                Assert.That(root.Q("options").ElementAt(0).name, Is.EqualTo("face-HAPPY"));
                Press("submit-face");
                yield return new WaitForSecondsRealtime(1.1f);
                Press("open-evening");
                Assert.That(root.Q(className: "emoji-cell"), Is.Null);
                Assert.That(root.Q("tab-Recent").ClassListContains("selected-tab"), Is.True);
                Press("face-HAPPY");
                Press("letter-L21");
                Assert.That(root.Q("submit-face").enabledSelf, Is.False);
                Press("letter-L20");
                Assert.That(root.Q("submit-face").enabledSelf, Is.True);
                Assert.That(root.Q("reply-input").childCount, Is.EqualTo(1));
                int index = 0;
                foreach (var face in new[] { "HAPPY", "SOB", "ADORING" })
                {
                    Press("letter-L2" + index);
                    Press("tab-All");
                    Press("face-" + face);
                    Press("submit-face");
                    Assert.That(root.Q("today") != null, Is.EqualTo(++index == 3));
                    AssertLatestMarker(root.Q("history"));
                    Assert.That(root.Query(className: "thread-exchange").ToList().Count, Is.EqualTo(index));
                    if (index == 1) yield return Frame("PartialReplies");
                }
                Assert.That(root.Q("submit-face"), Is.Null);
                Assert.That(root.Query(className: "score-heart").ToList().Count, Is.EqualTo(3));
                yield return Frame("Replies");
                Press("today");
                yield return Frame("SummaryDay2");
                AssertLatestMarker(root.Q(className: "art-ChartGrid"));
                Assert.That(root.Q(className: "art-ChartGrid").Q(className: "follower-dot").layout.width, Is.GreaterThan(0));
                yield return new WaitForSecondsRealtime(2.2f);
                Assert.That(root.Q("summary-next"), Is.Not.Null);
                Assert.That(root.Q(className: "art-TearFront"), Is.Null);
                Assert.That(root.Q("desktop-frame").enabledInHierarchy, Is.False);
                var countdown = root.Q(className: "art-TearBack").Query<Image>(className: "tear-digit").ToList();
                Assert.That(countdown.Select(digit => digit.image.name), Is.EqualTo(new[]
                    { "TearDigitD", "TearDigitMinus", "TearDigit1", "TearDigit7" }));
                yield return Frame("AfterTear");
                Press("summary-next");
                yield return Frame("Calendar");
                Assert.That(root.Q("day-3"), Is.Not.Null);
                Press("day-1");
                Assert.That(root.Q("play-day").enabledSelf, Is.True);
                Assert.That(root.Q("day-1").Q(className: "art-DateSelected"), Is.Not.Null);
                Assert.That(root.Query(className: "day-thumb").ToList().Count, Is.EqualTo(2));
                Assert.That(root.Q(className: "day-art"), Is.Not.Null);
                Assert.That(SaveService.TryReadCalendar(catalog, out var days, out var current), Is.True);
                Assert.That(current?.Run.Stage.day, Is.EqualTo(3));
                Assert.That(days.Count, Is.EqualTo(2));
                Assert.That(days[1].ReplyOrder.All(id => days[1].Result(id).grade == Judgment.Super), Is.True);
            }
            finally
            {
                SaveService.ResetProgress(catalog);
#if UNITY_EDITOR
                panel.targetTexture = original;
                Object.Destroy(target);
#endif
            }
        }

        [Test]
        public void OriginRulesPreferExplicitPathsAndDefaultToSample()
        {
            Assert.That(ResourceOriginManifest.Classify("Assets/Art/Samples/button.png", true), Is.EqualTo(ResourceOrigin.Sample));
            Assert.That(ResourceOriginManifest.Classify("Assets/Sample_icon.png", true), Is.EqualTo(ResourceOrigin.Sample));
            Assert.That(ResourceOriginManifest.Classify("Assets/Final/DraftUI_icon.png", true), Is.EqualTo(ResourceOrigin.Official));
            Assert.That(ResourceOriginManifest.Classify("Assets/Words/Drafts/word.png"), Is.EqualTo(ResourceOrigin.Draft));
            Assert.That(ResourceOriginManifest.Classify("Assets/Draft_word.png", true), Is.EqualTo(ResourceOrigin.DraftUI));
            Assert.That(ResourceOriginManifest.Classify("Assets/Prototype8.png"), Is.EqualTo(ResourceOrigin.Sample));
            Assert.That(ResourceOriginManifest.Classify("Assets/Words/avatar.png"), Is.EqualTo(ResourceOrigin.Sample));
            var ui = Resources.Load<Texture>("Kaoline/Art/Figma/Emoji01_Laugh");
            var word = Resources.Load<Texture>("Kaoline/Words/Emoji01_Laugh");
            Assert.That(ui.name, Is.EqualTo(word.name));
            Assert.That(ResourceOriginManifest.Resolve(ui), Is.EqualTo(ResourceOrigin.DraftUI));
            Assert.That(ResourceOriginManifest.Resolve(word), Is.EqualTo(ResourceOrigin.Sample));
        }

        [UnityTest]
        public IEnumerator Sp1ToSp5ShowcaseCaptures()
        {
            var catalog = StageCatalog.Load();
            var controller = Object.FindAnyObjectByType<GameController>();
            var studio = Object.FindAnyObjectByType<StudioManager>();
#if UNITY_EDITOR
            var panel = controller.Document.panelSettings;
            var original = panel.targetTexture;
            var target = new RenderTexture(1440, 1080, 24);
            panel.targetTexture = target;
#endif
            void Key(KeyCode code)
            {
                using var key = KeyDownEvent.GetPooled('\0', code, EventModifiers.None);
                root.SendEvent(key);
            }
            bool oldHint = DebugSettings.EnforceSlotTypeHint, oldOverlay = DebugSettings.ShowOverlay;
            var origins = (ResourceOrigin[])System.Enum.GetValues(typeof(ResourceOrigin));
            var filters = origins.ToDictionary(o => o, DebugSettings.Shows);
            IEnumerator Snap(string name)
            {
                for (int i = 0; i < 6; i++) yield return null;
#if UNITY_EDITOR
                Capture(target, name);
#endif
            }

            IEnumerator OpenPreview(int day, ScenePreviewConfig.StartScreen screen, string player = null)
            {
                root.Clear();
                var desktop = studio.Connect(catalog);
                var session = new ScenePreviewConfig { day = day, screen = screen, showGuide = false }.Start(catalog);
                if (player != null) session.Run.PlayerNickname = player;
                desktop.Show(session);
                for (int i = 0; i < 6; i++) yield return null;
            }

            try
            {
                DebugSettings.SetDebugSourceOverlay(false);
                DebugSettings.SetEnforceSlotTypeHint(true);
                Press("title-settings");
                Assert.That(root.Q("slot-type-hint"), Is.Null);
                Assert.That(root.Query(className: "option-row").ToList().Count, Is.EqualTo(4));
                Key(KeyCode.F9);
                Assert.That(root.Q("debug-settings-layer"), Is.Not.Null);
                yield return Snap("01_SP6_Settings_Debug");
                Key(KeyCode.F9);
                Assert.That(root.Q("debug-settings-layer"), Is.Null);
                Press("menu-close");

                yield return OpenPreview(6, ScenePreviewConfig.StartScreen.Day);
                Key(KeyCode.F9);
                Press("debug-hint");
                Assert.That(root.Query(className: "neutral-slot").ToList().Count, Is.EqualTo(2));
                Key(KeyCode.F9);
                yield return Snap("02_SP1_NeutralSlots_HintOff");
                DebugSettings.SetEnforceSlotTypeHint(true);
                Assert.That(root.Q(className: "neutral-slot"), Is.Null);
                Press("connect-V1-text-0-6");
                var secondText = root.Q<Button>("connect-V1-text-0-8");
                RevealPiece(secondText);
                yield return null;
                Key(KeyCode.F9);
                Press("debug-hint");
                Press("toggle-cut-V1");
                Assert.That(secondText.ClassListContains("cut-highlight"), Is.True);
                Press("debug-hint");
                Assert.That(secondText.ClassListContains("cut-highlight"), Is.False);
                Key(KeyCode.F9);
                RevealPiece(secondText);
                yield return null;
                var exhausted = root.Q<Button>("toggle-cut-V1");
                Assert.That(exhausted.enabledSelf, Is.False);
                Assert.That(exhausted.resolvedStyle.visibility, Is.EqualTo(Visibility.Hidden));
                Assert.That(secondText.pickingMode, Is.EqualTo(PickingMode.Ignore));
                Assert.That(secondText.ClassListContains("cut-mismatch"), Is.False);
                Assert.That(root.Q("rejected-piece"), Is.Null);
                Assert.That(root.Query(className: "attached-piece").ToList().Count, Is.EqualTo(1));
                Assert.That(root.Q("write-scraps").enabledSelf, Is.False);

                // 03. SP2: Stage 3 text-only post + hashtag highlight + cut toggle
                yield return OpenPreview(3, ScenePreviewConfig.StartScreen.Day);
                var m1 = root.Q("post-M1");
                Assert.That(m1.Q(className: "hashtag-token"), Is.Not.Null);
                root.Q<ScrollView>("timeline").ScrollTo(m1);
                yield return null;
                Press("toggle-cut-M1");
                yield return Snap("03_SP2_Stage03_Hashtag_TextOnly");
                Assert.That(m1.Q("author").worldBound.xMax, Is.LessThan(m1.Q(className: "art-CutLine").worldBound.xMin));
                Press("connect-M1-text-1-6");
                Press("write-scraps");
                yield return new WaitForSecondsRealtime(MotionProfile.Load(StudioMotion.Drop).Total + .1f);
                yield return Snap("Review-Miss");
                var judgment = root.Q("judgment");
                foreach (var half in judgment.Query(className: "miss-heart-half").ToList())
                    Assert.That(half.worldBound.yMax, Is.LessThanOrEqualTo(judgment.Q("retry-now").worldBound.yMin));
                Press("retry-now");

                // 04. SP3: Stage 4 3-level nested replies, author badge, comment photo scrap
                yield return OpenPreview(4, ScenePreviewConfig.StartScreen.Day);
                var d2 = root.Q("post-D2");
                Assert.That(d2.Q(className: "author-badge"), Is.Not.Null);
                var blankPhoto = d2.Q("piece-s04_blanklabel");
                Assert.That(blankPhoto, Is.Not.Null);
                root.Q<ScrollView>("timeline").ScrollTo(blankPhoto);
                for (int i = 0; i < 4; i++) yield return null;
                Press("toggle-cut-D2");
                using (var hover = PointerMoveEvent.GetPooled(new Event
                    { type = EventType.MouseMove, mousePosition = blankPhoto.worldBound.center }))
                {
                    var button = root.Q<Button>("connect-s04_blanklabel");
                    hover.target = button;
                    button.SendEvent(hover);
                    Assert.That(button.ClassListContains("cut-hover"), Is.True);
                }
                yield return Snap("04_SP3_Stage04_NestedReplies_CommentPhoto");
                yield return TakeCommentPhoto("s04_blanklabel");
                yield return TakeCommentPhoto("s04_redrawn");
                Press("write-scraps");
                Press("judge-next");
                Assert.That(root.Q("submit-face"), Is.Not.Null);
                yield return Snap("10_LockedComposer");

                yield return OpenPreview(5, ScenePreviewConfig.StartScreen.Day);
                yield return TakeCommentPhoto("s05_capsule");

                IEnumerator TakeCommentPhoto(string id)
                {
                    var image = root.Q<Image>("piece-" + id);
                    Assert.That(image.image, Is.Not.Null, id);
                    var target = root.Q<Button>("connect-" + id);
                    RevealPiece(target);
                    for (int i = 0; i < 4; i++) yield return null;
                    Assert.That(image.worldBound.width, Is.GreaterThan(150f), id);
                    Assert.That(image.worldBound.height, Is.GreaterThan(100f), id);
                    if (!target.enabledSelf) Press(ToggleFor(target).name);
                    yield return null;
                    Assert.That(root.panel.Pick(image.worldBound.center), Is.SameAs(target), id);
                    Press(target.name);
                    yield return null;
                }

                // 05. SP3: Stage 6 crowded comments effect + 999+
                yield return OpenPreview(6, ScenePreviewConfig.StartScreen.Day);
                var v3 = root.Q("post-V3");
                Assert.That(v3.Q("crowded-comments-V3"), Is.Not.Null);
                root.Q<ScrollView>("timeline").ScrollTo(v3);
                yield return Snap("05_SP3_Stage06_CrowdedComments");

                yield return OpenPreview(7, ScenePreviewConfig.StartScreen.Day);
                var quoted = root.Q("feed-quote-S7P3");
                Assert.That(quoted.Q<Image>(className: "feed-quote-words").image.name, Is.EqualTo("S07_P1_C1"));
                Assert.That(quoted.Q<Button>(), Is.Null);
                Assert.That(root.Q("post-S7P2").Q("piece-s07_queue"), Is.Not.Null);
                root.Q<ScrollView>("timeline").ScrollTo(root.Q("post-S7P3"));
                yield return Snap("WP3-07-Quote");
                yield return OpenPreview(7, ScenePreviewConfig.StartScreen.Night);
                Assert.That(root.Q("letter-media-L70"), Is.Not.Null);
                yield return Snap("WP3-07-Night");

                yield return OpenPreview(8, ScenePreviewConfig.StartScreen.Day);
                var arcade = root.Q("post-S8P2");
                var drum = arcade.Q("piece-s08_taiko");
                var pump = arcade.Q("piece-s08_pump");
                Assert.That(drum.worldBound.yMax, Is.LessThanOrEqualTo(pump.worldBound.yMin + 1));
                root.Q<ScrollView>("timeline").ScrollTo(pump);
                yield return Snap("WP3-08-Arcade");
                Press("connect-s08_pump");
                Press("connect-s08_cosplay");
                Press("write-scraps");
                yield return Snap("WP3-08-Result");
                Assert.That(root.Q<Image>(className: "judgment-result").image.name, Is.EqualTo("Sample_S08_Result"));

                yield return OpenPreview(8, ScenePreviewConfig.StartScreen.Night, "별빛_01");
                Press("letter-L82");
                root.Q<ScrollView>("night-thread").ScrollTo(root.Q("comment-L82"));
                yield return Snap("WP3-08-Nickname");
                var nickname = root.Q("comment-L82").Q<Label>(className: "thread-player-name");
                Assert.That(nickname.text, Is.EqualTo("별빛_01"));
                Assert.That(nickname.worldBound.width, Is.GreaterThan(0));

                // 06. SP4: Stage 2 night quote mini-card (L21)
                yield return OpenPreview(2, ScenePreviewConfig.StartScreen.Night);
                var quote = root.Q("letter-quote-L21");
                Assert.That(quote, Is.Not.Null);
                root.Q<ScrollView>("night-thread").ScrollTo(root.Q("comment-L21"));
                yield return Snap("06_SP4_Stage02_Night_QuoteCard");

                // 07. SP4: Stage 5 night attached photo (L51)
                yield return OpenPreview(5, ScenePreviewConfig.StartScreen.Night);
                var media = root.Q("letter-media-L51");
                Assert.That(media, Is.Not.Null);
                root.Q<ScrollView>("night-thread").ScrollTo(root.Q("comment-L51"));
                yield return Snap("07_SP4_Stage05_Night_AttachedPhoto");

                yield return OpenPreview(3, ScenePreviewConfig.StartScreen.Day);
                foreach (var origin in origins) DebugSettings.SetFilter(origin, true);
                Key(KeyCode.F8);
                Key(KeyCode.F9);
                Assert.That(root.Q("source-overlay-layer"), Is.Not.Null);
                yield return Snap("08_SP6_DebugSourceOverlay");
                int Badges(ResourceOrigin origin) => root.Q("source-overlay-layer").Query(className: "source-" + origin).ToList().Count;
                Assert.That(Badges(ResourceOrigin.Sample), Is.Positive);
                Assert.That(Badges(ResourceOrigin.DraftUI), Is.Positive);
                foreach (var origin in origins)
                {
                    Press("debug-" + origin);
                    Assert.That(Badges(origin), Is.Zero);
                }
                Press("debug-Sample");
                Key(KeyCode.F8);
                Assert.That(root.Q("source-overlay-layer"), Is.Null);
                Key(KeyCode.F8);
                Assert.That(Badges(ResourceOrigin.Sample), Is.Positive);
                Assert.That(Badges(ResourceOrigin.DraftUI), Is.Zero);
                yield return Snap("09_SP6_SampleOnly");
                Key(KeyCode.F9);
                Key(KeyCode.F8);
                root.Clear();
                var first = new ScenePreviewConfig { screen = ScenePreviewConfig.StartScreen.Day, showGuide = true }
                    .Start(catalog);
                studio.Connect(catalog).Show(first);
                first.Run.Witness(first.Run.Stage.FindPost("R3"));
                yield return Snap("11_FirstDiscovery");
                Assert.That(root.Q("discovery-guide"), Is.Not.Null);
            }
            finally
            {
                DebugSettings.SetEnforceSlotTypeHint(oldHint);
                DebugSettings.SetDebugSourceOverlay(oldOverlay);
                foreach (var origin in origins) DebugSettings.SetFilter(origin, filters[origin]);
                SaveService.ResetProgress(catalog);
#if UNITY_EDITOR
                panel.targetTexture = original;
                Object.Destroy(target);
#endif
            }
        }
    }
}
