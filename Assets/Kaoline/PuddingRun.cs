using System;
using System.Collections.Generic;
using System.Linq;

namespace Kaoline
{
    public enum Connection { Invalid, Found, Near, Miss }
    public enum Judgment { None, Super, Good, Wrong, Skipped }

    public sealed class PuddingRun
    {
        private readonly Dictionary<string, (Face face, Judgment grade)> replies = new();
        public PuddingStage Stage { get; }
        public bool IsEvening { get; private set; }
        public Post DraftFirst { get; private set; }
        public Post DraftSecond { get; private set; }
        public bool HasDraft => DraftFirst != null;
        public Judgment Publication { get; private set; }
        public IReadOnlyList<Face> Published { get; private set; } = Array.Empty<Face>();
        public int Followers { get; private set; }
        public int Suspicion { get; private set; }
        public int Answered => replies.Count;
        public bool Complete => Answered == Stage.letters.Length;
        public bool CanConnect => !IsEvening && Publication == Judgment.None;
        public bool CanOpenEvening => !IsEvening && (!Stage.IsPilot || Publication != Judgment.None);

        public PuddingRun(PuddingStage stage) => Stage = stage;

        public Connection Connect(string baseId, string attachedId)
        {
            if (!CanConnect || baseId == attachedId || Stage.FindPost(baseId) == null || Stage.FindPost(attachedId) == null)
                return Connection.Invalid;

            var trend = Stage.trend;
            if (baseId == trend.basePost && attachedId == trend.attachedPost ||
                Stage.IsPilot && baseId == trend.attachedPost && attachedId == trend.basePost)
            {
                DraftFirst = Stage.FindPost(baseId);
                DraftSecond = Stage.FindPost(attachedId);
                return Connection.Found;
            }
            return baseId == trend.basePost && attachedId == trend.wrongPost ? Connection.Near : Connection.Miss;
        }

        public Judgment Publish(string faceId) => PublishSymbols(new[] { faceId });

        public Judgment PublishSymbols(IReadOnlyList<string> ids)
        {
            if (!CanConnect || !HasDraft || ids == null || ids.Count > Stage.UploadLimit ||
                (!Stage.IsPilot && ids.Count != 1))
                return Judgment.None;

            var symbols = ids.Select(Stage.FindFace).ToArray();
            if (symbols.Any(face => face == null))
                return Judgment.None;

            Published = Array.AsReadOnly(symbols);
            var matches = ids.Any(id => Stage.trend.accepted.Contains(id));
            var rewards = Stage.rewards;
            Publication = matches || Stage.IsPilot ? Judgment.Good : Judgment.Wrong;
            Apply(Publication == Judgment.Good ? rewards.upload : rewards.miss, matches ? rewards.bonus : 0);
            return Publication;
        }

        public bool OpenEvening(bool skipUploadConfirmed)
        {
            if (!CanOpenEvening || (Publication == Judgment.None && !skipUploadConfirmed))
                return false;

            IsEvening = true;
            return true;
        }

        public (Face face, Judgment grade) Result(string id) =>
            replies.TryGetValue(id, out var value) ? value : default;

        public Judgment ReplyJudgment => Result(Stage.letters[0].id).grade;
        public Judgment Reply(string faceId) => Reply(Stage.letters[0].id, faceId);

        public Judgment Reply(string letterId, string faceId)
        {
            var letter = Stage.FindLetter(letterId);
            var face = Stage.FindFace(faceId);
            if (!IsEvening || letter == null || replies.ContainsKey(letterId) || face == null || face.emoji)
                return Judgment.None;

            var rewards = Stage.rewards;
            var (grade, delta) = letter.best.Contains(faceId) ? (Judgment.Super, rewards.superReply)
                : letter.good.Contains(faceId) ? (Judgment.Good, rewards.goodReply)
                : (Judgment.Wrong, rewards.wrongReply);
            replies.Add(letterId, (face, grade));
            Apply(delta);
            return grade;
        }

        public bool SkipLetter()
        {
            if (Stage.IsPilot || !IsEvening || Complete)
                return false;

            replies.Add(Stage.letters[0].id, (null, Judgment.Skipped));
            return true;
        }

        private void Apply(Delta delta, int bonus = 0)
        {
            Followers = Math.Max(0, Followers + delta.followers + bonus);
            Suspicion = Math.Max(0, Suspicion + delta.suspicion);
        }
    }
}
