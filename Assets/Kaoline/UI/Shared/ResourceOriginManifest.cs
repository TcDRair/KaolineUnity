using System;
using System.Linq;
using UnityEngine;

namespace Kaoline
{
    internal enum ResourceOrigin { Sample, Draft, DraftUI, Official }

    [Serializable]
    internal sealed class ResourceOriginManifest
    {
        [Serializable]
        internal struct Entry
        {
            public string name, path;
            public ResourceOrigin origin;
        }

        public Entry[] entries;
        private static ILookup<string, Entry> lookup;
        internal static ResourceOrigin Classify(string path, bool uiPart = false)
        {
            if (string.IsNullOrEmpty(path)) return ResourceOrigin.Sample;
            path = path.Replace('\\', '/');
            string file = System.IO.Path.GetFileName(path);
            bool In(string dir) => path.Contains("/" + dir + "/", StringComparison.OrdinalIgnoreCase);
            if (In("Final")) return ResourceOrigin.Official;
            if (In("Art/Samples") || file.StartsWith("Sample_", StringComparison.OrdinalIgnoreCase))
                return ResourceOrigin.Sample;
            if (uiPart || In("Art/Figma") || In("Art/Mockup") ||
                file.StartsWith("DraftUI_", StringComparison.OrdinalIgnoreCase)) return ResourceOrigin.DraftUI;
            if (In("Drafts") || file.StartsWith("Draft_", StringComparison.OrdinalIgnoreCase))
                return ResourceOrigin.Draft;
            return ResourceOrigin.Sample;
        }

        internal static ResourceOrigin Resolve(Texture texture)
        {
            if (lookup == null)
            {
                var json = Resources.Load<TextAsset>("Kaoline/ResourceOriginManifest");
                var data = json ? JsonUtility.FromJson<ResourceOriginManifest>(json.text) : null;
                lookup = (data?.entries ?? Array.Empty<Entry>()).ToLookup(e => e.name);
            }
            var matches = lookup[texture.name];
#if UNITY_EDITOR
            string path = UnityEditor.AssetDatabase.GetAssetPath(texture);
#else
            if (matches.Count() == 1) return matches.First().origin;
#endif
            foreach (var entry in matches)
            {
#if UNITY_EDITOR
                if (path == entry.path) return entry.origin;
#else
                const string marker = "/Resources/";
                int start = entry.path.IndexOf(marker, StringComparison.Ordinal);
                if (start < 0) continue;
                string key = entry.path.Substring(start + marker.Length);
                if (Resources.Load<Texture>(key.Substring(0, key.LastIndexOf('.'))) == texture)
                    return entry.origin;
#endif
            }
            return ResourceOrigin.Sample;
        }
    }
}
