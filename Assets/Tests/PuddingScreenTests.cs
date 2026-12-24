using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Kaoline.Tests
{
    public sealed class PuddingScreenTests
    {
        [UnityTest]
        public IEnumerator StartSceneSupportsComparisonUploadCitationAndACompleteReply()
        {
            yield return SceneManager.LoadSceneAsync(0);
            yield return null;
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;

            Press(root, "start-run");
            Press(root, "open-evening");
            Assert.That(root.Q("confirm-evening"), Is.Not.Null);
            Press(root, "cancel-evening");
            Press(root, "post-T106");
            Press(root, "start-connection");
            Press(root, "post-T105");
            Press(root, "attach-post");
            Assert.That(root.Q("retry-connection"), Is.Not.Null);
            Press(root, "retry-connection");
            Press(root, "post-T104");
            Press(root, "attach-post");
            Assert.That(root.Q<Button>("submit-face").enabledSelf, Is.False);
            Press(root, "face-SMILE");
            Press(root, "submit-face");
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("650"));
            Press(root, "open-evening");
            Press(root, "quote-T102");
            Press(root, "photo-T102");
            Assert.That(root.Q("dialog-overlay"), Is.Not.Null);
            Press(root, "close-photo");
            Press(root, "back-to-quote");
            Press(root, "face-COMFORT");
            Press(root, "submit-face");
            Assert.That(root.Q<Label>("reply-verdict").text, Does.StartWith("슈퍼 정답"));
            Assert.That(root.Q("photo-F101_after"), Is.Not.Null);
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("720"));
            Press(root, "restart");
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("0"));

            Press(root, "open-evening");
            Press(root, "confirm-evening");
            Press(root, "skip-letter");
            Assert.That(root.Q("reply-verdict"), Is.Not.Null);
            Assert.That(root.Q("submit-face"), Is.Null);
        }

        [UnityTest]
        public IEnumerator DraftSurvivesOriginalAndResetsOnRestart()
        {
            yield return SceneManager.LoadSceneAsync(0);
            yield return null;
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Press(root, "start-run");
            OpenDraft(root);
            Press(root, "face-SMILE");
            var card = root.Q<Button>(className: "comparison-card");
            yield return CheckReturn(root, card, "SMILE");
            Press(root, "submit-face");
            Press(root, "open-evening");
            Assert.That(root.Q<Button>("submit-face").enabledSelf, Is.False);
            Press(root, "skip-letter");
            Press(root, "restart");
            OpenDraft(root);
            Assert.That(root.Q<Button>("submit-face").enabledSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator ReplySurvivesOriginal()
        {
            yield return SceneManager.LoadSceneAsync(0);
            yield return null;
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Press(root, "start-run");
            Press(root, "open-evening");
            Press(root, "confirm-evening");
            Press(root, "face-COMFORT");
            yield return CheckReturn(root, root.Q<Button>("quote-T102"), "COMFORT");
            Press(root, "submit-face");
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("70"));
        }

        [UnityTest]
        public IEnumerator CompleteOriginalPilotOriginalWithoutReloadingTheScene()
        {
            yield return SceneManager.LoadSceneAsync(0);
            yield return null;
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Press(root, "start-run");
            CompleteOriginal(root);
            Press(root, "select-stage");
            Press(root, "stage-pudding-pilot");
            Assert.That(root.Q("post-T106"), Is.Null);
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("0"));
            Assert.That(root.Q<Button>("open-evening").enabledSelf, Is.False);
            var card = root.Q<Button>("post-PT104");
            Assert.That(card.Q<Image>("photo").image.name, Is.EqualTo("F103_1"));
            Assert.That(card.Q<Label>("meta").text, Does.StartWith("10:07"));
            Submit(card);
            Assert.That(root.Q("photo-F103_1").Q<Image>().image, Is.SameAs(card.Q<Image>("photo").image));
            Press(root, "start-connection");
            Press(root, "post-PT101");
            Press(root, "attach-post");
            Assert.That(root.Q<Button>("submit-face").enabledSelf, Is.True);
            Assert.That(root.Q("symbols").childCount, Is.Zero);
            Press(root, "face-PUDDING");
            Press(root, "face-LOVE");
            Press(root, "face-COLD");
            Press(root, "undo-symbol");
            Press(root, "compare-PT104");
            Press(root, "back-to-quote");
            Assert.That(root.Q("symbols").childCount, Is.EqualTo(2));
            Press(root, "submit-face");
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("60"));
            Press(root, "open-evening");
            Assert.That(root.Q("face-PUDDING"), Is.Null);
            Assert.That(root.Q("skip-letter"), Is.Null);
            Press(root, "face-COMFORT");
            Press(root, "letter-F105");
            Assert.That(root.Q<Button>("submit-face").enabledSelf, Is.False);
            foreach (var (id, face) in new[] { ("F105", "LOVE"), ("F103", "LAUGH"), ("F104", "CHEER"),
                ("F102", "JOIN"), ("F101", "COMFORT") })
            {
                Assert.That(root.Q("restart"), Is.Null);
                Press(root, "letter-" + id);
                if (id != "F101") Press(root, "face-" + face);
                Assert.That(root.Q("face-" + face).ClassListContains("chosen"), Is.True);
                Press(root, "submit-face");
                Assert.That(root.Q<Label>("reply-verdict").text, Is.EqualTo("슈퍼 정답"));
                Assert.That(root.Q("photo-" + id + "_after"), Is.Not.Null);
                Assert.That(root.Q("submit-face"), Is.Null);
                yield return null;
            }
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("135"));
            Press(root, "restart");
            Press(root, "post-PT101");
            Press(root, "start-connection");
            Press(root, "post-PT104");
            Press(root, "attach-post");
            Press(root, "submit-face");
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("40"));
            Press(root, "open-evening");
            Assert.That(root.Q<Button>("submit-face").enabledSelf, Is.False);
            Press(root, "select-stage");
            Press(root, "stage-pudding-original");
            Assert.That(root.Q("post-PT101"), Is.Null);
            Assert.That(root.Q("post-T104").Q<Image>("photo").image.name, Is.EqualTo("T104"));
            CompleteOriginal(root);
        }

        private static void CompleteOriginal(VisualElement root)
        {
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("0"));
            OpenDraft(root);
            Assert.That(root.Q<Button>("submit-face").enabledSelf, Is.False);
            Press(root, "face-SMILE");
            Press(root, "submit-face");
            Press(root, "open-evening");
            Press(root, "face-COMFORT");
            Press(root, "submit-face");
            Assert.That(root.Q<Label>("followers").text, Is.EqualTo("720"));
            Assert.That(root.Q("restart"), Is.Not.Null);
        }

        private static void OpenDraft(VisualElement root)
        {
            Press(root, "post-T106");
            Press(root, "start-connection");
            Press(root, "post-T104");
            Press(root, "attach-post");
        }

        private static IEnumerator CheckReturn(VisualElement root, Button link, string face)
        {
            yield return null;
            yield return null;
            var reader = root.Q<ScrollView>("reader");
            reader.verticalScroller.value = 120;
            var offset = reader.scrollOffset.y;
            Submit(link);
            yield return null;
            Press(root, "back-to-quote");
            yield return null;
            yield return null;
            yield return null;
            Assert.That(root.Q<Button>("face-" + face).ClassListContains("chosen"), Is.True);
            Assert.That(root.Q<Button>("submit-face").enabledSelf, Is.True);
            Assert.That(root.panel.focusController.focusedElement, Is.SameAs(link));
            Assert.That(root.Q<ScrollView>("reader").scrollOffset.y, Is.EqualTo(offset).Within(1));
        }

        private static void Press(VisualElement root, string name)
        {
            var button = root.Q<Button>(name);
            Assert.That(button, Is.Not.Null, name);
            Assert.That(button.enabledInHierarchy, Is.True, name);
            Submit(button);
        }

        private static void Submit(Button button)
        {
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }
    }
}
