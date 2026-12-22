using UnityEngine;
using UnityEngine.Video;

namespace Thoth.AI.Game
{
    /// <summary>Points to the intro film, so that the film itself can stay in the Film folder.</summary>
    internal sealed class FilmReel : ScriptableObject
    {
        [SerializeField] private VideoClip clip;
        public VideoClip Clip => clip;
    }
}
