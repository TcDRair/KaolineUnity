using System;
using System.Collections.Generic;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal sealed class FacePicker
    {
        private readonly VisualTreeAsset template = UnityEngine.Resources.Load<VisualTreeAsset>("Kaoline/FacePicker");
        private readonly StageArt art;

        public FacePicker(StageArt art) => this.art = art;

        public VisualElement Build(PuddingStage stage, bool upload, List<string> selected,
            Action submit, Action skip = null)
        {
            var compose = template.Instantiate().Q("compose");
            bool multiple = upload && stage.IsPilot;
            var title = compose.Q<Label>("picker-title");
            var preview = compose.Q("symbols");
            var grid = compose.Q("options");
            grid.Clear();
            var meaning = compose.Q<Label>("meaning");
            var send = compose.Q<Button>("submit-face");
            send.text = upload ? "공개 업로드" : "공개 답장 보내기";
            send.clicked += submit;
            var actions = compose.Q("actions");
            if (skip != null)
                actions.Insert(0, Control("건너뛰기", skip, "quiet", "skip-letter"));
            Button undo = null;
            undo = Control("하나 지우기", () =>
            {
                if (selected.Count == 0) return;
                selected.RemoveAt(selected.Count - 1);
                Refresh();
            }, "quiet", "undo-symbol");
            if (multiple)
                actions.Insert(0, undo);

            void Refresh()
            {
                send.SetEnabled(multiple || selected.Count > 0);
                undo.SetEnabled(selected.Count > 0);
                preview.Clear();
                if (multiple)
                {
                    title.text = $"기호 조합   {selected.Count} / {stage.UploadLimit}";
                    foreach (string id in selected)
                        preview.Add(art.Picture("Words/" + stage.FindFace(id).words, "symbol"));
                }
                foreach (var child in grid.Children())
                {
                    child.EnableInClassList("chosen", selected.Contains((string)child.userData));
                    child.SetEnabled(!multiple || selected.Count < stage.UploadLimit);
                }
                meaning.text = selected.Count > 0 ? stage.FindFace(selected[selected.Count - 1]).tone :
                    multiple ? "기호 없이도 업로드할 수 있어요." : "기호를 가리키면 뜻을 볼 수 있어요.";
            }

            foreach (var face in stage.faces)
            {
                if (!upload && face.emoji) continue;
                var button = Control("", () =>
                {
                    if (!multiple) selected.Clear();
                    if (selected.Count < stage.UploadLimit) selected.Add(face.id);
                    Refresh();
                }, "face", "face-" + face.id);
                button.userData = face.id;
                button.tooltip = face.tone;
                button.RegisterCallback<PointerEnterEvent>(_ => meaning.text = face.tone);
                button.RegisterCallback<FocusInEvent>(_ => meaning.text = face.tone);
                button.Add(art.Picture("Words/" + face.words, "face-words"));
                grid.Add(button);
            }
            Refresh();
            return compose;
        }
    }
}
