using System;
using System.IO;
using System.Linq;
using Kaoline;
using UnityEditor;
using UnityEngine;

internal static class StageLibrary
{
    const string Root = StudioSetup.Folder;
    const string ListPath = Root + "StageList.json";
    const string Drafts = "Assets/StageDrafts/";
    const string Stages = Root + "Stages/";

    internal static StageCatalog List => StageCatalog.Read<StageCatalog>("StageList");
    internal static StageAsset At(string key) => AssetDatabase.LoadAssetAtPath<StageAsset>(Root + key + ".asset");
    internal static string Key(StageAsset asset)
    {
        var path = AssetDatabase.GetAssetPath(asset);
        return path.StartsWith(Root,StringComparison.Ordinal) ? path.Substring(Root.Length,path.Length - Root.Length - 6) : "";
    }

    static void Write(StageCatalog list)
    {
        File.WriteAllText(ListPath,JsonUtility.ToJson(list,true) + "\n");
        AssetDatabase.ImportAsset(ListPath,ImportAssetOptions.ForceSynchronousImport);
    }

    // Keep the JSON examples as read-only fixtures for legacy save and content tests.
    public static void Migrate()
    {
        var list = List;
        Directory.CreateDirectory(Stages);
        AssetDatabase.Refresh();
        for (int i = 0; i < list.resources.Length; i++)
        {
            var key = list.resources[i];
            if (At(key)) continue;
            var stage = StageCatalog.Read<StageDefinition>(key);
            var asset = ScriptableObject.CreateInstance<StageAsset>();
            asset.stage = stage;
            var path = Stages + key + ".asset";
            if (File.Exists(path)) throw new IOException(path);
            AssetDatabase.CreateAsset(asset,path);
            list.resources[i] = "Stages/" + key;
        }
        AssetDatabase.SaveAssets();
        list.Initialize(list.resources.Select(key => At(key).CreateDefinition()));
        Write(list);
        StageBuildCheck.Validate();
    }

    internal static StageAsset Duplicate(StageAsset source)
    {
        var catalog = StageCatalog.Load();
        var copy = source ? UnityEngine.Object.Instantiate(source) : ScriptableObject.CreateInstance<StageAsset>();
        if (!source) copy.stage = catalog.Default;
        copy.stage.day = catalog.Stages.Max(s => s.day) + 1;
        copy.stage.order = catalog.Stages.Max(s => s.order) + 1;
        copy.stage.id = $"day-{copy.stage.day:00}";
        copy.stage.title += " · 초안";
        Directory.CreateDirectory(Drafts);
        AssetDatabase.Refresh();
        AssetDatabase.CreateAsset(copy,AssetDatabase.GenerateUniqueAssetPath(Drafts + copy.stage.id + ".asset"));
        Selection.activeObject = copy;
        return copy;
    }

    internal static void Validate(StageAsset asset)
    {
        StageCatalog.ValidateStage(asset.CreateDefinition(),StageCatalog.Read<WordIndex>("WordIndex"));
    }

    internal static void ChangeRegistration(StageAsset asset, bool add)
    {
        var list = List;
        var path = AssetDatabase.GetAssetPath(asset);
        var stages = list.resources.Select(At).ToList();
        if (stages.Any(s => !s)) throw new InvalidOperationException("등록 목록의 StageAsset 경로를 확인하세요.");
        if (add)
        {
            if (stages.Contains(asset) || asset.stage.day != stages.Count + 1)
                throw new InvalidOperationException($"다음 날짜는 {stages.Count+1}일입니다. 등록 여부와 날짜를 확인하세요.");
            stages.Add(asset);
        }
        else
        {
            if (stages.Count <= 1 || stages.Last() != asset) throw new InvalidOperationException("마지막 날짜부터 해제하세요.");
            stages.RemoveAt(stages.Count - 1);
        }
        list.Initialize(stages.Select(s => s.CreateDefinition()));
        var folder = add ? Stages : Drafts;
        Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
        var next = path.StartsWith(folder,StringComparison.Ordinal) ? path :
            AssetDatabase.GenerateUniqueAssetPath(folder + Path.GetFileName(path));
        var original = File.ReadAllBytes(ListPath);
        if (path != next)
        {
            var error = AssetDatabase.MoveAsset(path,next);
            if (error.Length != 0) throw new IOException(error);
        }
        try
        {
            list.resources = stages.Select(Key).ToArray();
            Write(list);
            StageCatalog.Load();
        }
        catch
        {
            File.WriteAllBytes(ListPath,original);
            if (next != path) AssetDatabase.MoveAsset(next,path);
            AssetDatabase.ImportAsset(ListPath);
            throw;
        }
        registered = null;
        StudioPreview.Draft = null;
        StudioPreview.Day = add ? asset.stage.day : stages.Count;
        StudioPreview.Queue();
    }

