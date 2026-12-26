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
            if (delta != 0)
            {
                var chip = Text(Signed(delta), "meter-change " + Tone(delta, positiveIsGood), name + "-delta");
                meter.Add(chip);
                chip.schedule.Execute(() => chip.AddToClassList("faded")).ExecuteLater(3500);
            }
            return meter;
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

        internal static void Refresh(VisualElement root, StageArt art, StageRun run, ScoreChange change, int followerGoal)
        {
            var stats = root.Q("desk-stats");
            stats.Clear();
            void Stat(string icon, string title, int value, string name, int delta, bool good)
            {
                var meter = Meter(title, value, name, delta, good);
                meter.Insert(0, art.Picture("Desk/" + icon, "tiny-icon"));
                if (name == "suspicion")
                {
                    var amount = meter.Q<Label>(name);
                    amount.name = name + "-ratio";
                    amount.text = $"{value}%";
                }
                else if (followerGoal > 0)
                {
                    int percent = Mathf.RoundToInt(100f * value / followerGoal);
                    meter.Add(Text($"{percent}%", "ratio", name + "-ratio"));
                }
                stats.Add(meter);
            }
            Stat("heart", "팔로워", run.Followers, "followers", change.Followers - change.OldFollowers, true);
            Stat("eye", "의심도", run.Suspicion, "suspicion", change.Suspicion - change.OldSuspicion, false);
            root.Q<Label>("heart-key").text = $"팔로워 {run.Followers}";
            root.Q<Label>("eye-key").text = $"의심도 {run.Suspicion}";
            RefreshHistory(root, run, followerGoal);
        }

        private static void RefreshHistory(VisualElement root, StageRun run, int followerGoal)
        {
            var chart = root.Q("history");
            chart.Clear();
            var plot = Box("history-plot");
            chart.Add(plot);
            var tip = Text("", "history-tip", "history-tip");
            tip.pickingMode = PickingMode.Ignore;
            tip.style.display = DisplayStyle.None;
            var peak = Mathf.Max(1, run.UploadChange.Followers, run.Followers);
            foreach (var id in run.ReplyOrder) peak = Mathf.Max(peak, run.ReplyChange(id).Followers);
            AddSeries("heart", run.UploadChange.Followers, run.Followers, followerGoal > 0 ? followerGoal : peak);
            AddSeries("eye", run.UploadChange.Suspicion, run.Suspicion, 100);
            plot.Add(tip);

            void AddSeries(string key, int day, int night, int max)
            {
                float start = 1f - Mathf.Clamp01((float)day / max);
                float end = 1f - Mathf.Clamp01((float)night / max);
                Node(false, start);
                if (!run.IsEvening) return;
                Node(true, end);
                plot.generateVisualContent += context =>
                {
                    var rect = plot.contentRect;
                    var pen = context.painter2D;
                    pen.strokeColor = chart.parent.Q<Label>(key + "-key").resolvedStyle.color;
                    pen.lineWidth = 3;
                    pen.BeginPath();
                    pen.MoveTo(new Vector2(0, rect.height * start));
                    pen.LineTo(new Vector2(rect.width, rect.height * end));
                    pen.Stroke();
                };

                void Node(bool evening, float y)
                {
                    var point = Box("history-node");
                    point.name = key + (evening ? "-night" : "-day");
                    point.style.left = Length.Percent(evening ? 100 : 0);
                    point.style.top = Length.Percent(100 * y);
                    plot.Add(point);
                    void Show()
                    {
                        tip.text = evening ? $"밤   팔로워 {run.Followers}   의심도 {run.Suspicion}" :
                            $"낮   팔로워 {run.UploadChange.Followers}   의심도 {run.UploadChange.Suspicion}";
                        tip.style.top = Length.Percent(100 * y);
                        tip.style.left = evening ? StyleKeyword.Auto : new StyleLength(-16);
                        tip.style.right = evening ? new StyleLength(-16) : StyleKeyword.Auto;
                        tip.style.display = DisplayStyle.Flex;
                    }
                    point.RegisterCallback<PointerEnterEvent>(_ => Show());
                    point.RegisterCallback<ClickEvent>(_ => Show());
                    point.RegisterCallback<PointerLeaveEvent>(_ => tip.style.display = DisplayStyle.None);
                }
            }
        }
    }
}
