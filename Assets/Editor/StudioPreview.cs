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
        ("Guide", "안내 · 가위"),
        ("MoveGuide", "안내 · 창 이동"),
        ("EmojiGuide", "안내 · 이모지"),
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
    const string SelectionKey = "Kaoline.SelectedStage";
    internal static StageAsset Selected
    {
        get
        {
            var id = SessionState.GetString(SelectionKey,"");
            if (id == "")
            {
                var first = StageLibrary.Registered.FirstOrDefault();
                if (first) SessionState.SetString(SelectionKey,AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(first)));
                return first;
            }
            if (id == "none") return null;
            return AssetDatabase.LoadAssetAtPath<StageAsset>(AssetDatabase.GUIDToAssetPath(id));
        }
    }
    internal static void Choose(StageAsset item)
    {
        SessionState.SetString(SelectionKey,item ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(item)) : "none");
        Select(View);
        UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
    }
    static int Day => Selected.stage.day;

    static readonly System.Collections.Generic.Dictionary<VisualElement,StyleEnum<DisplayStyle>> hidden = new();
    static void Restore()
    {
        foreach (var pair in hidden) pair.Key.style.display = pair.Value;
        hidden.Clear();
    }

    static StudioPanel activePanel;
    static PanelSample panelSample;
    internal static bool IsActive(StudioPanel part) => part && part == activePanel;
    internal static void Inspect(StudioPanel part, PanelSample sample, bool isolate = false)
    {
        activePanel = part;
        panelSample = sample;
        Solo = isolate && PanelPreviewInspector.CanIsolate(part) ? part.element : null;
        Queue();
    }

    internal static void Scrub(StudioPanel part, float time)
    {
        if (!IsActive(part)) return;
        desktop?.ScrubSummary(time);
        RequestPaint();
        remaining = 2;
        EditorApplication.update -= Paint;
        EditorApplication.update += Paint;
    }

    static void ApplySolo(VisualElement screen)
    {
        if (Solo == null) return;
        var target = screen.Q(Solo);
        if (target == null)
        {
            notice = $"현재 시점에서 {Solo} 요소를 찾지 못해 전체 구성을 표시합니다.";
            Solo = null;
            return;
        }
        for (var child = target; child != screen && child.parent != null; child = child.parent)
        {
            foreach (var sibling in child.parent.Children())
            {
                hidden.TryAdd(sibling,sibling.style.display);
                sibling.style.display = sibling == child ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }
    }

    internal static string Solo;
    internal static void ShowMessage()
    {
        if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
        else if (notice != null) EditorGUILayout.HelpBox(notice, MessageType.Info);
    }

    internal static void Select(string view)
    {
        activePanel = null;
        panelSample = null;
        Solo = null;
        View = view;
        Queue();
    }
    static DesktopController desktop;
    static StageCatalog catalog;
    internal static string error, notice;
    internal static string View { get => SessionState.GetString("Kaoline.View","Day"); set => SessionState.SetString("Kaoline.View",value); }

    static StudioPreview()
    {
        if (Application.isBatchMode) return;
        Queue();
        StudioManager.PreviewReady += () => { Restore(); Solo = null; desktop = null; Queue(); };
        EditorApplication.projectChanged += () => { desktop = null; Queue(); };
        Undo.undoRedoPerformed += Queue;
        EditorSceneManager.sceneOpened += (_,_) => Queue();
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode) { Restore(); Solo = null; desktop = null; }
            if (state == PlayModeStateChange.EnteredEditMode) Queue();
        };
        Selection.selectionChanged += FollowSelection;
        EditorApplication.delayCall += FollowSelection;
        static void FollowSelection()
        {
            if (Selection.activeGameObject && Selection.activeGameObject.TryGetComponent<StudioPanel>(out var part))
            {
                Inspect(part, PanelPreviewInspector.Sample(part));
            }
            else if (activePanel) Select(View);
        }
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
        Restore();
        var studio = UnityEngine.Object.FindAnyObjectByType<StudioManager>();
        if (!studio || !studio.document) return;
        // PanelRenderer delivers its first root on a player-loop tick, even in Edit Mode.
        if (studio.Root == null) UpdateIfIdle?.Invoke();
        if (studio.Root == null) return;
        try
        {
            var options = activePanel ? panelSample : null;
            var stage = options?.stage ? options.stage : Selected;
            if (!stage) { error = "스테이지를 다시 선택하세요."; return; }
            catalog = StageCatalog.Load();
            var screen = studio.Root;
            if (owner != studio || desktop == null || screen.Q("primary-layout") != null)
            {
                desktop = studio.Connect(catalog);
                owner = studio;
                desktop.Show();
                // Edit-mode previews are display-only, including controls with settings callbacks.
                screen.RegisterCallback<PointerDownEvent>(Block, TrickleDown.TrickleDown);
                screen.RegisterCallback<KeyDownEvent>(Block, TrickleDown.TrickleDown);
                screen.RegisterCallback<NavigationSubmitEvent>(Block, TrickleDown.TrickleDown);
            }
            notice = null;
            var view = activePanel ? PanelPreviewInspector.View(activePanel,options) : View;
            var config = Config(stage,view);
            if (activePanel && PanelPreviewInspector.HasStats(activePanel))
            {
                config.followers = options.followers;
                config.suspicion = options.suspicion;
            }
            if (options != null)
            {
                options.currentDay = Mathf.Clamp(options.currentDay,1,catalog.calendarDays);
                options.selectedDay = Mathf.Clamp(options.selectedDay,1,options.currentDay);
            }
            var sample = config.Start(catalog);
            try { desktop.Preview(sample, view, options); }
            catch (FormatException e) when (view == "Miss" && options == null)
            {
                desktop.Preview(config.Start(catalog), "Day");
                notice = e.Message + " 낮 피드를 표시합니다.";
            }
            ApplySolo(screen);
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

    internal static ScenePreviewConfig Config() => Config(Selected,View);
    static ScenePreviewConfig Config(StageAsset stage, string view) => new()
    {
        day = stage.stage.day, draft = StageLibrary.IsRegistered(stage) ? null : stage,
        suspicion = view == "Alert" ? 92 : Suspicion, followers = Followers,
        showGuide = view == "Guide" || view == "EmojiGuide", special = view == "Special",
        screen = view == "Title" ? ScenePreviewConfig.StartScreen.Title :
            (view == "Night" || view == "Replies" || view == "Summary" || view == "Ending" || view == "Special") ? ScenePreviewConfig.StartScreen.Night : ScenePreviewConfig.StartScreen.Day
    };

    static void VerifyControls()
    {
        var parts = owner.document.GetComponentsInChildren<StudioPanel>().ToDictionary(p => p.element);
        var prior = (Selected,View,Followers,Suspicion);
        var before = StageLibrary.Registered.Select(s => JsonUtility.ToJson(s.CreateDefinition())).ToArray();
        var second = StageLibrary.Registered[1];
        VisualElement Show(string id,PanelSample options)
        {
            Inspect(parts[id],options);
            Refresh();
            if (error != null) throw new Exception(id + " " + error);
            return desktop.Host;
        }
        void Check(bool ok,string id)
        {
            if (!ok) throw new Exception("패널 미리보기 오류 " + id);
        }
        foreach (var id in new[] { "title-screen","stage-screen","ending-screen","desktop-frame" })
            Check(!PanelPreviewInspector.CanIsolate(parts[id]),id);
        var guides = new[] { "guide-cut", "guide-move", "guide-emoji" };
        foreach (int index in new[] { 0, 1, 2, 0 })
        {
            var screen = Show("tutorial-layer",new PanelSample { tutorial = index });
            Check(screen.Query("tutorial-layer").ToList().Count == 1 &&
                screen.Q(guides[index])?.Q("guide-next") != null, guides[index]);
        }
        foreach (bool enabled in new[] { true,false })
        {
            Check(Show("title-screen",new PanelSample { hasSave = enabled }).Q("load-game").enabledSelf == enabled,"title");
            Check(Show("taskbar",new PanelSample { night = enabled, stage = second }).Q("clock")
                .ClassListContains("art-MoonIcon") == enabled,"clock");
            Check(Show("judgment",new PanelSample { success = enabled, stage = second })
                .Q(enabled ? "judge-next" : "retry-now") != null,"judgment");
            foreach (var asset in StageLibrary.Registered)
                Check((Show("upload-result",new PanelSample { bonus = enabled, stage = asset })
                    .Q("upload-bonus").Q(className:"art-Digits-Plus") != null) == enabled,"bonus " + asset.name);
        }
        var calendar = Show("stage-screen",new PanelSample { currentDay = 4, selectedDay = 3, followers = 123, suspicion = 80 });
        Check(calendar.Q("day-3").Q(className:"art-DateSelected") != null && calendar.Q("day-5") == null &&
            calendar.Q(className:"art-Alert") != null,"calendar");
        var status = Show("status",new PanelSample { followers = 123, suspicion = 80 });
        Check(status.Q<Label>("followers").text == "123" && status.Q("suspicion-icon").ClassListContains("art-Alert"),"status");
        Check(Show("layer-front-surveillance",new PanelSample { suspicion = 12 }).Q("watch-eye-1").style.display.value
            == DisplayStyle.None,"eye");
        Check(Show("app",new PanelSample { stage = second,scroll = .5f }).Q("timeline") != null,"feed");
        Check(Show("editor",new PanelSample { stage = second }).Q("draft-panel") != null,"editor");
        var puzzle = Show("puzzle",new PanelSample { pieceId = catalog.OnDay(1).trend.clueIds[0] });
        Check(puzzle.Query(className:"attached-piece").ToList().Count == 1,"scrap");
        var summary = Show("day-summary",new PanelSample { stage = second });
        var page = summary.Q(className:"art-TearFront");
        desktop.ScrubSummary(MotionProfile.Load(StudioMotion.Tear).Total);
        Check(page.style.display.value == DisplayStyle.None,"summary end");
        desktop.ScrubSummary(0);
        Check(page.style.display.value == DisplayStyle.Flex,"summary reset");
        foreach (var outcome in new[] { NightOutcome.Special, NightOutcome.Good, NightOutcome.Normal, NightOutcome.Bad })
            Check(Show("ending-screen",new PanelSample { outcome = outcome }).Q<Label>("night-title").text ==
                NightScene.Title(outcome),"ending");
        Check(prior == (Selected,View,Followers,Suspicion) &&
            before.SequenceEqual(StageLibrary.Registered.Select(s => JsonUtility.ToJson(s.CreateDefinition()))),"데이터 격리");
    }

    public static void Verify()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/SampleScene.unity")
            scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        UpdateIfIdle?.Invoke();
        StageBuildCheck.ValidateStudio(scene);
        var prior = Selected;
        var priorView = View;
        try
        {
            View = "Day";
            for (int i = 0; i < 10; i++)
            {
                Choose(StageLibrary.Registered[i % 2]);
                Refresh();
                if (error != null) throw new Exception(error);
                if (desktop.Host.Q("app") == null || desktop.Host.Q("puzzle") == null ||
                    desktop.Host.Query(className:"paper-slot").ToList().Count != 3 - Day)
                    throw new Exception("패널 또는 슬롯 수 오류");
            }
            Choose(StageLibrary.Registered[0]);
            foreach (var key in Keys)
            {
                View = key;
                Refresh();
                if (error != null) throw new Exception(key + " " + error);
                string guide = key switch
                {
                    "Guide" => "guide-cut", "MoveGuide" => "guide-move", "EmojiGuide" => "guide-emoji", _ => null
                };
                if (guide != null && desktop.Host.Q(guide)?.Q("guide-next") == null)
                    throw new Exception(key + " 안내 카드 또는 다음 버튼 누락");
                if (key == "Draft" && desktop.Host.Q("tutorial-layer") != null)
                    throw new Exception("글쓰기 미리보기에 안내가 남아 있습니다.");
            }
            foreach (var part in owner.document.GetComponentsInChildren<StudioPanel>())
            {
                Select(part.view);
                Refresh();
                if (error != null || part.Target == null) throw new Exception(part.name + " " + error);
                if (!PanelPreviewInspector.CanIsolate(part)) continue;
                for (int cycle = 0; cycle < 3; cycle++)
                {
                    Inspect(part, new PanelSample(), true);
                    Refresh();
                    if (error != null || Solo == null || hidden.Count == 0) throw new Exception(part.name + " 단독 보기 실패");
                    var saved = hidden.ToArray();
                    Select(part.view);
                    Refresh();
                    if (error != null || hidden.Count != 0 || part.Target == null ||
                        saved.Any(pair => pair.Key.style.display != pair.Value)) throw new Exception(part.name + " 복귀 실패");
                }
            }
            VerifyControls();
            Choose(StageLibrary.Registered[1]);
            View = "Miss";
            Refresh();
            if (error != null || notice == null || desktop.Host.Query(className:"paper-slot").ToList().Count != 1)
                throw new Exception("2일차 오답 미리보기 대체 화면 오류");
            if (scene.isDirty) throw new Exception("미리보기 중 씬이 변경됐습니다.");
            Debug.Log("Studio preview PASS");
        }
        finally { Choose(prior); Select(priorView); Refresh(); }
    }
}

