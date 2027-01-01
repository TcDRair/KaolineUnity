using static Kaoline.StatusView;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal sealed class PostView
    {
        private readonly StageRun run;
        private readonly StageArt art;
        private readonly bool desktop;
        private readonly Overlay overlay;
        private StageDefinition stage => run.Stage;

        public PostView(StageRun run, StageArt art, bool desktop, Overlay overlay)
        {
            this.run = run;
            this.art = art;
            this.desktop = desktop;
            this.overlay = overlay;
        }

        public void AddPost(VisualElement content, Post item)
        {
            content.Add(Text(item.author, "detail-author"));
            content.Add(Text($"{item.time} · 좋아요 {item.likes}", "meta"));
            content.Add(art.Picture("Words/" + item.words, "words"));
            if (!string.IsNullOrEmpty(item.media)) content.Add(Photo(item.media));
        }

        public void AddPublishedPreview(VisualElement content)
        {
            var post = run.Upload;
            content.Add(Text(post.Author + " · " + post.Time, "meta"));
            var preview = Box("publication-preview");
            AddPublication(preview);
            content.Add(preview);
            content.Add(ChangeLine(run.UploadChange, "업로드"));
        }

        public void AddPublication(VisualElement content)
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

        public VisualElement ThreadReaction(Letter letter)
        {
            var (face, grade) = run.Result(letter.id);
            var response = grade == Judgment.Super ? letter.superReaction :
                grade == Judgment.Good ? letter.goodReaction : letter.wrongReaction;
            var exchange = Box("thread-exchange");
            var mine = Box("thread-line");
            mine.Add(art.Picture("Media/" + stage.avatar, "thread-avatar"));
            mine.Add(art.Picture("Words/" + face.words, "sent-face"));
            exchange.Add(mine);
            var fan = Box("thread-line");
            fan.Add(art.Picture("Media/" + letter.avatar, "thread-avatar"));
            fan.Add(Text(response.desktopText, "fan-response"));
            fan.Add(Box("spacer"));
            fan.Add(Box("thread-stamp " + (grade == Judgment.Super ? "art-Double" :
                grade == Judgment.Good ? "art-Heart" : "art-Broken")));
            exchange.Add(fan);
            return exchange;
        }

        public VisualElement ReactionView(Letter letter)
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
                var heart = grade == Judgment.Super ? "Super" : grade == Judgment.Good ? "Heart" : "Broken";
                fan.Add(art.Picture("Art/Mockup/" + heart, "tiny-icon"));
                reply.Add(fan);
                reply.Add(Text(reaction.desktopText, "fan-response"));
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

        public VisualElement Byline(string avatar, string author)
        {
            var line = Box("byline");
            line.Add(art.Picture("Media/" + avatar, "avatar"));
            line.Add(Text(author, "author"));
            return line;
        }

        public Button Photo(string key)
        {
            var button = Control(string.Empty, () => ShowPhoto(key), "photo", "photo-" + key);
            button.Add(art.Picture("Media/" + key, "photo-image"));
            return button;
        }

        internal void ShowPhoto(string key)
        {
            var dialog = desktop ? art.Panels.Content("PhotoScreen") : Box("photo-dialog");
            var close = desktop
                ? Control("", overlay.Close, "close-photo art-Close", "close-photo")
                : Control("×", overlay.Close, "close-photo", "close-photo");
            close.tooltip = "닫기";
            var post = System.Array.Find(stage.posts, p => p.media == key ||
                (p.clues != null && System.Array.Exists(p.clues, clue => clue.media == key)) ||
                (p.comments != null && System.Array.Exists(p.comments, c => c.media == key)));
            var letter = post != null ? null : System.Array.Find(stage.letters, l => l.media == key);
            var byline = desktop ? dialog.Q(className: "zoom-author") : Box("zoom-author");
            byline.Add(art.Picture("Media/" + (post?.avatar ?? letter?.avatar ?? stage.avatar), "zoom-avatar"));
            byline.Add(Text(post?.author ?? letter?.author ?? run.PlayerAccount, "zoom-name"));
            dialog.Add(byline);
            dialog.Add(art.Picture("Media/" + key, "zoom-image"));
            var reactions = desktop ? dialog.Q(className: "zoom-reactions") : Box("zoom-reactions");
            TimelineView.AddReactions(reactions, post?.likes ?? 0, post == null ? 0 : TimelineView.CommentCount(stage, post));
            dialog.Add(reactions);
            dialog.Add(close);
            overlay.Show(dialog, close);
        }
    }
}
