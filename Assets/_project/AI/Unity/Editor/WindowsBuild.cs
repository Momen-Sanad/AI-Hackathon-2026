using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Builds the main menu and the village for Windows into Builds/Story, or into the folder after -buildFolder. Builds are not committed.
    /// Builds/Windows holds the older version without the story and is never written to.
    /// Unity -batchmode -quit -executeMethod Thoth.AI.Game.Editor.WindowsBuild.Run
    /// </summary>
    public static class WindowsBuild
    {
        private const string Backup = "Windows";

        private static string Target
        {
            get
            {
                var words = Environment.GetCommandLineArgs();
                int at = Array.IndexOf(words, "-buildFolder");
                string folder = at >= 0 && at + 1 < words.Length ? words[at + 1] : "Story";
                if (folder == Backup)
                    throw new InvalidOperationException($"Builds/{Backup} is the backup and stays as it is.");
                return $"Builds/{folder}/ThothMaat.exe";
            }
        }

        [MenuItem("Thoth AI/Build for Windows")]
        public static void Run()
        {
            string target = Target;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/MainMenu.unity", VillageMenu.ScenePath },
                locationPathName = target,
                target = BuildTarget.StandaloneWindows64
            });
            var result = report.summary;
            string line = $"[Build] {result.result}: {result.totalErrors} errors, {result.totalSize / 1048576} MB, {result.totalTime.TotalSeconds:0} s";
            Debug.Log(line);
            if (result.result != BuildResult.Succeeded)
                throw new InvalidOperationException(line);
            CopyLocalData(Path.GetDirectoryName(target));
        }

        /// <summary>The papyrus scene's signs and network lie beside the game. Without them the build works, too.</summary>
        private static void CopyLocalData(string build)
        {
            if (!Directory.Exists(PapyrusReader.Folder))
                return;
            foreach (string file in Directory.GetFiles(PapyrusReader.Folder, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".onnx"))
                    continue;
                string copy = Path.Combine(build, "LocalData", "AkuPal", Path.GetRelativePath(PapyrusReader.Folder, file));
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(file, copy, true);
            }
        }
    }
}
