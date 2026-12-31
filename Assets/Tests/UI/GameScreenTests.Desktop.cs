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
        [UnityTest]
        public IEnumerator CalendarResolvesEveryCompletedUploadFromItsOwnDay()
        {
            var catalog = StageCatalog.Load();
            var history = new System.Collections.Generic.List<StageRun>();
            for (int day = 1; day <= 8; day++)
            {
                var stage = catalog.OnDay(day);
                var run = new StageRun(stage, history.LastOrDefault());
                foreach (var post in stage.posts) run.Witness(post);
                foreach (var id in stage.trend.clueIds) run.AddScrap(id);
                Assert.That(run.PublishSymbols(new[] { stage.trend.accepted.First() }), Is.True);
                Assert.That(run.OpenEvening(), Is.True);
                foreach (var letter in stage.letters)
                {
                    run.Witness(letter);
                    run.Reply(letter.id, letter.best[0]);
                }
                Assert.That(run.Complete, Is.True);
                history.Add(run);
            }

            var art = new StageArt();
            art.Bind(history.Last().Stage);
            CalendarView.Show(root.Q("desktop"), art, catalog, history, null, () => { }, () => { });
            yield return null;
            foreach (var run in history)
            {
                string id = "day-" + run.Stage.day;
                var expected = run.Stage.ResolveArt("Media/" + run.Upload.Media);
                Assert.That(expected, Is.Not.Null, id);
                Assert.That(root.Q(id).Q<Image>(className: "day-thumb").image, Is.SameAs(expected), id);
                Press(id);
                Assert.That(root.Q<Image>(className: "day-art").image, Is.SameAs(expected), id);
                Assert.That(root.Q<Image>(className: "mini-symbol").image, Is.Not.Null, id);
            }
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
        public IEnumerator TitleOptionsApplyAndReopen()
        {
            var panel = Object.FindAnyObjectByType<GameController>().Document.panelSettings;
            var original = Screen.fullScreen;
            var music = PlayerPrefs.GetFloat(SettingsView.MusicKey, -1f);
            var source = new GameObject("Music test", typeof(MusicChannel));
            var audio = source.GetComponent<AudioSource>();
            var volume = PlayerPrefs.GetFloat(SettingsView.VolumeKey, -1f);
            var fullscreen = PlayerPrefs.GetInt(SettingsView.FullscreenKey, -1);
            try
            {
                Press("title-settings");
                root.Q<SliderInt>("music-volume").value = 62;
                root.Q<SliderInt>("volume").value = 37;
                Assert.That(audio.ignoreListenerVolume, Is.True);
                Assert.That(audio.volume, Is.EqualTo(.62f).Within(.001f));
                var wasOn = root.Q("fullscreen").ClassListContains("art-ToggleOn");
                Press("fullscreen");
                Press("menu-close");
                yield return null;
                Assert.That(AudioListener.volume, Is.EqualTo(.37f).Within(.001f));
                Assert.That(panel.referenceResolution, Is.EqualTo(new Vector2Int(1440, 1080)));
                Assert.That(panel.scaleMode, Is.EqualTo(PanelScaleMode.ScaleWithScreenSize));
                Assert.That(panel.screenMatchMode, Is.EqualTo(PanelScreenMatchMode.Expand));
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                if (!wasOn)
                {
                    for (int i = 0; i < 12 && !Screen.fullScreen; i++) yield return null;
                    Assert.That(Screen.fullScreen, Is.True);
                    Assert.That(Screen.width, Is.EqualTo(Screen.mainWindowDisplayInfo.width));
                    Assert.That(Screen.height, Is.EqualTo(Screen.mainWindowDisplayInfo.height));
                }
#endif
                Assert.That(PlayerPrefs.GetFloat(SettingsView.VolumeKey), Is.EqualTo(.37f).Within(.001f));
                Assert.That(PlayerPrefs.GetInt(SettingsView.FullscreenKey), Is.EqualTo(wasOn ? 0 : 1));
                Press("title-settings");
                Assert.That(root.Q<SliderInt>("volume").value, Is.EqualTo(37));
                Press("menu-close");
            }
            finally
            {
                Object.Destroy(source);
                if (music < 0) PlayerPrefs.DeleteKey(SettingsView.MusicKey);
                else PlayerPrefs.SetFloat(SettingsView.MusicKey, music);
                if (volume < 0) PlayerPrefs.DeleteKey(SettingsView.VolumeKey);
                else PlayerPrefs.SetFloat(SettingsView.VolumeKey, volume);
                if (fullscreen < 0) PlayerPrefs.DeleteKey(SettingsView.FullscreenKey);
                else PlayerPrefs.SetInt(SettingsView.FullscreenKey, fullscreen);
                SettingsView.Apply(panel);
                Screen.fullScreen = original;
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator MenuResumesThroughCalendarAndResetCanBeCancelled()
        {
            Assert.That(root.Q<Button>("load-game").enabledSelf, Is.False);
            Assert.That(root.Q("load-game").tooltip, Is.Null.Or.Empty);
            Press("title-settings");
            Assert.That(root.Q("volume"), Is.Not.Null);
            Assert.That(root.Q("fullscreen"), Is.Not.Null);
            Assert.That(root.Q("save-game"), Is.Null);
            Press("menu-close");
            ReturningPlayer();
            Press("play-day");
            yield return null;
            yield return null;
            Press("connect-photo1");
            Press("start-menu");
            Press("to-title");
            Press("load-game");
            Assert.That(root.Q("stage-screen"), Is.Not.Null);
            Press("play-day");
            Assert.That(root.Q("remove-scrap-1"), Is.Not.Null);
            Press("start-menu");
            Press("to-title");
            ReturningPlayer();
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
            var game = Object.FindAnyObjectByType<GameController>();
            var desktop = new DesktopController(root, game.Document.panelSettings, catalog);
            desktop.BindSound(game.GetComponent<SoundController>());
            desktop.Show();
            Press("load-game");
        }

        [UnityTest]
        public IEnumerator CalendarShowsSuspicionSpritesAtThresholds()
        {
            var catalog = RouteCatalog(30, 40, 0);
            var panel = Object.FindAnyObjectByType<GameController>().Document.panelSettings;
            var original = panel.targetTexture;
            var target = new RenderTexture(1440, 1080, 24);
            panel.targetTexture = target;
            try
            {
                SaveNight(catalog);
                SaveNight(catalog);
                Assert.That(SaveService.TryReadCalendar(catalog, out var history, out var session), Is.True);
                var art = new StageArt();
                art.Bind(history.Last().Stage);
                CalendarView.Show(root.Q("desktop"), art, catalog, history, session.Run, () => { }, () => { });
                foreach (var (day, sprite) in new[] { (1, "Watching"), (2, "Alert") })
                {
                    Press("day-" + day);
                    yield return null;
                    yield return null;
                    var eye = root.Q(className: "art-" + sprite);
                    Assert.That(eye, Is.Not.Null);
                    Assert.That(eye.resolvedStyle.backgroundImage.texture?.name, Is.EqualTo(sprite));
#if UNITY_EDITOR
                    yield return null;
                    Capture(target, "Review-" + sprite);
#endif
                }
            }
            finally
            {
                panel.targetTexture = original;
                target.Release();
                Object.Destroy(target);
                SaveService.ResetProgress(catalog);
            }
        }

        [UnityTest]
        public IEnumerator FirstSpecialSceneWaitsForSummaryArrow()
        {
            var catalog = RouteCatalog(50, 0);
            try
            {
                SaveNight(catalog, true);
                OpenSavedCalendar(catalog);
                Press("play-day");
                var letter = catalog.Default.letters.Last();
                Press("letter-" + letter.id);
                Press("face-" + letter.best[0]);
                Press("submit-face");
                Assert.That(root.Q("route-intro"), Is.Null);
                Press("today");
                yield return null;
                Assert.That(root.Q("route-intro"), Is.Null);
                Assert.That(root.Q("desktop-frame").enabledInHierarchy, Is.False);
                Press("summary-next");
                Assert.That(root.Q("route-intro"), Is.Not.Null);
                Assert.That(Object.FindAnyObjectByType<SoundController>().Track, Is.EqualTo(Bgm.NightSpecial));
            }
            finally { SaveService.ResetProgress(catalog); }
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
                    Assert.That(Object.FindAnyObjectByType<SoundController>().Track,
                        Is.EqualTo(day % 2 == 0 ? Bgm.DaySpecial : Bgm.DayNormal));
                    yield return null;
                }
                SaveService.ResetProgress(catalog);
                Assert.That(SaveService.SceneSeen(catalog.OnDay(2), NightOutcome.Special), Is.False);
            }
            finally { SaveService.ResetProgress(catalog); }
        }

        private static void AssertDigits(SpriteNumber number, string expected)
        {
            Assert.That(number.childCount, Is.EqualTo(expected.Length));
            for (int i = 0; i < expected.Length; i++)
            {
                var key = expected[i] == ',' ? "Comma" : expected[i].ToString();
                Assert.That(number.ElementAt(i).ClassListContains("art-Digits-" + key), Is.True, expected);
            }
        }

        // Each repeated rabbit day awards 40 for posting and 15 for its one best reply.
        private static readonly int[] FinalGoals = { 1100, 1101 };

        [UnityTest]
        public IEnumerator TwentyDaysReplayToFinalRecord([ValueSource(nameof(FinalGoals))] int goal)
        {
            var catalog = RouteCatalog(new int[20]);
            catalog.followerGoal = goal;
            try
            {
                for (int i = 0; i < 20; i++) SaveNight(catalog);
                Assert.That(SaveService.TryReadCalendar(catalog, out var history, out _), Is.True);
                var all = StatusView.FollowerValues(history, null);
                Assert.That(all, Is.EqualTo(history.SelectMany(day => new[] { day.UploadChange.Followers, day.Followers }).Prepend(0)));
                Assert.That(all.Count, Is.EqualTo(41));
                var recent = StatusView.FollowerValues(history.Take(19).ToList(), history[19]);
                Assert.That(recent, Is.EqualTo(all.Skip(35)));
                OpenSavedCalendar(catalog);
                yield return null;
                yield return null;
                string title = goal == 1100 ? "굿 엔딩" : "노멀 엔딩";
                Assert.That(root.Q<Label>("night-title").text, Is.EqualTo(title));
                Assert.That(root.Q("reply-verdict"), Is.Not.Null);
                Assert.That(root.Q("desktop").worldBound.Contains(root.Q("scene-next").worldBound.center), Is.True);
                Press("scene-next");
                Assert.That(root.Q("calendar-memory").tooltip, Is.EqualTo(title));
                Assert.That(root.Query(className: "day-thumb").ToList().Count, Is.EqualTo(20));
                Assert.That(root.Q("play-day").enabledSelf, Is.False);
                Press("day-1");
                Assert.That(root.Q("calendar-memory").tooltip, Is.Null.Or.Empty);
                Press("day-20");
                var totals = root.Q(className: "calendar-stat").Query<SpriteNumber>().ToList();
                Assert.That(totals.Count, Is.EqualTo(2));
                AssertDigits(totals[0], "1,045");
                AssertDigits(totals[1], "1,100");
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
                Assert.That(root.Q("ending-screen"), Is.Null);
                Press("today");
                Assert.That(root.Q("summary-next"), Is.Null);
                yield return null;
                Assert.That(root.Q<Label>("night-title").text, Is.EqualTo("배드 엔딩"));
                Assert.That(Object.FindAnyObjectByType<SoundController>().Track, Is.EqualTo(Bgm.Ending));
                Press("scene-next");
                Assert.That(root.Q("day-2"), Is.Null);
                Assert.That(root.Q("play-day").enabledSelf, Is.False);
                Press("back-calendar");
                Press("load-game");
                Assert.That(root.Q("ending-screen"), Is.Null);
                Assert.That(root.Q("calendar-memory").tooltip, Is.EqualTo("배드 엔딩"));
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
                yesterday.Run.PublishSymbols(new[] { "HAPPY" });
                yesterday.Run.OpenEvening();
                foreach (var letter in first.letters) yesterday.Run.Reply(letter.id, letter.best[0]);
                Assert.That(SaveService.TrySave(yesterday), Is.True);
                Assert.That(SaveService.TryReadCalendar(catalog, out var history, out var today), Is.True);
                Assert.That(history.Count, Is.EqualTo(1));
                Assert.That(today.Run.Stage, Is.SameAs(second));
                today.Run.AddScrap("photo1");
                Assert.That(SaveService.TrySave(today), Is.True);
                var key = SaveService.SlotFor(second);
                var before = PlayerPrefs.GetString(key);
                root.Clear();
                new DesktopController(root, Object.FindAnyObjectByType<GameController>().Document.panelSettings, catalog).Show();
                Press("load-game");
                Press("day-1");
                Assert.That(root.Q("play-day").enabledSelf, Is.True);
                AssertDigits(root.Q<SpriteNumber>("play-date"), "2");
                Assert.That(root.Q(className: "day-art"), Is.Not.Null);
                AssertDigits(root.Q(className: "calendar-stat").Query<SpriteNumber>().ToList()[1], yesterday.Run.Followers.ToString());
                Press("day-2");
                Assert.That(root.Q("play-day").enabledSelf, Is.True);
                AssertDigits(root.Q(className: "calendar-stat").Q<SpriteNumber>(), yesterday.Run.Followers.ToString());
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
                later.Run.AddScrap("photo1");
                Assert.That(SaveService.TrySave(later), Is.True);
                var key = SaveService.SlotFor(later.Run.Stage);
                var original = PlayerPrefs.GetString(key);
                OpenSavedCalendar(catalog);
                Assert.That(root.Q("stage-screen"), Is.Null);
                Assert.That(root.Q<Label>(className: "notice-copy").text, Does.Contain("기록"));
                Press("dialog-ok");
                ReturningPlayer();
                Press("play-day");
                Press("dialog-cancel");
                Assert.That(PlayerPrefs.GetString(key), Is.EqualTo(original));
                Assert.That(SaveService.HasSave(catalog.Default), Is.False);
                yield return null;
            }
            finally { SaveService.ResetProgress(catalog); }
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator ThreeImageSlotsFitWithoutScrolling([ValueSource(nameof(CampaignWidths))] int width)
        {
            var panel = Object.FindAnyObjectByType<GameController>().Document.panelSettings;
            var original = panel.targetTexture;
            var target = new RenderTexture(width, width == 960 ? 720 : 1080, 24);
            try
            {
                panel.targetTexture = target;
                var catalog = StageCatalog.Load();
                var stage = catalog.Default;
                stage.trend.clueIds = new[] { "photo0", "photo1", "photo3" };
                stage.trend.slots = Enumerable.Repeat(ScrapKind.Image, 3).ToArray();
                catalog.Initialize(new[] { stage });
                root.Clear();
                new DesktopController(root, panel, catalog).Show();
                ReturningPlayer();
                Press("play-day");
                yield return null;
                yield return null;
                Press("connect-photo0");
                for (int i = 0; i < 6; i++) yield return null;
                Capture(target, $"Wireflow-{width}-Triple");
                var slots = root.Q("scrap-slots");
                Assert.That(slots, Is.Not.InstanceOf<ScrollView>());
                Assert.That(slots.worldBound.Contains(root.Q("scrap-3").worldBound.center), Is.True);
            }
            finally
            {
                panel.targetTexture = original;
                Object.Destroy(target);
            }
        }

        private static readonly int[] WireflowWidths = { 960, 1440, 1920 };

        [UnityTest]
        public IEnumerator CalendarAndFeedGeometry([ValueSource(nameof(WireflowWidths))] int width)
        {
            var panel = Object.FindAnyObjectByType<GameController>().Document.panelSettings;
            var original = panel.targetTexture;
            var target = new RenderTexture(width, width == 1920 ? 1080 : width * 3 / 4, 24);
            IEnumerator Frame(string name)
            {
                for (int i = 0; i < 6; i++) yield return null;
                Capture(target, $"Wireflow-{width}-{name}");
            }
            try
            {
                panel.targetTexture = target;
                yield return Frame("Title");
                Assert.That(root.Q("load-game").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Press("title-settings");
                yield return Frame("Settings");
                Assert.That(root.Q("to-title").enabledSelf, Is.False);
                Press("menu-close");
                ReturningPlayer();
                yield return Frame("Calendar");
                var grid = root.Q(className: "calendar-grid");
                Assert.That(grid.childCount, Is.EqualTo(20));
                for (int i = 0; i < 20; i++)
                {
                    var cell = grid.ElementAt(i);
                    Assert.That(cell.worldBound.x, Is.EqualTo(grid.ElementAt(i % 5).worldBound.x).Within(1f));
                    Assert.That(cell.worldBound.y, Is.EqualTo(grid.ElementAt(i / 5 * 5).worldBound.y).Within(1f));
                    Assert.That(cell.Q<SpriteNumber>(), Is.Not.Null);
                }
                Assert.That(grid.ElementAt(19).Q(className: "art-CalendarFlag"), Is.Not.Null);
                Assert.That(grid.ElementAt(0).Q(className: "art-DateSelected"), Is.Not.Null);
                Assert.That(grid.worldBound.Contains(grid.ElementAt(19).worldBound.center), Is.True);
                Press("play-day");
                yield return Frame("Day");
                Assert.That(root.Q("lesson-copy"), Is.Null);
                foreach (var (id, expected) in new[]
                {
                    ("profile", new Rect(36, 104, 512, 614)), ("status", new Rect(36, 734, 512, 248)),
                    ("app", new Rect(576, 128, 624, 854)), ("puzzle", new Rect(1048, 160, 336, 606)),
                    ("note", new Rect(1208, 794, 176, 188)), ("taskbar", new Rect(0, 1024, 1440, 56))
                })
                {
                    var actual = root.Q(id).layout;
                    Assert.That(Vector2.Distance(actual.position, expected.position), Is.LessThan(2), id);
                    Assert.That(Vector2.Distance(actual.size, expected.size), Is.LessThan(2), id);
                }
                Assert.That(root.Query(className: "front").ToList().Single().name, Is.EqualTo("puzzle"));
                foreach (var id in new[] { "app", "profile", "status", "puzzle" })
                {
                    var window = root.Q(id);
                    Assert.That(window.Q(className: "frame-art").worldBound, Is.EqualTo(window.worldBound), id);
                }
                var cut = root.Q("toggle-cut-R2");
                Assert.That(cut.Q(className: "scissors").layout.width, Is.EqualTo(44).Within(1));
                Assert.That(cut.Q(className: "art-CutLine").layout.width, Is.GreaterThan(0));
                Press("photo-Prototype1");
                yield return Frame("Zoom");
                Assert.That(root.Q<Label>(className: "zoom-name").text, Is.EqualTo(StageDefinition.Load().posts[1].author));
                Press("close-photo");
                Assert.That(root.Q("puzzle").worldBound.Overlaps(root.Q("app").worldBound), Is.True);
                Assert.That(root.Q("scrap-slots"), Is.Not.InstanceOf<ScrollView>());
                Press("connect-photo1");
                Press("connect-photo3");
                Press("write-scraps");
                Press("judge-next");
                yield return Frame("Draft");
                Assert.That(root.Q("app").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(root.Q("editor-workspace").layout.y, Is.EqualTo(52).Within(2f));
                Assert.That(root.Query(className: "emoji-cell").ToList().Count, Is.EqualTo(10));
                Assert.That(root.Q("options").childCount, Is.EqualTo(22));
                Assert.That(root.Q("tab-All").ClassListContains("selected-tab"), Is.True);
                Assert.That(root.Q("face-SMIRK").enabledSelf, Is.False);
                Assert.That(root.Q("lesson-copy"), Is.Null);
                var happy = root.Q<Button>("face-HAPPY");
                using (var enter = PointerEnterEvent.GetPooled())
                {
                    enter.target = happy;
                    happy.SendEvent(enter);
                }
                yield return Frame("Kaomoji");
                Assert.That(root.Q<Label>("draft-caption").text, Is.EqualTo("평범하게 웃는 얼굴"));
                var bubble = root.Q(className: "mascot-bubble");
                Assert.That(bubble.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(bubble.worldBound.Overlaps(root.Q(className: "kaomoji-tabs").worldBound), Is.False);
                Assert.That(bubble.worldBound.Overlaps(happy.worldBound), Is.False);
                Assert.That(bubble.worldBound.xMax, Is.LessThanOrEqualTo(root.Q("draft-panel").worldBound.xMax));
                var background = bubble.Q(className: "mascot-background");
                Assert.That(background.style.scale.value.value.y, Is.EqualTo(bubble.worldBound.yMin > happy.worldBound.center.y ? -1 : 1));
                foreach (var part in root.Query(className: "kaomoji-tab").ToList().Append(background))
                {
                    var texture = part.resolvedStyle.backgroundImage.texture;
                    Assert.That(texture, Is.Not.Null);
                    Assert.That(ResourceOriginManifest.Resolve(texture), Is.EqualTo(ResourceOrigin.Sample));
                }
                Assert.That(ResourceOriginManifest.Resolve(bubble.Q<Image>().image), Is.EqualTo(ResourceOrigin.Sample));
                Press("face-HAPPY");
                Press("tab-Recent");
                Assert.That(root.Q(className: "recent-empty"), Is.Not.Null);
                Press("tab-Smile");
                Assert.That(root.Q("options").childCount, Is.EqualTo(8));
                Press("tab-Sad");
                Assert.That(root.Q("options").childCount, Is.EqualTo(8));
                Press("tab-Sparkle");
                Assert.That(root.Q("options").childCount, Is.EqualTo(6));
                var rabbit = root.Q<Button>("face-Emoji_Rabbit");
                yield return null;
                using (var enter = PointerEnterEvent.GetPooled())
                {
                    enter.target = rabbit;
                    rabbit.SendEvent(enter);
                }
                yield return Frame("Caption");
                Assert.That(root.Q(className: "mascot-bubble").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(root.Q("face-Emoji09_Berry"), Is.Null);
                Press("face-Emoji_Rabbit");
                Press("remove-0");
                Assert.That(root.Q<Label>("draft-count").text, Is.EqualTo("1/30"));
                Press("undo-symbol");
                Assert.That(root.Q("undo-symbol").enabledSelf, Is.False);
                Press("tab-All");
                for (int i = 0; i < 30; i++) Press("face-HAPPY");
                Assert.That(root.Q("face-HAPPY").enabledSelf, Is.False);
                yield return Frame("FullDraft");
                Press("submit-face");
                Assert.That(root.Q("dialog-overlay").Contains(root.Q("open-evening")), Is.True);
                Assert.That(root.Q("draft-panel"), Is.Not.Null);
                Assert.That(root.Q("view-feed"), Is.Null);
                yield return Frame("Published");
                Press("open-evening");
                yield return Frame("Evening");
                Assert.That(root.Q("feed-tab"), Is.Null);
                Press("letter-L10");
                Press("face-TEAR");
                Press("submit-face");
                yield return Frame("Reaction");
                Assert.That(root.Q<Label>(className: "fan-response").text,
                    Is.EqualTo(StageDefinition.Load().FindLetter("L10").wrongReaction.desktopText));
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
            ReturningPlayer();
            Press("play-day");
            yield return null;
            yield return null;
            var profile = root.Q("profile");
            var app = root.Q("app");
            var original = profile.layout;
            yield return DragWindow(profile.Q(className: "window-bar"), new Vector2(400, 0));
            Assert.That(profile.layout.x, Is.EqualTo(original.x + 400).Within(1));
            Assert.That(root.panel.Pick(profile.worldBound.center), Is.SameAs(profile));
            Press("sns");
            yield return null;
            yield return DragWindow(root.Q("app-bar"), new Vector2(-3000, 3000));
            Assert.That(app.layout.x, Is.EqualTo(0).Within(1));
            Assert.That(app.worldBound.yMax, Is.EqualTo(root.Q("taskbar").worldBound.yMin).Within(1));
            var overlap = new Vector2((profile.worldBound.xMin + app.worldBound.xMax) / 2, profile.worldBound.center.y);
            Assert.That(profile.worldBound.Contains(overlap) && app.worldBound.Contains(overlap), Is.True);
            Assert.That(app.Contains(root.panel.Pick(overlap)), Is.True);
            Press("start-menu");
            yield return null;
            Assert.That(app.enabledInHierarchy, Is.False);
            Assert.That(root.Q("fullscreen"), Is.Not.Null);
            Press("menu-close");
            yield return null;
            Assert.That(profile.layout.x, Is.EqualTo(original.x + 400).Within(1));
            Assert.That(app.enabledInHierarchy, Is.True);
        }

        [UnityTest]
        public IEnumerator DesktopBrowserResizesAndOtherPagesRetainTheirBounds()
        {
            ReturningPlayer();
            Press("play-day");
            yield return null;
            yield return null;
            var app = root.Q("app");
            var grip = root.Q("resize");
            // The drag starts at the pixel-aligned size resolved by the current panel.
            var expectedSize = app.layout.size + new Vector2(100, -200);
            yield return DragWindow(grip, new Vector2(100, -200));
            Assert.That(root.Q("scrap-help"), Is.Null);
            Assert.That(app.style.width.value.value, Is.EqualTo(expectedSize.x).Within(.01));
            Assert.That(app.style.height.value.value, Is.EqualTo(expectedSize.y).Within(.01));
            var resized = app.layout;
            Assert.That(root.Q("maximize"), Is.Null);
            Assert.That(grip.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Press("show-puzzle");
            yield return null;
            var puzzle = root.Q("puzzle");
            yield return DragWindow(puzzle.Q(className: "window-bar"), new Vector2(-50, 10));
            Assert.That(puzzle.layout.width, Is.EqualTo(336).Within(1));
            Assert.That(puzzle.layout.x, Is.EqualTo(998).Within(1));
            Press("minimize");
            Press("sns");
            yield return null;
            Assert.That(app.layout, Is.EqualTo(resized));
            Press("connect-photo1");
            Press("connect-photo3");
            Press("write-scraps");
            Press("judge-next");
            yield return null;
            var editor = root.Q("editor");
            Assert.That(editor.Q("resize"), Is.Null);
            Assert.That(app.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            yield return DragWindow(root.Q("editor-bar"), new Vector2(-100, 0));
            var draft = editor.layout;
            Assert.That(draft.x, Is.EqualTo(476).Within(1));
            Press("editor-close-window");
            yield return null;
            Assert.That(app.layout, Is.EqualTo(resized));
            Press("write-scraps");
            Press("judge-next");
            yield return null;
            Assert.That(editor.layout, Is.EqualTo(draft));
            Press("submit-face");
            yield return new WaitForSecondsRealtime(1.1f);
            Press("open-evening");
            yield return null;
            Assert.That(editor.layout.x, Is.EqualTo(576).Within(1));
            Assert.That(app.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(app.style.width.value.value, Is.EqualTo(expectedSize.x).Within(.01));
            Assert.That(app.style.height.value.value, Is.EqualTo(expectedSize.y).Within(.01));
        }

        private static readonly int[] ClueCounts = { 1, 3, 6 };

        [UnityTest]
        public IEnumerator DesktopUsesStageClues([ValueSource(nameof(ClueCounts))] int count)
        {
            var catalog = StageCatalog.Load();
            var stage = CampaignFixture.Create();
            stage.trend.clueIds = stage.posts.Take(count).Select(p => p.id).ToArray();
            catalog.Initialize(new[] { stage });
            root.Clear();
            new DesktopController(root, Object.FindAnyObjectByType<GameController>().Document.panelSettings, catalog).Show();
            Assert.That(root.Q("comparison-mode"), Is.Null);
            ReturningPlayer();
            Press("play-day");
            yield return null;
            yield return null;
            Assert.That(root.Query(className: "paper-slot").ToList().Count, Is.EqualTo(count));
            Assert.That(root.Q("write-scraps").enabledSelf, Is.False);
            foreach (var id in stage.trend.clueIds.Reverse()) Press("connect-" + id);
            Assert.That(root.Q("write-scraps"), Is.Not.Null);
            Press("write-scraps");
            Press("judge-next");
            Assert.That(root.Q("submit-face"), Is.Not.Null);
            Press("editor-close-window");
            for (int i = 0; i < 4; i++) yield return null;
            var slots = root.Q("scrap-slots");
            Assert.That(slots, Is.Not.InstanceOf<ScrollView>());
            Assert.That(root.Q("puzzle").worldBound.yMax, Is.LessThanOrEqualTo(root.Q("taskbar").worldBound.yMin));
            for (int i = 1; i <= count; i++)
            {
                var paper = root.Q("scrap-" + i).Q(className: "paper-slot").worldBound;
                Assert.That(paper.height, Is.GreaterThan(0));
                Assert.That(paper.yMin, Is.GreaterThanOrEqualTo(slots.worldBound.yMin - 1));
                Assert.That(paper.yMax, Is.LessThanOrEqualTo(slots.worldBound.yMax + 1));
            }
            var write = root.Q("write-scraps");
            Assert.That(write.layout.width, Is.EqualTo(144).Within(2.25f));
            Assert.That(write.layout.height, Is.EqualTo(64).Within(2.25f));
            Assert.That(write.resolvedStyle.marginBottom, Is.EqualTo(16).Within(2.25f));
            if (count == 1)
                Assert.That(root.Q("scrap-1").worldBound.center.y, Is.EqualTo(slots.worldBound.center.y).Within(1));
            int remove = count == 1 ? 1 : 2;
            Press("remove-scrap-" + remove);
            Assert.That(root.Q("write-scraps").enabledSelf, Is.False);
            Assert.That(root.Q("remove-scrap-" + count), Is.Null);
            var removed = stage.trend.clueIds[count - remove];
            RevealPiece(root.Q<Button>("connect-" + removed));
            yield return null;
            Assert.That(ToggleFor(root.Q<Button>("connect-" + removed)).enabledSelf, Is.True);
            Press("connect-" + removed);
            Press("write-scraps");
            Press("judge-next");
            Assert.That(root.Q("submit-face"), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator PreviewNightCannotOverwriteProgress()
        {
            var catalog = StageCatalog.Load();
            var preview = new ScenePreviewConfig { screen = ScenePreviewConfig.StartScreen.Night,
                special = true, followers = 81, suspicion = 72 };
            var session = preview.Start(catalog);
            PlayerPrefs.SetString(slot, "original");
            root.Clear();
            new DesktopController(root, Object.FindAnyObjectByType<GameController>().Document.panelSettings, catalog).Show(session);
            yield return null;
            Assert.That(root.Q("preview-badge"), Is.Not.Null);
            Assert.That(root.Q("desktop").ClassListContains("special-route"), Is.True);
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("81"));
            Assert.That(root.Q("suspicion-icon").ClassListContains("art-Alert"), Is.True);
            Assert.That(root.Q("letter-L10"), Is.Not.Null);
            Assert.That(SaveService.TrySave(session), Is.False);
            Press("start-menu");
            Press("to-title");
            Assert.That(PlayerPrefs.GetString(slot), Is.EqualTo("original"));
        }

        [UnityTest]
        public IEnumerator ResumeUsesOnlyTitleArtAndClearsLegacyThumbnail()
        {
            var catalog = StageCatalog.Load();
            var session = new GameSession(catalog.Default);
            Assert.That(SaveService.TrySave(session), Is.True);
            var panel = Object.FindAnyObjectByType<GameController>().Document.panelSettings;
            var original = panel.targetTexture;
            var target = new RenderTexture(960, 720, 24);
            try
            {
                panel.targetTexture = target;
                PlayerPrefs.SetString(SaveService.LegacyThumbnailKey, "old preview");
                root.Clear();
                new DesktopController(root, panel, catalog).Show();
                for (int i = 0; i < 5; i++) yield return null;
                Assert.That(root.Q("resume-thumbnail"), Is.Null);
                Assert.That(root.Q("load-game").enabledSelf, Is.True);
#if UNITY_EDITOR
                Capture(target, "Desk-Resume");
#endif
                Assert.That(SaveService.TrySave(session), Is.True);
                Assert.That(PlayerPrefs.HasKey(SaveService.LegacyThumbnailKey), Is.False);
                Assert.That(root.Q("title-settings").worldBound.x, Is.LessThan(root.Q("quit-game").worldBound.x));
            }
            finally
            {
                panel.targetTexture = original;
                Object.Destroy(target);
            }
        }

        [Test]
        public void DraftPreviewValidatesCustomCutPaths()
        {
            var asset = ScriptableObject.CreateInstance<StageAsset>();
            try
            {
                asset.stage = StageDefinition.Load();
                var post = asset.stage.posts[0];
                var cut = new CuttableScrap { postId = post.clues[0].id, usePhoto = true,
                    path = new[] { Vector2.zero, Vector2.up, Vector2.right } };
                asset.cuts = new[] { cut };
                var preview = new ScenePreviewConfig { screen = ScenePreviewConfig.StartScreen.Day, draft = asset };
                var session = preview.Start(StageCatalog.Load());
                Assert.That(session.Run.Stage.posts[0].clues[0].cut, Is.SameAs(cut));
                Assert.That(session.Run.IsPreview, Is.True);
                Assert.That(session.Run.IsEvening, Is.False);
                var points = CuttableScrap.Outline(cut, new Vector2(60, 80));
                Assert.That(points[1], Is.EqualTo(new Vector2(0, 80)));
                cut.path[2] = Vector2.up;
                Assert.Throws<System.FormatException>(() => asset.CreateDefinition());
            }
            finally { Object.DestroyImmediate(asset); }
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

#endif
    }
}
