using System;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    public sealed partial class PuddingGame
    {
        private const string SaveKey = "Kaoline.P3.pudding";
        private VisualElement screen;
        private DesktopWindows windows;
        private bool showGraph = true;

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
            copy.Add(Text("K A O L I N E", "eyebrow"));
            copy.Add(Text("카오라인", "logo"));
            copy.Add(Text("지구인의 유행을 찾아\n오늘의 소식을 올려 보세요.", "tagline"));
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
            var settings = Resources.Load<PanelSettings>(ResourceRoot + "PuddingPanel");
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
            top.Add(Text(stage.day + "일 차", "calendar-number"));
            calendar.Add(top);
            var body = Box("calendar-body");
            var left = Box("dates");
            left.Add(Text("활동 달력", "section-title"));
            var grid = Box("days");
            var day = Control(stage.day.ToString(), () => calendar.Q<Button>("play-day").Focus(), "primary", "day-1");
            grid.Add(day);
            for (int i = 2; i <= 20; i++) grid.Add(Text(i.ToString(), "date-cell"));
            left.Add(grid);
            left.Add(Text("체험판에서는 첫날만 플레이할 수 있어요.", "meta"));
            body.Add(left);
            var info = Box("day-info");
            var snapshot = run;
            if (!inGame)
                PuddingSave.TryLoad(PlayerPrefs.GetString(SaveKey), stage, out snapshot, out _, out _);
            info.Add(Text(snapshot?.Upload == null ? "오늘의 주제" : "내 게시물", "meta"));
            info.Add(Text(snapshot?.Upload?.Body ?? stage.title, "day-title"));
            info.Add(art.Picture(snapshot?.Upload == null ? "Media/" + stage.avatar : "Media/" + snapshot.Upload.Media, "day-art"));
            if (snapshot?.Upload != null)
            {
                var symbols = Box("symbol-row day-symbols");
                foreach (var symbol in snapshot.Upload.Symbols)
                    symbols.Add(art.Picture("Words/" + symbol.words, "mini-symbol"));
                info.Add(symbols);
            }
            foreach (var (icon, label, value) in new[] { ("heart", "팔로워", snapshot?.Followers ?? 0), ("eye", "의심도", snapshot?.Suspicion ?? 0) })
            {
                var line = Box("day-stat");
                line.Add(art.Picture("Desk/" + icon, "tiny-icon"));
                line.Add(Text($"{label}   0 → {value} ({Signed(value)})", "stat-copy"));
                info.Add(line);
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
            root.Add(calendar);
            play.Focus();
        }

        private void LoadGame()
        {
            if (!PuddingSave.TryLoad(PlayerPrefs.GetString(SaveKey), stage, out run, out nav, out anchor))
            {
                Notice("이어하기", "저장한 데이터가 현재 버전과 맞지 않아요.", "닫기");
                return;
            }
            misses.Clear();
            record = new PlayRecord(BuildId, stage.id);
            record.Add("load", stage.rules);
            attached = null;
            if (run.CanOpenEvening) run.OpenEvening();
            var page = nav.Page;
            var post = nav.Post;
            BuildGame();
            SwitchTimeline(page != Page.Letter);
            if (page != Page.Feed && page != Page.Letter) Navigate(page, post);

            root.Q<Button>("start-menu").Focus();
        }

        private void Settings()
        {
            var menu = Window("홈  /  설정", "settings");
            var graph = Control(showGraph ? "그래프 숨기기" : "그래프 보이기", () =>
            {
                showGraph = !showGraph;
                root.Q(className: "graph-box").style.display = showGraph ? DisplayStyle.Flex : DisplayStyle.None;
                overlay.Close();
            }, "quiet", "toggle-graph");
            menu.Add(graph);
            menu.Add(Control("창 위치 초기화", () =>
            {
                overlay.Close();
                windows.Reset();
            }, "quiet", "reset-windows"));
            menu.Add(Control("진행 저장", () =>
            {
                overlay.Close();
                try
                {
                    PlayerPrefs.SetString(SaveKey, PuddingSave.Encode(run, nav, anchor));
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
            frame.Q(className: "graph-box").style.display = showGraph ? DisplayStyle.Flex : DisplayStyle.None;
            windows = new DesktopWindows(frame);
            frame.Q("history").generateVisualContent += DrawHistory;
            RefreshDesktop(default);
        }

        private void RefreshDesktop(ScoreChange change)
        {
            Wallpaper(run.IsEvening);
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
            root.Q("history").MarkDirtyRepaint();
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
            App("show-puzzle", "스크랩", "feed", () =>
            {
                root.Q("puzzle").BringToFront();
            });
            header.Add(Box("spacer"));
            header.Add(Text($"{stage.day}일 차   ·   D-{20 - stage.day}", "dday"));
            header.Add(art.Picture(run.IsEvening ? "Desk/moon" : "Desk/sun", "tiny-icon"));
            header.Add(Text(run.IsEvening ? "밤" : "낮", "time-label"));
            RefreshCaption();
        }

        private void DrawHistory(MeshGenerationContext context)
        {
            var rect = context.visualElement.contentRect;
            float peak = Mathf.Max(1, run.Followers, run.UploadChange.Followers);
            foreach (var id in run.ReplyOrder) peak = Mathf.Max(peak, run.ReplyChange(id).Followers);
            var pen = context.painter2D;
            pen.lineWidth = 3;
            pen.strokeColor = pen.fillColor = new Color32(108, 70, 168, 255);
            Vector2 Point(int i)
            {
                int value = i == 0 ? 0 : i == 1 ? run.UploadChange.Followers :
                    run.ReplyChange(run.ReplyOrder[i - 2]).Followers;
                return new Vector2(rect.xMin + rect.width * i / (stage.letters.Length + 1),
                    rect.yMax - rect.height * value / peak);
            }
            int last = run.Upload == null ? 0 : run.Answered + 1;
            if (last > 0)
            {
                pen.BeginPath();
                pen.MoveTo(Point(0));
                for (int i = 1; i <= last; i++) pen.LineTo(Point(i));
                pen.Stroke();
            }
            for (int i = 0; i <= last; i++)
            {
                pen.BeginPath();
                pen.Arc(Point(i), 5, Angle.Degrees(0), Angle.Degrees(360));
                pen.Fill();
            }
        }

        private void RefreshCaption()
        {
            windows.Show(nav.Page == Page.Draft, nav.Page == Page.Letter);
            root.Q("puzzle").style.display = nav.Page == Page.Feed && run.CanConnect &&
                !root.Q(className: "desktop-body").ClassListContains("minimized") ?
                DisplayStyle.Flex : DisplayStyle.None;
            header.Q("show-puzzle").style.display = root.Q("puzzle").style.display;
            root.Q<Label>("app-title").text = nav.Page switch
            {
                Page.Letter => "팬 댓글",
                Page.Draft => "새 게시물",
                Page.Published => "내 게시물",
                Page.Post => "게시물 상세",
                _ => "홈 피드"
            };
            root.Q<Label>("app-guide").text = run.Complete ? "오늘의 답장 완료!" :
                run.IsEvening ? $"댓글을 골라 답장하세요    {run.Answered} / {stage.letters.Length}" :
                    run.HasDraft ? "트렌드 발견!   기호는 선택 사항이에요" :
                anchor == null ? "유행을 알려 주는 두 글을 찾으세요" : "첫 글과 이어지는 글을 고르세요";
        }
    }
}
