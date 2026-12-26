using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The hall of the intro film, built again from simple shapes far below the village: the pillars, the ropes, the dark
    /// floor and the stone. The film is a finished file, and this hall can show the player's own signs on the stone.
    /// </summary>
    internal sealed class MuseumHall : MonoBehaviour
    {
        public const float StoneWidth = 1.25f, StoneHeight = 1.55f, PlinthTop = 0.70f;
        private const float Shoulders = 1.10f;
        /// <summary>How far down the carving goes. The stone has 1240 of these.</summary>
        private const float ReliefHeight = 690;
        private const int Width = 1600, Height = 663;
        /// <summary>Unity's own layer for effects. Only the light and lens effects of the hall are on it.</summary>
        private const int EffectsLayer = 1;
        private static readonly Color Carved = new(0.10f, 0.055f, 0.03f), Edge = new(0.96f, 0.84f, 0.64f, 0.55f), Bright = new(1, 0.94f, 0.52f), Halo = new(1, 0.70f, 0.10f);

        private AIWorld world;
        private Material plain;
        private Camera view, below;
        private RenderTexture picture, mirror;
        private Light key, caseLight, touch;
        private readonly List<(Light light, float power)> others = new();
        private DepthOfField focus;
        private VolumeProfile lens;
        private (RawImage signs, RawImage glow) relief;
        private readonly List<UnityEngine.Object> made = new();
        private (Light sun, bool wasOn, bool fog, float reflections, AmbientMode mode, int seen) before;
        private bool isOpen;

        public Texture Picture => picture;
        /// <summary>The middle of the papyrus in its glass case.</summary>
        public Vector3 Papyrus => At(2.5f, 1.06f, -1.15f);
        /// <summary>The feather of Ma'at, where the hand lay in the film.</summary>
        public Vector3 FirstSign => At(0.17f, 1.68f, -0.02f);

        public Vector3 At(float x, float y, float z) => transform.position + new Vector3(x, y, z);

        /// <param name="signs">The signs that the player's own stone has. They stand under the gods, where the stone was smooth in the film.</param>
        public static MuseumHall Create(AIWorld world, Material plain, IReadOnlyList<IReadOnlyList<IReadOnlyList<Point>>> signs)
        {
            var hall = new GameObject("Museum").AddComponent<MuseumHall>();
            hall.transform.position = new Vector3(0, -400, 0);
            hall.world = world;
            hall.plain = plain;
            hall.Build(signs);
            return hall;
        }

        // ---------------------------------------------------------------- the light and the camera

        /// <summary>The sun and the air of the village stay outside.</summary>
        public void Open()
        {
            if (isOpen)
                return;
            isOpen = true;
            var sun = RenderSettings.sun ? RenderSettings.sun : FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(light => light.type == LightType.Directional);
            before = (sun, sun && sun.enabled, RenderSettings.fog, RenderSettings.reflectionIntensity, RenderSettings.ambientMode, world.View.cullingMask);
            if (sun)
                sun.enabled = false;
            RenderSettings.fog = false;
            RenderSettings.reflectionIntensity = 0;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // A page covers the village, so it doesn't have to be drawn.
            world.View.cullingMask = 0;
            view.enabled = below.enabled = true;
        }

        public void Close()
        {
            if (!isOpen)
                return;
            isOpen = false;
            if (before.sun)
                before.sun.enabled = before.wasOn;
            (RenderSettings.fog, RenderSettings.reflectionIntensity, RenderSettings.ambientMode) = (before.fog, before.reflections, before.mode);
            if (world && world.View)
                world.View.cullingMask = before.seen;
            if (view)
                view.enabled = below.enabled = false;
        }

        private void OnDestroy()
        {
            Close();
            foreach (var thing in made)
                Destroy(thing);
            foreach (var target in new[] { picture, mirror })
                if (target)
                    target.Release();
        }

        /// <param name="light">How bright the hall is, and separately the lamp above the stone.</param>
        /// <param name="glow">How much the signs of Thoth and Ma'at shine, as when they were touched in the film.</param>
        public void Light(float light, float stone, float papyrus, float glow)
        {
            key.intensity = 82 * stone;
            caseLight.intensity = 34 * papyrus;
            touch.intensity = 0.5f * glow;
            relief.signs.color = Color.Lerp(Carved, Bright, 1.4f * glow);
            relief.glow.color = new Color(Halo.r, Halo.g, Halo.b, Mathf.Clamp01(glow));
            foreach (var (lamp, power) in others)
                lamp.intensity = power * light;
            // The village sets its own light every frame, so this has to come later than it.
            RenderSettings.ambientSkyColor = new Color(0.15f, 0.16f, 0.25f) * light;
            RenderSettings.ambientEquatorColor = new Color(0.13f, 0.125f, 0.17f) * light;
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.075f, 0.09f) * light;
        }

        public void Look(Vector3 from, Vector3 to, float angle, float sharpAt)
        {
            (from, to) = (transform.position + from, transform.position + to);
            view.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
            view.fieldOfView = below.fieldOfView = angle;
            focus.focusDistance.value = sharpAt > 0 ? sharpAt : Vector3.Distance(from, to);
            // The same look from under the floor. Turned round, so that nothing is seen inside out.
            float floor = transform.position.y;
            Vector3 Down(Vector3 way) => new(way.x, -way.y, way.z);
            below.transform.SetPositionAndRotation(new Vector3(from.x, 2 * floor - from.y, from.z),
                Quaternion.LookRotation(Down(view.transform.forward), -Down(view.transform.up)));
        }

        // ---------------------------------------------------------------- building

        private Material Paint(Color color, float smooth = 0.15f, Texture texture = null, Color? shine = null)
        {
            var paint = new Material(plain) { color = color, mainTexture = texture };
            paint.SetFloat("_Smoothness", smooth);
            paint.SetFloat("_Metallic", 0);
            if (shine is { } light)
            {
                paint.EnableKeyword("_EMISSION");
                paint.SetColor("_EmissionColor", light);
            }
            made.Add(paint);
            return paint;
        }

        private GameObject Shape(PrimitiveType kind, Vector3 middle, Vector3 size, Material paint, Quaternion? turn = null)
        {
            var part = GameObject.CreatePrimitive(kind);
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(transform, false);
            part.transform.localPosition = middle;
            part.transform.localRotation = turn ?? Quaternion.identity;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = paint;
            return part;
        }

        private GameObject Block(float x, float bottom, float z, float width, float height, float depth, Material paint) =>
            Shape(PrimitiveType.Cube, new Vector3(x, bottom + height / 2, z), new Vector3(width, height, depth), paint);

        private void Piece(string name, Mesh mesh, Vector3 place, Material paint)
        {
            made.Add(mesh);
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(transform, false);
            part.transform.localPosition = place;
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<Renderer>().sharedMaterial = paint;
        }

        /// <summary>A pillar with flat sides that gets a little thinner.</summary>
        private static Mesh Pillar(int sides, float bottom, float top, float height)
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                Vector3 Corner(int index, float radius, float y)
                {
                    float angle = 2 * Mathf.PI * (index + 0.5f) / sides;
                    return new Vector3(radius * Mathf.Cos(angle), y, radius * Mathf.Sin(angle));
                }
                int first = points.Count;
                points.AddRange(new[] { Corner(i, bottom, 0), Corner(i, top, height), Corner(i + 1, top, height), Corner(i + 1, bottom, 0) });
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
                int cap = points.Count;
                points.AddRange(new[] { new Vector3(0, height, 0), Corner(i + 1, top, height), Corner(i, top, height) });
                triangles.AddRange(new[] { cap, cap + 1, cap + 2 });
            }
            return Finish(points, triangles, null);
        }

        /// <summary>A slab with a round top. Its front is at z = 0.</summary>
        private static Mesh Slab(float width, float height, float shoulders, float depth)
        {
            var outline = new List<Vector2> { new(-width / 2, 0), new(-width / 2, shoulders) };
            const int steps = 28;
            for (int i = 1; i < steps; i++)
            {
                float angle = Mathf.PI * (1 - i / (float)steps);
                outline.Add(new Vector2(width / 2 * Mathf.Cos(angle), shoulders + (height - shoulders) * Mathf.Sin(angle)));
            }
            outline.Add(new Vector2(width / 2, shoulders));
            outline.Add(new Vector2(width / 2, 0));
            var points = new List<Vector3>();
            var triangles = new List<int>();
            var spots = new List<Vector2>();
            void Corner(Vector2 at, float z, Vector2 spot)
            {
                points.Add(new Vector3(at.x, at.y, z));
                spots.Add(spot);
            }
            var middle = new Vector2(0, shoulders / 2);
            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Count];
                int first = points.Count;
                foreach (var corner in new[] { middle, a, b })
                    Corner(corner, 0, corner);
                triangles.AddRange(new[] { first, first + 1, first + 2 });
                first = points.Count;
                float along = 0.7f * i;
                Corner(a, 0, new Vector2(along, 0));
                Corner(a, depth, new Vector2(along, depth));
                Corner(b, depth, new Vector2(along + Vector2.Distance(a, b), depth));
                Corner(b, 0, new Vector2(along + Vector2.Distance(a, b), 0));
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            return Finish(points, triangles, spots);
        }

        private static Mesh Finish(List<Vector3> points, List<int> triangles, List<Vector2> spots)
        {
            var mesh = new Mesh();
            mesh.SetVertices(points);
            mesh.SetTriangles(triangles, 0);
            if (spots != null)
                mesh.SetUVs(0, spots);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Rough limestone, 1 m wide.</summary>
        private Texture2D Limestone()
        {
            const int size = 512;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Mirror, anisoLevel = 4 };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float grain = 0.10f * Mathf.PerlinNoise(x * 0.09f, y * 0.09f) + 0.13f * Mathf.PerlinNoise(x * 0.31f + 40, y * 0.31f) + 0.08f * Mathf.PerlinNoise(x * 0.013f, y * 0.017f + 9);
                float light = 0.80f + grain;
                pixels[y * size + x] = new Color(light, light * 0.955f, light * 0.89f);
            }
            texture.SetPixels32(pixels);
            texture.Apply(true);
            made.Add(texture);
            return texture;
        }

        private void Build(IReadOnlyList<IReadOnlyList<IReadOnlyList<Point>>> signs)
        {
            var rough = Limestone();
            Material wall = Paint(new Color(0.075f, 0.085f, 0.16f)), pillar = Paint(new Color(0.60f, 0.54f, 0.45f), 0.1f, rough), foot = Paint(new Color(0.62f, 0.54f, 0.43f), 0.1f, rough),
                stone = Paint(new Color(0.74f, 0.63f, 0.52f), 0.05f, rough), plinth = Paint(new Color(0.36f, 0.36f, 0.42f), 0.25f), gold = Paint(new Color(0.80f, 0.60f, 0.24f), 0.6f),
                sand = Paint(new Color(0.55f, 0.43f, 0.31f), 0.1f, rough), night = Paint(new Color(0.13f, 0.15f, 0.27f), 0.2f), red = Paint(new Color(0.38f, 0.04f, 0.07f), 0.2f),
                green = Paint(new Color(0.10f, 0.34f, 0.25f), 0.2f), blue = Paint(new Color(0.10f, 0.20f, 0.52f), 0.3f);
            Block(0, 0, 3.2f, 18, 7, 0.3f, wall);
            Block(0, 0, 3.0f, 18, 0.28f, 0.2f, night);
            foreach (int side in new[] { -1, 1 })
            {
                Block(7.4f * side, 0, -6, 0.3f, 7, 20, wall);
                foreach (float z in new[] { 1.2f, -3.1f, -7.4f })
                {
                    Block(3.1f * side, 0, z, 1.55f, 0.34f, 1.55f, foot);
                    Piece("Pillar", Pillar(8, 0.56f, 0.46f, 4.6f), new Vector3(3.1f * side, 0.34f, z), pillar);
                    Piece("Capital", Pillar(8, 0.50f, 0.86f, 0.6f), new Vector3(3.1f * side, 4.94f, z), z > 0 ? green : blue);
                }
                // What else is in the hall. Nothing of it is a copy of a real thing.
                foreach (float z in new[] { -0.9f, -5.2f })
                {
                    Block(5.8f * side, 0, z, 1.7f, 0.55f, 1.5f, night);
                    Block(5.8f * side, 0.55f, z, 1.45f, 0.5f, 1.25f, sand);
                    if (z > -2)
                        Piece("Obelisk", Pillar(4, 0.42f, 0.24f, 2.3f), new Vector3(5.8f * side, 1.05f, z), sand);
                    else
                    {
                        Block(5.8f * side, 1.05f, z, 0.9f, 1.3f, 0.8f, sand);
                        Block(5.8f * side, 2.35f, z, 1.0f, 0.22f, 0.9f, gold);
                    }
                }
                // The ropes.
                Vector3 near = new(1.35f * side, 0, -1.55f), far = new(1.35f * side, 0, 0.25f);
                foreach (var post in new[] { near, far })
                {
                    Shape(PrimitiveType.Cylinder, post + Vector3.up * 0.02f, new Vector3(0.30f, 0.02f, 0.30f), gold);
                    Shape(PrimitiveType.Cylinder, post + Vector3.up * 0.46f, new Vector3(0.045f, 0.46f, 0.045f), gold);
                    Shape(PrimitiveType.Sphere, post + Vector3.up * 0.95f, Vector3.one * 0.10f, gold);
                }
                const int links = 12;
                Vector3 Hang(int i) => Vector3.Lerp(near, far, i / (float)links) + Vector3.up * (0.88f - 0.26f * Mathf.Sin(Mathf.PI * i / links));
                for (int i = 0; i < links; i++)
                {
                    Vector3 a = Hang(i), b = Hang(i + 1);
                    Shape(PrimitiveType.Capsule, (a + b) / 2, new Vector3(0.034f, Vector3.Distance(a, b) / 2 + 0.01f, 0.034f), red, Quaternion.FromToRotation(Vector3.up, b - a));
                }
            }
            Block(0, 0, 0.12f, 1.75f, PlinthTop, 0.62f, plinth);
            Piece("Stone", Slab(StoneWidth, StoneHeight, Shoulders, 0.22f), new Vector3(0, PlinthTop, 0), stone);
            Carve(signs);
            Case(plinth, gold);
            Floor();
            Lights();
            Cameras();
            Look(new Vector3(0, 1.7f, -6), new Vector3(0, 1.3f, 0), 40, 0);
            Light(1, 1, 0.2f, 0);
        }

        private void Carve(IReadOnlyList<IReadOnlyList<IReadOnlyList<Point>>> signs)
        {
            var face = UIKit.WorldCanvas("Carving", transform, new Vector2(1000, 1240), StoneWidth / 1000);
            face.transform.localPosition = new Vector3(0, PlinthTop, -0.004f);
            HieroglyphRenderer Sign(float x, float y, float size, IReadOnlyList<IReadOnlyList<Point>> strokes, float thick)
            {
                StoryUI.Sign(face.transform, x + 0.18f * thick, y - 0.30f * thick, size, Edge, strokes, thick);
                return StoryUI.Sign(face.transform, x, y, size, Carved, strokes, thick);
            }
            relief = StoryUI.Relief(face.transform, 0, 1240 - ReliefHeight, 1000, ReliefHeight, new Rect(0, 0, 1, 1), Carved);
            // Up to four in a row. With more there are two rows, and the signs get a little smaller.
            int count = Mathf.Min(StoneScreen.MaxWords, signs.Count), upper = count > 4 ? (count + 1) / 2 : count;
            float size = count > 4 ? 160 : 185;
            for (int i = 0; i < count; i++)
            {
                bool isBelow = i >= upper;
                int inRow = isBelow ? count - upper : upper, place = isBelow ? i - upper : i;
                Sign(500 + (place - (inRow - 1) / 2f) * 230 - size / 2, isBelow ? 145 : 525 - size, size, signs[i], 13);
            }
        }

        /// <summary>The papyrus that knows better, under glass.</summary>
        private void Case(Material foot, Material gold)
        {
            Block(2.5f, 0, -1.15f, 1.25f, 0.93f, 0.75f, foot);
            Block(2.5f, 0.93f, -0.90f, 1.25f, 0.10f, 0.22f, foot);
            var turn = Quaternion.Euler(-14, 0, 0);
            Shape(PrimitiveType.Cube, new Vector3(2.5f, 0.98f, -1.15f), new Vector3(1.32f, 0.06f, 0.86f), gold, turn);
            var sheet = UIKit.WorldCanvas("Papyrus", transform, new Vector2(1000, 600), 0.00118f);
            sheet.transform.localPosition = new Vector3(2.5f, 1.016f, -1.159f) - Quaternion.Euler(76, 0, 0) * Vector3.up * 0.354f;
            sheet.transform.localRotation = Quaternion.Euler(76, 0, 0);
            UIKit.Fill(UIKit.Box("Sheet", sheet.transform, 0, 0, 1000, 600), new Color(0.80f, 0.64f, 0.38f));
            Color ink = new(0.12f, 0.07f, 0.05f), rubric = new(0.55f, 0.12f, 0.08f);
            var random = new System.Random(29);
            // Lines of small strokes. They only look like writing from far away and are no text.
            for (int row = 0; row < 7; row++)
            for (float x = 940; x > (row == 6 ? 420 : 60);)
            {
                float wide = 14 + 34 * (float)random.NextDouble();
                var strokes = Enumerable.Range(0, 2).Select(_ => (IReadOnlyList<Point>)Enumerable.Range(0, 3).Select(_ => new Point(100 * random.NextDouble(), 100 * random.NextDouble())).ToArray()).ToArray();
                StoryUI.Sign(sheet.transform, x - wide, 510 - 74 * row, Mathf.Max(26, wide), row == 0 ? rubric : ink, strokes, 5);
                x -= wide + 12;
            }
        }

        private void Floor()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(floor.GetComponent<Collider>());
            floor.name = "Floor";
            floor.transform.SetParent(transform, false);
            floor.transform.localPosition = new Vector3(0, 0, -6);
            floor.transform.localRotation = Quaternion.Euler(90, 0, 0);
            floor.transform.localScale = new Vector3(18, 22, 1);
            mirror = new RenderTexture(Width / 2, Height / 2, 24) { name = "Under the museum floor", wrapMode = TextureWrapMode.Clamp };
            var paint = new Material(Resources.Load<Shader>("ThothAI/museum_floor"));
            paint.SetTexture("_Mirror", mirror);
            paint.SetVector("_Middle", transform.position + new Vector3(0, 0, -0.6f));
            made.Add(paint);
            made.Add(mirror);
            var renderer = floor.GetComponent<Renderer>();
            renderer.sharedMaterial = paint;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private Light Lamp(LightType kind, Vector3 from, Vector3 to, Color color, float power, float range, float angle, bool shadows)
        {
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = from;
            if (to != from)
                lamp.transform.localRotation = Quaternion.LookRotation(to - from);
            (lamp.type, lamp.color, lamp.intensity, lamp.range, lamp.spotAngle, lamp.innerSpotAngle) = (kind, color, power, range, angle, 0.55f * angle);
            lamp.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            lamp.shadowStrength = 0.9f;
            return lamp;
        }

        private void Lights()
        {
            Color warm = new(1, 0.90f, 0.78f), amber = new(1, 0.80f, 0.60f), cool = new(0.42f, 0.52f, 1);
            key = Lamp(LightType.Spot, new Vector3(-1.1f, 5.4f, -3.4f), new Vector3(0.05f, 1.2f, -0.2f), warm, 95, 12, 40, true);
            caseLight = Lamp(LightType.Spot, new Vector3(2.3f, 3.9f, -2.1f), Papyrus - transform.position, warm, 34, 6, 38, true);
            touch = Lamp(LightType.Point, new Vector3(0.05f, 1.72f, -0.45f), new Vector3(0.05f, 1.72f, -0.45f), new Color(1, 0.50f, 0.20f), 0, 4, 0, false);
            void Other(Vector3 place, Color color, float power, float range)
            {
                others.Add((Lamp(LightType.Point, place, place, color, power, range, 0, false), power));
            }
            Other(new Vector3(-1.4f, 4.4f, -7.0f), warm, 12, 9);
            Other(new Vector3(1.6f, 4.2f, -4.6f), amber, 7, 7);
            Other(new Vector3(-4.6f, 2.9f, -2.6f), amber, 6, 5);
            Other(new Vector3(4.6f, 2.9f, -2.6f), amber, 6, 5);
            Other(new Vector3(0, 4.2f, 1.2f), cool, 2, 7);
            // From the side of the stone, so that faces can be seen when they look at it.
            // The pillars beside them stay out of the light.
            foreach (int side in new[] { -1, 1 })
                others.Add((Lamp(LightType.Spot, new Vector3(1.7f * side, 2.7f, 0.55f), new Vector3(-0.1f * side, 1.2f, -2.0f), warm, 0, 7, 76, false), 13));
        }

        private void Cameras()
        {
            picture = new RenderTexture(Width, Height, 24) { name = "Museum", antiAliasing = 4 };
            made.Add(picture);
            Camera Eye(string name, RenderTexture target, float depth)
            {
                var eye = new GameObject(name).AddComponent<Camera>();
                eye.transform.SetParent(transform, false);
                (eye.targetTexture, eye.depth, eye.clearFlags, eye.backgroundColor) = (target, depth, CameraClearFlags.SolidColor, new Color(0.004f, 0.005f, 0.012f));
                (eye.nearClipPlane, eye.farClipPlane, eye.allowHDR, eye.enabled) = (0.05f, 45, true, false);
                eye.cullingMask = ~(1 << EffectsLayer);
                return eye;
            }
            below = Eye("Eye below the floor", mirror, -20);
            below.GetUniversalAdditionalCameraData().renderShadows = false;
            view = Eye("Eye", picture, -10);
            var extra = view.GetUniversalAdditionalCameraData();
            extra.renderPostProcessing = true;
            extra.volumeLayerMask = 1 << EffectsLayer;
            extra.dithering = true;

            lens = ScriptableObject.CreateInstance<VolumeProfile>();
            made.Add(lens);
            var bloom = lens.Add<Bloom>(true);
            (bloom.threshold.value, bloom.intensity.value, bloom.scatter.value) = (0.95f, 0.55f, 0.65f);
            var frame = lens.Add<Vignette>(true);
            (frame.intensity.value, frame.smoothness.value) = (0.30f, 0.5f);
            lens.Add<Tonemapping>(true).mode.value = TonemappingMode.Neutral;
            focus = lens.Add<DepthOfField>(true);
            (focus.mode.value, focus.aperture.value, focus.focalLength.value) = (DepthOfFieldMode.Bokeh, 5.6f, 62);
            var volume = new GameObject("Lens").AddComponent<Volume>();
            volume.gameObject.layer = EffectsLayer;
            volume.transform.SetParent(transform, false);
            volume.isGlobal = true;
            volume.priority = 100;
            volume.sharedProfile = lens;
        }
    }
}
