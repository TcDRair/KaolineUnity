using System;
using System.Linq;
using Kaoline;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(StageAsset))]
public sealed class StageAssetEditor : Editor
{
    int tab;
    string previewView = "Day";

    string error;
    readonly string[] tabs = { "기본", "피드", "정답", "밤 답장", "기호", "그림" };
    StageAsset Asset => (StageAsset)target;

    void Fields(SerializedProperty parent, params string[] names)
    {
        foreach (var name in names)
        {
            var field = parent.FindPropertyRelative(name);
            EditorGUILayout.PropertyField(field,true);
        }
    }

    void Answers(SerializedProperty trend)
    {
        if (Asset.stage.posts == null) return;
        var ids = Asset.stage.posts.Where(p => p != null).SelectMany(p =>
            Enumerable.Range(0,p.PieceCount).Select(i => p.Piece(i).id)).Where(id => !string.IsNullOrEmpty(id)).ToArray();
        var answers = trend.FindPropertyRelative("clueIds");
        for (int i = 0; i < answers.arraySize; i++)
        {
            var value = answers.GetArrayElementAtIndex(i);
            var options = ids.Contains(value.stringValue) ? ids : new[] { value.stringValue }.Concat(ids).ToArray();
            int selected = EditorGUILayout.Popup($"정답 {i + 1}",Array.IndexOf(options,value.stringValue),options);
            if (selected >= 0) value.stringValue = options[selected];
        }
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var stage = serializedObject.FindProperty("stage");
        bool registered = StageLibrary.List.resources.Contains(StageLibrary.Key(Asset));
        EditorGUILayout.LabelField(registered ? "캠페인에 등록됨" : "초안 · 빌드 제외", EditorStyles.boldLabel);
        tab = EditorGUILayout.Popup("편집 항목", tab, tabs);
        switch (tab)
        {
            case 0:
                if (registered) EditorGUILayout.HelpBox("기존 저장이 날짜와 ID를 참조합니다. 새 날짜는 복제해서 편집하세요.",MessageType.Info);
                using (new EditorGUI.DisabledScope(registered)) Fields(stage,"id","day","order");
                Fields(stage,"title","version","theme","account","avatar","uploadTime","rules");
                break;
            case 1: Fields(stage,"posts"); break;
            case 2:
                Answers(stage.FindPropertyRelative("trend"));
                Fields(stage,"trend","conspiracy","rewards","overrideSpecialRewards","specialRewards");
                break;
            case 3: Fields(stage,"commentCount","letters"); break;
            case 4:
                if (GUILayout.Button("기호 그림 찾기")) EditorWindow.GetWindow<WordArtEditor>("문장 그림");
                Fields(stage,"faces");
                break;
            case 5:
                EditorGUILayout.HelpBox("Media 키의 사진 또는 아바타를 연결합니다. 절취선 대상에는 단서 ID를 사용합니다.",MessageType.Info);
                EditorGUILayout.PropertyField(serializedObject.FindProperty("media"),true);
                EditorGUILayout.PropertyField(serializedObject.FindProperty("cuts"),true);
                break;
        }
        if (serializedObject.ApplyModifiedProperties() &&
            (StudioPreview.Draft == Asset || (!StudioPreview.Draft && registered && StudioPreview.Day == Asset.stage.day)))
            StudioPreview.Queue();
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        try
        {
            if (GUILayout.Button("절취선 편집 · 조각 미리보기")) CutPathWindow.Open(Asset);
            if (GUILayout.Button("스테이지 검증"))
            {
                StageLibrary.Validate(Asset);
                error = null;
                Debug.Log($"[{Asset.stage.id}] 검증 통과",Asset);
            }
            previewView = StudioPreview.ViewPicker(previewView);
            if (GUILayout.Button("선택한 시점 미리보기"))
            {
                StageLibrary.Validate(Asset);
                StudioPreview.Draft = registered ? null : Asset;
                if (registered) StudioPreview.Day = Asset.stage.day;
                StudioPreview.Select(previewView);
                error = null;
            }
            if (StudioPreview.Draft == Asset || (registered && !StudioPreview.Draft && StudioPreview.Day == Asset.stage.day))
                StudioPreview.ShowMessage();
            if (GUILayout.Button("다음 일차로 복제")) StageLibrary.Duplicate(Asset);
            if (GUILayout.Button(registered ? "등록 해제 · 초안으로 이동" : "캠페인에 등록") &&
                EditorUtility.DisplayDialog("스테이지 목록 변경",registered ?
                    "마지막 날짜를 초안으로 옮깁니다. 해당 날짜의 저장을 이어갈 수 없게 될 수 있습니다." :
                    "다음 날짜로 등록하고 빌드에 포함합니다.", "적용","취소"))
            {
                StageLibrary.ChangeRegistration(Asset,!registered);
                error = null;
            }
        }
        catch (Exception e) when (!(e is ExitGUIException)) { error = e.Message; }
        if (error != null) EditorGUILayout.HelpBox(error,MessageType.Error);
    }

    [MenuItem("Kaoline/Create Stage Copy")]
    public static void CreateStage()
    {
        StageLibrary.Duplicate(Selection.activeObject as StageAsset ?? StageLibrary.At(StageLibrary.List.resources[0]));
    }
}
