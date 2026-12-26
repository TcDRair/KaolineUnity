using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class CalendarView
    {
        public static void Show(VisualElement root, StageArt art, StageCatalog catalog,
            IReadOnlyList<StageRun> history, StageRun current, bool resume, Action playDay, Action back)
        {
            root.Clear();
            var calendar = Box("calendar");
            calendar.name = "stage-screen";
            var top = Box("calendar-heading");
            top.Add(Control("←  타이틀로", back, "quiet", "back-calendar"));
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
            var play = Control("", playDay, "primary", "play-day");
            for (int i = 1; i <= catalog.calendarDays; i++)
            {
                var date = history.FirstOrDefault(item => item.Stage.day == i);
                if (current?.Stage.day == i)
                    grid.Add(Control(i.ToString(), () => Select(current), "primary", "day-" + i));
                else if (date != null)
                {
                    var button = Control(i.ToString(), () => Select(date), "quiet completed-date", "day-" + i);
                    button.Add(art.Picture("Media/" + date.Upload.Media, "day-thumb"));
                    grid.Add(button);
                }
                else grid.Add(Text(i.ToString(), "date-cell"));
            }

            void Select(StageRun data)
            {
                var selected = data.Stage;
                bool review = data.Complete;
                info.Clear();
                foreach (var cell in grid.Children())
                    cell.EnableInClassList("selected-date", cell.name == "day-" + selected.day);
                play.SetEnabled(!review);
                play.text = review ? "완료한 날짜" : selected.DayLabel + (resume ? " 이어서" : " 시작");
                info.Add(Text(review ? selected.day + "일 트렌드" : "오늘의 트렌드", "meta"));
                info.Add(Text(selected.title, "day-title"));
                var outcome = data.ResolveNight(catalog);
                if (NightScene.IsEnding(outcome))
                    info.Add(Text(NightScene.Title(outcome), "ending-stamp", "ending-record"));
                if (data.Upload != null)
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
                foreach (var (icon, label, before, value) in new[] { ("heart", "팔로워", data.InitialFollowers, data.Followers), ("eye", "의심도", data.InitialSuspicion, data.Suspicion) })
                {
                    var line = Box("day-stat");
                    line.Add(art.Picture("Desk/" + icon, "tiny-icon"));
                    var summary = review ? $"{before} → {value} ({StatusView.Signed(value - before)})" : value.ToString();
                    line.Add(Text($"{label}   {summary}", "stat-copy"));
                    stats.Add(line);
                }
                info.Add(stats);
            }
            body.Add(info);
            calendar.Add(body);
            var keys = Box("notice-keys");
            keys.Add(play);
            calendar.Add(keys);
            Select(current ?? history[history.Count - 1]);
            root.Add(calendar);
            if (current != null) play.Focus();
            else calendar.Q<Button>("back-calendar").Focus();
        }
    }
}
