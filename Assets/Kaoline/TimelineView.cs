using System;
using System.Linq;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal sealed class TimelineView
    {
        private readonly VisualTreeAsset template = UnityEngine.Resources.Load<VisualTreeAsset>("Kaoline/PostCard");
        private readonly StageArt art;
        public ScrollView Scroll { get; private set; }

        public TimelineView(StageArt art) => this.art = art;

        public VisualElement Build(PuddingRun run, bool feed, Post anchor, Message current,
            Action<bool> switchTab, Action cancel, Action<Post> openPost, Action<Letter> openLetter, Action openPublished)
        {
            var stage = run.Stage;
            var panel = Box("panel timeline");
            var tabs = Box("tabs");
            tabs.Add(Control("피드", () => switchTab(true), feed ? "tab active" : "tab", "feed-tab"));
            string caption = stage.IsPilot ? $"댓글 {run.Answered}/{stage.letters.Length}" : "편지함";
            var inbox = Control(caption, () => switchTab(false), feed ? "tab" : "tab active", "inbox-tab");
            inbox.SetEnabled(run.IsEvening);
            tabs.Add(inbox);
            panel.Add(tabs);

            if (anchor != null)
            {
                var selection = Box("selection");
                selection.Add(Text("열어 둔 글 · " + anchor.author, "selection-label"));
                selection.Add(Control("취소", cancel, "quiet compact"));
                panel.Add(selection);
            }

            Scroll = new ScrollView { name = "timeline", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            Scroll.AddToClassList("feed-scroll");
            if (feed)
            {
                if (run.Publication != Judgment.None)
                {
                    var source = stage.FindPost(stage.trend.basePost);
                    string words = run.Published.Count > 0 ? run.Published[0].words : stage.trend.responseWords;
                    var card = Card(stage.account, stage.uploadTime + " · 내 업로드", source.media, words, openPublished, "published-post");
                    if (stage.IsPilot)
                    {
                        var preview = card.Q<Image>("words");
                        preview.parent.Add(Text($"기호 {run.Published.Count}개", "meta"));
                        preview.RemoveFromHierarchy();
                    }
                    Scroll.Add(card);
                }
                foreach (var item in stage.posts.OrderByDescending(item => item.time, StringComparer.Ordinal))
                {
                    var card = Card(item.author, $"{item.time} · 좋아요 {item.likes}", item.media, item.words,
                        () => openPost(item), "post-" + item.id);
                    card.EnableInClassList("current", current == item);
                    Scroll.Add(card);
                }
            }
            else
            {
                foreach (var letter in stage.letters)
                {
                    var status = run.Result(letter.id).grade == Judgment.None ? "멘션" : "완료";
                    var card = Card(letter.author, $"{letter.time} · {status}", letter.media, letter.words,
                        () => openLetter(letter), "letter-" + letter.id);
                    card.EnableInClassList("current", current == letter);
                    Scroll.Add(card);
                }
            }
            panel.Add(Scroll);
            return panel;
        }

        private Button Card(string author, string meta, string photo, string words, Action open, string name)
        {
            var card = template.Instantiate().Q<Button>("post-card");
            card.name = name;
            card.clicked += open;
            card.Q<Label>("author").text = author;
            card.Q<Label>("meta").text = meta;
            card.Q<Image>("photo").image = art.Load("Media/" + photo);
            card.Q<Image>("words").image = art.Load("Words/" + words);
            return card;
        }
    }
}
