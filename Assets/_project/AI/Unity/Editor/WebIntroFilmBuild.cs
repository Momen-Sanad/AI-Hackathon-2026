using UnityEditor;
using UnityEditor.Build;

namespace Thoth.AI.Game.Editor
{
    /// <summary>Web players need the original MP4 as a URL-addressable streaming asset.</summary>
    public sealed class WebIntroFilmBuild : BuildPlayerProcessor
    {
        public override int callbackOrder => 0;

        public override void PrepareForBuild(BuildPlayerContext context)
        {
            if (context.BuildPlayerOptions.target != BuildTarget.WebGL)
                return;

            var reel = AIData.LoadFilm();
            if (!reel || !reel.Clip)
                return;

            context.AddAdditionalPathToStreamingAssets(AssetDatabase.GetAssetPath(reel.Clip), IntroFilm.WebFilmFile);
        }
    }
}
