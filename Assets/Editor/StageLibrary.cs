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

    const string CampaignPath = Root + "Campaign.asset";
    static CampaignStages Campaign => AssetDatabase.LoadAssetAtPath<CampaignStages>(CampaignPath);
    internal static StageAsset[] Registered => Campaign ? Campaign.stages : List.resources.Select(At).ToArray();
    internal static bool IsRegistered(StageAsset stage) => stage && Registered.Contains(stage);

    public static void CreateCampaign()
    {
        if (Campaign) return;
        var list = List;
        var items = list.resources.Select(At).ToArray();
        if (items.Any(item => !item)) throw new InvalidOperationException("등록 목록의 경로를 확인하세요.");
        list.Initialize(items.Select(item => item.CreateDefinition()));
        var campaign = ScriptableObject.CreateInstance<CampaignStages>();
        campaign.stages = items;
        AssetDatabase.CreateAsset(campaign,CampaignPath);
    }

    static void SetStages(StageAsset[] items)
    {
        var campaign = Campaign;
        campaign.stages = items;
        EditorUtility.SetDirty(campaign);
        AssetDatabase.SaveAssetIfDirty(campaign);
    }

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
        StageArtMigration.Apply();
        StageContentMigration.Apply();
        StageBuildCheck.Validate();
    }

    internal static StageAsset Duplicate(StageAsset source)
    {
        var catalog = StageCatalog.Load();
        if (!source) source = Registered.FirstOrDefault(s => s && s.stage.id == catalog.primary);
        if (!source || !source.sharedContent) throw new InvalidOperationException("공용 콘텐츠 이전 후 원본 스테이지를 선택하세요.");
        var copy = UnityEngine.Object.Instantiate(source);
        copy.stage.day = catalog.Stages.Max(s => s.day) + 1;
        copy.stage.order = catalog.Stages.Max(s => s.order) + 1;
        copy.stage.id = $"day-{copy.stage.day:00}";
        copy.stage.title += " · 초안";
        Directory.CreateDirectory(Drafts);
        AssetDatabase.Refresh();
        AssetDatabase.CreateAsset(copy,AssetDatabase.GenerateUniqueAssetPath(Drafts + copy.stage.id + ".asset"));
        StudioPreview.Choose(copy);
        Selection.activeObject = copy;
        return copy;
    }

    internal static PostAsset AddPost(StageAsset asset, int replace = -1, bool select = true)
    {
        var item = replace >= 0 ? UnityEngine.Object.Instantiate(asset.posts[replace]) :
            ScriptableObject.CreateInstance<PostAsset>();
        if (replace < 0)
        {
            item.post.id = "post-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            item.post.time = "09:00";
        }
        var root = StageContentMigration.Root;
        if (!AssetDatabase.IsValidFolder(root)) AssetDatabase.CreateFolder("Assets", "StageContent");
        var path = AssetDatabase.GenerateUniqueAssetPath($"{root}/{asset.name}_Post.asset");
        AssetDatabase.CreateAsset(item, path);
        if (!EditorUtility.IsPersistent(item)) throw new IOException(path);
        Undo.RecordObject(asset, "게시물 연결");
        if (replace >= 0) asset.posts[replace] = item;
        else asset.posts.Add(item);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
        if (select) Selection.activeObject = item;
        return item;
    }

    internal static void Validate(StageAsset asset)
    {
        StageCatalog.ValidateStage(asset.CreateDefinition(),StageCatalog.Read<WordIndex>("WordIndex"));
        if (asset.sharedContent) StageContentMigration.ValidateReferences(asset, EditorUtility.IsPersistent(asset));
    }

    internal static void ChangeRegistration(StageAsset asset, bool add)
    {
        var list = List;
        var path = AssetDatabase.GetAssetPath(asset);
        CreateCampaign();
        var before = Registered;
        var stages = before.ToList();
        if (stages.Any(s => !s)) throw new InvalidOperationException("등록 목록의 StageAsset 경로를 확인하세요.");
        if (add)
        {
            StageContentMigration.ValidateReferences(asset);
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
            SetStages(stages.ToArray());
            Write(list);
            StageCatalog.Load();
        }
        catch
        {
            SetStages(before);
            File.WriteAllBytes(ListPath,original);
            if (next != path) AssetDatabase.MoveAsset(next,path);
            AssetDatabase.ImportAsset(ListPath);
            throw;
        }
        StudioPreview.Choose(asset);
    }

    public static void Verify()
    {
        var original = File.ReadAllBytes(ListPath);
        var stages = StageCatalog.Load().Stages;
        if (stages.Length < 2) throw new InvalidOperationException("At least two-day fixture required");
        int count = stages.Length;
        int nextDay = count + 1;
        var prior = StudioPreview.Selected;
        var saved = Registered;
        var draft = Duplicate(saved[1]);
        var temporary = new System.Collections.Generic.List<PostAsset>();
        try
        {
            // Exercise the same fields as a planner editing the temporary berry copy.
            if (!draft.posts.SequenceEqual(saved[1].posts)) throw new Exception("Shared posts");
            var emoji = stages[1].faces.First(f => f.emoji);
            draft.disabledFaces.Add(emoji.id);
            if (draft.CreateDefinition().FindFace(emoji.id) != null || saved[1].CreateDefinition().FindFace(emoji.id) == null)
                throw new Exception("Stage symbol isolation");
            draft.disabledFaces.Remove(emoji.id);
            temporary.Add(AddPost(draft, 0, false));
            temporary.Add(AddPost(draft, 1, false));
            var posts = draft.Feed.ToArray();
            // Leave the second comment with its inline strawberry clue.
            (posts[0].comments[0], posts[1].comments[0]) = (posts[1].comments[0], posts[0].comments[0]);
            (posts[0].clues[0].media, posts[1].clues[0].media) = (posts[1].clues[0].media, posts[0].clues[0].media);
            (temporary[0].media, temporary[1].media) = (temporary[1].media, temporary[0].media);
            foreach (var item in temporary)
            {
                EditorUtility.SetDirty(item);
                AssetDatabase.SaveAssetIfDirty(item);
            }
            draft.stage.trend.slots = new[] { ScrapKind.Image };
            draft.stage.trend.clueIds = new[] { posts[0].clues[0].id };
            EditorUtility.SetDirty(draft);
            AssetDatabase.SaveAssetIfDirty(draft);
            var sample = new ScenePreviewConfig { draft = draft, screen = ScenePreviewConfig.StartScreen.Day };
            if (sample.Start(StageCatalog.Load()).Run.Stage.day != nextDay) throw new Exception("Draft preview");
            ChangeRegistration(draft,true);
            var registered = StageCatalog.Load().OnDay(nextDay);
            if (registered.id != draft.stage.id ||
                registered.posts[0].comments[0].words != stages[1].posts[1].comments[0].words ||
                registered.FindPiece(registered.trend.clueIds[0]).media != stages[1].posts[1].clues[0].media)
                throw new Exception("Registration");
            ChangeRegistration(draft,false);
            if (StageCatalog.Load().Stages.Length != count) throw new Exception("Restore");
            Debug.Log("Stage roundtrip PASS");
        }
        finally
        {
            File.WriteAllBytes(ListPath,original);
            AssetDatabase.ImportAsset(ListPath);
            SetStages(saved);
            StudioPreview.Choose(prior);
            AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(draft));
            foreach (var item in temporary) AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(item));
        }
    }

    internal static StageAsset Picker()
    {
        var current = StudioPreview.Selected;
        using (new EditorGUILayout.HorizontalScope())
        {
            var next = (StageAsset)EditorGUILayout.ObjectField("스테이지", current, typeof(StageAsset), false);
            if (next != current) StudioPreview.Choose(next);
            if (EditorGUILayout.DropdownButton(new GUIContent("목록"),FocusType.Keyboard,GUILayout.Width(54)))
            {
                var menu = new GenericMenu();
                var registered = Registered;
                var all = AssetDatabase.FindAssets("t:StageAsset",new[] { "Assets" })
                    .Select(id => AssetDatabase.LoadAssetAtPath<StageAsset>(AssetDatabase.GUIDToAssetPath(id)));
                foreach (var item in all.Where(a => a).OrderBy(a => !registered.Contains(a)).ThenBy(a => a.stage.day))
                {
                    string label = registered.Contains(item) ? "캠페인/" : "초안/";
                    label += $"{item.stage.day}일 · {item.stage.title?.Replace("/", "／")} ({item.name})";
                    menu.AddItem(new GUIContent(label),
                        item == current, () => StudioPreview.Choose(item));
                }
                menu.ShowAsContext();
            }
        }
        var selected = StudioPreview.Selected;
        if (selected) EditorGUILayout.LabelField($"{selected.stage.day}일 · {selected.stage.title}",
            IsRegistered(selected) ? "캠페인" : "초안");
        else EditorGUILayout.HelpBox("스테이지를 선택하세요.",MessageType.Warning);
        return selected;
    }

    internal static void Draw(StageAsset item)
    {
        if (GUILayout.Button("전체 검증"))
        {
            StageBuildCheck.ValidateStudio(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            StageBuildCheck.Validate();
            EditorUtility.DisplayDialog("전체 검증", "화면 연결, 연출, 스테이지, 문장 그림 검증을 통과했습니다.", "확인");
        }
        EditorGUILayout.LabelField("편집",EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(!item))
        {
            if (GUILayout.Button("스테이지 편집")) Selection.activeObject = item;
            if (GUILayout.Button("문장 그림 관리")) WordArtEditor.Open(item);
            if (GUILayout.Button("다음 일차로 복제")) Duplicate(item);
        }
    }
}
