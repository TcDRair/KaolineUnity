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
        private IEnumerator EnterEvening()
        {
            Assert.That(root.Q("letter-F101"), Is.Null);
            Assert.That(root.Q("open-evening"), Is.Null);
            var feed = root.Q<ScrollView>("timeline");
            Assert.That(feed.ElementAt(feed.childCount - 1).name, Is.EqualTo("published-post"));
            yield return new WaitForSecondsRealtime(1.1f);
            Assert.That(root.Q<Label>("upload-change").text, Is.EqualTo("팔로워 +" + root.Q<Label>("followers").text));
            Assert.That(feed.contentViewport.worldBound.Overlaps(root.Q("published-post").worldBound), Is.True);
            Press("open-evening");
        }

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
        public IEnumerator TitleOptionsApplyAndReopen()
        {
            var panel = Object.FindAnyObjectByType<UIDocument>().panelSettings;
            var original = panel.referenceResolution;
            var volume = PlayerPrefs.GetFloat(SettingsView.VolumeKey, -1f);
            var wide = PlayerPrefs.GetInt(SettingsView.WideKey, -1);
            try
            {
                Press("title-settings");
                root.Q<SliderInt>("volume").value = 37;
                Press("aspect");
                Press("menu-close");
                yield return null;
                Assert.That(AudioListener.volume, Is.EqualTo(.37f).Within(.001f));
                Assert.That(panel.referenceResolution.x, Is.EqualTo(original.x == 1440 ? 1920 : 1440));
                Assert.That(PlayerPrefs.GetFloat(SettingsView.VolumeKey), Is.EqualTo(.37f).Within(.001f));
                Assert.That(PlayerPrefs.GetInt(SettingsView.WideKey), Is.EqualTo(original.x == 1440 ? 1 : 0));
                Press("title-settings");
                Assert.That(root.Q<SliderInt>("volume").value, Is.EqualTo(37));
                Press("menu-close");
            }
            finally
            {
                if (volume < 0) PlayerPrefs.DeleteKey(SettingsView.VolumeKey);
                else PlayerPrefs.SetFloat(SettingsView.VolumeKey, volume);
                if (wide < 0) PlayerPrefs.DeleteKey(SettingsView.WideKey);
                else PlayerPrefs.SetInt(SettingsView.WideKey, wide);
                SettingsView.Apply(panel);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator MenuResumesThroughCalendarAndResetCanBeCancelled()
        {
            Assert.That(root.Q<Button>("load-game").enabledSelf, Is.False);
            Press("title-settings");
            Assert.That(root.Q("volume"), Is.Not.Null);
            Assert.That(root.Q("aspect"), Is.Not.Null);
            Assert.That(root.Q("save-game"), Is.Null);
            Press("menu-close");
            Press("start-run");
            Press("play-day");
            Press("connect-PT104");
            Press("start-menu");
            Press("continue-game");
            Assert.That(root.Q("stage-screen"), Is.Not.Null);
            Press("play-day");
            Assert.That(root.Q("remove-scrap-1"), Is.Not.Null);
            Press("start-menu");
            Press("new-game");
            var before = PlayerPrefs.GetString(slot);
            Press("play-day");
            Press("dialog-cancel");
            Press("back-calendar");
            Assert.That(PlayerPrefs.GetString(slot), Is.EqualTo(before));
            Press("load-game");
            Assert.That(root.Q("stage-screen"), Is.Not.Null);
            Press("play-day");
            Assert.That(root.Q("remove-scrap-1"), Is.Not.Null);
            yield return null;
        }

        private static StageCatalog RouteCatalog(params int[] changes)
        {
            var catalog = StageCatalog.Load();
            var stages = changes.Select((delta, index) =>
            {
                var stage = StageDefinition.Load();
                if (index > 0) stage.id = "route-day-" + (index + 1);
                stage.day = stage.order = index + 1;
                stage.rewards.upload.suspicion = delta;
                stage.rewards.superReply.suspicion = 0;
                return stage;
            }).ToArray();
            catalog.Initialize(stages);
            return catalog;
        }

        private static void SaveNight(StageCatalog catalog, bool leaveLast = false)
        {
            Assert.That(SaveService.TryReadCalendar(catalog, out _, out var session), Is.True);
            var day = session.Run;
            foreach (var id in day.Stage.trend.clueIds) day.AddScrap(id);
            day.PublishSymbols(new string[0]);
            day.OpenEvening();
            session.Reader.Navigate(Page.Letter);
            foreach (var letter in day.Stage.letters.Take(day.Stage.letters.Length - (leaveLast ? 1 : 0)))
                day.Reply(letter.id, letter.best[0]);
            Assert.That(SaveService.TrySave(session), Is.True);
        }

        private void OpenSavedCalendar(StageCatalog catalog)
        {
            root.Clear();
            new DesktopController(root, Object.FindAnyObjectByType<UIDocument>().panelSettings, catalog).Show();
            Press("load-game");
        }

        [UnityTest]
        public IEnumerator SpecialRouteStartsNextDayAndOnlyIntroducesItselfOnce()
        {
            var catalog = RouteCatalog(49, 1, -1, 1, 0);
            try
            {
                foreach (int day in new[] { 1, 2, 3, 4 })
                {
                    SaveNight(catalog);
                    OpenSavedCalendar(catalog);
                    if (day == 2)
                    {
                        Assert.That(root.Q("route-intro"), Is.Not.Null);
                        Press("scene-next");
                        Press("scene-next");
                        Press("back-calendar");
                        Press("load-game");
                    }
                    Assert.That(root.Q("route-intro"), Is.Null);
                    Press("play-day");
                    Assert.That(root.Q("desktop").ClassListContains("special-route"), Is.EqualTo(day % 2 == 0));
                    yield return null;
                }
                SaveService.ResetProgress(catalog);
                Assert.That(SaveService.SceneSeen(catalog.OnDay(2), NightOutcome.Special), Is.False);
            }
            finally { SaveService.ResetProgress(catalog); }
        }

        private static readonly int[] FinalGoals = { 2300, 2301 };

        [UnityTest]
        public IEnumerator TwentyDaysReplayToFinalRecord([ValueSource(nameof(FinalGoals))] int goal)
        {
            var catalog = RouteCatalog(new int[20]);
            catalog.followerGoal = goal;
            try
            {
                for (int i = 0; i < 20; i++) SaveNight(catalog);
                OpenSavedCalendar(catalog);
                yield return null;
                yield return null;
                string title = goal == 2300 ? "굿 엔딩" : "노멀 엔딩";
                Assert.That(root.Q<Label>("night-title").text, Is.EqualTo(title));
                Assert.That(root.Q("reply-verdict"), Is.Not.Null);
                Assert.That(root.Q("desktop").worldBound.Contains(root.Q("scene-next").worldBound.center), Is.True);
                Press("scene-next");
                Assert.That(root.Q<Label>("ending-record").text, Is.EqualTo(title));
                Assert.That(root.Query(className: "day-thumb").ToList().Count, Is.EqualTo(20));
                Assert.That(root.Q("play-day").enabledSelf, Is.False);
                Press("day-1");
                Assert.That(root.Q("ending-record"), Is.Null);
                Press("day-20");
                Assert.That(root.Q<Label>(className: "stat-copy").text, Does.Contain("2185 → 2300"));
            }
            finally { SaveService.ResetProgress(catalog); }
        }

        [UnityTest]
        public IEnumerator BadEndingStopsTheCalendarAndKeepsTheLastRecord()
        {
            var catalog = RouteCatalog(100, 0);
            try
            {
                SaveNight(catalog, true);
                OpenSavedCalendar(catalog);
                Press("play-day");
                var last = catalog.Default.letters.Last();
                Press("letter-" + last.id);
                Press("face-" + last.best[0]);
                Press("submit-face");
                yield return null;
                Assert.That(root.Q<Label>("night-title").text, Is.EqualTo("배드 엔딩"));
                Press("scene-next");
                Assert.That(root.Q("day-2"), Is.Null);
                Assert.That(root.Q("play-day").enabledSelf, Is.False);
                Press("back-calendar");
                Press("load-game");
                Assert.That(root.Q("ending-screen"), Is.Null);
                Assert.That(root.Q<Label>("ending-record").text, Is.EqualTo("배드 엔딩"));
            }
            finally { SaveService.ResetProgress(catalog); }
        }

        [UnityTest]
        public IEnumerator ReviewingYesterdayKeepsTodaysProgress()
        {
            var catalog = StageCatalog.Load();
            var first = catalog.Default;
            var second = StageDefinition.Load();
            second.id = "calendar-day-two";
            second.day = 2;
            second.order++;
            catalog.Initialize(new[] { first, second });
            try
            {
                var yesterday = new GameSession(first);
                foreach (var id in first.trend.clueIds) yesterday.Run.AddScrap(id);
                yesterday.Run.PublishSymbols(new[] { "LOVE" });
                yesterday.Run.OpenEvening();
                foreach (var letter in first.letters) yesterday.Run.Reply(letter.id, letter.best[0]);
                Assert.That(SaveService.TrySave(yesterday), Is.True);
                Assert.That(SaveService.TryReadCalendar(catalog, out var history, out var today), Is.True);
                Assert.That(history.Count, Is.EqualTo(1));
                Assert.That(today.Run.Stage, Is.SameAs(second));
                today.Run.AddScrap("PT104");
                Assert.That(SaveService.TrySave(today), Is.True);
                var key = SaveService.SlotFor(second);
                var before = PlayerPrefs.GetString(key);
                root.Clear();
                new DesktopController(root, Object.FindAnyObjectByType<UIDocument>().panelSettings, catalog).Show();
                Press("load-game");
                Press("day-1");
                Assert.That(root.Q("play-day").enabledSelf, Is.False);
                Assert.That(root.Q(className: "day-art"), Is.Not.Null);
                Assert.That(root.Q<Label>(className: "stat-copy").text, Does.Contain($"0 → {yesterday.Run.Followers}"));
                Press("day-2");
                Assert.That(root.Q("play-day").enabledSelf, Is.True);
                Assert.That(root.Q<Label>(className: "stat-copy").text,
                    Is.EqualTo($"팔로워   {yesterday.Run.Followers}"));
                Press("play-day");
                Assert.That(root.Q("remove-scrap-1"), Is.Not.Null);
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo(yesterday.Run.Followers.ToString()));
                Assert.That(PlayerPrefs.GetString(key), Is.EqualTo(before));
                yield return null;
            }
            finally { SaveService.ResetProgress(catalog); }
        }

        [UnityTest]
        public IEnumerator MissingEarlierDayDoesNotOfferABlankRun()
        {
            var catalog = RouteCatalog(0, 0);
            try
            {
                var later = new GameSession(catalog.OnDay(2));
                later.Run.AddScrap("PT104");
                Assert.That(SaveService.TrySave(later), Is.True);
                var key = SaveService.SlotFor(later.Run.Stage);
                var original = PlayerPrefs.GetString(key);
                OpenSavedCalendar(catalog);
                Assert.That(root.Q("stage-screen"), Is.Null);
                Assert.That(root.Q<Label>(className: "notice-copy").text, Does.Contain("기록"));
                Press("dialog-ok");
                Press("start-run");
                Press("play-day");
                Press("dialog-cancel");
                Assert.That(PlayerPrefs.GetString(key), Is.EqualTo(original));
                Assert.That(SaveService.HasSave(catalog.Default), Is.False);
                yield return null;
            }
            finally { SaveService.ResetProgress(catalog); }
        }

        private static readonly string[] CountUpExits = { "to-title", "continue-game", "new-game" };

        [UnityTest]
        public IEnumerator LeavingDuringCountUpRestoresPublishedDay([ValueSource(nameof(CountUpExits))] string exit)
        {
            Press("start-run");
            Press("play-day");
            Press("connect-PT104");
            Press("connect-PT101");
            Press("dialog-ok");
            Press("submit-face");
            Assert.That(root.Q("open-evening"), Is.Null);
            var oldFrame = root.Q("desktop-frame");
            Press("start-menu");
            Press(exit);
            if (exit == "to-title") Press("dialog-ok");
            Assert.That(oldFrame.panel, Is.Null);
            yield return new WaitForSecondsRealtime(1f);
            Assert.That(root.Q("open-evening"), Is.Null);
            if (exit == "new-game") Press("back-calendar");
            if (exit != "continue-game") Press("load-game");
            Press("play-day");
            Assert.That(root.Q("open-evening"), Is.Not.Null);
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("40"));
            Assert.That(root.Q("letter-F101"), Is.Null);
        }

        [UnityTest]
        public IEnumerator CancellingExitPreservesUnsavedScraps()
        {
            int quitRequests = 0;
            root.Clear();
            var panel = Object.FindAnyObjectByType<UIDocument>().panelSettings;
            new DesktopController(root, panel, StageCatalog.Load(), () => quitRequests++).Show();
            Press("start-run");
            Press("play-day");
            Press("connect-PT104");
            foreach (var action in new[] { "to-title", "quit-game" })
            {
                Press("start-menu");
                Press(action);
                Assert.That(root.Q<Label>(className: "notice-copy").text, Does.Contain("저장하지 않은 진행"));
                Press("dialog-cancel");
                Assert.That(root.Q("remove-scrap-1").enabledInHierarchy, Is.True);
                Assert.That(quitRequests, Is.Zero);
            }
            Press("start-menu");
            Press("quit-game");
            Assert.That(quitRequests, Is.Zero);
            Press("dialog-ok");
            Assert.That(quitRequests, Is.EqualTo(1));
            Press("start-menu");
            Press("to-title");
            Press("dialog-ok");
            Assert.That(root.Q("title-screen"), Is.Not.Null);
            yield return null;
        }

        [Test]
        public void FanResponsesFollowStageDataInBothLayouts()
        {
            var stage = StageDefinition.Load();
            var art = new StageArt();
            foreach (var letter in stage.letters)
            {
                var miss = stage.faces.First(f => !f.emoji && !letter.best.Contains(f.id) && !letter.good.Contains(f.id));
                foreach (var (face, reaction) in new[] { (letter.best[0], letter.superReaction),
                    (letter.good[0], letter.goodReaction), (miss.id, letter.wrongReaction) })
                {
                    var run = new StageRun(stage);
                    foreach (var id in stage.trend.clueIds) run.AddScrap(id);
                    run.PublishSymbols(new string[0]);
                    run.OpenEvening();
                    run.Reply(letter.id, face);
                    foreach (bool desktop in new[] { true, false })
                    {
                        var view = new PostView(run, art, desktop, null).ReactionView(letter);
                        Assert.That(view.Q<Label>(className: "fan-response").text,
                            Is.EqualTo(desktop ? reaction.desktopText : reaction.text), letter.id);
                    }
                }
            }
        }

