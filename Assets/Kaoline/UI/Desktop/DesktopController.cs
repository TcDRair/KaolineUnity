using System;
using System.Linq;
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
        private readonly Action quit;
        protected override string BuildId => $"P3 · {stage.version}";
        private DesktopWindows windows;
        private bool showGraph = true;
        private bool puzzleHidden;

        public DesktopController(VisualElement screen, PanelSettings panelSettings, StageCatalog catalog, Action quit = null)
            : base(Box("desk social dense"), catalog.Default)
        {
            this.screen = screen;
            this.catalog = catalog;
            this.panelSettings = panelSettings;
            this.quit = quit ?? Quit;
        }

        public void Show()
        {
            screen.AddToClassList("monitor");
            screen.styleSheets.Add(Resources.Load<StyleSheet>(ResourceRoot + "Desktop"));
            SettingsView.Apply(panelSettings);
            panelSettings.screenMatchMode = PanelScreenMatchMode.Expand;
            root.name = "desktop";
            screen.Add(root);
            DesktopTitle();
        }

        private void Wallpaper(bool night, bool special = false)
        {
            root.EnableInClassList("night", night);
            root.EnableInClassList("special-route", special);
            root.style.unityBackgroundImageTintColor = special ? new Color(.88f, .76f, 1f) : Color.white;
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
            var start = Control("처음부터", NewCalendar, "primary", "start-run");
            var load = Control("이어서", ContinueCalendar, "load", "load-game");
            load.SetEnabled(SaveService.HasProgress(catalog));
            actions.Add(start);
            actions.Add(load);
            actions.Add(Control("설정", () => Options(false), "quiet", "title-settings"));
            actions.Add(Control("게임 종료", quit, "exit", "quit-game"));
            title.Add(actions);
            root.Add(title);
#if UNITY_EDITOR || DEBUG || UNITY_INCLUDE_TESTS
            if (catalog.Default.trend.clueIds.Length == 2)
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
            new ComparisonController(screen, panelSettings, catalog.Default).ShowTitle();
        }
