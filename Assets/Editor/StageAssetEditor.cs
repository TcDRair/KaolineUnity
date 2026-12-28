using Kaoline;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(StageAsset))]
public sealed class StageAssetEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (!GUILayout.Button("스테이지 검증")) return;
        var stage = ((StageAsset)target).CreateDefinition();
        StageCatalog.ValidateStage(stage, StageCatalog.Read<WordIndex>("WordIndex"));
        Debug.Log($"[{stage.id}] 스테이지 검증 통과", target);
    }

    [MenuItem("Kaoline/Create Stage Copy")]
    public static void CreateStage()
    {
        var asset = CreateInstance<StageAsset>();
        asset.stage = StageCatalog.Load().Default;
        AssetDatabase.CreateAsset(asset, AssetDatabase.GenerateUniqueAssetPath("Assets/StageCopy.asset"));
        Selection.activeObject = asset;
    }
}
