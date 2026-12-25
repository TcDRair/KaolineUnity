using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    public sealed class GameController : MonoBehaviour
    {
        private const string ResourceRoot = "Kaoline/";
        private PanelSettings panelSettings;

        private void Start()
        {
            var catalog = StageCatalog.Load();
            panelSettings = Instantiate(Resources.Load<PanelSettings>(ResourceRoot + "GamePanelSettings"));
            var ui = new GameObject("Kaoline UI");
            ui.transform.SetParent(transform, false);
            ui.SetActive(false);
            var document = ui.AddComponent<UIDocument>();
            document.panelSettings = panelSettings;
            ui.SetActive(true);
            var root = document.rootVisualElement;
            root.styleSheets.Add(Resources.Load<StyleSheet>(ResourceRoot + "Common"));
            root.styleSheets.Add(Resources.Load<StyleSheet>(ResourceRoot + "Social"));
            root.style.unityFontDefinition = FontDefinition.FromFont(Resources.Load<Font>(ResourceRoot + "GowunDodum-Regular"));
            root.AddToClassList("shell");
            new DesktopController(root, panelSettings, catalog).Show();
        }

        private void OnDestroy()
        {
            if (panelSettings != null) Destroy(panelSettings);
        }
    }
}
