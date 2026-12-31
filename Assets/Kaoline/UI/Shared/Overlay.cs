using static Kaoline.Ui;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    internal sealed class Overlay
    {
        internal PanelBank Panels = new();
        internal SoundController Sound;
        private readonly VisualElement root;
        private VisualElement overlay;
        private VisualElement previousFocus;
        private bool escapeCloses;

        public Overlay(VisualElement root)
        {
            this.root = root;
            root.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Escape && overlay != null && escapeCloses)
                {
                    Close();
                    evt.StopPropagation();
                }
            }, TrickleDown.TrickleDown);
        }

        public void Show(VisualElement dialog, VisualElement focus, bool allowEscape = true)
        {
            escapeCloses = allowEscape;
            previousFocus = root.panel.focusController.focusedElement as VisualElement;
            root.ElementAt(0).SetEnabled(false);
            root.ElementAt(0).AddToClassList("modal-dim");
            overlay = Box("overlay");
            overlay.name = "dialog-overlay";
            overlay.RegisterCallback<NavigationMoveEvent>(evt =>
            {
                if (evt.target is SliderInt || evt.target is TextField ||
                    (evt.target as VisualElement)?.GetFirstAncestorOfType<TextField>() != null) return;
                var buttons = dialog.Query<Button>().ToList();
                if (buttons.Count < 2)
                    return;
                int current = buttons.IndexOf(root.panel.focusController.focusedElement as Button);
                bool previous = evt.direction == NavigationMoveEvent.Direction.Up ||
                    evt.direction == NavigationMoveEvent.Direction.Left;
                buttons[(current + (previous ? buttons.Count - 1 : 1)) % buttons.Count].Focus();
                evt.StopPropagation();
            }, TrickleDown.TrickleDown);
            overlay.Add(dialog);
            root.Add(overlay);
            Sound?.Play(Sfx.WindowOpen);
            focus.Focus();
        }

        public void Close() => Close(restoreFocus: true);

        public void Close(bool restoreFocus)
        {
            if (overlay == null)
                return;
            Sound?.StopCancelableSfx();
            Sound?.Play(Sfx.WindowClose);
            overlay.RemoveFromHierarchy();
            overlay = null;
            root.ElementAt(0).RemoveFromClassList("modal-dim");
            root.ElementAt(0).SetEnabled(true);
            if (restoreFocus) previousFocus?.Focus();
            previousFocus = null;
        }
    }
}
