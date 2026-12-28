using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Builds the game for the website: once with textures for computers and once for phones.
    /// Unity -batchmode -quit -buildTarget WebGL -executeMethod Thoth.AI.Game.Editor.WebBuild.Desktop (or .Phone)
    /// The result is in Builds/Web/desktop and Builds/Web/phone.
    /// </summary>
    internal static class WebBuild
    {
        [MenuItem("Thoth AI/Build for the web (computers)")]
        public static void Desktop() => Build("desktop", WebGLTextureSubtarget.DXT);

        [MenuItem("Thoth AI/Build for the web (phones)")]
        public static void Phone() => Build("phone", WebGLTextureSubtarget.ETC2);

        /// <summary>A phone would unpack pictures for computers into its memory, and run out of it.</summary>
        private static void CheckPictures(string name, WebGLTextureSubtarget textures)
        {
            var format = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/MenuAssets/MenuBackground.png").format;
            Debug.Log($"[Build] Pictures for {name}: {format}");
            if ((format is TextureFormat.ETC2_RGBA8Crunched or TextureFormat.ETC_RGB4Crunched) != (textures == WebGLTextureSubtarget.ETC2))
                throw new InvalidOperationException($"The pictures have the wrong format for {name}: {format}");
        }

        private const string PapyrusCopy = "Assets/PapyrusForTheWeb";

        /// <summary>
        /// The papyrus scene's signs and network are files beside the game on Windows. A browser gets them inside the game.
        /// They are in the project only during the build. Without LocalData the build works, too, and leaves the scene out.
        /// </summary>
        private static void AddPapyrus()
        {
            if (!Directory.Exists(PapyrusReader.Folder))
            {
                Debug.LogWarning("[Build] LocalData/AkuPal is missing, so this build has no papyrus scene.");
                return;
            }
            foreach (string file in Directory.GetFiles(PapyrusReader.Folder, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".onnx"))
                    continue;
                string copy = Path.Combine(PapyrusCopy, "Resources", "Papyrus", Path.GetRelativePath(PapyrusReader.Folder, file) + ".bytes");
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(file, copy, true);
            }
            AssetDatabase.Refresh();
        }

        private static void Build(string name, WebGLTextureSubtarget textures)
        {
            var compression = PlayerSettings.WebGL.compressionFormat;
            var before = EditorUserBuildSettings.webGLBuildSubtarget;
            var stripping = PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.WebGL);
            var generation = PlayerSettings.GetIl2CppCodeGeneration(NamedBuildTarget.WebGL);
            string optimization = EditorUserBuildSettings.GetPlatformSettings("WebGL", "CodeOptimization");
            // The web plays the film from its own file. The clip in the resources would be downloaded a second time.
            string reel = AssetDatabase.GetAssetPath(AIData.LoadFilm()), film = File.ReadAllText(reel);
            try
            {
                File.WriteAllText(reel, Regex.Replace(film, "clip: {.*}", "clip: {fileID: 0}"));
                AssetDatabase.ImportAsset(reel);
                AddPapyrus();
                // Gzip also works without https, for a phone in the same Wi-Fi.
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                WebImport.For(textures);
                CheckPictures(name, textures);
                // Small code: every player downloads it, and a phone has to compile it.
                PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Medium);
                PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);
                EditorUserBuildSettings.SetPlatformSettings("WebGL", "CodeOptimization", "disksize");
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Scenes/MainMenu.unity", VillageMenu.ScenePath },
                    locationPathName = "Builds/Web/" + name,
                    target = BuildTarget.WebGL,
                    subtarget = (int)textures
                });
                var result = report.summary;
                string line = $"[Build] {result.result}: {result.totalErrors} errors, {result.totalSize / 1048576} MB, {result.totalTime.TotalSeconds:0} s";
                Debug.Log(line);
                if (result.result != BuildResult.Succeeded)
                    throw new InvalidOperationException(line);
                CheckPictures(name, textures);
            }
            finally
            {
                File.WriteAllText(reel, film);
                AssetDatabase.ImportAsset(reel);
                AssetDatabase.DeleteAsset(PapyrusCopy);
                PlayerSettings.WebGL.compressionFormat = compression;
                EditorUserBuildSettings.webGLBuildSubtarget = before;
                PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, stripping);
                PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, generation);
                EditorUserBuildSettings.SetPlatformSettings("WebGL", "CodeOptimization", optimization);
            }
        }
    }
}
