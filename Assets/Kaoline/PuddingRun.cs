using System;

namespace Kaoline
{
    public enum Connection { Invalid, Found, Near, Miss }
    public enum Judgment { None, Super, Good, Wrong, Skipped }

    public sealed class PuddingRun
    {
        public PuddingStage Stage { get; }
        public bool IsEvening { get; private set; }
        public bool HasDraft { get; private set; }
        public Face PublishedFace { get; private set; }
        public Face ReplyFace { get; private set; }
        public Judgment ReplyJudgment { get; private set; }
        public int Followers { get; private set; }
        public int Suspicion { get; private set; }
        public bool CanConnect => !IsEvening && PublishedFace == null;

        public PuddingRun(PuddingStage stage) => Stage = stage;

        public Connection Connect(string baseId, string attachedId)
        {
            if (!CanConnect || baseId == attachedId || Stage.FindPost(baseId) == null || Stage.FindPost(attachedId) == null)
                return Connection.Invalid;

            var trend = Stage.trend;
            if (baseId != trend.basePost)
                return Connection.Miss;
            if (attachedId == trend.attachedPost)
            {
                HasDraft = true;
                return Connection.Found;
            }

            return attachedId == trend.wrongPost ? Connection.Near : Connection.Miss;
        }

        public Judgment Publish(string faceId)
        {
            if (!CanConnect || !HasDraft)
                return Judgment.None;

            var face = Stage.FindFace(faceId);
            if (face == null)
                return Judgment.None;

            PublishedFace = face;
            return Array.IndexOf(Stage.trend.accepted, faceId) >= 0
                ? Apply(Judgment.Good, 650)
                : Apply(Judgment.Wrong, -80, 12);
        }

        public bool OpenEvening(bool skipUploadConfirmed)
        {
            if (IsEvening || (PublishedFace == null && !skipUploadConfirmed))
                return false;

            IsEvening = true;
            return true;
        }

        public Judgment Reply(string faceId)
        {
            if (!IsEvening || ReplyJudgment != Judgment.None)
                return Judgment.None;

            var face = Stage.FindFace(faceId);
            if (face == null)
                return Judgment.None;

            ReplyFace = face;
            var letter = Stage.letter;
            if (faceId == letter.best)
                ReplyJudgment = Apply(Judgment.Super, 70);
            else if (Array.IndexOf(letter.good, faceId) >= 0)
                ReplyJudgment = Apply(Judgment.Good, 35);
            else
                ReplyJudgment = Apply(Judgment.Wrong, -30, 8);

            return ReplyJudgment;
        }

        public bool SkipLetter()
        {
            if (!IsEvening || ReplyJudgment != Judgment.None)
                return false;

            ReplyJudgment = Judgment.Skipped;
            return true;
        }

        private Judgment Apply(Judgment judgment, int followers, int suspicion = 0)
        {
            Followers = Math.Max(0, Followers + followers);
            Suspicion += suspicion;
            return judgment;
        }
    }
}
