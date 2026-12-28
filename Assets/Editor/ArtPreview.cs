using UnityEditor;
using UnityEngine;

internal sealed class ArtPreview : EditorWindow
{
    [SerializeField] Texture2D image;
    [SerializeField] bool dark;
    float zoom = 1;
    Vector2 scroll;

    internal static void Controls(ref float height, ref bool dark)
    {
        using var row = new EditorGUILayout.HorizontalScope();
        GUILayout.Label("높이", GUILayout.Width(30));
        height = GUILayout.HorizontalSlider(height, 64, 320);
        dark = GUILayout.Toolbar(dark ? 1 : 0, new[] { "흰 배경", "검정 배경" }, GUILayout.Width(140)) == 1;
    }

    static void Paint(Rect rect, Texture2D texture, bool dark)
    {
        EditorGUI.DrawRect(rect, dark ? Color.black : Color.white);
        GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true);
    }

    internal static void Draw(Texture2D texture, float height, bool dark)
    {
        var rect = GUILayoutUtility.GetRect(1, height, GUILayout.ExpandWidth(true));
        if (Event.current.type == EventType.Repaint) Paint(rect, texture, dark);
        EditorGUIUtility.AddCursorRect(rect, MouseCursor.Zoom);
        if (!GUI.Button(rect, new GUIContent("", "클릭하여 확대"), GUIStyle.none)) return;
        var window = GetWindow<ArtPreview>(true, "그림 확대");
        window.image = texture;
        window.dark = dark;
        window.zoom = 1;
        window.scroll = Vector2.zero;
        window.minSize = new Vector2(280, 200);
        window.Repaint();
    }

    void OnGUI()
    {
        if (!image) return;
        GUILayout.Label($"{image.name} · {image.width} × {image.height}", EditorStyles.wordWrappedLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("맞춤")) zoom = 1;
            if (GUILayout.Button(dark ? "흰 배경" : "검정 배경")) dark = !dark;
            zoom = GUILayout.HorizontalSlider(zoom, 1, 8);
            GUILayout.Label($"{zoom:F1}×", GUILayout.Width(42));
        }
        var area = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        var fit = Mathf.Min(Mathf.Max(1, area.width - 20) / image.width, Mathf.Max(1, area.height - 20) / image.height);
        var canvas = new Rect(0, 0, Mathf.Max(area.width - 20, image.width * fit * zoom),
            Mathf.Max(area.height - 20, image.height * fit * zoom));
        scroll = GUI.BeginScrollView(area, scroll, canvas);
        Paint(canvas, image, dark);
        GUI.EndScrollView();
    }
}
