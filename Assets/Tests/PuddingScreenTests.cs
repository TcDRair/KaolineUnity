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

        private static void Press(VisualElement root, string name)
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
