using System;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class CalendarView
    {
        public static void Show(VisualElement root, StageArt art, StageDefinition stage,
            StageRun snapshot, bool inGame, Action playDay)
        {
            var previous = root.ElementAt(0);
            previous.RemoveFromHierarchy();
            var calendar = Box("calendar");
            calendar.name = "stage-screen";
            var top = Box("calendar-heading");
            top.Add(Control("←  뒤로가기", () =>
            {
                calendar.RemoveFromHierarchy();
                root.Add(previous);
                previous.Q<Button>(inGame ? "today" : "start-run").Focus();
            }, "quiet", "back-calendar"));
            top.Add(Text("1월", "calendar-number"));
            var body = Box("calendar-body");
            var left = Box("dates");
            left.Add(top);
            var weekdays = Box("weekdays");
            foreach (var name in new[] { "일", "월", "화", "수", "목", "금", "토" })
                weekdays.Add(Text(name, "weekday"));
            left.Add(weekdays);
            var grid = Box("days");
            left.Add(grid);
            body.Add(left);
            var info = Box("day-info");
            var stages = stage.day > 1 ? StageCatalog.Load().Stages : Array.Empty<StageDefinition>();
            for (int i = 1; i <= 20; i++)
            {
                if (i == stage.day)
                    grid.Add(Control(i.ToString(), () => Select(stage, snapshot, inGame), "primary", "day-" + i));
                else if (i < stage.day && Array.Find(stages, item => item.day == i) is StageDefinition past &&
                    SaveService.Preview(past, completed: true) is StageRun saved)
                    grid.Add(Control(i.ToString(), () => Select(past, saved, true), "quiet", "day-" + i));
                else grid.Add(Text(i.ToString(), "date-cell"));
            }

            void Select(StageDefinition selected, StageRun data, bool review)
            {
                info.Clear();
                foreach (var cell in grid.Children())
                    cell.EnableInClassList("selected-date", cell.name == "day-" + selected.day);
                calendar.Q<Button>("play-day").SetEnabled(selected == stage);
                info.Add(Text(review ? selected.day + "일 트렌드" : "오늘의 트렌드", "meta"));
                info.Add(Text(selected.title, "day-title"));
                if (review && data?.Upload != null)
                {
                    info.Add(Text("내 게시물", "post-heading"));
                    var symbols = Box("symbol-row day-symbols");
                    foreach (var symbol in data.Upload.Symbols)
                        symbols.Add(art.Picture("Words/" + symbol.words, "mini-symbol"));
                    info.Add(symbols);
                    info.Add(art.Picture("Media/" + data.Upload.Media, "day-art"));
                }
                info.Add(Box("spacer"));
                var stats = Box("day-stats");
                foreach (var (icon, label, value) in new[] { ("heart", "팔로워", data?.Followers ?? 0), ("eye", "의심도", data?.Suspicion ?? 0) })
                {
                    var line = Box("day-stat");
                    line.Add(art.Picture("Desk/" + icon, "tiny-icon"));
                    line.Add(Text($"{label}   0 → {value} ({StatusView.Signed(value)})", "stat-copy"));
                    stats.Add(line);
                }
                info.Add(stats);
            }
            body.Add(info);
            calendar.Add(body);
            var keys = Box("notice-keys");
            var play = Control(inGame ? "다시 시작" : "첫날 시작", playDay, "primary", "play-day");
            keys.Add(play);
            calendar.Add(keys);
            Select(stage, snapshot, inGame);
            root.Add(calendar);
            play.Focus();
        }
    }
}
