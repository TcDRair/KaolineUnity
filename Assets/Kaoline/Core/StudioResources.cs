using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    // Layout IDs survive moves and renames of the corresponding Unity assets.
    public sealed class StudioResources : ScriptableObject
    {
        [Serializable] public struct Template { public string id; public VisualTreeAsset source; }
        [Serializable] public struct Sheet { public string id; public StyleSheet source; }
        [HideInInspector] public Template[] templates;
        [HideInInspector] public Sheet[] sheets;
        [HideInInspector] public MotionProfile[] motions;

        internal static StudioResources Current => Resources.Load<StudioResources>("Kaoline/StudioResources");

        internal static string TemplateId(VisualTreeAsset source)
        {
            var map = Current;
            if (!map) return source.name;
            return Array.Find(map.templates, t => t.source == source).id
                ?? throw new FormatException("화면 원본 미등록 " + source.name);
        }

        internal static T Resolve<T>(string id) where T : UnityEngine.Object
        {
            var map = Current;
            if (!map) return Resources.Load<T>("Kaoline/" + id);
            if (typeof(T) == typeof(VisualTreeAsset))
                return Array.Find(map.templates, t => t.id == id).source as T;
            if (typeof(T) == typeof(StyleSheet))
                return Array.Find(map.sheets, t => t.id == id).source as T;
            throw new NotSupportedException(typeof(T).Name);
        }
    }
}
