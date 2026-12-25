using System;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class SettingsView
    {
        public static void Show(VisualElement menu, Overlay overlay, bool showGraph,
            Action toggleGraph, Action resetWindows, Action save, Action returnToTitle)
        {
            void Add(string label, Action action, string style, string name)
            {
                menu.Add(Control(label, () => { overlay.Close(); action(); }, style, name));
            }

            Add(showGraph ? "그래프 숨기기" : "그래프 보이기", toggleGraph, "quiet", "toggle-graph");
            Add("창 위치 초기화", resetWindows, "quiet", "reset-windows");
            Add("진행 저장", save, "primary", "save-game");
            Add("타이틀로", returnToTitle, "quiet", "to-title");
            var close = Control("닫기", overlay.Close, "quiet", "menu-close");
            menu.Add(close);
            overlay.Show(menu, close);
        }
    }
}
