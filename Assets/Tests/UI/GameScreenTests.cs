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
            PlayerPrefs.DeleteKey(SaveService.PlayedKey);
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
            root = Object.FindAnyObjectByType<GameController>().Root;
        }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        // Reuse the same hit tests in headless PlayMode without launching a networked test player.
        [UnityTest]
        public IEnumerator WindowsPointerAndKeyboardCompleteRabbitDay()
        {
#if UNITY_EDITOR
            Button hovered = null;
#else
            var mouse = InputSystem.AddDevice<Mouse>();
            var keyboard = InputSystem.AddDevice<Keyboard>();
#endif
            try
            {
                PlayerPrefs.SetInt(SaveService.PlayedKey, 1);
                yield return Click("start-run");
                yield return Click("opening-skip");
                yield return Click("nickname-ok");
                yield return Click("play-day");
                yield return Click("connect-photo1");
                yield return Click("skip-cut");
                yield return Click("connect-photo3");
                yield return Click("skip-cut");
                yield return Click("write-scraps");
                yield return Click("judge-next");
                yield return Click("face-HAPPY", true);
                Assert.That(root.Q<Label>("draft-caption").text, Is.EqualTo("평범하게 웃는 얼굴"));
                Press("face-HAPPY");
                yield return Click("submit-face");
                yield return Click("open-evening");
                yield return Click("face-HAPPY", true);
                Assert.That(root.Q<Label>("reply-caption").text, Is.EqualTo(StageDefinition.Load().FindFace("HAPPY").tone));
                yield return Click("face-HAPPY");
                yield return Click("submit-face");
                yield return Click("today");
                yield return Click("summary-next");
                Assert.That(root.Q("day-2"), Is.Not.Null);
            }
            finally
            {
#if !UNITY_EDITOR
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
#endif
            }
            IEnumerator Click(string name, bool hoverOnly = false)
            {
                yield return null;
                yield return null;
                var button = root.Q<Button>(name);
                Assert.That(button, Is.Not.Null, name);
                if (name.StartsWith("connect-"))
                {
                    var toggle = ToggleFor(button);
                    RevealPiece(button);
                    if (!button.enabledSelf) yield return Click(toggle.name);
                    RevealPiece(button);
                }
                else button.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(button);
                yield return null;
                Assert.That(button.enabledInHierarchy, Is.True, name);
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

#endif

        private void ReturningPlayer()
        {
            PlayerPrefs.SetInt(SaveService.PlayedKey, 1);
            Press("start-run");
            Press("opening-skip");
            Press("nickname-ok");
        }

        private IEnumerator BeginDraft()
        {
            ReturningPlayer();
            Press("play-day");
            yield return null;
            yield return null;
            Press("connect-photo1");
            Press("connect-photo3");
            Press("write-scraps");
            Press("judge-next");
        }

        [UnityTest]
        public IEnumerator EditingAndRestoringMixedSymbolsPreservesOrder()
        {
            yield return BeginDraft();
            Press("face-HAPPY");
            Press("face-TEAR");
            Press("face-Emoji_Rabbit");
            Press("remove-1");
            Press("editor-close-window");
            Press("write-scraps");
            Press("judge-next");
            Assert.That(root.Q<Label>("draft-count").text, Is.EqualTo("2/30"));
            Press("start-menu");
            Press("to-title");
            Press("load-game");
            Press("play-day");
            Assert.That(root.Q<Label>("draft-count").text, Is.EqualTo("2/30"));
            Press("remove-0");
            Assert.That(root.Q("remove-0").Q<Image>().image.name, Is.EqualTo("Sample_EmojiRabbit"));
            Press("undo-symbol");
            Assert.That(root.Q("remove-0"), Is.Null);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PublishedDayResumesWithoutDoubleScoring()
        {
            yield return BeginDraft();
            Press("face-HAPPY");
            Press("submit-face");
            Assert.That(root.Q("view-feed"), Is.Null);
            var catalog = StageCatalog.Load();
            Assert.That(SaveService.TryReadCalendar(catalog, out _, out var saved), Is.True);
            Assert.That(saved.Run.Followers, Is.EqualTo(40));
            root.Clear();
            new DesktopController(root, Object.FindAnyObjectByType<GameController>().Document.panelSettings, catalog).Show();
            Press("load-game");
            Press("play-day");
            Assert.That(root.Q("submit-face"), Is.Null);
            Assert.That(root.Q("published-post"), Is.Not.Null);
            Press("open-evening");
            Assert.That(root.Q("letter-L10"), Is.Not.Null);
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("40"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator CorruptSaveShowsWarningWithoutOverwritingProgress()
        {
            PlayerPrefs.SetString(slot, "{");
            root.Clear();
            new DesktopController(root, Object.FindAnyObjectByType<GameController>().Document.panelSettings, StageCatalog.Load()).Show();
            Press("load-game");
            Assert.That(root.Q("stage-screen"), Is.Null);
            Assert.That(root.Q<Label>(className: "notice-copy").text, Does.Contain("기록"));
            Press("dialog-ok");
            ReturningPlayer();
            Press("play-day");
            Press("dialog-cancel");
            Assert.That(PlayerPrefs.GetString(slot), Is.EqualTo("{"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator SettingsExitSavesBeforeQuit()
        {
            bool quit = false;
            var catalog = StageCatalog.Load();
            root.Clear();
            new DesktopController(root, Object.FindAnyObjectByType<GameController>().Document.panelSettings, catalog, () =>
            {
                Assert.That(SaveService.TryReadCalendar(catalog, out _, out var saved), Is.True);
                Assert.That(saved.Run.Scraps.At(0).id, Is.EqualTo("photo1"));
                quit = true;
            }).Show();
            ReturningPlayer();
            Press("play-day");
            yield return null;
            yield return null;
            Press("connect-photo1");
            Press("start-menu");
            Press("menu-close");
            Assert.That(quit, Is.False);
            Assert.That(root.Q("remove-scrap-1"), Is.Not.Null);
            Press("start-menu");
            Press("quit-game");
            Assert.That(quit, Is.True);
            yield return null;
        }

        private static Button ToggleFor(Button button)
        {
            var row = button.parent;
            while (!row.ClassListContains("scrap-post")) row = row.parent;
            return row.Q<Button>(className: "post-cut-toggle");
        }

        private void RevealPiece(Button button)
        {
            var scroll = button.GetFirstAncestorOfType<ScrollView>();
            var id = button.name.Substring("connect-".Length);
            var source = root.Q("piece-" + id) ?? root.Q("post-" + id)?.Q(className: "photo-image");
            if (source == null) return;
            scroll.ScrollTo(source);
            scroll.ScrollTo(button);
        }

        private void Press(string name)
        {
            var button = root.Q<Button>(name);
            Assert.That(button, Is.Not.Null, name);
            if (name.StartsWith("connect-"))
            {
                RevealPiece(button);
                if (!button.enabledSelf) Press(ToggleFor(button).name);
            }
            Assert.That(button.enabledInHierarchy, Is.True, name);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
            // Fast-forward cuts for synchronous navigation tests. Pointer tests exercise real time.
            if (name != "skip-cut" && root.Q("skip-cut") != null) Press("skip-cut");
        }
    }
}
