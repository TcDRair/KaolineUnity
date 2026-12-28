using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    [Serializable]
    internal sealed class SnsLayout
    {
        [Serializable] private class Registry { public SnsLayout[] layouts; }
        public string id, desktop, post, picker, card, style;

        internal static string[] Choices => Array.ConvertAll(JsonUtility.FromJson<Registry>(
            Resources.Load<TextAsset>("Kaoline/Layouts").text).layouts, layout => layout.id);

        public static SnsLayout Find(string id)
        {
            var data = Resources.Load<TextAsset>("Kaoline/Layouts");
            return Array.Find(JsonUtility.FromJson<Registry>(data.text).layouts, item => item.id == id);
        }

        public T Load<T>(string path) where T : UnityEngine.Object =>
            StudioResources.Resolve<T>(path) ?? throw new FormatException($"[{id}] {path} 리소스 누락");

        public VisualElement Create(string path, string name)
        {
            var root = Load<VisualTreeAsset>(path).Instantiate().Q(name)
                ?? throw new FormatException($"[{id}] {path} #{name} 누락");
            if (root.Q("anchor-app") != null) new PanelBank().Mount(root);
            return root;
        }

        public void Validate()
        {
            void Check(VisualElement root, params string[] required)
            {
                foreach (var key in required)
                    if (root.Q(key) == null) throw new FormatException($"[{id}] {root.name} #{key} 누락");
            }
            var frame = Create(desktop, "desktop-frame");
            Check(frame, "profile", "status", "app", "app-bar", "editor", "puzzle", "desk-workspace",
                "editor-workspace", "taskbar", "sns", "show-puzzle", "show-editor", "resize", "start-menu");
            foreach (var key in new[] { "app", "profile", "status", "editor", "puzzle" })
            {
                string prefix = key == "app" ? "" : key + "-";
                Check(frame.Q(key), prefix + "minimize", prefix + (key == "puzzle" ? "close" : "close-window"));
            }
            Check(frame, "pieces", "layer-back-decor", "layer-mid-windows", "layer-front-surveillance", "note", "show-profile", "show-status", "clock",
                "icon-tip", "dday", "app-title", "editor-title", "desk-stats", "history", "graph",
                "followers-fill", "suspicion-fill", "followers", "suspicion-icon");
            Check(Create(post, "post"), "avatar", "author", "time", "body", "links");
            Check(Create(picker, "compose"), "picker-title", "symbols", "options", "preview-tone", "meaning", "submit-face");
            Load<StyleSheet>(style);
            Load<VisualTreeAsset>(card);
        }
    }
}
