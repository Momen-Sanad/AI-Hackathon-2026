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
        private const int PixelsPerMetre = 5;
        /// <summary>Somebody can stand on a roof, too, but the map shows the streets.</summary>
        private const float Roof = 2.5f;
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
                float east = (float)map.West + (x + 0.5f) / PixelsPerMetre;
                float north = (float)map.South + (y + 0.5f) / PixelsPerMetre;
                bool river = east >= 97 && east <= 135 && !ground[i];
                bool crops = east >= 64 && east <= 96 && north >= -48 && north <= 29;
                var colour = river ? new Color(0.33f, 0.64f, 0.7f) : isEdge ? Line
                    : crops ? new Color(0.67f, 0.71f, 0.38f) : ground[i] ? Sand : House;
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
        private RectTransform sheet, player, target, people, lesson, friend;
        private readonly List<RectTransform> upright = new();
        private readonly List<(Agent agent, RectTransform box, Image rest, Image known, HieroglyphRenderer knows, HieroglyphRenderer strikes)> dots = new();

        internal static readonly IReadOnlyList<IReadOnlyList<Point>> CheckMark = new[] { new[] { new Point(14, 52), new Point(40, 22), new Point(88, 82) } };
        private static readonly IReadOnlyList<IReadOnlyList<Point>> Cross = new[] { new[] { new Point(18, 18), new Point(82, 82) }, new[] { new Point(18, 82), new Point(82, 18) } };
        private static readonly IReadOnlyList<IReadOnlyList<Point>> Arrow = new[] { new[] { new Point(16, 10), new Point(50, 92), new Point(84, 10), new Point(50, 34), new Point(16, 10) } };

        /// <summary>The sign in a dot, so that nobody has to see its colour: a check mark for a word they know, a cross for the strike.</summary>
        private static HieroglyphRenderer DotSign(RectTransform box, IReadOnlyList<IReadOnlyList<Point>> strokes, Color colour)
        {
            float size = box.sizeDelta.x;
            return StoryUI.Sign(box, size * 0.24f, size * 0.24f, size * 0.52f, colour, strokes, Mathf.Max(1.8f, size * 0.09f));
        }
        private float lookAt;
        private RectTransform sides;
        private float turned;
        private float zoom = 1;
        private bool compact;
        private readonly List<RectTransform> labels = new();
        private readonly List<(Transform body, RectTransform mark)> residents = new();

        internal void Zoom(float value)
        {
            zoom = value;
            sheet.localScale = Vector3.one * value;
            foreach (var item in residents)
                item.mark.localScale = Vector3.one / zoom;
            foreach (var label in labels)
                label.localScale = Vector3.one / value;
            foreach (var dot in dots)
                dot.box.localScale = Vector3.one / value;
            player.localScale = Vector3.one / value;
            if (friend)
                friend.localScale = Vector3.one / value;
            ShowSides();
        }
        private readonly Dictionary<string, SideSpot> sideSpots = new();

        private sealed class SideSpot
        {
            public RectTransform Box;
            public string State;
            public Vector2 Moved;
        }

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
            compact = !withArabic;
            Picture = UIKit.Stretch(UIKit.Rect("Village", sheet)).gameObject.AddComponent<RawImage>();
            Picture.raycastTarget = false;
            Picture.texture = MapPicture.Of(map, world.Player ? world.Player.position : Vector3.zero);
            foreach (var place in map.Landmarks)
            {
                var at = At(place.X, place.Z);
                var name = Upright("Place " + place.Id, sheet, at, new Vector2(nameSize * 8, nameSize * (withArabic ? 2.5f : 1.4f)));
                labels.Add(name);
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
            if (compact)
                target.sizeDelta = Vector2.one * 14;
            Spot(target, Outline, 0);
            Spot(target, new Color(1, 0.78f, 0.12f), 3);
            Spot(target, Outline, compact ? 5 : 7);
            sides = UIKit.Stretch(UIKit.Rect("Side quests", people));
            player = Mark("Player", people, compact ? 15 : 30);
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
            turned = degrees;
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
                var box = Mark(agent.Name, people, compact ? 14 : 20);
                box.localScale = Vector3.one / zoom;
                Spot(box, Outline, 0);
                var rest = Spot(box, NotYet, 3);
                var known = Spot(box, UIKit.Gold, 3);
                known.type = Image.Type.Filled;
                known.fillMethod = Image.FillMethod.Vertical;
                var (knows, strikes) = (DotSign(box, CheckMark, UIKit.Ink), DotSign(box, Cross, Color.white));
                knows.enabled = strikes.enabled = false;
                dots.Add((agent, box, rest, known, knows, strikes));
                if (!compact)
                {
                    var name = UIKit.Text(UIKit.Box("Name", box, -40, 19, 100, 20), 14, UIKit.Ink, TextAlignmentOptions.Center);
                    name.text = $"<b>{agent.Name}</b>";
                }
            }
            if (world.Residents && world.Residents.Life != null)
                foreach (var person in world.Residents.People)
                {
                    var mark = Mark(person.Id, people, compact ? 9 : 12);
                    Spot(mark, Outline, 0);
                    Spot(mark, UIKit.Teal, 2);
                    mark.localScale = Vector3.one / zoom;
                    residents.Add((world.Residents.BodyOf(person), mark));
                }
            player.SetAsLastSibling();
        }

        /// <summary>The second player, in the blue of their clothes.</summary>
        private void ShowFriend()
        {
            var body = Coop.IsOn ? Coop.Instance.Friend : null;
            if (!body)
            {
                if (friend)
                    friend.gameObject.SetActive(false);
                return;
            }
            if (!friend)
            {
                friend = Mark("Friend", people, compact ? 12 : 24);
                friend.localScale = Vector3.one / zoom;
                Spot(friend, Color.white, 0);
                Spot(friend, UIKit.TeachBlue, compact ? 2 : 4);
            }
            friend.gameObject.SetActive(true);
            friend.anchoredPosition = At(body.position);
        }

        private void LateUpdate()
        {
            if (world.Village.Society == null)
                return;
            if (dots.Count == 0)
                AddPeople();
            foreach (var dot in dots)
                dot.box.anchoredPosition = At(world.Village.BodyOf(dot.agent).position);
            foreach (var item in residents)
                item.mark.anchoredPosition = At(item.body.position);
            player.gameObject.SetActive(world.Player);
            if (world.Player)
            {
                player.anchoredPosition = At(world.Player.position);
                player.localRotation = Quaternion.Euler(0, 0, -world.Player.eulerAngles.y);
            }
            ShowFriend();
            var goal = world.Waypoint.Target;
            target.gameObject.SetActive(ShowsTarget && goal.HasValue);
            if (goal is { } place)
            {
                target.anchoredPosition = At(place);
                target.localScale = Vector3.one * ((1 + 0.15f * Mathf.Sin(4 * Time.unscaledTime)) / zoom);
            }
            ShowSides();
            ShowLesson();
            if (Time.unscaledTime < lookAt)
                return;
            lookAt = Time.unscaledTime + 0.4f;
            foreach (var dot in dots)
            {
                double belief = SharedLanguage.Belief(dot.agent.Mind, world.Story.Word);
                bool knows = belief >= world.Tuning.SharedLanguage.Belief;
                dot.known.fillAmount = dot.agent.OnStrike || knows ? 1 : belief >= Idea ? 0.5f : 0;
                dot.knows.enabled = !compact && knows && !dot.agent.OnStrike;
                dot.strikes.enabled = !compact && dot.agent.OnStrike;
                dot.known.color = dot.agent.OnStrike ? new Color(0.80f, 0.16f, 0.10f) : UIKit.Gold;
            }
        }

        // ---------------------------------------------------------------- Side quests

        /// <summary>The size of a mark. On the big map the player clicks it.</summary>
        private float SideSize => compact ? 21 : 34;

        /// <summary>
        /// The mark of a side quest: a square on its corner, while the main goal is round. A question mark says that the
        /// player has not been there, the symbol that they know it, a white edge that they follow it, and a check mark that
        /// it is finished. So nobody has to see its colour.
        /// </summary>
        internal static RectTransform SideMark(Transform parent, float x, float y, float size, SideQuestText quest, SideState state, bool showsSymbol = false)
        {
            var box = UIKit.Box("Side " + quest.Id, parent, x, y, size, size);
            RectTransform Corner(float inset, Color paint)
            {
                var square = UIKit.Box("Square", box, size / 2, size / 2, (size - 2 * inset) * 0.74f, (size - 2 * inset) * 0.74f);
                square.pivot = Vector2.one / 2;
                square.localRotation = Quaternion.Euler(0, 0, 45);
                UIKit.Fill(square, paint);
                return square;
            }
            bool isUnknown = state == SideState.NotFound && !showsSymbol;
            Corner(0, state == SideState.Active ? Color.white : Outline);
            if (state == SideState.Active)
                Corner(size * 0.07f, Outline);
            Corner(size * (state == SideState.Active ? 0.11f : 0.07f), isUnknown ? new Color(0.62f, 0.58f, 0.52f)
                : state == SideState.Finished ? Color.Lerp(SideQuests.ColourOf(quest), new Color(0.75f, 0.7f, 0.62f), 0.45f) : SideQuests.ColourOf(quest));
            if (isUnknown)
            {
                var ask = UIKit.Text(UIKit.Stretch(UIKit.Rect("Unknown", box)), size * 0.6f, Outline, TextAlignmentOptions.Center);
                ask.text = "<b>?</b>";
            }
            else
                StoryUI.Sign(box, size * 0.23f, size * 0.23f, size * 0.54f, Outline, quest.Sign, Mathf.Max(1.6f, size * 0.06f));
            if (state == SideState.Finished)
            {
                var badge = UIKit.Box("Finished", box, size * 0.56f, -size * 0.06f, size * 0.5f, size * 0.5f);
                Spot(badge, Outline, 0);
                Spot(badge, UIKit.Teal, size * 0.04f);
                StoryUI.Sign(badge, size * 0.1f, size * 0.1f, size * 0.3f, Color.white, CheckMark, Mathf.Max(1.6f, size * 0.06f));
            }
            return box;
        }

        private Vector2 OnScreen(Vector2 onSheet) => Quaternion.Euler(0, 0, turned) * onSheet;

        /// <summary>What a mark must not cover: the names of the places, the main goal and the five of the story.</summary>
        private List<Rect> Taken()
        {
            var taken = new List<Rect>();
            foreach (var box in upright.Where(item => item.name.StartsWith("Place ")))
                taken.Add(Around(OnScreen(box.anchoredPosition), box.sizeDelta / zoom));
            if (world.Waypoint.Target is { } goal)
                taken.Add(Around(OnScreen(At(goal)), Vector2.one * (25 / zoom)));
            foreach (var dot in dots)
            {
                var at = OnScreen(dot.box.anchoredPosition);
                taken.Add(Around(at, Vector2.one * (20 / zoom)));
                if (!compact)
                    taken.Add(Around(at + Vector2.up * (19 / zoom), new Vector2(70, 18) / zoom));
            }
            return taken;
        }

        private static Rect Around(Vector2 middle, Vector2 size) => new(middle - size / 2, size);

        private void ShowSides()
        {
            var quests = world.Sides ? world.Sides.OnMap.ToList() : new List<SideQuestText>();
            foreach (var pair in sideSpots.Where(pair => pair.Value.Box && quests.All(quest => quest.Id != pair.Key)))
                pair.Value.Box.gameObject.SetActive(false);
            if (quests.Count == 0)
                return;
            var taken = Taken();
            var book = world.Sides.Book;
            foreach (var quest in quests.OrderBy(quest => quest == world.Sides.Leading ? 0 : 1))
            {
                if (!sideSpots.TryGetValue(quest.Id, out var spot))
                    sideSpots[quest.Id] = spot = new SideSpot();
                var state = book.StateOf(quest.Id);
                if (spot.State != state.ToString() || !spot.Box)
                {
                    if (spot.Box)
                    {
                        upright.Remove(spot.Box);
                        Destroy(spot.Box.gameObject);
                    }
                    spot.State = state.ToString();
                    spot.Box = SideMark(sides, 0, 0, SideSize, quest, state);
                    spot.Box.pivot = Vector2.one / 2;
                    spot.Box.localRotation = Quaternion.Euler(0, 0, -turned);
                    upright.Add(spot.Box);
                }
                spot.Box.gameObject.SetActive(true);
                var wanted = OnScreen(At(world.Sides.PlaceOf(quest.Id)));
                var size = Vector2.one * (SideSize / zoom);
                bool IsFree(Vector2 moved) => !taken.Any(other => other.Overlaps(Around(wanted + moved, size)));
                // It stays where it is as long as it can, so that it does not jump about.
                if (!IsFree(spot.Moved) || spot.Moved != Vector2.zero && IsFree(Vector2.zero))
                    spot.Moved = Steps(SideSize / zoom).FirstOrDefault(IsFree);
                spot.Box.anchoredPosition = Quaternion.Euler(0, 0, -turned) * (wanted + spot.Moved);
                taken.Add(Around(wanted + spot.Moved, size));
                spot.Box.localScale = Vector3.one * ((quest == world.Sides.Leading ? 1 + 0.06f * Mathf.Sin(4 * Time.unscaledTime) : 1) / zoom);
            }
        }

        private static IEnumerable<Vector2> Steps(float size)
        {
            yield return Vector2.zero;
            for (int ring = 1; ring <= 8; ring++)
                for (int i = 0; i < 12; i++)
                    yield return Quaternion.Euler(0, 0, 30 * i) * Vector2.right * (ring * size * 0.4f);
        }

        /// <summary>For the check: every mark that covers another one, a name or a villager of the story.</summary>
        internal string CoveredMarks()
        {
            var taken = Taken();
            var found = new List<string>();
            foreach (var pair in sideSpots.Where(pair => pair.Value.Box && pair.Value.Box.gameObject.activeSelf))
            {
                // A little less, because a mark breathes.
                var mine = Around(OnScreen(pair.Value.Box.anchoredPosition), Vector2.one * ((SideSize - 1) / zoom));
                if (taken.Any(other => other.Overlaps(mine)))
                    found.Add(pair.Key);
                taken.Add(mine);
            }
            return string.Join(", ", found);
        }

        internal int SideMarkCount => sideSpots.Count(pair => pair.Value.Box && pair.Value.Box.gameObject.activeSelf);

        /// <summary>The side quest under a point of the sheet, or null.</summary>
        internal string SideAt(Vector2 point) => sideSpots.Where(pair => pair.Value.Box && pair.Value.Box.gameObject.activeInHierarchy && (pair.Value.Box.anchoredPosition - point).magnitude < SideSize * 0.62f / zoom)
            .OrderBy(pair => (pair.Value.Box.anchoredPosition - point).magnitude).Select(pair => pair.Key).FirstOrDefault();

        internal RectTransform SideBox(string id) => sideSpots.TryGetValue(id, out var spot) ? spot.Box : null;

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
            if (fill >= 1)
                DotSign(box, colour == UIKit.Gold ? CheckMark : colour == UIKit.TeachBlue ? Arrow : Cross, colour == UIKit.Gold ? UIKit.Ink : Color.white);
            TwoLanguages.Create(UIKit.Box("Text", parent, x + 40, y, width - 40, 46), 19, UIKit.Paper, TextAlignmentOptions.MidlineLeft).Show(text);
        }
    }

    /// <summary>The small map at the right of the screen. A click opens the big one.</summary>
    internal sealed class MiniMap : MonoBehaviour
    {
        private const float Diameter = 188, PixelsPerMetre = 7.5f;
        private RectTransform mainPointer, sidePointer;
        private SideQuestText pointedAt;

        private AIWorld world;
        private Canvas canvas;
        private MapSheet sheet;
        internal MapSheet Sheet => sheet;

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
            var frame = UIKit.Box("Frame", canvas.transform, -14, -178, Diameter, Diameter);
            frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.one;
            Button = UIKit.Button(frame, "", UIKit.Ink);
            var rim = (Image)Button.targetGraphic;
            rim.sprite = MapPicture.Disc;
            rim.alphaHitTestMinimumThreshold = 0.5f;
            Button.onClick.AddListener(() => { world.PlayClick(); world.Maps.Toggle(); });
            var window = UIKit.Stretch(UIKit.Rect("Window", frame), 4);
            UIKit.Fill(window, new Color(0.93f, 0.83f, 0.61f)).sprite = MapPicture.Disc;
            window.gameObject.AddComponent<Mask>();
            sheet = MapSheet.Create(world, window, PixelsPerMetre, 12, false);
            var box = sheet.Sheet;
            box.anchorMin = box.anchorMax = Vector2.one / 2;
            box.anchoredPosition = Vector2.zero;
            mainPointer = UIKit.Box("Waypoint at edge", window, 0, 0, 18, 18);
            mainPointer.anchorMin = mainPointer.anchorMax = mainPointer.pivot = Vector2.one / 2;
            UIKit.Fill(mainPointer, UIKit.Ink).sprite = MapPicture.Disc;
            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Centre", mainPointer), 3), UIKit.Gold).sprite = MapPicture.Disc;
            LateUpdate();
        }

        private void LateUpdate()
        {
            // Upright there is no room for it, and the bar has the map.
            bool on = world.Player && world.Bar.Now is BottomBar.Mode.Story or BottomBar.Mode.Free or BottomBar.Mode.Stay && !world.Maps.IsOpen
                && !Portrait.IsOn;
            if (canvas.gameObject.activeSelf != on)
                canvas.gameObject.SetActive(on);
            if (!on)
                return;
            var middle = sheet.At(world.Player.position);
            sheet.Sheet.pivot = middle / sheet.Sheet.sizeDelta;
            float turn = world.View.transform.eulerAngles.y;
            sheet.Turn(turn);
            var rotation = Quaternion.Euler(0, 0, turn);
            Vector2 Offset(Vector3 target) => rotation * (sheet.At(target) - middle);

            const float radius = Diameter / 2 - 16;
            var main = world.Waypoint.Target;
            Vector2 way = main.HasValue ? Offset(main.Value) : Vector2.zero;
            mainPointer.gameObject.SetActive(way.magnitude > radius);
            mainPointer.anchoredPosition = way.normalized * radius;
            sheet.ShowsTarget = !mainPointer.gameObject.activeSelf;

            var side = world.Sides && world.Sides.Target.HasValue ? world.Sides.Leading : null;
            if (side != pointedAt)
            {
                if (sidePointer)
                    Destroy(sidePointer.gameObject);
                pointedAt = side;
                sidePointer = null;
                if (side != null)
                {
                    sidePointer = MapSheet.SideMark(mainPointer.parent, 0, 0, 21, side, world.Sides.Book.StateOf(side.Id));
                    sidePointer.anchorMin = sidePointer.anchorMax = sidePointer.pivot = Vector2.one / 2;
                }
            }
            if (!sidePointer)
                return;
            var offset = Offset(world.Sides.Target.Value);
            sidePointer.gameObject.SetActive(offset.magnitude > radius);
            var edge = offset.normalized * radius;
            if (mainPointer.gameObject.activeSelf && Vector2.Distance(edge, mainPointer.anchoredPosition) < 23)
                edge = Quaternion.Euler(0, 0, 24) * mainPointer.anchoredPosition;
            sidePointer.anchoredPosition = edge;
        }
    }
}