#endif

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

        private void NewCalendar()
        {
            Wallpaper(false);
            var fresh = new GameSession(catalog.Default);
            CalendarView.Show(root, art, catalog, Array.Empty<StageRun>(), fresh.Run, false, () =>
            {
                if (SaveService.HasProgress(catalog))
                    Notice("처음부터", "진행 중인 게임과 날짜별 기록을 지우고 새로 시작할까요?", "새로 시작", () =>
                    {
                        SaveService.ResetProgress(catalog);
                        Play(fresh);
                    }, true);
                else Play(fresh);
            }, DesktopTitle);
        }

        private void ContinueCalendar()
        {
            if (!SaveService.TryReadCalendar(catalog, out var history, out var current))
            {
                Notice("이어서", "이전 날짜의 기록이 없거나 저장 정보가 맞지 않아 이어갈 수 없어요. 기존 기록은 보존됩니다.", "닫기");
                return;
            }
            void ShowCalendar()
            {
                Wallpaper(false);
                bool resume = current != null && SaveService.HasSave(current.Run.Stage);
                CalendarView.Show(root, art, catalog, history, current?.Run, resume, () => Play(current), DesktopTitle);
            }

            var last = history.LastOrDefault();
            var outcome = last?.ResolveNight(catalog) ?? NightOutcome.InProgress;
            bool firstSpecial = outcome == NightOutcome.Special && !last.PreviouslySpecial;
            if ((firstSpecial || NightScene.IsEnding(outcome)) && !SaveService.SceneSeen(last.Stage, outcome))
            {
                Wallpaper(true, last.SpecialRoute);
                NightScene.Show(root, art, overlay, last, outcome, () =>
                {
                    if (SaveService.MarkSceneSeen(last.Stage, outcome)) ShowCalendar();
                    else Notice("저장 실패", "저장 공간을 확인하고 다시 시도하세요.", "확인");
                });
                return;
            }
            ShowCalendar();
        }

        private void Play(GameSession selected)
        {
            Begin(selected);
            var page = nav.Page;
            var post = nav.Post;
            BuildDesktop();
            SwitchTimeline(page != Page.Letter);
            if (page != Page.Feed && page != Page.Letter) Navigate(page, post);
            if (run.CanOpenEvening) ShowEveningButton(root.Q("desktop-frame"));

            root.Q<Button>("start-menu").Focus();
        }

        private void ApplyGraphVisibility(VisualElement frame)
        {
            frame.Q("graph").style.display = showGraph ? DisplayStyle.Flex : DisplayStyle.None;
            var status = frame.Q("status");
            int height = showGraph ? 365 : 142;
            status.style.height = height;
            status.style.top = Mathf.Min(status.style.top.value.value, 1016 - height);
        }

        private void Home()
        {
            void Leave(Action destination)
            {
                if (SaveService.TrySave(session)) destination();
                else Notice("저장 실패", "저장 공간을 확인해 주세요.", "확인");
            }
            SettingsView.Home(Window("시작 메뉴", "settings"), overlay,
                () => Leave(NewCalendar), () => Leave(ContinueCalendar), () => Options(true),
                () => Notice("타이틀로", "저장하지 않은 진행은 사라져요.", "돌아가기", DesktopTitle, true),
                () => Notice("게임 종료", "저장하지 않은 진행은 사라져요.", "종료", quit, true));
        }

        private void Options(bool playing)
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

            SettingsView.Show(Window("설정", "settings"), overlay, panelSettings, playing, showGraph,
                ToggleGraph, ResetWindows, Save);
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
            void AddTools(string id, string task)
            {
                var window = frame.Q(id);
                var bar = window.Q(className: "window-bar");
                var tools = bar.Q(className: "window-tools");
                if (tools == null)
                {
                    tools = Box("window-tools");
                    bar.Add(tools);
                }
                void Hide()
                {
                    window.style.display = DisplayStyle.None;
                    header.Q<Button>(task).Focus();
                }
                void Tool(string name, string glyph, string label, Action action)
                {
                    var button = Control(glyph, action, "window-tool", name);
                    button.tooltip = label;
                    tools.Add(button);
                }
                string prefix = id == "app" ? "" : id + "-";
                Tool(prefix + "minimize", "─", "최소화", Hide);
                if (id == "app") Tool("maximize", "□", "확대 / 복원", () => windows.ToggleSize());
                Tool(prefix + "close-window", "×", "창 닫기", Hide);
            }
            AddTools("app", "sns");
            AddTools("profile", "show-profile");
            AddTools("status", "show-status");
            AddTools("editor", "show-editor");
            puzzleHidden = false;
            windows = new DesktopWindows(frame, run.Scraps.Required);
            ApplyGraphVisibility(frame);

            RefreshDesktop(default);
        }

        private void RefreshDesktop(ScoreChange change)
        {
            Wallpaper(run.IsEvening, run.SpecialRoute);
            root.Q("account").style.display = DisplayStyle.Flex;
            StatusView.Refresh(root, art, run, change, catalog.followerGoal);
            header.Clear();
            void App(string name, string label, string icon, Action open)
            {
                var key = Control("", open, "task-key", name);
                key.Add(art.Picture("Desk/" + icon, "tiny-icon"));
                key.Add(Text(label, "key-label"));
                header.Add(key);
            }
            App("start-menu", "시작 메뉴", "start", Home);
            App("show-profile", "주인공", "start", () => DesktopWindows.Restore(root.Q("profile")));
            App("show-status", "상태", "heart", () => DesktopWindows.Restore(root.Q("status")));
            App("sns", "SNS", "feed", () => DesktopWindows.Restore(root.Q("app")));
            App("show-editor", run.IsEvening ? "답장" : "글쓰기", "feed", () =>
            {
                if (nav.Page != Page.Draft && nav.Page != Page.Letter)
                    Navigate(run.IsEvening ? Page.Letter : Page.Draft);
                DesktopWindows.Restore(root.Q("editor"));
            });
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
            header.Q("show-editor").style.display = run.HasDraft || run.IsEvening ? DisplayStyle.Flex : DisplayStyle.None;
            root.Q<Label>("editor-title").text = run.IsEvening ? "내 게시물 · 답장" : "새 게시물";
            header.Q("show-puzzle").style.display = run.CanConnect ? DisplayStyle.Flex : DisplayStyle.None;
            root.Q("puzzle").style.display = puzzleHidden ? DisplayStyle.None : header.Q("show-puzzle").style.display;
            root.Q<Label>("app-title").text = nav.Page switch
            {
                Page.Published => "내 게시물",
                Page.Post => "게시물 상세",
                _ => "홈 피드"
            };
        }

        private void SwitchTimeline(bool feed)
        {
            timeline.Panel?.RemoveFromHierarchy();
            timeline.Build(true, SwitchTimeline, null, () => Navigate(Page.Draft),
                post => Navigate(Page.Post, post), PickPost, null, () => Navigate(Page.Published), posts.Photo);
            workspace.Insert(0, timeline.Panel);
            if (run.CanOpenEvening) timeline.RestoreFirst("published-post");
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
            bool detail = nav.Page == Page.Post || nav.Page == Page.Published;
            timeline.Panel.style.display = detail ? DisplayStyle.None : DisplayStyle.Flex;
            RefreshFeed(nav.Post);
            if (nav.Page == Page.Feed) return;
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
            if (nav.Page == Page.Draft || nav.Page == Page.Letter)
            {
                root.Q("editor-workspace").Add(reader);
                DesktopWindows.Restore(root.Q("editor"));
            }
            else workspace.Add(reader);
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
                if (run.IsEvening) content.Add(Control(ProgressText(), () => SwitchTimeline(false), "primary detail-action", "view-thread"));
            }
            else
            {
                var item = nav.Post;
                posts.AddPost(content, item);
                if (run.CanConnect)
                {
                    bool selected = run.Scraps.Contains(item);
                    var scrap = Control(selected ? "선택됨" : "스크랩", () => PickPost(item),
                        "primary detail-action", run.Scraps.Items.Count == 0 ? "start-connection" : "attach-post");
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
            Navigate(Page.Feed);
            DesktopWindows.Restore(root.Q("app"));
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
            PuzzleView.Refresh(root.Q("puzzle"), art, run.Scraps, Hide, Remove);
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
                var count = run.Scraps.MatchCount;
                var hint = count == 0 ? "트렌드와 관련된 글이 없어요." : $"선택한 글 중 {count}개가 트렌드와 관련 있어요.";
                Notice("연결 실패", hint + " 스크랩을 취소하고 다른 글을 골라 보세요.", "확인");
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
            return DraftView.Build(inputs, posts.Photo(stage.FindPost(stage.trend.clueIds[0]).media), BackToFeed);
        }

        private VisualElement DesktopNight() =>
            ReplyView.Build(session, art, posts, ReplyPicker, ProgressText(), BackToFeed, FinishDay);

        private void FinishDay()
        {
            if (SaveService.TrySave(session)) ContinueCalendar();
            else Notice("저장 실패", "저장 공간을 확인하고 다시 시도하세요.", "확인");
        }

        private void DisplayAnswer()
        {
            SetReader(DesktopNight());
            (reader.Q<Button>("next-comment") ?? reader.Q<Button>("today")).Focus();
        }

        private void PickPost(Post item)
        {
            var result = run.AddScrap(item.id);
            if (result == Connection.Invalid) return;
            record.Add("scrap", $"{item.id} {run.Scraps.Items.Count}/{run.Scraps.Required} {result}");
            if (result == Connection.Partial)
            {
                if (nav.Page == Page.Feed) RefreshFeed(null);
                else BackToFeed();
                return;
            }
            ShowConnection(result);
        }

        private void Publish()
        {
            if (!PublishDraft()) return;
            DesktopWindows.Restore(root.Q("app"));
            RefreshDesktop(run.UploadChange);
            SwitchTimeline(true);
            SavePhase();
            var frame = root.Q("desktop-frame");
            // Let the newly published post scroll into view before showing the result.
            frame.schedule.Execute(() => ShowEveningButton(frame, true)).ExecuteLater(550);
        }

        private void SavePhase()
        {
            if (!SaveService.TrySave(session))
                Notice("저장 실패", "저장 공간을 확인해 주세요.", "확인");
        }

        private void ShowEveningButton(VisualElement frame, bool showResult = false)
        {
            if (frame?.panel == null || frame.parent != root || !run.CanOpenEvening || frame.Q("open-evening") != null) return;
            if (!showResult || root.Q("dialog-overlay") != null)
            {
                frame.Add(Control("밤으로", OpenEvening, "primary evening-action", "open-evening"));
                return;
            }

            var dialog = Window("게시 완료", "notice");
            int delta = run.UploadChange.Followers - run.UploadChange.OldFollowers;
            var change = Text("팔로워 +0", "notice-copy upload-change", "upload-change");
            dialog.Add(change);
            var start = Time.realtimeSinceStartup;
            float progress = 0;
            change.schedule.Execute(() =>
            {
                progress = Mathf.Clamp01((Time.realtimeSinceStartup - start) / .3f);
                change.text = $"팔로워 +{Mathf.RoundToInt(delta * progress)}";
            }).Every(30).Until(() => progress >= 1f);
            var keys = Box("notice-keys");
            keys.Add(Control("피드 보기", overlay.Close, "quiet", "view-feed"));
            var next = Control("밤으로", OpenEvening, "primary", "open-evening");
            keys.Add(next);
            dialog.Add(keys);
            dialog.RegisterCallback<DetachFromPanelEvent>(_ => ShowEveningButton(frame));
            overlay.Show(dialog, next);
        }

        private void OpenEvening()
        {
            if (!run.OpenEvening()) return;
            overlay.Close(false);
            root.Q("open-evening")?.RemoveFromHierarchy();
            record.Add("night", stage.id);
            RefreshDesktop(default);
            SwitchTimeline(false);
            reader.Q<Button>("letter-" + nav.Letter.id).Focus();
            SavePhase();
        }

        private VisualElement ReplyPicker(Letter letter) =>
            BuildReplyPicker(letter, () => Reply(letter), true);

        private void Reply(Letter letter)
        {
            if (!SubmitReply(letter)) return;
            RefreshDesktop(run.ReplyChange(letter.id));
            timeline.Refresh(null, null, null, false);
            DisplayAnswer();
            if (!run.Complete) return;
            if (!SaveService.TrySave(session))
            {
                Notice("저장 실패", "저장 공간을 확인한 뒤 오늘의 기록을 다시 열어 주세요.", "확인");
                return;
            }
            var outcome = run.ResolveNight(catalog);
            if (NightScene.IsEnding(outcome) ||
                (outcome == NightOutcome.Special && !run.PreviouslySpecial))
                ContinueCalendar();
        }
    }
}
