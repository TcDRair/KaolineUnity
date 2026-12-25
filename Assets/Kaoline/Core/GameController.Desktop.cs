using System;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    public sealed partial class GameController
    {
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
            load.SetEnabled(SaveService.HasSave);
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
            CalendarView.Show(root, art, stage, inGame ? run : SaveService.Preview(stage), inGame, () =>
            {
                if (inGame) Notice("다시 시작", "첫날을 처음부터 다시 할까요?", "시작", StartRun, true);
                else StartRun();
            });
        }

        private void LoadGame()
        {
            if (!SaveService.TryLoad(stage, out var restored))
            {
                Notice("이어하기", "저장한 데이터가 현재 버전과 맞지 않아요.", "닫기");
                return;
            }
            session = restored;
            record = new PlayRecord(BuildId, stage.id);
            record.Add("load", stage.rules);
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
            void ToggleGraph()
            {
                showGraph = !showGraph;
                ApplyGraphVisibility(root);
            }

            void ResetWindows()
            {
                windows.Reset();
                ApplyGraphVisibility(root);
                puzzleHidden = false;
                RefreshCaption();
            }

            void Save()
            {
                if (SaveService.TrySave(session))
                    Notice("저장 완료", "작성 중인 게시물과 제출한 답장까지 저장했어요.", "확인");
                else Notice("저장 실패", "저장 공간을 확인해 주세요.", "확인");
            }

            SettingsView.Show(Window("홈  /  설정", "settings"), overlay, showGraph, ToggleGraph, ResetWindows,
                Save, () => Notice("타이틀로", "저장하지 않은 진행은 사라져요.", "돌아가기", DesktopTitle, true));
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
            StatusView.Refresh(root, art, run, change);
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
