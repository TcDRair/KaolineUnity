using System;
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
        private readonly List<HashSet<string>[]> trendCombos;
        private readonly List<HashSet<string>[]> conspiracyCombos;

        public bool EnforceSlotTypeHint { get; private set; }
        public bool MatchedConspiracy => State == ScrapState.Matched && conspiracyCombos != null &&
            conspiracyCombos.Any(combo => MatchCountFor(combo, selected) == Required);
        public IReadOnlyList<ScrapPiece> Items { get; }
        public int Required => slots.Length;
        public int MatchCount => Math.Max(BestMatch(trendCombos).count,
            conspiracyCombos == null ? 0 : BestMatch(conspiracyCombos).count);
        public ScrapState State { get; private set; }

        internal ScrapSelection(Trend trend, Trend conspiracy = null, bool enforceSlotTypeHint = true)
        {
            EnforceSlotTypeHint = enforceSlotTypeHint;
            trendCombos = BuildCombos(trend);
            if (conspiracy != null) conspiracyCombos = BuildCombos(conspiracy);
            int required = trend.slots?.Length > 0 ? trend.slots.Length :
                trendCombos.Count > 0 ? trendCombos[0].Length : 0;
            slots = new ScrapPiece[required];
            types = trend.slots?.Length > 0 ? trend.slots : new ScrapKind[required];
            Items = selected.AsReadOnly();
        }

        private static List<HashSet<string>[]> BuildCombos(Trend trend)
        {
            var list = new List<HashSet<string>[]>();
            if (trend?.clueIds?.Length > 0)
                list.Add(trend.clueIds.Select(id => new HashSet<string> { id }).ToArray());
            if (trend?.alternatives != null)
            {
                foreach (var alt in trend.alternatives)
                {
                    if (alt?.required == null || alt.required.Length == 0) continue;
                    list.Add(alt.required.Select(g => new HashSet<string>(g?.pieceIds ?? Array.Empty<string>())).ToArray());
                }
            }
            return list;
        }

        public ScrapPiece At(int index) => slots[index];
        public ScrapKind KindAt(int index) => EnforceSlotTypeHint ? types[index] : ScrapKind.Any;
        public bool Contains(ScrapPiece piece) => selected.Any(item => item.id == piece.id);

        public int NextSlot(ScrapPiece piece)
        {
            if (piece == null || Contains(piece)) return -1;
            for (int i = 0; i < slots.Length; i++)
            {
                var kind = KindAt(i);
                if (slots[i] == null && (kind == ScrapKind.Any || kind == piece.Kind)) return i;
            }
            return -1;
        }

        internal void SetEnforceSlotTypeHint(bool enforce)
        {
            if (EnforceSlotTypeHint == enforce) return;
            EnforceSlotTypeHint = enforce;
            var previous = selected.ToArray();
            selected.Clear();
            Array.Clear(slots, 0, slots.Length);
            foreach (var piece in previous)
            {
                int slot = NextSlot(piece);
                if (slot < 0) continue;
                slots[slot] = piece;
                selected.Add(piece);
            }
            UpdateState();
        }

        public bool IsCorrect(ScrapPiece piece)
        {
            if (piece == null) return false;
            var bestTrend = BestMatch(trendCombos);
            var bestConspiracy = conspiracyCombos == null ? default : BestMatch(conspiracyCombos);
            var best = conspiracyCombos != null && bestConspiracy.count > bestTrend.count
                ? bestConspiracy : bestTrend;
            if (best.combo == null) return false;
            int pickIndex = selected.FindIndex(item => item.id == piece.id);
            if (pickIndex >= 0) return best.matchedPicks != null && best.matchedPicks.Contains(pickIndex);
            return best.combo.Any(group => group.Contains(piece.id));
        }

        public bool CanAdd(ScrapPiece piece) => NextSlot(piece) >= 0;

        internal Connection Add(ScrapPiece post)
        {
            int slot = NextSlot(post);
            if (slot < 0) return Connection.Invalid;
            slots[slot] = post;
            selected.Add(post);
            UpdateState();
            return State switch
            {
                ScrapState.Partial => Connection.Partial,
                ScrapState.Matched => Connection.Found,
                _ => Connection.Miss
            };
        }

        internal bool Remove(int slot)
        {
            if (slot < 1 || slot > slots.Length || slots[slot - 1] == null) return false;
            selected.Remove(slots[slot - 1]);
            Array.Clear(slots, 0, slots.Length);
            foreach (var piece in selected)
                for (int i = 0; i < slots.Length; i++)
                {
                    var kind = KindAt(i);
                    if (slots[i] == null && (kind == ScrapKind.Any || kind == piece.Kind))
                    {
                        slots[i] = piece;
                        break;
                    }
                }
            UpdateState();
            return true;
        }

        private void UpdateState()
        {
            if (selected.Count == 0) State = ScrapState.Empty;
            else if (selected.Count < Required) State = ScrapState.Partial;
            else State = MatchCount == Required ? ScrapState.Matched : ScrapState.Miss;
        }

        private (HashSet<string>[] combo, int count, HashSet<int> matchedPicks) BestMatch(List<HashSet<string>[]> combos)
        {
            HashSet<string>[] bestCombo = null;
            int bestCount = -1;
            HashSet<int> bestPicks = null;
            foreach (var combo in combos)
            {
                var matched = MatchPicks(combo, selected);
                if (matched.Count > bestCount)
                {
                    bestCount = matched.Count;
                    bestCombo = combo;
                    bestPicks = matched;
                }
            }
            return (bestCombo, Math.Max(0, bestCount), bestPicks);
        }

        private static int MatchCountFor(HashSet<string>[] groups, IReadOnlyList<ScrapPiece> picks) =>
            MatchPicks(groups, picks).Count;

        // Maximum bipartite matching between selected pieces and required clue groups.
        private static HashSet<int> MatchPicks(HashSet<string>[] groups, IReadOnlyList<ScrapPiece> picks)
        {
            int gCount = groups.Length;
            int pCount = picks.Count;
            var groupOwner = new int[gCount];
            for (int g = 0; g < gCount; g++) groupOwner[g] = -1;

            bool TryAssign(int p, bool[] visited)
            {
                var id = picks[p].id;
                for (int g = 0; g < gCount; g++)
                {
                    if (visited[g] || !groups[g].Contains(id)) continue;
                    visited[g] = true;
                    if (groupOwner[g] < 0 || TryAssign(groupOwner[g], visited))
                    {
                        groupOwner[g] = p;
                        return true;
                    }
                }
                return false;
            }

            var matched = new HashSet<int>();
            for (int p = 0; p < pCount; p++)
            {
                if (TryAssign(p, new bool[gCount])) matched.Add(p);
            }
            return matched;
        }
    }
}
