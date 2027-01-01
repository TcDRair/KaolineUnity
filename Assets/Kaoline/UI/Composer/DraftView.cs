using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class DraftView
    {
        internal static void StyleScroll(ScrollView scroll)
        {
            scroll.verticalScroller.lowButton.style.display = DisplayStyle.None;
            scroll.verticalScroller.highButton.style.display = DisplayStyle.None;
            scroll.verticalScroller.slider.Q("unity-dragger").AddToClassList("art-ScrollThumb");
            SmoothScroll.Attach(scroll);
        }

        public static VisualElement Build(StageArt art, StageRun run, ReaderNavigation nav,
            Button photo, Action submit, Action<string> onPick)
        {
            var stage = run.Stage;
            var selected = nav.Draft;
            var panel = art.Panels.Content("DraftScreen");
            panel.name = "draft-panel";
            var card = panel.Q(className: "art-InputCard");
            panel.Add(card);
            card.Add(art.Picture("Media/" + stage.avatar, "draft-avatar"));
            var entry = new ScrollView(ScrollViewMode.Vertical) { name = "draft-entry" };
            var symbols = Box("draft-symbols");
            symbols.name = "symbols";
            StyleScroll(entry);
            entry.Add(symbols);
            card.Add(entry);
            card.Add(photo);
            var tools = Box("draft-tools");
            tools.Add(Box("art-PhotoIcon"));
            tools.Add(Box("art-SmileIcon"));
            tools.Add(Box("spacer"));
            var count = Text("", "draft-count", "draft-count");
            tools.Add(count);
            tools.Add(Box("art-CountRing"));
            card.Add(tools);
            card.Add(Control("", submit, "art-Send", "submit-face"));

            var keyboard = new KaomojiKeyboard(panel, art, run, selected, true, nav);
            var pad = panel.Q(className: "art-EmojiPad");
            panel.Add(pad);
            var emojis = Box("emoji-grid");
            pad.Add(emojis);
            var erase = Control("", null, "art-Erase", "undo-symbol");
            erase.clicked += () => Remove(selected.Count - 1);
            pad.Add(erase);
            keyboard.Picked += Pick;
            foreach (var face in stage.faces.Where(f => f.emoji && run.Listed(f)).OrderBy(f => f.sortOrder))
            {
                var cell = Control("", () => Pick(face), "emoji-cell", "face-" + face.id);
                cell.userData = face;
                cell.Add(art.Picture("Words/" + face.words, "cell-image"));
                cell.RegisterCallback<PointerEnterEvent>(_ => keyboard.ClearHint());
                cell.RegisterCallback<FocusInEvent>(_ => keyboard.ClearHint());
                emojis.Add(cell);
            }

            void Pick(Face face)
            {
                if (!run.Available(face) || selected.Count >= StageDefinition.UploadLimit) return;
                selected.Add(face.id);
                onPick(face.id);
                Refresh();
            }
            void Remove(int index)
            {
                if (index < 0) return;
                selected.RemoveAt(index);
                Refresh();
            }

            void OnKeyDown(KeyDownEvent evt)
            {
                if (evt.keyCode != KeyCode.Backspace || !panel.enabledInHierarchy || selected.Count == 0) return;
                if (evt.target is TextField || (evt.target is VisualElement target && target.GetFirstAncestorOfType<TextField>() != null)) return;
                var root = panel.panel?.visualTree;
                if (root == null) return;
                if (root.Q("dialog-overlay") != null || root.Q("debug-settings-layer") != null || root.Q(className: "tutorial-layer") != null) return;
                Remove(selected.Count - 1);
                evt.StopPropagation();
            }
            VisualElement subscribedTree = null;
            panel.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                subscribedTree = panel.panel?.visualTree;
                subscribedTree?.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            });
            panel.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                subscribedTree?.UnregisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
                subscribedTree = null;
            });

            void Refresh()
            {
                keyboard.Refresh();
                count.text = $"{selected.Count}/{StageDefinition.UploadLimit}";
                erase.SetEnabled(selected.Count > 0);
                symbols.Clear();
                for (int i = 0; i < selected.Count; i++)
                {
                    int index = i;
                    var face = stage.FindFace(selected[i]);
                    var remove = Control("", () => Remove(index), "draft-token", "remove-" + i);
                    remove.Add(art.Picture("Words/" + face.words, "token-image"));
                    remove.style.width = face.emoji ? 36 : 86;
                    symbols.Add(remove);
                }
                var cursor = Box("draft-cursor");
                symbols.Add(cursor);
                cursor.schedule.Execute(() => entry.ScrollTo(cursor));
                foreach (var cell in emojis.Children())
                {
                    var face = (Face)cell.userData;
                    cell.EnableInClassList("chosen", selected.Contains(face.id));
                    cell.SetEnabled(run.Available(face) && selected.Count < StageDefinition.UploadLimit);
                }
            }
            Refresh();
            if (run.IsPreview && run.ShowGuide && !nav.EmojiGuideSeen && run.Upload == null)
                TutorialGuide.Emoji(panel, pad, run, nav);
            return panel;
        }
    }
}
