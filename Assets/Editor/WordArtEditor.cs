using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kaoline;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Binding = Kaoline.StageAsset.MediaBinding;

internal sealed class WordArtEditor : EditorWindow
{
    const string FileName = StudioSetup.Folder + "WordIndex.json";
    sealed class Usage
    {
        public StageAsset[] stages;
        public Object source;
        public int category;
        public string path, body, key, faceId;
        public bool UsedIn(StageAsset asset) => stages.Contains(asset) &&
            (faceId == null || !asset.disabledFaces.Contains(faceId));
        public string Label => Categories[category] + " · " + string.Join(", ", stages.Select(a => a.name)) +
            " · " + source.name + " · " + path.Replace(".Array.data", "");
    }

    readonly List<Usage> usages = new();
    readonly Dictionary<string, Texture2D> pictures = new();
    Texture2D[] unregistered = Array.Empty<Texture2D>();
    WordIndex index;
    StageAsset stage;
    string targetPath, snapshot, filter = "", editKey, editSnapshot, textValue = "", status;
    Texture2D image, originalImage;
    Vector2 scroll;
    bool all, editing;
    Object targetSource;
    int issue, category;
    bool dark;
    float height = 118;
    static readonly string[] Categories = { "전체 사용처", "이모지", "카오모지", "스테이지 내 텍스트", "미사용" };

    internal static int Category(SerializedProperty field)
    {
        var path = field.propertyPath;
        var emoji = field.serializedObject.FindProperty(path.Substring(0, path.LastIndexOf('.') + 1) + "emoji");
        return emoji == null ? 3 : emoji.boolValue ? 1 : 2;
    }
    static readonly string[] Issues = { "모두", "미등록", "그림 누락", "원문 불일치" };

    internal static void Open(StageAsset asset) => Open(asset, null);
    internal static void Open(StageAsset asset, string path) => Open(asset, asset, path);
    internal static void Open(StageAsset asset, Object source, string path)
    {
        var window = GetWindow<WordArtEditor>("문장 그림");
        window.stage = asset;
        window.targetPath = path;
        window.targetSource = source;
        window.category = 0;
        window.snapshot = path == null ? null : EditorJsonUtility.ToJson(source);
        window.all = !asset || path != null;
        window.issue = 0;
        window.editing = false;
        window.filter = "";
        window.status = null;
        window.scroll = Vector2.zero;
        if (path != null) StudioPreview.Choose(asset);
        window.Refresh();
        window.Focus();
    }

    void OnEnable()
    {
        minSize = new Vector2(310, 320);
        Undo.undoRedoPerformed += Refresh;
        Refresh();
    }

    void OnDisable() => Undo.undoRedoPerformed -= Refresh;
    void OnProjectChange() => Refresh();
    void OnFocus() => Refresh();
    void OnSelectionChange()
    {
        if (Selection.activeObject is StageAsset selected && selected != stage)
            Open(selected);
    }

