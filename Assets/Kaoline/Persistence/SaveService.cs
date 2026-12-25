using System;
using System.Linq;
using UnityEngine;

namespace Kaoline
{
    internal static class SaveService
    {
        private const int FormatVersion = 1;
        // Keep both original P3 keys readable. New stages have independent continue slots.
        private const string LegacySlot = "Kaoline.P3.pudding";
        internal static string SlotFor(StageDefinition stage) =>
            stage.id == "pudding-pilot" ? LegacySlot : "Kaoline.stage." + stage.id;
        private static string CompletedSlot(StageDefinition stage) => LegacySlot + "." + stage.id;
        public static bool HasSave(StageDefinition stage) => PlayerPrefs.HasKey(SlotFor(stage));

        public static bool TryLoad(StageDefinition stage, out GameSession session) =>
            TryDecode(PlayerPrefs.GetString(SlotFor(stage)), stage, out session);

        public static StageRun Preview(StageDefinition stage, bool completed = false)
        {
            var key = completed ? CompletedSlot(stage) : SlotFor(stage);
            return TryDecode(PlayerPrefs.GetString(key), stage, out var session) ? session.Run : null;
        }

        public static bool TrySave(GameSession session)
        {
            var json = Encode(session);
            try
            {
                PlayerPrefs.SetString(SlotFor(session.Run.Stage), json);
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
                stageId = run.Stage.id,
                version = run.Stage.version,
                first = run.Scraps.First?.id,
                second = run.Scraps.State == ScrapState.Matched ? run.Scraps.Second.id : null,
                missed = run.Scraps.State == ScrapState.Miss ? run.Scraps.Second.id : null,
                published = run.Upload != null,
                evening = run.IsEvening,
                symbols = run.Upload?.Symbols.Select(s => s.id).ToArray() ?? nav.Draft.ToArray(),
                comments = run.ReplyOrder.ToArray(),
                replies = run.ReplyOrder.Select(id => run.Result(id).face.id).ToArray(),
                page = nav.Page.ToString(),
                post = nav.Post?.id,
                selectedLetter = nav.Letter.id
            });
        }

        internal static bool TryDecode(string data, StageDefinition stage, out GameSession session)
        {
            session = null;
            if (string.IsNullOrEmpty(data)) return false;
            StageSaveData save;
            try { save = JsonUtility.FromJson<StageSaveData>(data); }
            catch (ArgumentException) { return false; }
            if (save == null || save.saveVersion < 0 || save.saveVersion > FormatVersion ||
                save.stageId != stage.id || save.version != stage.version ||
                save.symbols == null || save.symbols.Length > StageDefinition.UploadLimit ||
                save.symbols.Any(id => stage.FindFace(id) == null) ||
                save.comments == null || save.replies == null || save.comments.Length != save.replies.Length ||
                save.comments.Length > stage.letters.Length) return false;

            var letter = stage.FindLetter(save.selectedLetter);
            if (letter == null) return false;
            var restored = new StageRun(stage);
            var reader = new ReaderNavigation(letter);
            if (!string.IsNullOrEmpty(save.first) && !restored.SelectFirst(save.first)) return false;
            if (!string.IsNullOrEmpty(save.second) && restored.AttachScrap(save.second) != Connection.Found)
                return false;
            if (!string.IsNullOrEmpty(save.missed) && restored.AttachScrap(save.missed) != Connection.Miss)
                return false;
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
            // Older saves only recorded the phase. Published daytime saves advance on load.
            var page = restored.Upload != null ? Page.Letter : restored.HasDraft ? Page.Draft : Page.Feed;
            if (save.page == nameof(Page.Feed) && !restored.CanOpenEvening) page = Page.Feed;
            if (save.page == nameof(Page.Published) && restored.IsEvening) page = Page.Published;
            if (save.page == nameof(Page.Post) && stage.FindPost(save.post) != null) page = Page.Post;
            reader.Navigate(page, page == Page.Post ? stage.FindPost(save.post) : null);
            if (restored.CanOpenEvening) restored.OpenEvening();
            session = new GameSession(restored, reader);
            return true;
        }
    }
}
