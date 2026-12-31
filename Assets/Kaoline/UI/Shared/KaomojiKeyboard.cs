using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal sealed class KaomojiKeyboard
    {
        readonly StageArt art;
        readonly StageRun run;
        readonly List<string> selection;
        readonly bool draft;
        readonly VisualElement grid, tabs;
        readonly ScrollView scroll;
        readonly Image big = new() { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
        readonly Dictionary<string, Button> cells = new();
        readonly MascotTooltip hint;
        internal event Action<Face> Picked;

        public KaomojiKeyboard(VisualElement panel, StageArt art, StageRun run,
            List<string> selection, bool draft)
        {
            this.art = art;
            this.run = run;
            this.selection = selection;
            this.draft = draft;
            var preview = panel.Q(className: "art-BigPreview") ?? Box("art-BigPreview");
            panel.Add(preview);
            preview.Add(big);
            tabs = Box("kaomoji-tabs");
            panel.Add(tabs);
            scroll = new ScrollView(ScrollViewMode.Vertical) { name = "option-scroll" };
            DraftView.StyleScroll(scroll);
            grid = Box(draft ? "draft-grid" : "reply-grid");
            grid.name = "options";
            scroll.Add(grid);
            panel.Add(scroll);
            hint = new MascotTooltip(panel, art, draft ? "draft-caption" : "reply-caption");
            scroll.verticalScroller.valueChanged += _ => ClearHint();

            foreach (var face in run.Stage.faces.Where(f => !f.emoji))
            {
                var cell = Control("", () =>
                {
                    if (Enabled(face)) Picked?.Invoke(face);
                }, draft ? "draft-cell" : "reply-cell", "face-" + face.id);
                cells.Add(face.id, cell);
                cell.userData = face;
                cell.Add(art.Picture("Words/" + face.words, "cell-image"));
                cell.Add(Text("미발견", "locked-caption"));
                void Hover()
                {
                    if (!Enabled(face)) return;
                    big.image = art.Load("Words/" + face.words);
                    hint.Show(cell, scroll, face.tone);
                }
                cell.RegisterCallback<PointerEnterEvent>(_ => Hover());
                cell.RegisterCallback<PointerLeaveEvent>(_ => ClearHint());
                cell.RegisterCallback<FocusInEvent>(_ => Hover());
                cell.RegisterCallback<FocusOutEvent>(_ => ClearHint());
            }

            void AddTab(string key, string label, FaceTab? category = null)
            {
                var button = Control(label, () => Show(key, category), "kaomoji-tab", "tab-" + key);
                button.style.backgroundImage = art.Load("Art/Samples/Sample_KaomojiTab_" + key);
                if (category == null) button.AddToClassList("word-tab");
                tabs.Add(button);
            }
            AddTab("All", "전체");
            AddTab("Recent", "최근 사용");
            AddTab("Smile", "", FaceTab.Smile);
            AddTab("Sad", "", FaceTab.Sad);
            AddTab("Sparkle", "", FaceTab.Sparkle);
            Show(run.Stage.day > 1 ? "Recent" : "All", null);
            void Discover(Message _, IReadOnlyList<Face> found) => Refresh();
            panel.RegisterCallback<AttachToPanelEvent>(_ => { run.Discovered += Discover; Refresh(); });
            panel.RegisterCallback<DetachFromPanelEvent>(_ => run.Discovered -= Discover);
            Refresh();
        }

        bool Enabled(Face face) => run.Available(face) && (!draft || selection.Count < StageDefinition.UploadLimit);

        void Show(string key, FaceTab? category)
        {
            ClearHint();
            foreach (var tab in tabs.Children()) tab.EnableInClassList("selected-tab", tab.name == "tab-" + key);
            grid.Clear();
            IEnumerable<string> ids = key == "Recent" ? run.RecentFaces :
                run.Stage.faces.Where(f => !f.emoji && (!category.HasValue || f.tab == category))
                    .OrderBy(f => f.sortOrder).Select(f => f.id);
            foreach (var id in ids)
                if (cells.TryGetValue(id, out var cell)) grid.Add(cell);
            if (key == "Recent" && grid.childCount == 0)
                grid.Add(Text("아직 사용한 카오모지가 없어요.\n전체 탭에서 골라 보세요.", "recent-empty"));
            scroll.scrollOffset = Vector2.zero;
        }

        internal void ClearHint()
        {
            hint.Hide();
            var face = selection.Count == 0 ? null : run.Stage.FindFace(selection[^1]);
            big.image = face == null || face.emoji ? null : art.Load("Words/" + face.words);
        }

        internal void Refresh()
        {
            ClearHint();
            foreach (var cell in cells.Values)
            {
                var face = (Face)cell.userData;
                cell.SetEnabled(Enabled(face));
                cell.EnableInClassList("face-locked", !run.Available(face));
                cell.EnableInClassList("chosen", selection.Contains(face.id));
            }
        }
    }

    internal sealed class MascotTooltip
    {
        readonly VisualElement panel, bubble;
        readonly Label label;

        internal MascotTooltip(VisualElement panel, StageArt art, string name)
        {
            this.panel = panel;
            bubble = Create(art, "", name);
            label = bubble.Q<Label>(name);
            Hide();
            panel.Add(bubble);
        }

        internal static VisualElement Create(StageArt art, string copy, string name)
        {
            var bubble = Box("mascot-bubble");
            bubble.pickingMode = PickingMode.Ignore;
            var background = Box("mascot-background");
            background.pickingMode = PickingMode.Ignore;
            background.StretchToParentSize();
            background.style.backgroundImage = art.Load("Art/Samples/Sample_MascotBubble");
            background.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            bubble.Add(background);
            var label = Text(copy, "mascot-text", name);
            label.pickingMode = PickingMode.Ignore;
            bubble.Add(label);
            bubble.Add(art.Picture("Art/Samples/Sample_MascotIcon", "mascot-icon"));
            return bubble;
        }

        internal void Hide() => bubble.style.display = DisplayStyle.None;

        internal void Show(Button cell, ScrollView scroll, string text)
        {
            var anchor = panel.WorldToLocal(cell.worldBound.center);
            var viewport = scroll.ChangeCoordinatesTo(panel, scroll.contentRect);
            label.text = text;
            bubble.style.left = Mathf.Clamp(anchor.x - 156, viewport.xMin, viewport.xMax - 312);
            bool below = anchor.y - 116 < viewport.yMin;
            bubble.EnableInClassList("below", below);
            bubble.Q(className: "mascot-background").style.scale = new Scale(new Vector3(1, below ? -1 : 1, 1));
            bubble.style.top = below ? anchor.y + 40 : anchor.y - 116;
            bubble.style.display = DisplayStyle.Flex;
            bubble.BringToFront();
        }
    }
}
