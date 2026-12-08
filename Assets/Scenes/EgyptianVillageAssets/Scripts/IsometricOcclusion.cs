using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EgyptianVillage
{
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(Camera))]
    public sealed class IsometricOcclusion : MonoBehaviour
    {
        [SerializeField] private Transform player;
        [SerializeField] private LayerMask world = 1;
        [SerializeField, Range(0, 1)] private float obstructionOpacity = 0.2f;

        private const float FadeDuration = 0.7f;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private sealed class Fade
        {
            public readonly Material[] Original;
            public readonly Material[] Transparent;
            public float Progress;

            public Fade(Renderer renderer)
            {
                Original = renderer.sharedMaterials;
                Transparent = System.Array.ConvertAll(Original, MakeTransparent);
                renderer.sharedMaterials = Transparent;
            }
        }

        private readonly Dictionary<Renderer, Fade> fades = new();
        private readonly HashSet<Renderer> obstructing = new();
        private readonly List<Renderer> cleared = new();
        private readonly RaycastHit[] hits = new RaycastHit[64];

        public bool IsFaded(Collider collider) =>
            collider.TryGetComponent<Renderer>(out var renderer) && fades.ContainsKey(renderer);

        private void LateUpdate()
        {
            obstructing.Clear();
            Vector3 target = player.position + Vector3.up;
            Vector3 line = target - transform.position;
            int count = Physics.SphereCastNonAlloc(transform.position, 0.24f, line.normalized, hits,
                line.magnitude, world, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                if (!hits[i].collider.TryGetComponent<Renderer>(out var renderer))
                    continue;

                obstructing.Add(renderer);
                if (!fades.ContainsKey(renderer))
                    fades.Add(renderer, new Fade(renderer));
            }

            AdvanceFades(Time.unscaledDeltaTime);
        }

        private void AdvanceFades(float deltaTime)
        {
            foreach (var entry in fades)
            {
                var renderer = entry.Key;
                var fade = entry.Value;
                bool blocked = obstructing.Contains(renderer);
                float progress = Mathf.MoveTowards(fade.Progress, blocked ? 1f : 0f,
                    deltaTime / FadeDuration);
                if (!renderer || (!blocked && progress <= 0f))
                {
                    Restore(renderer, fade);
                    cleared.Add(renderer);
                    continue;
                }

                if (progress != fade.Progress)
                {
                    fade.Progress = progress;
                    // The vertical component of the quarter-circle gives an eased fade.
                    float eased = Vector3.Slerp(Vector3.right, Vector3.up, progress).y;
                    ApplyOpacity(fade, Mathf.Lerp(1f, obstructionOpacity, eased));
                }
            }

            foreach (var renderer in cleared)
                fades.Remove(renderer);
            cleared.Clear();
        }

        private static void ApplyOpacity(Fade fade, float opacity)
        {
            for (int i = 0; i < fade.Transparent.Length; i++)
            {
                if (fade.Transparent[i] == fade.Original[i])
                    continue;

                var color = fade.Original[i].GetColor(BaseColor);
                color.a *= opacity;
                fade.Transparent[i].SetColor(BaseColor, color);
            }
        }

        private static Material MakeTransparent(Material original)
        {
            if (!original || !original.HasProperty("_Surface") || !original.HasProperty(BaseColor))
                return original;

            var material = new Material(original);
            material.SetFloat("_Surface", 1);
            material.SetFloat("_ZWrite", 0);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.DisableKeyword("_ALPHAMODULATE_ON");
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        private static void Restore(Renderer renderer, Fade fade)
        {
            if (renderer)
                renderer.sharedMaterials = fade.Original;

            for (int i = 0; i < fade.Transparent.Length; i++)
                if (fade.Transparent[i] != fade.Original[i])
                    Destroy(fade.Transparent[i]);
        }

        private void OnDisable()
        {
            foreach (var entry in fades)
                Restore(entry.Key, entry.Value);
            fades.Clear();
        }
    }
}
