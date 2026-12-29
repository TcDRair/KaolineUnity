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
            for (var node = evt.target as VisualElement; node != null; node = node.parent)
                if (node.ClassListContains("post-cut-toggle") || node.ClassListContains("cut-highlight") ||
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
                active = active == row ? null : row;
                Update();
            }, "post-cut-toggle", "toggle-cut-" + post.id);
            toggle.Add(Box("scissors"));
            toggle.Add(Box("art-CutLine"));
            row.Insert(0, toggle);
            var targets = new List<(ScrapPiece piece, Image source, Button button)>();
            for (int i = 0; i < post.PieceCount; i++)
            {
                var piece = post.Piece(i);
                var source = ScrapCut.Source(row, piece);
                var button = row.Q<Button>("connect-" + piece.id);
                if (button == null)
                {
                    button = Control("", null, "scrap-target cut-overlay", "connect-" + piece.id);
                    var parent = source.parent is Button ? source.parent.parent : source.parent;
                    parent.Add(button);
                    button.StretchToParentSize();
                }
                ScrapCut.Bind(row, button, piece, art);
                button.clicked += () =>
                {
                    if (active != row || !Eligible(piece, source)) return;
                    Close();
                    pick(piece);
                };
                targets.Add((piece, source, button));
                source.RegisterCallback<GeometryChangedEvent>(_ => UpdateRow());
            }
            bool Eligible(ScrapPiece piece, Image source) => run.CanConnect && run.Scraps.CanAdd(piece)
                && source.panel != null && ScrapCut.InView(scroll, source);

            void UpdateRow()
            {
                bool any = false, allTaken = true;
                foreach (var (piece, source, button) in targets)
                {
                    bool eligible = Eligible(piece, source);
                    any |= eligible;
                    allTaken &= run.Scraps.Contains(piece);
                    bool lit = active == row && eligible;
                    button.SetEnabled(lit);
                    button.pickingMode = lit ? PickingMode.Position : PickingMode.Ignore;
                    button.EnableInClassList("cut-highlight", lit);
                    if (!lit) button.RemoveFromClassList("cut-hover");
                    source.Q("cut-preview").style.display = lit ? DisplayStyle.Flex : DisplayStyle.None;
                }
                if (!any && active == row) active = null;
                row.EnableInClassList("cut-mode", active == row);
                toggle.SetEnabled(any);
                toggle.EnableInClassList("scrapped", allTaken);
                toggle.Q(className: "scissors").style.visibility = allTaken ? Visibility.Hidden : Visibility.Visible;
            }
            updates.Add(UpdateRow);
            row.RegisterCallback<GeometryChangedEvent>(_ => UpdateRow());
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
