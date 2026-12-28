using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal sealed class TimelineView
    {
        private readonly SnsLayout layout;
        private readonly StageArt art;
        private readonly StageRun run;
        private readonly bool social;
        private readonly bool dense;
        private Button preview;
        private Post pinned;
        private Label selection;
        private readonly bool desktop;
        private Button cancel;
        private Button draft;
        private Button inbox;
        private Button feed;
        public VisualElement Panel { get; private set; }
        public ScrollView Scroll { get; private set; }

        public TimelineView(StageArt art, StageRun run, bool social, bool dense, bool desktop = false, SnsLayout layout = null)
        {
            this.layout = layout ?? SnsLayout.Find(run.Stage.theme);
            this.art = art;
            this.run = run;
            this.social = social;
            this.dense = dense;
            this.desktop = desktop;
        }

        public void Build(bool showFeed, Action<bool> switchTab, Action cancelConnection, Action openDraft,
            Action<Post> openPost, Action<Post> connect, Action<Letter> openLetter, Action openPublished,
            Func<string, Button> photo, Action<ScrapPiece> pick = null)
        {
            Panel = Box("panel timeline");
            var tabs = Box("tabs");
            feed = Control(social ? "홈 피드" : "피드", () => { if (desktop) Scroll.scrollOffset = Vector2.zero; else switchTab(true); }, showFeed ? "tab active" : "tab", "feed-tab");
            inbox = Control("", () => switchTab(false), showFeed ? "tab" : "tab active", "inbox-tab");
            selection = Text("", "selection-label", "anchor-label");
            cancel = Control("취소", cancelConnection, "quiet compact", "cancel-connection");
            draft = Control("초안 보기", openDraft, "quiet compact", "open-draft");
            tabs.Add(feed);
            tabs.Add(inbox);
            if (dense)
            {
                preview = Control("", () => openPost(pinned), "anchor-preview", "anchor-preview");
                tabs.Add(preview);
            }
            tabs.Add(selection);
            tabs.Add(cancel);
            tabs.Add(draft);
            Panel.Add(tabs);
            Scroll = new ScrollView { name = "timeline", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            Scroll.AddToClassList("feed-scroll");
            Panel.Add(Scroll);
            if (desktop)
            {
                tabs.AddToClassList("floating-actions");
                if (run.Upload != null) tabs.AddToClassList("after-upload");
                tabs.pickingMode = PickingMode.Ignore;
                tabs.BringToFront();
                feed.RemoveFromHierarchy();
                Scroll.verticalScroller.lowButton.style.display = DisplayStyle.None;
                Scroll.verticalScroller.highButton.style.display = DisplayStyle.None;
                Scroll.verticalScroller.slider.Q("unity-dragger").AddToClassList("art-ScrollThumb");
            }

            if (!desktop && run.Upload != null)
                Scroll.Add(PublishedCard(openPublished));
            if (showFeed)
            {
                foreach (var item in run.Stage.posts.OrderByDescending(item => item.time, StringComparer.Ordinal))
                {
                    if (!social)
                    {
                        Scroll.Add(Card(item, $"{item.time} · 좋아요 {item.likes}", () => openPost(item), "post-" + item.id));
                        continue;
                    }
                    var row = SocialRow(item.avatar, item.author, item.time, "post-" + item.id);
                    var body = row.Q("body");
                    var words = art.Picture("Words/" + item.words, "words");
                    words.style.width = (desktop ? 40f : 33f) * words.image.width / words.image.height;
                    if (dense)
                    {
                        row.AddToClassList("dense-row");
                        VisualElement text = desktop ? Box("read-body") : Control("", () => openPost(item), "read-body");
                        text.name = "body-" + item.id;
                        text.Add(words);
                        (body.Q("copy") ?? body).Add(text);
                        if (!string.IsNullOrEmpty(item.media)) (desktop ? body.Q("photos") ?? body : row).Add(photo(item.media));
                    }
                    else
                    {
                        body.Add(words);
                        body.Add(photo(item.media));
                    }
                    if (!desktop && !string.IsNullOrEmpty(item.link))
                    {
                        var source = run.Stage.FindPost(item.link);
                        body.Add(Control((item.reply ? "답글 · " : "인용 · ") + source.author + "  " + source.time + "  원문 보기",
                            () => openPost(source), "quote", "source-" + item.id));
                    }
                    var links = row.Q("links");
                    if (desktop) AddReactions(links, item.likes, CommentCount(run.Stage, item));
                    else links.Add(Text("좋아요 " + item.likes, "meta"));
                    if (!desktop) links.Add(Control("상세 보기", () => openPost(item), "post-link", "detail-" + item.id));
                    if (desktop && (item.clues?.Length > 0 || run.CanConnect))
                    {
                        var content = row;
                        row = Box("scrap-post");
                        row.name = content.name;
                        content.name = null;
                        row.Add(content);
                        if (item.clues?.Length > 0)
                            AddPieces(row, body.Q("photos") ?? body, item, art, run, pick, photo);
                        else
                            AddCut(row, row, item, art, () => connect(item));
                    }
                    else if (run.CanConnect)
                    {
                        var cut = Control("", () => connect(item), "post-link", "connect-" + item.id);
                        links.Add(cut);
                    }
                    if (desktop && item.reply) row.AddToClassList("thread-reply");
                    Scroll.Add(row);
                    if (desktop && run.CanConnect)
                    {
                        for (int i = 0; i < item.PieceCount; i++)
                        {
                            var piece = item.Piece(i);
                            var button = row.Q<Button>("connect-" + piece.id);
                            if (button == null) continue;
                            var source = ScrapCut.Source(row, piece);
                            var viewport = Scroll;
                            void UpdateCut()
                            {
                                if (source.panel == null) return;
                                bool enabled = run.Scraps.CanAdd(piece) && ScrapCut.InView(viewport, source);
                                button.SetEnabled(enabled);
                                if (!enabled) source.Q("cut-preview").style.display = DisplayStyle.None;
                            }
                            viewport.verticalScroller.valueChanged += _ => UpdateCut();
                            viewport.contentViewport.RegisterCallback<GeometryChangedEvent>(_ => UpdateCut());
                            source.RegisterCallback<GeometryChangedEvent>(_ => UpdateCut());
                        }
                    }
                    if (desktop && item.reveals?.Length > 0)
                    {
                        var viewport = Scroll;
                        void Observe()
                        {
                            if (row.panel != null && row.layout.height > 0 &&
                                textBounds().Overlaps(viewport.contentViewport.worldBound)) run.Witness(item);
                        }
                        Rect textBounds() => row.Q("body-" + item.id).worldBound;
                        row.RegisterCallback<GeometryChangedEvent>(_ => Observe());
                        viewport.verticalScroller.valueChanged += _ => Observe();
                    }
                }
                if (desktop && run.Upload != null)
                {
                    var row = SocialRow(run.Stage.avatar, "내 게시물", run.Upload.Time, "published-post");
                    row.AddToClassList("dense-row");
                    var body = row.Q("body");
                    var symbols = Control("", openPublished, "read-body symbol-row", "published-detail");
                    foreach (var symbol in run.Upload.Symbols)
                        symbols.Add(art.Picture("Words/" + symbol.words, "symbol"));
                    body.Add(symbols);
                    body.Add(photo(run.Upload.Media));
                    OpenOnRowClick(row, openPublished);
                    AddReactions(row.Q("links"), 24);
                    Scroll.Add(row);
                }
            }
            else
            {
                foreach (var letter in run.Upload.Comments)
                    Scroll.Add(Card(letter, letter.time, () => openLetter(letter), "letter-" + letter.id));
            }
        }

        private static void AddCut(VisualElement parent, VisualElement source, ScrapPiece piece, StageArt art, Action pick)
        {
            var cut = Control("", pick, "piece-cut", "connect-" + piece.id);
            cut.Add(Box("scissors"));
            cut.Add(Box("art-CutLine"));
            parent.Insert(0, cut);
            ScrapCut.Bind(source, cut, piece, art);
        }

        private static void AddPieces(VisualElement row, VisualElement parent, Post post, StageArt art, StageRun run,
            Action<ScrapPiece> pick, Func<string, Button> photo)
        {
            var replies = Box("feed-replies");
            void Comments()
            {
                if (post.comments == null) return;
                foreach (var comment in post.comments)
                {
                    var reply = art.Picture("Words/" + comment.words, "feed-comment");
                    reply.style.width = 32f * reply.image.width / reply.image.height;
                    replies.Add(reply);
                }
            }
            bool shown = false;
            for (int i = 0; i < post.PieceCount; i++)
            {
                var piece = post.Piece(i);
                var group = Box("piece-group");
                Image image;
                if (piece.Kind == ScrapKind.Image)
                {
                    var button = photo(piece.media);
                    group.Add(button);
                    image = button.Q<Image>(className: "photo-image");
                }
                else
                {
                    if (!shown) Comments();
                    shown = true;
                    var reply = Box("text-reply");
                    reply.Add(Text("(###)", "masked-text"));
                    image = art.Picture("Words/" + piece.words, "words");
                    reply.Add(image);
                    reply.Add(Text("(###)", "masked-text"));
                    group.Add(reply);
                }
                image.name = "piece-" + piece.id;
                if (run.CanConnect) AddCut(i == 0 ? row : group, group, piece, art, () => pick(piece));
                (piece.Kind == ScrapKind.Text ? replies : parent).Add(group);
            }
            if (!shown) Comments();
            if (replies.childCount > 0)
            {
                var actions = row.Q("links");
                actions.parent.Insert(actions.parent.IndexOf(actions) + 1, replies);
            }
        }

        private static void RefreshPiece(VisualElement row, ScrapPiece piece, ScrapSelection scraps)
        {
            var cut = row.Q<Button>("connect-" + piece.id);
            if (cut == null) return;
            bool selected = scraps.Contains(piece);
            ScrapCut.ShowHole(row, piece, selected);
            cut.Q(className: "scissors").style.visibility = selected ? Visibility.Hidden : Visibility.Visible;
            cut.EnableInClassList("scrapped", selected);
            var viewport = row.GetFirstAncestorOfType<ScrollView>();
            cut.SetEnabled(scraps.CanAdd(piece) && ScrapCut.InView(viewport, ScrapCut.Source(row, piece)));
        }

        internal static int CommentCount(StageDefinition stage, Post post) => (post.comments?.Length ?? 0) +
            System.Array.FindAll(stage.posts, child => child.reply && child.link == post.id).Length;

        internal static void AddReactions(VisualElement row, int likes, int comments = 0)
        {
            row.Add(Box("reaction-icon art-PostHeart"));
            row.Add(Text(likes.ToString(), "reaction-count"));
            row.Add(Box("reaction-icon art-PostComment"));
            row.Add(Text(comments.ToString(), "reaction-count"));
            row.Add(Box("reaction-icon art-PostShare"));
        }

        private static void OpenOnRowClick(VisualElement row, Action open)
        {
            row.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.button > 0) return;
                for (var element = evt.target as VisualElement; element != null && element != row; element = element.parent)
                    if (element is Button) return;
                open();
            });
        }

        public string FirstVisible()
        {
            if (Scroll == null || Scroll.contentViewport.worldBound.height <= 0) return null;
            foreach (var row in Scroll.contentContainer.Children())
                if (row.worldBound.yMax > Scroll.contentViewport.worldBound.yMin)
                    return row.name;
            return null;
        }

        public void RestoreFirst(string name)
        {
            if (name == null || Scroll == null) return;
            var scroll = Scroll;
            var row = scroll.Q(name);
            if (row == null) return;
            void Restore(GeometryChangedEvent evt)
            {
                if (row.layout.height <= 0) return;
                row.UnregisterCallback<GeometryChangedEvent>(Restore);
                scroll.schedule.Execute(() => scroll.scrollOffset = new Vector2(0, row.layout.y));
            }
            row.RegisterCallback<GeometryChangedEvent>(Restore);
        }

        // Selection changes never replace the scroll view or insert content above it.
        public void Refresh(Post anchor, Message current, System.Collections.Generic.ISet<Post> misses, bool miss)
        {
            bool picking = anchor != null;
            if (dense)
            {
                pinned = anchor;
                preview.Clear();
                preview.style.display = picking ? DisplayStyle.Flex : DisplayStyle.None;
                if (picking) preview.Add(art.Picture("Media/" + anchor.media, "anchor-image"));
            }
            selection.style.display = cancel.style.display = picking ? DisplayStyle.Flex : DisplayStyle.None;
            selection.text = picking ? "근거 1/2 · " + anchor.author : "";
            if (picking && social) selection.text += "  " + anchor.time;
            if (miss) selection.text += "   ·   이어지지 않아요. 다른 글을 골라보세요.";
            inbox.style.display = picking || !run.IsEvening ? DisplayStyle.None : DisplayStyle.Flex;
            inbox.text = $"댓글 {run.Answered}/{run.Stage.letters.Length}";
            draft.style.display = !desktop && run.HasDraft && !picking ? DisplayStyle.Flex : DisplayStyle.None;
            if (desktop)
            {
                preview.style.display = selection.style.display = cancel.style.display = DisplayStyle.None;
            }
            else feed.style.display = picking && !social ? DisplayStyle.None : DisplayStyle.Flex;
            foreach (var post in run.Stage.posts)
            {
                var row = Scroll.Q("post-" + post.id);
                if (row == null) continue;
                row.EnableInClassList("current", current == post);
                row.EnableInClassList("post-selected", anchor == post);
                if (desktop)
                {
                    for (int i = 0; i < post.PieceCount; i++) RefreshPiece(row, post.Piece(i), run.Scraps);
                    continue;
                }
                var button = row.Q<Button>("connect-" + post.id);
                if (button == null) continue;
                bool missed = picking && misses.Contains(post);
                button.text = !picking ? "첫 글 선택" : anchor == post ? "선택 취소" : missed ? "연결 안 됨" : "이 글 연결";
                button.EnableInClassList("missed", missed);
                button.SetEnabled(!missed);
                button.EnableInClassList("selected", anchor == post);
            }
            if (!run.IsEvening) return;
            foreach (var letter in run.Upload.Comments)
            {
                var row = Scroll.Q("letter-" + letter.id);
                if (row == null) continue;
                row.EnableInClassList("current", current == letter);
                row.Q<Label>("meta").text = letter.time + (run.Result(letter.id).grade == Judgment.None ? " · 미답장" : " · 완료");
            }
        }

        public VisualElement SocialRow(string avatar, string author, string time, string name)
        {
            var row = layout.Create(layout.post, "post");
            row.name = name;
            row.Q<Image>("avatar").image = art.Load("Media/" + avatar);
            row.Q<Label>("author").text = author;
            if (desktop) row.Q("time").style.display = DisplayStyle.None;
            else row.Q<Label>("time").text = time;
            return row;
        }

        private Button PublishedCard(Action open)
        {
            var post = run.Upload;
            var card = Control("", open, "feed-card published-card", "published-post");
            card.Add(art.Picture("Media/" + post.Media, "thumbnail"));
            var copy = Box("card-copy");
            copy.Add(Text("내 게시물 · " + post.Time, "author"));
            copy.Add(Text(post.Body, "description"));
            var symbols = Box("symbol-row");
            foreach (var symbol in post.Symbols.Take(3))
                symbols.Add(art.Picture("Words/" + symbol.words, "mini-symbol"));
            if (post.Symbols.Count > 3) symbols.Add(Text("+" + (post.Symbols.Count - 3), "meta"));
            copy.Add(symbols);
            card.Add(copy);
            return card;
        }

        private Button Card(Message message, string meta, Action open, string name)
        {
            var card = (Button)layout.Create(layout.card, "post-card");
            card.name = name;
            card.clicked += open;
            card.Q<Label>("author").text = message.author;
            card.Q<Label>("meta").text = meta;
            card.Q<Image>("photo").image = art.Load("Media/" + message.media);
            card.Q<Image>("words").image = art.Load("Words/" + message.words);
            return card;
        }
    }
}
