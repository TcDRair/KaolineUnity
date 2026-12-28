using System;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public static class ArtEditorChecks
{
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
