using System;
using System.Linq;
using Kaoline;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

public static class StudioSetup
{
    public const string Folder = "Assets/Resources/Kaoline/";
    public static T Asset<T>(string file) where T : UnityEngine.Object =>
        AssetDatabase.LoadAssetAtPath<T>(Folder + file) ?? throw new Exception(file);

    public static void CreateResources()
    {
        if (StudioResources.Current) return;
        var map = ScriptableObject.CreateInstance<StudioResources>();
        string[] Files(string extension) => System.IO.Directory.GetFiles(Folder, "*." + extension)
            .Select(System.IO.Path.GetFileNameWithoutExtension).OrderBy(id => id,StringComparer.Ordinal).ToArray();
        map.templates = Files("uxml").Select(id => new StudioResources.Template
            { id = id, source = Asset<VisualTreeAsset>(id + ".uxml") }).ToArray();
        map.sheets = Files("uss").Select(id => new StudioResources.Sheet
            { id = id, source = Asset<StyleSheet>(id + ".uss") }).ToArray();
        map.motions = Enum.GetValues(typeof(StudioMotion)).Cast<StudioMotion>()
            .Select(id => Asset<MotionProfile>("Motions/" + id + ".asset")).ToArray();
        AssetDatabase.CreateAsset(map, Folder + "StudioResources.asset");
    }

    public static void UpgradeRenderer()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/SampleScene.unity" || scene.isDirty || Application.isPlaying)
            throw new InvalidOperationException("변경 사항을 저장한 SampleScene에서 실행하세요.");
        var studio = UnityEngine.Object.FindAnyObjectByType<StudioManager>();
        if (studio.document) { StageBuildCheck.ValidateStudio(scene); return; }
        var root = GameObject.Find("10 화면");
#pragma warning disable CS0618
        var original = root.GetComponent<UIDocument>();
        var source = original.visualTreeAsset;
        var settings = original.panelSettings;
        foreach (var doc in root.GetComponentsInChildren<UIDocument>(true))
            UnityEngine.Object.DestroyImmediate(doc);
#pragma warning restore CS0618
        studio.enabled = false;
        studio.document = root.AddComponent<PanelRenderer>();
        studio.document.panelSettings = settings;
        studio.document.visualTreeAsset = source;
        studio.enabled = true;
        StageBuildCheck.ValidateStudio(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("화면 이관 저장 실패");
    }

