using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Kaoline.Tests
{
    public sealed partial class PuddingScreenTests
    {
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
                Press("detail-PT101");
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
                Assert.That(root.Q("title-screen"), Is.Null);
                Assert.That(root.Q("dialog-overlay"), Is.Null);
                Press("back-calendar");
                Press("start-run");
                Press("play-day");
                yield return Frame("Feed");
                Assert.That(root.Q("scrap-3").enabledSelf, Is.False);
                Assert.That(root.Q("sns-2").enabledSelf, Is.False);
                Assert.That(root.Q("sns-3").enabledSelf, Is.False);
                Assert.That(root.Q("calendar"), Is.Null);
                Press("maximize");
                Assert.That(root.Q("desktop-frame").ClassListContains("maximized"), Is.True);
                Press("maximize");
                Press("connect-PT101");
                Press("minimize");
                Assert.That(root.Q("puzzle").style.display.value, Is.EqualTo(DisplayStyle.None));
                Press("sns");
                Assert.That(root.Q("puzzle").style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Press("remove-scrap-1");
                Assert.That(root.Q<Label>("puzzle-result").text, Is.EqualTo("0 / 2"));
                Press("connect-PT104");
                Press("connect-PT103");
                yield return Frame("Warning");
                Assert.That(root.Q("dialog-overlay"), Is.Not.Null);
                Press("dialog-ok");
                Assert.That(root.Q<Label>("anchor-label").text, Does.Contain("1/2"));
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
                Press("quote-PT101");
                Press("back-to-quote");
                Assert.That(root.Q("symbols").childCount, Is.EqualTo(2));
                for (int i = 2; i < 30; i++) Press("face-LOVE");
                Assert.That(root.Q<Button>("face-LOVE").enabledSelf, Is.False);
                yield return Frame("Full");
                Press("submit-face");
                yield return Frame("NightStart");
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("60"));
                Assert.That(root.Q("open-evening"), Is.Null);
                Press("letter-F105");
                Press("face-LOVE");
                Press("letter-F103");
                Assert.That(root.Q<Button>("submit-face").enabledSelf, Is.False);
                Press("letter-F105");
                Press("submit-face");
                yield return Frame("FirstAnswer");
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
                CheckResultInView();
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("135"));
                Assert.That(root.Q<Label>("day-summary").text, Does.Contain("135"));
                Press("today");
                yield return Frame("Review");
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
