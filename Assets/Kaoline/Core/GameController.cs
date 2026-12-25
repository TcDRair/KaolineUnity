using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    public sealed partial class GameController : MonoBehaviour
    {
        private const string ResourceRoot = "Kaoline/";
        private enum Layout { A, B, C, Desktop }
        private Layout layout = Layout.Desktop;
        private bool desktop => layout == Layout.Desktop;
        private bool social => layout != Layout.A;
        private bool dense => desktop || layout == Layout.C;
        private StageDefinition stage;
        private GameSession session;
        private StageRun run => session?.Run;
        private ReaderNavigation nav => session.Reader;
        private readonly StageArt art = new();
        private TimelineView timeline;
        private FacePicker picker;
        private Overlay overlay;
        private PlayRecord record;
        private PanelSettings panelSettings;
        private VisualElement root, workspace, reader, header;
        private Post anchor, attached;
        private readonly System.Collections.Generic.HashSet<Post> misses = new();
        private bool showingFeed;
        private bool portrait = true;
        private Letter conversation;
        private string BuildId => desktop ? $"P3 · {stage.version}" : $"P2.4 · {layout} · {stage.version}";

        private void Start()
        {
            stage = StageDefinition.Load();
            panelSettings = Instantiate(Resources.Load<PanelSettings>(ResourceRoot + "GamePanelSettings"));
            var ui = new GameObject("Kaoline UI");
            ui.transform.SetParent(transform, false);
            ui.SetActive(false);
            var document = ui.AddComponent<UIDocument>();
            document.panelSettings = panelSettings;
            ui.SetActive(true);
            root = document.rootVisualElement;
            root.styleSheets.Add(Resources.Load<StyleSheet>(ResourceRoot + "Common"));
            root.styleSheets.Add(Resources.Load<StyleSheet>(ResourceRoot + "Social"));
            root.style.unityFontDefinition = FontDefinition.FromFont(Resources.Load<Font>(ResourceRoot + "GowunDodum-Regular"));
            root.AddToClassList("shell");
            root.RegisterCallback<GeometryChangedEvent>(_ => { if (!desktop) UpdateLayout(); });
            picker = new FacePicker(art);
            SetupDesktop();
        }

        private void OnDestroy()
        {
            if (panelSettings != null) Destroy(panelSettings);
        }

        private VisualElement LayoutPicker(bool title)
        {
            var group = Box("layout-picker");
            void Add(Layout option, string label)
            {
                var button = Control(title ? $"{option}  {label}" : option.ToString(),
                    () => SwitchLayout(option, title), "layout-option", "layout-" + option);
                button.tooltip = label;
                button.EnableInClassList("active", layout == option);
                group.Add(button);
            }
            Add(Layout.A, "목록");
            Add(Layout.B, "피드");
            Add(Layout.C, "압축 피드");
            return group;
        }

        private void SwitchLayout(Layout next, bool title)
        {
            if (layout == next) return;
            layout = next;
            if (title)
            {
                ShowTitle();
                return;
            }

            // Keep the run and its drafts. A post ID survives the change in row heights.
            var first = showingFeed ? timeline.FirstVisible() : null;
            record.Add("layout", layout.ToString());
            nav.InvalidateViews();
            if (social && nav.Page == Page.Post && nav.Post == anchor && !nav.CanReturn)
                nav.Navigate(Page.Feed);
            if (!social && nav.Page == Page.Feed && anchor != null)
                nav.Navigate(Page.Post, anchor);
            if (!social && nav.Page == Page.Letter) conversation = nav.Letter;
            BuildGame();
            BuildTimeline();
            RenderPage();
            timeline.RestoreFirst(first);
            header.Q<Button>("layout-" + layout).Focus();
        }

        private void ShowTitle()
        {
            root.Clear();
            root.EnableInClassList("social", social);
            var title = Box("title-screen");
            var intro = Box("title-content");
            intro.Add(Text("카오라인", "game-title"));
            intro.Add(Text("낮에는 두 글을 이어 유행을 찾고, 밤에는 내 게시물에 달린 팬 댓글에 답하세요.", "intro-copy"));
            intro.Add(LayoutPicker(true));
            intro.Add(Text("플레이 중에도 화면을 바꿀 수 있어요.", "meta layout-help"));
            var start = Control("시작하기", StartRun, "primary title-action", "start-run");
            intro.Add(start);
            intro.Add(Text(BuildId, "meta version", "version"));
            title.Add(intro);
            title.Add(art.Picture("Media/hero", "cover-art"));
            root.Add(title);
            start.Focus();
        }

        private void StartRun()
        {
            session = new GameSession(stage);
            record = new PlayRecord(BuildId, stage.id);
            record.Add("start", stage.rules);
            anchor = attached = null;
            misses.Clear();
            conversation = null;
            BuildGame();
            SwitchTimeline(true);
            timeline.Panel.Q<Button>("feed-tab").Focus();
        }

        private void BuildGame()
        {
            if (desktop) { BuildDesktop(); return; }
            root.Clear();
            root.EnableInClassList("social", social);
            root.EnableInClassList("dense", dense);
            timeline = new TimelineView(art, run, social, dense);
            reader = null;
            var game = Box("game");
            header = Box("header");
            game.Add(header);
            workspace = Box("workspace");
            game.Add(workspace);
            root.Add(game);
            if (social) workspace.Add(BuildProfile());
            RefreshHeader();
            UpdateLayout();
        }

        private void UpdateLayout()
        {
            root.EnableInClassList("narrow", root.layout.width < 790);
            int width = panelSettings.targetTexture != null ? panelSettings.targetTexture.width : Screen.width;
            root.EnableInClassList("compact-view", width < 1024 || root.layout.width < 1140 || root.layout.height < 610);
        }

        private VisualElement BuildProfile()
        {
            var profile = Box("panel profile");
            var image = art.Picture("Media/hero", "portrait");
            var avatar = art.Picture("Media/" + stage.avatar, "player-icon");
            var toggle = Control("", null, "quiet compact", "toggle-portrait");
            void Sync()
            {
                image.style.display = portrait ? DisplayStyle.Flex : DisplayStyle.None;
                avatar.style.display = portrait ? DisplayStyle.None : DisplayStyle.Flex;
                toggle.text = portrait ? "초상화 접기" : "초상화 펼치기";
            }
            toggle.clicked += () => { portrait = !portrait; Sync(); };
            Sync();
            profile.Add(image);
            profile.Add(avatar);
            profile.Add(Text(stage.account, "author"));
            profile.Add(Text("내 프로필", "meta"));
            profile.Add(toggle);
            if (dense)
            {
                var pin = Box("pinned-post");
                pin.name = "pinned-post";
                profile.Add(pin);
            }
            return profile;
        }

        private void RefreshFeed(Message active, bool miss = false)
        {
            timeline.Refresh(anchor, active, misses, miss);
            if (desktop)
            {
                RefreshCaption();
                RefreshPuzzle();
                return;
            }
            if (!dense) return;
            var pin = workspace.Q("pinned-post");
            pin.Clear();
            if (anchor == null) return;
            pin.Add(Text("선택한 근거", "meta"));
            var button = Control("", () => Navigate(Page.Post, anchor), "pin-link", "open-anchor");
            button.Add(Text($"{anchor.author}  ·  {anchor.time}", "author"));
            button.Add(art.Picture("Words/" + anchor.words, "pin-words"));
            button.Add(art.Picture("Media/" + anchor.media, "pin-image"));
            pin.Add(button);
        }

        private void RefreshHeader(ScoreChange change = default)
        {
            if (desktop) { RefreshDesktop(change); return; }
            header.Clear();
            var brand = Box("brand");
            if (social) brand.Add(art.Picture("Media/" + stage.avatar, "compact-avatar"));
            brand.Add(Text("카오라인", "wordmark"));
            brand.Add(Text(stage.day + (run.IsEvening ? "일 차 · 밤" : "일 차 · 낮"), "phase"));
            brand.Add(Text(BuildId, "meta header-version", "version"));
            header.Add(brand);
            header.Add(LayoutPicker(false));
            var status = Box("status");
            status.Add(Meter("팔로워", run.Followers, "followers", change.Followers - change.OldFollowers, true));
            status.Add(Meter("의심도", run.Suspicion, "suspicion", change.Suspicion - change.OldSuspicion, false));
            header.Add(status);
            var next = Box("advance-slot");
            header.Add(next);
            if (!run.IsEvening)
            {
                var evening = Control("저녁으로", EnterEvening, "primary advance", "open-evening");
                evening.SetEnabled(run.CanOpenEvening);
                next.Add(evening);
            }
            else if (run.Complete)
                next.Add(Control("처음부터", StartRun, "primary advance", "restart"));
            else
                next.Add(Text($"답장 {run.Answered}/{run.Upload.Comments.Count}", "meta reply-count", "progress"));
        }

        private static string Signed(int delta) => delta.ToString("+0;-0;0");

        private static string Tone(int delta, bool positiveIsGood) =>
            (delta > 0) == positiveIsGood ? "gain" : "loss";

        private static VisualElement Meter(string title, int value, string name, int delta, bool positiveIsGood)
        {
            var meter = Box("meter");
            meter.Add(Text(title, "meta"));
            meter.Add(Text(value.ToString(), "meter-value", name));
            if (delta != 0)
            {
                var chip = Text(Signed(delta), "meter-change " + Tone(delta, positiveIsGood), name + "-delta");
                meter.Add(chip);
                chip.schedule.Execute(() => chip.AddToClassList("faded")).ExecuteLater(3500);
            }
            return meter;
        }

        private static VisualElement ChangeLine(ScoreChange change, string reason)
        {
            var line = Box("change-line");
            if (change.Bonus != 0) reason += " · 보너스 " + Signed(change.Bonus) + " 포함";
            line.Add(Text(reason, "change-reason"));
            void Add(string title, string name, int from, int to, bool positiveIsGood)
            {
                if (from == to) return;
                int delta = to - from;
                line.Add(Text($"{title} {from} → {to} ({Signed(delta)})",
                    "change-value " + Tone(delta, positiveIsGood), name + "-change"));
            }
            Add("팔로워", "followers", change.OldFollowers, change.Followers, true);
            Add("의심도", "suspicion", change.OldSuspicion, change.Suspicion, false);
            return line;
        }

        private void SwitchTimeline(bool feed)
        {
            showingFeed = feed;
            BuildTimeline();
            Navigate(feed ? Page.Feed : Page.Letter);
        }

        private void BuildTimeline()
        {
            timeline.Panel?.RemoveFromHierarchy();
            if (showingFeed || !social)
            {
                timeline.Build(showingFeed, SwitchTimeline, CancelConnection, () => Navigate(Page.Draft),
                    post => Navigate(Page.Post, post), PickPost, letter => Navigate(Page.Letter, letter: letter),
                    () => Navigate(Page.Published), Photo);
                workspace.Insert(0, timeline.Panel);
            }
        }

        private void Navigate(Page page, Post post = null, Letter letter = null)
        {
            nav.Navigate(page, post, letter);
            if (letter != null) conversation = letter;
            RenderPage();
        }

        private void RenderPage()
        {
            var page = nav.Page;
            if (desktop) RefreshCaption();
            reader?.RemoveFromHierarchy();
            reader = null;
            if (showingFeed || !social)
            {
                timeline.Panel.style.display = social && page != Page.Feed ? DisplayStyle.None : DisplayStyle.Flex;
                Message active = page == Page.Letter ? nav.Letter : nav.Post;
                RefreshFeed(active);
            }
            if (social && page == Page.Feed) return;
            SetReader(BuildReader());
        }

        private void SetReader(VisualElement panel)
        {
            reader?.RemoveFromHierarchy();
            reader = panel;
            workspace.Insert(showingFeed || !social ? 1 : 0, reader);
        }

        private VisualElement BuildReader()
        {
            if (desktop && nav.Page == Page.Draft) return DesktopDraft();
            if (desktop && nav.Page == Page.Letter) return DesktopNight();
            var panel = Box("panel reader");
            var heading = Box("reader-heading");
            bool thread = nav.Page == Page.Letter && social;
            heading.Add(Text(nav.Page switch
            {
                Page.Post => "게시물",
                Page.Compare => "게시물 비교",
                Page.Draft => "업로드 초안",
                Page.Published => "내 게시물",
                Page.Letter => thread ? "내 게시물" : "팬 댓글",
                _ => "타임라인"
            }, "section-title"));
            if (nav.CanReturn)
                heading.Add(Control("돌아가기", ReturnFromQuote, "quiet", "back-to-quote"));
            else if (social)
            {
                if (thread) heading.Add(Text(ThreadHeading(), "meta", "thread-heading"));
                heading.Add(Control("홈 피드", BackToFeed, "quiet", "back-to-feed"));
            }
            panel.Add(heading);
            var detail = new ScrollView { name = "reader", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            detail.AddToClassList("reader-scroll");
            var content = Box(thread ? "reader-content" : "reader-content padded");
            switch (nav.Page)
            {
                case Page.Post: BuildPost(content, nav.Post); break;
                case Page.Compare: BuildComparison(content); break;
                case Page.Draft: BuildDraft(content); break;
                case Page.Published: BuildPublished(content); break;
                case Page.Letter:
                    if (thread) BuildThread(content);
                    else BuildLetter(content, nav.Letter);
                    break;
                default:
                    content.Add(Text("게시물 속 단서를 찾아보세요.", "empty-title"));
                    content.Add(Text("게시물을 열고 첫 글을 선택한 뒤, 단서가 이어지는 글을 연결하세요.", "description"));
                    break;
            }
            detail.Add(content);
            panel.Add(detail);
            if (nav.Page == Page.Draft)
            {
                // Keep submission in view even with a full 30-symbol draft.
                var actions = content.Q("actions");
                actions.AddToClassList("draft-footer");
                panel.Add(actions);
            }
            return panel;
        }

        private void BackToFeed()
        {
            if (showingFeed) Navigate(Page.Feed);
            else SwitchTimeline(true);
            if (desktop) timeline.Scroll.Focus();
            else timeline.Panel.Q<Button>("feed-tab").Focus();
        }

        private void PickPost(Post item)
        {
            if (desktop)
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
                return;
            }
            if (item == anchor) CancelConnection();
            else if (anchor == null) StartConnection(item);
            else Attach(item);
        }

        private void StartConnection(Post item)
        {
            if (item != anchor) misses.Clear();
            anchor = item;
            record.Add("first", item.id);
            if (social && nav.Page == Page.Feed) RefreshFeed(null);
            else if (social) BackToFeed();
            else
            {
                Navigate(Page.Post, item);
                timeline.Panel.Q<Button>("cancel-connection").Focus();
            }
        }

        private void CancelConnection()
        {
            attached = null;
            anchor = null;
            misses.Clear();
            bool fromHeader = root.panel.focusController.focusedElement == timeline.Panel.Q("cancel-connection");
            if (social && nav.Page == Page.Feed) RefreshFeed(null);
            else Navigate(nav.Page, nav.Post);
            if (fromHeader || root.panel.focusController.focusedElement == null)
                timeline.Panel.Q<Button>("feed-tab").Focus();
        }

        private void Attach(Post item)
        {
            if (anchor == null) return;
            var result = run.Connect(anchor.id, item.id);
            record.Add("connect", $"{anchor.id} {item.id} {result}");
            if (result == Connection.Invalid) return;
            if (social && result == Connection.Miss && nav.Page == Page.Feed)
            {
                misses.Add(item);
                RefreshFeed(null, true);
                return;
            }
            misses.Clear();
            var basis = anchor;
            anchor = null;
            attached = item;
            if (result == Connection.Found) Navigate(Page.Draft);
            else Navigate(Page.Compare, basis);
            reader.Q<Button>(result == Connection.Found ? "compare-" + basis.id : "retry-connection").Focus();
        }

        private void Publish()
        {
            if (!run.PublishSymbols(nav.Draft)) return;
            record.Add("upload", $"{string.Join(",", nav.Draft)} {run.Followers}");
            nav.Draft.Clear();
            anchor = null;
            if (desktop)
            {
                EnterEvening();
                return;
            }
            RefreshHeader(run.UploadChange);
            SwitchTimeline(true);
            Navigate(Page.Published);
            header.Q<Button>("open-evening").Focus();
        }

        private void EnterEvening()
        {
            if (!run.OpenEvening()) return;
            record.Add("night", stage.id);
            RefreshHeader(desktop ? run.UploadChange : default);
            SwitchTimeline(false);
            if (desktop) reader.Q<Button>("letter-" + nav.Letter.id).Focus();
            else if (social) reader.Q<Button>("back-to-feed").Focus();
            else timeline.Panel.Q<Button>("inbox-tab").Focus();
        }

        private void BuildPost(VisualElement content, Post item)
        {
            content.Add(Text(item.author, "detail-author"));
            content.Add(Text($"{item.time} · 좋아요 {item.likes}", "meta"));
            content.Add(art.Picture("Words/" + item.words, "words"));
            content.Add(Photo(item.media));
            if (!desktop) AddQuote(content, item.link, item.reply ? "답장한 게시물" : "인용 게시물");
            if (desktop && run.CanConnect)
            {
                bool selected = run.Scraps.Contains(item);
                var scrap = Control(selected ? "선택됨" : "스크랩", () => PickPost(item),
                    "primary detail-action", run.Scraps.First == null ? "start-connection" : "attach-post");
                scrap.SetEnabled(run.Scraps.CanAdd(item));
                content.Add(scrap);
                return;
            }
            if (!run.CanConnect)
                return;

            if (anchor == null)
                content.Add(Control("첫 글 선택", () => StartConnection(item), "primary detail-action", "start-connection"));
            else if (anchor == item)
                content.Add(Text("피드에서 붙일 글을 선택하세요.", "description"));
            else
                content.Add(Control("이 글 연결", () => Attach(item), "primary detail-action", "attach-post"));
            if (run.HasDraft && social)
                content.Add(Control("업로드 초안 보기", () => Navigate(Page.Draft), "quiet detail-action", "open-draft"));
        }

        private void BuildComparison(VisualElement content)
        {
            content.Add(Pair(nav.Post, attached));
            content.Add(Text("이 두 글은 이어지지 않아요. 다른 단서를 찾아보세요.", "description"));
            content.Add(Control("다른 글 연결하기", () => StartConnection(nav.Post), "primary detail-action", "retry-connection"));
        }

        private void BuildDraft(VisualElement content)
        {
            var trend = stage.trend;
            content.AddToClassList("draft");
            var sources = Pair(run.Scraps.First, run.Scraps.Second);
            var toggle = Control("근거 두 글 접기", null, "source-toggle", "toggle-sources");
            toggle.clicked += () =>
            {
                bool show = sources.style.display.value == DisplayStyle.None;
                sources.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                toggle.text = show ? "근거 두 글 접기" : "근거 두 글 펼치기";
            };
            content.Add(toggle);
            content.Add(sources);
            var feedback = Box("feedback");
            feedback.Add(Text(trend.title, "section-title"));
            feedback.Add(art.Picture("Words/" + trend.responseWords, "words"));
            content.Add(feedback);
            content.Add(picker.Build(stage, true, nav.Draft, Publish, id => record.Add("symbol", id)));
        }

        private void BuildPublished(VisualElement content)
        {
            var post = run.Upload;
            content.Add(Text(post.Author + " · " + post.Time, "meta"));
            var preview = Box("publication-preview");
            AddPublication(preview);
            content.Add(preview);
            content.Add(ChangeLine(run.UploadChange, "업로드"));
            if (!desktop)
                foreach (var source in post.Sources)
                    AddQuote(content, source.id, "근거 게시물");
            if (run.IsEvening)
                content.Add(Control(ProgressText(), () => SwitchTimeline(false), "primary detail-action", "view-thread"));
            else
                content.Add(Text("업로드했어요. 저녁에 팬들의 댓글을 확인하세요.", "verdict good", "upload-verdict"));
        }

        private void AddPublication(VisualElement content)
        {
            var copy = Box("publication-copy");
            if (!desktop) copy.Add(Text(run.Upload.Body, "section-title", "published-body"));
            var row = Box("symbol-row");
            row.name = "published-symbols";
            foreach (var symbol in run.Upload.Symbols)
                row.Add(art.Picture("Words/" + symbol.words, "symbol"));
            copy.Add(row);
            content.Add(copy);
            content.Add(Photo(run.Upload.Media));
        }

        private string ThreadHeading() => run.Complete ? ProgressText() : $"팬 댓글 {run.Upload.Comments.Count}개";

        private string ProgressText() => $"팬 댓글 {run.Upload.Comments.Count}개 · 답장 {run.Answered}/{run.Upload.Comments.Count}";

        private void BuildLetter(VisualElement content, Letter letter)
        {
            content.Add(Text(letter.author, "detail-author"));
            content.Add(Text($"{letter.time} · 내 게시물에 남긴 댓글", "meta"));
            AddComment(content, letter);
            if (run.Result(letter.id).grade == Judgment.None) content.Add(ReplyPicker(letter));
            else content.Add(ReactionView(letter));
        }

        private void AddComment(VisualElement content, Letter letter)
        {
            var message = Box("comment-body");
            message.Add(art.Picture("Words/" + letter.words, "words"));
            message.Add(Photo(letter.media));
            content.Add(message);
            AddQuote(content, letter.link, "관련 게시물");
        }

        private VisualElement ReplyPicker(Letter letter) =>
            picker.Build(stage, false, nav.ReplyTo(letter), () => Reply(letter),
                id => record.Add("select", letter.id + " " + id), desktop);

        private void BuildThread(VisualElement content)
        {
            var post = run.Upload;
            var parent = timeline.SocialRow(stage.avatar, post.Author, post.Time + " · 내가 쓴 글", "thread-root");
            parent.AddToClassList("thread-head");
            parent.Q("body").AddToClassList("publication-preview");
            AddPublication(parent.Q("body"));
            foreach (var source in post.Sources)
                AddQuote(parent.Q("links"), source.id, "근거");
            content.Add(parent);
            content.Add(ChangeLine(run.UploadChange, "업로드"));
            System.Action restoreConversation = null;
            foreach (var letter in post.Comments)
            {
                var row = timeline.SocialRow(letter.avatar, letter.author, letter.time, "comment-" + letter.id);
                row.AddToClassList("comment");
                var body = row.Q("body");
                AddComment(body, letter);
                var detail = Box("nested");
                detail.name = "conversation-" + letter.id;
                var toggle = Control("", null, "post-link", "letter-" + letter.id);
                row.Q("links").Add(toggle);
                row.Q(className: "social-copy").Add(detail);
                content.Add(row);
                toggle.text = run.Result(letter.id).grade != Judgment.None ? "답장 완료 · 대화 보기" : "답글 쓰기";
                detail.style.display = DisplayStyle.None;
                void ToggleConversation()
                {
                    bool answered = run.Result(letter.id).grade != Judgment.None;
                    bool open = detail.style.display.value == DisplayStyle.None;
                    if (open)
                    {
                        conversation = letter;
                        nav.SelectLetter(letter);
                    }
                    else if (conversation == letter) conversation = null;
                    if (open && !answered)
                    {
                        // Preserve each unsent selection, but expose only one composer at a time.
                        foreach (var other in post.Comments)
                        {
                            if (other == letter || run.Result(other.id).grade != Judgment.None) continue;
                            var otherDetail = content.Q("conversation-" + other.id);
                            otherDetail.Clear();
                            otherDetail.style.display = DisplayStyle.None;
                            content.Q<Button>("letter-" + other.id).text = "답글 쓰기";
                        }
                    }
                    detail.Clear();
                    detail.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                    toggle.text = open ? "접기" : answered ? "답장 완료 · 대화 보기" : "답글 쓰기";
                    if (open)
                    {
                        detail.Add(answered ? ReactionView(letter) : ReplyPicker(letter));
                        Reveal(detail.ElementAt(0));
                    }
                }
                toggle.clicked += ToggleConversation;
                if (conversation == letter) restoreConversation = ToggleConversation;
            }
            // Opening a composer closes its siblings, so all five rows must exist first.
            restoreConversation?.Invoke();
        }

        private void Reply(Letter letter)
        {
            var choice = nav.ReplyTo(letter);
            if (choice.Count != 1) return;
            var grade = run.Reply(letter.id, choice[0]);
            if (grade == Judgment.None) return;

            record.Add("reply", $"{letter.id} {choice[0]} {grade} {run.Followers} {run.Suspicion}");
            nav.ClearReply(letter);
            RefreshHeader(run.ReplyChange(letter.id));
            if (desktop) { DisplayAnswer(); return; }
            if (social)
            {
                reader.Q<Label>("thread-heading").text = ThreadHeading();
                var comment = reader.Q("comment-" + letter.id);
                var detail = comment.Q("conversation-" + letter.id);
                detail.Clear();
                detail.Add(ReactionView(letter));
                var toggle = comment.Q<Button>("letter-" + letter.id);
                toggle.text = "접기";
                toggle.Focus();
                Reveal(detail.ElementAt(0));
            }
            else
            {
                Navigate(Page.Letter, letter: letter);
                timeline.Panel.Q<Button>("letter-" + letter.id).Focus();
                Reveal(reader.Q(className: "reply-result"));
            }
        }

        private static void Reveal(VisualElement item)
        {
            // Wait for the newly attached composer or verdict to have real bounds before scrolling.
            item.RegisterCallbackOnce<GeometryChangedEvent>(_ =>
            {
                item.schedule.Execute(() => item.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(item));
            });
        }

        private VisualElement ReactionView(Letter letter)
        {
            var (face, grade) = run.Result(letter.id);
            var reply = Box("feedback reply-result");
            var mine = Byline(stage.avatar, "내 답장");
            reply.Add(mine);
            if (!desktop) reply.Add(art.Picture("Words/" + face.words, "words"));
            var (label, reaction, style) = grade switch
            {
                Judgment.Super => ("슈퍼 정답", letter.superReaction, "good"),
                Judgment.Good => ("정답", letter.goodReaction, "partial"),
                _ => ("오답", letter.wrongReaction, "wrong")
            };
            if (desktop)
            {
                var change = run.ReplyChange(letter.id);
                var line = Box("reply-line");
                line.Add(art.Picture("Words/" + face.words, "words"));
                line.Add(Text($"{label}    팔로워 {Signed(change.Followers - change.OldFollowers)}    의심도 {Signed(change.Suspicion - change.OldSuspicion)}",
                    "verdict " + style, "reply-verdict"));
                reply.Add(line);
                var fan = Byline(letter.avatar, letter.author);
                // The pilot supplies comment times only. Sequence replies after the last incoming comment.
                var latest = System.TimeSpan.Zero;
                foreach (var comment in run.Upload.Comments)
                    if (System.TimeSpan.TryParse(comment.time, out var time) && time > latest) latest = time;
                foreach (var id in run.ReplyOrder)
                {
                    if (id == letter.id) break;
                    latest += System.TimeSpan.FromMinutes(2);
                }
                string Stamp(int minutes) => (latest + System.TimeSpan.FromMinutes(minutes)).ToString(@"hh\:mm");
                mine.Add(Text(Stamp(1), "meta"));
                fan.Add(Text(Stamp(2), "meta"));
                reply.Add(fan);
                reply.Add(Text(grade == Judgment.Super ? "■■ ■■■■  (≧▽≦)" :
                    grade == Judgment.Good ? "■■■  (^_^)" : "■■ ■■  (T_T)", "fan-response"));
                if (!string.IsNullOrEmpty(reaction.media)) reply.Add(Photo(reaction.media));
                return reply;
            }
            reply.Add(Byline(letter.avatar, letter.author));
            var response = Box("reaction");
            response.Add(Text(reaction.text, "description fan-response"));
            response.Add(Text(label, "verdict stamp " + style, "reply-verdict"));
            reply.Add(response);
            reply.Add(ChangeLine(run.ReplyChange(letter.id), "답장 결과"));
            if (!string.IsNullOrEmpty(reaction.media)) reply.Add(Photo(reaction.media));
            return reply;
        }

        private VisualElement Byline(string avatar, string author)
        {
            var line = Box("byline");
            line.Add(art.Picture("Media/" + avatar, "avatar"));
            line.Add(Text(author, "author"));
            return line;
        }

        private VisualElement Pair(Post basePost, Post attachment)
        {
            var pair = Box("pair");
            pair.Add(ComparisonCard("첫 번째 글", basePost));
            pair.Add(ComparisonCard("두 번째 글", attachment));
            return pair;
        }

        private Button ComparisonCard(string label, Post item)
        {
            var card = Control(string.Empty, null, "comparison-card", "compare-" + item.id);
            card.clicked += () => OpenQuote(item, card);
            card.Add(Text(label, "meta"));
            card.Add(Text(item.author, "author"));
            card.Add(art.Picture("Media/" + item.media, "comparison-image"));
            return card;
        }

        private void AddQuote(VisualElement content, string id, string label)
        {
            var quoted = stage.FindPost(id);
            if (quoted != null)
            {
                var link = Control($"{label} · {quoted.author} · {quoted.time}   원문 보기", null, "quote", "quote-" + id);
                link.clicked += () => OpenQuote(quoted, link);
                content.Add(link);
            }
        }

        private Button Photo(string key)
        {
            var button = Control(string.Empty, () => ShowPhoto(key), "photo", "photo-" + key);
            button.Add(art.Picture("Media/" + key, "photo-image"));
            button.Add(Text("확대", "zoom-label"));
            return button;
        }

        private void OpenQuote(Post item, Button link)
        {
            nav.OpenQuote(item, reader, link);
            if (desktop) RefreshCaption();
            SetReader(BuildReader());
            reader.Q<Button>("back-to-quote").Focus();
        }

        private void ReturnFromQuote()
        {
            SetReader(nav.Return(BuildReader));
            if (desktop) RefreshCaption();
        }

        private void ShowPhoto(string key)
        {
            var dialog = Box("photo-dialog");
            var close = Control("닫기", overlay.Close, "quiet close-photo", "close-photo");
            dialog.Add(close);
            dialog.Add(art.Picture("Media/" + key, "zoom-image"));
            overlay.Show(dialog, close);
        }

    }
}
