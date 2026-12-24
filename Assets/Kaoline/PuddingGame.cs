using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    public sealed class PuddingGame : MonoBehaviour
    {
        private const string ResourceRoot = "Kaoline/";
        private StageCatalog catalog;
        private PuddingStage stage;
        private PuddingRun run;
        private ReaderNavigation nav;
        private StageArt art;
        private TimelineView timeline;
        private FacePicker picker;
        private Overlay overlay;
        private PanelSettings panelSettings;
        private VisualElement root;
        private VisualElement workspace;
        private VisualElement reader;
        private Post anchor;
        private Post attached;
        private Connection comparison;
        private bool showingFeed;

        private void Start()
        {
            catalog = StageCatalog.Load();
            stage = catalog.Default;
            art = new StageArt();
            // The serialized panel carries Unity's ICU data into the player.
            panelSettings = Instantiate(Resources.Load<PanelSettings>(ResourceRoot + "PuddingPanel"));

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
            overlay = new Overlay(root);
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
#if UNITY_EDITOR || DEBUG
            intro.Add(StageSelector());
#endif
            title.Add(intro);
            title.Add(art.Picture("Media/hero", "cover-art"));
            root.Add(title);
        }

#if UNITY_EDITOR || DEBUG
        private Button StageSelector()
        {
            return Control(stage.title + " 선택", () =>
            {
                var dialog = Box("dialog");
                dialog.Add(Text("검수 스테이지", "section-title"));
                dialog.Add(Text("스테이지를 선택하면 새로 시작합니다.", "description"));
                foreach (var option in catalog.Stages)
                {
                    dialog.Add(Control(option.title + " · " + option.rules, () =>
                    {
                        overlay.Close();
                        stage = catalog.Find(option.id);
                        StartRun();
                    }, "quiet detail-action", "stage-" + option.id));
                }
                var cancel = Control("취소", overlay.Close, "quiet detail-action", "cancel-stage");
                dialog.Add(cancel);
                overlay.Show(dialog, cancel);
            }, "quiet compact stage-selector", "select-stage");
        }
#endif

        private void StartRun()
        {
            run = new PuddingRun(stage);
            nav = new ReaderNavigation(stage.letters[0]);
            art = new StageArt();
            timeline = new TimelineView(art);
            picker = new FacePicker(art);
            anchor = attached = null;
            comparison = Connection.Invalid;
            showingFeed = true;
            Navigate(Page.Feed);
        }

        private void Render(bool resetTimeline = false)
        {
            var offset = resetTimeline ? Vector2.zero : timeline.Scroll?.scrollOffset ?? Vector2.zero;
            overlay.Close();
            root.Clear();
            var shell = Box("game");
            shell.Add(BuildHeader());
            workspace = Box("workspace");
            Message current = nav.Page == Page.Letter ? nav.Letter : nav.Post;
            workspace.Add(timeline.Build(run, showingFeed, anchor, current, SwitchTimeline, CancelConnection,
                item => Navigate(Page.Post, item), letter => Navigate(Page.Letter, letter: letter),
                () => Navigate(Page.Published)));
            reader = BuildReader();
            workspace.Add(reader);
            shell.Add(workspace);
            root.Add(shell);
            UpdateLayout();
            if (offset != Vector2.zero)
            {
                var scroll = timeline.Scroll;
                scroll.schedule.Execute(() => scroll.scrollOffset = offset).ExecuteLater(1);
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
            brand.Add(Text(stage.day + (run.IsEvening ? "일 차 · 밤" : "일 차 · 낮"), "phase"));
            header.Add(brand);
#if UNITY_EDITOR || DEBUG
            header.Add(StageSelector());
#endif

            var status = Box("status");
            status.Add(Meter("팔로워", run.Followers, "followers"));
            status.Add(Meter("의심도", run.Suspicion, "suspicion"));
            header.Add(status);

            if (!run.IsEvening)
            {
                var evening = Control("저녁으로", RequestEvening, "primary advance", "open-evening");
                evening.SetEnabled(run.CanOpenEvening);
                header.Add(evening);
            }
            else if (run.Complete)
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

        private VisualElement BuildReader()
        {
            var panel = Box("panel reader");
            var heading = Box("reader-heading");
            heading.Add(Text(nav.Page switch
            {
                Page.Post => "게시물",
                Page.Compare => "게시물 비교",
                Page.Draft => "업로드 초안",
                Page.Published => "공개 업로드",
                Page.Letter => stage.IsPilot ? "팬 댓글" : "팬 편지",
                _ => "타임라인"
            }, "section-title"));
            if (nav.CanReturn)
                heading.Add(Control("돌아가기", ReturnFromQuote, "quiet", "back-to-quote"));
            panel.Add(heading);

            var detail = new ScrollView { name = "reader", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            detail.AddToClassList("reader-scroll");
            var content = Box("reader-content");
            switch (nav.Page)
            {
                case Page.Post: BuildPost(content, nav.Post); break;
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
            content.Add(art.Picture("Words/" + item.words, "words"));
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
            content.Add(Pair(nav.Post, attached));
            var feedback = Box("feedback");
            if (comparison == Connection.Near)
            {
                feedback.Add(Text("답장 미리보기", "meta"));
                feedback.Add(art.Picture("Words/" + stage.trend.wrongWords, "words"));
            }
            else
                feedback.Add(Text("아직 이어지는 반응을 찾지 못했어요.", "description"));
            content.Add(feedback);
            content.Add(Control("붙인 게시물 바꾸기", () => StartConnection(nav.Post), "primary detail-action", "retry-connection"));
        }

        private void BuildDraft(VisualElement content)
        {
            var trend = stage.trend;
            content.Add(Pair(run.DraftFirst, run.DraftSecond));
            var feedback = Box("feedback");
            feedback.Add(Text("해금한 트렌드", "meta"));
            feedback.Add(Text(trend.title, "section-title"));
            feedback.Add(art.Picture("Words/" + trend.responseWords, "words"));
            content.Add(feedback);
            content.Add(picker.Build(stage, true, nav.Draft, Publish));
        }

        private void BuildPublished(VisualElement content)
        {
            content.Add(Text(stage.account + " · " + stage.uploadTime, "meta"));
            content.Add(Text(stage.trend.title, "section-title"));
            var row = Box("symbol-row");
            foreach (var symbol in run.Published)
                row.Add(art.Picture("Words/" + symbol.words, stage.IsPilot ? "symbol" : "words"));
            content.Add(row);
            string result = stage.IsPilot ? $"기호 {run.Published.Count}개로 업로드했어요." :
                run.Publication == Judgment.Good ? "적합한 업로드" : "부적합한 업로드";
            content.Add(Text(result, run.Publication == Judgment.Good ? "verdict good" : "verdict wrong", "upload-verdict"));
            var source = stage.FindPost(stage.trend.basePost);
            content.Add(Photo(source.media));
            AddQuote(content, source.id, "인용 원문");
        }

        private void BuildLetter(VisualElement content)
        {
            var letter = nav.Letter;
            content.Add(Text(letter.author, "detail-author"));
            content.Add(Text($"{stage.day}일 차 · {letter.time} · 멘션", "meta"));
            content.Add(art.Picture("Words/" + letter.words, "words"));
            content.Add(Photo(letter.media));
            AddQuote(content, letter.link, "관련 게시물");

            var (face, grade) = run.Result(letter.id);
            if (grade == Judgment.None)
            {
                content.Add(picker.Build(stage, false, nav.ReplyTo(letter), () => Reply(letter),
                    stage.IsPilot ? null : SkipLetter));
                return;
            }
            if (grade == Judgment.Skipped)
            {
                content.Add(Text("이 편지를 건너뛰었어요.", "verdict", "reply-verdict"));
                return;
            }

            var reply = Box("feedback reply-result");
            reply.Add(Text("내 답장", "meta"));
            reply.Add(art.Picture("Words/" + face.words, "words"));
            var (label, reaction, style) = grade switch
            {
                Judgment.Super => ("슈퍼 정답", letter.superReaction, "good"),
                Judgment.Good => (stage.IsPilot ? "정답" : "중간 정답", letter.goodReaction, "partial"),
                _ => ("오답", letter.wrongReaction, "wrong")
            };
            var response = Box("reaction");
            if (stage.IsPilot)
                response.Add(Text(letter.author + "  " + reaction.text, "description fan-response"));
            response.Add(Text(stage.IsPilot ? label : label + "  " + reaction.text,
                "verdict " + style + (stage.IsPilot ? " stamp" : ""), "reply-verdict"));
            reply.Add(response);
            if (!string.IsNullOrEmpty(reaction.media))
                reply.Add(Photo(reaction.media));
            content.Add(reply);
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

        private void Publish()
        {
            if (run.PublishSymbols(nav.Draft) == Judgment.None) return;
            nav.Draft.Clear();
            Navigate(Page.Published);
        }

        private void Reply(Letter letter)
        {
            var choice = nav.ReplyTo(letter);
            if (choice.Count == 1 && run.Reply(letter.id, choice[0]) != Judgment.None)
                ShowReplyResult();
        }

        private void SkipLetter()
        {
            if (run.SkipLetter())
                ShowReplyResult();
        }

        private void ShowReplyResult()
        {
            nav.ClearReply(nav.Letter);
            Navigate(Page.Letter);
            var reader = root.Q<ScrollView>("reader");
            reader.schedule.Execute(() => reader.verticalScroller.value = reader.verticalScroller.highValue).ExecuteLater(1);
        }

        private void RequestEvening()
        {
            if (run.Publication != Judgment.None)
            {
                EnterEvening(false);
                return;
            }

            var dialog = Box("dialog");
            dialog.Add(Text("저녁으로 넘어갈까요?", "section-title"));
            dialog.Add(Text("오늘 업로드를 건너뛰고 팬 편지를 열어요.", "description"));
            var actions = Box("compose-actions");
            var cancel = Control("취소", overlay.Close, "quiet", "cancel-evening");
            actions.Add(cancel);
            actions.Add(Control("저녁으로", () => EnterEvening(true), "primary", "confirm-evening"));
            dialog.Add(actions);
            overlay.Show(dialog, cancel);
        }

        private void EnterEvening(bool confirmed)
        {
            if (!run.OpenEvening(confirmed))
                return;

            anchor = null;
            nav.Draft.Clear();
            SwitchTimeline(false);
        }

        private void SwitchTimeline(bool feed)
        {
            bool changed = showingFeed != feed;
            showingFeed = feed;
            nav.Navigate(feed ? Page.Feed : Page.Letter);
            Render(changed);
        }

        private void Navigate(Page next, Post item = null, Letter letter = null)
        {
            nav.Navigate(next, item, letter);
            Render();
        }

        private void OpenQuote(Post item, Button link)
        {
            nav.OpenQuote(item, reader, link);
            reader.RemoveFromHierarchy();
            reader = BuildReader();
            workspace.Add(reader);
            reader.Q<Button>("back-to-quote").Focus();
        }

        private void ReturnFromQuote()
        {
            reader.RemoveFromHierarchy();
            reader = nav.Return();
            workspace.Add(reader);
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
