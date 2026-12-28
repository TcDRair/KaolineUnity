using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Kaoline;
using UnityEditor;
using UnityEngine;
using Binding = Kaoline.StageAsset.MediaBinding;

public static class StageArtMigration
{
    internal const string Words = StudioSetup.Folder + "Words/";
    internal const string LibraryPath = StudioSetup.Folder + "WordArtLibrary.asset";
    internal static WordArtLibrary Library => AssetDatabase.LoadAssetAtPath<WordArtLibrary>(LibraryPath);
    internal static IEnumerable<StageAsset> Stages => AssetDatabase.FindAssets("t:StageAsset", new[] { "Assets" })
        .Select(guid => AssetDatabase.LoadAssetAtPath<StageAsset>(AssetDatabase.GUIDToAssetPath(guid))).Where(s => s);

    internal static bool IsWord(string name) => name == "words" || name == "responseWords";
    internal static bool IsMedia(string name) => name == "media" || name == "avatar" || name == "resultMedia";

    internal static IEnumerable<UnityEngine.Object> Sources(StageAsset stage)
    {
        yield return stage;
        if (!stage.sharedContent) yield break;
        foreach (var post in stage.posts.Where(p => p).Distinct()) yield return post;
        if (stage.symbols) yield return stage.symbols;
    }

    internal static IEnumerable<SerializedProperty> Fields(SerializedObject serialized)
    {
        var field = serialized.FindProperty(serialized.targetObject switch
        {
            PostAsset => "post", FaceLibrary => "faces", _ => "stage"
        });
        var end = field.GetEndProperty();
        while (field.Next(true) && !SerializedProperty.EqualContents(field, end))
            if (field.propertyType == SerializedPropertyType.String && (IsWord(field.name) || IsMedia(field.name)))
                yield return field.Copy();
    }

    internal static string Body(SerializedProperty field)
    {
        var path = field.propertyPath;
        var sibling = path.Substring(0, path.LastIndexOf('.') + 1) + (field.name == "responseWords" ? "response" : "body");
        return field.serializedObject.FindProperty(sibling)?.stringValue;
    }

    internal static string Hash(Texture2D image)
    {
        var path = AssetDatabase.GetAssetPath(image);
        if (!image || !path.StartsWith(Words, StringComparison.Ordinal) ||
            !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
            throw new FormatException(Words + " 아래 PNG가 필요합니다. " + path);
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "");
    }

    internal static Texture2D Lookup(Binding[] bindings, string folder, string key)
    {
        foreach (var binding in bindings)
            if (binding.key == key) return binding.image;
        return string.IsNullOrEmpty(key) ? null : Resources.Load<Texture2D>("Kaoline/" + folder + "/" + key);
    }

    internal static WordArtLibrary SaveLibrary(Binding[] entries)
    {
        var library = Library;
        if (!library)
        {
            if (File.Exists(LibraryPath)) throw new IOException(LibraryPath + " 파일 형식을 확인하세요.");
            library = ScriptableObject.CreateInstance<WordArtLibrary>();
            library.entries = entries;
            AssetDatabase.CreateAsset(library, LibraryPath);
        }
        else
        {
            library.entries = entries;
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
        }
        return library;
    }

