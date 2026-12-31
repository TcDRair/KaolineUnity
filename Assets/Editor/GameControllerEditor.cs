using System.Linq;
using Kaoline;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(GameController))]
public sealed class GameControllerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        var preview = serializedObject.FindProperty("preview");
        SerializedProperty Field(string name) => preview.FindPropertyRelative(name);
        EditorGUILayout.LabelField("Play 시작 설정", EditorStyles.boldLabel);
        var audio = serializedObject.FindProperty("audioCatalog");
        EditorGUILayout.PropertyField(audio, new GUIContent("사운드 카탈로그"));
        if (!audio.objectReferenceValue && GUILayout.Button("기본 사운드 카탈로그 열기"))
            Selection.activeObject = Resources.Load<AudioCatalog>("Kaoline/AudioCatalog");
        EditorGUILayout.PropertyField(Field("screen"), new GUIContent("시작 화면"));
        if (Field("screen").enumValueIndex != 0)
        {
            EditorGUILayout.HelpBox("Play로 미리봅니다. 진행은 저장되지 않으며 빌드는 타이틀에서 시작합니다.", MessageType.Info);
            var draft = Field("draft");
            var day = Field("day");
            var current = draft.objectReferenceValue as StageAsset;
            if (!current) current = StageLibrary.Registered.FirstOrDefault(s => s && s.stage.day == day.intValue);
            var selected = (StageAsset)EditorGUILayout.ObjectField("스테이지",current,typeof(StageAsset),false);
            if (selected && selected != current)
            {
                day.intValue = selected.stage.day;
                draft.objectReferenceValue = StageLibrary.IsRegistered(selected) ? null : selected;
            }
            if (!current) EditorGUILayout.HelpBox("시작 스테이지를 선택하세요.", MessageType.Warning);
            EditorGUILayout.PropertyField(Field("followers"), new GUIContent("팔로워"));
            EditorGUILayout.PropertyField(Field("suspicion"), new GUIContent("의심도"));
            EditorGUILayout.PropertyField(Field("alternateLayout"), new GUIContent("시험 SNS 배치"));
            EditorGUILayout.PropertyField(Field("showGuide"), new GUIContent("낮 튜토리얼 강조선"));
            EditorGUILayout.PropertyField(Field("special"), new GUIContent("특수 루트로 시작"));
        }
        serializedObject.ApplyModifiedProperties();
    }
}
