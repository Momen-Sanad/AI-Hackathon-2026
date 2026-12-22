using UnityEditor;
using UnityEngine;

namespace Thoth.AI.Game.Editor
{
    /// <summary>The import settings for the story's own sounds: the music is streamed, the short effects are ready at once.</summary>
    internal sealed class SoundImport : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/ThothAudio/"))
                return;
            var importer = (AudioImporter)assetImporter;
            bool isMusic = assetPath.Contains("/music/");
            importer.forceToMono = false;
            importer.loadInBackground = isMusic;
            var settings = importer.defaultSampleSettings;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.8f;
            settings.loadType = isMusic ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.preloadAudioData = !isMusic;
            importer.defaultSampleSettings = settings;
        }
    }
}
