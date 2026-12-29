using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public static class ArtEditorChecks
{
    public enum AssetOrigin { Final, Sample, DraftUI }

    public static AssetOrigin Classify(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath)) return AssetOrigin.Final;
        string normalized = assetPath.Replace('\\', '/');
        string file = System.IO.Path.GetFileName(normalized);
        if (normalized.Contains("/Art/Figma/", StringComparison.OrdinalIgnoreCase) ||
            file.StartsWith("DraftUI_", StringComparison.OrdinalIgnoreCase))
            return AssetOrigin.DraftUI;
        if (normalized.Contains("/Media/Samples/", StringComparison.OrdinalIgnoreCase) ||
            file.StartsWith("Sample_", StringComparison.OrdinalIgnoreCase) ||
            file.StartsWith("Prototype", StringComparison.OrdinalIgnoreCase))
            return AssetOrigin.Sample;
        return AssetOrigin.Final;
    }

    public static (int finalCount, List<string> samples, List<string> draftUi) ReportSources()
    {
        int finalCount = 0;
        var samples = new List<string>();
        var draftUi = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Record(string path)
        {
            if (string.IsNullOrEmpty(path) || !seen.Add(path)) return;
            switch (Classify(path))
            {
                case AssetOrigin.DraftUI: draftUi.Add(path); break;
                case AssetOrigin.Sample: samples.Add(path); break;
                default: finalCount++; break;
            }
        }

        // UI parts referenced by Parts.uss
        var text = InterfaceArtHistory.Read(InterfaceArtWindow.Sheet);
        foreach (Match match in InterfaceArtWindow.Rule.Matches(text))
        {
            var urlMatch = Regex.Match(match.Value, @"url\([""']?([^""')]+)[""']?\)");
            if (!urlMatch.Success) continue;
            Record("Assets/Resources/Kaoline/" + urlMatch.Groups[1].Value.TrimStart('/'));
        }

        // Stage & Post media bindings + Authors
        foreach (var stage in StageArtMigration.Stages)
        {
            foreach (var b in stage.media)
                if (b.image) Record(AssetDatabase.GetAssetPath(b.image));
            if (stage.player?.avatar) Record(AssetDatabase.GetAssetPath(stage.player.avatar));
            foreach (var post in stage.posts.Where(p => p))
            {
                foreach (var b in post.media)
                    if (b.image) Record(AssetDatabase.GetAssetPath(b.image));
                if (post.post?.writer?.avatar) Record(AssetDatabase.GetAssetPath(post.post.writer.avatar));
            }
            if (stage.stage?.letters != null)
                foreach (var l in stage.stage.letters)
                    if (l?.writer?.avatar) Record(AssetDatabase.GetAssetPath(l.writer.avatar));
        }

        samples.Sort(StringComparer.OrdinalIgnoreCase);
        draftUi.Sort(StringComparer.OrdinalIgnoreCase);
        return (finalCount, samples, draftUi);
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
        var (finalCount, samples, draftUi) = ReportSources();
        Debug.Log($"UI 부품 {rules.Length}개 · 이모지 {counts[1]} · 카오모지 {counts[2]} · 텍스트 {counts[3]}");
        Debug.Log($"리소스 출처 집계: 최종 {finalCount}건 · 생성 샘플 {samples.Count}건 · UI 시안 {draftUi.Count}건" +
            (samples.Count > 0 ? "\n[미교체 샘플] " + string.Join(", ", samples.Select(System.IO.Path.GetFileName)) : ""));
    }

    // Run in a dedicated batch editor because recording Undo discards pending redo.
    public static void ValidateHistory()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("배치 모드 전용 검증입니다.");
        InterfaceArtHistory.Verify();
        Debug.Log("UI 그림 다중 Undo / Redo 및 외부 변경 보존 확인");
    }
}
