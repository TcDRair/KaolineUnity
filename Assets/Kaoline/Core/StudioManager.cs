using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class StudioManager : MonoBehaviour
    {
        public PanelRenderer document;
        public VisualElement Root { get; private set; }
        internal event Action Ready;
#if UNITY_EDITOR
        internal static event Action PreviewReady;
#endif
        private int version = -1;
        private void OnEnable()
        {
            if (document) document.RegisterUIReloadCallback(Reload);
        }

        private void OnDisable()
        {
            if (document) document.UnregisterUIReloadCallback(Reload);
            Root = null;
            version = -1;
        }

        private void Reload(PanelRenderer sender, VisualElement root, int revision)
        {
            if (Root == root && version == revision) return;
            Root = root;
            version = revision;
            if (root == null) return;
#if UNITY_EDITOR
            if (!Application.IsPlaying(gameObject)) { PreviewReady?.Invoke(); return; }
#endif
            Ready?.Invoke();
        }

        public Font font;
        public StyleSheet common, social;
        public GameController game;
        internal DesktopController Connect(StageCatalog catalog)
        {
            var screen = Root;
            // A preview refresh can reuse the renderer after the original templates were consumed.
            if (screen.Q("primary-layout") == null)
            {
                screen.Clear();
                document.visualTreeAsset.CloneTree(screen);
            }
            var main = screen.Q("primary-layout")?.Q("desktop-frame");
            var alternate = screen.Q("test-layout")?.Q("desktop-frame");
            if (main == null || alternate == null)
                throw new InvalidOperationException("화면 원본에서 기본 또는 시험용 데스크톱을 찾을 수 없습니다.");
            main.RemoveFromHierarchy();
            alternate.RemoveFromHierarchy();
            screen.Q("primary-layout").RemoveFromHierarchy();
            screen.Q("test-layout").RemoveFromHierarchy();
            screen.styleSheets.Add(common);
            screen.styleSheets.Add(social);
            screen.style.unityFontDefinition = FontDefinition.FromFont(font);
            screen.AddToClassList("shell");
            var bank = new PanelBank(true);
            foreach (var panel in document.GetComponentsInChildren<StudioPanel>()) bank.Add(panel);
            bank.Mount(main);
            var controller = new DesktopController(screen, document.panelSettings, catalog)
                { sceneFrame = main, sceneAlternate = alternate };
            controller.SetPanels(bank);
            return controller;
        }
    }
}
