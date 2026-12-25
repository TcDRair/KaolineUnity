using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal sealed class TimelineView
    {
        private readonly VisualTreeAsset template = Resources.Load<VisualTreeAsset>("Kaoline/PostCard");
        private readonly VisualTreeAsset postTemplate = Resources.Load<VisualTreeAsset>("Kaoline/SocialPost");
        private readonly StageArt art;
        private readonly PuddingRun run;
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

        public TimelineView(StageArt art, PuddingRun run, bool social, bool dense, bool desktop = false)
        {
            this.art = art;
            this.run = run;
            this.social = social;
            this.dense = dense;
            this.desktop = desktop;
        }

        public void Build(bool showFeed, Action<bool> switchTab, Action cancelConnection, Action openDraft,
            Action<Post> openPost, Action<Post> connect, Action<Letter> openLetter, Action openPublished,
            Func<string, Button> photo)
        {
            Panel = Box("panel timeline");
            var tabs = Box("tabs");
            feed = Control(social ? "홈 피드" : "피드", () => switchTab(true), showFeed ? "tab active" : "tab", "feed-tab");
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

            if (run.Upload != null)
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
                        var text = Control("", () => openPost(item), "read-body", "body-" + item.id);
                        text.Add(words);
                        body.Add(text);
                        if (!string.IsNullOrEmpty(item.media)) (desktop ? body : row).Add(photo(item.media));
                    }
                    else
                    {
                        body.Add(words);
                        body.Add(photo(item.media));
                    }
                    if (!string.IsNullOrEmpty(item.link))
                    {
                        var source = run.Stage.FindPost(item.link);
                        body.Add(Control((item.reply ? "답글 · " : "인용 · ") + source.author + "  " + source.time + "  원문 보기",
                            () => openPost(source), "quote", "source-" + item.id));
                    }
                    var links = row.Q("links");
                    links.Add(Text("좋아요 " + item.likes, "meta"));
                    links.Add(Control("상세 보기", () => openPost(item), "post-link", "detail-" + item.id));
                    if (run.CanConnect && !(desktop && run.HasDraft))
                        links.Add(Control("", () => connect(item), "post-link", "connect-" + item.id));
                    Scroll.Add(row);
                }
            }
            else
            {
                foreach (var letter in run.Upload.Comments)
                    Scroll.Add(Card(letter, letter.time, () => openLetter(letter), "letter-" + letter.id));
            }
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
            draft.style.display = run.HasDraft && !picking ? DisplayStyle.Flex : DisplayStyle.None;
            feed.style.display = picking && !social ? DisplayStyle.None : DisplayStyle.Flex;
            foreach (var post in run.Stage.posts)
            {
                var row = Scroll.Q("post-" + post.id);
                if (row == null) continue;
                row.EnableInClassList("current", current == post);
                row.EnableInClassList("post-selected", anchor == post);
                var button = row.Q<Button>("connect-" + post.id);
                if (button == null) continue;
                if (desktop && run.HasDraft) button.style.display = DisplayStyle.None;
                bool missed = picking && misses.Contains(post);
                button.text = !picking ? "첫 글 선택" : anchor == post ? "선택 취소" : missed ? "연결 안 됨" : "이 글 연결";
                if (desktop && !missed) button.text = anchor == post ? "스크랩 취소" : "스크랩";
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
            var row = postTemplate.Instantiate().Q("post");
            row.name = name;
            row.Q<Image>("avatar").image = art.Load("Media/" + avatar);
            row.Q<Label>("author").text = author;
            row.Q<Label>("time").text = time;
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
            var card = template.Instantiate().Q<Button>("post-card");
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
