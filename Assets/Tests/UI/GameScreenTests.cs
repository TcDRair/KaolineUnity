using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;
#endif

namespace Kaoline.Tests
{
    public sealed partial class GameScreenTests
    {
        private VisualElement root;
        private string slot, previousPrefix;

        [UnityTearDown]
        public IEnumerator RestoreProgress()
        {
            SaveService.ResetProgress(StageCatalog.Load());
            SaveService.SlotPrefix = previousPrefix;
            yield return null;
        }

        [UnitySetUp]
        public IEnumerator Load()
        {
            previousPrefix = SaveService.SlotPrefix;
            SaveService.SlotPrefix = "Kaoline.Tests." + System.Guid.NewGuid() + ".";
            slot = SaveService.SlotFor(StageDefinition.Load());
            // The standalone test runner inserts its own scene at index zero.
            yield return SceneManager.LoadSceneAsync("SampleScene");
            yield return null;
            root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
        }

        private void StartLayout(string layout)
        {
            Press("comparison-mode");
            Press("layout-" + layout);
            Assert.That(root.Q("select-stage"), Is.Null);
            Assert.That(root.Q<Label>("version").text, Does.StartWith("P2.4 · " + layout));
            Press("start-run");
            Assert.That(root.Q("select-stage"), Is.Null);
            Assert.That(root.Q("post-PT104"), Is.Not.Null);
            Assert.That(root.Q<Button>("open-evening").enabledSelf, Is.False);
        }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        // Reuse the same hit tests in headless PlayMode without launching a networked test player.
        [UnityTest]
        public IEnumerator WindowsPointerAndKeyboardCompleteAllLayouts()
        {
#if UNITY_EDITOR
            Button hovered = null;
#else
            var mouse = InputSystem.AddDevice<Mouse>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
#endif
            try
            {
                yield return Click("start-run");
                yield return Click("play-day");
                yield return null;
                yield return null;
                yield return DragWindow(root.Q("puzzle").Q(className: "window-bar"), new Vector2(120, 0));
                yield return Click("connect-PT104");
                yield return Click("connect-PT101");
                yield return Click("dialog-ok");
                yield return Click("face-LOVE");
                yield return Click("remove-0");
                yield return Click("submit-face");
                yield return new WaitForSecondsRealtime(1.1f);
                yield return Click("open-evening");
                Assert.That(root.Q("open-evening"), Is.Null);
                Assert.That(root.Q("letter-F101"), Is.Not.Null);
                foreach (var letter in new[] { "F102", "F105", "F104", "F103", "F101" })
                {
                    yield return Click("letter-" + letter);
                    Assert.That(root.Q<Label>("recipient").text, Does.StartWith(StageDefinition.Load().FindLetter(letter).author), letter);
                    yield return Click("face-LOVE");
                    yield return Click("submit-face");
                }
                Assert.That(root.Q("today"), Is.Not.Null);
                foreach (string layout in new[] { "A", "B", "C" })
                {
                    if (root.Q("start-run") == null) yield return Load();
                    bool social = layout != "A";
                    yield return Click("comparison-mode");
                    yield return Click("layout-" + layout);
                    yield return Click("start-run");
                    foreach (string id in new[] { "PT104", "PT101" })
                    {
                        yield return Click((social ? "connect-" : "post-") + id);
                        if (!social) yield return Click(id == "PT104" ? "start-connection" : "attach-post");
                    }
                    yield return Click("face-LOVE");
                    yield return HoverWithoutSelecting("face-ANGRY", "다정하게 화답");
                    yield return Click("submit-face");
                    Assert.That(root.panel.focusController.focusedElement, Is.SameAs(root.Q("open-evening")));
#if UNITY_EDITOR
                    Press("open-evening");
#else
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
#endif
                    yield return null;
                    foreach (var (id, face) in new[] { ("F105", "LOVE"), ("F103", "LAUGH"),
                        ("F104", "CHEER"), ("F102", "JOIN"), ("F101", "COMFORT") })
                    {
                        yield return Click("letter-" + id);
                        yield return Click("face-" + face);
                        if (id == "F101") yield return HoverWithoutSelecting("face-ANGRY", "토닥이기");
                        yield return Click("submit-face");
                    }
                    Assert.That(root.Q<Label>("followers").text, Is.EqualTo("135"));
                    Assert.That(root.Q<Label>("suspicion").text, Is.EqualTo("0"));
                    yield return Click("restart");
                    Assert.That(root.Q<Label>("followers").text, Is.EqualTo("0"));
                    Assert.That(root.Q<Button>("open-evening").enabledSelf, Is.False);
                }
            }
            finally
            {
#if !UNITY_EDITOR
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
#endif
            }

            IEnumerator HoverWithoutSelecting(string name, string selected)
            {
                yield return Click(name, true);
                Assert.That(root.Q<Label>("preview-tone").text, Does.Contain("화를 내기"));
                yield return Click("submit-face", true);
                Assert.That(root.Q<Label>("preview-tone").text, Is.Empty);
                Assert.That(root.Q<Label>("meaning").text, Does.Contain(selected));
            }

            IEnumerator Click(string name, bool hoverOnly = false)
            {
                yield return null;
                yield return null;
                var button = root.Q<Button>(name);
                Assert.That(button, Is.Not.Null, name);
                Assert.That(button.enabledInHierarchy, Is.True, name);
                button.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(button);
                yield return null;
                var center = button.worldBound.center;
                var hit = root.panel.Pick(center);
                Assert.That(hit == button || button.Contains(hit), Is.True, name);
#if UNITY_EDITOR
                // Batchmode has no focused Game view to receive virtual mouse state.
                if (hovered?.panel != null && hovered != button)
                {
                    using var leave = PointerLeaveEvent.GetPooled();
                    leave.target = hovered;
                    hovered.SendEvent(leave);
                }
                hovered = button;
                using (var enter = PointerEnterEvent.GetPooled())
                {
                    enter.target = button;
                    button.SendEvent(enter);
                }
                if (hoverOnly) yield break;
                var pointer = new Event { mousePosition = center, button = 0, type = EventType.MouseDown };
                using (var down = PointerDownEvent.GetPooled(pointer))
                {
                    down.target = button;
                    button.SendEvent(down);
                }
                yield return null;
                pointer.type = EventType.MouseUp;
                using (var up = PointerUpEvent.GetPooled(pointer))
                {
                    up.target = button;
                    button.SendEvent(up);
                }
#else
                var position = new Vector2(center.x / root.layout.width * Screen.width,
                    (1 - center.y / root.layout.height) * Screen.height);
                var state = new MouseState { position = position };
                InputSystem.QueueStateEvent(mouse, state);
                yield return null;
                if (hoverOnly)
                {
                    yield return null;
                    yield break;
                }
                InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left, false));
                yield return null;
#endif
                // UI Toolkit dispatches the release and updates keyboard focus after input processing.
                yield return null;
                yield return null;
            }
        }
