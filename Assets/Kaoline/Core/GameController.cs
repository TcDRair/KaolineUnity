using UnityEngine;
using UnityEngine.UIElements;

namespace Kaoline
{
    public sealed class GameController : MonoBehaviour
    {
        [SerializeField] private StudioManager studio;
        [SerializeField] private AudioCatalog audioCatalog;
        public PanelRenderer Document => studio.document;
        private PanelSettings panelSettings;
#if UNITY_EDITOR
        [SerializeField] private ScenePreviewConfig preview = new();
#endif

        public VisualElement Root => studio.Root;

        private void Awake()
        {
            panelSettings = Instantiate(Document.panelSettings);
            Document.panelSettings = panelSettings;
            studio.Ready += StartGame;
        }

        private bool started;
        private void Start()
        {
            if (studio.Root != null) StartGame();
        }

        private void StartGame()
        {
            if (started) return;
            started = true;
            var catalog = StageCatalog.Load();
            var desktop = studio.Connect(catalog);
            var sound = gameObject.AddComponent<SoundController>();
            sound.Initialize(audioCatalog ? audioCatalog : Resources.Load<AudioCatalog>("Kaoline/AudioCatalog"));
            desktop.BindSound(sound);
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
            if (studio) studio.Ready -= StartGame;
            if (panelSettings != null) Destroy(panelSettings);
        }
    }
}
