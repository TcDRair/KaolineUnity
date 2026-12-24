using System;
using System.IO;
using System.Security.Cryptography;
using Kaoline;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public sealed class StageBuildCheck : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;
    public void OnPreprocessBuild(BuildReport report) => Validate();

    [MenuItem("Kaoline/Validate Stages")]
    public static void Validate()
    {
        try
        {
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
