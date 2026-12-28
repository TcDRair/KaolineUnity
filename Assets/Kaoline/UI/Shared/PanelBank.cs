using System.Linq;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    // Scene documents own the elements. A single visual parent preserves window stacking and input.
    internal sealed class PanelBank
    {
        private readonly Dictionary<string, VisualElement> panels = new();
        private readonly Dictionary<string, VisualElement[]> authored = new();
        private readonly bool scene;
        internal PanelBank(bool scene = false) => this.scene = scene;

        internal void Add(StudioPanel panel)
        {
            var doc = panel.GetComponent<UIDocument>();
            if (!doc) return;
            var source = doc.rootVisualElement;
            var element = source.Q(panel.element) ?? throw new FormatException(panel.name + " #" + panel.element);
            element.RemoveFromHierarchy();
            source.style.display = DisplayStyle.None;
            panels.Add(panel.source.name, element);
        }

        // Isolated view tests do not load SampleScene. Use the same authoring assets there.
        internal VisualElement Get(string key)
        {
            if (!panels.TryGetValue(key, out var result))
            {
                if (scene) throw new FormatException("패널 연결 누락 " + key);
                result = Resources.Load<VisualTreeAsset>("Kaoline/" + key).Instantiate().ElementAt(0);
                result.RemoveFromHierarchy();
                panels.Add(key, result);
            }
            return result;
        }

        internal VisualElement Content(string key)
        {
            var panel = Get(key);
            if (!authored.TryGetValue(key, out var parts))
                authored.Add(key, parts = panel.Children().ToArray());
            panel.Clear();
            foreach (var part in parts)
            {
                part.Clear();
                panel.Add(part);
            }
            panel.SetEnabled(true);
            panel.RemoveFromClassList("modal-dim");
            return panel;
        }

        internal void Mount(VisualElement frame)
        {
            foreach (var name in new[] { "ProfileWindow", "StatusWindow", "FeedWindow", "ComposeWindow", "ScrapWindow" })
            {
                var window = Get(name);
                var anchor = frame.Q("anchor-" + window.name);
                if (anchor == null) throw new FormatException(name + " 위치 누락");
                anchor.parent.Insert(anchor.parent.IndexOf(anchor),window);
                anchor.RemoveFromHierarchy();
            }
        }
    }
}