    internal static void ValidateWords()
    {
        var library = Library;
        var bindings = library ? library.entries : Array.Empty<Binding>();
        var entries = StageCatalog.Read<WordIndex>("WordIndex").entries;
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.key) || !keys.Add(entry.key) || string.IsNullOrWhiteSpace(entry.body))
                throw new FormatException("문장 키 중복 또는 빈 원문 " + entry.key);
            var image = Lookup(bindings, "Words", entry.key);
            if (!image || !string.Equals(entry.sha256, Hash(image), StringComparison.OrdinalIgnoreCase))
                throw new FormatException($"WordIndex[{entry.key}] 그림 누락 또는 해시 오류. 원문과 PNG를 대조하세요.");
        }
        if (bindings.Any(b => !keys.Contains(b.key)) || bindings.GroupBy(b => b.key).Any(g => g.Count() > 1))
            throw new FormatException("공용 그림에 미등록 또는 중복 키가 있습니다.");
    }

    [MenuItem("Kaoline/Art/1. Preview Migration")]
    static void PreviewMenu() => Preview();
    [MenuItem("Kaoline/Art/2. Apply Migration")]
    static void ApplyMenu()
    {
        int count = Preview();
        if (count > 0 && EditorUtility.DisplayDialog("그림 참조 이전", $"콘솔의 {count}개 변경을 적용할까요?", "적용", "취소"))
            Apply();
    }
    public static int Preview() => Run(false);
    public static int Apply() => Run(true);

    static int Run(bool apply)
    {
        var report = new List<string>();
        var errors = new List<string>();
        var changes = new List<Action>();
        const string root = "/Resources/Kaoline/";
        var paths = AssetDatabase.GetAllAssetPaths().Where(p => p.Contains(root))
            .Where(p => AssetDatabase.GetMainAssetTypeAtPath(p) == typeof(Texture2D))
            .ToLookup(p => Path.ChangeExtension(p.Substring(p.LastIndexOf(root, StringComparison.Ordinal) + root.Length), null),
                StringComparer.OrdinalIgnoreCase);

        Binding[] Plan(string owner, string folder, Binding[] current, IEnumerable<string> keys)
        {
            var result = current.ToList();
            foreach (var group in current.GroupBy(b => b.key, StringComparer.OrdinalIgnoreCase))
                if (string.IsNullOrWhiteSpace(group.Key) || group.Count() != 1 || !group.First().image)
                    errors.Add($"{owner} 중복 또는 누락 {group.Key}");
            foreach (string key in keys.Where(k => !string.IsNullOrEmpty(k)).Distinct())
            {
                var path = folder + "/" + key;
                var matches = paths[path].ToArray();
                if (matches.Length > 1) { errors.Add($"{owner} 다중 매칭 {path} {string.Join(", ", matches)}"); continue; }
                // Explicit overrides can intentionally differ from the legacy file. Never replace them.
                if (current.Any(b => b.key == key)) continue;
                if (matches.Length != 1 || result.Any(b => string.Equals(b.key, key, StringComparison.OrdinalIgnoreCase)))
                { errors.Add($"{owner} 누락 또는 키 충돌 {path}"); continue; }
                var image = AssetDatabase.LoadAssetAtPath<Texture2D>(matches[0]);
                if (!image || Resources.Load<Texture2D>("Kaoline/" + path) != image)
                { errors.Add($"{owner} 기존 로더 불일치 {path}"); continue; }
                result.Add(new Binding { key = key, image = image });
                report.Add($"{owner} {key} → {matches[0]}");
            }
            return result.ToArray();
        }

        var library = Library;
        var before = library ? library.entries : Array.Empty<Binding>();
        var index = StageCatalog.Read<WordIndex>("WordIndex").entries;
        var words = Plan("공용", "Words", before, index.Select(e => e.key));
        try { ValidateWords(); }
        catch (Exception e) { errors.Add(e.Message); }
        if (words.Length != before.Length) changes.Add(() => SaveLibrary(words));
        foreach (var stage in Stages.SelectMany(Sources).Distinct())
        {
            using var serialized = new SerializedObject(stage);
            var fields = Fields(serialized).ToArray();
            foreach (var field in fields.Where(f => IsWord(f.name) && f.stringValue.Length > 0))
                if (!words.Any(w => w.key == field.stringValue))
                    errors.Add($"{stage.name} {field.propertyPath} 미등록 {field.stringValue}");
            if (stage is FaceLibrary) continue;
            var bindings = stage is PostAsset post ? post.media : ((StageAsset)stage).media;
            var media = Plan(stage.name, "Media", bindings, fields.Where(f => IsMedia(f.name)).Select(f => f.stringValue));
            if (media.Length == bindings.Length) continue;
            changes.Add(() =>
            {
                Undo.RecordObject(stage, "스테이지 그림 연결");
                if (stage is PostAsset item) item.media = media;
                else ((StageAsset)stage).media = media;
                EditorUtility.SetDirty(stage);
                AssetDatabase.SaveAssetIfDirty(stage);
            });
        }
        Debug.Log($"그림 참조 변경 {report.Count}건, 오류 {errors.Count}건\n" + string.Join("\n", report));
        if (errors.Count > 0) throw new FormatException(string.Join("\n", errors));
        if (apply) foreach (var change in changes) change();
        return report.Count;
    }
}
