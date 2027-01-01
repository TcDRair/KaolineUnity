using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    // All bounds are in the 1440 x 1080 desktop's local coordinates, above the taskbar.
    internal sealed class DesktopWindows
    {
        private readonly VisualElement area, app, grip, surveillance;
        private static readonly (string name, int threshold)[] Watches =
        {
            ("watch-alert-1", 50), ("watch-eye-1", 50), ("watch-alert-2", 60),
            ("watch-alert-3", 65), ("watch-eye-2", 70), ("watch-alert-4", 75),
            ("watch-alert-5", 85), ("watch-alert-6", 92)
        };
        // Preserve inline UI Builder overrides as well as stylesheet-driven defaults.
        private readonly System.Collections.Generic.Dictionary<VisualElement, System.Action> restore = new();
        private int mode;
        private float puzzleHeight;
        private readonly VisualElement editor;
        internal event System.Action Changed;

        public DesktopWindows(VisualElement frame, int slotCount)
        {
            area = frame.Q("layer-mid-windows");
            area.userData = this;
            surveillance = frame.Q("layer-front-surveillance");
            Register(frame.Q("note"), true);
            foreach (var item in surveillance.Children()) Register(item, true);
            app = frame.Q("app");
            editor = frame.Q("editor");
            grip = app.Q("resize");
            grip.tooltip = "드래그하여 창 크기 조절";
            foreach (var window in area.Children())
                if (window.ClassListContains("pixel-window")) Register(window);
            Configure(slotCount);
        }

        internal void Configure(int slotCount)
        {
            mode = 0;
            editor.RemoveFromClassList("replies");
            var puzzle = area.Q("puzzle");
            puzzle.EnableInClassList("triple", slotCount >= 3);
            puzzleHeight = slotCount == 1 ? 316 : Mathf.Min(800, 606 + 120 * (slotCount - 2));

            // Restore the initial position without losing the size of the current stage.
            Reset();

        }

        public void Reset()
        {
            foreach (var window in area.Children())
            {
                if (restore.TryGetValue(window, out var reset)) reset();
                window.style.display = DisplayStyle.Flex;
            }
            area.Q("puzzle").style.height = puzzleHeight;
            Restore(area.Q("puzzle"));
            foreach (var entry in restore)
                if (entry.Key.parent != area) entry.Value();
            editor.style.display = mode == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            if (mode != 0) Restore(editor);
            Show(mode == 1, mode == 2);
        }

        public void Show(bool draft, bool replies)
        {
            int next = draft ? 1 : replies ? 2 : 0;
            if (next != mode && next != 0)
            {
                if (editor.ClassListContains("replies") != replies) restore[editor]();
                editor.EnableInClassList("replies", replies);
                Restore(editor);
            }
            if (next == 0)
            {
                editor.style.display = DisplayStyle.None;
                if (mode != 0) app.style.display = DisplayStyle.Flex;
            }
            else
            {
                app.style.display = DisplayStyle.None;
                area.Q("puzzle").style.display = DisplayStyle.None;
            }
            mode = next;
            UpdateFocus(area);
        }

        private static void UpdateFocus(VisualElement area)
        {
            if (area == null) return;
            VisualElement top = null;
            foreach (var item in area.Children())
            {
                item.RemoveFromClassList("front");
                if (item.ClassListContains("pixel-window") && item.style.display.value != DisplayStyle.None) top = item;
            }
            top?.AddToClassList("front");
            (area.userData as DesktopWindows)?.Changed?.Invoke();
        }

        public static void Hide(VisualElement window)
        {
            window.style.display = DisplayStyle.None;
            UpdateFocus(window.parent);
        }

        public static void Restore(VisualElement window)
        {
            window.style.display = DisplayStyle.Flex;
            Raise(window);
        }

        public static void Raise(VisualElement window)
        {
            window.BringToFront();
            UpdateFocus(window.parent);
        }

        public void SetSuspicion(int value)
        {
            foreach (var (name, threshold) in Watches)
                surveillance.Q(name).style.display = value >= threshold ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static void Place(VisualElement window, Rect rect)
        {
            window.style.left = Mathf.Round(rect.x / 2) * 2;
            window.style.top = Mathf.Round(rect.y / 2) * 2;
            window.style.width = rect.width;
            window.style.height = rect.height;
        }

        private void Register(VisualElement window, bool decoration = false)
        {
            var initial = (window.style.left, window.style.top, window.style.width, window.style.height);
            restore.Add(window, () =>
                (window.style.left, window.style.top, window.style.width, window.style.height) = initial);
            int pointer = -1;
            Vector2 start = default;
            Rect original = default;
            bool resize = false;
            window.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0 || pointer >= 0 || !window.enabledInHierarchy) return;
                if (decoration) window.BringToFront();
                else Raise(window);
                var target = evt.target as VisualElement;
                resize = target == grip;
                if (!resize && !decoration)
                {
                    while (target != null && target != window && !target.ClassListContains("window-bar"))
                    {
                        if (target is Button) return;
                        target = target.parent;
                    }
                    if (target == null || target == window) return;
                }
                pointer = evt.pointerId;
                start = area.WorldToLocal(evt.position);
                var bounds = window.resolvedStyle;
                original = new Rect(bounds.left, bounds.top, bounds.width, bounds.height);
                window.CapturePointer(pointer);
                evt.StopPropagation();
            }, TrickleDown.TrickleDown);
            window.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (evt.pointerId != pointer || !window.enabledInHierarchy) return;
                var delta = area.WorldToLocal(evt.position) - start;
                delta = new Vector2(Mathf.Round(delta.x / 2) * 2, Mathf.Round(delta.y / 2) * 2);
                var size = area.contentRect.size;
                var rect = original;
                if (resize)
                {
                    rect.width = Mathf.Clamp(rect.width + delta.x, 600, size.x - rect.x);
                    rect.height = Mathf.Clamp(rect.height + delta.y, 540, size.y - rect.y);
                }
                else
                {
                    rect.x = Mathf.Clamp(rect.x + delta.x, 0, size.x - rect.width);
                    rect.y = Mathf.Clamp(rect.y + delta.y, 0, size.y - rect.height);
                }
                Place(window, rect);
                evt.StopPropagation();
            });
            void End(int id)
            {
                if (id != pointer) return;
                pointer = -1;
                if (window.HasPointerCapture(id)) window.ReleasePointer(id);
            }
            window.RegisterCallback<PointerUpEvent>(evt => End(evt.pointerId));
            window.RegisterCallback<PointerCancelEvent>(evt => End(evt.pointerId));
            window.RegisterCallback<PointerCaptureOutEvent>(evt => End(evt.pointerId));
        }
    }
}
