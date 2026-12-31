using System;
using Kaoline;
using UnityEditor;
using UnityEngine;

public sealed class MotionInspector
{
    static readonly string[] Labels = { "가위 이동", "조각 부착", "오답 탈락", "달력 찢기", "카오모지 발견" };
    StudioMotion kind;
    SerializedObject settings;
    float time;
    double start;
    public bool Playing { get; private set; }

    public static void Setup()
    {
        const string folder = "Assets/Resources/Kaoline/Motions";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Resources/Kaoline", "Motions");
        foreach (StudioMotion id in Enum.GetValues(typeof(StudioMotion)))
        {
            if (MotionProfile.Load(id)) continue;
            var p = ScriptableObject.CreateInstance<MotionProfile>();
            switch (id)
            {
                case StudioMotion.Discover:
                    p.duration = .75f;
                    p.offset = new Vector2(0, -120);
                    p.degrees = -12;
                    p.curve = AnimationCurve.EaseInOut(0, 0, 1, 1);
                    break;
                case StudioMotion.Attach:
                    p.duration = .32f;
                    p.offset = new Vector2(0, -60);
                    p.degrees = 10;
                    p.curve = AnimationCurve.EaseInOut(0, 0, 1, 1);
                    break;
                case StudioMotion.Drop:
                    p.duration = .35f;
                    p.offset = new Vector2(-12, 52);
                    p.degrees = -15;
                    p.curve = AnimationCurve.EaseInOut(0, 0, 1, 1);
                    break;
                case StudioMotion.Tear:
                    p.duration = 2;
                    p.offset = new Vector2(-48, 238);
                    p.degrees = 64;
                    break;
            }
            AssetDatabase.CreateAsset(p, folder + "/" + id + ".asset");
        }
        var map = StudioResources.Current;
        if (map && map.motions.Length != Labels.Length)
        {
            var motions = new MotionProfile[Labels.Length];
            foreach (StudioMotion id in Enum.GetValues(typeof(StudioMotion))) motions[(int)id] = MotionProfile.Load(id);
            map.motions = motions;
            EditorUtility.SetDirty(map);
        }
        AssetDatabase.SaveAssets();
        Validate();
    }

    public static void Validate()
    {
        if (StudioResources.Current && StudioResources.Current.motions.Length != Enum.GetValues(typeof(StudioMotion)).Length)
            throw new InvalidOperationException("작업실 연출 목록을 동기화하세요.");
        foreach (StudioMotion id in Enum.GetValues(typeof(StudioMotion)))
        {
            var p = MotionProfile.Load(id);
            if (!p || !(p.duration >= .05f && p.duration <= 10 && p.delay >= 0 && p.delay <= 5)
                || p.curve == null || p.curve.length < 2)
                throw new InvalidOperationException($"연출 매니저 > {Labels[(int)id]} 에셋, 시간, 곡선을 확인하세요.");
        }
    }

    public static void Verify()
    {
        Validate();
        if (!Application.isBatchMode) throw new InvalidOperationException("배치 검증 전용입니다.");
        StageLibrary.Verify();
        TextClueCandidates.Verify();
        StudioPreview.Verify();
        ArtEditorChecks.Validate();
        StageBuildCheck.Validate();
        Debug.Log("Studio integration PASS");
    }

    public void Close()
    {
        Playing = false;
        time = 0;
        settings?.Dispose();
        settings = null;
    }

