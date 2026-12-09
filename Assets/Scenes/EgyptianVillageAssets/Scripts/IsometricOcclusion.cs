using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EgyptianVillage
{
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(Camera))]
    public sealed class IsometricOcclusion : MonoBehaviour
    {
        [SerializeField] private Transform player;
        [SerializeField] private LayerMask world = 1;
        [SerializeField, Range(0, 1)] private float obstructionOpacity = 0.2f;
        // At the village camera's pitch, this gives a sprinting player about half a second of lead.
        [SerializeField, Min(0f)] private float nearFadeDistance = 2.2f;

        private const float ObstructionFadeDuration = 0.7f;
        private const float NearFadeDuration = 0.5f;
        private const float NearPlanePadding = 0.03f;
        private static readonly int FadeOpacity = Shader.PropertyToID("_FadeOpacity");

        private sealed class Fade
        {
            public readonly Material[] Original;
            public readonly Material[] Materials;
            public readonly bool WasRenderingOff;
            public float Obstruction;
            public float Near;

            public Fade(Renderer renderer, Shader fadeShader)
            {
                WasRenderingOff = renderer.forceRenderingOff;
                Original = renderer.sharedMaterials;
                Materials = (Material[])Original.Clone();
                for (int i = 0; i < Original.Length; i++)
                {
                    var source = Original[i];
                    if (!source || source.shader.name != "Universal Render Pipeline/Lit")
                        continue;

                    Materials[i] = new Material(source)
                    {
                        shader = fadeShader,
                        shaderKeywords = source.shaderKeywords,
                        renderQueue = source.renderQueue
                    };
                    Materials[i].SetOverrideTag("RenderType", source.GetTag("RenderType", false));
                }
                renderer.sharedMaterials = Materials;
            }
        }

        private readonly Dictionary<Renderer, Fade> fades = new();
        private readonly HashSet<Renderer> obstructing = new();
        private readonly HashSet<Renderer> nearCamera = new();
        private readonly HashSet<Renderer> clipping = new();
        private readonly List<Renderer> cleared = new();
        private readonly RaycastHit[] hits = new RaycastHit[64];
        private MeshRenderer[] worldRenderers;
        private Camera view;
        private Shader fadeShader;

        public bool IsFaded(Collider collider) =>
            collider.TryGetComponent<Renderer>(out var renderer) && fades.ContainsKey(renderer);

        private void OnEnable()
        {
            view = GetComponent<Camera>();
            fadeShader = Resources.Load<Shader>("VillageOcclusionFade");
            RefreshRenderers();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => RefreshRenderers();

        private void RefreshRenderers() =>
            worldRenderers = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        private void LateUpdate()
        {
            if (!fadeShader)
                return;

            FindObstructions();
            FindNearCameraGeometry();
            AdvanceFades(Time.unscaledDeltaTime);
        }

        private void FindObstructions()
        {
            obstructing.Clear();
            if (!player)
                return;

            Vector3 line = player.position + Vector3.up - transform.position;
            int count = Physics.SphereCastNonAlloc(transform.position, 0.24f, line.normalized, hits,
                line.magnitude, world, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                if (hits[i].collider.TryGetComponent<Renderer>(out var renderer) && CanFade(renderer))
                {
                    obstructing.Add(renderer);
                    Track(renderer);
                }
            }
        }

        private void FindNearCameraGeometry()
        {
            nearCamera.Clear();
            clipping.Clear();

            float near = view.nearClipPlane;
            float start = near - NearPlanePadding;
            float end = near + nearFadeDistance;
            // The village camera is orthographic, so its near-plane footprint has a constant size.
            float height = view.orthographicSize;
            float width = height * view.aspect;
            var localToWorld = transform.localToWorldMatrix;
            var worldToCamera = transform.worldToLocalMatrix;
            var slab = new Bounds(new Vector3(0, 0, (start + end) * 0.5f),
                new Vector3(2 * width, 2 * height, end - start));
            var worldSlab = TransformBounds(slab, localToWorld);

            foreach (var renderer in worldRenderers)
            {
                if (!CanFade(renderer) || !worldSlab.Intersects(renderer.bounds))
                    continue;

                var bounds = TransformBounds(renderer.localBounds, worldToCamera * renderer.localToWorldMatrix);
                if (!slab.Intersects(bounds))
                    continue;

                nearCamera.Add(renderer);
                if (bounds.min.z <= near + NearPlanePadding)
                    clipping.Add(renderer);
                Track(renderer);
            }
        }

        private bool CanFade(Renderer renderer) =>
            renderer && renderer.enabled && renderer.gameObject.activeInHierarchy
            && (world.value & (1 << renderer.gameObject.layer)) != 0
            && (!player || !renderer.transform.IsChildOf(player))
            && (!renderer.forceRenderingOff || fades.ContainsKey(renderer));

        private static Bounds TransformBounds(Bounds bounds, Matrix4x4 matrix)
        {
            Vector3 size = bounds.extents;
            Vector3 x = matrix.MultiplyVector(new Vector3(size.x, 0, 0));
            Vector3 y = matrix.MultiplyVector(new Vector3(0, size.y, 0));
            Vector3 z = matrix.MultiplyVector(new Vector3(0, 0, size.z));
            Vector3 extents = new(
                Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
                Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
            return new Bounds(matrix.MultiplyPoint3x4(bounds.center), 2 * extents);
        }

        private void Track(Renderer renderer)
        {
            if (!fades.ContainsKey(renderer))
                fades.Add(renderer, new Fade(renderer, fadeShader));
        }

        private void AdvanceFades(float deltaTime)
        {
            foreach (var entry in fades)
            {
                var renderer = entry.Key;
                var fade = entry.Value;
                if (CanFade(renderer))
                {
                    fade.Obstruction = Mathf.MoveTowards(fade.Obstruction, obstructing.Contains(renderer) ? 1f : 0f,
                        deltaTime / ObstructionFadeDuration);
                    // Finish immediately if fast camera motion reaches the plane before the fade finishes.
                    fade.Near = clipping.Contains(renderer) ? 1f : Mathf.MoveTowards(fade.Near,
                        nearCamera.Contains(renderer) ? 1f : 0f, deltaTime / NearFadeDuration);
                    if (fade.Obstruction > 0f || fade.Near > 0f
                        || obstructing.Contains(renderer) || nearCamera.Contains(renderer))
                    {
                        ApplyOpacity(renderer, fade);
                        continue;
                    }
                }

                Restore(renderer, fade);
                cleared.Add(renderer);
            }

            foreach (var renderer in cleared)
                fades.Remove(renderer);
            cleared.Clear();
        }

        private void ApplyOpacity(Renderer renderer, Fade fade)
        {
            float obstruction = Mathf.Sin(fade.Obstruction * Mathf.PI * 0.5f);
            float opacity = Mathf.Lerp(1f, obstructionOpacity, obstruction) * (1f - fade.Near);
            renderer.forceRenderingOff = fade.WasRenderingOff || opacity <= 0f;
            for (int i = 0; i < fade.Materials.Length; i++)
                if (fade.Materials[i] != fade.Original[i])
                    fade.Materials[i].SetFloat(FadeOpacity, opacity);
        }

        private static void Restore(Renderer renderer, Fade fade)
        {
            if (renderer)
            {
                renderer.sharedMaterials = fade.Original;
                renderer.forceRenderingOff = fade.WasRenderingOff;
            }

            for (int i = 0; i < fade.Materials.Length; i++)
                if (fade.Materials[i] != fade.Original[i])
                    Destroy(fade.Materials[i]);
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            foreach (var entry in fades)
                Restore(entry.Key, entry.Value);
            fades.Clear();
        }
    }
}
