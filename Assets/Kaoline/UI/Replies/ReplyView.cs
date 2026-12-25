using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class ReplyView
    {
        public static VisualElement Build(GameSession session, StageArt art, PostView posts,
            System.Func<Letter, VisualElement> picker, string progress, System.Action back, System.Action today)
        {
            var run = session.Run;
            var stage = run.Stage;
            var nav = session.Reader;
            var panel = ReaderView.SplitWindow(out var columns, back, progress);
            var list = ReaderView.ReaderScroll();
            columns.Add(list);
            columns.AddToClassList("night-thread");
            var post = Box("my-night-post");
            post.Add(Text("내 게시물  ·  " + run.Upload.Time, "author"));
            posts.AddPublication(post);
            var reactions = Box("post-actions");
            TimelineView.AddReactions(reactions, 24);
            post.Add(reactions);
            list.Add(post);
            var side = Box("answer-tools");
            columns.Add(side);
            foreach (var letter in run.Upload.Comments)
            {
                var card = Box("comment-item");
                card.name = "comment-" + letter.id;
                var heading = posts.Byline(letter.avatar, letter.author);
                heading.Add(Text(letter.time, "meta"));
                card.Add(heading);
                var row = Box("message-row");
                var words = art.Picture("Words/" + letter.words, "comment-words");
                // The pilot's five rasterized comments share a 226px mention prefix.
                if (stage.id == "pudding-pilot" && letter.body.StartsWith("@kao_kao "))
                {
                    var texture = words.image;
                    words.sourceRect = new UnityEngine.Rect(226, 0, texture.width - 226, texture.height);
                    words.style.width = 42f * (texture.width - 226) / texture.height;
                    words.style.height = 42;
                }
                row.Add(words);
                row.Add(posts.Photo(letter.media));
                card.Add(row);
                var actions = Box("post-actions");
                TimelineView.AddReactions(actions, 12 + list.childCount * 7);
                card.Add(actions);
                var select = Control("", () => SelectComment(letter, true), "reply-target", "letter-" + letter.id);
                actions.Add(select);
                var detail = Box("conversation");
                detail.name = "conversation-" + letter.id;
                card.Add(detail);
                list.Add(card);
            }
            SelectComment(nav.Letter, false);
            return panel;

            void SelectComment(Letter target, bool scroll)
            {
                nav.SelectLetter(target);
                foreach (var letter in run.Upload.Comments)
                {
                    bool current = letter == target;
                    bool answered = run.Result(letter.id).grade != Judgment.None;
                    var card = list.Q("comment-" + letter.id);
                    card.EnableInClassList("current-comment", current);
                    card.Q<Button>("letter-" + letter.id).text = answered ?
                        (current ? "답장 완료" : "대화 보기") : current ? "답장 작성 중" : "답장하기";
                    var detail = card.Q("conversation-" + letter.id);
                    detail.Clear();
                    if (current && answered) detail.Add(posts.ReactionView(letter));
                }
                side.Clear();
                var choices = picker(target);
                side.Add(choices);
                var conversation = list.Q("conversation-" + target.id);
                var actions = choices.Q("actions");
                actions.RemoveFromHierarchy();
                if (run.Result(target.id).grade == Judgment.None)
                {
                    var editor = Box("inline-answer");
                    editor.Add(Text(target.author + " 님에게 보내는 답글", "meta", "recipient"));
                    var input = Box("reply-input");
                    input.Add(art.Picture("Media/" + stage.avatar, "avatar"));
                    input.Add(choices.Q("symbols"));
                    input.Add(actions.Q("meaning"));
                    var send = actions.Q<Button>("submit-face");
                    send.text = "답글";
                    input.Add(send);
                    editor.Add(input);
                    conversation.Add(editor);
                }
                else
                {
                    choices.SetEnabled(false);
                    var footer = Box("answer-footer");
                    conversation.Add(footer);
                    if (run.Complete)
                    {
                        footer.Add(Text($"팔로워 {run.Followers}   ·   의심도 {run.Suspicion}", "day-title", "day-summary"));
                        footer.Add(Control("오늘의 기록", today, "primary", "today"));
                    }
                    else
                        footer.Add(Control("다음 댓글", () =>
                        {
                            foreach (var next in run.Upload.Comments)
                                if (run.Result(next.id).grade == Judgment.None)
                                {
                                    SelectComment(next, true);
                                    list.Q<Button>("letter-" + next.id).Focus();
                                    break;
                                }
                        }, "primary", "next-comment"));
                }
                if (run.Result(target.id).grade != Judgment.None || scroll || target != stage.letters[0])
                    ReaderView.Reveal(conversation);
            }
        }
    }
}