    public void Draw()
    {
        EditorGUILayout.LabelField("설정", EditorStyles.boldLabel);
        var next = (StudioMotion)EditorGUILayout.Popup("연출", (int)kind, Labels);
        if (next != kind) { Close(); kind = next; }
        var p = MotionProfile.Load(kind);
        if (!p) { EditorGUILayout.HelpBox("연출 에셋이 없습니다. " + kind, MessageType.Error); return; }
        if (settings == null || settings.targetObject != p)
        {
            Close();
            settings = new SerializedObject(p);
        }
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            settings.Update();
            EditorGUILayout.PropertyField(settings.FindProperty("delay"));
            EditorGUILayout.PropertyField(settings.FindProperty("duration"));
            if (kind != StudioMotion.Cut)
            {
                EditorGUILayout.PropertyField(settings.FindProperty("offset"),
                    new GUIContent(kind is StudioMotion.Attach or StudioMotion.Discover ? "중간 지점 변위 (px)" : "이동 거리 (px)"));
                EditorGUILayout.PropertyField(settings.FindProperty("degrees"));
            }
            EditorGUILayout.PropertyField(settings.FindProperty("curve"));
            settings.ApplyModifiedProperties();
        }
        EditorGUILayout.LabelField("조회 · 재생", EditorStyles.boldLabel);
        if (GUILayout.Button("원본 에셋 찾기")) EditorGUIUtility.PingObject(p);
        EditorGUILayout.HelpBox("예시 경로로 재생합니다. 실제 가위 경로는 단서의 절취선을 따릅니다. 수치 변경은 원본에 반영되며 Ctrl+Z로 취소합니다.", MessageType.Info);
        if (Playing)
        {
            time = (float)(EditorApplication.timeSinceStartup - start);
            if (time >= p.Total) Playing = false;
        }
        time = Mathf.Min(time, p.Total);
        Preview(GUILayoutUtility.GetRect(10, 190, GUILayout.ExpandWidth(true)), p, p.Sample(time));
        EditorGUI.BeginChangeCheck();
        time = EditorGUILayout.Slider("시간 (초)", time, 0, p.Total);
        if (EditorGUI.EndChangeCheck()) Playing = false;
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button(Playing ? "일시정지" : "재생"))
            {
                if (time >= p.Total) time = 0;
                start = EditorApplication.timeSinceStartup - time;
                Playing = !Playing;
            }
            if (GUILayout.Button("처음으로")) { Playing = false; time = 0; }
        }
    }

    void Preview(Rect rect, MotionProfile p, float t)
    {
        if (Event.current.type != EventType.Repaint) return;
        EditorGUI.DrawRect(rect, new Color(.14f, .16f, .2f));
        GUI.BeginGroup(rect);
        var matrix = GUI.matrix;
        try
        {
            var center = rect.size / 2;
            var position = center + p.Position(kind, t) * .48f;
            var angle = p.Rotation(kind, t);
            var path = "Media/Prototype0";
            if (kind == StudioMotion.Cut)
            {
                path = "Art/Figma/Final/Scissors";
                var bounds = new Rect(center - new Vector2(62, 62), new Vector2(124, 124));
                GUI.Box(bounds, "");
                float phase = t * 4;
                int i = Mathf.Min(3, (int)phase);
                angle = i * 90;
                position = center + (Vector2)(Quaternion.Euler(0, 0, angle) *
                    new Vector3(Mathf.Lerp(-62, 62, phase - i), -62));
            }
            if (kind == StudioMotion.Attach) position.x += Mathf.Lerp(-.32f, .32f, t) * rect.width;
            if (kind == StudioMotion.Discover)
            {
                path = "Words/DemoBUN";
                position.x += Mathf.Lerp(.32f, -.32f, t) * rect.width;
            }
            if (kind == StudioMotion.Tear)
            {
                path = "Art/Figma/TearFront";
                position.y -= 55;
            }
            GUIUtility.RotateAroundPivot(angle, position);
            GUIUtility.ScaleAroundPivot(MotionProfile.Stretch(kind, t), position);
            var texture = Resources.Load<Texture2D>("Kaoline/" + path);
            if (texture) GUI.DrawTexture(new Rect(position - new Vector2(35, 32), new Vector2(70, 64)), texture, ScaleMode.ScaleToFit);
        }
        finally { GUI.matrix = matrix; GUI.EndGroup(); }
    }
}
