using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class MeetingBuild
{
    // One target per invocation so Unity can finish switching platforms before compiling the two players.
    [MenuItem("Kaoline/Build meeting players for active target")]
    public static void BuildPair()
    {
        var target = EditorUserBuildSettings.activeBuildTarget;
        if (target != BuildTarget.StandaloneWindows64 && target != BuildTarget.WebGL)
            throw new BuildFailedException("Windows x64 또는 WebGL 플랫폼으로 전환하세요.");
        StageBuildCheck.Validate();
        var directory = Path.GetFullPath("Builds/SNS/" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + target);
        Directory.CreateDirectory(directory);
        foreach (var layout in new[] { "B", "A" })
        {
            var path = Path.Combine(directory, layout);
            if (target == BuildTarget.StandaloneWindows64)
                path = Path.Combine(path, "Kaoline.exe");
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                target = target,
                locationPathName = path,
                options = BuildOptions.None,
                extraScriptingDefines = layout == "A" ? new[] { "KAOLINE_BASELINE" } : Array.Empty<string>()
            };
            var result = BuildPipeline.BuildPlayer(options).summary;
            string status = $"{layout} {result.result} {result.totalErrors} errors {result.totalWarnings} warnings " +
                            $"{result.totalTime.TotalSeconds:F1}s {result.guid} {result.outputPath}";
            File.AppendAllText(Path.Combine(directory, "results.txt"), status + Environment.NewLine);
            if (result.result != BuildResult.Succeeded) throw new BuildFailedException(status);
            Debug.Log(status);
        }
    }
}
