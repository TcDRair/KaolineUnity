using System;
using System.Linq;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class ReplyView
    {
        private static VisualElement RichLine(StageRun run, StageArt art, Letter letter)
        {
            var line = Box("thread-rich-line");
            var scanner = new TextTokenScanner(run.Stage.faces);
            var index = StageCatalog.Read<WordIndex>("WordIndex").entries;
            var parts = letter.body.Split(new[] { Letter.PlayerToken }, StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++)
            {
                if (i > 0)
                {
                    var name = Text(run.PlayerNickname, "thread-player-name");
                    name.enableRichText = false;
                    line.Add(name);
                }
                foreach (var token in scanner.Scan(parts[i]))
                {
                    string value = token.Text.Trim();
                    if (value.Length == 0) continue;
                    if (token.FaceId != null)
                    {
                        var face = run.Stage.FindFace(token.FaceId);
                        var image = art.Picture("Words/" + face.words, "thread-symbol");
                        if (letter.reveals != null && Array.IndexOf(letter.reveals, face.id) >= 0)
                            image.name = "reveal-" + face.id;
                        line.Add(image);
                        continue;
                    }
                    if (token.Kind == TextTokenKind.Emoji)
                    {
                        var entry = index.FirstOrDefault(e => e.body == value || TextTokenScanner.Key(e.body) == TextTokenScanner.Key(value));
                        if (entry != null)
                        {
                            var image = art.Picture("Words/" + entry.key, "thread-emoji");
                            line.Add(image);
                            continue;
                        }
                    }
                    foreach (var word in value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var entry = index.FirstOrDefault(e => e.body == word);
                        if (entry == null) line.Add(Text(word, "thread-player-text"));
                        else
                        {
                            var image = art.Picture("Words/" + entry.key, "thread-rich-word");
                            image.style.width = 28f * image.image.width / image.image.height;
                            line.Add(image);
                        }
                    }
                }
            }
            return line;
        }

        public static VisualElement Build(GameSession session, StageArt art, PostView posts,
            Func<Letter, VisualElement, VisualElement> picker, Action today, string countdown = "")
        {
            var run = session.Run;
            var stage = run.Stage;
            var nav = session.Reader;
            var panel = art.Panels.Content("ReplyScreen");
            panel.name = "reply-panel";
            var list = new ScrollView(ScrollViewMode.Vertical) { name = "night-thread" };
            DraftView.StyleScroll(list);
            list.scrollOffset = nav.NightScrollOffset;
            list.verticalScroller.valueChanged += v => nav.NightScrollOffset = new UnityEngine.Vector2(list.scrollOffset.x, v);
            panel.Add(list);
            var post = Box("thread-post");
            post.Add(art.Picture("Media/" + stage.avatar, "thread-avatar"));
            var symbols = Box("thread-symbols");
            foreach (var face in run.Upload.Symbols)
                symbols.Add(art.Picture("Words/" + face.words, face.emoji ? "thread-emoji" : "thread-symbol"));
            post.Add(symbols);
            post.Add(posts.Photo(run.Upload.Media));
            var reactions = Box("thread-reactions");
            TimelineView.AddReactions(reactions, 24, run.Upload.Comments.Count);
            post.Add(reactions);
            list.Add(post);
            var side = panel.Q(className: "reply-side");
            panel.Add(side);
            foreach (var letter in run.Upload.Comments)
            {
                var card = Box("thread-card");
                card.name = "comment-" + letter.id;
                var select = Control("", () => Select(letter), "thread-target", "letter-" + letter.id);
                var heading = Box("thread-heading");
                heading.Add(art.Picture("Media/" + letter.avatar, "thread-avatar"));
                heading.Add(Text(letter.author, "thread-name"));
                heading.Add(Box("spacer"));
                heading.Add(Box("art-CommentHeart"));
                heading.Add(Text((12 + list.childCount * 7).ToString(), "thread-likes"));
                select.Add(heading);
                if (letter.body.Contains(Letter.PlayerToken) || letter.reveals?.Length > 0)
                {
                    select.AddToClassList("rich-target");
                    select.Add(RichLine(run, art, letter));
                }
                else
                {
                    var words = art.Picture("Words/" + letter.words, "thread-words");
                    if (letter.cropLeft > 0)
                        words.sourceRect = new UnityEngine.Rect(letter.cropLeft, 0, words.image.width - letter.cropLeft, words.image.height);
                    select.Add(words);
                }
                card.Add(select);
                if (!string.IsNullOrEmpty(letter.media))
                {
                    var mediaWrap = Box("thread-media");
                    mediaWrap.name = "letter-media-" + letter.id;
                    var photo = posts.Photo(letter.media);
                    photo.AddToClassList("thread-photo");
                    mediaWrap.Add(photo);
                    card.Add(mediaWrap);
                }
                if (letter.showQuote && !string.IsNullOrEmpty(letter.link))
                {
                    var linked = stage.FindPost(letter.link);
                    if (linked != null)
                    {
                        var quote = Box("thread-quote");
                        quote.name = "letter-quote-" + letter.id;
                        var qHead = Box("thread-quote-head");
                        qHead.Add(art.Picture("Media/" + linked.avatar, "thread-quote-avatar"));
                        qHead.Add(Text(linked.author, "thread-quote-author"));
                        qHead.Add(Text("인용", "thread-quote-tag"));
                        quote.Add(qHead);
                        string quoteMedia = !string.IsNullOrEmpty(linked.media) ? linked.media
                            : linked.clues?.FirstOrDefault(c => c.kind == ScrapKind.Image && !string.IsNullOrEmpty(c.media))?.media;
                        if (!string.IsNullOrEmpty(quoteMedia))
                        {
                            var qPhoto = posts.Photo(quoteMedia);
                            qPhoto.AddToClassList("thread-quote-photo");
                            quote.Add(qPhoto);
                        }
                        card.Add(quote);
                    }
                }
                var detail = Box("thread-detail");
                detail.name = "conversation-" + letter.id;
                if (run.Result(letter.id).grade != Judgment.None)
                {
                    select.focusable = false;
                    detail.Add(Box("connector art-ReplyCorner"));
                    detail.Add(posts.ThreadReaction(letter));
                }
                card.Add(detail);
                list.Add(card);
            }
            void RevealCard(VisualElement card)
            {
                if (card == null) return;
                void ScrollNow()
                {
                    if (list.panel == null || card.panel == null) return;
                    var viewport = list.contentViewport.worldBound;
                    var bounds = card.worldBound;
                    if (viewport.height <= 0 || bounds.height <= 0) return;
                    float currentY = list.scrollOffset.y;
                    float targetY = currentY;
                    if (bounds.yMax > viewport.yMax - 12f)
                        targetY = currentY + (bounds.yMax - viewport.yMax + 12f);
                    else if (bounds.yMin < viewport.yMin)
                        targetY = currentY - (viewport.yMin - bounds.yMin);
                    targetY = UnityEngine.Mathf.Clamp(targetY, 0f, UnityEngine.Mathf.Max(0f, list.verticalScroller.highValue));
                    if (UnityEngine.Mathf.Abs(targetY - currentY) > 0.5f)
                    {
                        SmoothScroll.ScrollToOffset(list, targetY);
                        nav.NightScrollOffset = new UnityEngine.Vector2(list.scrollOffset.x, targetY);
                    }
                }
                void OnGeometry(GeometryChangedEvent _)
                {
                    list.UnregisterCallback<GeometryChangedEvent>(OnGeometry);
                    ScrollNow();
                }
                list.RegisterCallback<GeometryChangedEvent>(OnGeometry);
                list.schedule.Execute(ScrollNow).StartingIn(16);
                list.schedule.Execute(ScrollNow).StartingIn(64);
            }

            if (run.Complete)
            {
                var score = Box("art-ScoreBox");
                score.Add(DesktopController.Hearts(run));
                side.Add(score);
                var end = Control("", today, "art-EndDay", "today");
                end.Add(Text(countdown, "end-countdown"));
                side.Add(end);
                var last = list.Q("comment-" + run.ReplyOrder.Last());
                RevealCard(last);
            }
            else
            {
                var current = nav.Letter;
                if (current == null || run.Result(current.id).grade != Judgment.None)
                    current = run.Upload.Comments.First(item => run.Result(item.id).grade == Judgment.None);
                Select(current);
            }
            return panel;

            void Select(Letter target)
            {
                if (run.Result(target.id).grade != Judgment.None) return;
                nav.SelectLetter(target);
                run.Witness(target);
                foreach (var item in run.Upload.Comments)
                    list.Q("comment-" + item.id).EnableInClassList("active-letter", item == target);
                list.Q("active-connector")?.RemoveFromHierarchy();
                list.Q("reply-input")?.RemoveFromHierarchy();
                var input = Box("art-ReplyInputBox");
                input.name = "reply-input";
                var connection = Box("connector art-ReplyCorner");
                connection.name = "active-connector";
                var detail = list.Q("conversation-" + target.id);
                detail.Add(connection);
                detail.Add(input);
                side.Clear();
                side.Add(picker(target, input));
                var card = list.Q("comment-" + target.id);
                RevealCard(card);
            }
        }
    }
}
