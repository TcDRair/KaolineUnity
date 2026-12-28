using System.Linq;
using System;
using Kaoline;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

[InitializeOnLoad]
internal static class StudioPreview
{
    internal static readonly string[] Keys = { "Title","Calendar","Guide","Day","Filled","Alert","Match","Miss","Draft","Upload","Night","Replies","Summary","Photo","Settings","Special","Ending" };
    internal static readonly string[] Labels = { "타이틀","달력","안내","낮 피드","스크랩 완료","고의심도","정답","오답","글쓰기","게시 결과","밤 답장","답장 완료","하루 정산","사진 확대","설정","특수 진입","엔딩" };
    static StudioManager owner;
    internal static int Suspicion { get => SessionState.GetInt("Kaoline.Suspicion",0); set => SessionState.SetInt("Kaoline.Suspicion",value); }
    internal static int Followers { get => SessionState.GetInt("Kaoline.Followers",0); set => SessionState.SetInt("Kaoline.Followers",value); }
    internal static StageAsset Draft
    {
        get => AssetDatabase.LoadAssetAtPath<StageAsset>(SessionState.GetString("Kaoline.Draft",""));
        set => SessionState.SetString("Kaoline.Draft",value ? AssetDatabase.GetAssetPath(value) : "");
    }
    internal static string Solo;
    internal static void Select(string view)
    {
        Solo = null;
        View = view;
        Queue();
    }
    static DesktopController desktop;
    static StageCatalog catalog;
    internal static string error;
    internal static int Day { get => SessionState.GetInt("Kaoline.Day",1); set => SessionState.SetInt("Kaoline.Day",value); }
    internal static string View { get => SessionState.GetString("Kaoline.View","Day"); set => SessionState.SetString("Kaoline.View",value); }

    static StudioPreview()
    {
        if (Application.isBatchMode) return;
        EditorApplication.delayCall += Refresh;
        EditorApplication.projectChanged += Queue;
        EditorSceneManager.sceneOpened += (_,_) => Queue();
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode) Queue();
        };
        Selection.selectionChanged += () =>
        {
            if (Selection.activeGameObject && Selection.activeGameObject.TryGetComponent<StudioPanel>(out var part))
            {
                Select(part.view);
            }
        };
    }

    static void Block(EventBase evt)
    {
        if (!Application.isPlaying) evt.StopImmediatePropagation();
    }

    internal static void Queue()
    {
        EditorApplication.delayCall -= Refresh;
        EditorApplication.delayCall += Refresh;
    }

    internal static void Refresh()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var studio = UnityEngine.Object.FindAnyObjectByType<StudioManager>();
        if (!studio || !studio.document || studio.document.rootVisualElement == null) return;
        try
        {
            var screen = studio.document.rootVisualElement;
            if (owner != studio || desktop == null || screen.Q("primary-layout") != null)
            {
                catalog = StageCatalog.Load();
                desktop = studio.Connect(catalog);
                owner = studio;
                desktop.Show();
                // Edit-mode previews are display-only, including controls with settings callbacks.
                screen.RegisterCallback<PointerDownEvent>(Block, TrickleDown.TrickleDown);
                screen.RegisterCallback<KeyDownEvent>(Block, TrickleDown.TrickleDown);
                screen.RegisterCallback<NavigationSubmitEvent>(Block, TrickleDown.TrickleDown);
            }
            desktop.Preview(Config().Start(catalog), View);
            if (Solo != null && screen.Q(Solo) is VisualElement selected)
            {
                foreach (var sibling in selected.parent.Children())
                    if (sibling != selected) sibling.style.display = DisplayStyle.None;
                selected.style.display = DisplayStyle.Flex;
            }
            error = null;
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }
        catch (Exception e) { error = e.Message; Debug.LogException(e,studio); }
    }

    internal static ScenePreviewConfig Config() => new()
    {
        day = View == "Miss" && !Draft ? 1 : Day, draft = Draft,
        suspicion = View == "Alert" ? 92 : Suspicion, followers = Followers,
        showGuide = View == "Guide", special = View == "Special",
        screen = View == "Title" ? ScenePreviewConfig.StartScreen.Title :
            (View == "Night" || View == "Replies" || View == "Summary" || View == "Ending" || View == "Special") ? ScenePreviewConfig.StartScreen.Night : ScenePreviewConfig.StartScreen.Day
    };

    public static void Verify()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var prior = Day;
        var priorView = View;
        try
        {
            View = "Day";
            for (int i = 0; i < 10; i++)
            {
                Day = i % 2 + 1;
                Refresh();
                if (error != null) throw new Exception(error);
                if (desktop.Host.Q("app") == null || desktop.Host.Q("puzzle") == null ||
                    desktop.Host.Query(className:"paper-slot").ToList().Count != 3 - Day)
                    throw new Exception("패널 또는 슬롯 수 오류");
            }
            Day = 1;
            foreach (var key in Keys)
            {
                View = key;
                Refresh();
                if (error != null) throw new Exception(key + " " + error);
            }
            if (scene.isDirty) throw new Exception("미리보기 중 씬이 변경됐습니다.");
            Debug.Log("Studio preview PASS");
        }
        finally { Day = prior; View = priorView; }
    }
}

