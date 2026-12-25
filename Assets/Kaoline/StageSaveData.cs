using System;
using System.Linq;
using UnityEngine;

namespace Kaoline
{
    // Store player decisions in submission order. Replay the rules instead of trusting saved totals.
    [Serializable]
    internal sealed class StageSaveData
    {
        public string stageId, version, first, second, missed, selectedLetter, page, post;
        public bool published, evening;
        public string[] symbols, comments, replies;

        internal static string Encode(StageRun run, ReaderNavigation nav, Post anchor, Post attached = null)
        {
            return JsonUtility.ToJson(new StageSaveData
            {
                stageId = run.Stage.id,
                version = run.Stage.version,
                first = run.DraftFirst?.id ?? anchor?.id,
                second = run.DraftSecond?.id,
                missed = attached?.id,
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

        internal static bool TryLoad(string data, StageDefinition stage, out StageRun run,
            out ReaderNavigation nav, out Post anchor)
        {
            run = null;
            nav = null;
            anchor = null;
            if (string.IsNullOrEmpty(data)) return false;
            StageSaveData save;
            try { save = JsonUtility.FromJson<StageSaveData>(data); }
            catch (ArgumentException) { return false; }
            if (save == null || save.stageId != stage.id || save.version != stage.version ||
                save.symbols == null || save.symbols.Length > StageDefinition.UploadLimit ||
                save.symbols.Any(id => stage.FindFace(id) == null) ||
                save.comments == null || save.replies == null || save.comments.Length != save.replies.Length ||
                save.comments.Length > stage.letters.Length) return false;

            var letter = stage.FindLetter(save.selectedLetter);
            if (letter == null) return false;
            var restored = new StageRun(stage);
            var reader = new ReaderNavigation(letter);
            if (!string.IsNullOrEmpty(save.second))
            {
                if (restored.Connect(save.first, save.second) != Connection.Found) return false;
            }
            else if (!string.IsNullOrEmpty(save.first) && stage.FindPost(save.first) == null) return false;
            if (!string.IsNullOrEmpty(save.missed))
            {
                if (restored.HasDraft || restored.Connect(save.first, save.missed) != Connection.Miss) return false;
                reader.MissedPost = stage.FindPost(save.missed);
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
            // Older saves only recorded the phase. Published daytime saves advance on load.
            var page = restored.Upload != null ? Page.Letter : restored.HasDraft ? Page.Draft : Page.Feed;
            if (save.page == nameof(Page.Feed) && !restored.CanOpenEvening) page = Page.Feed;
            if (save.page == nameof(Page.Published) && restored.IsEvening) page = Page.Published;
            if (save.page == nameof(Page.Post) && stage.FindPost(save.post) != null) page = Page.Post;
            reader.Navigate(page, page == Page.Post ? stage.FindPost(save.post) : null);
            run = restored;
            nav = reader;
            anchor = restored.DraftFirst == null ? stage.FindPost(save.first) : null;
            return true;
        }
    }
}
