using System;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    public sealed partial class GameController
    {
        private const string SaveKey = "Kaoline.P3.pudding";
        private VisualElement screen;
        private DesktopWindows windows;
        private bool showGraph = true;
        private bool puzzleHidden;

        private void SetupDesktop()
        {
            screen = root;
            screen.AddToClassList("monitor");
            screen.styleSheets.Add(Resources.Load<StyleSheet>(ResourceRoot + "Desktop"));
            panelSettings.referenceResolution = new Vector2Int(1440, 1080);
            panelSettings.screenMatchMode = PanelScreenMatchMode.Expand;
            root = Box("desk social dense");
            root.name = "desktop";
            screen.Add(root);
            overlay = new Overlay(root);
            DesktopTitle();
        }

        private void Wallpaper(bool night)
        {
            root.EnableInClassList("night", night);
            root.style.backgroundImage = art.Load(night ? "Desk/night" : "Desk/day");
        }

        private VisualElement Window(string title, string classes)
        {
            var panel = Box("pixel-window " + classes);
            var bar = Box("window-bar");
            bar.Add(art.Picture("Desk/star", "tiny-icon"));
            bar.Add(Text(title, "bar-title"));
            bar.Add(Text("KAOLINE   /   P3", "window-id"));
            panel.Add(bar);
            return panel;
        }

        private void DesktopTitle()
        {
            root.Clear();
            Wallpaper(false);
            var title = Box("title-window");
            title.name = "title-screen";
            var cover = Box("cover");
            cover.Add(art.Picture("Media/hero", "cover-portrait"));
            var copy = Box("cover-text");
            copy.Add(Text("KAOLINE", "logo"));
            cover.Add(copy);
            title.Add(cover);
            var actions = Box("title-keys");
            var start = Control("시작하기", () => Calendar(false), "primary", "start-run");
            var load = Control("이어하기", LoadGame, "load", "load-game");
            load.SetEnabled(PlayerPrefs.HasKey(SaveKey));
            actions.Add(start);
            actions.Add(load);
            actions.Add(Control("종료", Quit, "exit", "quit-game"));
            title.Add(actions);
            root.Add(title);
#if UNITY_EDITOR || DEBUG || UNITY_INCLUDE_TESTS
            title.Add(Control("이전 화면 비교", ComparisonMode, "compare-mode", "comparison-mode"));
#endif
            start.Focus();
        }

        private void ComparisonMode()
        {
            layout = Layout.B;
            screen.Clear();
            root = screen;
            root.RemoveFromClassList("monitor");
            var settings = Resources.Load<PanelSettings>(ResourceRoot + "GamePanelSettings");
            panelSettings.referenceResolution = settings.referenceResolution;
            panelSettings.screenMatchMode = settings.screenMatchMode;
            overlay = new Overlay(root);
            ShowTitle();
        }

        private void Quit()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            Notice("게임 종료", "이 탭을 닫으면 게임이 종료됩니다.", "확인");
#elif UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void Notice(string title, string description, string action, Action next = null, bool cancel = false)
        {
            var dialog = Window(title, "notice");
            dialog.Add(Text(description, "notice-copy"));
            var keys = Box("notice-keys");
            if (cancel) keys.Add(Control("취소", overlay.Close, "quiet", "dialog-cancel"));
            var ok = Control(action, () => { overlay.Close(); next?.Invoke(); }, "primary", "dialog-ok");
            keys.Add(ok);
            dialog.Add(keys);
            overlay.Show(dialog, ok);
        }

        private void Calendar(bool inGame)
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
            var snapshot = run;
            if (!inGame)
                StageSaveData.TryLoad(PlayerPrefs.GetString(SaveKey), stage, out snapshot, out _, out _);
            var stages = stage.day > 1 ? StageCatalog.Load().Stages : Array.Empty<StageDefinition>();
            for (int i = 1; i <= 20; i++)
            {
                if (i == stage.day)
                    grid.Add(Control(i.ToString(), () => Select(stage, snapshot, inGame), "primary", "day-" + i));
                else if (i < stage.day && Array.Find(stages, item => item.day == i) is StageDefinition past &&
                    StageSaveData.TryLoad(PlayerPrefs.GetString(SaveKey + "." + past.id), past, out var saved, out _, out _))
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
                    line.Add(Text($"{label}   0 → {value} ({Signed(value)})", "stat-copy"));
                    stats.Add(line);
                }
                info.Add(stats);
            }
            body.Add(info);
            calendar.Add(body);
            var keys = Box("notice-keys");
            var play = Control(inGame ? "다시 시작" : "첫날 시작", () =>
            {
                if (inGame) Notice("다시 시작", "첫날을 처음부터 다시 할까요?", "시작", StartRun, true);
                else StartRun();
            }, "primary", "play-day");
            keys.Add(play);
            calendar.Add(keys);
            Select(stage, snapshot, inGame);
            root.Add(calendar);
            play.Focus();
        }

        private void LoadGame()
        {
            if (!StageSaveData.TryLoad(PlayerPrefs.GetString(SaveKey), stage, out run, out nav, out anchor))
            {
                Notice("이어하기", "저장한 데이터가 현재 버전과 맞지 않아요.", "닫기");
                return;
            }
            misses.Clear();
            record = new PlayRecord(BuildId, stage.id);
            record.Add("load", stage.rules);
            attached = nav.MissedPost;
            if (attached != null) misses.Add(attached);
            if (run.CanOpenEvening) run.OpenEvening();
            var page = nav.Page;
            var post = nav.Post;
            BuildGame();
            SwitchTimeline(page != Page.Letter);
            if (page != Page.Feed && page != Page.Letter) Navigate(page, post);

            root.Q<Button>("start-menu").Focus();
        }

        private void ApplyGraphVisibility(VisualElement frame)
        {
            frame.Q("graph").style.display = showGraph ? DisplayStyle.Flex : DisplayStyle.None;
            frame.Q("status").style.height = showGraph ? 365 : 142;
        }

        private void Settings()
        {
            var menu = Window("홈  /  설정", "settings");
            var graph = Control(showGraph ? "그래프 숨기기" : "그래프 보이기", () =>
            {
                showGraph = !showGraph;
                ApplyGraphVisibility(root);
                overlay.Close();
            }, "quiet", "toggle-graph");
            menu.Add(graph);
            menu.Add(Control("창 위치 초기화", () =>
            {
                overlay.Close();
                windows.Reset();
                ApplyGraphVisibility(root);
                puzzleHidden = false;
                RefreshCaption();
            }, "quiet", "reset-windows"));
            menu.Add(Control("진행 저장", () =>
            {
                overlay.Close();
                try
                {
                    var save = StageSaveData.Encode(run, nav, anchor, attached);
                    PlayerPrefs.SetString(SaveKey, save);
                    if (run.Complete) PlayerPrefs.SetString(SaveKey + "." + stage.id, save);
                    PlayerPrefs.Save();
                    Notice("저장 완료", "작성 중인 게시물과 제출한 답장까지 저장했어요.", "확인");
                }
                catch (PlayerPrefsException) { Notice("저장 실패", "저장 공간을 확인해 주세요.", "확인"); }
            }, "primary", "save-game"));
            menu.Add(Control("타이틀로", () =>
            {
                overlay.Close();
                Notice("타이틀로", "저장하지 않은 진행은 사라져요.", "돌아가기", DesktopTitle, true);
            }, "quiet", "to-title"));
            var close = Control("닫기", overlay.Close, "quiet", "menu-close");
            menu.Add(close);
            overlay.Show(menu, close);
        }

        private void BuildDesktop()
        {
            root.Clear();
            timeline = new TimelineView(art, run, true, true, desktop: true);
            reader = null;
            var frame = Resources.Load<VisualTreeAsset>(ResourceRoot + "Desktop").Instantiate().Q("desktop-frame");
            root.Add(frame);
            workspace = frame.Q("desk-workspace");
            header = frame.Q("taskbar");
            frame.Q<Image>("character").image = art.Load("Media/hero");
            frame.Q<Label>("account").text = stage.account;
            frame.Q("app-bar").Insert(0, art.Picture("Desk/feed", "tiny-icon"));
            var tools = frame.Q("window-tools");
            void Tool(string name, string glyph, string label, Action action)
            {
                var button = Control(glyph, action, "window-tool", name);
                button.tooltip = label;
                tools.Add(button);
            }
            void Minimize()
            {
                frame.Q(className: "desktop-body").AddToClassList("minimized");
                RefreshCaption();
                header.Q<Button>("sns").Focus();
            }
            Tool("minimize", "─", "최소화", Minimize);
            Tool("maximize", "□", "확대 / 복원", () => windows.ToggleSize());
            Tool("close-window", "×", "창 닫기", () =>
            {
                if (nav.Page == Page.Feed) Minimize();
                else BackToFeed();
            });
            puzzleHidden = false;
            windows = new DesktopWindows(frame);
            ApplyGraphVisibility(frame);

            RefreshDesktop(default);
        }

        private void RefreshDesktop(ScoreChange change)
        {
            Wallpaper(run.IsEvening);
            root.Q("account").style.display = run.IsEvening ? DisplayStyle.None : DisplayStyle.Flex;
            var stats = root.Q("desk-stats");
            stats.Clear();
            void Stat(string icon, string title, int value, string name, int delta, bool good)
            {
                var meter = Meter(title, value, name, delta, good);
                meter.Insert(0, art.Picture("Desk/" + icon, "tiny-icon"));
                stats.Add(meter);
            }
            Stat("heart", "팔로워", run.Followers, "followers", change.Followers - change.OldFollowers, true);
            Stat("eye", "의심도", run.Suspicion, "suspicion", change.Suspicion - change.OldSuspicion, false);
            root.Q<Label>("heart-key").text = $"팔로워 {run.Followers}";
            root.Q<Label>("eye-key").text = $"의심도 {run.Suspicion}";
            RefreshHistory();
            header.Clear();
            void App(string name, string label, string icon, Action open)
            {
                var key = Control("", open, "task-key", name);
                key.Add(art.Picture("Desk/" + icon, "tiny-icon"));
                key.Add(Text(label, "key-label"));
                header.Add(key);
            }
            App("start-menu", "홈 · 설정", "start", Settings);
            App("sns", "SNS", "feed", () =>
            {
                var body = root.Q(className: "desktop-body");
                if (body.ClassListContains("minimized"))
                {
                    body.RemoveFromClassList("minimized");
                    body.Q("app").BringToFront();
                    RefreshCaption();
                    root.Q<Button>("minimize").Focus();
                }
                else
                {
                    body.Q("app").BringToFront();
                    SwitchTimeline(!run.IsEvening);
                }
            });
            for (int i = 2; i <= 3; i++)
            {
                App("sns-" + i, $"SNS {i} · 준비 중", "feed", null);
                header.ElementAt(i).SetEnabled(false);
            }
            App("show-puzzle", "트렌드", "feed", () =>
            {
                puzzleHidden = false;
                RefreshCaption();
                root.Q("puzzle").BringToFront();
            });
            header.Add(Box("spacer"));
            header.Add(Text($"D-{20 - stage.day:00}  ·", "dday"));
            header.Add(art.Picture(run.IsEvening ? "Desk/moon" : "Desk/sun", "tiny-icon"));

            RefreshCaption();
        }

        private void RefreshHistory()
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
            AddSeries("heart", run.UploadChange.Followers, run.Followers, peak);
            AddSeries("eye", run.UploadChange.Suspicion, run.Suspicion, 100);
            chart.Add(tip);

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
                    var dot = Box(key + "-dot");
                    dot.pickingMode = PickingMode.Ignore;
                    point.Add(dot);
                    plot.Add(point);
                    void Show()
                    {
                        tip.text = evening ? $"밤   팔로워 {run.Followers}   의심도 {run.Suspicion}" :
                            $"낮   팔로워 {run.UploadChange.Followers}   의심도 {run.UploadChange.Suspicion}";
                        tip.style.top = y > .5f ? 8 : 72;
                        tip.style.display = DisplayStyle.Flex;
                    }
                    point.RegisterCallback<PointerEnterEvent>(_ => Show());
                    point.RegisterCallback<ClickEvent>(_ => Show());
                    point.RegisterCallback<PointerLeaveEvent>(_ => tip.style.display = DisplayStyle.None);
                }
            }
        }

        private void RefreshCaption()
        {
            windows.Show(nav.Page == Page.Draft, nav.Page == Page.Letter);
            header.Q("show-puzzle").style.display = run.CanConnect ? DisplayStyle.Flex : DisplayStyle.None;
            root.Q("puzzle").style.display = puzzleHidden ? DisplayStyle.None : header.Q("show-puzzle").style.display;
            root.Q<Label>("app-title").text = nav.Page switch
            {
                Page.Letter => "내 게시물",
                Page.Draft => "새 게시물",
                Page.Published => "내 게시물",
                Page.Post => "게시물 상세",
                _ => "홈 피드"
            };
        }
    }
}
