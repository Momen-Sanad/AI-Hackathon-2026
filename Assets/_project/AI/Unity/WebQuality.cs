#if UNITY_WEBGL && !UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The web version has one quality, made for phones. A computer can draw sharper: every pixel of the screen and smooth edges.
    /// </summary>
    internal static class WebQuality
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Begin()
        {
            if (Application.isMobilePlatform || QualitySettings.renderPipeline is not UniversalRenderPipelineAsset settings)
                return;
            settings.renderScale = 1;
            settings.msaaSampleCount = 4;
        }
    }
}
#endif
