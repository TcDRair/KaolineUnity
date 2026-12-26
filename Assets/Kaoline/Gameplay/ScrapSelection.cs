using System.Collections.Generic;
using System.Linq;

namespace Kaoline
{
    public enum ScrapState { Empty, Partial, Miss, Matched }

    public sealed class ScrapSelection
    {
        private readonly List<Post> selected = new();
        private readonly HashSet<string> clues;
        public IReadOnlyList<Post> Items { get; }
        public int Required => clues.Count;
        public int MatchCount => selected.Count(post => clues.Contains(post.id));
        public ScrapState State { get; private set; }

        internal ScrapSelection(Trend trend)
        {
            clues = new HashSet<string>(trend.clueIds);
            Items = selected.AsReadOnly();
        }

        public bool Contains(Post post) => selected.Contains(post);
        public bool CanAdd(Post post) => post != null && selected.Count < Required && !Contains(post);

        internal Connection Add(Post post)
        {
            if (!CanAdd(post)) return Connection.Invalid;
            selected.Add(post);
            if (selected.Count < Required)
            {
                State = ScrapState.Partial;
                return Connection.Partial;
            }
            State = MatchCount == Required ? ScrapState.Matched : ScrapState.Miss;
            return State == ScrapState.Matched ? Connection.Found : Connection.Miss;
        }

        internal bool Remove(int slot)
        {
            if (slot < 1 || slot > selected.Count) return false;
            selected.RemoveAt(slot - 1);
            State = selected.Count == 0 ? ScrapState.Empty : ScrapState.Partial;
            return true;
        }
    }
}