#endif

        [UnityTest]
        public IEnumerator StableFeedInAllLayouts()
        {
            foreach (string layout in new[] { "A", "B", "C" })
            foreach (float position in new[] { 0f, 0.5f, 1f })
            {
                if (root.Q("start-run") == null) yield return Load();
                bool social = layout != "A";
                StartLayout(layout);
                yield return null;
                yield return null;
                var scroll = root.Q<ScrollView>("timeline");
                scroll.verticalScroller.value = scroll.verticalScroller.highValue * position;
                yield return null;
                VisualElement first = null;
                foreach (var row in scroll.contentContainer.Children())
                    if (row.worldBound.yMax > scroll.contentViewport.worldBound.yMin) { first = row; break; }
                Assert.That(first, Is.Not.Null);
                string id = first.name.Substring(5);
                var y = first.worldBound.y;
                var height = scroll.contentViewport.worldBound.height;
                void Check()
                {
                    Assert.That(root.Q("timeline"), Is.SameAs(scroll));
                    Assert.That(first.worldBound.y, Is.EqualTo(y).Within(1), $"{social} {position} {id}");
                    Assert.That(scroll.contentViewport.worldBound.height, Is.EqualTo(height).Within(1));
                }
                if (social)
                {
                    Press("connect-" + id);
                    Check();
                    yield return null;
                    Check();
                    Press("connect-" + (id == "PT105" ? "PT103" : "PT105"));
                    Assert.That(root.Q<Label>("anchor-label").text, Does.Contain("이어지지"));
                }
                else
                {
                    Press("post-" + id);
                    Press("start-connection");
                    Check();
                    yield return null;
                    Check();
                    Press("post-" + (id == "PT105" ? "PT103" : "PT105"));
                    Press("attach-post");
                    Press("retry-connection");
                }
                yield return null;
                Check();
                Press("cancel-connection");
                yield return null;
                yield return null;
                Check();
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("0"));
            }
        }

        [UnityTest]
        public IEnumerator AllLayoutsRetainDraftRepliesAndFinishWithSameScore()
        {
            foreach (string layout in new[] { "A", "B", "C" })
            {
                if (root.Q("start-run") == null) yield return Load();
                bool social = layout != "A";
                StartLayout(layout);
                if (social)
                {
                    Press("toggle-portrait");
                    Press("toggle-portrait");
                }
                OpenDraft(social);
                Press("face-LOVE");
                yield return CheckPreview("다정하게 화답");
                Press("face-PUDDING");
                Press("face-COLD");
                Press("undo-symbol");
                yield return RoundTrip("compare-PT104", "photo-F103_1");
                Assert.That(root.Q("symbols").childCount, Is.EqualTo(2));
                Press("submit-face");
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("60"));
                Assert.That(root.Q("published-symbols").childCount, Is.EqualTo(2));
                yield return null;
                yield return null;
                var copy = root.Q(className: "publication-copy").worldBound;
                Assert.That(copy.Contains(root.Q("published-body").worldBound.center), Is.True);
                Assert.That(copy.Contains(root.Q("published-symbols").worldBound.center), Is.True);
                Press("open-evening");
                Assert.That(root.Q("skip-letter"), Is.Null);
                if (social)
                {
                    Assert.That(root.Q("thread-root").Q("published-symbols").childCount, Is.EqualTo(2));
                    Assert.That(root.Query(className: "comment").ToList().Count, Is.EqualTo(5));
                    yield return null;
                    yield return null;
                    Press("letter-F101");
                    yield return null;
                    yield return null;
                    yield return null;
                    var viewport = root.Q<ScrollView>("reader").contentViewport.worldBound;
                    Assert.That(viewport.Contains(root.Q("submit-face").worldBound.center), Is.True,
                        "Opening the first comment must bring its reply button into view.");
                }
                else Assert.That(root.Q("published-post"), Is.Not.Null);
                Assert.That(root.Q("face-PUDDING"), Is.Null);
                Press("face-COMFORT");
                yield return CheckPreview("토닥이기");
                Press("letter-F105");
                Assert.That(root.Q<Button>("submit-face").enabledSelf, Is.False);
                Press("face-LOVE");
                Press("letter-F101");
                yield return RoundTrip("quote-PT102", "photo-T102");
                Assert.That(root.Q("face-COMFORT").ClassListContains("chosen"), Is.True);
                Press("submit-face");
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("75"));
                if (social)
                {
                    Press("letter-F101");
                    Press("letter-F101");
                    Assert.That(root.Q("submit-face"), Is.Null);
                }
                foreach (var (id, face) in new[] { ("F105", "LOVE"), ("F103", "LAUGH"),
                    ("F104", "CHEER"), ("F102", "JOIN") })
                {
                    Assert.That(root.Q("restart"), Is.Null);
                    Press("letter-" + id);
                    if (id == "F105") Assert.That(root.Q("face-LOVE").ClassListContains("chosen"), Is.True);
                    else Press("face-" + face);
                    Press("submit-face");
                    var scope = social ? root.Q("comment-" + id) : root.Q("reader");
                    Assert.That(scope.Q<Label>("reply-verdict").text, Is.EqualTo("슈퍼 정답"));
                    Assert.That(scope.Q("photo-" + id + "_after"), Is.Not.Null);
                    Assert.That(scope.Q("submit-face"), Is.Null);
                    yield return null;
                }
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("135"));
                Assert.That(root.Q("restart"), Is.Not.Null);
                Press("restart");
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("0"));
                OpenDraft(social);
                Assert.That(root.Q("symbols").childCount, Is.Zero);
                Press("submit-face");
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("40"));
                Assert.That(root.Q<Label>("published-body").text, Is.Not.Empty);
                Press("open-evening");
                if (social) Press("letter-F101");
                Assert.That(root.Q<Button>("submit-face").enabledSelf, Is.False);
            }
        }

        [UnityTest]
        public IEnumerator SwitchingFeedKeepsTheVisiblePost()
        {
            StartLayout("B");
            yield return null;
            yield return null;
            var scroll = root.Q<ScrollView>("timeline");
            var post = root.Q("post-PT106");
            scroll.scrollOffset = new Vector2(0, post.layout.y + 20);
            yield return null;
            Press("connect-PT106");
            Press("layout-C");
            for (int i = 0; i < 5; i++) yield return null;
            scroll = root.Q<ScrollView>("timeline");
            post = root.Q("post-PT106");
            Assert.That(post.worldBound.yMin, Is.EqualTo(scroll.contentViewport.worldBound.yMin).Within(2));
            Assert.That(root.Q("open-anchor"), Is.Not.Null);
            Press("body-PT106");
            Press("back-to-feed");
            Press("layout-A");
            Assert.That(root.Q<Label>("anchor-label").text, Does.Contain("1/2"));
            Press("cancel-connection");
            Press("layout-C");
            Assert.That(root.Q("open-anchor"), Is.Null);
        }

        [UnityTest]
        public IEnumerator SwitchingLayoutsKeepsOneRun()
        {
            StartLayout("A");
            Press("post-PT104");
            Press("start-connection");
            Press("layout-B");
            Assert.That(root.Q<Label>("anchor-label").text, Does.Contain("1/2"));
            Press("layout-C");
            Press("anchor-preview");
            Press("back-to-feed");
            Press("connect-PT101");
            Press("face-LOVE");
            Press("compare-PT104");
            Press("layout-A");
            Press("back-to-quote");
            Assert.That(root.Q("symbols").childCount, Is.EqualTo(1));
            Press("layout-B");
            Press("submit-face");
            Press("layout-C");
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("60"));
            Press("open-evening");
            Press("letter-F105");
            Press("face-LOVE");
            Press("layout-A");
            Assert.That(root.Q("face-LOVE").ClassListContains("chosen"), Is.True);
            Press("layout-B");
            Press("submit-face");
            Press("layout-C");
            Assert.That(root.Q<Label>("progress").text, Does.Contain("1/5"));
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("75"));
            Assert.That(root.Q("submit-face"), Is.Null);
            Press("layout-A");
            Assert.That(root.Q("reply-verdict"), Is.Not.Null);
            Press("letter-F101");
            Press("face-COMFORT");
            Press("layout-C");
            Assert.That(root.Q("face-COMFORT").ClassListContains("chosen"), Is.True);
            Press("layout-B");
            Press("submit-face");
            Assert.That(root.Q<Label>("progress").text, Does.Contain("2/5"));
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("90"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator SelectionAndScoreHistorySurviveHoverAndLayoutChanges()
        {
            StartLayout("C");
            yield return null;
            yield return null;
            float switchX = root.Q("layout-A").worldBound.center.x;
            Press("connect-PT104");
            Press("connect-PT107");
            Assert.That(root.Q<Button>("connect-PT107").enabledSelf, Is.False);
            Press("cancel-connection");
            Assert.That(root.Q<Button>("connect-PT107").enabledSelf, Is.True);
            OpenDraft(true);
            Press("toggle-sources");
            Press("face-LOVE");
            yield return CheckPreview("다정하게 화답");
            Press("undo-symbol");
            Assert.That(root.Q<Label>("meaning").text, Does.Contain("없이"));
            Press("face-LOVE");
            Press("submit-face");
            Assert.That(root.Q<Label>("followers-delta").text, Is.EqualTo("+60"));
            Assert.That(root.Q<Label>(className: "change-reason").text, Does.Contain("+20"));
            Assert.That(root.Q("suspicion-delta"), Is.Null);
            Press("open-evening");
            Press("letter-F101");
            Press("face-COMFORT");
            yield return CheckPreview("토닥이기");
            Press("submit-face");
            Assert.That(root.Q("suspicion-delta"), Is.Null, "0 cannot fall below zero");
            Press("letter-F102");
            Press("face-ANGRY");
            Press("submit-face");
            Assert.That(root.Q<Label>("followers-delta").text, Is.EqualTo("-8"));
            Assert.That(root.Q<Label>("suspicion-delta").text, Is.EqualTo("+5"));
            Assert.That(root.Q("suspicion-delta").ClassListContains("loss"), Is.True);
            Press("letter-F103");
            Press("face-CHEER");
            Press("submit-face");
            Assert.That(root.Q<Label>("suspicion-delta").text, Is.EqualTo("-2"));
            Press("letter-F104");
            Press("face-CHEER");
            Press("submit-face");
            Assert.That(root.Q<Label>("suspicion-delta").text, Is.EqualTo("-3"));
            Assert.That(root.Q("suspicion-delta").ClassListContains("gain"), Is.True);
            foreach (string mode in new[] { "A", "B", "C" })
            {
                Press("layout-" + mode);
                yield return null;
                yield return null;
                Assert.That(root.Q("layout-A").worldBound.center.x, Is.EqualTo(switchX).Within(1));
                if (mode == "A") Press("letter-F102");
                var scope = mode == "A" ? root.Q("reader") : root.Q("conversation-F102");
                Assert.That(scope.Q<Label>("followers-change").text, Does.Contain("75 → 67 (-8)"));
                Assert.That(scope.Q<Label>("suspicion-change").text, Does.Contain("0 → 5 (+5)"));
            }
        }

        private IEnumerator CheckPreview(string selected)
        {
            var other = root.Q<Button>("face-ANGRY");
            other.Focus();
            yield return null;
            Assert.That(root.Q<Label>("preview-tone").text, Does.Contain("화를 내기"));
            root.Q<Button>("submit-face").Focus();
            yield return null;
            Assert.That(root.Q<Label>("preview-tone").text, Is.Empty);
            Assert.That(root.Q<Label>("meaning").text, Does.Contain(selected));
        }

#if UNITY_EDITOR
        private static void Capture(RenderTexture target, string label)
        {
            string folder = System.Environment.GetEnvironmentVariable("KAOLINE_CAPTURE_DIR");
            if (string.IsNullOrEmpty(folder)) return;
            var prior = RenderTexture.active;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, label + ".png"), image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = prior;
                Object.Destroy(image);
            }
        }

        [UnityTest]
        public IEnumerator DraftActionsAndScoreChangesStayVisible()
        {
            var panel = Object.FindAnyObjectByType<UIDocument>().panelSettings;
            var original = panel.targetTexture;
            StartLayout("C");
            OpenDraft(true);
            foreach (var (width, height) in new[] { (1280, 800), (1280, 720), (960, 600), (800, 600), (1920, 1080) })
            {
                var target = new RenderTexture(width, height, 24);
                try
                {
                    panel.targetTexture = target;
                    for (int i = 0; i < 4; i++) yield return null;
                    foreach (int count in new[] { 0, 1, 30 })
                    {
                        for (int i = root.Q("symbols").childCount; i < count; i++) Press("face-LOVE");
                        Assert.That(root.Q("symbols").childCount, Is.EqualTo(count));
                        yield return null;
                        yield return null;
                        var submit = root.Q("submit-face").worldBound;
                        var view = root.Q<ScrollView>("reader").contentViewport.worldBound;
                        Assert.That(submit.yMin, Is.GreaterThanOrEqualTo(view.yMax - 1));
                        Assert.That(submit.yMax, Is.LessThanOrEqualTo(root.worldBound.yMax));
                        Assert.That(root.Q("meaning").worldBound.xMax, Is.LessThanOrEqualTo(root.Q("undo-symbol").worldBound.xMin));
                        if (width == 1280 && height == 800) Capture(target, "Draft-" + count);
                    }
                    for (int i = 0; i < 30; i++) Press("undo-symbol");
                    if (width != 1920) continue;
                    Press("face-LOVE");
                    Press("submit-face");
                    for (int i = 0; i < 4; i++) yield return null;
                    Capture(target, "Upload");
                    Press("open-evening");
                    Press("letter-F101");
                    Press("face-ANGRY");
                    for (int i = 0; i < 5; i++) yield return null;
                    Capture(target, "Reply");
                    Press("submit-face");
                    for (int i = 0; i < 5; i++) yield return null;
                    Assert.That(root.Q("followers-delta").worldBound.xMax, Is.LessThan(root.Q("suspicion").worldBound.xMin));
                    Capture(target, "Changes");
                }
                finally
                {
                    panel.targetTexture = original;
                    target.Release();
                    Object.Destroy(target);
                }
            }
        }

        [UnityTest]
        public IEnumerator CompactFeedFitsAndKeepsSelectionAtMeetingSizes()
        {
            var panel = Object.FindAnyObjectByType<UIDocument>().panelSettings;
            var original = panel.targetTexture;
            StartLayout("C");
            Press("connect-PT104");
            foreach (var (width, height) in new[] { (1280, 800), (1280, 720), (960, 600), (800, 600), (1920, 1080) })
            {
                var target = new RenderTexture(width, height, 24);
                try
                {
                    panel.targetTexture = target;
                    for (int i = 0; i < 5; i++) yield return null;
                    var view = root.Q<ScrollView>("timeline").contentViewport.worldBound;
                    int count = 0;
                    foreach (var row in root.Query(className: "dense-row").ToList())
                    {
                        if (row.worldBound.yMax <= view.yMax + 1 && row.worldBound.yMin >= view.yMin - 1) count++;
                        Assert.That(row.Q("links").worldBound.xMax, Is.LessThanOrEqualTo(row.Q(className: "photo").worldBound.xMin));
                    }
                    Debug.Log($"Feed C {width}x{height}: {count} rows, {view.height:F0} high, first {root.Q("post-PT104").layout.height:F0}");
                    foreach (string id in new[] { "layout-A", "layout-B", "layout-C", "open-evening", "anchor-preview", "connect-PT104" })
                        Assert.That(root.worldBound.Contains(root.Q(id).worldBound.center), Is.True, id);
                    Capture(target, $"C-{width}x{height}");
                    Assert.That(count, Is.GreaterThanOrEqualTo(4));
                }
                finally
                {
                    panel.targetTexture = original;
                    target.Release();
                    Object.Destroy(target);
                }
            }
        }
