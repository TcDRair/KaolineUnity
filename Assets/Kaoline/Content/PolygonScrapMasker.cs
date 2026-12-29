using System.Collections.Generic;
using UnityEngine;

namespace Kaoline
{
    internal static class PolygonScrapMasker
    {
        private static readonly float[] TextPath = { .04f,.12f, .52f,.04f, .96f,.10f, .98f,.88f, .48f,.96f, .02f,.90f };
        private static readonly Color32 Ink = new(57, 41, 82, 255);
        private static readonly Color32 Paper = new(255, 250, 252, 255);

        internal static CuttableScrap Create(ScrapPiece item, Texture2D source, List<Texture2D> owned)
        {
            var custom = item.cut;
            var path = custom?.path?.Length >= 3 ? custom.path : CuttableScrap.Decode(item.Polygon);
            if (path == null && item.Kind == ScrapKind.Text && custom?.ellipse != true)
                path = CuttableScrap.Decode(TextPath);
            if (path == null || (custom?.piece && custom.hole)) return custom;
            var cut = new CuttableScrap { path = path, piece = custom?.piece, hole = custom?.hole, preview = custom?.preview };
            int w = source.width, h = source.height;
            var points = CuttableScrap.Outline(cut, new Vector2(w, h));
            var pixels = Read(source);
            int left = w, top = h, right = 0, bottom = 0;
            foreach (var p in points)
            {
                left = Mathf.Min(left, Mathf.FloorToInt(p.x));
                top = Mathf.Min(top, Mathf.FloorToInt(p.y));
                right = Mathf.Max(right, Mathf.CeilToInt(p.x));
                bottom = Mathf.Max(bottom, Mathf.CeilToInt(p.y));
            }
            left -= 6;
            top -= 6;
            int width = right + 6 - left, height = bottom + 6 - top;
            var mask = new bool[width * height];
            for (int y = 6; y < height - 6; y++)
                for (int x = 6; x < width - 6; x++)
                    mask[y * width + x] = Inside(points, x + left + .5f, y + top + .5f);

            // Paths use top-left coordinates. Texture pixel arrays start at the bottom left.
            var piece = new Color32[mask.Length];
            for (int y = 6; y < height - 6; y++)
            for (int x = 6; x < width - 6; x++)
            {
                int i = y * width + x;
                if (!mask[i]) continue;
                int src = (h - 1 - y - top) * w + x + left;
                int dst = (height - 1 - y) * width + x;
                piece[dst] = pixels[src];
                if (mask[i - 2] && mask[i + 2] && mask[i - width * 2] && mask[i + width * 2])
                {
                    pixels[src] = !mask[i - 4 - width * 4] ? new Color32(196,179,251,255) :
                        (x % 4 < 2 && y % 4 < 2) ? new Color32(242,228,246,255) : new Color32(251,227,248,255);
                    continue;
                }
                pixels[src] = Ink;
                for (int dy = -5; dy <= 5; dy++)
                for (int dx = -5; dx <= 5; dx++)
                {
                    if (mask[i + dy * width + dx]) continue;
                    int border = dst - dy * width + dx;
                    if (Mathf.Abs(dx) <= 3 && Mathf.Abs(dy) <= 3) piece[border] = Paper;
                    else if (piece[border].a == 0) piece[border] = Ink;
                }
            }
            if (!cut.piece) cut.piece = Save(width, height, piece);
            if (!cut.hole) cut.hole = Save(w, h, pixels);
            return cut;

            Texture2D Save(int x, int y, Color32[] colors)
            {
                var texture = new Texture2D(x, y, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                owned.Add(texture);
                texture.SetPixels32(colors);
                texture.Apply(false, true);
                return texture;
            }
        }

        internal static bool Inside(Vector2[] polygon, float x, float y)
        {
            bool inside = false;
            var a = polygon[polygon.Length - 1];
            foreach (var b in polygon)
            {
                if ((a.y > y) != (b.y > y) && x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
                a = b;
            }
            return inside;
        }

        private static Color32[] Read(Texture2D source)
        {
            var previous = RenderTexture.active;
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
                return copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (Application.isPlaying) Object.Destroy(copy);
                else Object.DestroyImmediate(copy);
            }
        }
    }
}
