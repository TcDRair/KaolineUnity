using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using System.Security.Cryptography;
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
            if (panel.source.name == "Desktop") continue;
            var doc = panel.GetComponent<UIDocument>();
            if (!doc || doc.visualTreeAsset != panel.source || !sources.Add(panel.source.name))
                throw new BuildFailedException(panel.name + "의 UIDocument와 원본 연결을 확인하세요.");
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
            using var sha = SHA256.Create();
            foreach (var entry in StageCatalog.Read<WordIndex>("WordIndex").entries)
            {
                var path = Path.Combine(Application.dataPath, "Resources/Kaoline/Words", entry.key + ".png");
                var hash = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "");
                if (!string.Equals(entry.sha256, hash, StringComparison.OrdinalIgnoreCase))
                    throw new FormatException($"WordIndex[{entry.key}].sha256 오류. 원문과 PNG를 대조한 뒤 해시를 갱신하세요.");
            }
            Debug.Log($"Kaoline validated {catalog.Stages.Length} stages.");
        }
        catch (Exception exception)
        {
            throw new BuildFailedException(exception.Message);
        }
    }
}
