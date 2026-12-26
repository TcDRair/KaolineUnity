using System;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class SettingsView
    {
        internal const string VolumeKey = "Kaoline.volume";
        internal const string WideKey = "Kaoline.wide";

        internal static void Apply(PanelSettings panel)
        {
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
            panel.referenceResolution = new Vector2Int(PlayerPrefs.GetInt(WideKey) == 1 ? 1920 : 1440, 1080);
        }

        private static void Add(VisualElement menu, Overlay overlay, string label, Action action, string name)
        {
            menu.Add(Control(label, () => { overlay.Close(); action(); }, "quiet", name));
        }

        public static void Home(VisualElement menu, Overlay overlay, Action start, Action resume, Action options,
            Action title, Action quit)
        {
            Add(menu, overlay, "처음부터", start, "new-game");
            Add(menu, overlay, "이어서", resume, "continue-game");
            Add(menu, overlay, "설정", options, "game-settings");
            Add(menu, overlay, "타이틀로", title, "to-title");
            Add(menu, overlay, "게임 종료", quit, "quit-game");
            CloseButton(menu, overlay);
        }

        public static void Show(VisualElement menu, Overlay overlay, PanelSettings panel, bool playing,
            bool showGraph, Action toggleGraph, Action resetWindows, Action save)
        {
            var volume = new SliderInt("음량", 0, 100) { name = "volume", showInputField = true };
            volume.SetValueWithoutNotify(Mathf.RoundToInt(PlayerPrefs.GetFloat(VolumeKey, 1f) * 100));
            volume.RegisterValueChangedCallback(evt =>
            {
                AudioListener.volume = evt.newValue / 100f;
                PlayerPrefs.SetFloat(VolumeKey, AudioListener.volume);
            });
            menu.Add(volume);
            string Label() => panel.referenceResolution.x == 1920 ? "화면비  16:9 · 좌우 여백" : "화면비  4:3";
            var aspect = Control(Label(), null, "quiet", "aspect");
            aspect.clicked += () =>
            {
                PlayerPrefs.SetInt(WideKey, panel.referenceResolution.x == 1920 ? 0 : 1);
                Apply(panel);
                aspect.text = Label();
            };
            menu.Add(aspect);
            menu.RegisterCallback<DetachFromPanelEvent>(_ => PlayerPrefs.Save());
            if (playing)
            {
                Add(menu, overlay, showGraph ? "그래프 숨기기" : "그래프 보이기", toggleGraph, "toggle-graph");
                Add(menu, overlay, "창 위치 초기화", resetWindows, "reset-windows");
                Add(menu, overlay, "진행 저장", save, "save-game");
            }
            CloseButton(menu, overlay);
        }

        private static void CloseButton(VisualElement menu, Overlay overlay)
        {
            var close = Control("닫기", overlay.Close, "quiet", "menu-close");
            menu.Add(close);
            overlay.Show(menu, close);
        }
    }
}