    public static void Verify()
    {
        var original = File.ReadAllBytes(ListPath);
        var stages = StageCatalog.Load().Stages;
        if (stages.Length != 2) throw new InvalidOperationException("Two-day fixture required");
        var draft = Duplicate(At(List.resources[1]));
        try
        {
            // Exercise the same fields as a planner editing the temporary berry copy.
            var posts = draft.stage.posts;
            (posts[0].comments, posts[1].comments) = (posts[1].comments, posts[0].comments);
            (posts[0].clues[0].media, posts[1].clues[0].media) = (posts[1].clues[0].media, posts[0].clues[0].media);
            draft.stage.trend.slots = new[] { ScrapKind.Image };
            draft.stage.trend.clueIds = new[] { posts[0].clues[0].id };
            EditorUtility.SetDirty(draft);
            AssetDatabase.SaveAssetIfDirty(draft);
            var sample = new ScenePreviewConfig { draft = draft, screen = ScenePreviewConfig.StartScreen.Day };
            if (sample.Start(StageCatalog.Load()).Run.Stage.day != 3) throw new Exception("Draft preview");
            ChangeRegistration(draft,true);
            var registered = StageCatalog.Load().OnDay(3);
            if (registered.id != draft.stage.id ||
                registered.posts[0].comments[0].words != stages[1].posts[1].comments[0].words ||
                registered.FindPiece(registered.trend.clueIds[0]).media != stages[1].posts[1].clues[0].media)
                throw new Exception("Registration");
            ChangeRegistration(draft,false);
            if (StageCatalog.Load().Stages.Length != 2) throw new Exception("Restore");
            Debug.Log("Stage roundtrip PASS");
        }
        finally
        {
            File.WriteAllBytes(ListPath,original);
            AssetDatabase.ImportAsset(ListPath);
            AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(draft));
        }
    }

    static StageAsset[] registered;

    static StageLibrary() => EditorApplication.projectChanged += () => registered = null;

    internal static StageAsset Picker()
    {
        if (registered == null || registered.Any(item => !item))
            registered = List.resources.Select(At).ToArray();
        if (registered.Length == 0 || registered.Any(item => !item))
        {
            EditorGUILayout.HelpBox("등록된 스테이지와 에셋 경로를 확인하세요.", MessageType.Error);
            return null;
        }

        var draft = StudioPreview.Draft;
        int index = draft ? Array.IndexOf(registered, draft) :
            Array.FindIndex(registered, item => item.stage.day == StudioPreview.Day);
        var names = registered.Select(item => $"{item.stage.day}일 · {item.stage.title}").ToList();
        if (draft && index < 0)
        {
            index = names.Count;
            names.Add("초안 · " + draft.stage.title);
        }
        int choice = EditorGUILayout.Popup("스테이지", index, names.ToArray());
        if (choice != index && choice >= 0 && choice < registered.Length)
        {
            StudioPreview.Day = registered[choice].stage.day;
            StudioPreview.Draft = null;
            draft = null;
        }
        var asset = (StageAsset)EditorGUILayout.ObjectField("작업 중인 스테이지", draft, typeof(StageAsset), false);
        if (asset != draft)
        {
            if (asset && registered.Contains(asset))
            {
                StudioPreview.Day = asset.stage.day;
                asset = null;
            }
            StudioPreview.Draft = asset;
        }
        return asset ? asset : registered.FirstOrDefault(item => item.stage.day == StudioPreview.Day);
    }

    internal static void Draw(StageAsset item)
    {
        using (new EditorGUI.DisabledScope(!item))
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("스테이지 편집")) Selection.activeObject = item;
            if (GUILayout.Button("다음 일차로 복제")) Duplicate(item);
        }
        if (GUILayout.Button("문장 그림 검색 · 등록")) EditorWindow.GetWindow<WordArtEditor>("문장 그림");
        if (GUILayout.Button("전체 검증"))
        {
            StageBuildCheck.ValidateStudio(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            StageBuildCheck.Validate();
            EditorUtility.DisplayDialog("전체 검증", "화면 연결, 연출, 스테이지, 문장 그림 검증을 통과했습니다.", "확인");
        }
    }
}