[CustomEditor(typeof(StudioManager))]
public class StudioInspector : Editor
{
    public override void OnInspectorGUI()
    {
        EditorGUILayout.LabelField("카오라인 작업실", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            EditorGUI.BeginChangeCheck();
            var stages = StageCatalog.Read<StageCatalog>("StageList");
            StudioPreview.Day = EditorGUILayout.IntSlider("스테이지", StudioPreview.Day, 1, stages.resources.Length);
            StudioPreview.Draft = (StageAsset)EditorGUILayout.ObjectField("작업 중인 스테이지",StudioPreview.Draft,typeof(StageAsset),false);
            StudioPreview.Followers = Mathf.Max(0,EditorGUILayout.IntField("팔로워",StudioPreview.Followers));
            StudioPreview.Suspicion = EditorGUILayout.IntSlider("의심도",StudioPreview.Suspicion,0,100);
            int selected = GUILayout.SelectionGrid(Array.IndexOf(StudioPreview.Keys,StudioPreview.View),StudioPreview.Labels,3);
            if (EditorGUI.EndChangeCheck()) StudioPreview.Select(StudioPreview.Keys[Mathf.Max(0,selected)]);
            if (GUILayout.Button("전체 구성으로 새로고침")) StudioPreview.Select(StudioPreview.View);
            if (GUILayout.Button("선택한 스테이지에서 Play · 낮 / 밤"))
            {
                SessionState.SetString("Kaoline.PlayOnce",JsonUtility.ToJson(StudioPreview.Config()));
                EditorApplication.EnterPlaymode();
            }
            foreach (var tool in ((StudioManager)target).GetComponentsInChildren<StudioTools>())
                if (GUILayout.Button(tool.name)) Selection.activeGameObject = tool.gameObject;
            if (GUILayout.Button("UI 부품과 배치")) InterfaceArtWindow.Open();
            if (GUILayout.Button("스테이지 복사")) StageAssetEditor.CreateStage();
            if (GUILayout.Button("전체 검증")) StageBuildCheck.Validate();
            if (StudioPreview.error != null) EditorGUILayout.HelpBox(StudioPreview.error,MessageType.Error);
        }
        DrawDefaultInspector();
    }
}

[CustomEditor(typeof(StudioPanel))]
public class StudioPanelInspector : Editor
{
    public override void OnInspectorGUI()
    {
        var part = (StudioPanel)target;
        if (GUILayout.Button("이 패널만 보기"))
        {
            StudioPreview.Solo = part.element;
            StudioPreview.Queue();
        }
        if (GUILayout.Button("전체 구성으로 복귀")) StudioPreview.Select(part.view);
        if (GUILayout.Button("UI Builder 열기")) AssetDatabase.OpenAsset(part.source);
        if (GUILayout.Button("작업실로")) Selection.activeGameObject = part.studio.gameObject;
        DrawDefaultInspector();
    }
}


[CustomEditor(typeof(StudioTools))]
public class StudioToolsInspector : Editor
{
    public override void OnInspectorGUI()
    {
        var tool = (StudioTools)target;
        if (GUILayout.Button("작업실로")) Selection.activeGameObject = tool.studio.gameObject;
        if (tool.section == StudioTools.Section.Interface)
        {
            if (GUILayout.Button("공통 그림 교체")) InterfaceArtWindow.Open();
            foreach (var part in tool.studio.document.GetComponentsInChildren<StudioPanel>())
                if (GUILayout.Button(part.name)) Selection.activeGameObject = part.gameObject;
        }
        if (tool.section == StudioTools.Section.Stages)
        {
            if (GUILayout.Button("스테이지 복사")) StageAssetEditor.CreateStage();
            if (GUILayout.Button("전체 검증")) StageBuildCheck.Validate();
        }
    }
}
