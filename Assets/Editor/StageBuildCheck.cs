using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Kaoline;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public sealed class StageBuildCheck : IPreprocessBuildWithReport, IProcessSceneWithReport
{
    public int callbackOrder => 0;
    public void OnPreprocessBuild(BuildReport report) => Validate();

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report != null && scene.path == "Assets/Scenes/SampleScene.unity") ValidateStudio(scene);
    }

    internal static void ValidateStudio(Scene scene)
    {
        var studio = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<StudioManager>()).SingleOrDefault();
        if (!studio || !studio.document || !studio.document.panelSettings || !studio.document.visualTreeAsset ||
            !studio.game || !studio.font || !studio.common || !studio.social)
            throw new BuildFailedException("작업실의 화면, 게임, 글꼴, 스타일 연결을 확인하세요.");
        var ids = new HashSet<string>();
        var sources = new HashSet<string>();
        foreach (var panel in studio.document.GetComponentsInChildren<StudioPanel>())
        {
            if (panel.studio != studio || !panel.source || !panel.style || string.IsNullOrEmpty(panel.element)
                || !ids.Add(panel.element))
                throw new BuildFailedException(panel.name + " 패널의 참조 또는 중복 ID를 확인하세요.");
            var id = StudioResources.TemplateId(panel.source);
            if (id == "Desktop") continue;
            if (!sources.Add(id) || panel.source.Instantiate().Q(panel.element) == null)
                throw new BuildFailedException(panel.name + "의 원본과 요소 연결을 확인하세요.");
        }
        foreach (var key in new[] { "TitleScreen", "CalendarScreen", "ProfileWindow", "StatusWindow",
            "FeedWindow", "ScrapWindow", "ComposeWindow", "DraftScreen", "ReplyScreen", "SummaryScreen",
            "EndingScreen", "OptionsScreen", "PhotoScreen", "ResultScreen", "UploadScreen" })
            if (!sources.Contains(key)) throw new BuildFailedException("필수 패널 누락 " + key);
    }

    [MenuItem("Kaoline/Validate Stages")]
    public static void Validate()
    {
        try
        {
            MotionInspector.Validate();
            var catalog = StageCatalog.Load();
            if (StageLibrary.Registered.Any(stage => !stage ||
                AssetDatabase.GetAssetPath(stage).StartsWith("Assets/StageDrafts/",StringComparison.Ordinal)))
                throw new FormatException("캠페인에서 초안 또는 누락된 스테이지를 확인하세요.");
            foreach (var stage in StageLibrary.Registered)
                StageContentMigration.ValidateReferences(stage);
            StageArtMigration.ValidateWords();
            SpriteOutlineExtractor.Verify();
            Debug.Log($"Kaoline validated {catalog.Stages.Length} stages.");
        }
        catch (Exception exception)
        {
            throw new BuildFailedException(exception.Message);
        }
    }
}