#if UNITY_EDITOR
        private static readonly int[] WireflowWidths = { 960, 1440 };

        [UnityTest]
        public IEnumerator CalendarAndFeedGeometry([ValueSource(nameof(WireflowWidths))] int width)
        {
            var panel = Object.FindAnyObjectByType<UIDocument>().panelSettings;
            var original = panel.targetTexture;
            var target = new RenderTexture(width, width * 3 / 4, 24);
            IEnumerator Frame(string name)
            {
                for (int i = 0; i < 6; i++) yield return null;
                Capture(target, $"Wireflow-{width}-{name}");
            }
            try
            {
                panel.targetTexture = target;
                Press("start-run");
                yield return Frame("Calendar");
                var week = root.Q(className: "weekdays");
                var days = root.Q(className: "days");
                for (int i = 0; i < 7; i++)
                    Assert.That(week.ElementAt(i).worldBound.center.x,
                        Is.EqualTo(days.ElementAt(i).worldBound.center.x).Within(1f), $"weekday {i}");
                Press("play-day");
                yield return Frame("Day");
                var feedHeight = root.Q<ScrollView>("timeline").contentViewport.worldBound.height;
                Assert.That(root.Q("connect-PT104").resolvedStyle.backgroundColor.a, Is.GreaterThan(0));
                Assert.That(root.Q("puzzle").worldBound.Overlaps(root.Q("app").worldBound), Is.False);
                Assert.That(root.Q<ScrollView>("scrap-slots").verticalScroller.highValue, Is.LessThanOrEqualTo(0));
                Press("connect-PT104");
                Press("connect-PT101");
                Press("dialog-ok");
                for (int i = 0; i < 4; i++) Press("face-LOVE");
                Press("submit-face");
                yield return new WaitForSecondsRealtime(1.1f);
                yield return Frame("Published");
                Assert.That(root.Q("dialog-overlay").Contains(root.Q("open-evening")), Is.True);
                Press("view-feed");
                Assert.That(root.Q("dialog-overlay"), Is.Null);
                yield return Frame("FeedAfterUpload");
                Assert.That(root.Q("published-post").ClassListContains("social-post"), Is.True);
                var card = root.Q("published-post");
                Assert.That(card.resolvedStyle.backgroundColor, Is.Not.EqualTo(root.Q("post-PT104").resolvedStyle.backgroundColor));
                var top = root.Q("feed-tab");
                Assert.That(top.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(card.Q(className: "photo").worldBound.Overlaps(top.worldBound), Is.False);
                foreach (var icon in card.Query(className: "reaction-icon").ToList())
                    Assert.That(icon.worldBound.Overlaps(top.worldBound), Is.False);
                var viewport = root.Q<ScrollView>("timeline").contentViewport.worldBound;
                Assert.That(viewport.height, Is.EqualTo(feedHeight).Within(1f));
                Assert.That(viewport.Contains(card.worldBound.center), Is.True);
                Press("open-evening");
                yield return Frame("Evening");
                Assert.That(root.Q("feed-tab").parent.resolvedStyle.position, Is.EqualTo(Position.Absolute));
                Press("letter-F101");
                Press("face-ANGRY");
                Press("submit-face");
                yield return Frame("Reaction");
                Assert.That(root.Q<Label>(className: "fan-response").text,
                    Is.EqualTo(StageDefinition.Load().FindLetter("F101").wrongReaction.desktopText));
            }
            finally
            {
                panel.targetTexture = original;
                Object.Destroy(target);
            }
        }
#endif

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
            Press("game-settings");
            Press("reset-windows");
            yield return null;
            Assert.That(profile.layout, Is.EqualTo(original));
            Assert.That(app.enabledInHierarchy, Is.True);
        }

        [UnityTest]
        public IEnumerator DesktopRestoresWindowsAndPreservesDraft()
        {
            Press("start-run");
            Press("play-day");
            yield return null;
            yield return null;
            Assert.That(root.Q("puzzle").worldBound.Overlaps(root.Q("app").worldBound), Is.False);
            Assert.That(root.Q("scrap-help"), Is.Null);
            Assert.That(root.Q("suspicion"), Is.Null);
            Assert.That(root.Q("connect-PT104").parent, Is.SameAs(root.Q("post-PT104").Q("time").parent));
            Assert.That(root.Q("followers-ratio"), Is.Null);
            Assert.That(root.Q<Label>("suspicion-ratio").text, Is.EqualTo("0%"));
            foreach (var id in new[] { "profile", "status" })
            {
                Press(id + "-close-window");
                Assert.That(root.Q(id).style.display.value, Is.EqualTo(DisplayStyle.None));
                Press("show-" + id);
                Assert.That(root.Q(id).style.display.value, Is.EqualTo(DisplayStyle.Flex));
            }
            Press("connect-PT104");
            Press("connect-PT101");
            Press("dialog-ok");
            Press("face-LOVE");
            Press("editor-minimize");
            Press("sns");
            Press("show-editor");
            Assert.That(root.Q("symbols").childCount, Is.EqualTo(1));
            Assert.That(root.Q("editor").style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(root.Q("app").style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }

        [UnityTest]
        public IEnumerator DesktopUsesConfiguredGoalWithoutShowingThresholds()
        {
            var catalog = StageCatalog.Load();
            catalog.followerGoal = 200;
            root.Clear();
            new DesktopController(root, Object.FindAnyObjectByType<UIDocument>().panelSettings, catalog).Show();
            Press("start-run");
            Press("play-day");
            Press("connect-PT104");
            Press("connect-PT101");
            Press("dialog-ok");
            Press("submit-face");
            yield return null;
            yield return null;
            var ratio = root.Q<Label>("followers-ratio");
            Assert.That(ratio.text, Is.EqualTo("20%"));
            Assert.That(root.Q("status").worldBound.Contains(ratio.worldBound.center), Is.True);
            Assert.That(root.Q("heart-day").style.top.value.value, Is.EqualTo(80).Within(.01));
            Assert.That(root.Q("taskbar").worldBound.Contains(root.Q("sns").worldBound.center), Is.True);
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
            Assert.That(root.Q("scrap-help"), Is.Null);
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
            var editor = root.Q("editor");
            Assert.That(editor.Q("resize"), Is.Null);
            Assert.That(app.layout, Is.EqualTo(resized));
            yield return DragWindow(root.Q("editor-bar"), new Vector2(-100, 0));
            var draft = editor.layout;
            Assert.That(draft.x, Is.EqualTo(208).Within(1));
            Press("back-to-feed");
            yield return null;
            Assert.That(app.layout, Is.EqualTo(resized));
            Press("open-draft");
            yield return null;
            Assert.That(editor.layout, Is.EqualTo(draft));
            Press("submit-face");
            yield return EnterEvening();
            yield return null;
            Assert.That(editor.layout.x, Is.EqualTo(308).Within(1));
            Assert.That(app.layout, Is.EqualTo(resized));
        }

        [UnityTest]
        public IEnumerator DesktopRestoresDraftAndRejectsBadSave()
        {
            Press("start-run");
            Press("play-day");
            Press("connect-PT101");
            Press("connect-PT104");
            Press("dialog-ok");
            Press("face-LOVE");
            Press("face-PUDDING");
            Press("start-menu");
            Press("game-settings");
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
            Press("play-day");
            yield return null;
            Assert.That(root.Q("symbols").childCount, Is.EqualTo(2));
            Press("remove-1");
            Press("remove-0");
            Press("submit-face");
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("40"));
            yield return EnterEvening();
            Press("letter-F101");
            Press("face-ANGRY");
            Press("submit-face");
            yield return null;
            Assert.That(root.Q<Label>("eye-key").text, Is.EqualTo("의심도 5"));
            Assert.That(root.Q<Label>("suspicion-ratio").text, Is.EqualTo("5%"));
            Assert.That(root.Q("eye-night").style.top.value.value, Is.EqualTo(95).Within(.01));
            Assert.That(root.Q("heart-night").style.top.value.value, Is.EqualTo(20).Within(.01));
            Assert.That(root.Q("heart-day").style.top.value.value, Is.EqualTo(0).Within(.01));
            Assert.That(root.Q(className: "fan-response").parent.ClassListContains("byline"), Is.False);
        }

        [UnityTest]
        public IEnumerator DesktopResumesDetailAndWaitsForManualEvening()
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
            Press("play-day");
            Assert.That(root.Q<Label>("app-title").text, Is.EqualTo("게시물 상세"));
            Press("start-connection");
            Press("connect-PT104");
            Press("dialog-ok");
            Press("submit-face");
            Press("start-menu");
            Press("to-title");
            Press("dialog-ok");
            Press("load-game");
            Press("play-day");
            yield return null;
            Assert.That(root.Q("letter-F101"), Is.Null);
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("40"));
            Press("published-detail");
            Assert.That(root.Q("view-thread"), Is.Null);
            Press("back-to-feed");
            Press("open-evening");
            Assert.That(SaveService.TryLoad(StageDefinition.Load(), out var loaded), Is.True);
            Assert.That(loaded.Run.IsEvening, Is.True);
            Assert.That(root.Q("letter-F101"), Is.Not.Null);
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("40"));

            void SaveAndExit()
            {
                Press("start-menu");
                Press("game-settings");
                Press("save-game");
                Press("dialog-ok");
                Press("start-menu");
                Press("to-title");
                Press("dialog-ok");
            }
        }

        private static readonly int[] ClueCounts = { 1, 3, 6 };

        [UnityTest]
        public IEnumerator DesktopUsesStageClues([ValueSource(nameof(ClueCounts))] int count)
        {
            var catalog = StageCatalog.Load();
            var stage = catalog.Default;
            stage.trend.clueIds = stage.posts.Take(count).Select(p => p.id).ToArray();
            catalog.Initialize(catalog.Stages);
            root.Clear();
            new DesktopController(root, Object.FindAnyObjectByType<UIDocument>().panelSettings, catalog).Show();
            Assert.That(root.Q("comparison-mode"), Is.Null);
            Press("start-run");
            Press("play-day");
            yield return null;
            Assert.That(root.Query(className: "scrap-slot").ToList().Count, Is.EqualTo(count));
            Assert.That(root.Q<Label>("puzzle-result").text, Is.EqualTo($"0 / {count}"));
            foreach (var id in stage.trend.clueIds.Reverse()) Press("connect-" + id);
            Assert.That(root.Q("dialog-ok"), Is.Not.Null);
            Press("dialog-ok");
            Assert.That(root.Q("submit-face"), Is.Not.Null);
            Press("back-to-feed");
            for (int i = 0; i < 4; i++) yield return null;
            var slots = root.Q<ScrollView>("scrap-slots");
            Assert.That(slots.verticalScroller.resolvedStyle.display == DisplayStyle.Flex, Is.EqualTo(count > 3),
                $"range={slots.verticalScroller.highValue}, content={slots.contentContainer.layout.height}, viewport={slots.contentViewport.layout.height}, slot={slots.ElementAt(0).layout.height}, window={root.Q("puzzle").layout.height}");
            Assert.That(slots.contentViewport.worldBound.Overlaps(root.Q("scrap-" + count).worldBound), Is.True);
            int remove = count == 1 ? 1 : 2;
            Press("remove-scrap-" + remove);
            Assert.That(root.Q<Label>("puzzle-result").text, Is.EqualTo($"{count - 1} / {count}"));
            Assert.That(root.Q("remove-scrap-" + count), Is.Null);
            var removed = stage.trend.clueIds[count - remove];
            Assert.That(root.Q("connect-" + removed).enabledSelf, Is.True);
            Press("connect-" + removed);
            Press("dialog-ok");
            Assert.That(root.Q("submit-face"), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator DesktopRejectsTwoUnrelatedScraps()
        {
            Press("start-run");
            Press("play-day");
            Press("connect-PT102");
            Press("connect-PT103");
            Assert.That(root.Q<Label>(className: "notice-copy").text, Does.Contain("관련된 글이 없어요"));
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
                Assert.That(root.Q("puzzle-maximize"), Is.Null);
                Press("puzzle-close");
                Press("show-puzzle");
                Assert.That(root.Q("puzzle").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(root.Q("scrap-3"), Is.Null);
                Assert.That(root.Q("sns-2"), Is.Null);
                Assert.That(root.Q("sns-3"), Is.Null);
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
                Press("game-settings");
                Press("save-game");
                Press("dialog-ok");
                Press("start-menu");
                Press("to-title");
                Press("dialog-ok");
                Press("load-game");
                Press("play-day");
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
                yield return EnterEvening();
                yield return Frame("NightStart");
                Assert.That(root.Q("published-symbols").childCount, Is.EqualTo(30));
                Assert.That(root.Q("published-body"), Is.Null);
                Assert.That(root.Q("account").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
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
                Assert.That(node.childCount, Is.Zero);
                Assert.That(root.Q("history-tip").worldBound.Overlaps(root.Q(className: "legend").worldBound), Is.False);
                Assert.That(root.Q("history-tip").worldBound.yMax, Is.LessThan(node.worldBound.center.y));
                CheckResultInView();
                Press("start-menu");
                Press("game-settings");
                Press("save-game");
                Press("dialog-ok");
                Press("start-menu");
                Press("to-title");
                Press("dialog-ok");
                Press("load-game");
                Press("play-day");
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
                Assert.That(root.Q(className: "answer-tools").Contains(root.Q("today")), Is.True);
                Assert.That(root.Q<Label>("day-summary").text, Does.Contain("135"));
                var buttonPosition = root.Q("today").worldBound.center;
                Press("letter-F105");
                yield return Frame("Reopened");
                Assert.That(root.Q("today").worldBound.center, Is.EqualTo(buttonPosition));
                Assert.That(root.Query<Button>("today").ToList().Count, Is.EqualTo(1));
                Press("today");
                yield return Frame("Review");
                Assert.That(root.Q(className: "day-art"), Is.Not.Null);
                Assert.That(root.Q("play-day").enabledSelf, Is.False);
                Assert.That(root.Q(className: "day-thumb"), Is.Not.Null);
                Press("back-calendar");
                Press("load-game");
                Assert.That(root.Q(className: "day-art"), Is.Not.Null);
                Press("back-calendar");
                Press("start-run");
                Press("play-day");
                Press("dialog-ok");
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("0"));
            }
            finally
            {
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

        [Test]
        public void RejectsR0Save([ValueSource(nameof(R0Saves))] string sample)
        {
            var path = System.IO.Path.Combine(Application.dataPath, "..", "Docs", "R0", "Saves", sample + ".json");
            Assert.That(SaveService.TryDecode(System.IO.File.ReadAllText(path), StageDefinition.Load(), out _), Is.False);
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
                    foreach (var name in new[] { "character", "desk-stats", "history", "sns", "scrap-2", "connect-PT104" })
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
