using System.Collections.Generic;
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal sealed partial class DesktopController : PlayController
    {
        private readonly VisualElement screen;
        private readonly StageCatalog catalog;
        private readonly PanelSettings panelSettings;
        private readonly Action quit;
        protected override string BuildId => $"P3 · {stage.version}";
        private DesktopWindows windows;
        private readonly Dictionary<string, (VisualElement frame, DesktopWindows windows)> bound = new();
        internal VisualElement sceneFrame;
        internal VisualElement sceneAlternate;
        internal VisualElement Host => root;
        private SnsLayout layout;
        private bool puzzleHidden;
        private IReadOnlyList<StageRun> completedDays;

        public DesktopController(VisualElement screen, PanelSettings panelSettings, StageCatalog catalog, Action quit = null)
            : base(Box("desk social dense"), catalog.Default)
        {
            this.screen = screen;
            this.catalog = catalog;
            this.panelSettings = panelSettings;
            this.quit = quit ?? Quit;
        }

        public void Show(GameSession preview = null)
        {
            screen.AddToClassList("monitor");
            layout = SnsLayout.Find(catalog.Default.theme);
            screen.styleSheets.Add(layout.Load<StyleSheet>(layout.style));
            screen.styleSheets.Add(layout.Load<StyleSheet>("Parts"));
            if (Application.isPlaying) SettingsView.Apply(panelSettings);
            if (Application.isPlaying) panelSettings.screenMatchMode = PanelScreenMatchMode.Expand;
            root.name = "desktop";
            if (Application.isPlaying) DebugSettingsView.Bind(root, enabled =>
            {
                if (run == null) return;
                run.SetEnforceSlotTypeHint(enabled);
                if (run.CanConnect && timeline?.Panel?.panel != null && root.Q("puzzle") != null)
                    RefreshFeed(nav?.Post);
            });
            screen.Add(root);
            if (preview == null) DesktopTitle();
            else Play(preview);
        }

        private void Wallpaper(bool night, bool special = false)
        {
            root.EnableInClassList("night", night);
            root.EnableInClassList("special-route", special);
            root.style.unityBackgroundImageTintColor = special ? new Color(.88f, .76f, 1f) : Color.white;
            root.EnableInClassList("art-Sky", !night);
            root.EnableInClassList("art-Night", night);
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

        internal void SetPanels(PanelBank bank) => art.Panels = overlay.Panels = bank;
        private VisualElement title;

        private void DesktopTitle() => DesktopTitle(false);

        private void DesktopTitle(bool previewSave)
        {
            root.Clear();
            Wallpaper(false);
            if (title == null)
            {
                title = art.Panels.Get("TitleScreen");
                title.Q<Button>("start-run").clicked += NewCalendar;
                title.Q<Button>("load-game").clicked += ContinueCalendar;
                title.Q<Button>("title-settings").clicked += () => Options(false);
                title.Q<Button>("quit-game").clicked += quit;
                BindTips(title, title.Q<Label>("icon-tip"));
            }
            title.SetEnabled(true);
            title.RemoveFromClassList("modal-dim");
            var load = title.Q<Button>("load-game");
            load.SetEnabled(Application.isPlaying ? SaveService.HasProgress(catalog) : previewSave);
            load.EnableInClassList("art-ContinueDisabled", !load.enabledSelf);
            root.Add(title);
            title.Q<Button>("start-run").Focus();
        }

        private static void BindTips(VisualElement frame, Label tip)
        {
            foreach (var target in frame.Query<VisualElement>().ToList())
            {
                if (string.IsNullOrEmpty(target.tooltip)) continue;
                target.RegisterCallback<PointerEnterEvent>(_ =>
                {
                    tip.text = target.tooltip;
                    var point = frame.WorldToLocal(target.worldBound.position);
                    tip.style.left = Mathf.Clamp(point.x, 4, 1250);
                    tip.style.top = point.y < 44 ? point.y + 48 : point.y - 42;
                    tip.style.display = DisplayStyle.Flex;
                    tip.BringToFront();
                });
                target.RegisterCallback<PointerLeaveEvent>(_ => tip.style.display = DisplayStyle.None);
                target.RegisterCallback<PointerDownEvent>(_ => tip.style.display = DisplayStyle.None);
            }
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

        private void Notice(string title, string description, string action, Action next = null, bool cancel = false, bool allowEscape = true)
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
            overlay.Show(dialog, ok, allowEscape);
        }

        private void NewCalendar()
        {
            Wallpaper(false);
            var fresh = new GameSession(catalog.Default);
            CalendarView.Show(root, art, catalog, Array.Empty<StageRun>(), fresh.Run, () =>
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

        private void ContinueCalendar() => ContinueCalendar(false);

        private void ContinueCalendar(bool showSummary)
        {
            if (!SaveService.TryReadCalendar(catalog, out var history, out var current))
            {
                Notice("이어서", "이전 날짜의 기록이 없거나 저장 정보가 맞지 않아 이어갈 수 없어요. 기존 기록은 보존됩니다.", "닫기");
                return;
            }
            void ShowCalendar()
            {
                Wallpaper(false);
                CalendarView.Show(root, art, catalog, history, current?.Run, () => Play(current, history), DesktopTitle);
            }

            var last = history.LastOrDefault();
            var outcome = last?.ResolveNight(catalog) ?? NightOutcome.InProgress;
            if (showSummary && last != null && outcome != NightOutcome.Bad)
            {
                ShowSummary(history, last, last.Stage.day + 1);
                return;
            }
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

        private void Play(GameSession selected, IReadOnlyList<StageRun> history = null)
        {
            completedDays = history ?? Array.Empty<StageRun>();
            Begin(selected);
            layout = SnsLayout.Find(stage.theme);
            if (run.IsPreview) puzzleHidden = false;
            var page = nav.Page;
            var post = nav.Post;
            BuildDesktop();
            if (Application.isPlaying) DiscoveryEffect.Bind(root.Q("desktop-frame"), run, art);
            SwitchTimeline(page != Page.Letter);
            if (page != Page.Feed && page != Page.Letter) Navigate(page, post);
            if (run.CanOpenEvening) ShowEveningButton(root.Q("desktop-frame"));

            root.Q<Button>("start-menu").Focus();
            if (run.ShowGuide && run.CanConnect && !run.HasDraft)
                TutorialGuide.Feed(root.Q("desktop-frame"), run, timeline.Scroll);
        }

        private bool SaveProgress()
        {
            return run.IsPreview || SaveService.TrySave(session);
        }

        private void Options(bool playing)
        {
            void Leave(Action destination)
            {
                overlay.Close();
                if (!playing || SaveProgress()) destination();
                else Notice("저장 실패", "저장 공간을 확인해 주세요.", "확인");
            }

            SettingsView.Show(overlay, playing, () => Leave(DesktopTitle), () => Leave(quit));
        }

        internal void SwitchLayout(string id)
        {
            var next = SnsLayout.Find(id) ?? throw new FormatException($"SNS: {id}");
            next.Validate();
            if (root.Q("dialog-overlay") != null) overlay.Close(false);
            var anchor = timeline.FirstVisible();
            var page = nav.Page;
            var post = nav.Post;
            layout = next;
            BuildDesktop();
            if (Application.isPlaying) DiscoveryEffect.Bind(root.Q("desktop-frame"), run, art);
            SwitchTimeline(page != Page.Letter);
            if (page != Page.Feed && page != Page.Letter) Navigate(page, post);
            if (anchor != null) timeline.RestoreFirst(anchor);
            if (run.CanOpenEvening) ShowEveningButton(root.Q("desktop-frame"));
        }

        private void BuildDesktop()
        {
            root.Clear();
            posts = new PostView(run, art, true, overlay);
            timeline = new TimelineView(art, run, true, true, desktop: true, layout: layout);
            reader = null;
            if (bound.TryGetValue(layout.id, out var cached))
            {
                var existing = cached.frame;
                root.Add(existing);
                existing.SetEnabled(true);
                existing.RemoveFromClassList("modal-dim");
                workspace = existing.Q("desk-workspace");
                workspace.Clear();
                existing.Q("editor-workspace").Clear();
                existing.Q("pieces").Clear();
                existing.Q("open-evening")?.RemoveFromHierarchy();
                TutorialGuide.Clear(existing);
                header = existing.Q("taskbar");
                header.Q("preview-badge")?.RemoveFromHierarchy();
                puzzleHidden = false;
                windows = cached.windows;
                windows.Configure(run.Scraps.Required);
                RefreshDesktop(default);
                return;
            }
            var frame = (layout.id == "twitter" ? sceneFrame : sceneAlternate)
                ?? layout.Create(layout.desktop, "desktop-frame");
            frame.RegisterCallback<DetachFromPanelEvent>(_ => art.ReleaseCuts());
            frame.styleSheets.Add(layout.Load<StyleSheet>("Layout"));
            if (layout.style != "Desktop") frame.styleSheets.Add(layout.Load<StyleSheet>(layout.style));
            root.Add(frame);
            workspace = frame.Q("desk-workspace");
            header = frame.Q("taskbar");
            void Bind(string id, string key)
            {
                var window = frame.Q(id);
                var restore = header.Q<Button>(key);
                restore.clicked += () =>
                {
                    if (id == "puzzle") puzzleHidden = false;
                    if (id == "editor" && nav.Page != Page.Draft && nav.Page != Page.Letter)
                        Navigate(run.IsEvening ? Page.Letter : Page.Draft);
                    DesktopWindows.Restore(window);
                };
                void Hide()
                {
                    if (id == "puzzle") puzzleHidden = true;
                    DesktopWindows.Hide(window);
                    restore.Focus();
                }
                string prefix = id == "app" ? "" : id + "-";
                var minimize = frame.Q<Button>(prefix + "minimize");
                var close = frame.Q<Button>(prefix + (id == "puzzle" ? "close" : "close-window"));
                var icon = Box("window-title-icon art-" + (id switch
                {
                    "app" => "FeedIcon",
                    "profile" => "ProfileIcon",
                    "status" => "StatusIcon",
                    "puzzle" => "TrendIcon",
                    _ => "DraftIcon"
                }));
                icon.pickingMode = PickingMode.Ignore;
                window.Q(className: "window-bar").Insert(0, icon);
                minimize.AddToClassList("art-Minimize");
                close.AddToClassList("art-Close");
                minimize.clicked += Hide;
                close.clicked += () =>
                {
                    if (id == "editor" && nav.Page == Page.Draft) BackToFeed();
                    else Hide();
                };
            }
            Bind("app", "sns");
            Bind("profile", "show-profile");
            Bind("status", "show-status");
            Bind("editor", "show-editor");
            Bind("puzzle", "show-puzzle");
            header.Q<Button>("start-menu").clicked += () => Options(true);
            var tip = frame.Q<Label>("icon-tip");
            BindTips(frame, tip);
            puzzleHidden = false;
            windows = new DesktopWindows(frame, run.Scraps.Required);
            bound.Add(layout.id, (frame, windows));

            RefreshDesktop(default);
        }

        private void RefreshDesktop(ScoreChange change)
        {
            Wallpaper(run.IsEvening, run.SpecialRoute);
            StatusView.Refresh(root, run, change, catalog.followerGoal, completedDays);
            windows.SetSuspicion(run.Suspicion);
            header.Q<Button>("show-editor").tooltip = run.IsEvening ? "답장" : "글쓰기";
            header.Q("show-editor").EnableInClassList("art-Reply", run.IsEvening);
            header.Q("clock").EnableInClassList("art-MoonIcon", run.IsEvening);
            header.Q("clock").EnableInClassList("art-Sun", !run.IsEvening);
            header.Q<Label>("dday").text = DayCountdown(catalog.calendarDays, stage.day);
            if (run.IsPreview && header.Q("preview-badge") == null)
                header.Add(Text("미리보기 · 저장 안 함", "meta", "preview-badge"));
            RefreshCaption();
        }

        private void RefreshCaption()
        {
            header.Q("show-editor").style.display = (run.HasDraft && nav.Page == Page.Draft) || run.IsEvening ? DisplayStyle.Flex : DisplayStyle.None;
            root.Q<Label>("editor-title").text = run.IsEvening ? "내 게시물 · 답장" : "새 게시물";
            bool editing = nav.Page == Page.Draft || nav.Page == Page.Letter;
            header.Q("sns").style.display = editing ? DisplayStyle.None : DisplayStyle.Flex;
            header.Q("show-puzzle").style.display = run.CanConnect && !editing ? DisplayStyle.Flex : DisplayStyle.None;
            root.Q("puzzle").style.display = puzzleHidden ? DisplayStyle.None : header.Q("show-puzzle").style.display;
            windows.Show(nav.Page == Page.Draft, nav.Page == Page.Letter);
            root.Q<Label>("app-title").text = nav.Page switch
            {
                Page.Published => "내 게시물",
                _ => "홈 피드"
            };
        }

        private void SwitchTimeline(bool feed)
        {
            timeline.Panel?.RemoveFromHierarchy();
            timeline.Build(true, SwitchTimeline, null, () => Navigate(Page.Draft),
                null, item => PickPost(item), null, () => Navigate(Page.Published), posts.Photo, PickPost);
            workspace.Insert(0, timeline.Panel);
            if (run.CanOpenEvening) timeline.RestoreFirst("published-post");
            Navigate(feed ? Page.Feed : Page.Letter);
        }

        private void Navigate(Page page, Post post = null)
        {
            if (page == Page.Post) { page = Page.Feed; post = null; }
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
            bool detail = nav.Page == Page.Published;
            timeline.Panel.style.display = detail ? DisplayStyle.None : DisplayStyle.Flex;
            RefreshFeed(nav.Post);
            if (nav.Page == Page.Feed) return;
            SetReader(nav.Page switch
            {
                Page.Draft => DesktopDraft(),
                Page.Letter => DesktopNight(),
                _ => PublishedPost()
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

        private VisualElement PublishedPost()
        {
            var panel = Box("panel reader");
            var heading = Box("reader-heading");
            heading.Add(Text("내 게시물", "section-title"));
            heading.Add(Control("홈 피드", BackToFeed, "quiet", "back-to-feed"));
            panel.Add(heading);
            var detail = ReaderView.ReaderScroll();
            var content = Box("reader-content padded");
            posts.AddPublishedPreview(content);
            if (run.IsEvening) content.Add(Control(ProgressText(), () => SwitchTimeline(false), "primary detail-action", "view-thread"));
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
            void Remove(int number)
            {
                if (!run.RemoveScrap(number)) return;
                nav.Draft.Clear();
                if (nav.Page == Page.Draft) BackToFeed();
                else RenderPage();
            }
            var puzzle = root.Q("puzzle");
            PuzzleView.Refresh(puzzle.Q("pieces"), art, run.Scraps, Remove,
                () => ShowJudgment(run.Scraps.State == ScrapState.Matched));
        }

        private VisualElement DesktopDraft()
        {
            return DraftView.Build(art, run, nav, posts.Photo(run.Topic.Result(stage)),
                Publish, id => record.Add("symbol", id));
        }

        private VisualElement DesktopNight() =>
            ReplyView.Build(session, art, posts, ReplyPicker, FinishDay, DayCountdown(catalog.calendarDays, stage.day));

        private void FinishDay()
        {
            if (run.IsPreview) { DesktopTitle(); return; }
            if (SaveProgress()) ContinueCalendar(true);
            else Notice("저장 실패", "저장 공간을 확인하고 다시 시도하세요.", "확인");
        }

        internal static string DayCountdown(int calendarDays, int day) => $"D-{Mathf.Max(0, calendarDays - day)}";

        private static void PositionPage(VisualElement front, MotionProfile motion, float elapsed)
        {
            float time = 1.97f * Mathf.Clamp01((elapsed - motion.delay) / motion.duration);
            int fold = time < .15f ? 1 : time < .30f ? 2 : 3;
            var paper = front.Q<Image>("tear-paper");
            if (paper?.userData is Texture2D[] frames) paper.image = frames[fold - 1];
            float progress = Mathf.InverseLerp(.83f, 1.97f, time);
            float swing = Mathf.Sin(progress * Mathf.PI * 4);
            front.style.rotate = new Rotate(Angle.Degrees(swing * Mathf.Clamp(motion.degrees, -8, 8)));
            float x = swing * motion.offset.x;
            float y = motion.offset.y * progress * progress;
            front.style.translate = new Translate(Mathf.Round(x), Mathf.Round(y));
            front.style.opacity = time < .30f ? 1 : Mathf.Lerp(1, .80f, Mathf.InverseLerp(.30f, .70f, time));
            front.style.display = elapsed >= motion.Total ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void ShowSummary(System.Collections.Generic.List<StageRun> history, StageRun day, int nextDay, float? previewTime = null)
        {
            var summary = art.Panels.Content("SummaryScreen");
            summary.name = "day-summary";
            var pages = summary.Q(className: "tear-pages");
            summary.Add(pages);
            VisualElement PageSheet(string style, int number)
            {
                var page = Box(style);
                var digits = Box("tear-countdown");
                char previous = '\0';
                foreach (char c in DayCountdown(catalog.calendarDays, number))
                {
                    var digit = art.Picture("Art/Final/Day1Motion/TearDigit" + (c == '-' ? "Minus" : c.ToString()), "tear-digit");
                    if (digit.image != null)
                    {
                        digit.style.width = digit.image.width;
                        digit.style.height = digit.image.height;
                    }
                    if (previous != '\0') digit.style.marginLeft = previous == '1' ? 12 : 6;
                    digits.Add(digit);
                    previous = c;
                }
                page.Add(digits);
                pages.Add(page);
                return page;
            }
            PageSheet("art-TearBack", nextDay);
            var front = PageSheet("art-TearFront", day.Stage.day);
            var paper = art.Picture("Art/Final/Day1Motion/TearPaper1", "tear-paper");
            paper.name = "tear-paper";
            paper.userData = Enumerable.Range(1, 3).Select(i => art.Load("Art/Final/Day1Motion/TearPaper" + i)).ToArray();
            front.Insert(0, paper);
            var motion = MotionProfile.Load(StudioMotion.Tear);
            if (previewTime.HasValue) PositionPage(front, motion, previewTime.Value);
            else
            {
                var start = Time.realtimeSinceStartup;
                front.schedule.Execute(() =>
                {
                    float elapsed = Time.realtimeSinceStartup - start;
                    PositionPage(front, motion, elapsed);
                    if (elapsed >= motion.Total) front.RemoveFromHierarchy();
                }).Every(16);
            }
            var stats = summary.Q(className: "summary-stats");
            stats.Add(CalendarView.Stat("art-People", day.InitialFollowers, day.Followers, 46));
            string eye = day.Suspicion >= 70 ? "art-Alert" : day.Suspicion >= 30 ? "art-Watching" : "art-Closed";
            stats.Add(CalendarView.Stat(eye, day.InitialSuspicion, day.Suspicion, 46));
            summary.Add(stats);
            var graph = summary.Q(className: "art-ChartGrid");
            summary.Add(graph);
            StatusView.DrawFollowers(graph, history, null, 0);
            var next = Control("", () =>
            {
                overlay.Close(false);
                ContinueCalendar();
            }, "art-Next", "summary-next");
            summary.Add(next);
            overlay.Show(summary, next, false);
        }

        internal static VisualElement Hearts(StageRun day)
        {
            var hearts = Box("score-hearts");
            foreach (var letter in day.Upload.Comments)
            {
                var grade = day.Result(letter.id).grade;
                var icon = Box("score-heart");
                icon.tooltip = letter.author;
                if (grade != Judgment.None)
                    icon.AddToClassList(grade == Judgment.Super ? "art-Double" : grade == Judgment.Good ? "art-Heart" : "art-Broken");
                hearts.Add(icon);
            }
            return hearts;
        }

        private void DisplayAnswer()
        {
            SetReader(DesktopNight());
            (reader.Q<Button>("today") ?? reader.Q<Button>("letter-" + nav.Letter.id)).Focus();
        }

        private void PickPost(ScrapPiece item)
        {
            if (!run.CanConnect || run.Scraps.Contains(item) || root.Q("cut-animation") != null) return;
            puzzleHidden = false;
            RefreshCaption();
            var puzzle = root.Q("puzzle");
            DesktopWindows.Raise(puzzle);
            int index = run.Scraps.NextSlot(item);
            var row = timeline.Scroll.Q("post-" + item.post.id);
            var source = ScrapCut.Source(row, item);
            if (index < 0)
            {
                for (int i = 0; i < run.Scraps.Required; i++)
                    if (run.Scraps.At(i) == null)
                    {
                        ScrapCut.Reject(root, source, puzzle.Q("scrap-" + (i + 1)), item);
                        break;
                    }
                return;
            }
            ScrapCut.Play(root, source, puzzle.Q("scrap-" + (index + 1)), item, () => Attach(item));
        }

        private void Attach(ScrapPiece item)
        {
            var result = run.AddScrap(item.id);
            if (result == Connection.Invalid) return;
            record.Add("scrap", $"{item.id} {run.Scraps.Items.Count}/{run.Scraps.Required} {result}");
            if (nav.Page == Page.Feed) RefreshFeed(null);
            else BackToFeed();
            var puzzle = root.Q("puzzle");
            DesktopWindows.Raise(puzzle);
            if (run.Scraps.Items.Count == run.Scraps.Required) puzzle.Q<Button>("write-scraps").Focus();
            else timeline.Scroll.Focus();
        }

        private void AnimateMiss(VisualElement panel, VisualElement board, VisualElement heart)
        {
            var motion = MotionProfile.Load(StudioMotion.Drop);
            var falling = board.Query(className: "falling").ToList()
                .Select(slot => slot.Q(className: "paper-image"))
                .ToArray();
            var heartFrames = Enumerable.Range(1, 12).Select(i => art.Load($"Art/Final/Day1Motion/Heart{i:00}")).ToArray();
            var crack = art.Load("Art/Final/Day1Motion/HeartCrack");
            var left = art.Picture("Art/Final/Day1Motion/HeartLeft", "miss-heart-half");
            left.AddToClassList("miss-heart-left");
            var right = art.Picture("Art/Final/Day1Motion/HeartRight", "miss-heart-half");
            right.AddToClassList("miss-heart-right");
            panel.Add(left);
            panel.Add(right);
            left.style.display = right.style.display = DisplayStyle.None;
            var start = Time.realtimeSinceStartup;
            IVisualElementScheduledItem timer = null;
            timer = board.schedule.Execute(() =>
            {
                float elapsed = Time.realtimeSinceStartup - start;
                float time = 2.50f * Mathf.Clamp01((elapsed - motion.delay) / motion.duration);
                float fall = Mathf.InverseLerp(.83f, 2.50f, time);
                float drop = motion.offset.y * fall * fall - 16 * Mathf.Abs(Mathf.Sin(fall * Mathf.PI * 3)) * (1 - fall);
                foreach (var image in falling)
                {
                    float enter = -32 * (1 - Mathf.InverseLerp(.10f, .17f, time));
                    image.style.translate = new Translate(0, Mathf.Round(time < .83f ? enter : drop));
                }
                if (time >= .83f)
                {
                    heart.style.display = DisplayStyle.None;
                    left.style.display = right.style.display = DisplayStyle.Flex;
                    left.style.translate = new Translate(-Mathf.Round(42 * fall), Mathf.Round(drop));
                    right.style.translate = new Translate(Mathf.Round(48 * fall), Mathf.Round(drop));
                }
                else if (time >= .63f) heart.style.backgroundImage = new StyleBackground(crack);
                else if (time >= .23f)
                    heart.style.backgroundImage = new StyleBackground(heartFrames[Mathf.Min(11, (int)((time - .23f) / .033f))]);
                float pop = time < .04f ? .86f : time < .08f ? 1.03f : 1;
                panel.style.scale = new Scale(Vector3.one * pop);
                float shake = time < .63f || time >= 1.03f ? 0 :
                    Mathf.Round(16 * Mathf.Cos((time - .63f) * 70) * (1 - Mathf.InverseLerp(.63f, 1.03f, time)));
                panel.style.translate = new Translate(shake, 0);
                if (elapsed >= motion.Total) timer.Pause();
            }).Every(16);
        }

        private void ShowJudgment(bool matched)
        {
            var panel = art.Panels.Content("ResultScreen");
            panel.name = "judgment";
            panel.EnableInClassList("art-Judge", matched);
            panel.EnableInClassList("art-JudgeWrong", !matched);
            var board = panel.Q(className: "judgment-board");
            foreach (var piece in run.Scraps.Items)
            {
                var slot = Box("judged-paper");
                if (!matched && !run.Scraps.IsCorrect(piece))
                {
                    slot.Add(Box("art-DetachedSlot"));
                    slot.AddToClassList("falling");
                }
                PuzzleView.AddPiece(slot, art, piece);
                board.Add(slot);
            }
            if (matched && !string.IsNullOrEmpty(run.Topic.resultMedia))
            {
                panel.AddToClassList("has-result");
                board.Add(art.Picture("Media/" + run.Topic.resultMedia, "judgment-result"));
            }
            panel.Add(board);
            var heart = Box("art-JudgeHeart");
            panel.Add(heart);
            if (!matched) AnimateMiss(panel, board, heart);
            var next = Control("", () =>
            {
                overlay.Close(false);
                if (matched) Navigate(Page.Draft);
                else root.Q<Button>("write-scraps")?.Focus();
            }, matched ? "art-Next" : "art-Back", matched ? "judge-next" : "retry-now");
            next.tooltip = matched ? "글쓰기" : "다시 고르기";
            panel.Add(next);
            overlay.Show(panel, next);
        }

        private void Publish()
        {
            if (!PublishDraft()) return;
            RefreshDesktop(run.UploadChange);
            var frame = root.Q("desktop-frame");
            if (SaveProgress()) ShowEveningButton(frame, true);
            else Notice("저장 실패", "저장 공간을 확인해 주세요.", "확인", () => ShowEveningButton(frame, true), allowEscape: false);
        }

        private void SavePhase()
        {
            if (!SaveProgress())
                Notice("저장 실패", "저장 공간을 확인해 주세요.", "확인");
        }

        private void ShowEveningButton(VisualElement frame, bool showResult = false)
        {
            if (frame?.panel == null || frame.parent != root || !run.CanOpenEvening || frame.Q("open-evening") != null) return;
            if (!showResult || root.Q("dialog-overlay") != null)
            {
                frame.Add(MoonButton("evening-action"));
                return;
            }

            var dialog = art.Panels.Content("UploadScreen");
            dialog.name = "upload-result";
            var change = run.UploadChange;
            dialog.Add(art.Picture("Media/" + run.Upload.Media, "upload-picture"));
            dialog.Add(Box("upload-tape art-Tape"));
            var slip = dialog.Q(className: "art-KaomojiSlip");
            if (run.Upload.Symbols.Count > 0)
            {
                var symbol = run.Upload.Symbols.FirstOrDefault(run.Topic.GrantsBonus)
                    ?? run.Upload.Symbols[0];
                slip.Add(art.Picture("Words/" + symbol.words, "slip-symbol"));
            }
            dialog.Add(slip);
            void Number(string name, int value, int height, bool signed = false)
            {
                var digits = new SpriteNumber { name = name };
                digits.Set(SpriteNumber.Format(value, signed), height);
                dialog.Add(digits);
            }
            Number("upload-base", change.Followers - change.OldFollowers - change.Bonus, 36, true);
            Number("upload-bonus", change.Bonus, 36, true);
            dialog.Add(Box("art-ResultBrace"));
            Number("upload-before", change.OldFollowers, 34);
            dialog.Add(Box("art-StatArrow"));
            Number("upload-after", change.Followers, SpriteNumber.Format(change.Followers).Length >= 5 ? 56 : 68);
            dialog.Add(Box("art-BigUnderline"));
            dialog.Add(Box("upload-divider"));
            var next = MoonButton("result-moon");
            dialog.Add(next);
            overlay.Show(dialog, next, false);
        }

        private Button MoonButton(string classes)
        {
            var button = Control("", OpenEvening, classes + " art-Moon", "open-evening");
            button.tooltip = "밤으로";
            return button;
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

        private VisualElement ReplyPicker(Letter letter, VisualElement input) =>
            picker.Build(run, letter, nav.ReplyTo(letter), input, () => Reply(letter),
                id => record.Add("select", letter.id + " " + id));

        private void Reply(Letter letter)
        {
            if (!SubmitReply(letter)) return;
            RefreshDesktop(run.ReplyChange(letter.id));
            timeline.Refresh(null, null, null, false);
            DisplayAnswer();
            if (!run.Complete || run.IsPreview) return;
            if (!SaveProgress())
            {
                Notice("저장 실패", "저장 공간을 확인한 뒤 오늘의 기록을 다시 열어 주세요.", "확인");
                return;
            }
        }
    }
}
