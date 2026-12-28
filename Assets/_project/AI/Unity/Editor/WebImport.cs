using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Makes pictures and sounds smaller for the website, where every player downloads the whole game from one laptop. It
    /// changes only what is imported for the web: neither the asset files nor the other platforms notice it.
    /// </summary>
    internal sealed class WebImport : AssetPostprocessor
    {
        private const string Web = "WebGL";

        /// <summary>Pictures are imported again when the build changes between computers and phones.</summary>
        private const string Kind = "thoth-web-kind";

        public static void For(WebGLTextureSubtarget kind)
        {
            EditorUserBuildSettings.webGLBuildSubtarget = kind;
            // Unity puts its own setting back while it builds, and the import workers are other processes.
            Environment.SetEnvironmentVariable(Kind, kind.ToString());
            AssetDatabase.RegisterCustomDependency(Kind, Hash128.Compute(kind.ToString()));
            AssetDatabase.Refresh();
        }

        // A higher number imports everything again.
        public override uint GetVersion() => 2;

        private void OnPreprocessTexture()
        {
            if (context.selectedBuildTarget != BuildTarget.WebGL || !assetPath.StartsWith("Assets/"))
                return;
            var importer = (TextureImporter)assetImporter;
            var settings = importer.GetPlatformTextureSettings(Web);
            settings.overridden = true;
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            settings.maxTextureSize = InFours(width, height, Mathf.Min(importer.maxTextureSize, Size(assetPath)));
            context.DependsOnCustomDependency(Kind);
            settings.format = Environment.GetEnvironmentVariable(Kind) == nameof(WebGLTextureSubtarget.ETC2) ? ForPhones(importer) : TextureImporterFormat.Automatic;
            settings.textureCompression = TextureImporterCompression.Compressed;
            settings.crunchedCompression = true;
            settings.compressionQuality = 70;
            importer.SetPlatformTextureSettings(settings);
        }

        /// <summary>Every phone with WebGL 2 reads ETC2. Automatic would pack crunched pictures for computers here, too.</summary>
        private static TextureImporterFormat ForPhones(TextureImporter importer)
        {
            if (importer.textureType == TextureImporterType.SingleChannel)
                return TextureImporterFormat.Automatic;
            bool alpha = importer.textureType == TextureImporterType.NormalMap || importer.alphaSource == TextureImporterAlphaSource.FromGrayScale
                || (importer.alphaSource == TextureImporterAlphaSource.FromInput && importer.DoesSourceTextureHaveAlpha());
            return alpha ? TextureImporterFormat.ETC2_RGBA8Crunched : TextureImporterFormat.ETC_RGB4Crunched;
        }

        /// <summary>
        /// The largest size whose two sides can be divided by four. Pictures of other sizes cannot be compressed for computers,
        /// and are then eight times as large.
        /// </summary>
        private static int InFours(int width, int height, int most)
        {
            int longer = Mathf.Max(width, height), shorter = Mathf.Min(width, height);
            for (int size = Mathf.Min(most, longer); size > 64 && size > most / 2; size--)
                if (size % 4 == 0 && Mathf.RoundToInt((float)shorter * size / longer) % 4 == 0)
                    return size;
            return most;
        }

        private static int Size(string path)
        {
            // The mannequin of the starter kit is under the student's own model, and nobody sees it.
            if (path.StartsWith("Assets/Starter Assets/"))
                return 32;
            if (path.StartsWith("Assets/MenuAssets/MenuBackground"))
                return 2048;
            return 1024;
        }

        private void OnPreprocessAudio()
        {
            if (context.selectedBuildTarget != BuildTarget.WebGL)
                return;
            var importer = (AudioImporter)assetImporter;
            var settings = importer.defaultSampleSettings;
            settings.quality = assetPath.Contains("/music/") ? 0.5f : 0.35f;
            importer.defaultSampleSettings = settings;
        }

        public override int GetPostprocessOrder() => 10;
    }

    /// <summary>
    /// The network that reads the papyrus stays out of the web version together with its pictures, so its shaders can stay
    /// out, too. A browser could not run them anyway.
    /// </summary>
    internal sealed class WebShaders : IPreprocessComputeShaders, IPreprocessShaders
    {
        public int callbackOrder => 0;

        public void OnProcessComputeShader(ComputeShader shader, string kernel, IList<ShaderCompilerData> data)
        {
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.WebGL)
                data.Clear();
        }

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.WebGL && shader.name.StartsWith("Hidden/Sentis/"))
                data.Clear();
        }
    }
}
