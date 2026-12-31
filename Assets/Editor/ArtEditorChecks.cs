using Kaoline;
using System;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public static class ArtEditorChecks
{
    private const string ManifestPath = "Assets/Resources/Kaoline/ResourceOriginManifest.json";

    [MenuItem("Kaoline/Rebuild Resource Origin Manifest")]
    public static void BuildOriginManifest()
    {
        var sheet = InterfaceArtHistory.Read(InterfaceArtWindow.Sheet);
        var parts = Regex.Matches(sheet, @"url\([""']?([^""')]+)[""']?\)")
            .Cast<Match>().Select(m => "Assets/Resources/Kaoline/" + m.Groups[1].Value.TrimStart('/'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var manifest = new ResourceOriginManifest
        {
            entries = AssetDatabase.FindAssets("t:Texture", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p, StringComparer.Ordinal)
                .Select(path => new ResourceOriginManifest.Entry
                {
                    name = System.IO.Path.GetFileNameWithoutExtension(path),
                    path = path,
                    origin = ResourceOriginManifest.Classify(path, parts.Contains(path))
                }).ToArray()
        };
        string json = JsonUtility.ToJson(manifest, true);
        if (!System.IO.File.Exists(ManifestPath) || System.IO.File.ReadAllText(ManifestPath) != json)
        {
            System.IO.File.WriteAllText(ManifestPath, json);
            AssetDatabase.ImportAsset(ManifestPath);
        }
        int Count(ResourceOrigin origin) => manifest.entries.Count(e => e.origin == origin);
        Debug.Log($"리소스 출처 집계: 샘플 {Count(ResourceOrigin.Sample)} · 시안 {Count(ResourceOrigin.Draft)} · " +
            $"시안(UI) {Count(ResourceOrigin.DraftUI)} · 정식 {Count(ResourceOrigin.Official)}");
    }

    [MenuItem("Kaoline/Validate Final Art (No Sample_ Textures)")]
    public static void ValidateFinalArt()
    {
        BuildOriginManifest();
        var manifest = JsonUtility.FromJson<ResourceOriginManifest>(System.IO.File.ReadAllText(ManifestPath));
        var pending = manifest.entries.Where(e => e.name.StartsWith("Sample_", StringComparison.OrdinalIgnoreCase))
            .Select(e => e.path).ToArray();
        if (pending.Length != 0)
            throw new UnityEditor.Build.BuildFailedException($"교체 대기 샘플 {pending.Length}개\n" + string.Join("\n", pending));
        Debug.Log("교체 대기 샘플 0개");
    }

    public static void Validate()
    {
        var text = InterfaceArtHistory.Read(InterfaceArtWindow.Sheet);
        var rules = InterfaceArtWindow.Rule.Matches(text).Cast<Match>().ToArray();
        if (rules.Length == 0 || rules.Length != Regex.Matches(text, @"background-image\s*:\s*url\(").Count)
            throw new FormatException("UI 그림 규칙 누락");
        var counts = new int[4];
        foreach (var source in StageArtMigration.Stages.SelectMany(StageArtMigration.Sources).Distinct())
        {
            using var serialized = new SerializedObject(source);
            foreach (var field in StageArtMigration.Fields(serialized))
                if (StageArtMigration.IsWord(field.name) && field.stringValue.Length > 0)
                    counts[WordArtEditor.Category(field)]++;
        }
        if (counts.Skip(1).Any(n => n == 0)) throw new FormatException("문장 그림 분류 누락");
        BuildOriginManifest();
        Debug.Log($"UI 부품 {rules.Length}개 · 이모지 {counts[1]} · 카오모지 {counts[2]} · 텍스트 {counts[3]}");
    }

    // Run in a dedicated batch editor because recording Undo discards pending redo.
    public static void ValidateHistory()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("배치 모드 전용 검증입니다.");
        InterfaceArtHistory.Verify();
        Debug.Log("UI 그림 다중 Undo / Redo 및 외부 변경 보존 확인");
    }
}
