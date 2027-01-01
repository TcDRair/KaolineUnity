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

        private readonly VisualElement confirm = Box("debug-confirm");
        private readonly Button delete;

        internal static void Bind(VisualElement root, Action<bool> hintChanged, Action deleteSave,
            Action<bool> pixelKaomojiChanged = null)
        {
            var view = new DebugSettingsView(root, deleteSave);
            root.RegisterCallback<AttachToPanelEvent>(e =>
            {
                DebugSettings.HintChanged += hintChanged;
                if (pixelKaomojiChanged != null) DebugSettings.PixelKaomojiChanged += pixelKaomojiChanged;
                DebugSettings.Changed += view.Refresh;
                e.destinationPanel.visualTree.RegisterCallback<KeyDownEvent>(view.Key, TrickleDown.TrickleDown);
            });
            root.RegisterCallback<DetachFromPanelEvent>(e =>
            {
                DebugSettings.HintChanged -= hintChanged;
                if (pixelKaomojiChanged != null) DebugSettings.PixelKaomojiChanged -= pixelKaomojiChanged;
                DebugSettings.Changed -= view.Refresh;
                e.originPanel.visualTree.UnregisterCallback<KeyDownEvent>(view.Key, TrickleDown.TrickleDown);
            });
            root.schedule.Execute(view.UpdateOverlay).Every(150);
        }

        private DebugSettingsView(VisualElement root, Action deleteSave)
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
            AddSwitch("카오모지·텍스트 도트 폰트 (실험)", "debug-pixel-kaomoji",
                () => DebugSettings.PixelFontKaomoji, DebugSettings.SetPixelFontKaomoji);

            window.Add(Text("저장 데이터", "debug-title"));
            var keys = Box("debug-row");
            var cancel = Control("취소", CancelDelete, "debug-switch", "debug-delete-cancel");
            delete = Control("로컬 세이브 삭제…", () =>
            {
                delete.style.display = DisplayStyle.None;
                window.Add(confirm);
                cancel.Focus();
            }, "debug-switch debug-delete", "debug-delete");
            window.Add(delete);
            confirm.Add(Text("닉네임, 모든 날짜의 진행 기록과 튜토리얼 기록을 삭제하고 타이틀로 돌아갑니다. 복구할 수 없습니다.", "debug-warning"));
            keys.Add(cancel);
            keys.Add(Control("삭제 후 타이틀로", () =>
            {
                Toggle();
                deleteSave();
            }, "debug-switch debug-delete", "debug-delete-confirm"));
            confirm.Add(keys);
        }

        private void ResetDelete()
        {
            confirm.RemoveFromHierarchy();
            delete.style.display = DisplayStyle.Flex;
        }

        private void CancelDelete()
        {
            ResetDelete();
            delete.Focus();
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
            if (evt.keyCode == KeyCode.Escape && confirm.parent != null) CancelDelete();
            else if (evt.keyCode == KeyCode.F9) Toggle();
            else if (evt.keyCode == KeyCode.F8) DebugSettings.SetDebugSourceOverlay(!DebugSettings.ShowOverlay);
            else return;
            evt.StopPropagation();
        }

        private void Toggle()
        {
            open = !open;
            if (!open)
            {
                ResetDelete();
                window.RemoveFromHierarchy();
            }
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
            if (window.parent == null)
            {
                ResetDelete();
                root.Add(window);
            }
            if (root[root.childCount - 1] != window) window.BringToFront();
        }
    }
}
