using System;
using System.Linq;
using UnityEngine;

namespace Kaoline
{
    [Serializable]
    public sealed class CuttableScrap
    {
        public string postId;
        public bool usePhoto;
        public Texture2D hole, piece, preview;
#if UNITY_EDITOR
        public Texture2D model;
#endif
        public bool ellipse;
        [Tooltip("0~1의 상대 좌표 3개 이상. 비워 두면 사각형 또는 타원을 씁니다.")]
        public Vector2[] path;

        internal bool ValidPath => path == null || path.Length == 0 ||
            (path.Distinct().Count() >= 3 && path.All(p => p.x >= 0 && p.x <= 1 && p.y >= 0 && p.y <= 1));

        internal static Vector2[] Decode(float[] polygon)
        {
            if (polygon == null || polygon.Length == 0) return null;
            if (polygon.Length < 6 || polygon.Length % 2 != 0) throw new FormatException("Invalid polygon length");
            var points = new Vector2[polygon.Length / 2];
            for (int i = 0; i < points.Length; i++)
                points[i] = new Vector2(polygon[2 * i], polygon[2 * i + 1]);
            return points;
        }

        internal static bool ValidPolygon(float[] polygon)
        {
            if (polygon == null || polygon.Length == 0) return true;
            return polygon.Length >= 6 && polygon.Length % 2 == 0 &&
                new CuttableScrap { path = Decode(polygon) }.ValidPath;
        }

        internal static Vector2[] Outline(CuttableScrap cut, Vector2 size)
        {
            if (cut?.path?.Length >= 3) return cut.path.Select(p => Vector2.Scale(p, size)).ToArray();
            if (cut?.ellipse == true)
                return Enumerable.Range(0, 40).Select(i =>
                {
                    float angle = i * Mathf.PI / 20;
                    return Vector2.Scale(size, new Vector2(.5f + .48f * Mathf.Cos(angle), .5f + .48f * Mathf.Sin(angle)));
                }).ToArray();
            return new[] { Vector2.zero, new Vector2(size.x, 0), size, new Vector2(0, size.y) };
        }
    }
}
