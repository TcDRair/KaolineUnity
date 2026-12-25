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
        private bool showGraph = true;

        private void SetupDesktop()
        {
            screen = root;
            screen.AddToClassList("monitor");
            screen.styleSheets.Add(Resources.Load<StyleSheet>(ResourceRoot + "Desktop"));
            panelSettings.referenceResolution = new Vector2Int(960, 720);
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
            var title = Window("카오라인", "title-window");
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
            var load = Control("불러오기", LoadGame, "load", "load-game");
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
            var calendar = Window("스테이지 선택", "calendar");
            var body = Box("calendar-body");
            var left = Box("dates");
            left.Add(Text("활동 달력    /    1일 차", "section-title"));
            var grid = Box("days");
            var day = Control(stage.day.ToString(), () => calendar.Q<Button>("play-day").Focus(), "primary", "day-1");
            grid.Add(day);
            for (int i = 2; i <= 21; i++) grid.Add(Text(i <= 20 ? i.ToString() : "", "date-cell"));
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
            keys.Add(Control("돌아가기", overlay.Close, "quiet", "back-calendar"));
            var play = Control(inGame ? "계속하기" : "첫날 시작", () =>
            {
                overlay.Close();
                if (!inGame) StartRun();
            }, "primary", "play-day");
            keys.Add(play);
            calendar.Add(keys);
            overlay.Show(calendar, play);
        }

        private void LoadGame()
        {
            if (!PuddingSave.TryLoad(PlayerPrefs.GetString(SaveKey), stage, out run, out nav, out anchor))
            {
                Notice("불러오기", "저장한 데이터가 현재 버전과 맞지 않아요.", "닫기");
                return;
            }
            misses.Clear();
            record = new PlayRecord(BuildId, stage.id);
            record.Add("load", stage.rules);
            BuildGame();
            SwitchTimeline(!run.IsEvening);
            if (run.HasDraft) Navigate(Page.Draft);
            else if (run.CanOpenEvening) Navigate(Page.Published);
            root.Q<Button>("start-menu").Focus();
        }

        private void Settings()
        {
            var menu = Window("시작  /  설정", "settings");
            var graph = Control(showGraph ? "그래프 숨기기" : "그래프 보이기", () =>
            {
                showGraph = !showGraph;
                root.Q(className: "graph-box").style.display = showGraph ? DisplayStyle.Flex : DisplayStyle.None;
                overlay.Close();
            }, "quiet", "toggle-graph");
            menu.Add(graph);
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
            timeline = new TimelineView(art, run, true, true);
            reader = null;
            var frame = Resources.Load<VisualTreeAsset>(ResourceRoot + "Desktop").Instantiate().Q("desktop-frame");
            root.Add(frame);
            workspace = frame.Q("desk-workspace");
            header = frame.Q("taskbar");
            frame.Q<Image>("character").image = art.Load("Media/hero");
            frame.Q<Label>("account").text = stage.account;
            frame.Q("app-bar").Insert(0, art.Picture("Desk/feed", "tiny-icon"));
            frame.Q(className: "graph-box").style.display = showGraph ? DisplayStyle.Flex : DisplayStyle.None;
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
            var graph = root.Q("history");
            graph.Clear();
            int max = Math.Max(run.UploadChange.Followers, 1);
            foreach (string id in run.ReplyOrder) max = Math.Max(max, run.ReplyChange(id).Followers);
            for (int i = 0; i < stage.letters.Length + 2; i++)
            {
                int value = i == 0 ? 0 : i == 1 ? run.UploadChange.Followers :
                    i - 2 < run.Answered ? run.ReplyChange(run.ReplyOrder[i - 2]).Followers : -1;
                var slot = Box("sample");
                if (value >= 0 && (i == 0 || run.Upload != null))
                {
                    var bar = Box("sample-bar");
                    bar.style.height = 3 + 56f * value / max;
                    slot.Add(Text(value.ToString(), "sample-label"));
                    slot.Add(bar);
                }
                graph.Add(slot);
            }
            header.Clear();
            void App(string name, string label, string icon, Action open)
            {
                var key = Control("", open, "task-key", name);
                key.Add(art.Picture("Desk/" + icon, "tiny-icon"));
                key.Add(Text(label, "key-label"));
                header.Add(key);
            }
            App("start-menu", "시작", "start", Settings);
            App("sns", "홈 피드", "feed", BackToFeed);
            App("calendar", "달력", "cal", () => Calendar(true));
            header.Add(Box("spacer"));
            if (run.Complete)
                header.Add(Control("다시 시작", () => Notice("다시 시작", "첫날을 처음부터 다시 할까요?", "시작", StartRun, true), "primary", "restart"));
            else if (run.IsEvening)
                header.Add(Control($"답장  {run.Answered} / {stage.letters.Length}", () => SwitchTimeline(false), "primary", "open-comments"));
            else
            {
                var evening = Control("저녁으로", EnterEvening, "primary", "open-evening");
                evening.SetEnabled(run.CanOpenEvening);
                header.Add(evening);
            }
            header.Add(Text("D-" + (20 - stage.day), "dday"));
            header.Add(art.Picture(run.IsEvening ? "Desk/moon" : "Desk/sun", "tiny-icon"));
            header.Add(Text(run.IsEvening ? "밤" : "낮", "time-label"));
            RefreshCaption();
        }

        private void RefreshCaption()
        {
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
                run.Upload != null ? "게시 완료!   저녁으로 넘어가세요" :
                run.HasDraft ? "트렌드 발견!   기호는 선택 사항이에요" :
                anchor == null ? "유행을 알려 주는 두 글을 찾으세요" : "첫 글과 이어지는 글을 고르세요";
        }
    }
}
