using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    internal enum Page { Feed, Post, Compare, Draft, Published, Letter }

    internal sealed class ReaderNavigation
    {
        private readonly Stack<(Page page, Post post, VisualElement reader, Vector2 offset, Button link, int revision)> history = new();
        private int viewRevision;
        private readonly Dictionary<Letter, List<string>> selections = new();
        public readonly List<string> Draft = new();
        public bool EmojiGuideSeen;
        public string KaomojiTab;
        public Vector2 NightScrollOffset;
        public Page Page { get; private set; }
        public Post Post { get; private set; }
        public Letter Letter { get; private set; }
        public bool CanReturn => history.Count > 0;

        public ReaderNavigation(Letter first) => Letter = first;

        public List<string> ReplyTo(Letter letter)
        {
            if (!selections.TryGetValue(letter, out var choices))
                selections.Add(letter, choices = new List<string>());
            return choices;
        }

        public void ClearReply(Letter letter) => selections.Remove(letter);
        public void SelectLetter(Letter letter) => Letter = letter;
        public void InvalidateViews() => viewRevision++;

        public void Navigate(Page next, Post post = null, Letter letter = null)
        {
            history.Clear();
            Page = next;
            Post = post;
            if (letter != null) Letter = letter;
        }

        public void OpenQuote(Post item, VisualElement reader, Button link)
        {
            history.Push((Page, Post, reader, reader.Q<ScrollView>("reader").scrollOffset, link, viewRevision));
            Page = Page.Post;
            Post = item;
        }

        public VisualElement Return(System.Func<VisualElement> rebuild)
        {
            var previous = history.Pop();
            Page = previous.page;
            Post = previous.post;
            if (previous.revision != viewRevision) return rebuild();
            var scroll = previous.reader.Q<ScrollView>("reader");
            scroll.schedule.Execute(() =>
            {
                previous.link.Focus();
                scroll.scrollOffset = previous.offset;
            }).ExecuteLater(1);
            return previous.reader;
        }
    }
}
