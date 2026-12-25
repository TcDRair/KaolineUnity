using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    public sealed partial class PuddingGame
    {
        private void RefreshPuzzle()
        {
            if (nav.Page != Page.Feed || !run.CanConnect) return;
            var puzzle = root.Q("puzzle");
            puzzle.Clear();
            var bar = Box("window-bar");
            bar.Add(Text("스크랩 퍼즐", "bar-title"));
            puzzle.Add(bar);
            puzzle.Add(Text("이어지는 두 글을 찾아보세요.", "puzzle-guide"));
            Slot(1, run.DraftFirst ?? anchor);
            Slot(2, run.DraftSecond ?? attached);
            Slot(3, null);
            puzzle.Add(Text(run.HasDraft ? "트렌드 발견!" : attached != null ? "다른 글을 골라 보세요" :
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
                    if (!run.HasDraft)
                        slot.Add(Control("빼기", () =>
                        {
                            var keep = number == 1 ? attached : anchor;
                            CancelConnection();
                            if (keep != null) StartConnection(keep);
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
                timeline.Panel.Q<Button>("cancel-connection").Focus();
                Notice("연결 실패", "두 글이 이어지지 않아요. 첫 글은 그대로 두고 다른 글을 골라 보세요.", "다시 고르기");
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
            heading.Add(Text(nav.Page == Page.Letter ? ThreadHeading() : stage.account, "author", "thread-heading"));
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
            article.Add(Text(stage.trend.title, "section-title"));
            article.Add(art.Picture("Words/" + stage.trend.responseWords, "draft-caption"));
            article.Add(Photo(stage.FindPost(stage.trend.basePost).media));
            article.Add(inputs.Q("symbols"));
            article.Add(Text("넣은 기호를 누르면 지워져요.", "meta"));
            foreach (var source in new[] { run.DraftFirst, run.DraftSecond })
                AddQuote(article.contentContainer, source.id, "근거");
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
                row.Add(art.Picture("Words/" + letter.words, "comment-words"));
                row.Add(Photo(letter.media));
                card.Add(row);
                AddQuote(card, letter.link, "관련 글");
                var select = Control("", () => SelectComment(letter, true), "reply-target", "letter-" + letter.id);
                card.Add(select);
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
                side.Add(Text(target.author + " 님에게", "author", "recipient"));
                var choices = ReplyPicker(target);
                side.Add(choices);
                if (run.Result(target.id).grade != Judgment.None)
                {
                    choices.SetEnabled(false);
                    choices.Q("actions").style.display = DisplayStyle.None;
                    side.Add(Text(run.Complete ? "모든 댓글에 답장했어요!" : "답장을 보냈어요.", "section-title"));
                    side.Add(Text(run.Complete ? "달력에서 오늘의 결과를 확인하세요." : "다른 댓글을 선택해 주세요.", "description"));
                    if (run.Complete)
                    {
                        side.Add(Text($"팔로워 {run.Followers}   ·   의심도 {run.Suspicion}", "day-title", "day-summary"));
                        side.Add(Control("오늘의 기록", () => Calendar(true), "primary", "today"));
                    }
                    else
                        side.Add(Control("다음 댓글", () =>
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
                if (run.Result(target.id).grade != Judgment.None)
                    Reveal(list.Q("conversation-" + target.id).ElementAt(0));
                else if (scroll || target != stage.letters[0])
                {
                    var card = list.Q("comment-" + target.id);
                    if (list.panel == null) Reveal(card);
                    else list.schedule.Execute(() => list.ScrollTo(card));
                }
            }
        }

        private void DisplayAnswer()
        {
            SetReader(DesktopNight());
            (reader.Q<Button>("next-comment") ?? reader.Q<Button>("today")).Focus();
        }
    }
}
