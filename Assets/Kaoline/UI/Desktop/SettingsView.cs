using System;
using UnityEngine;
using UnityEngine.UIElements;
using static Kaoline.Ui;

namespace Kaoline
{
    internal static class SettingsView
    {
        internal const string VolumeKey = "Kaoline.volume";
        internal const string MusicKey = "Kaoline.music";
        internal const string ScrollSensitivityKey = "Kaoline.scrollSensitivity";
        internal const float DefaultScrollSensitivity = 0.6f;
        internal const float MinScrollSensitivity = 0.2f;
        internal const float MaxScrollSensitivity = 2.0f;
        internal static float MusicVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));
        internal static float SfxVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
        internal static float ScrollSensitivity => Mathf.Clamp(
            PlayerPrefs.GetFloat(ScrollSensitivityKey, DefaultScrollSensitivity),
            MinScrollSensitivity, MaxScrollSensitivity);
        internal const string FullscreenKey = "Kaoline.fullscreen";
        internal static event Action<float> MusicChanged;
        internal static event Action<float> ScrollSensitivityChanged;

#if UNITY_STANDALONE && !UNITY_EDITOR
        private static Vector2Int windowSize;
#endif

        private static void SetFullscreen(bool enabled)
        {
#if UNITY_STANDALONE && !UNITY_EDITOR
            if (enabled)
            {
                if (!Screen.fullScreen) windowSize = new Vector2Int(Screen.width, Screen.height);
                var display = Screen.mainWindowDisplayInfo;
                Screen.SetResolution(display.width, display.height, FullScreenMode.FullScreenWindow);
            }
            else if (Screen.fullScreen)
            {
                if (windowSize == Vector2Int.zero)
                    windowSize = new Vector2Int(Mathf.RoundToInt(Screen.width * .8f), Mathf.RoundToInt(Screen.height * .8f));
                Screen.SetResolution(windowSize.x, windowSize.y, FullScreenMode.Windowed);
            }
#else
            Screen.fullScreen = enabled;
#endif
        }

        internal static void Apply(PanelSettings panel)
        {
            MusicChanged?.Invoke(MusicVolume);
            AudioListener.volume = SfxVolume;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1440, 1080);
            if (PlayerPrefs.HasKey(FullscreenKey)) SetFullscreen(PlayerPrefs.GetInt(FullscreenKey) == 1);
        }

        private static VisualElement VolumeRow(string icon, string name, string key, Action<float> apply)
        {
            var row = Box("option-row");
            row.Add(Box("option-icon " + icon));
            var slider = new SliderInt(0, 100) { name = name };
            slider.AddToClassList("sound-slider");
            var track = slider.Q("unity-tracker");
            var fill = Box("volume-fill");
            fill.pickingMode = PickingMode.Ignore;
            track.Add(fill);
            void Refresh(int value) => fill.style.width = Length.Percent(value);
            slider.SetValueWithoutNotify(Mathf.RoundToInt(PlayerPrefs.GetFloat(key, 1f) * 100));
            Refresh(slider.value);
            slider.RegisterValueChangedCallback(evt =>
            {
                Refresh(evt.newValue);
                float value = evt.newValue / 100f;
                PlayerPrefs.SetFloat(key, value);
                apply(value);
            });
            row.Add(slider);
            return row;
        }

        private static VisualElement ScrollSensitivityRow()
        {
            var row = Box("option-row");
            row.Add(Text("스크롤", "option-label"));
            int minPercent = Mathf.RoundToInt(MinScrollSensitivity * 100f);
            int maxPercent = Mathf.RoundToInt(MaxScrollSensitivity * 100f);
            var slider = new SliderInt(minPercent, maxPercent) { name = "scroll-sensitivity" };
            slider.AddToClassList("sound-slider");
            slider.tooltip = "마우스 휠 스크롤 감도";
            var track = slider.Q("unity-tracker");
            var fill = Box("volume-fill");
            fill.pickingMode = PickingMode.Ignore;
            track.Add(fill);
            void Refresh(int value)
            {
                float ratio = Mathf.InverseLerp(minPercent, maxPercent, value) * 100f;
                fill.style.width = Length.Percent(ratio);
            }
            slider.SetValueWithoutNotify(Mathf.RoundToInt(ScrollSensitivity * 100f));
            Refresh(slider.value);
            slider.RegisterValueChangedCallback(evt =>
            {
                Refresh(evt.newValue);
                float value = evt.newValue / 100f;
                PlayerPrefs.SetFloat(ScrollSensitivityKey, value);
                ScrollSensitivityChanged?.Invoke(value);
            });
            row.Add(slider);
            return row;
        }

        public static void Show(Overlay overlay, bool playing, Action title, Action quit)
        {
            var menu = overlay.Panels.Content("OptionsScreen");
            menu.Add(VolumeRow("art-BgmIcon", "music-volume", MusicKey, value => MusicChanged?.Invoke(value)));
            menu.Add(VolumeRow("art-SfxIcon", "volume", VolumeKey, value => AudioListener.volume = value));
            menu.Add(ScrollSensitivityRow());
            var row = Box("option-row");
            row.Add(Box("option-icon art-FullscreenIcon"));
            var toggle = Control("", null, "option-toggle", "fullscreen");
            toggle.tooltip = "전체화면";
            var knob = Box("art-ToggleKnob");
            knob.pickingMode = PickingMode.Ignore;
            toggle.Add(knob);
            bool fullscreen = PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) == 1;
            void Refresh()
            {
                toggle.EnableInClassList("art-ToggleOn", fullscreen);
                toggle.EnableInClassList("art-ToggleOff", !fullscreen);
                knob.style.left = fullscreen ? 58 : 8;
            }
            Refresh();
            toggle.clicked += () =>
            {
                fullscreen = !fullscreen;
                SetFullscreen(fullscreen);
                PlayerPrefs.SetInt(FullscreenKey, fullscreen ? 1 : 0);
                Refresh();
            };
            row.Add(toggle);
            menu.Add(row);

            menu.Add(Box("stat-divider"));
            var actions = menu.Q(className: "option-actions");
            var home = Control("", title, "art-Home", "to-title");
            home.tooltip = "타이틀로";
            home.SetEnabled(playing);
            actions.Add(home);
            var exit = Control("", quit, "art-Exit", "quit-game");
            exit.tooltip = "게임 종료";
            actions.Add(exit);
            menu.Add(actions);
            var close = Control("", overlay.Close, "option-close", "menu-close");
            close.tooltip = "닫기";
            menu.Add(close);
            if (Application.isPlaying && menu.userData == null)
            {
                menu.userData = true;
                menu.RegisterCallback<DetachFromPanelEvent>(_ => PlayerPrefs.Save());
            }
            overlay.Show(menu, close);
        }
    }
}
