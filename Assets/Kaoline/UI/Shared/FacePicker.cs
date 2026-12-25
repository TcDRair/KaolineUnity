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

        public VisualElement Build(StageDefinition stage, bool upload, List<string> selected,
            Action submit, Action<string> onPick, bool editable = false)
        {
            var compose = template.Instantiate().Q("compose");
            var title = compose.Q<Label>("picker-title");
            var preview = compose.Q("symbols");
            var grid = compose.Q("options");
            grid.Clear();
            var hint = compose.Q<Label>("preview-tone");
            var meaning = compose.Q<Label>("meaning");
            var send = compose.Q<Button>("submit-face");
            send.text = upload ? "공개 업로드" : "공개 답장 보내기";
            send.clicked += submit;
            var actions = compose.Q("actions");
            Button undo = null;
            undo = Control("하나 지우기", () =>
            {
                if (selected.Count == 0) return;
                selected.RemoveAt(selected.Count - 1);
                Refresh(selected.Count);
            }, "quiet", "undo-symbol");
            if (upload)
                actions.Insert(1, undo);

            void Refresh(int firstChanged = 0)
            {
                send.SetEnabled(upload || selected.Count > 0);
                undo.SetEnabled(selected.Count > 0);
                // Only the changed suffix needs new buttons and index-based removal callbacks.
                while (preview.childCount > firstChanged)
                    preview.RemoveAt(preview.childCount - 1);
                if (!upload && editable)
                {
                    if (selected.Count > 0)
                        preview.Add(art.Picture("Words/" + stage.FindFace(selected[0]).words, "reply-preview"));
                    meaning.text = selected.Count == 0 ? "답글 게시하기" : "";
                }
                if (upload)
                {
                    title.text = $"기호 조합   {selected.Count} / {StageDefinition.UploadLimit}";
                    for (int i = firstChanged; i < selected.Count; i++)
                    {
                        var face = stage.FindFace(selected[i]);
                        var image = art.Picture("Words/" + face.words, "symbol");
                        if (!editable) { preview.Add(image); continue; }
                        int index = i;
                        var remove = Control("", () =>
                        {
                            selected.RemoveAt(index);
                            Refresh(index);
                            if (preview.childCount > 0) preview.ElementAt(Math.Min(index, preview.childCount - 1)).Focus();
                            else grid.ElementAt(0).Focus();
                        }, "remove-symbol", "remove-" + index);
                        remove.tooltip = face.tone + " 지우기";
                        remove.Add(image);
                        preview.Add(remove);
                    }
                }
                foreach (var child in grid.Children())
                {
                    child.EnableInClassList("chosen", selected.Contains((string)child.userData));
                    child.SetEnabled(!upload || selected.Count < StageDefinition.UploadLimit);
                }
                hint.text = "";
                if (upload || !editable) meaning.text = selected.Count > 0
                    ? (upload ? "마지막 기호 · " : "보낼 답장 · ") + stage.FindFace(selected[selected.Count - 1]).tone
                    : upload ? "기호 없이도 올릴 수 있어요" : "답장할 기호를 골라주세요";
            }

            foreach (var face in stage.faces)
            {
                if (!upload && face.emoji) continue;
                var button = Control("", () =>
                {
                    if (!upload) selected.Clear();
                    if (selected.Count >= StageDefinition.UploadLimit) return;
                    // Reusing preview buttons must not leave a previous deletion target focused.
                    if (upload && preview.panel?.focusController.focusedElement is VisualElement focused &&
                        preview.Contains(focused)) focused.Blur();
                    selected.Add(face.id);
                    onPick(face.id);
                    Refresh(selected.Count - 1);
                }, "face", "face-" + face.id);
                button.userData = face.id;
                button.tooltip = face.tone;
                string previewText = "미리보기 · " + face.tone;
                void ClearHint()
                {
                    if (hint.text == previewText) hint.text = "";
                }
                button.RegisterCallback<PointerEnterEvent>(_ => hint.text = previewText);
                button.RegisterCallback<PointerLeaveEvent>(_ => ClearHint());
                button.RegisterCallback<FocusInEvent>(_ => hint.text = previewText);
                button.RegisterCallback<FocusOutEvent>(_ => ClearHint());
                button.Add(art.Picture("Words/" + face.words, "face-words"));
                grid.Add(button);
            }
            Refresh();
            return compose;
        }
    }
}
