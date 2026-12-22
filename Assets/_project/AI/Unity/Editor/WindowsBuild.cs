using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Builds the village for Windows into Builds/Windows, which is not committed.
    /// Unity -batchmode -quit -executeMethod Thoth.AI.Game.Editor.WindowsBuild.Run
    /// </summary>
    public static class WindowsBuild
    {
        private const string Target = "Builds/Windows/ThothMaat.exe";

        [MenuItem("Thoth AI/Build for Windows")]
        public static void Run()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Target)!);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { VillageMenu.ScenePath },
                locationPathName = Target,
                target = BuildTarget.StandaloneWindows64
            });
            var result = report.summary;
            string line = $"[Build] {result.result}: {result.totalErrors} errors, {result.totalSize / 1048576} MB, {result.totalTime.TotalSeconds:0} s";
            Debug.Log(line);
            if (result.result != BuildResult.Succeeded)
                throw new InvalidOperationException(line);
        }
    }
}
