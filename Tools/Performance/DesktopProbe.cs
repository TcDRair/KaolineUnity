// Injected only into exported snapshots by Measure-Desktop.ps1.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Kaoline.Tests
{
    public sealed class DesktopProbe
    {
        private VisualElement root;
        private readonly List<string> rows = new() { "iteration,action,milliseconds,heapDelta,collections" };
        private int iteration;

        private void Press(string name)
        {
            var button = root.Q<Button>(name);
            Assert.That(button != null && button.enabledInHierarchy, Is.True, name);
            using var evt = NavigationSubmitEvent.GetPooled();
            evt.target = button;
            button.SendEvent(evt);
        }

        private void Measure(string action, Action input)
        {
            // Unity Mono can return zero from GetAllocatedBytesForCurrentThread.
            // Record managed heap movement, with collections marked separately.
            int collections = GC.CollectionCount(0);
            long bytes = Profiler.GetMonoUsedSizeLong();
            long start = Stopwatch.GetTimestamp();
            input();
            long elapsed = Stopwatch.GetTimestamp() - start;
            bytes = Profiler.GetMonoUsedSizeLong() - bytes;
            if (iteration >= 0)
                rows.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:F4},{3},{4}",
                    iteration, action, elapsed * 1000d / Stopwatch.Frequency, bytes,
                    GC.CollectionCount(0) - collections));
        }

        [UnityTest]
        public IEnumerator RepeatDay()
        {
            yield return SceneManager.LoadSceneAsync("SampleScene");
            yield return null;
            root = UnityEngine.Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Press("start-run");
            Press("play-day");
            int elements = root.Query<VisualElement>().ToList().Count;
            var replies = new[] { ("F105", "LOVE"), ("F103", "LAUGH"), ("F104", "CHEER"),
                                  ("F102", "JOIN"), ("F101", "COMFORT") };
            for (iteration = -2; iteration < 9; iteration++)
            {
                yield return null;
                Measure("scrap", () => { Press("connect-PT104"); Press("connect-PT101"); });
                Measure("compose", () => Press("dialog-ok"));
                yield return null;
                Measure("symbols30", () => { for (int i = 0; i < 30; i++) Press("face-LOVE"); });
                Measure("upload", () => Press("submit-face"));
                yield return null;
                foreach (var (letter, face) in replies)
                {
                    Measure("select", () => Press("letter-" + letter));
                    Press("face-" + face);
                    Measure("answer", () => Press("submit-face"));
                    yield return null;
                }
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("135"));
                Measure("calendar", () => Press("today"));
                Press("play-day");
                Measure("restart", () => Press("dialog-ok"));
                Assert.That(root.Q<Label>("followers").text, Is.EqualTo("0"));
                Assert.That(root.Query<VisualElement>().ToList().Count, Is.EqualTo(elements));
            }
            File.WriteAllLines(Path.Combine(Application.dataPath, "..", "profile.csv"), rows);
        }
    }
}
