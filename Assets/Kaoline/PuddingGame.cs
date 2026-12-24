using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    public sealed class PuddingGame : MonoBehaviour
    {
        private enum Page { Feed, Post, Compare, Draft, Published, Letter }

        private const string ResourceRoot = "Kaoline/";
        private const string Account = "@kao_kao";
        private readonly Dictionary<string, Texture2D> artwork = new();
        private readonly Stack<(Page page, Post post)> history = new();
        private PuddingStage stage;
        private PuddingRun run;
        private PanelSettings panelSettings;
        private VisualElement root;
        private VisualElement overlay;
        private VisualElement previousFocus;
        private ScrollView feedScroll;
        private Page page;
        private Post post;
        private Post anchor;
        private Post attached;
        private Connection comparison;
        private Judgment publication;
        private bool showingFeed;

        private void Start()
        {
            stage = PuddingStage.Load();
            panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            panelSettings.themeStyleSheet = Resources.Load<ThemeStyleSheet>(ResourceRoot + "Theme");
            panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panelSettings.referenceResolution = new Vector2Int(1280, 800);
            panelSettings.match = 0.5f;

            var ui = new GameObject("Kaoline UI");
            ui.transform.SetParent(transform, false);
            ui.SetActive(false);
            var document = ui.AddComponent<UIDocument>();
            document.panelSettings = panelSettings;
            ui.SetActive(true);

            root = document.rootVisualElement;
            root.styleSheets.Add(Resources.Load<StyleSheet>(ResourceRoot + "Pudding"));
            root.style.unityFontDefinition = FontDefinition.FromFont(Resources.Load<Font>(ResourceRoot + "GowunDodum-Regular"));
            root.AddToClassList("shell");
            root.RegisterCallback<GeometryChangedEvent>(_ => UpdateLayout());
            root.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Escape && overlay != null)
                {
                    CloseOverlay();
                    evt.StopPropagation();
                }
            }, TrickleDown.TrickleDown);
            ShowTitle();
        }

        private void OnDestroy()
        {
            if (panelSettings != null)
                Destroy(panelSettings);
        }

        private void ShowTitle()
        {
            root.Clear();
            var title = Box("title-screen");
            var intro = Box("title-content");
            intro.Add(Text("카오라인", "game-title"));
            intro.Add(Text("낮에는 피드 속 단서를 이어 유행을 찾고, 밤에는 팬의 마음을 읽어 카오모지로 답하세요.", "intro-copy"));
            intro.Add(Control("시작하기", StartRun, "primary title-action", "start-run"));
            title.Add(intro);
            title.Add(Picture("Media/hero", "cover-art"));
            root.Add(title);
        }

        private void StartRun()
        {
            run = new PuddingRun(stage);
            anchor = null;
            attached = null;
            post = null;
            publication = Judgment.None;
            showingFeed = true;
            feedScroll = null;
            Navigate(Page.Feed);
        }

        private void Render()
        {
            var scrollOffset = feedScroll?.scrollOffset ?? Vector2.zero;
            CloseOverlay();
            root.Clear();
            var shell = Box("game");
            shell.Add(BuildHeader());
            var workspace = Box("workspace");
            workspace.Add(BuildTimeline());
            workspace.Add(BuildReader());
            shell.Add(workspace);
            root.Add(shell);
            UpdateLayout();
            if (scrollOffset != Vector2.zero)
            {
                var timeline = feedScroll;
                timeline.schedule.Execute(() => timeline.scrollOffset = scrollOffset).ExecuteLater(1);
            }
        }

        private void UpdateLayout()
        {
            root.EnableInClassList("narrow", root.layout.width < 790);
        }

        private VisualElement BuildHeader()
        {
            var header = Box("header");
            var brand = Box("brand");
            brand.Add(Text("카오라인", "wordmark"));
            brand.Add(Text(run.IsEvening ? "1일 차 · 밤" : "1일 차 · 낮", "phase"));
            header.Add(brand);

            var status = Box("status");
            status.Add(Meter("팔로워", run.Followers, "followers"));
            status.Add(Meter("의심도", run.Suspicion, "suspicion"));
            header.Add(status);

            if (!run.IsEvening)
                header.Add(Control("저녁으로", RequestEvening, "primary advance", "open-evening"));
            else if (run.ReplyJudgment != Judgment.None)
                header.Add(Control("처음부터", StartRun, "primary advance", "restart"));
            return header;
        }

        private static VisualElement Meter(string title, int value, string name)
        {
            var meter = Box("meter");
            meter.Add(Text(title, "meta"));
            meter.Add(Text(value.ToString(), "meter-value", name));
            return meter;
        }

        private VisualElement BuildTimeline()
        {
            var panel = Box("panel timeline");
            var tabs = Box("tabs");
            tabs.Add(Control("피드", () => SwitchTimeline(true), showingFeed ? "tab active" : "tab", "feed-tab"));
            var inbox = Control("편지함", () => SwitchTimeline(false), showingFeed ? "tab" : "tab active", "inbox-tab");
            inbox.SetEnabled(run.IsEvening);
            tabs.Add(inbox);
            panel.Add(tabs);

            if (anchor != null)
            {
                var selection = Box("selection");
                selection.Add(Text("열어 둔 글 · " + anchor.author, "selection-label"));
                selection.Add(Control("취소", CancelConnection, "quiet compact"));
                panel.Add(selection);
            }

            feedScroll = new ScrollView { name = "timeline", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            feedScroll.AddToClassList("feed-scroll");
            if (showingFeed)
            {
                if (run.PublishedFace != null)
                    feedScroll.Add(Card(Account, "10:15 · 내 업로드", stage.trend.basePost, run.PublishedFace.id, () => Navigate(Page.Published), "published-post"));
                foreach (var item in stage.posts.OrderByDescending(item => item.time, StringComparer.Ordinal))
                {
                    var card = Card(item.author, $"{item.time} · 좋아요 {item.likes}", item.media, item.id, () => Navigate(Page.Post, item), "post-" + item.id);
                    card.EnableInClassList("current", page == Page.Post && post == item);
                    feedScroll.Add(card);
                }
            }
            else
            {
                var letter = stage.letter;
                var card = Card(letter.author, "1일 차 · 멘션", letter.media, letter.id, () => Navigate(Page.Letter), "letter-" + letter.id);
                card.EnableInClassList("current", page == Page.Letter);
                feedScroll.Add(card);
            }

            panel.Add(feedScroll);
            return panel;
        }

        private Button Card(string author, string meta, string photo, string words, Action open, string name)
        {
            var card = Control(string.Empty, open, "feed-card", name);
            card.Add(Picture("Media/" + photo, "thumbnail"));
            var content = Box("card-copy");
            content.Add(Text(author, "author"));
            content.Add(Text(meta, "meta"));
            content.Add(Picture("Words/" + words, "card-words"));
            card.Add(content);
            return card;
        }

        private VisualElement BuildReader()
        {
            var panel = Box("panel reader");
            var heading = Box("reader-heading");
            heading.Add(Text(page switch
            {
                Page.Post => "게시물",
                Page.Compare => "게시물 비교",
                Page.Draft => "업로드 초안",
                Page.Published => "공개 업로드",
                Page.Letter => "팬 편지",
                _ => "타임라인"
            }, "section-title"));
            if (history.Count > 0)
                heading.Add(Control("돌아가기", ReturnFromQuote, "quiet", "back-to-quote"));
            panel.Add(heading);

            var detail = new ScrollView { name = "reader", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            detail.AddToClassList("reader-scroll");
            var content = Box("reader-content");
            switch (page)
            {
                case Page.Post: BuildPost(content, post); break;
                case Page.Compare: BuildComparison(content); break;
                case Page.Draft: BuildDraft(content); break;
                case Page.Published: BuildPublished(content); break;
                case Page.Letter: BuildLetter(content); break;
                default:
                    content.Add(Text("게시물 속 단서를 찾아보세요.", "empty-title"));
                    content.Add(Text("먼저 게시물을 열어 비교를 시작하고, 단서가 이어지는 글을 붙이세요.", "description"));
                    break;
            }
            detail.Add(content);
            panel.Add(detail);
            return panel;
        }

        private void BuildPost(VisualElement content, Post item)
        {
            content.Add(Text(item.author, "detail-author"));
            content.Add(Text($"{item.time} · 좋아요 {item.likes}", "meta"));
            content.Add(Picture("Words/" + item.id, "words"));
            content.Add(Photo(item.media));
            AddQuote(content, item.link, item.reply ? "답장한 게시물" : "인용 게시물");
            if (!run.CanConnect)
                return;

            if (anchor == null)
                content.Add(Control("이 글로 비교 시작", () => StartConnection(item), "primary detail-action", "start-connection"));
            else if (anchor == item)
                content.Add(Text("피드에서 붙일 글을 선택하세요.", "description"));
            else
                content.Add(Control("이 글 붙이기", () => Attach(item), "primary detail-action", "attach-post"));
            if (run.HasDraft)
                content.Add(Control("업로드 초안 보기", () => Navigate(Page.Draft), "quiet detail-action", "open-draft"));
        }

        private void BuildComparison(VisualElement content)
        {
            content.Add(Pair(post, attached));
            var feedback = Box("feedback");
            if (comparison == Connection.Near)
            {
                feedback.Add(Text("답장 미리보기", "meta"));
                feedback.Add(Picture("Words/W1", "words"));
            }
            else
                feedback.Add(Text("아직 이어지는 반응을 찾지 못했어요.", "description"));
            content.Add(feedback);
            content.Add(Control("붙인 게시물 바꾸기", () => StartConnection(post), "primary detail-action", "retry-connection"));
        }

        private void BuildDraft(VisualElement content)
        {
            var trend = stage.trend;
            content.Add(Pair(stage.FindPost(trend.basePost), stage.FindPost(trend.attachedPost)));
            var feedback = Box("feedback");
            feedback.Add(Text("해금한 트렌드", "meta"));
            feedback.Add(Text(trend.title, "section-title"));
            feedback.Add(Picture("Words/R1", "words"));
            content.Add(feedback);
            content.Add(Picker("공개 업로드", Publish));
        }

        private void BuildPublished(VisualElement content)
        {
            content.Add(Text(Account + " · 10:15", "meta"));
            content.Add(Text(stage.trend.title, "section-title"));
            content.Add(Picture("Words/" + run.PublishedFace.id, "words"));
            var result = publication == Judgment.Good ? "적합한 업로드" : "부적합한 업로드";
            content.Add(Text(result, publication == Judgment.Good ? "verdict good" : "verdict wrong", "upload-verdict"));
            var source = stage.FindPost(stage.trend.basePost);
            content.Add(Photo(source.media));
            AddQuote(content, source.id, "인용 원문");
        }

        private void BuildLetter(VisualElement content)
        {
            var letter = stage.letter;
            content.Add(Text(letter.author, "detail-author"));
            content.Add(Text("1일 차 · 멘션", "meta"));
            content.Add(Picture("Words/" + letter.id, "words"));
            content.Add(Photo(letter.media));
            AddQuote(content, letter.link, "관련 게시물");

            switch (run.ReplyJudgment)
            {
                case Judgment.None:
                    content.Add(Picker("공개 답장 보내기", Reply, SkipLetter));
                    break;
                case Judgment.Skipped:
                    content.Add(Text("이 편지를 건너뛰었어요.", "verdict", "reply-verdict"));
                    break;
                default:
                    var reply = Box("feedback reply-result");
                    reply.Add(Text("내 답장", "meta"));
                    reply.Add(Picture("Words/" + run.ReplyFace.id, "words"));
                    var (label, reaction, style) = run.ReplyJudgment switch
                    {
                        Judgment.Super => ("슈퍼 정답", "♡♡", "good"),
                        Judgment.Good => ("중간 정답", "♡", "partial"),
                        _ => ("오답", "…?", "wrong")
                    };
                    reply.Add(Text(label + "  " + reaction, "verdict " + style, "reply-verdict"));
                    if (run.ReplyJudgment == Judgment.Super)
                        reply.Add(Photo(letter.media + "_after"));
                    content.Add(reply);
                    break;
            }
        }

        private VisualElement Picker(string submitLabel, Action<string> submit, Action skip = null)
        {
            var compose = Box("compose");
            compose.Add(Text("보낼 카오모지", "section-title"));
            var grid = Box("face-grid");
            string chosen = null;
            var send = Control(submitLabel, () => submit(chosen), "primary", "submit-face");
            send.SetEnabled(false);
            foreach (var face in stage.faces)
            {
                var button = Control(string.Empty, () =>
                {
                    chosen = face.id;
                    foreach (var option in grid.Children())
                        option.EnableInClassList("chosen", option.name == "face-" + chosen);
                    send.SetEnabled(true);
                }, "face", "face-" + face.id);
                button.Add(Picture("Words/" + face.id, "face-words"));
                grid.Add(button);
            }
            compose.Add(grid);
            var actions = Box("compose-actions");
            if (skip != null)
                actions.Add(Control("건너뛰기", skip, "quiet", "skip-letter"));
            actions.Add(send);
            compose.Add(actions);
            return compose;
        }

        private VisualElement Pair(Post basePost, Post attachment)
        {
            var pair = Box("pair");
            pair.Add(ComparisonCard("열어 둔 글", basePost));
            pair.Add(ComparisonCard("붙인 글", attachment));
            return pair;
        }

        private Button ComparisonCard(string label, Post item)
        {
            var card = Control(string.Empty, () => OpenQuote(item), "comparison-card");
            card.Add(Text(label, "meta"));
            card.Add(Text(item.author, "author"));
            card.Add(Picture("Media/" + item.media, "comparison-image"));
            return card;
        }

        private void AddQuote(VisualElement content, string id, string label)
        {
            var quoted = stage.FindPost(id);
            if (quoted != null)
                content.Add(Control($"{label} · {quoted.author} · {quoted.time}   원문 보기", () => OpenQuote(quoted), "quote", "quote-" + id));
        }

        private Button Photo(string key)
        {
            var button = Control(string.Empty, () => ShowPhoto(key), "photo", "photo-" + key);
            button.Add(Picture("Media/" + key, "photo-image"));
            button.Add(Text("확대", "zoom-label"));
            return button;
        }

        private void StartConnection(Post item)
        {
            anchor = item;
            Navigate(Page.Post, item);
        }

        private void CancelConnection()
        {
            anchor = null;
            Render();
        }

        private void Attach(Post item)
        {
            comparison = run.Connect(anchor.id, item.id);
            if (comparison == Connection.Invalid)
                return;

            var basis = anchor;
            anchor = null;
            attached = item;
            if (comparison == Connection.Found)
                Navigate(Page.Draft);
            else
                Navigate(Page.Compare, basis);
        }

        private void Publish(string face)
        {
            publication = run.Publish(face);
            if (publication != Judgment.None)
                Navigate(Page.Published);
        }

        private void Reply(string face)
        {
            if (run.Reply(face) != Judgment.None)
                ShowReplyResult();
        }

        private void SkipLetter()
        {
            if (run.SkipLetter())
                ShowReplyResult();
        }

        private void ShowReplyResult()
        {
            Navigate(Page.Letter);
            var reader = root.Q<ScrollView>("reader");
            var verdict = reader.Q("reply-verdict");
            reader.schedule.Execute(() => reader.ScrollTo(verdict)).ExecuteLater(1);
        }

        private void RequestEvening()
        {
            if (run.PublishedFace != null)
            {
                EnterEvening(false);
                return;
            }

            var dialog = Box("dialog");
            dialog.Add(Text("저녁으로 넘어갈까요?", "section-title"));
            dialog.Add(Text("오늘 업로드를 건너뛰고 팬 편지를 열어요.", "description"));
            var actions = Box("compose-actions");
            var cancel = Control("취소", CloseOverlay, "quiet", "cancel-evening");
            actions.Add(cancel);
            actions.Add(Control("저녁으로", () => EnterEvening(true), "primary", "confirm-evening"));
            dialog.Add(actions);
            ShowOverlay(dialog, cancel);
        }

        private void EnterEvening(bool confirmed)
        {
            if (!run.OpenEvening(confirmed))
                return;

            anchor = null;
            SwitchTimeline(false);
        }

        private void SwitchTimeline(bool feed)
        {
            if (showingFeed != feed)
                feedScroll = null;
            showingFeed = feed;
            Navigate(feed ? Page.Feed : Page.Letter);
        }

        private void Navigate(Page next, Post item = null)
        {
            history.Clear();
            page = next;
            post = item;
            Render();
        }

        private void OpenQuote(Post item)
        {
            history.Push((page, post));
            page = Page.Post;
            post = item;
            Render();
        }

        private void ReturnFromQuote()
        {
            (page, post) = history.Pop();
            Render();
        }

        private void ShowPhoto(string key)
        {
            var dialog = Box("photo-dialog");
            var close = Control("닫기", CloseOverlay, "quiet close-photo", "close-photo");
            dialog.Add(close);
            dialog.Add(Picture("Media/" + key, "zoom-image"));
            ShowOverlay(dialog, close);
        }

        private void ShowOverlay(VisualElement dialog, VisualElement focus)
        {
            previousFocus = root.panel.focusController.focusedElement as VisualElement;
            root.ElementAt(0).SetEnabled(false);
            overlay = Box("overlay");
            overlay.name = "dialog-overlay";
            overlay.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == overlay)
                    CloseOverlay();
            });
            overlay.RegisterCallback<NavigationMoveEvent>(evt =>
            {
                var buttons = dialog.Query<Button>().ToList();
                if (buttons.Count < 2)
                    return;
                foreach (var button in buttons)
                {
                    if (button != root.panel.focusController.focusedElement)
                    {
                        button.Focus();
                        break;
                    }
                }
                evt.StopPropagation();
            }, TrickleDown.TrickleDown);
            overlay.Add(dialog);
            root.Add(overlay);
            focus.Focus();
        }

        private void CloseOverlay()
        {
            if (overlay == null)
                return;
            overlay.RemoveFromHierarchy();
            overlay = null;
            root.ElementAt(0).SetEnabled(true);
            previousFocus?.Focus();
            previousFocus = null;
        }

        private Image Picture(string path, string className)
        {
            if (!artwork.TryGetValue(path, out var texture))
            {
                texture = Resources.Load<Texture2D>(ResourceRoot + path);
                artwork.Add(path, texture);
            }
            var image = new Image { image = texture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            AddClasses(image, className);
            return image;
        }

        private static VisualElement Box(string classes)
        {
            var element = new VisualElement();
            AddClasses(element, classes);
            return element;
        }

        private static Label Text(string value, string classes, string name = null)
        {
            var label = new Label(value) { name = name, pickingMode = PickingMode.Ignore };
            AddClasses(label, classes);
            return label;
        }

        private static Button Control(string title, Action click, string classes, string name = null)
        {
            var button = new Button(click) { text = title, name = name };
            button.AddToClassList("control");
            AddClasses(button, classes);
            return button;
        }

        private static void AddClasses(VisualElement element, string names)
        {
            foreach (var name in names.Split(' '))
                element.AddToClassList(name);
        }
    }
}
