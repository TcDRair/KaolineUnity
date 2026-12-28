using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

internal sealed class InterfaceArtWindow : EditorWindow
{
    private const string Folder = "Assets/Resources/Kaoline/";
    private const string Sheet = Folder + "Parts.uss";
    private static readonly Regex Rule = new(@"(?<use>[^\n{]+) \{ background-image: url\(""(?<path>[^""]+)""\)");
    private Vector2 scroll;
    private string filter = "";
    private bool missing;
    private string source, backup, applied;

    [MenuItem("Kaoline/UI 부품과 배치")]
    internal static void Open() => GetWindow<InterfaceArtWindow>("UI 부품과 배치");

    private void OnFocus() => source = File.ReadAllText(Sheet);

    private void OnGUI()
    {
        EditorGUILayout.LabelField("SNS 화면 · UI Builder", EditorStyles.boldLabel);
        foreach (var name in new[] { "Desktop", "DesktopTest", "SocialPost", "SocialPostTest", "FacePicker" })
            if (GUILayout.Button(name)) AssetDatabase.OpenAsset(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Folder + name + ".uxml"));
        EditorGUILayout.LabelField("공통 부품 · 사용처 및 상태", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(backup == null || File.ReadAllText(Sheet) != applied))
        if (GUILayout.Button("마지막 그림 교체 되돌리기"))
        {
            File.WriteAllText(Sheet,backup);
            source = backup;
            backup = applied = null;
            AssetDatabase.ImportAsset(Sheet);
            StudioPreview.Queue();
        }
        filter = EditorGUILayout.TextField("검색", filter);
        missing = EditorGUILayout.Toggle("누락 / 임시만", missing);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (Match rule in Rule.Matches(source ?? ""))
        {
            var path = rule.Groups["path"];
            var use = rule.Groups["use"].Value;
            var image = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + path.Value);
            bool temp = path.Value.Contains("Mockup") || path.Value.Contains("Prototype");
            if (missing && image && !temp) continue;
            if ((use + path.Value).IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
            EditorGUILayout.BeginHorizontal();
            var replacement = EditorGUILayout.ObjectField(image, typeof(Texture2D), false, GUILayout.Width(72), GUILayout.Height(56)) as Texture2D;
            EditorGUILayout.BeginVertical();
            EditorGUILayout.LabelField(use);
            EditorGUILayout.LabelField(image ? $"{image.name}   {image.width} × {image.height}   {(temp ? "임시" : "")}" : "누락 " + path.Value);
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
            if (!replacement || replacement == image) continue;
            var asset = AssetDatabase.GetAssetPath(replacement);
            if (!asset.StartsWith(Folder + "Art/", StringComparison.Ordinal) || !asset.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                ShowNotification(new GUIContent("Resources/Kaoline/Art 아래 PNG를 선택하세요."));
                continue;
            }
            if (source != File.ReadAllText(Sheet)) { OnFocus(); break; }
            var size = image && (image.width != replacement.width || image.height != replacement.height)
                ? $"크기 변경 {image.width}×{image.height} → {replacement.width}×{replacement.height}\n" : "";
            if (!EditorUtility.DisplayDialog("공통 그림 교체", size + use + "\n이 스타일의 모든 사용처에 적용합니다.", "교체", "취소")) continue;
            backup = source;
            source = source.Remove(path.Index, path.Length).Insert(path.Index, asset.Substring(Folder.Length));
            applied = source;
            File.WriteAllText(Sheet, source);
            AssetDatabase.ImportAsset(Sheet);
            break;
        }
        EditorGUILayout.EndScrollView();
    }
}
