using System;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class TutorialGuide
    {
        // Offsets are local to the target centre, in UI Toolkit layout units.
        private sealed class TutorialStep
        {
            public string id, outline, card, icon, caption;
            public Func<VisualElement> target;
            public VisualElement viewport;
            public Rect focus;
            public Vector2 handOffset, cardOffset;
            public float height = 180;
            public Func<bool> completed;
            public Action onNext;
        }

        private static TutorialStep MoveWindow(VisualElement puzzle)
        {
            Vector2? origin = null;
            bool Moved()
            {
                if (!(puzzle.layout.width > 0)) return false;
                origin ??= puzzle.layout.position;
                return Vector2.Distance(origin.Value, puzzle.layout.position) > 4;
            }

            return new TutorialStep
            {
                id = "move", target = () => puzzle.Q("puzzle-bar"),
                outline = "art-TutorialBar", focus = new Rect(-174, -28, 348, 56),
                card = "art-TutorialMove",
                cardOffset = new Vector2(-356, -208), handOffset = new Vector2(-16, -6),
                completed = Moved
            };
        }

#if UNITY_EDITOR
        internal static void PreviewMove(VisualElement frame) =>
            Show(frame, () => false, MoveWindow(frame.Q("puzzle")));
#endif

        internal static void Feed(VisualElement frame, StageRun run, ScrollView feed)
        {
            Show(frame, () => !run.CanConnect || run.HasDraft,
                new TutorialStep
                {
                    id = "cut", target = () => feed.Q(className: "scissors"), viewport = feed.contentViewport,
                    outline = "art-TutorialFocus", focus = new Rect(-40, -19, 72, 48),
                    card = "art-TutorialBox", height = 184,
                    caption = "가위를 누르고\n조각을 골라요",
                    cardOffset = new Vector2(-50, -179), handOffset = new Vector2(10, 11),
                    completed = () => run.Scraps.Items.Count > 0
                },
                MoveWindow(frame.Q("puzzle")));
        }

        internal static void Emoji(VisualElement panel, VisualElement pad, StageRun run, ReaderNavigation nav)
        {
            Show(panel, () => run.Upload != null, new TutorialStep
            {
                id = "emoji", target = () => pad,
                outline = "tutorial-pad", focus = new Rect(-198, -102, 396, 204),
                card = "tutorial-caption", icon = "art-Emoji09_Berry",
                caption = "이모지는 자유롭게 써도 돼요!\n팔로워 수나 의심도에는\n영향을 주지 않아요.",
                cardOffset = new Vector2(-342, -284), handOffset = new Vector2(-12, -98),
                onNext = () => nav.EmojiGuideSeen = true
            });
        }

        internal static void Clear(VisualElement host) => host.Q("tutorial-layer")?.RemoveFromHierarchy();

        private static void Show(VisualElement host, Func<bool> stop, params TutorialStep[] steps)
        {
            Clear(host);
            var layer = Box("tutorial-layer");
            layer.name = "tutorial-layer";
            layer.pickingMode = PickingMode.Ignore;
            host.Add(layer);
            int index = -1;
            TutorialStep step = null;
            VisualElement outline = null, card = null, hand = null;

            void Advance()
            {
                if (++index == steps.Length)
                {
                    layer.RemoveFromHierarchy();
                    return;
                }
                step = steps[index];
                layer.Clear();
                layer.style.display = DisplayStyle.None;
                outline = Box("tutorial-outline " + step.outline);
                card = Box("guide-card " + step.card);
                card.name = "guide-" + step.id;
                card.style.height = step.height;
                hand = Box("art-TutorialHand");
                outline.pickingMode = hand.pickingMode = card.pickingMode = PickingMode.Ignore;
                if (step.icon != null)
                {
                    var icon = Box("tutorial-icon " + step.icon);
                    icon.pickingMode = PickingMode.Ignore;
                    card.Add(icon);
                }
                if (step.caption != null) card.Add(Text(step.caption, "tutorial-text", "guide-text"));
                card.Add(Control("", () =>
                {
                    step.onNext?.Invoke();
                    Advance();
                }, "art-TutorialNext", "guide-next"));
                layer.Add(outline);
                layer.Add(card);
                layer.Add(hand);
                Position();
            }

            void Position()
            {
                var target = step.target();
                bool visible = target != null && target.worldBound.width > 0 &&
                    (step.viewport == null || step.viewport.worldBound.Contains(target.worldBound.center));
                layer.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!visible) return;
                var center = host.WorldToLocal(target.worldBound.center);
                outline.style.left = center.x + step.focus.x;
                outline.style.top = center.y + step.focus.y;
                outline.style.width = step.focus.width;
                outline.style.height = step.focus.height;
                hand.style.left = center.x + step.handOffset.x;
                hand.style.top = center.y + step.handOffset.y;
                card.style.left = Mathf.Clamp(center.x + step.cardOffset.x, 0, Mathf.Max(0, host.layout.width - 534));
                card.style.top = Mathf.Clamp(center.y + step.cardOffset.y, 0, Mathf.Max(0, host.layout.height - step.height));
            }

            void Follow()
            {
                if (stop()) layer.RemoveFromHierarchy();
                else if (step.completed?.Invoke() == true) Advance();
                else Position();
            }

            void OnGeometry(GeometryChangedEvent _) => Follow();
            host.RegisterCallback<GeometryChangedEvent>(OnGeometry);
            layer.RegisterCallback<DetachFromPanelEvent>(_ => host.UnregisterCallback<GeometryChangedEvent>(OnGeometry));
            Advance();
            layer.schedule.Execute(Follow).Every(16);
        }
    }
}
