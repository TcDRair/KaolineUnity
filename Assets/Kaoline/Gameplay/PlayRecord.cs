using System.Diagnostics;
using UnityEngine;

namespace Kaoline
{
    internal sealed class PlayRecord
    {
#if DEBUG || UNITY_EDITOR
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly string prefix;
#endif
        public PlayRecord(string build, string stage)
        {
#if DEBUG || UNITY_EDITOR
            prefix = $"[Kaoline] {build} {stage}";
#endif
        }

        [Conditional("DEBUG"), Conditional("UNITY_EDITOR")]
        public void Add(string action, string value)
        {
#if DEBUG || UNITY_EDITOR
            if (!Application.isPlaying) return;
            UnityEngine.Debug.Log($"{prefix} {clock.ElapsedMilliseconds}ms {action} {value}");
#endif
        }
    }
}
