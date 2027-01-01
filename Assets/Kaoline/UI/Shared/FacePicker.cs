using System;
using System.Collections.Generic;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal sealed class FacePicker
    {
        private readonly StageArt art;
        public FacePicker(StageArt art) => this.art = art;

        public VisualElement Build(StageRun run, Letter letter, List<string> choice, VisualElement input,
            Action submit, Action<string> onPick, ReaderNavigation nav = null)
        {
            var side = Box("reply-pad");
            var keyboard = new KaomojiKeyboard(side, art, run, choice, false, nav);
            var progress = Box("reply-progress");
            foreach (var item in run.Upload.Comments)
            {
                bool answered = run.Result(item.id).grade != Judgment.None;
                progress.Add(Box(answered ? "art-BubbleDone" : item == letter ? "art-BubbleNow" : "art-BubbleLeft"));
            }
            side.Add(progress);
            var send = Control("", submit, "art-Send", "submit-face");
            side.Add(send);
            keyboard.Picked += Pick;

            void Pick(Face face)
            {
                choice.Clear();
                choice.Add(face.id);
                onPick(face.id);
                Refresh();
            }

            void Refresh()
            {
                keyboard.Refresh();
                var selected = choice.Count == 0 ? null : run.Stage.FindFace(choice[0]);
                input.Clear();
                if (selected != null) input.Add(art.Picture("Words/" + selected.words, "inline-face"));
                send.SetEnabled(selected != null);
            }
            Refresh();
            return side;
        }
    }
}
