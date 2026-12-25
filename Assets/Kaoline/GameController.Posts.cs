using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    public sealed partial class GameController
    {
        private void RefreshPuzzle()
        {
            if (!run.CanConnect) return;
            var puzzle = root.Q("puzzle");
            puzzle.Clear();
            var bar = Box("window-bar");
            bar.Add(Text("트렌드 파악", "bar-title"));
            var tools = Box("window-tools");
            void Hide() { puzzleHidden = true; RefreshCaption(); }
            void Tool(string glyph, string label, System.Action action, string name)
            {
                var button = Control(glyph, action, "window-tool", name);
                button.tooltip = label;
                tools.Add(button);
            }
            Tool("─", "최소화", Hide, "puzzle-minimize");
            Tool("□", "확대 / 복원", windows.TogglePuzzle, "puzzle-maximize");
            Tool("×", "창 닫기", Hide, "puzzle-close");
            bar.Add(tools);
            puzzle.Add(bar);
            puzzle.Add(Text("트렌드 캐치 · 두 글을 스크랩하세요", "puzzle-guide"));
            Slot(1, run.DraftFirst ?? anchor);
            Slot(2, run.DraftSecond ?? attached);
            Slot(3, null);
            puzzle.Add(Text(run.HasDraft ? "트렌드 발견!" : attached != null ? "2 / 2 · 스크랩 취소 후 재선택" :
                anchor == null ? "0 / 2" : "1 / 2", "puzzle-result", "puzzle-result"));

            void Slot(int number, Post post)
            {
                var slot = Box("scrap-slot");
                slot.name = "scrap-" + number;
                slot.Add(Text("스크랩 " + number, "meta"));
                if (post == null)
                    slot.Add(Text(number == 3 ? "잠김" : "＋", "slot-empty"));
                else
                {
                    slot.Add(Text(post.author + "  ·  " + post.time, "author"));
                    slot.Add(art.Picture("Words/" + post.words, "slot-words"));
                    slot.Add(Control("스크랩 취소", () =>
                    {
                        var keep = number == 1 ? run.DraftSecond ?? attached : run.DraftFirst ?? anchor;
                        run.ClearDraft();
                        nav.Draft.Clear();
                        anchor = keep;
                        attached = null;
                        misses.Clear();
                        if (nav.Page == Page.Draft) BackToFeed();
                        else RenderPage();
                    }, "quiet", "remove-scrap-" + number));
                }
                slot.SetEnabled(number != 3);
                puzzle.Add(slot);
            }
        }

        private void ShowConnection(Connection result, Post item)
        {
            if (result == Connection.Miss)
            {
                attached = item;
                misses.Add(item);
                if (nav.Page != Page.Feed) BackToFeed();
                RefreshFeed(null);
                puzzleHidden = false;
                RefreshCaption();
                root.Q("puzzle").BringToFront();
                bool Matches(Post post) => post.id == stage.trend.basePost || post.id == stage.trend.attachedPost;
                Notice("연결 실패", Matches(anchor) || Matches(item)
                    ? "두 글 중 하나만 트렌드와 관련 있어요. 트렌드 파악 창에서 한 글을 취소하고 다른 글을 스크랩하세요."
                    : "두 글 모두 트렌드와 관련이 없어요. 트렌드 파악 창에서 두 글을 모두 취소하고 다시 스크랩하세요.", "확인");
                return;
            }
            anchor = attached = null;
            misses.Clear();
            if (nav.Page != Page.Feed) BackToFeed();
            RefreshFeed(null);
            timeline.Panel.Q<Button>("open-draft").Focus();
            Notice("트렌드 발견!", stage.trend.title, "작성하기", () =>
            {
                Navigate(Page.Draft);
                reader.Q<Button>("submit-face").Focus();
            });
        }

        private VisualElement SplitWindow(out VisualElement columns)
        {
            var panel = Box("panel reader split-window");
            var heading = Box("reader-heading");
            if (nav.Page == Page.Letter) heading.Add(Text(ProgressText(), "author", "thread-heading"));
            heading.Add(Control("홈 피드", BackToFeed, "quiet", "back-to-feed"));
            panel.Add(heading);
            columns = Box("desk-columns");
            panel.Add(columns);
            return panel;
        }

        private static ScrollView ReaderScroll()
        {
            var scroll = new ScrollView { name = "reader", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("reader-scroll");
            return scroll;
        }

        private VisualElement DesktopDraft()
        {
            var panel = SplitWindow(out var columns);
            var left = Box("writing");
            var article = ReaderScroll();
            var inputs = picker.Build(stage, true, nav.Draft, Publish, id => record.Add("symbol", id), true);
            article.Add(inputs.Q("symbols"));
            article.Add(Photo(stage.FindPost(stage.trend.basePost).media));
            inputs.Q("meaning").style.display = DisplayStyle.None;
            left.Add(article);
            left.Add(inputs.Q("submit-face"));
            inputs.Q<Button>("undo-symbol").text = "끝 기호 지우기";
            columns.Add(left);
            columns.Add(inputs);
            return panel;
        }

        private VisualElement DesktopNight()
        {
            var panel = SplitWindow(out var columns);
            var list = ReaderScroll();
            columns.Add(list);
            columns.AddToClassList("night-thread");
            var post = Box("my-night-post");
            post.Add(Text("내 게시물  ·  " + run.Upload.Time, "author"));
            AddPublication(post);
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
                var heading = Byline(letter.avatar, letter.author);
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
                row.Add(Photo(letter.media));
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
                    if (current && answered) detail.Add(ReactionView(letter));
                }
                side.Clear();
                var choices = ReplyPicker(target);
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
                        footer.Add(Control("오늘의 기록", () => Calendar(true), "primary", "today"));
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
                    Reveal(conversation);
            }
        }

        private void DisplayAnswer()
        {
            SetReader(DesktopNight());
            (reader.Q<Button>("next-comment") ?? reader.Q<Button>("today")).Focus();
        }
    }
}
