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
    public sealed class PuddingScreenTests
    {
        private VisualElement root;

        [UnitySetUp]
        public IEnumerator Load()
        {
            // The standalone test runner inserts its own scene at index zero.
            yield return SceneManager.LoadSceneAsync("SampleScene");
            yield return null;
            root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
        }

        private void StartLayout(bool social)
        {
            Object.FindAnyObjectByType<PuddingGame>().PreviewLayout(social);
            Assert.That(root.Q("select-stage"), Is.Null);
            Assert.That(root.Q<Label>("version").text, Does.StartWith(social ? "P2.2B" : "P2.2A"));
            Press("start-run");
            Assert.That(root.Q("select-stage"), Is.Null);
            Assert.That(root.Q("post-PT104"), Is.Not.Null);
            Assert.That(root.Q<Button>("open-evening").enabledSelf, Is.False);
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // Test the player's input routing independently of the direct UI Toolkit submissions below.
        [UnityTest]
        public IEnumerator WindowsPointerAndKeyboardCompleteBothLayouts()
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                foreach (bool social in new[] { false, true })
                {
                    Object.FindAnyObjectByType<PuddingGame>().PreviewLayout(social);
                    yield return Click("start-run");
                    foreach (string id in new[] { "PT104", "PT101" })
                    {
                        yield return Click((social ? "connect-" : "post-") + id);
                        if (!social) yield return Click(id == "PT104" ? "start-connection" : "attach-post");
                    }
                    yield return Click("face-LOVE");
                    yield return Click("submit-face");
                    Assert.That(root.panel.focusController.focusedElement, Is.SameAs(root.Q("open-evening")));
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                    foreach (var (id, face) in new[] { ("F105", "LOVE"), ("F103", "LAUGH"),
                        ("F104", "CHEER"), ("F102", "JOIN"), ("F101", "COMFORT") })
                    {
                        yield return Click("letter-" + id);
                        yield return Click("face-" + face);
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
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
            }

            IEnumerator Click(string name)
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
                var position = new Vector2(center.x / root.layout.width * Screen.width,
                    (1 - center.y / root.layout.height) * Screen.height);
                var state = new MouseState { position = position };
                InputSystem.QueueStateEvent(mouse, state);
                yield return null;
                InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, state.WithButton(MouseButton.Left, false));
                yield return null;
                // UI Toolkit dispatches the release and updates keyboard focus after input processing.
                yield return null;
                yield return null;
            }
        }
#endif

        [UnityTest]
        public IEnumerator StableFeedInBothLayouts()
        {
            foreach (bool social in new[] { false, true })
            foreach (float position in new[] { 0f, 0.5f, 1f })
            {
                StartLayout(social);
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
        public IEnumerator BothLayoutsRetainDraftRepliesAndFinishWithSameScore()
        {
            foreach (bool social in new[] { false, true })
            {
                StartLayout(social);
                if (social)
                {
                    Press("toggle-portrait");
                    Press("toggle-portrait");
                }
                OpenDraft(social);
                Press("face-LOVE");
                Press("face-PUDDING");
                Press("face-COLD");
                Press("undo-symbol");
                yield return RoundTrip("compare-PT104", "photo-F103_1");
                Assert.That(root.Q("symbols").childCount, Is.EqualTo(2));
                Press("submit-face");
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("60"));
                Assert.That(root.Q("published-symbols").childCount, Is.EqualTo(2));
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
        public IEnumerator FullDraftCanBeEditedAndSubmitted()
        {
            StartLayout(true);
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
