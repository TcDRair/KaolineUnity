#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal sealed class ResourceSourceOverlay
    {
        private static readonly string[] Names = { "샘플", "시안", "시안(UI)", "정식" };
        internal static string LabelFor(ResourceOrigin origin) => Names[(int)origin];

        private readonly VisualElement layer = Box("source-overlay-layer");
        private readonly int[] counts = new int[Names.Length];
        private readonly bool[] filters = new bool[Names.Length];
        private int used;

        internal ResourceSourceOverlay()
        {
            layer.name = "source-overlay-layer";
            layer.pickingMode = PickingMode.Ignore;
            layer.StretchToParentSize();
        }

        internal void Refresh(VisualElement root, Label summary)
        {
            bool show = DebugSettings.ShowOverlay;
            if (!show) layer.RemoveFromHierarchy();
            if (!show && summary == null) return;
            for (int i = 0; i < counts.Length; i++)
            {
                counts[i] = 0;
                filters[i] = show && DebugSettings.Shows((ResourceOrigin)i);
            }
            used = 0;
            Scan(root, root, root.worldBound);
            while (layer.childCount > used) layer.RemoveAt(layer.childCount - 1);
            if (show)
            {
                if (layer.parent == null) root.Add(layer);
                int index = root.childCount - 1;
                if (root[index].name == "debug-settings-layer") index--;
                if (root[index] != layer) layer.BringToFront();
            }
            if (summary != null)
                summary.text = $"샘플 {counts[0]}  ·  시안 {counts[1]}  ·  시안(UI) {counts[2]}  ·  정식 {counts[3]}";
        }

        private void Scan(VisualElement root, VisualElement node, Rect clip)
        {
            if (node == layer || node.name == "debug-settings-layer") return;
            var style = node.resolvedStyle;
            if (style.display == DisplayStyle.None || style.opacity <= 0) return;
            var rect = node.worldBound;
            bool intersects = rect.Overlaps(clip);
            if (intersects && rect.width >= 12 && rect.height >= 12 && style.visibility == Visibility.Visible)
            {
                var bg = style.backgroundImage;
                Texture background = bg.sprite ? bg.sprite.texture : bg.texture;
                var position = root.WorldToLocal(Vector2.Max(rect.min, clip.min));
                if (background) Mark(background, position);
                if (node is Image image)
                {
                    Texture texture = image.sprite ? image.sprite.texture : image.image;
                    if (texture && texture != background) Mark(texture, position + (background ? Vector2.up * 18 : Vector2.zero));
                }
            }
            if (style.overflow == Overflow.Hidden)
            {
                if (!intersects) return;
                clip = Rect.MinMaxRect(Mathf.Max(clip.xMin, rect.xMin), Mathf.Max(clip.yMin, rect.yMin),
                    Mathf.Min(clip.xMax, rect.xMax), Mathf.Min(clip.yMax, rect.yMax));
            }
            for (int i = 0; i < node.hierarchy.childCount; i++) Scan(root, node.hierarchy[i], clip);
        }

        private void Mark(Texture texture, Vector2 position)
        {
            var origin = ResourceOriginManifest.Resolve(texture);
            counts[(int)origin]++;
            if (!filters[(int)origin]) return;
            if (used == layer.childCount) layer.Add(Text("", "source-badge"));
            var badge = (Label)layer[used++];
            if (badge.text != LabelFor(origin))
            {
                badge.ClearClassList();
                badge.AddToClassList("source-badge");
                badge.AddToClassList("source-" + origin);
                badge.text = LabelFor(origin);
            }
            badge.style.left = position.x + 1;
            badge.style.top = position.y + 1;
        }
    }
}
#endif
