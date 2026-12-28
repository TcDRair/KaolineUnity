using System;
using System.Linq;
using Kaoline;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(GameController))]
public sealed class GameControllerEditor : Editor
{
    private StageDefinition[] stages;
    private string[] labels;
    private int[] days;

    private void OnEnable()
    {
        EditorApplication.projectChanged += ReloadStages;
        ReloadStages();
    }

    private void OnDisable() => EditorApplication.projectChanged -= ReloadStages;

    private void ReloadStages()
    {
        stages = null;
        try
        {
            stages = StageCatalog.Load().Stages.OrderBy(stage => stage.day).ToArray();
            labels = stages.Select(stage => $"{stage.day}일 · {stage.title}").ToArray();
            days = stages.Select(stage => stage.day).ToArray();
        }
        catch (FormatException error) { Debug.LogWarning(error.Message); }
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var preview = serializedObject.FindProperty("preview");
        SerializedProperty Field(string name) => preview.FindPropertyRelative(name);
        EditorGUILayout.LabelField("장면 미리보기", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(Field("screen"), new GUIContent("시작 화면"));
        if (Field("screen").enumValueIndex != 0)
        {
            EditorGUILayout.HelpBox("Play로 미리봅니다. 진행은 저장되지 않으며 빌드는 타이틀에서 시작합니다.", MessageType.Info);
            EditorGUILayout.PropertyField(Field("draft"), new GUIContent("미등록 스테이지 (선택)"));
            if (!Field("draft").objectReferenceValue && stages != null)
                Field("day").intValue = EditorGUILayout.IntPopup("스테이지", Field("day").intValue, labels, days);
            EditorGUILayout.PropertyField(Field("followers"), new GUIContent("팔로워"));
            EditorGUILayout.PropertyField(Field("suspicion"), new GUIContent("의심도"));
            EditorGUILayout.PropertyField(Field("alternateLayout"), new GUIContent("시험 SNS 배치"));
            EditorGUILayout.PropertyField(Field("showGuide"), new GUIContent("낮 튜토리얼 강조선"));
            EditorGUILayout.PropertyField(Field("special"), new GUIContent("특수 루트로 시작"));
        }
        serializedObject.ApplyModifiedProperties();
    }
}
