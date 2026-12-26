using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    // All bounds are in the 1440 x 1080 desktop's local coordinates, above the taskbar.
    internal sealed class DesktopWindows
    {
        private readonly VisualElement frame, area, app, grip;
        private readonly Rect[] positions = new Rect[3];
        private int mode;
        private bool expanded;
        private readonly int slotCount;
        private readonly VisualElement editor;
        private bool Maximized => expanded;

        public DesktopWindows(VisualElement frame, int slotCount)
        {
            this.frame = frame;
            this.slotCount = slotCount;
            area = frame.Q(className: "desktop-body");
            app = frame.Q("app");
            editor = frame.Q("editor");
            grip = app.Q("resize");
            grip.tooltip = "드래그하여 창 크기 조절";
            foreach (var window in area.Children()) Register(window);
            Reset();
        }

        public void Reset()
        {
            expanded = false;
            Place(area.Q("profile"), new Rect(18, 118, 274, 393));
            Place(area.Q("status"), new Rect(18, 524, 274, 365));
            foreach (var window in area.Children()) window.style.display = DisplayStyle.Flex;
            // Match the title, guide and progress bar plus up to three 174px slots with 8px margins.
            const int puzzleChrome = 178, slotHeight = 190;
            // Fractional panel scales round both slot margins and the guide to device pixels.
            const int roundingAllowance = 10;
            Place(area.Q("puzzle"), new Rect(1130, 131, 292, puzzleChrome + roundingAllowance + slotHeight * Mathf.Min(slotCount, 3)));
            positions[0] = new Rect(308, 19, 806, 979);
            positions[1] = positions[2] = new Rect(308, 19, 1114, 979);
            Place(editor, positions[mode == 2 ? 2 : 1]);
            area.Q("puzzle").BringToFront();
            Apply();
        }

        public void Show(bool draft, bool replies)
        {
            int next = draft ? 1 : replies ? 2 : 0;
            if (next != mode && next != 0)
            {
                Place(editor, positions[next]);
                Restore(editor);
            }
            if (next == 0) editor.style.display = DisplayStyle.None;
            mode = next;
        }

        public static void Restore(VisualElement window)
        {
            window.style.display = DisplayStyle.Flex;
            window.BringToFront();
        }

        public void ToggleSize()
        {
            expanded = !expanded;
            app.BringToFront();
            Apply();
        }

        private void Apply()
        {
            frame.EnableInClassList("maximized", Maximized);
            grip.style.display = !expanded ? DisplayStyle.Flex : DisplayStyle.None;
            Place(app, Maximized ? new Rect(0, 0, 1440, 1016) : positions[0]);
        }

        private static void Place(VisualElement window, Rect rect)
        {
            window.style.left = rect.x;
            window.style.top = rect.y;
            window.style.width = rect.width;
            window.style.height = rect.height;
        }

        private void Register(VisualElement window)
        {
            int pointer = -1;
            Vector2 start = default;
            Rect original = default;
            bool resize = false;
            window.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0 || pointer >= 0 || !window.enabledInHierarchy) return;
                window.BringToFront();
                if (window == app && Maximized) return;
                var target = evt.target as VisualElement;
                resize = target == grip;
                if (!resize)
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
                // Use unsnapped values so repeated drags never change the size at fractional panel scales.
                var style = window.style;
                original = new Rect(style.left.value.value, style.top.value.value,
                    style.width.value.value, style.height.value.value);
                window.CapturePointer(pointer);
                evt.StopPropagation();
            }, TrickleDown.TrickleDown);
            window.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (evt.pointerId != pointer || !window.enabledInHierarchy) return;
                var delta = area.WorldToLocal(evt.position) - start;
                var size = area.contentRect.size;
                var rect = original;
                if (resize)
                {
                    rect.width = Mathf.Clamp(rect.width + delta.x, 760, size.x - rect.x);
                    rect.height = Mathf.Clamp(rect.height + delta.y, 540, size.y - rect.y);
                }
                else
                {
                    rect.x = Mathf.Clamp(rect.x + delta.x, 0, size.x - rect.width);
                    rect.y = Mathf.Clamp(rect.y + delta.y, 0, size.y - rect.height);
                }
                if (window == app) positions[0] = rect;
                if (window == editor) positions[mode] = rect;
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
