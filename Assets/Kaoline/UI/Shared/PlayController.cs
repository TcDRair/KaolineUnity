using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal abstract class PlayController
    {
        protected StageDefinition stage { get; private set; }
        protected readonly StageArt art = new();
        protected readonly FacePicker picker;
        protected readonly Overlay overlay;
        protected readonly VisualElement root;
        protected VisualElement workspace, reader, header;
        protected GameSession session;
        protected StageRun run => session?.Run;
        protected ReaderNavigation nav => session.Reader;
        protected TimelineView timeline;
        protected PostView posts;
        protected PlayRecord record;
        protected bool showingFeed;
        protected abstract string BuildId { get; }

        protected PlayController(VisualElement root, StageDefinition stage)
        {
            this.root = root;
            this.stage = stage;
            picker = new FacePicker(art);
            overlay = new Overlay(root);
        }

        protected void Begin(GameSession restored = null)
        {
            session = restored ?? new GameSession(stage);
            stage = session.Run.Stage;
            record = new PlayRecord(BuildId, stage.id);
            record.Add(restored == null ? "start" : "load", stage.rules);
        }

        protected bool PublishDraft()
        {
            if (!run.PublishSymbols(nav.Draft)) return false;
            record.Add("upload", $"{string.Join(",", nav.Draft)} {run.Followers}");
            nav.Draft.Clear();
            return true;
        }

        protected bool SubmitReply(Letter letter)
        {
            var choice = nav.ReplyTo(letter);
            if (choice.Count != 1) return false;
            var grade = run.Reply(letter.id, choice[0]);
            if (grade == Judgment.None) return false;

            record.Add("reply", $"{letter.id} {choice[0]} {grade} {run.Followers} {run.Suspicion}");
            nav.ClearReply(letter);
            return true;
        }

        protected VisualElement BuildReplyPicker(Letter letter, System.Action submit, bool editable) =>
            picker.Build(stage, false, nav.ReplyTo(letter), submit,
                id => record.Add("select", letter.id + " " + id), editable);

        protected string ProgressText() => $"팬 댓글 {run.Upload.Comments.Count}개 · 답장 {run.Answered}/{run.Upload.Comments.Count}";
    }
}
