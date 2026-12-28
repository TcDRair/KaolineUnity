using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Kaoline;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

internal sealed class InterfaceArtWindow : EditorWindow
{
    const string Folder = "Assets/Resources/Kaoline/";
    internal static string Sheet => AssetDatabase.GetAssetPath(StudioResources.Resolve<StyleSheet>("Parts"));
    internal static readonly Regex Rule = new(@"(?<use>[^{}\r\n]+?)\s*\{[^{}]*?\bbackground-image\s*:\s*url\(\s*""(?<path>[^""]+)""\s*\)");
    static readonly string[] Categories = { "전체", "이모지 · 카오모지", "숫자", "버튼 상태", "타이틀 · 달력", "설정", "가이드", "SNS · 공통" };
    static readonly Regex[] Groups =
    {
        new(@"art-(Emoji|Kaomoji|Tab|Sticker)"),
        new(@"art-Digits-"),
        new(@":(active|hover|disabled)|Disabled|Down|Hover"),
        new(@"art-(Title|Start|Continue|Calendar|DaySheet|DateCircle|EndDay|Floor|Light|Tear)"),
        new(@"art-(Options|Settings|Bgm|Sfx|Fullscreen|Slider|Toggle)"),
        new(@"art-(Tutorial|Bubble)")
    };
    static readonly string[] Layouts = { "Desktop", "DesktopTest", "SocialPost", "SocialPostTest", "FacePicker",
        "FeedWindow", "ComposeWindow", "ProfileWindow", "ScrapWindow", "StatusWindow", "PostCard", "Studio",
        "TitleScreen", "CalendarScreen", "DraftScreen", "EndingScreen", "OptionsScreen", "PhotoScreen",
        "ReplyScreen", "ResultScreen", "SummaryScreen", "UploadScreen" };
    Vector2 scroll;
    string filter = "", source, sheet, error;
    bool missing, dark;
    float height = 110;
    int category, layout;
    Match[] rules = Array.Empty<Match>();
    Texture2D[] images = Array.Empty<Texture2D>();

    [MenuItem("Kaoline/UI 부품과 배치")]
    internal static void Open() => GetWindow<InterfaceArtWindow>("UI 부품과 배치");

    void OnEnable()
    {
        minSize = new Vector2(310, 340);
        Undo.undoRedoPerformed += QueueReload;
        Reload();
    }

    void OnDisable()
    {
        Undo.undoRedoPerformed -= QueueReload;
        EditorApplication.delayCall -= Reload;
    }

    void QueueReload()
    {
        EditorApplication.delayCall -= Reload;
        EditorApplication.delayCall += Reload;
    }

    void OnFocus() => Reload();
    void OnProjectChange() => Reload();

    void Reload()
    {
        error = null;
        try
        {
            sheet = Sheet;
            if (string.IsNullOrEmpty(sheet)) throw new IOException("Parts 스타일시트를 찾을 수 없습니다.");
            source = InterfaceArtHistory.Read(sheet);
            rules = Rule.Matches(source).Cast<Match>().ToArray();
            images = rules.Select(r => AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + r.Groups["path"].Value)).ToArray();
        }
        catch (Exception e)
        {
            rules = Array.Empty<Match>();
            error = e.Message;
        }
        Repaint();
    }

    internal static int Category(string use)
    {
        int i = Array.FindIndex(Groups, g => g.IsMatch(use));
        return i < 0 ? Categories.Length - 1 : i + 1;
    }

    void OnGUI()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            layout = EditorGUILayout.Popup(layout, Layouts);
            if (GUILayout.Button("UI Builder 열기", GUILayout.Width(115)))
            {
                var tree = StudioResources.Resolve<VisualTreeAsset>(Layouts[layout]);
                if (tree) AssetDatabase.OpenAsset(tree);
                else ShowNotification(new GUIContent("등록된 화면이 없습니다."));
            }
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label("그림 교체 · Unity 실행 취소 / 다시 실행");
            if (GUILayout.Button("Undo History", GUILayout.Width(105)))
                EditorApplication.ExecuteMenuItem("Window/General/Undo History");
        }
        if (error != null || InterfaceArtHistory.Warning != null)
            EditorGUILayout.HelpBox(error ?? InterfaceArtHistory.Warning, MessageType.Warning);
        EditorGUI.BeginChangeCheck();
        category = EditorGUILayout.Popup("분류", category, Categories);
        filter = EditorGUILayout.TextField("사용처 · 파일 검색", filter);
        missing = EditorGUILayout.Toggle("누락 / 임시만", missing);
        if (EditorGUI.EndChangeCheck()) scroll = Vector2.zero;
        ArtPreview.Controls(ref height, ref dark);
        using var view = new EditorGUILayout.ScrollViewScope(scroll);
        scroll = view.scrollPosition;
        int count = 0;
        for (int i = 0; i < rules.Length; i++)
        {
            var path = rules[i].Groups["path"];
            var use = rules[i].Groups["use"].Value.Trim();
            var image = images[i];
            bool temp = path.Value.Contains("Mockup") || path.Value.Contains("Prototype");
            if (missing && image && !temp || category != 0 && category != Category(use)) continue;
            if ((use + " " + path.Value).IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
            count++;
            using var box = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            GUILayout.Label(Categories[Category(use)] + " · " + use, EditorStyles.wordWrappedLabel);
            if (image) ArtPreview.Draw(image, height, dark);
            using var row = new EditorGUILayout.HorizontalScope();
            var replacement = EditorGUILayout.ObjectField(image, typeof(Texture2D), false, GUILayout.Width(56), GUILayout.Height(46)) as Texture2D;
            GUILayout.Label(image ? $"{image.name}   {image.width} × {image.height}   {(temp ? "임시" : "")}" : "누락 " + path.Value,
                EditorStyles.wordWrappedLabel);
            if (!replacement || replacement == image) continue;
            var asset = AssetDatabase.GetAssetPath(replacement);
            if (!asset.StartsWith(Folder + "Art/", StringComparison.Ordinal) || !asset.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                asset.IndexOfAny(new[] { '"', '#', '?', '\r', '\n' }) >= 0)
            {
                ShowNotification(new GUIContent("Resources/Kaoline/Art 아래 PNG를 선택하세요."));
                continue;
            }
            var size = image && (image.width != replacement.width || image.height != replacement.height)
                ? $"크기 변경 {image.width}×{image.height} → {replacement.width}×{replacement.height}\n" : "";
            var before = source;
            var file = sheet;
            if (!EditorUtility.DisplayDialog("공통 그림 교체", size + use + "\n이 스타일의 모든 사용처에 적용합니다.", "교체", "취소")) continue;
            try
            {
                if (file != Sheet || file != sheet || before != source || AssetDatabase.GetAssetPath(replacement) != asset)
                    throw new IOException("원본이 변경되었습니다. 다시 선택하세요.");
                var after = before.Remove(path.Index, path.Length).Insert(path.Index, asset.Substring(Folder.Length));
                InterfaceArtHistory.Apply(file, before, after, "UI 그림 교체 " + use + " → " + replacement.name);
                Reload();
            }
            catch (Exception e) { Reload(); error = e.Message; }
            GUIUtility.ExitGUI();
        }
        if (count == 0) EditorGUILayout.HelpBox("조건에 맞는 부품이 없습니다.", MessageType.Info);
    }
}
