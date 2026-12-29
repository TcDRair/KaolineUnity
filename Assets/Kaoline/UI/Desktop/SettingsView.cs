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
        internal static float MusicVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));
        internal const string FullscreenKey = "Kaoline.fullscreen";
        internal const string SlotTypeHintKey = "Kaoline.enforceSlotTypeHint";
        internal static bool EnforceSlotTypeHint => PlayerPrefs.GetInt(SlotTypeHintKey, 1) == 1;
        internal const string DebugSourceOverlayKey = "Kaoline.debugSourceOverlay";
        internal static bool DebugSourceOverlay => PlayerPrefs.GetInt(DebugSourceOverlayKey, 0) == 1;

        internal static event Action<float> MusicChanged;
        internal static event Action<bool> SlotTypeHintChanged;
        internal static event Action<bool> DebugSourceOverlayChanged;

        internal static void SetEnforceSlotTypeHint(bool enabled)
        {
            PlayerPrefs.SetInt(SlotTypeHintKey, enabled ? 1 : 0);
            SlotTypeHintChanged?.Invoke(enabled);
        }

        internal static void SetDebugSourceOverlay(bool enabled)
        {
            PlayerPrefs.SetInt(DebugSourceOverlayKey, enabled ? 1 : 0);
            DebugSourceOverlayChanged?.Invoke(enabled);
        }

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
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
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

        public static void Show(Overlay overlay, bool playing, Action title, Action quit)
        {
            var menu = overlay.Panels.Content("OptionsScreen");
            menu.Add(VolumeRow("art-BgmIcon", "music-volume", MusicKey, value => MusicChanged?.Invoke(value)));
            menu.Add(VolumeRow("art-SfxIcon", "volume", VolumeKey, value => AudioListener.volume = value));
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

            var hintRow = Box("option-row");
            hintRow.Add(Text("칸 유형 힌트", "option-label"));
            var hintToggle = Control("", null, "option-toggle", "slot-type-hint");
            hintToggle.tooltip = "스크랩 칸 유형 힌트";
            var hintKnob = Box("art-ToggleKnob");
            hintKnob.pickingMode = PickingMode.Ignore;
            hintToggle.Add(hintKnob);
            bool hint = EnforceSlotTypeHint;
            void RefreshHint()
            {
                hintToggle.EnableInClassList("art-ToggleOn", hint);
                hintToggle.EnableInClassList("art-ToggleOff", !hint);
                hintKnob.style.left = hint ? 58 : 8;
            }
            RefreshHint();
            hintToggle.clicked += () =>
            {
                hint = !hint;
                SetEnforceSlotTypeHint(hint);
                RefreshHint();
            };
            hintRow.Add(hintToggle);
            menu.Add(hintRow);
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