    void Refresh()
    {
        index = StageCatalog.Read<WordIndex>("WordIndex");
        usages.Clear();
        var owners = StageArtMigration.Stages.SelectMany(a => StageArtMigration.Sources(a)
            .Where(o => o).Select(o => (source: o, stage: a))).GroupBy(pair => pair.source);
        foreach (var group in owners)
        {
            var stages = group.Select(pair => pair.stage).Distinct().ToArray();
            using var serialized = new SerializedObject(group.Key);
            foreach (var field in StageArtMigration.Fields(serialized).Where(f => StageArtMigration.IsWord(f.name)))
            {
                var body = StageArtMigration.Body(field);
                if (string.IsNullOrEmpty(body) && string.IsNullOrEmpty(field.stringValue) &&
                    !(group.Key == targetSource && field.propertyPath == targetPath)) continue;
                var path = field.propertyPath;
                string faceId = group.Key is FaceLibrary ?
                    serialized.FindProperty(path.Substring(0,path.LastIndexOf('.')+1) + "id")?.stringValue : null;
                usages.Add(new Usage { stages = stages, source = group.Key, category = Category(field),
                    faceId = faceId, path = path, body = body, key = field.stringValue });
            }
        }
        var library = StageArtMigration.Library;
        var bindings = library ? library.entries : Array.Empty<Binding>();
        pictures.Clear();
        foreach (var key in index.entries.Select(e => e.key).Concat(usages.Select(u => u.key)).Distinct())
            pictures[key] = StageArtMigration.Lookup(bindings, "Words", key);
        var registered = index.entries.Select(e => pictures[e.key]).ToHashSet();
        unregistered = AssetDatabase.FindAssets("t:Texture2D", new[] { StageArtMigration.Words.TrimEnd('/') })
            .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
            .Where(p => p.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            .Select(p => AssetDatabase.LoadAssetAtPath<Texture2D>(p))
            .Where(t => t && !registered.Contains(t)).ToArray();
        Repaint();
    }

    Usage Target => usages.FirstOrDefault(u => u.stages.Contains(stage) && u.source == targetSource && u.path == targetPath);

    void Apply(WordEntry entry)
    {
        Refresh();
        var usage = Target;
        if (!stage || usage == null || !targetSource || snapshot != EditorJsonUtility.ToJson(targetSource) || StudioPreview.Selected != stage)
            throw new InvalidOperationException("대상이 변경되었습니다. 문장 필드에서 다시 열어 주세요.");
        var current = StageCatalog.Read<WordIndex>("WordIndex").entries.Single(e => e.key == entry.key);
        if (current.body != entry.body || (usage.body != null && usage.body != current.body) ||
            !string.Equals(current.sha256, StageArtMigration.Hash(pictures[entry.key]), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("원문 또는 그림이 변경되었습니다. 공용 그림을 확인하세요.");
        if (usage.stages.Length > 1 && !EditorUtility.DisplayDialog("공유 원본에 적용", usage.Label, "적용", "취소")) return;
        if (!targetSource || snapshot != EditorJsonUtility.ToJson(targetSource) ||
            !StageArtMigration.Sources(stage).Contains(targetSource))
            throw new InvalidOperationException("원본 연결이 변경되었습니다. 다시 열어 주세요.");
        using var serialized = new SerializedObject(targetSource);
        var field = serialized.FindProperty(targetPath);
        if (field == null || field.stringValue != usage.key || StageArtMigration.Body(field) != usage.body)
            throw new InvalidOperationException("문장 위치를 다시 확인하세요.");
        Undo.SetCurrentGroupName("문장 그림 적용");
        field.stringValue = entry.key;
        serialized.ApplyModifiedProperties();
        targetPath = null;
        AssetDatabase.SaveAssetIfDirty(targetSource);
        Saved(usage.stages);
    }

    void Saved(IEnumerable<StageAsset> affected)
    {
        Refresh();
        StudioPreview.Queue();
        status = "저장 완료";
        try
        {
            StageArtMigration.ValidateWords();
            foreach (var asset in affected.Distinct()) StageLibrary.Validate(asset);
        }
        catch (Exception e) { status += " · 검증 필요\n" + e.Message; }
    }

    void Save()
    {
        var hash = StageArtMigration.Hash(image);
        var key = editKey ?? Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(image));
        var original = File.ReadAllText(FileName);
        var fresh = JsonUtility.FromJson<WordIndex>(original);
        var matches = fresh.entries.Where(e => string.Equals(e.key, key, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(textValue) ||
            matches.Length != (editKey == null ? 0 : 1) ||
            fresh.entries.Any(e => e.key != key && string.Equals(e.sha256, hash, StringComparison.OrdinalIgnoreCase)))
            throw new FormatException("빈 키·원문 또는 중복 키·PNG 해시를 확인하세요.");
        var library = StageArtMigration.Library;
        var before = library ? library.entries.ToArray() : Array.Empty<Binding>();
        if (before.Count(b => b.key == key) > (editKey == null ? 0 : 1) ||
            before.Any(b => b.key != key && b.image == image))
            throw new FormatException("이미 연결된 키 또는 그림입니다.");
        if (editKey != null && (JsonUtility.ToJson(matches[0]) != editSnapshot ||
            StageArtMigration.Lookup(before, "Words", key) != originalImage))
            throw new InvalidOperationException("공용 원문이 변경되었습니다. 다시 열어 주세요.");
        Refresh();
        var used = usages.Where(u => u.key == key).ToArray();
        var affected = used.SelectMany(u => u.stages).Distinct().ToArray();
        var impact = $"{affected.Length}개 스테이지 · {used.Length}개 문장\n" +
            string.Join("\n", affected.Select(a => a.name + " · " + used.Count(u => u.stages.Contains(a)) + "개"));
        if (!EditorUtility.DisplayDialog(editKey == null ? "새 그림 등록" : "공용 그림 수정",
            key + "\n" + textValue + "\n" + impact + "\n각 문장의 원문은 유지됩니다.", "저장", "취소")) return;

        if (File.ReadAllText(FileName) != original || StageArtMigration.Library != library ||
            (library && !library.entries.SequenceEqual(before)) || StageArtMigration.Hash(image) != hash)
            throw new InvalidOperationException("저장 중 원본이 변경되었습니다. 다시 확인하세요.");
        var entry = editKey == null ? new WordEntry { key = key } : matches[0];
        if (editKey == null) fresh.entries = fresh.entries.Append(entry).ToArray();
        entry.body = textValue;
        entry.sha256 = hash;
        var after = before.Where(b => b.key != key).Append(new Binding { key = key, image = image }).ToArray();
        try
        {
            File.WriteAllText(FileName, JsonUtility.ToJson(fresh, true) + "\n");
            AssetDatabase.ImportAsset(FileName, ImportAssetOptions.ForceSynchronousImport);
            StageArtMigration.SaveLibrary(after);
        }
        catch
        {
            File.WriteAllText(FileName, original);
            AssetDatabase.ImportAsset(FileName, ImportAssetOptions.ForceSynchronousImport);
            if (library) StageArtMigration.SaveLibrary(before);
            throw;
        }
        editing = false;
        scroll = Vector2.zero;
        all = true;
        category = 0;
        filter = key;
        issue = 0;
        Saved(affected);
    }

    void Edit(WordEntry entry)
    {
        scroll = Vector2.zero;
        editing = true;
        editKey = entry?.key;
        editSnapshot = entry == null ? null : JsonUtility.ToJson(entry);
        originalImage = image = entry == null ? null : pictures[entry.key];
        textValue = entry?.body ?? Target?.body ?? "";
        status = null;
    }

    void OnGUI()
    {
        try { Draw(); }
        catch (Exception e) when (!(e is ExitGUIException)) { status = e.Message; Repaint(); }
    }

    void Draw()
    {
        var target = Target;
        using (new EditorGUILayout.HorizontalScope())
        {
            if (stage)
            {
                var next = GUILayout.Toolbar(all ? 1 : 0, new[] { "선택 스테이지", "전체 검색" }) == 1;
                if (next != all) { all = next; scroll = Vector2.zero; }
            }
            if (GUILayout.Button("새 그림 등록")) Edit(null);
        }
        if (stage && !all) GUILayout.Label(stage.name, EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        filter = EditorGUILayout.TextField("키 · 원문 · 사용처", filter);
        category = EditorGUILayout.Popup("사용처", category, Categories);
        issue = GUILayout.Toolbar(issue, Issues);
        if (EditorGUI.EndChangeCheck()) scroll = Vector2.zero;
        ArtPreview.Controls(ref height, ref dark);
        using var view = new EditorGUILayout.ScrollViewScope(scroll);
        scroll = view.scrollPosition;
        if (target != null) EditorGUILayout.HelpBox(target.Label + "\n" + target.body, MessageType.Info);
        if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.Info);
        if (editing)
        {
            EditorGUILayout.LabelField(editKey == null ? "새 그림 등록" : "공용 그림 수정 · " + editKey, EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                image = (Texture2D)EditorGUILayout.ObjectField(image, typeof(Texture2D), false, GUILayout.Width(96), GUILayout.Height(64));
                textValue = EditorGUILayout.TextArea(textValue, GUILayout.Height(64));
            }
            if (image) ArtPreview.Draw(image, height, dark);
            EditorGUILayout.LabelField(StageArtMigration.Words + " 아래 PNG");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("취소")) editing = false;
                using (new EditorGUI.DisabledScope(!image || string.IsNullOrWhiteSpace(textValue)))
                    if (GUILayout.Button("영향 확인 후 저장")) Save();
            }
        }
        if ((all || !stage) && (category == 0 || category == 4) && (issue == 0 || issue == 1))
        foreach (var png in unregistered)
        {
            if (!png.name.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
            ArtPreview.Draw(png, height, dark);
            using var row = new EditorGUILayout.HorizontalScope();
            GUILayout.Label(png.name + " · 미등록 PNG");
            if (GUILayout.Button("새 그림 등록", GUILayout.Width(96))) { Edit(null); image = png; }
        }
        if (category == 4 && !all && stage)
            EditorGUILayout.HelpBox("미사용 그림은 전체 검색에서 확인하세요.", MessageType.Info);
        var scope = usages.Where(u => all || !stage || u.UsedIn(stage)).Where(u => category == 0 || category == u.category).ToArray();
        var keys = scope.Select(u => u.key);
        if ((all || !stage) && (category == 0 || category == 4))
            keys = keys.Concat(index.entries.Where(e => category == 0 || !usages.Any(u => u.key == e.key)).Select(e => e.key));
        var link = new GUIStyle(EditorStyles.linkLabel) { wordWrap = true, fixedHeight = 0 };
        foreach (var key in keys.Distinct().OrderByDescending(k => target != null &&
                     index.entries.Any(e => e.key == k && e.body == target.body)))
        {
            var entry = index.entries.FirstOrDefault(e => e.key == key);
            var uses = scope.Where(u => u.key == key).ToArray();
            var texture = pictures[key];
            bool mismatch = entry != null && uses.Any(u => u.body != null && u.body != entry.body);
            if (issue == 1 && entry != null || issue == 2 && texture || issue == 3 && !mismatch) continue;
            if (!(key + " " + entry?.body + " " + string.Join(" ", uses.Select(u => u.Label + " " + u.body)))
                .Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
            using var box = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            if (texture) ArtPreview.Draw(texture, height, dark);
            GUILayout.Label(key + "  " + (entry?.body ?? "미등록") + (!texture ? " · 그림 누락" : ""), EditorStyles.wordWrappedLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (entry != null && GUILayout.Button("공용 수정", GUILayout.Width(76))) Edit(entry);
                if (target != null && entry != null)
                {
                    using var disabled = new EditorGUI.DisabledScope(!texture || target.body != null && target.body != entry.body);
                    if (GUILayout.Button("선택한 문장에 적용", GUILayout.Width(126))) { Apply(entry); GUIUtility.ExitGUI(); }
                }
            }
            foreach (var use in uses)
            {
                bool wrong = entry != null && use.body != null && use.body != entry.body;
                if (issue == 3 && !wrong) continue;
                if (GUILayout.Button(use.Label + (wrong ? " · 원문 불일치 " : " · ") + use.body, link))
                {
                    var owner = use.stages.Contains(stage) ? stage : use.stages[0];
                    Selection.activeObject = owner;
                    Open(owner, use.source, use.path);
                    GUIUtility.ExitGUI();
                }
            }
        }
    }
}
