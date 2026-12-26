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
        [SerializeField] private Transform[] permanentSurfaces = System.Array.Empty<Transform>();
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
            public readonly MeshFilter Filter;
            public readonly Mesh OriginalMesh;
            private readonly int firstFadingSlot;
            public float Obstruction;
            public float Near;

            public Fade(Renderer renderer, Shader fadeShader, Mesh cutaway)
            {
                WasRenderingOff = renderer.forceRenderingOff;
                Original = renderer.sharedMaterials;
                if (cutaway && Original.Length == 1 && renderer.TryGetComponent(out MeshFilter filter))
                {
                    Filter = filter;
                    OriginalMesh = filter.sharedMesh;
                    filter.sharedMesh = cutaway;
                    // The base keeps the original stone material, even when the upper shell is fully hidden.
                    Materials = new[] { Original[0], Original[0] };
                    firstFadingSlot = 1;
                }
                else
                    Materials = (Material[])Original.Clone();

                for (int i = firstFadingSlot; i < Materials.Length; i++)
                {
                    var source = Materials[i];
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

            public bool KeepsFloor => firstFadingSlot == 1;

            public bool IsFadeMaterial(int index) => index >= firstFadingSlot
                && Materials[index] != Original[KeepsFloor ? 0 : index];
        }

        private readonly Dictionary<Renderer, Fade> fades = new();
        private readonly HashSet<Renderer> obstructing = new();
        private readonly HashSet<Renderer> nearCamera = new();
        private readonly HashSet<Renderer> clipping = new();
        private readonly Dictionary<Renderer, IndoorCutaway> indoorMembers = new();
        private readonly Dictionary<IndoorCutaway, List<Renderer>> indoorGroups = new();
        private readonly HashSet<Renderer> indoorKeepVisible = new();
        private readonly HashSet<Renderer> indoorHideWhenObstructing = new();
        private readonly List<Renderer> cleared = new();
        private readonly RaycastHit[] hits = new RaycastHit[64];
        private readonly Collider[] overlaps = new Collider[64];
        private readonly HashSet<Renderer> worldRenderers = new();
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

        private void RefreshRenderers()
        {
            indoorMembers.Clear();
            indoorGroups.Clear();
            indoorKeepVisible.Clear();
            indoorHideWhenObstructing.Clear();
            foreach (var surface in permanentSurfaces)
                if (surface)
                    indoorKeepVisible.UnionWith(surface.GetComponentsInChildren<Renderer>(true));
            foreach (var room in FindObjectsByType<IndoorCutaway>(FindObjectsSortMode.None))
            {
                if (!room.Shell || !room.CutawayMesh)
                    continue;

                var members = new List<Renderer> { room.Shell };
                foreach (var attachment in room.AttachedToShell)
                    if (attachment)
                        members.AddRange(attachment.GetComponentsInChildren<Renderer>(true));

                indoorGroups.Add(room, members);
                foreach (var renderer in members)
                    indoorMembers[renderer] = room;
                foreach (var renderer in room.AlwaysVisible)
                    indoorKeepVisible.Add(renderer);
                foreach (var renderer in room.HideWhenObstructing)
                    indoorHideWhenObstructing.Add(renderer);
            }

            worldRenderers.Clear();
            foreach (var renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (indoorKeepVisible.Contains(renderer) || renderer.GetComponentInParent<ParticleSystem>())
                    continue;
                if (indoorMembers.ContainsKey(renderer) || renderer.bounds.size.y > 0.65f)
                    worldRenderers.Add(renderer);
            }
        }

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

            foreach (var room in indoorGroups.Keys)
                if (room && room.isActiveAndEnabled && room.Contains(player.position))
                    Mark(room.Shell, obstructing);

            Vector3 line = player.position + Vector3.up - transform.position;
            int count = Physics.SphereCastNonAlloc(transform.position, 0.24f, line.normalized, hits,
                line.magnitude, world, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                if (hits[i].collider.TryGetComponent<Renderer>(out var renderer) && CanFade(renderer))
                    Mark(renderer, obstructing);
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

            foreach (var room in indoorGroups.Keys)
                if (room && room.isActiveAndEnabled && room.Shell && player && room.Contains(player.position))
                    Mark(room.Shell, nearCamera);

            foreach (var renderer in worldRenderers)
            {
                if (!CanFade(renderer) || !worldSlab.Intersects(renderer.bounds))
                    continue;

                var bounds = TransformBounds(renderer.localBounds, worldToCamera * renderer.localToWorldMatrix);
                if (!slab.Intersects(bounds))
                    continue;

                bool overlapsClipPlane = bounds.min.z <= near + NearPlanePadding;
                if (TryGetIndoorGroup(renderer, out var room))
                {
                    // An entire room fits inside its shell's bounds. Only start the approach fade
                    // when the camera slab reaches actual building geometry.
                    if (renderer != room.Shell || !renderer.TryGetComponent(out Collider shellCollider)
                        || !OverlapsShell(shellCollider, slab))
                        continue;
                    var planeSlab = new Bounds(new Vector3(0, 0, near),
                        new Vector3(2 * width, 2 * height, 2 * NearPlanePadding));
                    overlapsClipPlane = overlapsClipPlane && OverlapsShell(shellCollider, planeSlab);
                }

                Mark(renderer, nearCamera);
                if (overlapsClipPlane)
                    Mark(renderer, clipping);
            }
        }

        private bool OverlapsShell(Collider shell, Bounds slab)
        {
            Vector3 center = transform.TransformPoint(slab.center);
            int count = Physics.OverlapBoxNonAlloc(center, slab.extents, overlaps, transform.rotation,
                world, QueryTriggerInteraction.Ignore);
            var results = count == overlaps.Length
                ? Physics.OverlapBox(center, slab.extents, transform.rotation, world, QueryTriggerInteraction.Ignore)
                : overlaps;
            return System.Array.IndexOf(results, shell, 0, results == overlaps ? count : results.Length) >= 0;
        }

        private bool CanFade(Renderer renderer) =>
            renderer && renderer.enabled && renderer.gameObject.activeInHierarchy
            && (world.value & (1 << renderer.gameObject.layer)) != 0
            && !indoorKeepVisible.Contains(renderer)
            && worldRenderers.Contains(renderer)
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

        private bool TryGetIndoorGroup(Renderer renderer, out IndoorCutaway room) =>
            indoorMembers.TryGetValue(renderer, out room) && room && room.isActiveAndEnabled;

        private void Mark(Renderer renderer, HashSet<Renderer> targets)
        {
            if (!TryGetIndoorGroup(renderer, out var room))
            {
                MarkRenderer(renderer, targets, null);
                return;
            }

            foreach (var member in indoorGroups[room])
                if (CanFade(member))
                    MarkRenderer(member, targets, member == room.Shell ? room.CutawayMesh : null);
        }

        private void MarkRenderer(Renderer renderer, HashSet<Renderer> targets, Mesh cutaway)
        {
            targets.Add(renderer);
            if (!fades.ContainsKey(renderer))
                fades.Add(renderer, new Fade(renderer, fadeShader, cutaway));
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
            float target = indoorHideWhenObstructing.Contains(renderer)
                || (player && TryGetIndoorGroup(renderer, out var room) && room.Contains(player.position))
                ? 0f : obstructionOpacity;
            float opacity = Mathf.Lerp(1f, target, obstruction) * (1f - fade.Near);
            renderer.forceRenderingOff = fade.WasRenderingOff || (!fade.KeepsFloor && opacity <= 0f);
            for (int i = 0; i < fade.Materials.Length; i++)
                if (fade.IsFadeMaterial(i))
                    fade.Materials[i].SetFloat(FadeOpacity, opacity);
        }

        private static void Restore(Renderer renderer, Fade fade)
        {
            if (fade.Filter)
                fade.Filter.sharedMesh = fade.OriginalMesh;
            if (renderer)
            {
                renderer.sharedMaterials = fade.Original;
                renderer.forceRenderingOff = fade.WasRenderingOff;
            }

            for (int i = 0; i < fade.Materials.Length; i++)
                if (fade.IsFadeMaterial(i))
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
