using System.IO;
using UnityEditor;
using UnityEditor.Build;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Web players need the film as a file with an address. They get a smaller copy of it: every player downloads it from one laptop.
    /// </summary>
    public sealed class WebIntroFilmBuild : BuildPlayerProcessor
    {
        private const string SmallFilm = "Website/film/game_intro.mp4";

        public override int callbackOrder => 0;

        public override void PrepareForBuild(BuildPlayerContext context)
        {
            if (context.BuildPlayerOptions.target != BuildTarget.WebGL)
                return;

            var reel = AIData.LoadFilm();
            if (File.Exists(SmallFilm))
                context.AddAdditionalPathToStreamingAssets(Path.GetFullPath(SmallFilm), IntroFilm.WebFilmFile);
            else if (reel && reel.Clip)
                context.AddAdditionalPathToStreamingAssets(AssetDatabase.GetAssetPath(reel.Clip), IntroFilm.WebFilmFile);
        }
    }
}
