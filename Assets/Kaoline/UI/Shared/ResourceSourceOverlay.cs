using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    // Debug overlay that tags visible images/UI parts with their resource origin (UI Draft / Sample / Final).
    internal static class ResourceSourceOverlay
    {
        internal static void Refresh(VisualElement root, bool enabled)
        {
            if (root == null) return;
            root.Q("source-overlay-layer")?.RemoveFromHierarchy();
            if (!enabled) return;

            var layer = Box("source-overlay-layer");
            layer.name = "source-overlay-layer";
            layer.pickingMode = PickingMode.Ignore;
            layer.StretchToParentSize();

            int uiDraft = 0, sample = 0, finalCount = 0;
            foreach (var el in root.Query<VisualElement>().ToList())
            {
                if (el == layer || el.resolvedStyle.display == DisplayStyle.None ||
                    el.resolvedStyle.visibility != Visibility.Visible) continue;
                var rect = el.worldBound;
                if (rect.width < 28 || rect.height < 28) continue;

                Texture tex = null;
                if (el is Image img) tex = img.image;
                else if (el.resolvedStyle.backgroundImage.texture != null)
                    tex = el.resolvedStyle.backgroundImage.texture;
                else if (el.resolvedStyle.backgroundImage.sprite != null)
                    tex = el.resolvedStyle.backgroundImage.sprite.texture;
                if (tex == null) continue;

                string name = tex.name ?? "";
                string tag, cls;
                if (name.StartsWith("Sample_", StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("Prototype", StringComparison.OrdinalIgnoreCase))
                {
                    tag = "샘플";
                    cls = "source-badge-sample";
                    sample++;
                }
                else if (el.GetClasses().Any(c => c.StartsWith("art-", StringComparison.Ordinal)) ||
                         name.StartsWith("DraftUI_", StringComparison.OrdinalIgnoreCase))
                {
                    tag = "시안";
                    cls = "source-badge-ui";
                    uiDraft++;
                }
                else
                {
                    tag = "최종";
                    cls = "source-badge-final";
                    finalCount++;
                }

                var local = root.WorldToLocal(rect.position);
                var badge = Text(tag, "source-badge " + cls);
                badge.pickingMode = PickingMode.Ignore;
                badge.style.left = local.x + 2;
                badge.style.top = local.y + 2;
                layer.Add(badge);
            }

            var summary = Text($"출처 오버레이 · 시안 {uiDraft} · 샘플 {sample} · 최종 {finalCount} (F8)", "source-overlay-summary", "source-overlay-summary");
            summary.pickingMode = PickingMode.Ignore;
            layer.Add(summary);
            root.Add(layer);
            layer.BringToFront();
        }
    }
}
