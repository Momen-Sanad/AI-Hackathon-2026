using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// A drawn map of the real village. Its ground is the place where people can walk, so houses, walls and the temple
    /// stand out by themselves, and the map is right again whenever somebody moves a house.
    /// </summary>
    internal static class MapPicture
    {
        private const int PixelsPerMetre = 16;
        /// <summary>Somebody can stand on a roof, too, but the map shows the streets.</summary>
        private const float Roof = 1.5f;
        private static readonly Color Sand = new(0.93f, 0.83f, 0.61f), House = new(0.70f, 0.53f, 0.33f), Line = new(0.32f, 0.19f, 0.10f);

        private static Texture2D picture;
        private static Sprite disc;

        /// <summary>A round white spot.</summary>
        public static Sprite Disc
        {
            get
            {
                if (disc)
                    return disc;
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (int i = 0; i < pixels.Length; i++)
                {
                    float away = new Vector2(i % size - 31.5f, i / size - 31.5f).magnitude;
                    pixels[i] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(31 - away)));
                }
                texture.SetPixels32(pixels);
                texture.Apply(false);
                return disc = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one / 2);
            }
        }

        public static Texture2D Of(VillageMap map, Vector3 player)
        {
            if (picture)
                return picture;
            int width = Mathf.RoundToInt((float)map.Width * PixelsPerMetre), height = Mathf.RoundToInt((float)map.Height * PixelsPerMetre);
            var ground = Reached(Ground(map, player.y, width, height), width, height,
                Mathf.FloorToInt((player.x - (float)map.West) * PixelsPerMetre), Mathf.FloorToInt((player.z - (float)map.South) * PixelsPerMetre));
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int i = y * width + x;
                bool isEdge = false;
                for (int side = 0; side < 4 && !isEdge; side++)
                {
                    int nx = x + (side == 0 ? 2 : side == 1 ? -2 : 0), ny = y + (side == 2 ? 2 : side == 3 ? -2 : 0);
                    isEdge = nx >= 0 && ny >= 0 && nx < width && ny < height && ground[ny * width + nx] != ground[i];
                }
                // Fibres that cross each other, as in papyrus.
                float fibre = 0.05f * (Mathf.PerlinNoise(x * 0.015f, y * 0.4f) + Mathf.PerlinNoise(x * 0.4f, y * 0.015f) - 1);
                var colour = isEdge ? Line : ground[i] ? Sand : House;
                pixels[i] = new Color(colour.r + fibre, colour.g + fibre, colour.b + fibre);
            }
            picture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Village map" };
            picture.SetPixels32(pixels);
            picture.Apply(false);
            return picture;
        }

        private static bool[] Ground(VillageMap map, float floor, int width, int height)
        {
            var mesh = NavMesh.CalculateTriangulation();
            var ground = new bool[width * height];
            Vector2 At(Vector3 place) => new((place.x - (float)map.West) * PixelsPerMetre, (place.z - (float)map.South) * PixelsPerMetre);
            for (int i = 0; i + 2 < mesh.indices.Length; i += 3)
            {
                Vector3 p = mesh.vertices[mesh.indices[i]], q = mesh.vertices[mesh.indices[i + 1]], r = mesh.vertices[mesh.indices[i + 2]];
                if ((p.y + q.y + r.y) / 3 > floor + Roof)
                    continue;
                Vector2 a = At(p), b = At(q), c = At(r);
                float area = Cross(a, b, c);
                if (Mathf.Abs(area) < 0.01f)
                    continue;
                int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x))), right = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x, c.x)));
                int low = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y, c.y))), high = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y, c.y)));
                for (int y = low; y <= high; y++)
                for (int x = left; x <= right; x++)
                {
                    var point = new Vector2(x + 0.5f, y + 0.5f);
                    // A little more than the triangle, so that no line stays open between two of them.
                    const float least = -0.02f;
                    if (Cross(b, c, point) / area >= least && Cross(c, a, point) / area >= least && Cross(a, b, point) / area >= least)
                        ground[y * width + x] = true;
                }
            }
            return ground;
        }

        private static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

        /// <summary>Only what the player can walk to. The floors inside closed houses are houses.</summary>
        private static bool[] Reached(bool[] ground, int width, int height, int x, int y)
        {
            if (x < 0 || y < 0 || x >= width || y >= height || !ground[y * width + x])
                return ground;
            var reached = new bool[ground.Length];
            var next = new Queue<int>();
            next.Enqueue(y * width + x);
            reached[y * width + x] = true;
            void Try(int i)
            {
                if (!ground[i] || reached[i])
                    return;
                reached[i] = true;
                next.Enqueue(i);
            }
            while (next.Count > 0)
            {
                int i = next.Dequeue();
                if (i % width > 0)
                    Try(i - 1);
                if (i % width < width - 1)
                    Try(i + 1);
                if (i >= width)
                    Try(i - width);
                if (i < ground.Length - width)
                    Try(i + width);
            }
            return reached;
        }
    }

    /// <summary>
    /// The whole village on one sheet, with everybody on it. The colour of a villager is what the AI says that they know
    /// about the word of this chapter. The small map and the big one both use it.
    /// </summary>
    internal sealed class MapSheet : MonoBehaviour
    {
        private static readonly Color NotYet = new(0.45f, 0.42f, 0.38f), Outline = new(0.16f, 0.09f, 0.05f);
        /// <summary>From here on somebody has an idea what the word means. Without any, all 13 words are equally likely.</summary>
        private const double Idea = 0.25;

        private AIWorld world;
        private VillageMap map;
        private float scale;
        private RectTransform sheet, player, target, people, lesson;
        private readonly List<RectTransform> upright = new();
        private readonly List<(Agent agent, RectTransform box, Image rest, Image known)> dots = new();
        private float lookAt;

        public RectTransform Sheet => sheet;
        /// <summary>The marks of people and places. The page of the chapters hides them.</summary>
        public RectTransform People => people;
        public RawImage Picture { get; private set; }

        /// <param name="pixelsPerMetre">In the units of the canvas.</param>
        public static MapSheet Create(AIWorld world, RectTransform parent, float pixelsPerMetre, float nameSize, bool withArabic)
        {
            var map = world.StoryTexts.Map;
            var box = UIKit.Box("Sheet", parent, 0, 0, (float)map.Width * pixelsPerMetre, (float)map.Height * pixelsPerMetre);
            var sheet = box.gameObject.AddComponent<MapSheet>();
            sheet.world = world;
            sheet.map = map;
            sheet.scale = pixelsPerMetre;
            sheet.sheet = box;
            sheet.Build(nameSize, withArabic);
            return sheet;
        }

        public Vector2 At(double x, double z) => new((float)(x - map.West) * scale, (float)(z - map.South) * scale);
        public Vector2 At(Vector3 place) => At(place.x, place.z);
        /// <summary>The place in the village under a point of the sheet, measured from its lower left corner.</summary>
        public Vector3 PlaceAt(Vector2 point) => new(point.x / scale + (float)map.West, 0, point.y / scale + (float)map.South);

        private void Build(float nameSize, bool withArabic)
        {
            Picture = UIKit.Stretch(UIKit.Rect("Village", sheet)).gameObject.AddComponent<RawImage>();
            Picture.raycastTarget = false;
            Picture.texture = MapPicture.Of(map, world.Player ? world.Player.position : Vector3.zero);
            foreach (var place in map.Landmarks)
            {
                var at = At(place.X, place.Z);
                var name = Upright("Place " + place.Id, sheet, at, new Vector2(nameSize * 8, nameSize * (withArabic ? 2.5f : 1.4f)));
                UIKit.Fill(name, new Color(0.95f, 0.87f, 0.68f, 0.72f));
                if (withArabic)
                    TwoLanguages.Create(UIKit.Box("Name", name, 0, 0, name.sizeDelta.x, name.sizeDelta.y), nameSize, UIKit.Ink).Show(place.Name);
                else
                {
                    var text = UIKit.Text(UIKit.Stretch(UIKit.Rect("Name", name)), nameSize, UIKit.Ink, TextAlignmentOptions.Center);
                    text.text = place.Name.English;
                    text.fontStyle = FontStyles.Bold;
                    name.sizeDelta = new Vector2(text.GetPreferredValues().x + 6, name.sizeDelta.y);
                }
            }
            people = UIKit.Stretch(UIKit.Rect("People", sheet));
            lesson = Mark("Lesson", people, 4);
            UIKit.Fill(lesson, UIKit.Teal);
            target = Mark("Waypoint", people, 22);
            Spot(target, Outline, 0);
            Spot(target, new Color(1, 0.78f, 0.12f), 3);
            Spot(target, Outline, 7);
            player = Mark("Player", people, 30);
            Spot(player, new Color(1, 1, 1, 0.9f), 2);
            var arrow = UIKit.Stretch(UIKit.Rect("Arrow", player), 5).gameObject.AddComponent<HieroglyphRenderer>();
            arrow.color = UIKit.TeachBlue;
            arrow.raycastTarget = false;
            arrow.Show(new[] { new[] { new Point(50, 96), new Point(84, 14), new Point(50, 34), new Point(16, 14), new Point(50, 96) } }, 4);
        }

        private static RectTransform Mark(string name, Transform parent, float size)
        {
            var box = UIKit.Box(name, parent, 0, 0, size, size);
            box.pivot = Vector2.one / 2;
            return box;
        }

        private RectTransform Upright(string name, Transform parent, Vector2 at, Vector2 size)
        {
            var box = Mark(name, parent, 1);
            box.anchoredPosition = at;
            box.sizeDelta = size;
            upright.Add(box);
            return box;
        }

        private static Image Spot(Transform parent, Color colour, float inset)
        {
            var image = UIKit.Fill(UIKit.Stretch(UIKit.Rect("Spot", parent), inset), colour);
            image.sprite = MapPicture.Disc;
            return image;
        }

        /// <summary>Turns the sheet, so that up on the map is up on the screen. The names stay level.</summary>
        public void Turn(float degrees)
        {
            sheet.localRotation = Quaternion.Euler(0, 0, degrees);
            foreach (var box in upright)
                box.localRotation = Quaternion.Euler(0, 0, -degrees);
        }

        /// <summary>False when there is nothing to mark here, for a map that marks it in another way.</summary>
        public bool ShowsTarget { get; set; } = true;

        private void AddPeople()
        {
            foreach (var agent in world.Village.Society.Agents.Where(agent => world.Village.BodyOf(agent)))
            {
                var box = Mark(agent.Name, people, 20);
                Spot(box, Outline, 0);
                var rest = Spot(box, NotYet, 3);
                var known = Spot(box, UIKit.Gold, 3);
                known.type = Image.Type.Filled;
                known.fillMethod = Image.FillMethod.Vertical;
                dots.Add((agent, box, rest, known));
                if (scale > 12)
                {
                    var name = UIKit.Text(UIKit.Box("Name", box, -40, 19, 100, 20), 14, UIKit.Ink, TextAlignmentOptions.Center);
                    name.text = $"<b>{agent.Name}</b>";
                }
            }
            player.SetAsLastSibling();
        }

        private void LateUpdate()
        {
            if (world.Village.Society == null)
                return;
            if (dots.Count == 0)
                AddPeople();
            foreach (var dot in dots)
                dot.box.anchoredPosition = At(world.Village.BodyOf(dot.agent).position);
            player.gameObject.SetActive(world.Player);
            if (world.Player)
            {
                player.anchoredPosition = At(world.Player.position);
                player.localRotation = Quaternion.Euler(0, 0, -world.Player.eulerAngles.y);
            }
            var goal = world.Waypoint.Target;
            target.gameObject.SetActive(ShowsTarget && goal.HasValue);
            if (goal is { } place)
            {
                target.anchoredPosition = At(place);
                target.localScale = Vector3.one * (1 + 0.15f * Mathf.Sin(4 * Time.unscaledTime));
            }
            ShowLesson();
            if (Time.unscaledTime < lookAt)
                return;
            lookAt = Time.unscaledTime + 0.4f;
            foreach (var dot in dots)
            {
                double belief = SharedLanguage.Belief(dot.agent.Mind, world.Story.Word);
                dot.known.fillAmount = dot.agent.OnStrike || belief >= world.Tuning.SharedLanguage.Belief ? 1 : belief >= Idea ? 0.5f : 0;
                dot.known.color = dot.agent.OnStrike ? new Color(0.80f, 0.16f, 0.10f) : UIKit.Gold;
            }
        }

        /// <summary>A line from the villager who teaches a word to the one who learns it.</summary>
        private void ShowLesson()
        {
            lesson.gameObject.SetActive(world.Spreading.IsRunning);
            if (!world.Spreading.IsRunning)
                return;
            Vector2 from = At(world.Spreading.Teacher.transform.position), to = At(world.Spreading.Learner.transform.position);
            lesson.anchoredPosition = (from + to) / 2;
            lesson.sizeDelta = new Vector2((to - from).magnitude, 4);
            lesson.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
        }

        /// <summary>One line of the legend.</summary>
        public static void Legend(RectTransform parent, float x, float y, float width, float fill, Color colour, StoryText text)
        {
            var box = UIKit.Box("Dot", parent, x, y + 10, 26, 26);
            Spot(box, Outline, 0);
            Spot(box, NotYet, 3);
            var known = Spot(box, colour, 3);
            known.type = Image.Type.Filled;
            known.fillMethod = Image.FillMethod.Vertical;
            known.fillAmount = fill;
            TwoLanguages.Create(UIKit.Box("Text", parent, x + 40, y, width - 40, 46), 19, UIKit.Paper, TextAlignmentOptions.MidlineLeft).Show(text);
        }
    }

    /// <summary>The small map at the right of the screen. A click opens the big one.</summary>
    internal sealed class MiniMap : MonoBehaviour
    {
        private const float Width = 236, Height = 188, PixelsPerMetre = 7.5f;

        private AIWorld world;
        private Canvas canvas;
        private RectTransform pointer;
        private MapSheet sheet;

        internal bool IsVisible => canvas.gameObject.activeSelf;
        internal Button Button { get; private set; }

        public static MiniMap Create(AIWorld world)
        {
            var map = new GameObject("Small map").AddComponent<MiniMap>();
            map.transform.SetParent(world.transform, false);
            map.world = world;
            return map;
        }

        private void Start()
        {
            canvas = UIKit.Canvas("Small map", transform, 31, true);
            // Under the picture that opens the dictionary, and above the two meters.
            var frame = UIKit.Box("Frame", canvas.transform, -14, -178, Width, Height);
            frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.one;
            Button = UIKit.Button(frame, "", UIKit.Ink);
            Button.onClick.AddListener(() => { world.PlayClick(); world.Maps.Toggle(); });
            var window = UIKit.Stretch(UIKit.Rect("Window", frame), 4);
            window.gameObject.AddComponent<RectMask2D>();
            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Outside", window)), new Color(0.70f, 0.53f, 0.33f));
            sheet = MapSheet.Create(world, window, PixelsPerMetre, 13, false);
            sheet.ShowsTarget = false;
            var box = (RectTransform)sheet.transform;
            box.anchorMin = box.anchorMax = Vector2.one / 2;
            pointer = UIKit.Box("Waypoint", window, 0, 0, 22, 22);
            pointer.anchorMin = pointer.anchorMax = pointer.pivot = Vector2.one / 2;
            foreach (var (colour, inset) in new[] { (UIKit.Ink, 0), (new Color(1, 0.78f, 0.12f), 3), (UIKit.Ink, 7) })
                UIKit.Fill(UIKit.Stretch(UIKit.Rect("Spot", pointer), inset), colour).sprite = MapPicture.Disc;
            LateUpdate();
        }

        private void LateUpdate()
        {
            bool on = world.Player && world.Bar.Now is BottomBar.Mode.Story or BottomBar.Mode.Free && !world.Maps.IsOpen;
            if (canvas.gameObject.activeSelf != on)
                canvas.gameObject.SetActive(on);
            if (!on)
                return;
            float turn = world.View.transform.eulerAngles.y;
            var box = (RectTransform)sheet.transform;
            var middle = sheet.At(world.Player.position);
            box.pivot = middle / box.sizeDelta;
            box.anchoredPosition = Vector2.zero;
            sheet.Turn(turn);
            pointer.gameObject.SetActive(world.Waypoint.Target.HasValue);
            if (world.Waypoint.Target is not { } target)
                return;
            // What is too far away for this map waits at its edge.
            Vector2 way = Quaternion.Euler(0, 0, turn) * (sheet.At(target) - middle);
            float shrink = Mathf.Min(1, (Width / 2 - 18) / Mathf.Max(1, Mathf.Abs(way.x)), (Height / 2 - 18) / Mathf.Max(1, Mathf.Abs(way.y)));
            pointer.anchoredPosition = way * shrink;
        }
    }
}
