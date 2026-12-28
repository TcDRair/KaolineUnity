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
            IReadOnlyList<StageRun> history, StageRun current, Action playDay, Action back,
            int previewDay = 0, int previewSelection = 0)
        {
            root.Clear();
            var calendar = art.Panels.Content("CalendarScreen");
            calendar.name = "stage-screen";
            var home = Control("", back, "art-Back", "back-calendar");
            home.tooltip = "타이틀로";
            var left = calendar.Q(className: "dates");
            var grid = Box("calendar-grid");
            left.Add(grid);
            var info = calendar.Q(className: "day-info");
            info.name = "calendar-memory";
            var stats = calendar.Q(className: "day-stats");
            var play = Control("", playDay, "art-StartDay", "play-day");
            var sheet = new SpriteNumber { name = "play-date", pickingMode = PickingMode.Ignore };
            play.Add(sheet);
            var circle = Decor("art-DateCircle");
            for (int i = 1; i <= catalog.calendarDays; i++)
            {
                var date = previewDay > 0 ? (i <= previewDay ? current : null) :
                    current?.Stage.day == i ? current : history.FirstOrDefault(item => item.Stage.day == i);
                VisualElement cell = date == null ? Box("calendar-cell") :
                    Control("", () => Select(date), "calendar-cell", "day-" + i);
                cell.EnableInClassList("last-column", i % 5 == 0);
                cell.EnableInClassList("last-row", i > catalog.calendarDays - 5);
                cell.Add(Number(i, 32));
                if (i < previewDay)
                {
                    var example = catalog.OnDay(i) ?? current.Stage;
                    var picture = example.ResolveArt("Media/" + example.trend.Result(example));
                    if (picture)
                    {
                        var thumb = new Image { image = picture, pickingMode = PickingMode.Ignore };
                        thumb.AddToClassList("day-thumb");
                        cell.Add(thumb);
                    }
                    cell.Add(Decor("art-Tape"));
                }
                else if (date?.Complete == true && date.Upload != null)
                {
                    cell.Add(art.Picture("Media/" + date.Upload.Media, "day-thumb"));
                    cell.Add(Decor("art-Tape"));
                }
                if (i == catalog.calendarDays) cell.Add(Decor("art-CalendarFlag"));
                grid.Add(cell);
            }

            void Select(StageRun data)
            {
                int day = previewSelection > 0 ? previewSelection : data.Stage.day;
                grid.ElementAt(day - 1).Add(circle);
                play.SetEnabled(!data.Complete && (previewDay == 0 || day == previewDay));
                sheet.Set(day.ToString(), 40);
                info.Clear();
                var outcome = data.ResolveNight(catalog);
                info.tooltip = NightScene.IsEnding(outcome) ? NightScene.Title(outcome) : "";

                if (day < previewDay)
                {
                    var thumb = grid.ElementAt(day - 1).Q<Image>(className: "day-thumb");
                    if (thumb != null)
                    {
                        var picture = new Image { image = thumb.image, pickingMode = PickingMode.Ignore };
                        picture.AddToClassList("day-art");
                        info.Add(picture);
                    }
                }
                else if (data.Complete && data.Upload != null)
                {
                    info.Add(art.Picture("Media/" + data.Upload.Media, "day-art"));
                    var symbols = Box("symbol-row day-symbols");
                    foreach (var symbol in data.Upload.Symbols)
                        symbols.Add(art.Picture("Words/" + symbol.words, "mini-symbol"));
                    info.Add(symbols);
                }
                stats.Clear();
                stats.Add(Stat("art-People", data.Complete ? data.InitialFollowers : null, data.Followers));
                stats.Add(Box("stat-divider"));
                var eye = data.Suspicion >= 70 ? "art-Alert" : data.Suspicion >= 30 ? "art-Watching" : "art-Closed";
                stats.Add(Stat(eye, data.Complete ? data.InitialSuspicion : null, data.Suspicion));
            }

            calendar.Add(left);
            calendar.Add(info);
            calendar.Add(stats);
            calendar.Add(play);
            calendar.Add(home);
            Select(current ?? history[history.Count - 1]);
            root.Add(calendar);
            (current != null ? play : home).Focus();
        }

        private static VisualElement Decor(string style)
        {
            var element = Box(style);
            element.pickingMode = PickingMode.Ignore;
            return element;
        }

        private static SpriteNumber Number(int value, int height)
        {
            var digits = new SpriteNumber();
            digits.Set(SpriteNumber.Format(value), height);
            return digits;
        }

        internal static VisualElement Stat(string icon, int? before, int after, int height = 36)
        {
            var line = Box("calendar-stat");
            line.Add(Box("stat-icon " + icon));
            if (before.HasValue)
            {
                line.Add(Number(before.Value, 36));
                line.Add(Box("art-StatArrow"));
            }
            line.Add(Number(after, height));
            return line;
        }
    }
}
