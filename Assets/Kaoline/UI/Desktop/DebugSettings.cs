using System;
using UnityEngine;

namespace Kaoline
{
    internal static class DebugSettings
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private const string Hint = "Kaoline.enforceSlotTypeHint";
        private const string Overlay = "Kaoline.debugSourceOverlay";
        internal static event Action Changed;
        internal static event Action<bool> HintChanged;
        internal static bool EnforceSlotTypeHint => PlayerPrefs.GetInt(Hint, 1) == 1;
        internal static bool ShowOverlay => PlayerPrefs.GetInt(Overlay, 0) == 1;
        private static string Filter(ResourceOrigin origin) => "Kaoline.debugShow" + origin;
        internal static bool Shows(ResourceOrigin origin) => PlayerPrefs.GetInt(Filter(origin), 1) == 1;

        private static void Set(string key, bool value)
        {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            if (key == Hint) HintChanged?.Invoke(value);
            Changed?.Invoke();
        }

        internal static void SetEnforceSlotTypeHint(bool value) => Set(Hint, value);
        internal static void SetDebugSourceOverlay(bool value) => Set(Overlay, value);
        internal static void SetFilter(ResourceOrigin origin, bool value) => Set(Filter(origin), value);
#else
        internal static bool EnforceSlotTypeHint => true;
#endif
    }
}