#endif

        [UnityTest]
        public IEnumerator FullDraftCanBeEditedAndSubmitted()
        {
            StartLayout("B");
            OpenDraft(true);
            for (int i = 0; i < 30; i++) Press("face-PUDDING");
            yield return null;
            Assert.That(root.Q<Button>("face-PUDDING").enabledSelf, Is.False);
            Press("undo-symbol");
            Press("face-LOVE");
            Press("submit-face");
            Assert.That(root.Q("published-symbols").childCount, Is.EqualTo(30));
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("60"));
        }

        private IEnumerator RoundTrip(string link, string photo)
        {
            yield return null;
            yield return null;
            var reader = root.Q<ScrollView>("reader");
            reader.verticalScroller.value = 115;
            yield return null;
            var y = reader.scrollOffset.y;
            var previous = root.Q<Button>(link);
            Press(link);
            Press(photo);
            Assert.That(root.Q("dialog-overlay"), Is.Not.Null);
            Press("close-photo");
            Press("back-to-quote");
            yield return null;
            yield return null;
            yield return null;
            Assert.That(root.panel.focusController.focusedElement, Is.SameAs(previous));
            Assert.That(root.Q<ScrollView>("reader").scrollOffset.y, Is.EqualTo(y).Within(1));
            Assert.That(root.Q<Button>("submit-face").enabledSelf, Is.True);
        }

        private void OpenDraft(bool social)
        {
            if (social)
            {
                Press("connect-PT104");
                Press("connect-PT101");
            }
            else
            {
                var card = root.Q("post-PT104");
                Assert.That(card.Q<Image>("photo").image.name, Is.EqualTo("F103_1"));
                Press("post-PT104");
                Assert.That(root.Q("photo-F103_1").Q<Image>().image, Is.SameAs(card.Q<Image>("photo").image));
                Press("start-connection");
                Press("post-PT101");
                Press("attach-post");
            }
            Assert.That(root.Q<Button>("submit-face").enabledSelf, Is.True);
        }

        private void Press(string name)
        {
            var button = root.Q<Button>(name);
            Assert.That(button, Is.Not.Null, name);
            Assert.That(button.enabledInHierarchy, Is.True, name);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }
    }
}
