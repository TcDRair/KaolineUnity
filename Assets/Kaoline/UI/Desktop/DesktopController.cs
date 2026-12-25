using System;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal sealed class DesktopController : PlayController
    {
        private const string ResourceRoot = "Kaoline/";
        private readonly VisualElement screen;
        private readonly StageCatalog catalog;
        private readonly PanelSettings panelSettings;
        protected override string BuildId => $"P3 · {stage.version}";
        private DesktopWindows windows;
        private bool showGraph = true;
        private bool puzzleHidden;

        public DesktopController(VisualElement screen, PanelSettings panelSettings, StageCatalog catalog)
            : base(Box("desk social dense"), catalog.Default)
        {
            this.screen = screen;
            this.catalog = catalog;
            this.panelSettings = panelSettings;
        }

        public void Show()
        {
            screen.AddToClassList("monitor");
            screen.styleSheets.Add(Resources.Load<StyleSheet>(ResourceRoot + "Desktop"));
            panelSettings.referenceResolution = new Vector2Int(1440, 1080);
            panelSettings.screenMatchMode = PanelScreenMatchMode.Expand;
            root.name = "desktop";
            screen.Add(root);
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
            load.SetEnabled(SaveService.HasSave(stage));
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

#if UNITY_EDITOR || DEBUG || UNITY_INCLUDE_TESTS
        private void ComparisonMode()
        {
            screen.Clear();
            screen.RemoveFromClassList("monitor");
            var settings = Resources.Load<PanelSettings>(ResourceRoot + "GamePanelSettings");
            panelSettings.referenceResolution = settings.referenceResolution;
            panelSettings.screenMatchMode = settings.screenMatchMode;
            new ComparisonController(screen, panelSettings, stage).ShowTitle();
        }
#endif

        private void StartRun()
        {
            Begin();
            BuildDesktop();
            SwitchTimeline(true);
            timeline.Panel.Q<Button>("feed-tab").Focus();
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
            var ok = Control(action, () =>
            {
                // A navigation callback replaces the previous target before focus events are dispatched.
                overlay.Close(restoreFocus: next == null);
                next?.Invoke();
            }, "primary", "dialog-ok");
            keys.Add(ok);
            dialog.Add(keys);
            overlay.Show(dialog, ok);
        }

        private void Calendar(bool inGame)
        {
            CalendarView.Show(root, art, catalog, inGame ? run : SaveService.Preview(stage), inGame, () =>
            {
                if (inGame) Notice("다시 시작", $"{stage.DayLabel}을 처음부터 다시 할까요?", "시작", StartRun, true);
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
            Begin(restored);
            var page = nav.Page;
            var post = nav.Post;
            BuildDesktop();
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
            posts = new PostView(run, art, true, overlay);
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
            header.Add(Text($"D-{catalog.calendarDays - stage.day:00}  ·", "dday"));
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

        private void SwitchTimeline(bool feed)
        {
            showingFeed = feed;
            timeline.Panel?.RemoveFromHierarchy();
            if (feed)
            {
                timeline.Build(true, SwitchTimeline, null, () => Navigate(Page.Draft),
                    post => Navigate(Page.Post, post), PickPost, null, () => Navigate(Page.Published), posts.Photo);
                workspace.Insert(0, timeline.Panel);
            }
            Navigate(feed ? Page.Feed : Page.Letter);
        }

        private void Navigate(Page page, Post post = null)
        {
            nav.Navigate(page, post);
            RenderPage();
        }

        private void RefreshFeed(Message active)
        {
            timeline.Refresh(null, active, null, false);
            RefreshCaption();
            RefreshPuzzle();
        }

        private void RenderPage()
        {
            reader?.RemoveFromHierarchy();
            reader = null;
            if (showingFeed)
            {
                timeline.Panel.style.display = nav.Page == Page.Feed ? DisplayStyle.Flex : DisplayStyle.None;
                RefreshFeed(nav.Post);
                if (nav.Page == Page.Feed) return;
            }
            else RefreshCaption();
            SetReader(nav.Page switch
            {
                Page.Draft => DesktopDraft(),
                Page.Letter => DesktopNight(),
                _ => ReadPost()
            });
        }

        private void SetReader(VisualElement panel)
        {
            reader?.RemoveFromHierarchy();
            reader = panel;
            workspace.Insert(showingFeed ? 1 : 0, reader);
        }

        private VisualElement ReadPost()
        {
            bool published = nav.Page == Page.Published;
            var panel = Box("panel reader");
            var heading = Box("reader-heading");
            heading.Add(Text(published ? "내 게시물" : "게시물", "section-title"));
            heading.Add(Control("홈 피드", BackToFeed, "quiet", "back-to-feed"));
            panel.Add(heading);
            var detail = ReaderView.ReaderScroll();
            var content = Box("reader-content padded");
            if (published)
            {
                posts.AddPublishedPreview(content);
                content.Add(Control(ProgressText(), () => SwitchTimeline(false), "primary detail-action", "view-thread"));
            }
            else
            {
                var item = nav.Post;
                posts.AddPost(content, item);
                if (run.CanConnect)
                {
                    bool selected = run.Scraps.Contains(item);
                    var scrap = Control(selected ? "선택됨" : "스크랩", () => PickPost(item),
                        "primary detail-action", run.Scraps.First == null ? "start-connection" : "attach-post");
                    scrap.SetEnabled(run.Scraps.CanAdd(item));
                    content.Add(scrap);
                }
            }
            detail.Add(content);
            panel.Add(detail);
            return panel;
        }

        private void BackToFeed()
        {
            if (showingFeed) Navigate(Page.Feed);
            else SwitchTimeline(true);
            timeline.Scroll.Focus();
        }

        private void RefreshPuzzle()
        {
            if (!run.CanConnect) return;
            void Hide() { puzzleHidden = true; RefreshCaption(); }
            void Remove(int number)
            {
                if (!run.RemoveScrap(number)) return;
                nav.Draft.Clear();
                if (nav.Page == Page.Draft) BackToFeed();
                else RenderPage();
            }
            PuzzleView.Refresh(root.Q("puzzle"), art, run.Scraps, Hide, windows.TogglePuzzle, Remove);
        }

        private void ShowConnection(Connection result)
        {
            if (result == Connection.Miss)
            {
                if (nav.Page != Page.Feed) BackToFeed();
                RefreshFeed(null);
                puzzleHidden = false;
                RefreshCaption();
                root.Q("puzzle").BringToFront();
                bool Matches(Post post) => post.id == stage.trend.basePost || post.id == stage.trend.attachedPost;
                Notice("연결 실패", Matches(run.Scraps.First) || Matches(run.Scraps.Second)
                    ? "두 글 중 하나만 트렌드와 관련 있어요. 트렌드 파악 창에서 한 글을 취소하고 다른 글을 스크랩하세요."
                    : "두 글 모두 트렌드와 관련이 없어요. 트렌드 파악 창에서 두 글을 모두 취소하고 다시 스크랩하세요.", "확인");
                return;
            }
            if (nav.Page != Page.Feed) BackToFeed();
            RefreshFeed(null);
            timeline.Panel.Q<Button>("open-draft").Focus();
            Notice("트렌드 발견!", stage.trend.title, "작성하기", () =>
            {
                Navigate(Page.Draft);
                reader.Q<Button>("submit-face").Focus();
            });
        }

        private VisualElement DesktopDraft()
        {
            var inputs = picker.Build(stage, true, nav.Draft, Publish, id => record.Add("symbol", id), true);
            return DraftView.Build(inputs, posts.Photo(stage.FindPost(stage.trend.basePost).media), BackToFeed);
        }

        private VisualElement DesktopNight() =>
            ReplyView.Build(session, art, posts, ReplyPicker, ProgressText(), BackToFeed, () => Calendar(true));

        private void DisplayAnswer()
        {
            SetReader(DesktopNight());
            (reader.Q<Button>("next-comment") ?? reader.Q<Button>("today")).Focus();
        }

        private void PickPost(Post item)
        {
            if (run.SelectFirst(item.id))
            {
                record.Add("first", item.id);
                if (nav.Page == Page.Feed) RefreshFeed(null);
                else BackToFeed();
                return;
            }
            var result = run.AttachScrap(item.id);
            if (result == Connection.Invalid) return;
            record.Add("connect", $"{run.Scraps.First.id} {item.id} {result}");
            ShowConnection(result);
        }

        private void Publish()
        {
            if (!PublishDraft() || !run.OpenEvening()) return;
            record.Add("night", stage.id);
            RefreshDesktop(run.UploadChange);
            SwitchTimeline(false);
            reader.Q<Button>("letter-" + nav.Letter.id).Focus();
        }

        private VisualElement ReplyPicker(Letter letter) =>
            BuildReplyPicker(letter, () => Reply(letter), true);

        private void Reply(Letter letter)
        {
            if (!SubmitReply(letter)) return;
            RefreshDesktop(run.ReplyChange(letter.id));
            DisplayAnswer();
        }
    }
}