    public static void Panels()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var studio = UnityEngine.Object.FindAnyObjectByType<StudioManager>();
        var root = studio.document.transform;
        var desk = root.Find("30 데스크톱");
        var layer = desk.Find("20 창");
        Transform Group(Transform parent, string label)
        {
            var existing = parent.Find(label);
            if (existing) return existing;
            var item = new GameObject(label);
            item.transform.SetParent(parent,false);
            return item.transform;
        }
        void Panel(Transform parent,string label,string key,string view,string file = null)
        {
            var obj = Group(parent,label).gameObject;
            var part = obj.GetComponent<StudioPanel>() ?? obj.AddComponent<StudioPanel>();
            part.studio = studio;
            part.element = key;
            part.source = StudioResources.Resolve<VisualTreeAsset>(file ?? "Desktop");
            part.style = StudioResources.Resolve<StyleSheet>(file == null || file.EndsWith("Window") ? "Layout" : "Desktop");
            part.view = view;
        }
        Panel(root,"10 타이틀","title-screen","Title","TitleScreen");
        Panel(root,"20 달력","stage-screen","Calendar","CalendarScreen");
        Panel(desk,"10 뒤쪽 장식","layer-back-decor","Day");
        Panel(layer,"프로필","profile","Day","ProfileWindow");
        Panel(layer,"상태와 미니 그래프","status","Day","StatusWindow");
        Panel(layer,"SNS 피드","app","Day","FeedWindow");
        Panel(layer,"스크랩","puzzle","Filled","ScrapWindow");
        Panel(layer,"작성 창","editor","Draft","ComposeWindow");
        Panel(Group(layer,"작성 창"),"낮 글쓰기","draft-panel","Draft","DraftScreen");
        Panel(Group(layer,"작성 창"),"밤 답장","reply-panel","Night","ReplyScreen");
        Panel(desk,"30 감시창과 눈","layer-front-surveillance","Alert");
        Panel(desk,"40 작업 표시줄","taskbar","Day");
        Panel(root,"40 하루 정산","day-summary","Summary","SummaryScreen");
        Panel(root,"50 특수 진입과 엔딩","ending-screen","Ending","EndingScreen");
        var popup = Group(root,"60 팝업");
        Panel(popup,"설정","settings-panel","Settings","OptionsScreen");
        Panel(popup,"사진 확대","photo-panel","Photo","PhotoScreen");
        Panel(popup,"판정","judgment","Match","ResultScreen");
        Panel(popup,"게시 결과","upload-result","Upload","UploadScreen");
        Panel(root,"70 안내와 효과","desktop-frame","Guide");
        Panel(root,"80 튜토리얼","tutorial-layer","Guide");
        root.Find("80 튜토리얼").gameObject.tag = "EditorOnly";
        foreach (var parent in new[] { root,desk })
        {
            var children = new System.Collections.Generic.List<Transform>();
            foreach (Transform child in parent) children.Add(child);
            children.Sort((a,b) => string.CompareOrdinal(a.name,b.name));
            foreach (var child in children) child.SetAsLastSibling();
        }
        EditorSceneManager.SaveScene(scene);
    }

    public static void Managers()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var studio = UnityEngine.Object.FindAnyObjectByType<StudioManager>();
        int index = 0;
        foreach (var label in new[] { "UI 매니저", "스테이지 매니저", "연출 매니저" })
        {
            var child = studio.transform.Find(label);
            var tool = child ? child.GetComponent<StudioTools>() : new GameObject(label).AddComponent<StudioTools>();
            tool.transform.SetParent(studio.transform, false);
            tool.studio = studio;
            tool.section = (StudioTools.Section)index++;
        }
        EditorSceneManager.SaveScene(scene);
    }

    // One-time migration of the original camera-only scene. Never run on scene open.
    public static void Migrate()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var camera = GameObject.Find("Main Camera");
        if (scene.rootCount != 1 || !camera || !camera.GetComponent<GameController>())
            throw new Exception("Only the original camera-only scene can be migrated.");
        GameObject Node(string label, Transform parent = null)
        {
            var obj = new GameObject(label);
            obj.transform.SetParent(parent, false);
            return obj;
        }
        var studio = Node("00 Kaoline 작업실").AddComponent<StudioManager>();
        studio.transform.SetAsFirstSibling();
        var ui = Node("10 화면").AddComponent<PanelRenderer>();
        var settings = Asset<PanelSettings>("GamePanelSettings.asset");
        settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        settings.referenceResolution = new Vector2Int(1440,1080);
        settings.screenMatchMode = PanelScreenMatchMode.Expand;
        EditorUtility.SetDirty(settings);
        ui.panelSettings = settings;
        ui.visualTreeAsset = Asset<VisualTreeAsset>("Studio.uxml");
        studio.document = ui;
        studio.common = Asset<StyleSheet>("Common.uss");
        studio.social = Asset<StyleSheet>("Social.uss");
        studio.font = Asset<Font>("GowunDodum-Regular.ttf");
        var game = Node("90 게임 진행").AddComponent<GameController>();
        EditorUtility.CopySerialized(camera.GetComponent<GameController>(), game);
        UnityEngine.Object.DestroyImmediate(camera.GetComponent<GameController>());
        studio.game = game;
        var so = new SerializedObject(game);
        so.FindProperty("studio").objectReferenceValue = studio;
        so.ApplyModifiedPropertiesWithoutUndo();
        camera.transform.SetAsLastSibling();
        var desk = Node("30 데스크톱",ui.transform);
        var layer = Node("20 창",desk.transform);
        void Panel(Transform parent,string label,string key,string view)
        {
            var part = Node(label,parent).AddComponent<StudioPanel>();
            part.studio = studio;
            part.element = key;
            part.source = Asset<VisualTreeAsset>("Desktop.uxml");
            part.style = Asset<StyleSheet>("Layout.uss");
            part.view = view;
        }
        Panel(layer.transform,"SNS 피드","app","Day");
        Panel(layer.transform,"스크랩","puzzle","Day");
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }
}
