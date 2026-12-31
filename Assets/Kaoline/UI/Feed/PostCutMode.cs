using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    // One active post per timeline. Keep the photo button underneath the cut target for normal zoom.
    internal sealed class PostCutMode
    {
        private readonly ScrollView scroll;
        private readonly StageRun run;
        private readonly StageArt art;
        private readonly Action<ScrapPiece> pick;
        private readonly List<Action> updates = new();
        private VisualElement active;

        internal PostCutMode(ScrollView scroll, StageRun run, StageArt art, Action<ScrapPiece> pick)
        {
            this.scroll = scroll;
            this.run = run;
            this.art = art;
            this.pick = pick;
            scroll.verticalScroller.valueChanged += _ => Update();
            scroll.contentViewport.RegisterCallback<GeometryChangedEvent>(_ => Update());
            scroll.RegisterCallback<AttachToPanelEvent>(e =>
            {
                e.destinationPanel.visualTree.RegisterCallback<PointerDownEvent>(Outside, TrickleDown.TrickleDown);
                e.destinationPanel.visualTree.RegisterCallback<NavigationCancelEvent>(Cancel, TrickleDown.TrickleDown);
                e.destinationPanel.visualTree.RegisterCallback<NavigationSubmitEvent>(Outside, TrickleDown.TrickleDown);
                e.destinationPanel.visualTree.RegisterCallback<KeyDownEvent>(Escape, TrickleDown.TrickleDown);
            });
            scroll.RegisterCallback<DetachFromPanelEvent>(e =>
            {
                e.originPanel.visualTree.UnregisterCallback<PointerDownEvent>(Outside, TrickleDown.TrickleDown);
                e.originPanel.visualTree.UnregisterCallback<NavigationCancelEvent>(Cancel, TrickleDown.TrickleDown);
                e.originPanel.visualTree.UnregisterCallback<NavigationSubmitEvent>(Outside, TrickleDown.TrickleDown);
                e.originPanel.visualTree.UnregisterCallback<KeyDownEvent>(Escape, TrickleDown.TrickleDown);
                Close();
            });
        }

        private void Outside(EventBase evt)
        {
            if (active == null) return;
            if (scroll.panel.visualTree.Q("lesson-doll") != null) return;
            for (var node = evt.target as VisualElement; node != null; node = node.parent)
                if (node.ClassListContains("post-cut-toggle") || node.ClassListContains("cut-highlight") ||
                    node.ClassListContains("cut-mismatch") ||
                    node.name == "debug-settings-layer" || node == scroll.verticalScroller) return;
            Close();
        }

        private void Escape(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.Escape) Cancel(evt);
        }

        private void Cancel(EventBase evt)
        {
            if (active == null) return;
            if (scroll.panel.visualTree.Q("lesson-doll") != null) return;
            Close();
            evt.StopPropagation();
        }

        private void Update()
        {
            foreach (var update in updates) update();
        }

        internal void Close()
        {
            if (active == null) return;
            active = null;
            Update();
        }

        internal void Bind(VisualElement row, Post post)
        {
            var toggle = Control("", () =>
            {
                row.panel?.visualTree.Q("discover-outline")?.RemoveFromHierarchy();
                active = active == row ? null : row;
                Update();
            }, "post-cut-toggle", "toggle-cut-" + post.id);
            toggle.Add(Box("art-CutLine"));
            toggle.Add(Box("scissors"));
            row.Add(toggle);
            var author = row.Q("author");
            void FitLine()
            {
                float end = author.ChangeCoordinatesTo(row, author.contentRect).xMax;
                float left = Mathf.Clamp(Mathf.Ceil(end) + 12, 206, 394);
                toggle.style.left = left;
                toggle.style.width = 438 - left;
            }
            author.RegisterCallback<GeometryChangedEvent>(_ => FitLine());
            var targets = new List<(ScrapPiece piece, Image source, Button button)>();
            // A mismatched target can give pointer feedback, but must never accept a submit.
            row.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0 || active != row) return;
                foreach (var (piece, source, button) in targets)
                {
                    if (evt.target != button || !button.ClassListContains("cut-mismatch") ||
                        !Available(piece, source)) continue;
                    evt.StopPropagation();
                    Close();
                    pick(piece);
                    return;
                }
            }, TrickleDown.TrickleDown);
            for (int i = 0; i < post.PieceCount; i++)
            {
                var piece = post.Piece(i);
                var source = ScrapCut.Source(row, piece);
                var button = row.Q<Button>("connect-" + piece.id);
                if (button == null)
                {
                    button = piece.Kind == ScrapKind.Image ? new ScrapCut.PhotoButton() : new Button();
                    button.name = "connect-" + piece.id;
                    AddClasses(button, "control scrap-target cut-overlay");
                    var parent = source.parent is Button ? source.parent.parent : source.parent;
                    parent.Add(button);
                    button.StretchToParentSize();
                }
                ScrapCut.Bind(row, button, piece, art);
                button.clicked += () =>
                {
                    if (active != row || !Available(piece, source) || !run.Scraps.CanAdd(piece)) return;
                    Close();
                    pick(piece);
                };
                targets.Add((piece, source, button));
                source.RegisterCallback<GeometryChangedEvent>(_ => UpdateRow());
            }
            bool Available(ScrapPiece piece, Image source) => run.CanConnect && !run.Scraps.Contains(piece)
                && run.Scraps.Items.Count < run.Scraps.Required
                && source.panel != null && ScrapCut.InView(scroll, source);

            void UpdateRow()
            {
                // Mixed posts still demonstrate the wrong-slot bounce. A post with
                // nothing left for any free slot must not expose an invisible target.
                bool fits = targets.Exists(t => !run.Scraps.Contains(t.piece) && run.Scraps.CanAdd(t.piece));
                bool any = false, allTaken = true;
                foreach (var (piece, source, button) in targets)
                {
                    bool available = fits && Available(piece, source);
                    any |= available;
                    allTaken &= run.Scraps.Contains(piece);
                    bool selectable = active == row && available;
                    bool lit = selectable && run.Scraps.CanAdd(piece);
                    button.SetEnabled(lit);
                    button.pickingMode = selectable ? PickingMode.Position : PickingMode.Ignore;
                    button.EnableInClassList("cut-mismatch", selectable && !lit);
                    button.EnableInClassList("cut-highlight", lit);
                    if (!lit) button.RemoveFromClassList("cut-hover");
                    source.Q("cut-preview").style.display = lit ? DisplayStyle.Flex : DisplayStyle.None;
                }
                if (!any && active == row) active = null;
                row.EnableInClassList("cut-mode", active == row);
                toggle.SetEnabled(any);
                // Fully cut posts retain the decorative perforation from the mockup.
                toggle.style.visibility = fits || allTaken ? Visibility.Visible : Visibility.Hidden;
                toggle.EnableInClassList("scrapped", allTaken);
                toggle.Q(className: "scissors").style.visibility = fits ? Visibility.Visible : Visibility.Hidden;
            }
            updates.Add(UpdateRow);
            row.RegisterCallback<GeometryChangedEvent>(_ => { FitLine(); UpdateRow(); });
            UpdateRow();
        }

        internal void Refresh()
        {
            active = null;
            foreach (var post in run.Stage.posts)
            {
                var row = scroll.Q("post-" + post.id);
                if (row == null) continue;
                for (int i = 0; i < post.PieceCount; i++)
                {
                    var piece = post.Piece(i);
                    ScrapCut.ShowHole(row, piece, run.Scraps.Contains(piece));
                }
            }
            Update();
        }
    }
}