[CustomEditor(typeof(StudioManager))]
public class StudioInspector : Editor
{
    public override void OnInspectorGUI()
    {
        EditorGUILayout.LabelField("설정", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            EditorGUI.BeginChangeCheck();
            var selectedStage = StageLibrary.Picker();
            var view = StudioPreview.ViewPicker(StudioPreview.View);
            StudioPreview.Followers = Mathf.Max(0,EditorGUILayout.IntField("팔로워",StudioPreview.Followers));
            StudioPreview.Suspicion = EditorGUILayout.IntSlider("의심도",StudioPreview.Suspicion,0,100);
            if (EditorGUI.EndChangeCheck())
            {
                if (view != StudioPreview.View) StudioPreview.Select(view);
                else StudioPreview.Queue();
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("조회 · 검증", EditorStyles.boldLabel);
            if (StudioPreview.Solo != null && GUILayout.Button("전체 구성으로 복귀")) StudioPreview.Select(StudioPreview.View);
            using (new EditorGUI.DisabledScope(!selectedStage))
            if (GUILayout.Button("선택한 스테이지에서 Play"))
            {
                SessionState.SetString("Kaoline.PlayOnce",JsonUtility.ToJson(StudioPreview.Config()));
                EditorApplication.EnterPlaymode();
            }
            StageLibrary.Draw(selectedStage);
            if (GUILayout.Button("UI 부품과 배치")) InterfaceArtWindow.Open();
        }
        StudioPreview.ShowMessage();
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
        if (!tool.studio || !tool.studio.document)
        {
            EditorGUILayout.HelpBox("작업실의 화면 연결을 확인하세요.", MessageType.Error);
            return;
        }
        if (tool.section == StudioTools.Section.Motion) motion.Draw();
        if (tool.section == StudioTools.Section.Interface)
        {
            EditorGUILayout.LabelField("편집",EditorStyles.boldLabel);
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
                EditorGUILayout.LabelField("설정",EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                var stage = StageLibrary.Picker();
                if (EditorGUI.EndChangeCheck()) StudioPreview.Select(StudioPreview.View);
                EditorGUILayout.LabelField("조회 · 검증",EditorStyles.boldLabel);
                StageLibrary.Draw(stage);
                StudioPreview.ShowMessage();
            }
        }
    }
}
