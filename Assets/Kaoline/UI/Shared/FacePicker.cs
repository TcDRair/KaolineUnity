using System;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal sealed class FacePicker
    {
        private readonly StageArt art;
        public FacePicker(StageArt art) => this.art = art;

        internal static void ShowHint(VisualElement panel, Button cell, Face face, Label hint)
        {
            if (string.IsNullOrEmpty(face.tone)) return;
            hint.text = face.tone;
            var size = hint.MeasureTextSize(face.tone, 0, VisualElement.MeasureMode.Undefined,
                0, VisualElement.MeasureMode.Undefined);
            float width = Mathf.Min(panel.layout.width, Mathf.Ceil(size.x) + 32);
            var anchor = panel.WorldToLocal(cell.worldBound.center);
            hint.style.width = width;
            hint.style.left = Mathf.Clamp(anchor.x - width / 2, 0, panel.layout.width - width);
            hint.style.top = Mathf.Clamp(anchor.y - 76, 0, panel.layout.height - 42);
            hint.style.display = DisplayStyle.Flex;
        }

        public VisualElement Build(StageRun run, Letter letter, List<string> choice, VisualElement input,
            Action submit, Action<string> onPick)
        {
            var side = Box("reply-pad");
            var preview = Box("art-BigPreview");
            var big = new Image { scaleMode = UnityEngine.ScaleMode.ScaleToFit };
            preview.Add(big);
            side.Add(preview);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "option-scroll" };
            DraftView.StyleScroll(scroll);
            var grid = Box("reply-grid");
            grid.name = "options";
            scroll.Add(grid);
            side.Add(scroll);
            var progress = Box("reply-progress");
            foreach (var item in run.Upload.Comments)
            {
                bool answered = run.Result(item.id).grade != Judgment.None;
                progress.Add(Box(answered ? "art-BubbleDone" : item == letter ? "art-BubbleNow" : "art-BubbleLeft"));
            }
            side.Add(progress);
            var send = Control("", submit, "art-Send", "submit-face");
            side.Add(send);

            var hint = Text("", "draft-caption", "reply-caption");
            hint.pickingMode = PickingMode.Ignore;
            side.Add(hint);
            void ClearHint()
            {
                hint.style.display = DisplayStyle.None;
                Preview(Selected());
            }
            void Preview(Face face) => big.image = face == null ? null : art.Load("Words/" + face.words);
            Face Selected() => choice.Count == 0 ? null : run.Stage.FindFace(choice[0]);
            void Refresh()
            {
                var selected = Selected();
                Preview(selected);
                input.Clear();
                if (selected != null) input.Add(art.Picture("Words/" + selected.words, "inline-face"));
                send.SetEnabled(selected != null);
                foreach (var child in grid.Children()) child.EnableInClassList("chosen", child.userData == selected);
            }

            foreach (var face in run.Stage.faces)
            {
                if (face.emoji || !run.Listed(face)) continue;
                var cell = Control("", () =>
                {
                    if (!run.Available(face)) return;
                    choice.Clear();
                    choice.Add(face.id);
                    onPick(face.id);
                    Refresh();
                }, "reply-cell", "face-" + face.id);
                cell.userData = face;
                cell.SetEnabled(run.Available(face));
                cell.EnableInClassList("face-locked", !run.Available(face));
                void Hover()
                {
                    Preview(face);
                    ShowHint(side, cell, face, hint);
                }
                cell.Add(art.Picture("Words/" + face.words, "cell-image"));
                if (!run.Available(face)) cell.Add(Text("미발견", "locked-caption"));
                cell.RegisterCallback<PointerEnterEvent>(_ => Hover());
                cell.RegisterCallback<PointerLeaveEvent>(_ => ClearHint());
                cell.RegisterCallback<FocusInEvent>(_ => Hover());
                cell.RegisterCallback<FocusOutEvent>(_ => ClearHint());
                grid.Add(cell);
            }
            ClearHint();
            Refresh();
            return side;
        }
    }
}
