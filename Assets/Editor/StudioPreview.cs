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
    static readonly (string key, string label)[] Views =
    {
        ("Title", "타이틀"),
        ("Calendar", "달력"),
        ("Guide", "안내"),
        ("Day", "낮 피드"),
        ("Filled", "스크랩 완료"),
        ("Alert", "고의심도"),
        ("Match", "정답"),
        ("Miss", "오답"),
        ("Draft", "글쓰기"),
        ("Upload", "게시 결과"),
        ("Night", "밤 답장"),
        ("Replies", "답장 완료"),
        ("Summary", "하루 정산"),
        ("Photo", "사진 확대"),
        ("Settings", "설정"),
        ("Special", "특수 진입"),
        ("Ending", "엔딩"),
    };
    internal static readonly string[] Keys = Views.Select(v => v.key).ToArray();
    internal static readonly string[] Labels = Views.Select(v => v.label).ToArray();
    internal static string ViewPicker(string view)
    {
        int index = EditorGUILayout.Popup("시점", Array.IndexOf(Keys, view), Labels);
        return index < 0 ? "Day" : Keys[index];
    }

    static StudioManager owner;
    internal static int Suspicion { get => SessionState.GetInt("Kaoline.Suspicion",0); set => SessionState.SetInt("Kaoline.Suspicion",value); }
    internal static int Followers { get => SessionState.GetInt("Kaoline.Followers",0); set => SessionState.SetInt("Kaoline.Followers",value); }
    internal static StageAsset Draft
    {
        get => AssetDatabase.LoadAssetAtPath<StageAsset>(SessionState.GetString("Kaoline.Draft",""));
        set => SessionState.SetString("Kaoline.Draft",value ? AssetDatabase.GetAssetPath(value) : "");
    }
    internal static string Solo;
    internal static void ShowMessage()
    {
        if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
        else if (notice != null) EditorGUILayout.HelpBox(notice, MessageType.Info);
    }

    internal static void Select(string view)
    {
        Solo = null;
        View = view;
        Queue();
    }
    static DesktopController desktop;
    static StageCatalog catalog;
    internal static string error, notice;
    internal static int Day { get => SessionState.GetInt("Kaoline.Day",1); set => SessionState.SetInt("Kaoline.Day",value); }
    internal static string View { get => SessionState.GetString("Kaoline.View","Day"); set => SessionState.SetString("Kaoline.View",value); }

    static StudioPreview()
    {
        if (Application.isBatchMode) return;
        Queue();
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
        if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorApplication.update -= RefreshOnce;
        EditorApplication.update += RefreshOnce;
        EditorApplication.QueuePlayerLoopUpdate();
    }

    static void RefreshOnce()
    {
        EditorApplication.update -= RefreshOnce;
        Refresh();
    }

    // A queued player loop can stay idle in an unfocused editor. Allow layout, the
    // scheduled guide follow-up and the resulting paint to run on separate ticks.
    static readonly Action UpdateIfIdle = typeof(EditorApplication)
        .GetMethod("UpdateSceneIfNeeded", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic,
            null, Type.EmptyTypes, null)?.CreateDelegate(typeof(Action)) as Action;
    static int remaining, requestedFrame;
    static double nextTick;

    static void RequestPaint()
    {
        requestedFrame = Time.frameCount;
        nextTick = EditorApplication.timeSinceStartup + .035;
        EditorApplication.QueuePlayerLoopUpdate();
    }

    static void Paint()
    {
        if (!owner || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
        {
            EditorApplication.update -= Paint;
            return;
        }
        if (EditorApplication.timeSinceStartup < nextTick) return;
        EditorApplication.update -= Paint;
        if (Time.frameCount == requestedFrame) UpdateIfIdle?.Invoke();
        UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        if (--remaining > 0)
        {
            RequestPaint();
            EditorApplication.update += Paint;
        }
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
            catalog = StageCatalog.Load();
            notice = null;
            var config = Config();
            var sample = config.Start(catalog);
            try { desktop.Preview(sample, View); }
            catch (FormatException e) when (View == "Miss")
            {
                desktop.Preview(config.Start(catalog), "Day");
                notice = e.Message + " 낮 피드를 표시합니다.";
            }
            if (Solo != null && screen.Q(Solo) is VisualElement selected)
            {
                foreach (var sibling in selected.parent.Children())
                    if (sibling != selected) sibling.style.display = DisplayStyle.None;
                selected.style.display = DisplayStyle.Flex;
            }
            error = null;
            if (!Application.isBatchMode)
            {
                EditorApplication.update -= Paint;
                remaining = 3;
                RequestPaint();
                EditorApplication.update += Paint;
            }
        }
        catch (Exception e) { error = e.Message; Debug.LogException(e,studio); }
    }

    internal static ScenePreviewConfig Config() => new()
    {
        day = Day, draft = Draft,
        suspicion = View == "Alert" ? 92 : Suspicion, followers = Followers,
        showGuide = View == "Guide", special = View == "Special",
        screen = View == "Title" ? ScenePreviewConfig.StartScreen.Title :
            (View == "Night" || View == "Replies" || View == "Summary" || View == "Ending" || View == "Special") ? ScenePreviewConfig.StartScreen.Night : ScenePreviewConfig.StartScreen.Day
    };

    public static void Verify()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        StageBuildCheck.ValidateStudio(scene);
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
            Day = 2;
            View = "Miss";
            Refresh();
            if (error != null || notice == null || desktop.Host.Query(className:"paper-slot").ToList().Count != 1)
                throw new Exception("2일차 오답 미리보기 대체 화면 오류");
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
            var selectedStage = StageLibrary.Picker();
            var view = StudioPreview.ViewPicker(StudioPreview.View);
            StudioPreview.Followers = Mathf.Max(0,EditorGUILayout.IntField("팔로워",StudioPreview.Followers));
            StudioPreview.Suspicion = EditorGUILayout.IntSlider("의심도",StudioPreview.Suspicion,0,100);
            if (EditorGUI.EndChangeCheck()) StudioPreview.Select(view);
            if (GUILayout.Button("전체 구성으로 새로고침")) StudioPreview.Select(StudioPreview.View);
            if (GUILayout.Button("선택한 스테이지에서 Play · 낮 / 밤"))
            {
                SessionState.SetString("Kaoline.PlayOnce",JsonUtility.ToJson(StudioPreview.Config()));
                EditorApplication.EnterPlaymode();
            }
            foreach (var tool in ((StudioManager)target).GetComponentsInChildren<StudioTools>())
                if (GUILayout.Button(tool.name)) Selection.activeGameObject = tool.gameObject;
            if (GUILayout.Button("UI 부품과 배치")) InterfaceArtWindow.Open();
            StageLibrary.Draw(selectedStage);
        }
        StudioPreview.ShowMessage();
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
    readonly MotionInspector motion = new();
    void OnDisable() => motion.Close();
    public override bool RequiresConstantRepaint() => motion.Playing;
    public override void OnInspectorGUI()
    {
        var tool = (StudioTools)target;
        if (GUILayout.Button("작업실로")) Selection.activeGameObject = tool.studio.gameObject;
        if (tool.section == StudioTools.Section.Motion) motion.Draw();
        if (tool.section == StudioTools.Section.Interface)
        {
            if (GUILayout.Button("공통 그림 교체")) InterfaceArtWindow.Open();
            var panels = tool.studio.document.GetComponentsInChildren<StudioPanel>();
            var choice = EditorGUILayout.Popup("패널 열기", 0, new[] { "패널 선택…" }
                .Concat(panels.Select(p => p.name)).ToArray());
            if (choice > 0) Selection.activeGameObject = panels[choice - 1].gameObject;
        }
        if (tool.section == StudioTools.Section.Stages)
        {
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUI.BeginChangeCheck();
                var stage = StageLibrary.Picker();
                if (EditorGUI.EndChangeCheck()) StudioPreview.Select(StudioPreview.View);
                StageLibrary.Draw(stage);
                StudioPreview.ShowMessage();
            }
        }
    }
}
