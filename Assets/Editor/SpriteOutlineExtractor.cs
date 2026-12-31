using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kaoline;
using UnityEditor;
using UnityEngine;

internal static class SpriteOutlineExtractor
{
    // Read the original alpha even when the imported texture is compressed or non-readable.
    internal static Vector2[] Extract(Texture2D model, Texture2D hole)
    {
        var source = new Texture2D(2, 2);
        try
        {
            if (!source.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(model))))
                throw new FormatException("외곽선 원본 이미지를 읽지 못했습니다.");
            int w = source.width, h = source.height;
            if (hole && (hole.width != w || hole.height != h))
                throw new FormatException("외곽선 원본과 빈자리의 크기가 다릅니다.");
            var pixels = source.GetPixels32();
            bool Solid(int x, int y) => x >= 0 && x < w && y >= 0 && y < h &&
                pixels[(h - 1 - y) * w + x].a > 0;

            // Clockwise pixel edges in UI coordinates. Turn right at diagonal contacts.
            var edges = new HashSet<(Vector2Int start, Vector2Int dir)>();
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!Solid(x, y)) continue;
                if (!Solid(x, y-1)) edges.Add((new(x,y), Vector2Int.right));
                if (!Solid(x+1, y)) edges.Add((new(x+1,y), Vector2Int.up));
                if (!Solid(x, y+1)) edges.Add((new(x+1,y+1), Vector2Int.left));
                if (!Solid(x-1, y)) edges.Add((new(x,y+1), Vector2Int.down));
            }
            // CuttableScrap stores one exterior, so discard holes and isolated specks.
            var largest = new List<Vector2>();
            long best = 0;
            foreach (var first in edges.ToArray())
            {
                if (!edges.Remove(first)) continue;
                var loop = new List<Vector2> { first.start };
                var (p, d) = first;
                long area = 0;
                while (true)
                {
                    area += (long)p.x * d.y - (long)p.y * d.x;
                    p += d;
                    loop.Add(p);
                    if (p == first.start) break;
                    var right = new Vector2Int(-d.y, d.x);
                    if (edges.Remove((p, right))) d = right;
                    else if (!edges.Remove((p, d)))
                    {
                        d = -right;
                        if (!edges.Remove((p, d))) throw new FormatException("닫히지 않은 외곽선입니다.");
                    }
                }
                if (area > best) { best = area; largest = loop; }
            }
            if (best == 0) throw new FormatException("불투명한 픽셀이 없습니다.");
            var points = new List<Vector2>();
            LineUtility.Simplify(largest, .5f, points);
            if (points.Count > 1 && points[0] == points[^1]) points.RemoveAt(points.Count - 1);
            var path = points.Select(p => new Vector2(p.x / w, p.y / h)).ToArray();
            if (path.Length < 3 || !new CuttableScrap { path = path }.ValidPath)
                throw new FormatException("유효한 절취선을 생성할 수 없습니다.");
            return path;
        }
        finally { UnityEngine.Object.DestroyImmediate(source); }
    }

    internal static void Verify()
    {
        foreach (var stage in StageLibrary.Registered)
        foreach (var cut in stage.cuts.Where(c => c.model))
            if (!cut.ValidPath || !Extract(cut.model, cut.hole).SequenceEqual(cut.path))
                throw new FormatException($"{stage.name}/{cut.postId} 외곽선을 갱신하세요.");
    }
}
