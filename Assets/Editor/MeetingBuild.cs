using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class MeetingBuild
{
    [MenuItem("Kaoline/Build P3 desktop for active target")]
    public static void BuildCombined()
    {
        var target = EditorUserBuildSettings.activeBuildTarget;
        if (target != BuildTarget.StandaloneWindows64 && target != BuildTarget.WebGL)
            throw new BuildFailedException("Windows x64 또는 WebGL 플랫폼으로 전환하세요.");
        StageBuildCheck.Validate();
        // The sharing job supplies a fresh directory per target. Menu builds keep their timestamped paths.
        var directory = Path.GetFullPath(Environment.GetEnvironmentVariable("KAOLINE_BUILD_OUTPUT")
            ?? ("Builds/P3/" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + target));
        if (Directory.Exists(directory))
            throw new BuildFailedException("Build directory already exists: " + directory);
        Directory.CreateDirectory(directory);
        const string layout = "Desktop";
        var path = Path.Combine(directory, layout);
        if (target == BuildTarget.StandaloneWindows64)
            path = Path.Combine(path, "Kaoline.exe");
        var options = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
            target = target,
            locationPathName = path,
            options = BuildOptions.None
        };
        var result = BuildPipeline.BuildPlayer(options).summary;
        string status = $"{layout} {result.result} {result.totalErrors} errors {result.totalWarnings} warnings " +
                        $"{result.totalTime.TotalSeconds:F1}s {result.guid} {result.outputPath}";
        File.AppendAllText(Path.Combine(directory, "results.txt"), status + Environment.NewLine);
        if (result.result != BuildResult.Succeeded) throw new BuildFailedException(status);
        Debug.Log(status);
    }
}
