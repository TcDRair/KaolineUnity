using System;
using System.Collections.Generic;
using System.Linq;

namespace Kaoline
{
    public enum Connection { Invalid, Found, Miss }
    public enum Judgment { None, Super, Good, Wrong }

    // The conversation belongs to this upload. Letter.link still refers to the fan's related post.
    public sealed class Publication
    {
        public readonly string Author, Time, Body, Media;
        public readonly IReadOnlyList<Face> Symbols;
        public readonly IReadOnlyList<Post> Sources;
        public readonly IReadOnlyList<Letter> Comments;

        internal Publication(StageDefinition stage, Post first, Post second, Face[] symbols)
        {
            Author = stage.account;
            Time = stage.uploadTime;
            Body = stage.trend.title;
            Media = stage.FindPost(stage.trend.basePost).media;
            Symbols = Array.AsReadOnly(symbols);
            Sources = Array.AsReadOnly(new[] { first, second });
            Comments = Array.AsReadOnly(stage.letters);
        }
    }

    // Use actual totals so a change clamped at zero never produces a fictitious delta.
    internal readonly struct ScoreChange
    {
        public readonly int OldFollowers, Followers, OldSuspicion, Suspicion, Bonus;
        public ScoreChange(int oldFollowers, int followers, int oldSuspicion, int suspicion, int bonus)
        {
            OldFollowers = oldFollowers;
            Followers = followers;
            OldSuspicion = oldSuspicion;
            Suspicion = suspicion;
            Bonus = bonus;
        }
    }

    public sealed class StageRun
    {
        private readonly Dictionary<string, (Face face, Judgment grade, ScoreChange change)> replies = new();
        private readonly List<string> replyOrder = new();
        internal IReadOnlyList<string> ReplyOrder => replyOrder;
        internal ScoreChange UploadChange { get; private set; }
        internal ScoreChange ReplyChange(string id) => replies[id].change;
        public StageDefinition Stage { get; }
        public bool IsEvening { get; private set; }
        public ScrapSelection Scraps { get; } = new();
        public bool HasDraft => CanConnect && Scraps.State == ScrapState.Matched;
        public Publication Upload { get; private set; }
        public int Followers { get; private set; }
        public int Suspicion { get; private set; }
        public int Answered => replies.Count;
        public bool Complete => IsEvening && Answered == Upload.Comments.Count;
        public bool CanConnect => !IsEvening && Upload == null;
        public bool CanOpenEvening => !IsEvening && Upload != null;

        public StageRun(StageDefinition stage) => Stage = stage;

        public bool SelectFirst(string id)
        {
            var post = Stage.FindPost(id);
            if (!CanConnect || Scraps.State != ScrapState.Empty || post == null) return false;
            Scraps.SetFirst(post);
            return true;
        }

        public bool RemoveScrap(int slot) => CanConnect && Scraps.Remove(slot);

        public Connection AttachScrap(string id)
        {
            var second = Stage.FindPost(id);
            if (!CanConnect || Scraps.State != ScrapState.Partial || !Scraps.CanAdd(second))
                return Connection.Invalid;
            var first = Scraps.First;
            var result = Judge(first, second);
            Scraps.SetPair(first, second, result == Connection.Found);
            return result;
        }

        // Comparison layouts can retry a miss immediately without filling the second slot.
        public Connection Connect(string baseId, string attachedId)
        {
            var first = Stage.FindPost(baseId);
            var second = Stage.FindPost(attachedId);
            if (!CanConnect || first == second || first == null || second == null ||
                Scraps.State == ScrapState.Miss || Scraps.State == ScrapState.Partial)
                return Connection.Invalid;
            var result = Judge(first, second);
            if (result == Connection.Found) Scraps.SetPair(first, second, true);
            return result;
        }

        private Connection Judge(Post first, Post second)
        {
            var trend = Stage.trend;
            bool hit = (first.id == trend.basePost && second.id == trend.attachedPost) ||
                       (first.id == trend.attachedPost && second.id == trend.basePost);
            return hit ? Connection.Found : Connection.Miss;
        }

        public bool PublishSymbols(IReadOnlyList<string> ids)
        {
            if (!HasDraft || ids == null || ids.Count > StageDefinition.UploadLimit) return false;
            var symbols = ids.Select(Stage.FindFace).ToArray();
            if (symbols.Any(face => face == null)) return false;

            Upload = new Publication(Stage, Scraps.First, Scraps.Second, symbols);
            var matches = ids.Any(id => Stage.trend.accepted.Contains(id));
            UploadChange = Apply(Stage.rewards.upload, matches ? Stage.rewards.bonus : 0);
            return true;
        }

        public bool OpenEvening()
        {
            if (!CanOpenEvening) return false;
            IsEvening = true;
            return true;
        }

        public (Face face, Judgment grade) Result(string id) =>
            replies.TryGetValue(id, out var value) ? (value.face, value.grade) : default;

        public Judgment Reply(string letterId, string faceId)
        {
            if (!IsEvening) return Judgment.None;
            var letter = Upload.Comments.FirstOrDefault(item => item.id == letterId);
            var face = Stage.FindFace(faceId);
            if (letter == null || replies.ContainsKey(letterId) || face == null || face.emoji)
                return Judgment.None;

            var rewards = Stage.rewards;
            var (grade, delta) = letter.best.Contains(faceId) ? (Judgment.Super, rewards.superReply)
                : letter.good.Contains(faceId) ? (Judgment.Good, rewards.goodReply)
                : (Judgment.Wrong, rewards.wrongReply);
            replyOrder.Add(letterId);
            replies.Add(letterId, (face, grade, Apply(delta)));
            return grade;
        }

        private ScoreChange Apply(Delta delta, int bonus = 0)
        {
            int oldFollowers = Followers, oldSuspicion = Suspicion;
            Followers = Math.Max(0, Followers + delta.followers + bonus);
            Suspicion = Math.Max(0, Suspicion + delta.suspicion);
            return new ScoreChange(oldFollowers, Followers, oldSuspicion, Suspicion, bonus);
        }
    }
}
