using UnityEngine;

namespace Kaoline
{
    public enum StudioMotion { Cut, Attach, Drop, Tear, Discover }

    public sealed class MotionProfile : ScriptableObject
    {
        [InspectorName("재생 시간 (초)"), Range(.05f, 10)] public float duration = 1;
        [InspectorName("시작 지연 (초)"), Range(0, 5)] public float delay;
        [InspectorName("이동 거리 (px)")] public Vector2 offset;
        [InspectorName("회전 (도)")] public float degrees;
        [InspectorName("진행 곡선")] public AnimationCurve curve = AnimationCurve.Linear(0, 0, 1, 1);

        public static MotionProfile Load(StudioMotion motion)
        {
            var map = StudioResources.Current;
            return map && (int)motion < map.motions.Length ? map.motions[(int)motion] : Resources.Load<MotionProfile>("Kaoline/Motions/" + motion);
        }

        public float Total => delay + duration;
        public float Sample(float seconds)
        {
            if (seconds <= delay) return 0;
            if (seconds >= Total) return 1;
            return Mathf.Clamp01(curve.Evaluate((seconds - delay) / duration));
        }

        public Vector2 Position(StudioMotion motion, float t)
        {
            if (motion == StudioMotion.Discover) return offset * (4 * t * (1 - t));
            if (motion == StudioMotion.Attach) return offset * Mathf.Sin(Mathf.PI * t);
            if (motion == StudioMotion.Tear) return new Vector2(offset.x * t, offset.y * t * t);
            if (motion == StudioMotion.Drop && t < 1)
                return new Vector2(offset.x * t, offset.y * t * t - 12 * Mathf.Sin(Mathf.PI * t));
            return offset * t;
        }

        // Keep the studio preview and live UI on the same normalized timeline.
        public static Vector2 Stretch(StudioMotion motion, float t)
        {
            if (t <= 0 || t >= 1) return Vector2.one;
            float arc = Mathf.Sin(Mathf.PI * t);
            return motion switch
            {
                StudioMotion.Discover => Vector2.one * (1 + .28f * arc),
                StudioMotion.Attach => Vector2.one * (1 + .12f * arc),
                StudioMotion.Tear => new Vector2(1 + .06f * arc, 1 - .19f * arc),
                StudioMotion.Drop => new Vector2(1 - .09f * arc, 1 + .12f * arc),
                _ => Vector2.one
            };
        }

        public float Rotation(StudioMotion motion, float t) =>
            (motion == StudioMotion.Tear ? -12 : 0) +
            degrees * (motion is StudioMotion.Attach or StudioMotion.Discover ? Mathf.Sin(Mathf.PI * t) : t);
    }
}
