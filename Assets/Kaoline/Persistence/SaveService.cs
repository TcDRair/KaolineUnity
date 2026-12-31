using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace Kaoline
{
    internal static class SaveService
    {
        private const int MinimumVersion = 5;
        internal const int FormatVersion = 7;
        internal static string PlayedKey => SlotPrefix + "played";

        // v2 introduced separate stage keys. Keep using them across compatible schema changes.
        internal static string SlotPrefix { get; set; } = "Kaoline.v2.stage.";
        internal static string LegacyThumbnailKey => SlotPrefix + "demo.thumbnail.jpeg";
        internal static string SlotFor(StageDefinition stage) => SlotPrefix + stage.id;
        internal static string CompletedSlot(StageDefinition stage) => SlotFor(stage) + ".completed";
        public static bool HasSave(StageDefinition stage) =>
            PlayerPrefs.HasKey(SlotFor(stage)) || PlayerPrefs.HasKey(CompletedSlot(stage));

        internal static bool HasProgress(StageCatalog catalog) => catalog.Stages.Any(HasSave);

        public static bool TryLoad(StageDefinition stage, out GameSession session) =>
            TryDecode(PlayerPrefs.GetString(SlotFor(stage)), stage, out session);

        private static string SceneKey(StageDefinition stage, NightOutcome outcome) =>
            $"{SlotFor(stage)}.scene.{outcome}";

        internal static bool SceneSeen(StageDefinition stage, NightOutcome outcome) =>
            PlayerPrefs.GetString(SceneKey(stage, outcome)) == stage.version;

        internal static bool MarkSceneSeen(StageDefinition stage, NightOutcome outcome)
        {
            try
            {
                PlayerPrefs.SetString(SceneKey(stage, outcome), stage.version);
                PlayerPrefs.Save();
                return true;
            }
            catch (PlayerPrefsException) { return false; }
        }

        // Normal restarts retain the first-play marker. Only the explicit debug reset clears it.
        public static void ResetProgress(StageCatalog catalog, bool resetFirstPlay = false)
        {
            if (resetFirstPlay) PlayerPrefs.DeleteKey(PlayedKey);
            PlayerPrefs.DeleteKey(LegacyThumbnailKey);
            foreach (var stage in catalog.Stages)
            {
                PlayerPrefs.DeleteKey(SlotFor(stage));
                PlayerPrefs.DeleteKey(CompletedSlot(stage));
                foreach (NightOutcome outcome in Enum.GetValues(typeof(NightOutcome)))
                    PlayerPrefs.DeleteKey(SceneKey(stage, outcome));
            }
            PlayerPrefs.Save();
        }

        // Replay dates in order so neither day totals nor unlocks come from user-editable counters.
        internal static bool TryReadCalendar(StageCatalog catalog, out List<StageRun> history,
            out GameSession current)
        {
            history = new();
            current = null;
            StageRun previous = null;
            for (var day = catalog.Default; day != null; day = catalog.OnDay(day.day + 1))
            {
                string completed = CompletedSlot(day);
                bool done = PlayerPrefs.HasKey(completed);
                if (!done && !HasSave(day))
                {
                    current = new GameSession(day, previous);
                    break;
                }
                if (!TryDecode(PlayerPrefs.GetString(done ? completed : SlotFor(day)), day, out var saved, previous))
                    return false;
                if (!saved.Run.Complete)
                {
                    if (done) return false;
                    current = saved;
                    break;
                }
                previous = saved.Run;
                history.Add(previous);
                var outcome = previous.ResolveNight(catalog);
                if (outcome != NightOutcome.Standard && outcome != NightOutcome.Special) break;
            }
            // A later save cannot be replayed without all preceding days. Never offer a
            // blank or partial run that could eventually overwrite the stranded record.
            int lastRead = current?.Run.Stage.day ?? previous?.Stage.day ?? 0;
            if (catalog.Stages.Any(stage => (stage.day < catalog.Default.day || stage.day > lastRead) && HasSave(stage)))
            {
                current = null;
                return false;
            }
            return true;
        }

        public static bool TrySave(GameSession session)
        {
            if (session.Run.IsPreview) return false;
            var json = Encode(session);
            try
            {
                PlayerPrefs.SetString(SlotFor(session.Run.Stage), json);
                PlayerPrefs.SetInt(PlayedKey, 1);
                PlayerPrefs.DeleteKey(LegacyThumbnailKey);
                if (session.Run.Complete) PlayerPrefs.SetString(CompletedSlot(session.Run.Stage), json);
                PlayerPrefs.Save();
                return true;
            }
            catch (PlayerPrefsException) { return false; }
        }

        // Store decisions in submission order and replay the rules instead of trusting saved totals.
        internal static string Encode(GameSession session)
        {
            var run = session.Run;
            var nav = session.Reader;
            return JsonUtility.ToJson(new StageSaveData
            {
                saveVersion = FormatVersion,
                playerNickname = run.PlayerNickname,
                firstPlay = run.FirstPlay,
                seenTutorials = run.SeenTutorials.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
                stageId = run.Stage.id,
                version = run.Stage.version,
                witnessed = run.Witnessed.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
                recentFaces = run.RecentFaces.ToArray(),
                scraps = run.Scraps.Items.Select(post => post.id).ToArray(),
                published = run.Upload != null,
                evening = run.IsEvening,
                emojiGuideSeen = nav.EmojiGuideSeen,
                symbols = run.Upload?.Symbols.Select(s => s.id).ToArray() ?? nav.Draft.ToArray(),
                comments = run.ReplyOrder.ToArray(),
                replies = run.ReplyOrder.Select(id => run.Result(id).face.id).ToArray(),
                page = nav.Page.ToString(),
                post = nav.Post?.id,
                selectedLetter = nav.Letter.id
            });
        }

        internal static bool TryDecode(string data, StageDefinition stage, out GameSession session, StageRun previous = null)
        {
            session = null;
            if (string.IsNullOrEmpty(data)) return false;
            StageSaveData save;
            try { save = JsonUtility.FromJson<StageSaveData>(data); }
            catch (ArgumentException) { return false; }
            if (save == null || save.saveVersion < MinimumVersion || save.saveVersion > FormatVersion ||
                save.stageId != stage.id || save.version != stage.version ||
                save.symbols == null || save.symbols.Length > StageDefinition.UploadLimit ||
                save.symbols.Any(id => stage.FindFace(id) == null) ||
                save.comments == null || save.replies == null || save.comments.Length != save.replies.Length ||
                save.comments.Length > stage.letters.Length) return false;

            var letter = stage.FindLetter(save.selectedLetter);
            if (letter == null) return false;
            var restored = new StageRun(stage, previous);
            if (save.saveVersion >= 7)
            {
                if (!PlayerName.Valid(save.playerNickname) || save.seenTutorials == null ||
                    save.seenTutorials.Any(string.IsNullOrWhiteSpace)) return false;
                restored.PlayerNickname = save.playerNickname;
                restored.FirstPlay = save.firstPlay;
                restored.SeenTutorials.UnionWith(save.seenTutorials);
            }
            if (!restored.RestoreWitnesses(save.witnessed, save.evening)) return false;
            // Campaign loads inherit history. Standalone slots can seed it before replaying this day.
            if (previous == null && save.recentFaces != null) restored.RestoreRecent(save.recentFaces);
            if (save.symbols.Any(id => !restored.Available(stage.FindFace(id)))) return false;
            var reader = new ReaderNavigation(letter) { EmojiGuideSeen = save.emojiGuideSeen };
            if (save.scraps == null || save.scraps.Length > restored.Scraps.Required) return false;
            foreach (var id in save.scraps)
            {
                var piece = stage.FindPiece(id, save.saveVersion < 6);
                if (piece == null || restored.AddScrap(piece.id) == Connection.Invalid) return false;
            }
            if (save.published)
            {
                if (!restored.PublishSymbols(save.symbols)) return false;
            }
            else
            {
                if (!restored.HasDraft && save.symbols.Length > 0) return false;
                reader.Draft.AddRange(save.symbols);
            }
            if (save.evening && !restored.OpenEvening()) return false;
            for (int i = 0; i < save.comments.Length; i++)
            {
                if (restored.Reply(save.comments[i], save.replies[i]) == Judgment.None) return false;
            }
            var page = restored.IsEvening ? Page.Letter : restored.HasDraft ? Page.Draft : Page.Feed;
            if (save.page == nameof(Page.Feed)) page = Page.Feed;
            if (save.page == nameof(Page.Published) && restored.Upload != null) page = Page.Published;
            if (save.page == nameof(Page.Post) && stage.FindPost(save.post) != null) page = Page.Post;
            reader.Navigate(page, page == Page.Post ? stage.FindPost(save.post) : null);
            session = new GameSession(restored, reader);
            return true;
        }
    }
}
