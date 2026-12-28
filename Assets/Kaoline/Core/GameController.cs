using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    public sealed class GameController : MonoBehaviour
    {
        [SerializeField] private StudioManager studio;
        public UIDocument Document => studio.document;
        private PanelSettings panelSettings;
#if UNITY_EDITOR
        [SerializeField] private ScenePreviewConfig preview = new();
#endif

        private void Start()
        {
            var catalog = StageCatalog.Load();
            panelSettings = Instantiate(Document.panelSettings);
            Document.panelSettings = panelSettings;
            var desktop = studio.Connect(catalog);
            GameSession start = null;
#if UNITY_EDITOR
            try
            {
                var request = UnityEditor.SessionState.GetString("Kaoline.PlayOnce", "");
                UnityEditor.SessionState.EraseString("Kaoline.PlayOnce");
                start = (request == "" ? preview : JsonUtility.FromJson<ScenePreviewConfig>(request)).Start(catalog);
            }
            catch (System.FormatException e) { Debug.LogWarning(e.Message, this); }
#endif
            desktop.Show(start);
        }

        private void OnDestroy()
        {
            if (panelSettings != null) Destroy(panelSettings);
        }
    }
}
