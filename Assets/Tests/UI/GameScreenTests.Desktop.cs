using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Kaoline.Tests
{
    public sealed partial class GameScreenTests
    {
        private static IEnumerator DragWindow(VisualElement handle, Vector2 delta)
        {
            var start = handle.worldBound.center;
            var target = handle.panel.Pick(start);
            Assert.That(target == handle || handle.Contains(target), Is.True, handle.name);
            var mouse = new Event { type = EventType.MouseDown, button = 0, mousePosition = start };
            using (var down = PointerDownEvent.GetPooled(mouse))
            {
                down.target = target;
                target.SendEvent(down);
            }
            yield return null;
            mouse.type = EventType.MouseDrag;
            mouse.mousePosition = start + delta;
            using (var move = PointerMoveEvent.GetPooled(mouse))
            {
                move.target = target;
                target.SendEvent(move);
            }
            yield return null;
            mouse.type = EventType.MouseUp;
            using (var up = PointerUpEvent.GetPooled(mouse))
            {
                up.target = target;
                target.SendEvent(up);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator EditingSymbolsPreservesThePrefixAndReindexesTheSuffix()
        {
            Press("start-run");
            Press("play-day");
            Press("connect-PT104");
            Press("connect-PT101");
            Press("dialog-ok");
            Press("face-LOVE");
            var first = root.Q<Button>("remove-0");
            Press("face-ANGRY");
            Press("face-PUDDING");
            var last = root.Q<Button>("remove-2").tooltip;
            Press("remove-1");
            Assert.That(root.Q<Button>("remove-0"), Is.SameAs(first));
            Assert.That(root.Q<Button>("remove-1").tooltip, Is.EqualTo(last));
            Press("undo-symbol");
            Assert.That(root.Q("symbols").childCount, Is.EqualTo(1));
            Press("remove-0");
            Assert.That(root.Q("symbols").childCount, Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator DesktopWindowsMoveStackAndRespectTaskbar()
        {
            Press("start-run");
            Press("play-day");
            yield return null;
            yield return null;
            var profile = root.Q("profile");
            var app = root.Q("app");
            var original = profile.layout;
            yield return DragWindow(profile.Q(className: "window-bar"), new Vector2(400, 0));
            Assert.That(profile.layout.x, Is.EqualTo(original.x + 400).Within(1));
            Assert.That(root.panel.Pick(profile.worldBound.center), Is.SameAs(profile));
            yield return DragWindow(root.Q("app-bar"), new Vector2(-3000, 3000));
            Assert.That(app.layout.x, Is.EqualTo(0).Within(1));
            Assert.That(app.worldBound.yMax, Is.EqualTo(root.Q("taskbar").worldBound.yMin).Within(1));
            Assert.That(app.Contains(root.panel.Pick(profile.worldBound.center)), Is.True);
            Press("start-menu");
            yield return null;
            Assert.That(app.enabledInHierarchy, Is.False);
            Press("reset-windows");
            yield return null;
            Assert.That(profile.layout, Is.EqualTo(original));
            Assert.That(app.enabledInHierarchy, Is.True);
        }

        [UnityTest]
        public IEnumerator DesktopBrowserResizesAndOtherPagesRetainTheirBounds()
        {
            Press("start-run");
            Press("play-day");
            yield return null;
            yield return null;
            var app = root.Q("app");
            var grip = root.Q("resize");
            yield return DragWindow(grip, new Vector2(100, -200));
            Assert.That(app.style.width.value.value, Is.EqualTo(906).Within(0.1));
            Assert.That(app.style.height.value.value, Is.EqualTo(779).Within(0.1));
            var resized = app.layout;
            Press("maximize");
            yield return null;
            Assert.That(grip.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Press("show-puzzle");
            yield return null;
            var puzzle = root.Q("puzzle");
            yield return DragWindow(puzzle.Q(className: "window-bar"), new Vector2(-50, 10));
            Assert.That(puzzle.style.width.value.value, Is.EqualTo(292));
            Assert.That(puzzle.layout.x, Is.EqualTo(1080).Within(1));
            Press("maximize");
            Press("minimize");
            Press("sns");
            yield return null;
            Assert.That(app.layout, Is.EqualTo(resized));
            Press("connect-PT104");
            Press("connect-PT101");
            Press("dialog-ok");
            yield return null;
            Assert.That(grip.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            yield return DragWindow(root.Q("app-bar"), new Vector2(-100, 0));
            var draft = app.layout;
            Assert.That(draft.x, Is.EqualTo(208).Within(1));
            Press("back-to-feed");
            yield return null;
            Assert.That(app.layout, Is.EqualTo(resized));
            Press("open-draft");
            yield return null;
            Assert.That(app.layout, Is.EqualTo(draft));
            Press("submit-face");
            yield return null;
            Assert.That(grip.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(app.layout.x, Is.EqualTo(308).Within(1));
        }

        [UnityTest]
        public IEnumerator DesktopRestoresDraftAndRejectsBadSave()
        {
            const string slot = "Kaoline.P3.pudding";
            bool hadSave = PlayerPrefs.HasKey(slot);
            string prior = PlayerPrefs.GetString(slot);
            try
            {
                Press("start-run");
                Press("play-day");
                Press("connect-PT101");
                Press("connect-PT104");
                Press("dialog-ok");
                Press("face-LOVE");
                Press("face-PUDDING");
                Press("start-menu");
                Press("save-game");
                Press("dialog-ok");
                Press("start-menu");
                Press("to-title");
                Press("dialog-ok");
                string save = PlayerPrefs.GetString(slot);
                PlayerPrefs.SetString(slot, save.Replace("PUDDING", "INVALID"));
                Press("load-game");
                Assert.That(root.Q("dialog-overlay"), Is.Not.Null);
                Press("dialog-ok");
                PlayerPrefs.SetString(slot, save);
                Press("load-game");
                yield return null;
                Assert.That(root.Q("symbols").childCount, Is.EqualTo(2));
                Press("remove-1");
                Press("remove-0");
                Press("submit-face");
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("40"));
                Press("letter-F101");
                Press("face-ANGRY");
                Press("submit-face");
                yield return null;
                Assert.That(root.Q<Label>("eye-key").text, Is.EqualTo("의심도 5"));
                Assert.That(root.Q("eye-night").style.top.value.value, Is.EqualTo(95).Within(.01));
                Assert.That(root.Q("heart-night").style.top.value.value, Is.EqualTo(20).Within(.01));
                Assert.That(root.Q("heart-day").style.top.value.value, Is.EqualTo(0).Within(.01));
                Assert.That(root.Q(className: "fan-response").parent.ClassListContains("byline"), Is.False);
            }
            finally
            {
                if (hadSave) PlayerPrefs.SetString(slot, prior);
                else PlayerPrefs.DeleteKey(slot);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator DesktopResumesDetailAndMigratesPublishedDay()
        {
            const string slot = "Kaoline.P3.pudding";
            bool hadSave = PlayerPrefs.HasKey(slot);
            string prior = PlayerPrefs.GetString(slot);
            try
            {
                Press("start-run");
                Press("play-day");
                Assert.That(root.Q("detail-PT101"), Is.Null);
                yield return null;
                var author = root.Q("post-PT101").Q("author");
                root.Q<ScrollView>("timeline").ScrollTo(author);
                yield return null;
                var center = author.worldBound.center;
                var target = root.panel.Pick(center);
                Assert.That(root.Q("post-PT101").Contains(target), Is.True);
                var mouse = new Event { type = EventType.MouseDown, button = 0, mousePosition = center };
                using (var down = PointerDownEvent.GetPooled(mouse))
                {
                    down.target = target;
                    target.SendEvent(down);
                }
                yield return null;
                mouse.type = EventType.MouseUp;
                using (var up = PointerUpEvent.GetPooled(mouse))
                {
                    up.target = target;
                    target.SendEvent(up);
                }
                yield return null;
                Assert.That(root.Q<Label>("app-title").text, Is.EqualTo("게시물 상세"));
                SaveAndExit();
                Press("load-game");
                Assert.That(root.Q<Label>("app-title").text, Is.EqualTo("게시물 상세"));
                Press("start-connection");
                Press("connect-PT104");
                Press("dialog-ok");
                Press("submit-face");
                SaveAndExit();
                string saved = PlayerPrefs.GetString(slot);
                string legacy = saved.Replace("\"evening\":true", "\"evening\":false")
                    .Replace("\"page\":\"Letter\"", "\"page\":\"\"");
                Assert.That(legacy, Is.Not.EqualTo(saved));
                PlayerPrefs.SetString(slot, legacy);
                Press("load-game");
                yield return null;
                Assert.That(root.Q("letter-F101"), Is.Not.Null);
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("40"));
            }
            finally
            {
                if (hadSave) PlayerPrefs.SetString(slot, prior);
                else PlayerPrefs.DeleteKey(slot);
                PlayerPrefs.Save();
            }

            void SaveAndExit()
            {
                Press("start-menu");
                Press("save-game");
                Press("dialog-ok");
                Press("start-menu");
                Press("to-title");
                Press("dialog-ok");
            }
        }

        [UnityTest]
        public IEnumerator DesktopRejectsTwoUnrelatedScraps()
        {
            Press("start-run");
            Press("play-day");
            Press("connect-PT102");
            Press("connect-PT103");
            Assert.That(root.Q<Label>(className: "notice-copy").text, Does.Contain("두 글 모두"));
            Press("dialog-ok");
            Press("body-PT101");
            Assert.That(root.Q("attach-post").enabledSelf, Is.False);
            Press("remove-scrap-1");
            Assert.That(root.Q("attach-post").enabledSelf, Is.True);
            Press("back-to-feed");
            Assert.That(root.Q<Button>("connect-PT103").text, Is.EqualTo("선택됨"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator DesktopDayAndNight()
        {
            const string slot = "Kaoline.P3.pudding";
            bool hadSave = PlayerPrefs.HasKey(slot);
            string old = PlayerPrefs.GetString(slot);
#if UNITY_EDITOR
            var panel = Object.FindAnyObjectByType<UIDocument>().panelSettings;
            var original = panel.targetTexture;
            var target = new RenderTexture(960, 720, 24);
            panel.targetTexture = target;
#endif
            try
            {
                yield return Frame("Title");
                Press("start-run");
                yield return Frame("Calendar");
                Assert.That(root.Query(className: "weekday").ToList().Count, Is.EqualTo(7));
                Assert.That(root.Q(className: "day-art"), Is.Null);
                Assert.That(root.Q("title-screen"), Is.Null);
                Assert.That(root.Q("dialog-overlay"), Is.Null);
                Press("back-calendar");
                Press("start-run");
                Press("play-day");
                yield return Frame("Feed");
                var feed = root.Q<ScrollView>("timeline");
                Assert.That(root.Q("feed-tab").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                feed.scrollOffset = new Vector2(0, 200);
                yield return null;
                Assert.That(root.Q("feed-tab").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Press("feed-tab");
                Assert.That(feed.scrollOffset.y, Is.EqualTo(0));
                Press("puzzle-minimize");
                Assert.That(root.Q("puzzle").style.display.value, Is.EqualTo(DisplayStyle.None));
                Press("show-puzzle");
                Press("puzzle-maximize");
                Assert.That(root.Q("puzzle").style.width.value.value, Is.EqualTo(1440));
                Press("puzzle-maximize");
                Press("puzzle-close");
                Press("show-puzzle");
                Assert.That(root.Q("puzzle").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(root.Q("scrap-3").enabledSelf, Is.False);
                Assert.That(root.Q("sns-2").enabledSelf, Is.False);
                Assert.That(root.Q("sns-3").enabledSelf, Is.False);
                Assert.That(root.Q("calendar"), Is.Null);
                Press("maximize");
                Assert.That(root.Q("desktop-frame").ClassListContains("maximized"), Is.True);
                Press("maximize");
                Press("connect-PT101");
                Press("minimize");
                Assert.That(root.Q("puzzle").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Press("puzzle-minimize");
                Assert.That(root.Q("show-puzzle").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Press("show-puzzle");
                Press("sns");
                Assert.That(root.Q("puzzle").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Press("remove-scrap-1");
                Assert.That(root.Q<Label>("puzzle-result").text, Is.EqualTo("0 / 2"));
                Press("connect-PT104");
                Press("connect-PT103");
                yield return Frame("Warning");
                Assert.That(root.Q("dialog-overlay"), Is.Not.Null);
                Press("dialog-ok");
                Assert.That(root.Q<Button>("connect-PT103").text, Is.EqualTo("선택됨"));
                Assert.That(root.Q<Button>("connect-PT104").text, Is.EqualTo("선택됨"));
                Assert.That(root.Q("connect-PT101").enabledSelf, Is.False);
                Press("start-menu");
                Press("save-game");
                Press("dialog-ok");
                Press("start-menu");
                Press("to-title");
                Press("dialog-ok");
                Press("load-game");
                Assert.That(root.Q("connect-PT101").enabledSelf, Is.False);
                Press("remove-scrap-2");
                Assert.That(root.Q("connect-PT101").enabledSelf, Is.True);
                Press("connect-PT101");
                yield return Frame("Trend");
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("0"));
                Press("dialog-ok");
                Press("face-LOVE");
                Press("face-ANGRY");
                Press("face-LOVE");
                Press("remove-0");
                yield return Frame("Draft");
                Assert.That(root.Q<Button>("remove-0").tooltip, Does.Contain("화를 내기"));
                Assert.That(root.Q("quote-PT101"), Is.Null);
                Assert.That(root.Q("symbols").childCount, Is.EqualTo(2));
                for (int i = 2; i < 30; i++) Press("face-LOVE");
                Assert.That(root.Q<Button>("face-LOVE").enabledSelf, Is.False);
                yield return Frame("Full");
                Press("submit-face");
                yield return Frame("NightStart");
                Assert.That(root.Q("published-symbols").childCount, Is.EqualTo(30));
                Assert.That(root.Q("published-body"), Is.Null);
                Assert.That(root.Q("account").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("60"));
                Assert.That(root.Q("open-evening"), Is.Null);
                Press("letter-F105");
                Press("face-LOVE");
                Assert.That(root.Q("conversation-F105").Contains(root.Q("submit-face")), Is.True);
                Assert.That(root.Q(className: "answer-tools").Contains(root.Q("face-LOVE")), Is.True);
                yield return Frame("Inline");
                Press("letter-F103");
                Assert.That(root.Q<Button>("submit-face").enabledSelf, Is.False);
                Press("letter-F105");
                Press("submit-face");
                yield return Frame("FirstAnswer");
                Assert.That(root.Query(className: "history-node").ToList().Count, Is.EqualTo(4));
                var day = root.Q("eye-day");
                using (var enter = PointerEnterEvent.GetPooled())
                {
                    enter.target = day;
                    day.SendEvent(enter);
                }
                Assert.That(root.Q<Label>("history-tip").text, Does.Contain("낮   팔로워 60"));
                var node = root.Q("heart-night");
                using (var click = ClickEvent.GetPooled())
                {
                    click.target = node;
                    node.SendEvent(click);
                }
                Assert.That(root.Q<Label>("history-tip").text, Does.Contain("팔로워 75"));
                Assert.That(root.Q("history-tip").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                yield return Frame("Graph");
                CheckResultInView();
                Press("start-menu");
                Press("save-game");
                Press("dialog-ok");
                Press("start-menu");
                Press("to-title");
                Press("dialog-ok");
                Press("load-game");
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("75"));
                Assert.That(root.Q("face-LOVE").enabledInHierarchy, Is.False);
                foreach (var (id, face) in new[] { ("F103", "LAUGH"), ("F104", "CHEER"), ("F102", "JOIN"), ("F101", "COMFORT") })
                {
                    Press("letter-" + id);
                    Press("face-" + face);
                    if (id == "F103") yield return Frame("Night");
                    Press("submit-face");
                }
                yield return Frame("Finished");
                Assert.That(root.Query(className: "history-node").ToList().Count, Is.EqualTo(4));
                Assert.That(root.Q<Label>("heart-key").text, Is.EqualTo("팔로워 135"));
                CheckResultInView();
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("135"));
                Assert.That(root.Q<Label>("day-summary").text, Does.Contain("135"));
                Press("today");
                yield return Frame("Review");
                Assert.That(root.Q(className: "day-art"), Is.Not.Null);
                Press("back-calendar");
                Press("today");
                Press("play-day");
                Press("dialog-ok");
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("0"));
            }
            finally
            {
                if (hadSave) PlayerPrefs.SetString(slot, old);
                else PlayerPrefs.DeleteKey(slot);
                PlayerPrefs.Save();
#if UNITY_EDITOR
                panel.targetTexture = original;
                Object.Destroy(target);
#endif
            }

            void CheckResultInView()
            {
                var bounds = root.Q<ScrollView>("reader").contentViewport.worldBound;
                Assert.That(bounds.Contains(root.Q("reply-verdict").worldBound.center), Is.True);
            }

            IEnumerator Frame(string name)
            {
                for (int i = 0; i < 6; i++) yield return null;
#if UNITY_EDITOR
                Capture(target, "Desk-" + name);
#endif
            }
        }

#if UNITY_EDITOR
        // Captured via the P3 sharing build's save menu. Never regenerate these from the reader under test.
        private static readonly string[] R0Saves = { "detail", "miss", "draft", "night", "reply" };

        [UnityTest]
        public IEnumerator DesktopLoadsR0Save([ValueSource(nameof(R0Saves))] string sample)
        {
            const string slot = "Kaoline.P3.pudding";
            var path = System.IO.Path.Combine(Application.dataPath, "..", "Docs", "R0", "Saves", sample + ".json");
            var data = System.IO.File.ReadAllText(path);
            bool hadSave = PlayerPrefs.HasKey(slot);
            string prior = PlayerPrefs.GetString(slot);
            try
            {
                // Reopen the title so its Continue button sees the sample even on a clean machine.
                Press("start-run");
                Press("play-day");
                PlayerPrefs.SetString(slot, data);
                Press("start-menu");
                Press("to-title");
                Press("dialog-ok");
                Press("load-game");
                yield return null;
                Assert.That(root.Q("dialog-overlay"), Is.Null, sample);
                switch (sample)
                {
                    case "detail":
                        Assert.That(root.Q<Label>("app-title").text, Is.EqualTo("게시물 상세"));
                        Assert.That(root.Q("start-connection"), Is.Not.Null);
                        break;
                    case "miss":
                        Assert.That(root.Q<Button>("connect-PT103").text, Is.EqualTo("선택됨"));
                        Assert.That(root.Q("connect-PT101").enabledSelf, Is.False);
                        Press("remove-scrap-2");
                        Assert.That(root.Q("connect-PT101").enabledSelf, Is.True);
                        break;
                    case "draft":
                        Assert.That(root.Q("symbols").childCount, Is.EqualTo(2));
                        Press("submit-face");
                        Assert.That(root.Q<Label>("followers").text, Is.EqualTo("60"));
                        break;
                    case "night":
                        Assert.That(root.Q("letter-F101"), Is.Not.Null);
                        Assert.That(root.Q<Label>("followers").text, Is.EqualTo("40"));
                        break;
                    case "reply":
                        Assert.That(root.Q("published-symbols").childCount, Is.EqualTo(30));
                        Assert.That(root.Q<Label>("followers").text, Is.EqualTo("75"));
                        Assert.That(root.Q("face-LOVE").enabledInHierarchy, Is.False);
                        break;
                }
            }
            finally
            {
                if (hadSave) PlayerPrefs.SetString(slot, prior);
                else PlayerPrefs.DeleteKey(slot);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator DesktopFitsViewport()
        {
            var panel = Object.FindAnyObjectByType<UIDocument>().panelSettings;
            var original = panel.targetTexture;
            Press("start-run");
            Press("play-day");
            foreach (var (width, height) in new[] { (800, 600), (960, 600), (1024, 768), (1280, 720), (1920, 1080) })
            {
                var target = new RenderTexture(width, height, 24);
                try
                {
                    panel.targetTexture = target;
                    for (int i = 0; i < 5; i++) yield return null;
                    Capture(target, $"Desktop-{width}x{height}");
                    var rect = root.Q("desktop").worldBound;
                    Assert.That(rect.width / rect.height, Is.EqualTo(4f / 3).Within(0.005));
                    foreach (var name in new[] { "character", "desk-stats", "history", "sns", "scrap-3", "connect-PT104" })
                    {
                        var item = root.Q(name).worldBound;
                        Assert.That(item.width, Is.GreaterThan(0), name);
                        Assert.That(root.worldBound.Contains(item.center), Is.True, name);
                        Assert.That(rect.Contains(item.center), Is.True, name);
                    }
                }
                finally
                {
                    panel.targetTexture = original;
                    Object.Destroy(target);
                }
            }
        }
#endif
    }
}
