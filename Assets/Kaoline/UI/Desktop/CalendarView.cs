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
            left.Add(Decor("calendar-title-icon art-CalendarIcon"));
            stats.Add(Decor("calendar-title-icon art-StatusIcon"));
            var picked = Box("art-PickedDay");
            picked.name = "picked-day";
            var pickedNumber = new SpriteNumber();
            picked.Add(pickedNumber);
            var play = Control("", playDay, "art-StartDay", "play-day");
            var sheet = new SpriteNumber { name = "play-date", pickingMode = PickingMode.Ignore };
            play.Add(sheet);
            int nextDay = previewDay > 0 ? previewDay : current?.Stage.day ?? 0;
            play.SetEnabled(nextDay > 0 && (previewDay > 0 || current?.Complete == false));
            if (nextDay > 0) sheet.Set(nextDay.ToString(), 20);
            var selected = Decor("calendar-date-back art-DateSelected");
            for (int i = 1; i <= catalog.calendarDays; i++)
            {
                int cellDay = i;
                var date = previewDay > 0 ? (cellDay <= previewDay ? current : null) :
                    nextDay == cellDay ? current : history.FirstOrDefault(item => item.Stage.day == cellDay);
                VisualElement cell = date == null ? Box("calendar-cell") :
                    Control("", () => Select(cellDay, date), "calendar-cell", "day-" + cellDay);
                cell.EnableInClassList("last-column", i % 5 == 0);
                cell.EnableInClassList("last-row", i > catalog.calendarDays - 5);
                if (date != null) cell.Add(Decor("calendar-date-back art-DateOpen"));
                cell.Add(Number(i, 20, pale: date == null));
                var picture = i < previewDay
                    ? PreviewImage(catalog.OnDay(i) ?? current.Stage)
                    : date?.Complete == true && date.Upload != null
                        ? date.Stage.ResolveArt("Media/" + date.Upload.Media)
                        : null;
                if (picture)
                {
                    cell.Add(Decor("day-thumb-frame art-DayThumbFrame"));
                    cell.Add(Picture(picture, "day-thumb"));
                    cell.Add(Decor("art-Tape"));
                }
                if (i == catalog.calendarDays) cell.Add(Decor("art-CalendarFlag"));
                grid.Add(cell);
            }

            void Select(int day, StageRun data)
            {
                var cell = grid.ElementAt(day - 1);
                selected.RemoveFromHierarchy();
                cell.Insert(cell.Q(className: "art-DateOpen") != null ? 1 : 0, selected);
                pickedNumber.Set(day.ToString(), 20);
                info.Clear();
                info.Add(Decor("calendar-title-icon art-CalendarPhotoIcon"));
                var outcome = data.ResolveNight(catalog);
                info.tooltip = NightScene.IsEnding(outcome) ? NightScene.Title(outcome) : "";

                var thumb = grid.ElementAt(day - 1).Q<Image>(className: "day-thumb");
                var artFrame = Box("day-art-frame art-DayArtFrame");
                if (thumb != null) artFrame.Add(Picture(thumb.image, "day-art"));
                info.Add(artFrame);
                if (day >= previewDay && data.Complete && data.Upload != null)
                {
                    var symbols = Box("symbol-row day-symbols");
                    foreach (var symbol in data.Upload.Symbols)
                        symbols.Add(Picture(data.Stage.ResolveArt("Words/" + symbol.words), "mini-symbol"));
                    info.Add(symbols);
                }
                while (stats.childCount > 1) stats.RemoveAt(1);
                stats.Add(Stat("art-People", data.Complete ? data.InitialFollowers : null, data.Followers));
                stats.Add(Box("stat-divider"));
                var eye = data.Suspicion >= 70 ? "art-Alert" : data.Suspicion >= 30 ? "art-Watching" : "art-Closed";
                stats.Add(Stat(eye, data.Complete ? data.InitialSuspicion : null, data.Suspicion));
            }

            calendar.Add(left);
            calendar.Add(info);
            calendar.Add(stats);
            calendar.Add(picked);
            calendar.Add(play);
            calendar.Add(home);
            var initial = current ?? history.LastOrDefault();
            if (initial != null)
                Select(previewSelection > 0 ? previewSelection : initial.Stage.day, initial);
            root.Add(calendar);
            (current != null ? play : home).Focus();
        }

        private static UnityEngine.Texture PreviewImage(StageDefinition stage) =>
            stage.ResolveArt("Media/" + stage.trend.Result(stage));

        private static Image Picture(UnityEngine.Texture texture, string style)
        {
            var image = new Image { image = texture, pickingMode = PickingMode.Ignore };
            image.AddToClassList(style);
            return image;
        }

        private static VisualElement Decor(string style)
        {
            var element = Box(style);
            element.pickingMode = PickingMode.Ignore;
            return element;
        }

        private static SpriteNumber Number(int value, int height, bool pale = false)
        {
            var digits = new SpriteNumber();
            digits.Set(SpriteNumber.Format(value), height, pale);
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
