namespace Kaoline
{
    public enum ScrapState { Empty, Partial, Miss, Matched }

    // The two visible slots belong to a run. Only StageRun may change them.
    public sealed class ScrapSelection
    {
        public Post First { get; private set; }
        public Post Second { get; private set; }
        public ScrapState State { get; private set; }
        public bool Contains(Post post) => post != null && (First == post || Second == post);
        public bool CanAdd(Post post) => post != null && Second == null && !Contains(post);

        internal void SetFirst(Post post)
        {
            First = post;
            Second = null;
            State = post == null ? ScrapState.Empty : ScrapState.Partial;
        }

        internal void SetPair(Post first, Post second, bool matched)
        {
            First = first;
            Second = second;
            State = matched ? ScrapState.Matched : ScrapState.Miss;
        }

        internal bool Remove(int slot)
        {
            if (slot == 1 && First != null) SetFirst(Second);
            else if (slot == 2 && Second != null) SetFirst(First);
            else return false;
            return true;
        }
    }
}
