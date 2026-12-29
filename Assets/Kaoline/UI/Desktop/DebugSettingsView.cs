#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal sealed class DebugSettingsView
    {
        private readonly VisualElement root;
        private readonly VisualElement window = Box("debug-settings");
        private readonly Label summary = Text("", "debug-summary", "debug-summary");
        private readonly ResourceSourceOverlay overlay = new();
        private Action sync;
        private bool open;

        internal static void Bind(VisualElement root, Action<bool> hintChanged)
        {
            var view = new DebugSettingsView(root);
            root.RegisterCallback<AttachToPanelEvent>(e =>
            {
                DebugSettings.HintChanged += hintChanged;
                DebugSettings.Changed += view.Refresh;
                e.destinationPanel.visualTree.RegisterCallback<KeyDownEvent>(view.Key, TrickleDown.TrickleDown);
            });
            root.RegisterCallback<DetachFromPanelEvent>(e =>
            {
                DebugSettings.HintChanged -= hintChanged;
                DebugSettings.Changed -= view.Refresh;
                e.originPanel.visualTree.UnregisterCallback<KeyDownEvent>(view.Key, TrickleDown.TrickleDown);
            });
            root.schedule.Execute(view.UpdateOverlay).Every(150);
        }

        private DebugSettingsView(VisualElement root)
        {
            this.root = root;
            root.styleSheets.Add(Resources.Load<StyleSheet>("Kaoline/DebugSettings"));
            window.name = "debug-settings-layer";
            var header = Box("debug-row");
            header.Add(Text("디버그", "debug-title"));
            header.Add(Control("닫기   F9", Toggle, "debug-switch", "debug-close"));
            window.Add(header);
            AddSwitch("리소스 표식 표시 (전체)   F8", "debug-overlay",
                () => DebugSettings.ShowOverlay, DebugSettings.SetDebugSourceOverlay);
            foreach (ResourceOrigin origin in Enum.GetValues(typeof(ResourceOrigin)))
                AddSwitch(ResourceSourceOverlay.LabelFor(origin), "debug-" + origin,
                    () => DebugSettings.Shows(origin), value => DebugSettings.SetFilter(origin, value), origin);
            window.Add(summary);
            window.Add(Text("실험실", "debug-title"));
            AddSwitch("스크랩 유형 힌트 표시", "debug-hint",
                () => DebugSettings.EnforceSlotTypeHint, DebugSettings.SetEnforceSlotTypeHint);
        }

        private void AddSwitch(string title, string id, Func<bool> read, Action<bool> write, ResourceOrigin? origin = null)
        {
            var row = Box("debug-row");
            row.Add(Text(title, origin.HasValue ? "debug-tag source-" + origin : "debug-label"));
            var button = Control("", () => write(!read()), "debug-switch", id);
            sync += () =>
            {
                button.text = read() ? "ON" : "OFF";
                button.EnableInClassList("active", read());
            };
            row.Add(button);
            window.Add(row);
        }

        private void Key(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.F9) Toggle();
            else if (evt.keyCode == KeyCode.F8) DebugSettings.SetDebugSourceOverlay(!DebugSettings.ShowOverlay);
            else return;
            evt.StopPropagation();
        }

        private void Toggle()
        {
            open = !open;
            if (!open) window.RemoveFromHierarchy();
            Refresh();
        }

        private void Refresh()
        {
            if (open) sync();
            UpdateOverlay();
        }

        private void UpdateOverlay()
        {
            overlay.Refresh(root, open ? summary : null);
            if (!open) return;
            if (window.parent == null) root.Add(window);
            if (root[root.childCount - 1] != window) window.BringToFront();
        }
    }
}
#endif
