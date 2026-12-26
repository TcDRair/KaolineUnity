using System;
using System.Collections.Generic;
using System.Linq;

namespace Kaoline
{
    public enum Connection { Invalid, Partial, Found, Miss }
    internal enum NightOutcome { InProgress, Standard, Special, Bad, Good, Normal, Unrated }
    public enum Judgment { None, Super, Good, Wrong }

    // The conversation belongs to this upload. Letter.link still refers to the fan's related post.
    public sealed class Publication
    {
        public readonly string Author, Time, Body, Media;
        public readonly IReadOnlyList<Face> Symbols;
        public readonly IReadOnlyList<Post> Sources;
        public readonly IReadOnlyList<Letter> Comments;

        internal Publication(StageDefinition stage, IReadOnlyList<Post> sources, Face[] symbols)
        {
            Author = stage.account;
            Time = stage.uploadTime;
            Body = stage.trend.title;
            Media = stage.FindPost(stage.trend.clueIds[0]).media;
            Symbols = Array.AsReadOnly(symbols);
            Sources = Array.AsReadOnly(sources.ToArray());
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
        public ScrapSelection Scraps { get; private set; }
        public bool HasDraft => CanConnect && Scraps.State == ScrapState.Matched;
        public Publication Upload { get; private set; }
        public int Followers { get; private set; }
        private long suspicion;
        public int Suspicion => (int)Math.Min(100, suspicion);
        internal bool LegacyCompletedDay { get; }
        public int Answered => replies.Count;
        public bool Complete => IsEvening && Answered == Upload.Comments.Count;
        public bool CanConnect => !IsEvening && Upload == null;
        public bool CanOpenEvening => !IsEvening && Upload != null;

        // The route is fixed for the whole day, even if an answer crosses a boundary.
        internal bool PreviouslySpecial { get; }
        internal bool SpecialRoute => SpecialRouteFor(InitialSuspicion);
        private static bool SpecialRouteFor(int suspicion) => suspicion >= 50 && suspicion < 100;

        internal NightOutcome ResolveNight(StageCatalog catalog)
        {
            if (!Complete) return NightOutcome.InProgress;
            if (Suspicion >= 100) return NightOutcome.Bad;
            if (Stage.day == catalog.calendarDays)
            {
                if (catalog.followerGoal == 0) return NightOutcome.Unrated;
                return Followers >= catalog.followerGoal ? NightOutcome.Good : NightOutcome.Normal;
            }
            return SpecialRouteFor(Suspicion) ? NightOutcome.Special : NightOutcome.Standard;
        }

        public int InitialFollowers { get; }
        public int InitialSuspicion { get; }

        public StageRun(StageDefinition stage, StageRun previous = null)
            : this(stage, previous, false) { }

        internal StageRun(StageDefinition stage, StageRun previous, bool legacyCompletedDay)
        {
            LegacyCompletedDay = legacyCompletedDay;
            PreviouslySpecial = previous != null && (SpecialRouteFor(previous.Suspicion) || previous.PreviouslySpecial);
            InitialFollowers = Followers = previous?.Followers ?? 0;
            InitialSuspicion = previous?.Suspicion ?? 0;
            suspicion = InitialSuspicion;
            UploadChange = new ScoreChange(Followers, Followers, Suspicion, Suspicion, 0);
            Stage = stage;
            Scraps = new ScrapSelection(stage.trend);
        }

        public Connection AddScrap(string id) =>
            CanConnect ? Scraps.Add(Stage.FindPost(id)) : Connection.Invalid;

        public bool RemoveScrap(int slot) => CanConnect && Scraps.Remove(slot);

        // The legacy comparison layouts retry a pair without committing a miss.
        internal Connection Connect(string baseId, string attachedId)
        {
            if (!CanConnect || Scraps.Required != 2 ||
                Scraps.State == ScrapState.Miss || Scraps.State == ScrapState.Partial)
                return Connection.Invalid;
            var pair = new ScrapSelection(Stage.trend);
            if (pair.Add(Stage.FindPost(baseId)) != Connection.Partial) return Connection.Invalid;
            var result = pair.Add(Stage.FindPost(attachedId));
            if (result == Connection.Found) Scraps = pair;
            return result;
        }

        public bool PublishSymbols(IReadOnlyList<string> ids)
        {
            if (!HasDraft || ids == null || ids.Count > StageDefinition.UploadLimit) return false;
            var symbols = ids.Select(Stage.FindFace).ToArray();
            if (symbols.Any(face => face == null)) return false;

            Upload = new Publication(Stage, Scraps.Items, symbols);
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
            // Only previously completed v2/v3 records need the historical overflow for replay.
            suspicion = Math.Clamp(suspicion + delta.suspicion, 0L, LegacyCompletedDay ? long.MaxValue : 100L);
            return new ScoreChange(oldFollowers, Followers, oldSuspicion, Suspicion, bonus);
        }
    }
}
