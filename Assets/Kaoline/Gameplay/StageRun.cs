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

        internal Publication(StageDefinition stage, Trend topic, IReadOnlyList<Post> sources, Face[] symbols, string author)
        {
            Author = author;
            Time = stage.uploadTime;
            Body = topic.title;
            Media = topic.Result(stage);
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
        private readonly HashSet<string> witnessed = new();
        internal IEnumerable<string> Witnessed => witnessed;
        internal const int RecentLimit = 10;
        private readonly List<string> recentFaces = new();
        internal IReadOnlyList<string> RecentFaces => recentFaces;

        private void Remember(Face face)
        {
            if (face == null || face.emoji) return;
            recentFaces.Remove(face.id);
            recentFaces.Insert(0, face.id);
            if (recentFaces.Count > RecentLimit) recentFaces.RemoveAt(RecentLimit);
        }

        internal void RestoreRecent(IEnumerable<string> ids)
        {
            foreach (var id in ids.Take(RecentLimit).Reverse()) Remember(Stage.FindFace(id));
        }
        internal bool Available(Face face) => face != null && (!face.locked || witnessed.Contains(face.id));
        internal bool Listed(Face face) => !face.emoji || face.sortOrder > 0;

        // Transient across desktop rebuilds. Restoring a save must not replay notifications.
        internal Queue<(Face face, bool tutorial)> DiscoveryNotices { get; } = new();

        internal event Action<Message, IReadOnlyList<Face>> Discovered;

        internal IReadOnlyList<Face> Witness(Message message, Func<Face, bool> visible = null)
        {
            if (message?.reveals == null) return Array.Empty<Face>();
            List<Face> found = null;
            foreach (var id in message.reveals)
            {
                var face = Stage.FindFace(id);
                if (face == null || face.emoji || !face.locked || visible?.Invoke(face) == false ||
                    !witnessed.Add(id)) continue;
                (found ??= new List<Face>()).Add(face);
            }
            if (found == null) return Array.Empty<Face>();
            bool first = witnessed.Count == found.Count && IsPreview && ShowGuide;
            foreach (var face in found)
            {
                DiscoveryNotices.Enqueue((face, first));
                first = false;
            }
            Discovered?.Invoke(message, found);
            return found;
        }

        internal bool RestoreWitnesses(string[] ids, bool evening)
        {
            if (ids == null) return true;
            foreach (var id in ids)
            {
                if (witnessed.Contains(id)) continue;
                if (!Stage.posts.Any(p => p.reveals?.Contains(id) == true) &&
                    !(evening && Stage.letters.Any(l => l.reveals?.Contains(id) == true))) return false;
                witnessed.Add(id);
            }
            return true;
        }

        public StageDefinition Stage { get; }
        public string PlayerNickname { get; internal set; }
        internal string PlayerAccount => "@" + PlayerNickname;
        internal bool FirstPlay { get; set; }
        internal readonly HashSet<string> SeenTutorials = new(StringComparer.Ordinal);
        public bool IsEvening { get; private set; }
        public ScrapSelection Scraps { get; private set; }
        public bool HasDraft => CanConnect && Scraps.State == ScrapState.Matched;
        public Publication Upload { get; private set; }
        public int Followers { get; private set; }
        private long suspicion;
        public int Suspicion => (int)Math.Min(100, suspicion);
        public int Answered => replies.Count;
        public bool Complete => IsEvening && Answered == Upload.Comments.Count;
        public bool CanConnect => !IsEvening && Upload == null;
        public bool CanOpenEvening => !IsEvening && Upload != null;

        public Trend Topic => Scraps.MatchedConspiracy ? Stage.conspiracy : Stage.trend;
        private bool UseSpecialRewards => SpecialRoute && Stage.HasConspiracy;
        private bool enforceSlotTypeHint;
        public bool EnforceSlotTypeHint => Scraps.EnforceSlotTypeHint;
        private ScrapSelection NewSelection() => new(Stage.trend, UseSpecialRewards ? Stage.conspiracy : null, enforceSlotTypeHint);
        internal void SetEnforceSlotTypeHint(bool enforce)
        {
            enforceSlotTypeHint = enforce;
            Scraps.SetEnforceSlotTypeHint(enforce);
        }
        internal bool PreviouslySpecial { get; }
        internal bool SpecialRoute { get; private set; }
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

        public StageRun(StageDefinition stage, StageRun previous = null, bool? enforceSlotTypeHint = null)
            : this(stage, previous, null, enforceSlotTypeHint) { }

        internal StageRun(StageDefinition stage, StageRun previous, ScenePreviewConfig preview, bool? enforceSlotTypeHint = null)
        {
            PreviouslySpecial = previous != null && (SpecialRouteFor(previous.Suspicion) || previous.PreviouslySpecial);
            InitialFollowers = Followers = preview?.followers ?? previous?.Followers ?? 0;
            InitialSuspicion = preview?.suspicion ?? previous?.Suspicion ?? 0;
            suspicion = InitialSuspicion;
            UploadChange = new ScoreChange(Followers, Followers, Suspicion, Suspicion, 0);
            Stage = stage;
            PlayerNickname = previous?.PlayerNickname ?? stage.account.TrimStart('@');
            FirstPlay = previous?.FirstPlay ?? false;
            if (previous != null)
            {
                SeenTutorials.UnionWith(previous.SeenTutorials);
                recentFaces.AddRange(previous.recentFaces);
                witnessed.UnionWith(previous.witnessed);
            }
            SpecialRoute = SpecialRouteFor(InitialSuspicion);
            IsPreview = preview != null;
            ShowGuide = preview?.showGuide ?? false;
            this.enforceSlotTypeHint = enforceSlotTypeHint ?? DebugSettings.EnforceSlotTypeHint;
            if (IsPreview) SetPreviewStats(preview);
            Scraps = NewSelection();
        }

        internal bool IsPreview { get; }
        internal bool ShowGuide { get; }

        internal void SetPreviewStats(ScenePreviewConfig preview)
        {
            if (!IsPreview) throw new InvalidOperationException();
            Followers = Math.Max(0, preview.followers);
            suspicion = Math.Clamp(preview.suspicion, 0, 100);
            SpecialRoute = preview.special;
            UploadChange = new ScoreChange(Followers, Followers, Suspicion, Suspicion, 0);
        }

        public Connection AddScrap(string id) =>
            CanConnect ? Scraps.Add(Stage.FindPiece(id)) : Connection.Invalid;

        public bool RemoveScrap(int slot) => CanConnect && Scraps.Remove(slot);

        // The legacy comparison layouts retry a pair without committing a miss.
        internal Connection Connect(string baseId, string attachedId)
        {
            if (!CanConnect || Scraps.Required != 2 ||
                Scraps.State == ScrapState.Miss || Scraps.State == ScrapState.Partial)
                return Connection.Invalid;
            var pair = NewSelection();
            if (pair.Add(Stage.FindPost(baseId)) != Connection.Partial) return Connection.Invalid;
            var result = pair.Add(Stage.FindPost(attachedId));
            if (result == Connection.Found) Scraps = pair;
            return result;
        }

        public bool PublishSymbols(IReadOnlyList<string> ids)
        {
            if (!HasDraft || ids == null || ids.Count > StageDefinition.UploadLimit) return false;
            var symbols = ids.Select(Stage.FindFace).ToArray();
            if (symbols.Any(face => !Available(face))) return false;

            Upload = new Publication(Stage, Topic, Scraps.Items.Select(item => item.post).ToArray(), symbols, PlayerAccount);
            foreach (var symbol in symbols) Remember(symbol);
            var matches = symbols.Any(Topic.GrantsBonus);
            var special = UseSpecialRewards ? Stage.Special : null;
            var delta = special == null ? Stage.rewards.upload :
                Scraps.MatchedConspiracy ? special.conspiracyUpload : special.trendUpload;
            UploadChange = Apply(delta, matches ? special?.bonus ?? Stage.rewards.bonus : 0);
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
            if (letter == null || replies.ContainsKey(letterId) || !Available(face) || face.emoji)
                return Judgment.None;

            var rewards = Stage.rewards;
            var (grade, delta) = letter.best.Contains(faceId) ? (Judgment.Super, rewards.superReply)
                : letter.good.Contains(faceId) ? (Judgment.Good, rewards.goodReply)
                : (Judgment.Wrong, UseSpecialRewards ? Stage.Special.wrongReply : rewards.wrongReply);
            replyOrder.Add(letterId);
            replies.Add(letterId, (face, grade, Apply(delta)));
            Remember(face);
            return grade;
        }

        private ScoreChange Apply(Delta delta, int bonus = 0)
        {
            int oldFollowers = Followers, oldSuspicion = Suspicion;
            Followers = Math.Max(0, Followers + delta.followers + bonus);
            // Only previously completed v2/v3 records need the historical overflow for replay.
            suspicion = Math.Clamp(suspicion + delta.suspicion, 0L, 100L);
            // Crossing upwards only affects the next day. A return to normal is immediate.
            if (Suspicion < 50) SpecialRoute = false;
            return new ScoreChange(oldFollowers, Followers, oldSuspicion, Suspicion, bonus);
        }
    }
}
