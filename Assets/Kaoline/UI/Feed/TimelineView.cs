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
        private PostCutMode cuts;
        private TextTokenScanner scanner;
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
            SmoothScroll.Attach(Scroll);

            cuts = desktop && showFeed && run.CanConnect
                ? new PostCutMode(Scroll, run, art, pick ?? (piece => connect(piece.post))) : null;
            if (!desktop && run.Upload != null)
                Scroll.Add(PublishedCard(openPublished));
            if (showFeed)
            {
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
                        if (!desktop || !AddInline(text, item, -1, item.body)) text.Add(words);
                        (body.Q("copy") ?? body).Add(text);
                        if (!string.IsNullOrEmpty(item.media))
                        {
                            var button = photo(item.media);
                            if (desktop)
                            {
                                var group = Box("piece-group");
                                group.Add(button);
                                (body.Q("photos") ?? body).Add(group);
                            }
                            else row.Add(button);
                        }
                    }
                    else
                    {
                        body.Add(words);
                        body.Add(photo(item.media));
                    }
                    if (desktop && !item.reply && !string.IsNullOrEmpty(item.link))
                        (body.Q("copy") ?? body).Add(Quote(item));
                    if (!desktop && !string.IsNullOrEmpty(item.link))
                    {
                        var source = run.Stage.FindPost(item.link);
                        body.Add(Control((item.reply ? "답글 · " : "인용 · ") + source.author + "  " + source.time + "  원문 보기",
                            () => openPost(source), "quote", "source-" + item.id));
                    }
                    var links = row.Q("links");
                    if (desktop)
                    {
                        int commentCount = item.displayCommentCount > 0 ? item.displayCommentCount : CommentCount(run.Stage, item);
                        string commentLabel = item.crowdedComments && commentCount >= 999 ? "999+" : commentCount.ToString();
                        AddReactions(links, item.likes, commentLabel);
                    }
                    else links.Add(Text("좋아요 " + item.likes, "meta"));
                    if (!desktop) links.Add(Control("상세 보기", () => openPost(item), "post-link", "detail-" + item.id));
                    if (desktop && (item.clues?.Length > 0 || item.comments?.Length > 0 || item.crowdedComments || run.CanConnect))
                    {
                        var content = row;
                        row = Box("scrap-post");
                        row.name = content.name;
                        content.name = null;
                        row.Add(content);
                        if (item.clues?.Length > 0 || item.comments?.Length > 0 || item.crowdedComments)
                            AddPieces(row, body.Q("photos") ?? body, item, photo);
                        cuts?.Bind(row, item);
                    }
                    else if (run.CanConnect)
                    {
                        var cut = Control("", () => connect(item), "post-link", "connect-" + item.id);
                        links.Add(cut);
                    }
                    if (desktop && item.reply)
                    {
                        row.AddToClassList("thread-reply");
                        row.AddToClassList("art-ReplyDivider");
                    }
                    Scroll.Add(row);
                    if (desktop && item.reveals?.Length > 0 && !run.IsEvening && Application.isPlaying)
                        DiscoveryEffect.Observe(run, item, row, Scroll);
                }
            }
            else
            {
                foreach (var letter in run.Upload.Comments)
                    Scroll.Add(Card(letter, letter.time, () => openLetter(letter), "letter-" + letter.id));
            }
        }

        private VisualElement Quote(Post item)
        {
            var source = run.Stage.FindPost(item.link);
            var comment = item.quoteCommentIndex < 0 ? null : source.comments[item.quoteCommentIndex];
            bool fromPost = comment == null || comment.sameAsAuthor;
            var card = Box("feed-quote-card");
            card.name = "feed-quote-" + item.id;
            card.pickingMode = PickingMode.Ignore;
            var header = Box("thread-quote-head");
            var avatar = fromPost ? source.avatar : comment.avatar;
            if (!string.IsNullOrEmpty(avatar))
                header.Add(art.Picture("Media/" + avatar, "thread-quote-avatar"));
            header.Add(Text(fromPost ? source.author : comment.author, "thread-quote-author"));
            header.Add(Text(comment == null ? "게시물 인용" : "댓글 인용", "thread-quote-tag"));
            card.Add(header);
            card.Add(art.Picture("Words/" + (comment?.words ?? source.words), "feed-quote-words"));
            string media = comment == null ? source.media : comment.media;
            if (string.IsNullOrEmpty(media))
                media = source.clues?.FirstOrDefault(c => c.kind == ScrapKind.Image &&
                    (comment == null ? c.anchor != ClueAnchor.CommentPhoto :
                        c.anchor == ClueAnchor.CommentPhoto && c.commentIndex == item.quoteCommentIndex))?.media;
            if (!string.IsNullOrEmpty(media)) card.Add(art.Picture("Media/" + media, "feed-quote-image"));
            return card;
        }

        private VisualElement TextPiece(ScrapPiece piece, float height, bool hashtag = false)
        {
            var image = art.Picture("Words/" + piece.words, "token-art");
            image.name = "piece-" + piece.id;
            image.style.width = Mathf.Clamp(height * image.image.width / image.image.height, height, 380);
            image.style.height = height;
            if (!run.CanConnect)
            {
                if (hashtag) image.AddToClassList("hashtag-token");
                return image;
            }
            var button = Control("", null, hashtag ? "scrap-target text-scrap-target hashtag-token" : "scrap-target text-scrap-target", "connect-" + piece.id);
            button.Add(image);
            return button;
        }

        private VisualElement RevealPiece(Face face, float height)
        {
            var image = art.Picture("Words/" + face.words, "token-art reveal-token");
            image.name = "reveal-" + face.id;
            image.style.width = Mathf.Clamp(height * image.image.width / image.image.height, height, 380);
            image.style.height = height;
            return image;
        }

        private bool AddInline(VisualElement parent, Post post, int row, string body)
        {
            if (string.IsNullOrEmpty(body)) return false;
            var spans = new System.Collections.Generic.SortedDictionary<int, (int length, ScrapPiece piece, bool hashtag, Face reveal)>();
            if (post.clues != null)
            {
                for (int i = 0; i < post.clues.Length; i++)
                {
                    var clue = post.clues[i];
                    if (row < 0 ? clue.anchor != ClueAnchor.Body :
                        clue.anchor != ClueAnchor.Comment || clue.commentIndex != row) continue;
                    scanner ??= new TextTokenScanner(run.Stage.faces);
                    if (scanner.TryFind(body, clue.tokenText, clue.occurrence, out var token))
                        spans[token.Start] = (token.Length, post.Piece(i), token.Kind == TextTokenKind.Hashtag, null);
                }
            }
            if (post.reveals != null)
            {
                foreach (var faceId in post.reveals)
                {
                    var face = run.Stage.FindFace(faceId);
                    if (face == null || face.emoji) continue;
                    scanner ??= new TextTokenScanner(run.Stage.faces);
                    if (!scanner.TryFind(body, face.body, 0, out var token)) continue;
                    bool overlaps = false;
                    foreach (var existing in spans)
                        if (token.Start < existing.Key + existing.Value.length && token.Start + token.Length > existing.Key)
                        { overlaps = true; break; }
                    if (!overlaps) spans[token.Start] = (token.Length, null, false, face);
                }
            }
            if (spans.Count == 0) return false;
            var line = Box("post-rich-line");
            int cursor = 0;
            float tokenHeight = row < 0 ? 40 : 32;
            foreach (var span in spans)
            {
                if (span.Key > cursor) line.Add(Text(body.Substring(cursor, span.Key - cursor), "masked-text"));
                if (span.Value.piece != null) line.Add(TextPiece(span.Value.piece, tokenHeight, span.Value.hashtag));
                else line.Add(RevealPiece(span.Value.reveal, tokenHeight));
                cursor = span.Key + span.Value.length;
            }
            if (cursor < body.Length) line.Add(Text(body.Substring(cursor), "masked-text"));
            if (row < 0) parent.style.height = StyleKeyword.Auto;
            parent.Add(line);
            return true;
        }

        private void AddPieces(VisualElement row, VisualElement parent, Post post, Func<string, Button> photo)
        {
            var replies = Box("feed-replies art-ReplyDivider");
            for (int i = 0; i < (post.comments?.Length ?? 0); i++)
            {
                var comment = post.comments[i];
                int depth = Mathf.Clamp(comment.depth, 0, 2);
                var commentRow = Box(depth > 0 ? $"feed-comment-item comment-depth-{depth} art-ReplyDivider" : "feed-comment-item comment-depth-0");
                commentRow.name = "feed-comment-" + i;
                string writerName = comment.sameAsAuthor ? post.author : comment.author;
                string writerAvatar = comment.sameAsAuthor ? post.avatar : comment.avatar;
                if (comment.sameAsAuthor || !string.IsNullOrEmpty(writerName) || !string.IsNullOrEmpty(writerAvatar))
                {
                    var header = Box("comment-author-row");
                    if (!string.IsNullOrEmpty(writerAvatar))
                        header.Add(art.Picture("Media/" + writerAvatar, "comment-avatar"));
                    if (!string.IsNullOrEmpty(writerName))
                        header.Add(Text(writerName, "comment-author"));
                    if (comment.sameAsAuthor)
                        header.Add(Text("글쓴이", "author-badge"));
                    commentRow.Add(header);
                }
                if (!AddInline(commentRow, post, i, comment.body))
                {
                    var reply = art.Picture("Words/" + comment.words, "feed-comment");
                    reply.style.width = 32f * reply.image.width / reply.image.height;
                    commentRow.Add(reply);
                }
                if (!string.IsNullOrEmpty(comment.media))
                {
                    var photoClue = post.clues == null ? null : System.Array.Find(post.clues,
                        c => c.kind == ScrapKind.Image && c.anchor == ClueAnchor.CommentPhoto && c.commentIndex == i);
                    var group = Box("piece-group comment-photo-group");
                    var button = photo(comment.media);
                    if (photoClue != null)
                        button.Q<Image>(className: "photo-image").name = "piece-" + photoClue.id;
                    group.Add(button);
                    commentRow.Add(group);
                }
                replies.Add(commentRow);
            }
            if (post.crowdedComments)
            {
                var crowd = Box("crowded-comments");
                crowd.name = "crowded-comments-" + post.id;
                float[] widths = { 92f, 78f, 96f, 84f, 68f };
                float[] opacities = { 0.85f, 0.72f, 0.62f, 0.48f, 0.35f };
                for (int k = 0; k < widths.Length; k++)
                {
                    var bar = Box("crowded-bar");
                    bar.style.width = Length.Percent(widths[k]);
                    bar.style.opacity = opacities[k];
                    crowd.Add(bar);
                }
                int count = post.displayCommentCount > 0 ? post.displayCommentCount : 999;
                crowd.Add(Text(count >= 999 ? "댓글 999+" : $"댓글 {count}+", "crowded-badge"));
                replies.Add(crowd);
            }
            for (int i = 0; i < post.PieceCount; i++)
            {
                var piece = post.Piece(i);
                if (piece.clue == null) continue;
                if (piece.Kind == ScrapKind.Image)
                {
                    if (piece.clue.anchor == ClueAnchor.CommentPhoto) continue;
                    var group = Box("piece-group");
                    var button = photo(piece.media);
                    button.Q<Image>(className: "photo-image").name = "piece-" + piece.id;
                    group.Add(button);
                    parent.Add(group);
                }
                else if (piece.clue.anchor == ClueAnchor.Auto)
                {
                    var reply = Box("text-reply");
                    reply.Add(Text("(###)", "masked-text"));
                    reply.Add(TextPiece(piece, 48));
                    reply.Add(Text("(###)", "masked-text"));
                    replies.Add(reply);
                }
            }
            if (replies.childCount > 0)
            {
                var actions = row.Q("links");
                actions.parent.Insert(actions.parent.IndexOf(actions) + 1, replies);
            }
        }

        internal static int CommentCount(StageDefinition stage, Post post) => (post.comments?.Length ?? 0) +
            System.Array.FindAll(stage.posts, child => child.reply && child.link == post.id).Length;

        internal static void AddReactions(VisualElement row, int likes, int comments = 0) =>
            AddReactions(row, likes, comments.ToString());

        internal static void AddReactions(VisualElement row, int likes, string comments)
        {
            row.Add(Box("reaction-icon art-PostHeart"));
            row.Add(Text(likes.ToString(), "reaction-count"));
            row.Add(Box("reaction-icon art-PostComment"));
            row.Add(Text(comments, "reaction-count"));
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
            cuts?.Refresh();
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
                if (desktop) continue;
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
            var cardPhoto = card.Q<Image>("photo");
            if (!string.IsNullOrEmpty(message.media)) cardPhoto.image = art.Load("Media/" + message.media);
            else cardPhoto.style.display = DisplayStyle.None;
            card.Q<Image>("words").image = art.Load("Words/" + message.words);
            return card;
        }
    }
}
