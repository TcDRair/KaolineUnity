using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    internal sealed class SmoothScroll
    {
        private const float BasePixelsPerUnit = 16f;
        private const float Duration = 0.11f;
        private const float InitialAdvance = 1f / 60f;
        private const float SnapThreshold = 0.25f;

        private static readonly Dictionary<ScrollView, SmoothScroll> Attached = new();

        private readonly ScrollView scroll;
        private readonly bool useSensitivity;
        private float startY;
        private float targetY;
        private float startTime;
        private bool internalUpdate;
        private IVisualElementScheduledItem ticker;

        private SmoothScroll(ScrollView scroll, bool useSensitivity)
        {
            this.scroll = scroll;
            this.useSensitivity = useSensitivity;
            startY = targetY = scroll.scrollOffset.y;

            scroll.RegisterCallback<WheelEvent>(OnWheel, TrickleDown.TrickleDown);
            scroll.verticalScroller.valueChanged += OnScrollerChanged;
            scroll.RegisterCallback<DetachFromPanelEvent>(_ => Pause());
            scroll.RegisterCallback<AttachToPanelEvent>(_ => startY = targetY = scroll.scrollOffset.y);
        }

        internal static SmoothScroll Attach(ScrollView scroll, bool useSensitivity = true)
        {
            if (scroll == null) return null;
            if (Attached.TryGetValue(scroll, out var existing)) return existing;
            var instance = new SmoothScroll(scroll, useSensitivity);
            Attached[scroll] = instance;
            scroll.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                if (scroll.panel == null) Attached.Remove(scroll);
            });
            return instance;
        }

        internal static void ScrollToOffset(ScrollView scroll, float y, bool immediate = false)
        {
            if (scroll == null) return;
            float maxY = Mathf.Max(0f, scroll.verticalScroller.highValue);
            float clamped = Mathf.Clamp(y, 0f, maxY);
            if (!immediate && Attached.TryGetValue(scroll, out var instance) && scroll.panel != null)
            {
                instance.BeginInterpolation(clamped, advanceFirstFrame: false);
                return;
            }
            scroll.scrollOffset = new Vector2(scroll.scrollOffset.x, clamped);
            if (Attached.TryGetValue(scroll, out var existing))
            {
                existing.startY = existing.targetY = clamped;
                existing.Pause();
            }
        }

        private void OnScrollerChanged(float value)
        {
            if (internalUpdate) return;
            startY = targetY = value;
            Pause();
        }

        private void OnWheel(WheelEvent evt)
        {
            if (Mathf.Approximately(evt.delta.y, 0f)) return;
            float maxY = Mathf.Max(0f, scroll.verticalScroller.highValue);
            if (maxY <= 0.01f) return;

            bool active = ticker != null && ticker.isActive;
            float baseTarget = active ? targetY : scroll.scrollOffset.y;
            float sensitivity = useSensitivity ? SettingsView.ScrollSensitivity : 1f;
            float step = evt.delta.y * BasePixelsPerUnit * sensitivity;
            float nextTarget = Mathf.Clamp(baseTarget + step, 0f, maxY);

            BeginInterpolation(nextTarget, advanceFirstFrame: true);
            evt.StopPropagation();
        }

        private void BeginInterpolation(float nextTarget, bool advanceFirstFrame)
        {
            float currentY = scroll.scrollOffset.y;
            if (Mathf.Abs(nextTarget - currentY) <= SnapThreshold)
            {
                startY = targetY = nextTarget;
                Apply(nextTarget);
                Pause();
                return;
            }

            startY = currentY;
            targetY = nextTarget;
            startTime = Time.realtimeSinceStartup - (advanceFirstFrame ? InitialAdvance : 0f);
            EnsureRunning();
            if (advanceFirstFrame) Step();
        }

        private void EnsureRunning()
        {
            if (ticker == null)
                ticker = scroll.schedule.Execute(Step).Every(1);
            else if (!ticker.isActive)
                ticker.Resume();
        }

        private void Pause()
        {
            if (ticker != null && ticker.isActive)
                ticker.Pause();
        }

        private void Step()
        {
            if (scroll.panel == null)
            {
                Pause();
                return;
            }

            float maxY = Mathf.Max(0f, scroll.verticalScroller.highValue);
            targetY = Mathf.Clamp(targetY, 0f, maxY);

            float elapsed = Time.realtimeSinceStartup - startTime;
            float t = Mathf.Clamp01(elapsed / Duration);
            float inv = 1f - t;
            float eased = 1f - inv * inv * inv;
            float nextY = Mathf.Lerp(startY, targetY, eased);

            if (t >= 1f || Mathf.Abs(targetY - nextY) <= SnapThreshold)
            {
                Apply(targetY);
                startY = targetY;
                Pause();
                return;
            }

            Apply(nextY);
        }

        private void Apply(float y)
        {
            internalUpdate = true;
            scroll.scrollOffset = new Vector2(scroll.scrollOffset.x, y);
            internalUpdate = false;
        }
    }
}
