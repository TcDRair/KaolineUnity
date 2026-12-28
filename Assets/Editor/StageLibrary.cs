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
            var sample = new ScenePreviewConfig { draft = draft, screen = ScenePreviewConfig.StartScreen.Day };
            if (sample.Start(StageCatalog.Load()).Run.Stage.day != 3) throw new Exception("Draft preview");
            ChangeRegistration(draft,true);
            if (StageCatalog.Load().OnDay(3).id != draft.stage.id) throw new Exception("Registration");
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

    internal static void Draw()
    {
        foreach (var key in List.resources)
        {
            var item = At(key);
            if (!item) { EditorGUILayout.HelpBox("에셋 누락 " + key,MessageType.Error); continue; }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button($"{item.stage.day}일  {item.stage.title}")) Selection.activeObject = item;
                if (GUILayout.Button("복제",GUILayout.Width(56))) Duplicate(item);
            }
        }
        if (GUILayout.Button("문장 그림 검색 · 등록")) EditorWindow.GetWindow<WordArtEditor>("문장 그림");
        if (GUILayout.Button("전체 검증")) StageBuildCheck.Validate();
    }
}
