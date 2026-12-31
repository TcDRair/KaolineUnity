using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class StatusView
    {
        internal static string Signed(int delta) => delta.ToString("+0;-0;0");

        internal static string Tone(int delta, bool positiveIsGood) =>
            (delta > 0) == positiveIsGood ? "gain" : "loss";

        internal static VisualElement Meter(string title, int value, string name, int delta, bool positiveIsGood)
        {
            var meter = Box("meter");
            meter.Add(Text(title, "meta"));
            meter.Add(Text(value.ToString(), "meter-value", name));
            ShowDelta(meter, name, delta, positiveIsGood);
            return meter;
        }

        private static void ShowDelta(VisualElement meter, string name, int delta, bool positiveIsGood)
        {
            meter.Q(name + "-delta")?.RemoveFromHierarchy();
            if (delta != 0)
            {
                var chip = Text(Signed(delta), "meter-change " + Tone(delta, positiveIsGood), name + "-delta");
                meter.Add(chip);
                chip.schedule.Execute(() => chip.AddToClassList("faded")).ExecuteLater(3500);
            }
        }

        internal static VisualElement ChangeLine(ScoreChange change, string reason)
        {
            var line = Box("change-line");
            if (change.Bonus != 0) reason += " · 보너스 " + Signed(change.Bonus) + " 포함";
            line.Add(Text(reason, "change-reason"));
            void Add(string title, string name, int from, int to, bool positiveIsGood)
            {
                if (from == to) return;
                int delta = to - from;
                line.Add(Text($"{title} {from} → {to} ({Signed(delta)})",
                    "change-value " + Tone(delta, positiveIsGood), name + "-change"));
            }
            Add("팔로워", "followers", change.OldFollowers, change.Followers, true);
            Add("의심도", "suspicion", change.OldSuspicion, change.Suspicion, false);
            return line;
        }

        internal static void Refresh(VisualElement root, StageRun run, ScoreChange change, int followerGoal, IReadOnlyList<StageRun> completedDays)
        {
            var stats = root.Q("desk-stats");
            var label = stats.Q<Label>("followers");
            label.text = run.Followers.ToString();
            label.style.display = DisplayStyle.None;
            var digits = stats.Q<SpriteNumber>("followers-digits");
            if (digits == null)
            {
                digits = new SpriteNumber { name = "followers-digits" };
                label.parent.Insert(label.parent.IndexOf(label), digits);
            }
            digits.Set(SpriteNumber.Format(run.Followers));
            if (stats.Q("goal-flag") == null)
            {
                var flag = Box("art-Flag");
                flag.name = "goal-flag";
                stats.Q("followers-meter").Add(flag);
                stats.Q("followers-meter").Add(Box("art-FollowerUnderline"));
            }
            var eye = stats.Q("suspicion-icon");
            stats.Q("followers-fill").style.width = Length.Percent(100 * Mathf.Clamp01((float)run.Followers / (followerGoal > 0 ? followerGoal : 100)));
            stats.Q("suspicion-fill").style.width = Length.Percent(Mathf.Clamp(run.Suspicion, 0, 100));
            eye.EnableInClassList("art-Watching", run.Suspicion >= 30 && run.Suspicion < 70);
            eye.EnableInClassList("art-Alert", run.Suspicion >= 70);
            var chart = root.Q("history");
            chart.Clear();
            DrawFollowers(chart, completedDays, run, followerGoal);
        }

        private const int MiniNodeLimit = 6;

        internal static float FollowerX(int index, int count, bool mini) =>
            mini ? (MiniNodeLimit - count + index) / (float)(MiniNodeLimit - 1)
                : count == 1 ? 1 : (float)index / (count - 1);

        internal static List<int> FollowerValues(IReadOnlyList<StageRun> history, StageRun current)
        {
            var values = new List<int> { 0 };
            void AddDay(StageRun day)
            {
                if (day.Upload != null) values.Add(day.UploadChange.Followers);
                if (day.Complete) values.Add(day.Followers);
            }

            foreach (var day in history) AddDay(day);
            if (current != null)
            {
                AddDay(current);
                if (values.Count > MiniNodeLimit) values.RemoveRange(0, values.Count - MiniNodeLimit);
            }
            return values;
        }

        internal static void DrawFollowers(VisualElement chart, IReadOnlyList<StageRun> history,
            StageRun current, int followerGoal)
        {
            var values = FollowerValues(history, current);
            int count = values.Count;
            bool mini = current != null;

            var plot = Box("history-plot");
            chart.Add(plot);
            float peak = Mathf.Max(1, followerGoal);
            foreach (int value in values) peak = Mathf.Max(peak, value);
            var points = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                float x = FollowerX(i, count, mini);
                float y = 1 - values[i] / peak;
                points[i] = new Vector2(x, y);
            }
            var dot = Box("follower-dot");
            dot.style.left = Length.Percent(100);
            dot.style.top = Length.Percent(points[count - 1].y * 100);
            plot.Add(dot);
            if (count < 2) return;
            plot.generateVisualContent += context =>
            {
                var pen = context.painter2D;
                pen.strokeColor = new Color32(100, 68, 174, 255);
                pen.lineWidth = mini ? 3 : 4;
                pen.BeginPath();
                pen.MoveTo(Vector2.Scale(points[0], plot.contentRect.size));
                for (int i = 1; i < count; i++) pen.LineTo(Vector2.Scale(points[i], plot.contentRect.size));
                pen.Stroke();
            };
        }
    }
}
