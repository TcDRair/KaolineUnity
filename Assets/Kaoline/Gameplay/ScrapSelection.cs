using System.Collections.Generic;
using System.Linq;

namespace Kaoline
{
    public enum ScrapState { Empty, Partial, Miss, Matched }

    public sealed class ScrapSelection
    {
        private readonly List<ScrapPiece> selected = new();
        private readonly ScrapPiece[] slots;
        private readonly ScrapKind[] types;
        private readonly HashSet<string> clues, alternate;
        public bool MatchedConspiracy => State == ScrapState.Matched && alternate != null &&
            selected.All(post => alternate.Contains(post.id));
        public IReadOnlyList<ScrapPiece> Items { get; }
        public int Required => clues.Count;
        public int MatchCount => System.Math.Max(selected.Count(post => clues.Contains(post.id)),
            alternate == null ? 0 : selected.Count(post => alternate.Contains(post.id)));
        public ScrapState State { get; private set; }

        internal ScrapSelection(Trend trend, Trend conspiracy = null)
        {
            clues = new HashSet<string>(trend.clueIds);
            if (conspiracy != null) alternate = new HashSet<string>(conspiracy.clueIds);
            slots = new ScrapPiece[Required];
            types = trend.slots?.Length > 0 ? trend.slots : new ScrapKind[Required];
            Items = selected.AsReadOnly();
        }

        public ScrapPiece At(int index) => slots[index];
        public ScrapKind KindAt(int index) => types[index];
        public bool Contains(ScrapPiece piece) => selected.Any(item => item.id == piece.id);
        public int NextSlot(ScrapPiece piece)
        {
            if (piece == null || Contains(piece)) return -1;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] == null && (types[i] == ScrapKind.Any || types[i] == piece.Kind)) return i;
            return -1;
        }
        public bool IsCorrect(ScrapPiece piece)
        {
            var answer = alternate != null && selected.Count(p => alternate.Contains(p.id)) >
                selected.Count(p => clues.Contains(p.id)) ? alternate : clues;
            return answer.Contains(piece.id);
        }
        public bool CanAdd(ScrapPiece piece) => NextSlot(piece) >= 0;

        internal Connection Add(ScrapPiece post)
        {
            int slot = NextSlot(post);
            if (slot < 0) return Connection.Invalid;
            slots[slot] = post;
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
            if (slot < 1 || slot > slots.Length || slots[slot - 1] == null) return false;
            selected.Remove(slots[slot - 1]);
            System.Array.Clear(slots, 0, slots.Length);
            foreach (var piece in selected)
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i] == null && (types[i] == ScrapKind.Any || types[i] == piece.Kind))
                    {
                        slots[i] = piece;
                        break;
                    }
            State = selected.Count == 0 ? ScrapState.Empty : ScrapState.Partial;
            return true;
        }
    }
}
