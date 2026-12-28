using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Shows the way to the golden light: a marker with the metres, an arrow at the edge when the target is outside of the
    /// picture, and footprints along the streets. How much of it there is follows <see cref="PlayerHelp"/>. In free play
    /// the player sets the target on the map. Nothing here catches a click.
    /// </summary>
    internal sealed class Waypoint : MonoBehaviour
    {
        private const float AboveTarget = 3.7f, Near = 5, AboveGround = 0.10f;
        private const float StepLength = 0.85f, StepWidth = 0.17f, PathSeconds = 0.35f;
        private const int Steps = 18;
        private static readonly Color Bright = new(1, 0.78f, 0.12f);

        private AIWorld world;
        private bool isSide;
        private SideQuestText shownQuest;
        private RectTransform badge;
        private Canvas canvas, ground;
        private RectTransform mark, turned;
        private TwoLanguages metres;
        private HieroglyphRenderer arrow;
        private readonly List<Image> prints = new();
        private Sprite foot;
        private NavMeshPath path;
        private float pathAt;
        private int shownMetres = -1;

        /// <summary>What the player chose on the map in free play.</summary>
        internal Vector3? Chosen { get; set; }
        /// <summary>Where the way leads. The map shows it, too, on every difficulty.</summary>
        internal Vector3? Target => isSide ? world.Sides.Target : world.Story.IsRunning || world.Story.CoversGame || !Chosen.HasValue
            ? world.Guide.Target ? world.Guide.Target.position : (Vector3?)null : Chosen;
        internal bool IsMarkVisible => canvas.gameObject.activeSelf;
        internal bool IsAtEdge { get; private set; }
        internal bool ShowsPrints => ground.gameObject.activeSelf;

        /// <param name="side">A second one for the side quest, in its colour and with its symbol, and without footprints.</param>
        public static Waypoint Create(AIWorld world, bool side = false)
        {
            var waypoint = new GameObject(side ? "Side waypoint" : "Waypoint").AddComponent<Waypoint>();
            waypoint.transform.SetParent(world.transform, false);
            waypoint.world = world;
            waypoint.isSide = side;
            waypoint.Build();
            return waypoint;
        }

        private void Build()
        {
            path = new NavMeshPath();
            canvas = UIKit.Canvas(isSide ? "Side waypoint" : "Waypoint", transform, isSide ? 27 : 26, false);
            mark = UIKit.Box("Mark", canvas.transform, 0, 0, 84, 84);
            mark.pivot = Vector2.one / 2;
            var plate = UIKit.Box("Plate", mark, 6, 0, 72, 42);
            UIKit.Fill(plate, UIKit.Night);
            metres = TwoLanguages.Create(UIKit.Box("Metres", plate, 2, 1, 68, 40), 17, Bright);
            turned = UIKit.Box("Arrow", mark, 42, 62, 34, 34);
            turned.pivot = Vector2.one / 2;
            arrow = turned.gameObject.AddComponent<HieroglyphRenderer>();
            arrow.color = Bright;
            arrow.raycastTarget = false;
            // It points down by itself, on what stands below it.
            arrow.Show(new[] { new[] { new Point(14, 78), new Point(50, 14), new Point(86, 78), new Point(50, 58), new Point(14, 78) } }, 7);
            canvas.gameObject.SetActive(false);

            foot = Foot();
            ground = UIKit.WorldCanvas("Footprints", transform, Vector2.one, 0.01f);
            ground.transform.rotation = Quaternion.Euler(90, 0, 0);
            for (int i = 0; i < Steps; i++)
            {
                var box = UIKit.Box("Footprint", ground.transform, 0, 0, 20, 40);
                box.pivot = Vector2.one / 2;
                var print = UIKit.Fill(box, Bright);
                print.sprite = foot;
                prints.Add(print);
            }
            ground.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            bool rests = !world.Player || world.Village.Society == null || world.Bar.Now is not (BottomBar.Mode.Story or BottomBar.Mode.Free or BottomBar.Mode.Stay)
                || world.Spreading.IsRunning || world.Village.IsFraming || world.Maps.IsOpen || world.Dashboard.IsOpen;
            var target = rests || !world.Tuning.Features.Waypoint ? null : Target;
            float away = target is { } place ? Vector3.ProjectOnPlane(place - world.Player.position, Vector3.up).magnitude : 0;
            if (target.HasValue && Chosen == target && away < 1)
                Chosen = target = null;
            bool shows = target.HasValue && away > Near && !(isSide && !world.Sides.IsPlayed);
            Switch(canvas, shows && (isSide || world.Help.ShowsWaypoint));
            Switch(ground, shows && !isSide && world.Help.ShowsFootprints);
            if (isSide && shows)
                Paint(world.Sides.Leading);
            if (canvas.gameObject.activeSelf)
                Point(target.Value, Mathf.RoundToInt(away));
            if (ground.gameObject.activeSelf)
                Walk(target.Value);
        }

        /// <summary>The colour and the symbol of the quest, so that nobody takes it for the main goal.</summary>
        private void Paint(SideQuestText quest)
        {
            if (quest == shownQuest || quest == null)
                return;
            shownQuest = quest;
            var colour = SideQuests.ColourOf(quest);
            metres.Tint(colour);
            arrow.color = colour;
            if (badge)
                Destroy(badge.gameObject);
            badge = UIKit.Box("Badge", mark, -32, 2, 36, 36);
            MapSheet.SideMark(badge, 0, 0, 36, quest, world.Sides.Book.StateOf(quest.Id), true);
        }

        private static void Switch(Canvas canvas, bool on)
        {
            if (canvas.gameObject.activeSelf != on)
                canvas.gameObject.SetActive(on);
        }

        private void Point(Vector3 target, int away)
        {
            if (away != shownMetres)
            {
                shownMetres = away;
                var text = world.StoryTexts.Text("metres");
                metres.Show(new StoryText(text.English.Replace("{n}", away.ToString()), text.Arabic.Replace("{n}", away.ToString())));
            }
            var screen = ((RectTransform)canvas.transform).rect.size;
            Vector2 seen = world.View.WorldToViewportPoint(target + Vector3.up * AboveTarget);
            Vector2 foot = world.View.WorldToViewportPoint(target);
            Vector2 at = Vector2.Scale(seen, screen), feet = Vector2.Scale(foot, screen);
            // Inside of these the goal, the journal, the small map and the bar don't cover it.
            // Upright there is no small map. The goal, the hint and the lists are all above, and the dock is below.
            bool up = Portrait.IsOn;
            Vector2 low = new(70, (up ? world.Bar.DockEnd : world.Bar.Top) + 60), high = up
                // Open lists may leave no room at all. Then the mark stands over them.
                ? new Vector2(screen.x - 70, Mathf.Max(screen.y - world.Bar.ListsEnd - 50, low.y + 60))
                : new Vector2(screen.x - (world.Tuning.Features.Minimap ? 310 : 70), screen.y - 215);
            if (!up && world.Sides && world.Sides.RoomAtRight > 0)
                high.x = Mathf.Min(high.x, screen.x - world.Sides.RoomAtRight - 60);
            // The list of the quests stands on the left. What is behind it gets its arrow beside it.
            float list = !up && world.Story.Quests ? world.Story.Quests.Height : 0, beside = StoryQuests.Left + StoryQuests.Width + 50;
            bool IsBehindList(Vector2 place) => list > 0 && place.x < beside && place.y > screen.y - 116 - list - 60;
            IsAtEdge = IsBehindList(at) || feet.x < low.x || feet.x > high.x || feet.y < low.y || feet.y > high.y;
            if (IsAtEdge)
            {
                var middle = (low + high) / 2;
                var way = feet - middle;
                float shrink = Mathf.Min((high.x - middle.x) / Mathf.Max(1, Mathf.Abs(way.x)), (high.y - middle.y) / Mathf.Max(1, Mathf.Abs(way.y)));
                at = middle + way * Mathf.Min(1, shrink);
                turned.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg + 90);
                if (IsBehindList(at))
                {
                    at.x = beside;
                    way = feet - at;
                    turned.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg + 90);
                }
            }
            else
            {
                at.y = Mathf.Min(at.y, high.y) + 5 * Mathf.Sin(3 * Time.time);
                turned.localRotation = Quaternion.identity;
            }
            // The one of the main goal keeps its place, and the other one makes room.
            if (isSide && world.Waypoint.IsMarkVisible && world.Waypoint.mark.anchoredPosition is var main && Mathf.Abs(at.x - main.x) < 130 && Mathf.Abs(at.y - main.y) < 112)
                at.y = main.y - 112 > low.y ? main.y - 112 : main.y + 112;
            // The arrow stands under the metres when it points down, and above them at the edge.
            turned.anchoredPosition = new Vector2(42, IsAtEdge ? 64 : -18);
            mark.anchoredPosition = at;
        }

        /// <summary>Steps on the way that the player would really walk.</summary>
        private void Walk(Vector3 target)
        {
            if (Time.time >= pathAt)
            {
                pathAt = Time.time + PathSeconds;
                if (!NavMesh.SamplePosition(target, out var end, 3, NavMesh.AllAreas) || !NavMesh.SamplePosition(world.Player.position, out var start, 1, NavMesh.AllAreas)
                    || !NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path))
                    path.ClearCorners();
            }
            var from = world.Player.position;
            ground.transform.position = from + Vector3.up * AboveGround;
            var corners = path.corners;
            int next = 0;
            // The steps start in front of the player.
            float left = StepLength * 1.4f;
            for (int i = 0; i + 1 < corners.Length && next < Steps; i++)
            {
                var way = corners[i + 1] - corners[i];
                float length = way.magnitude;
                if (length < 0.01f)
                    continue;
                var ahead = way / length;
                var side = new Vector3(ahead.z, 0, -ahead.x);
                for (; left <= length && next < Steps; left += StepLength)
                {
                    var place = corners[i] + ahead * left + side * (next % 2 == 0 ? StepWidth : -StepWidth) - from;
                    var print = prints[next];
                    var box = print.rectTransform;
                    // The canvas lies on the ground, so its third direction is down.
                    box.anchoredPosition3D = new Vector3(place.x, place.z, -place.y) * 100;
                    box.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg);
                    float wave = 0.55f + 0.45f * Mathf.Sin(4 * Time.time - 0.7f * next);
                    print.color = new Color(Bright.r, Bright.g, Bright.b, (0.35f + 0.5f * wave) * (1 - 0.8f * next / Steps));
                    print.enabled = true;
                    next++;
                }
                left -= length;
            }
            for (; next < Steps; next++)
                prints[next].enabled = false;
        }

        /// <summary>A sole and a heel.</summary>
        private static Sprite Foot()
        {
            const int width = 32, height = 64;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width * height];
            float Oval(int x, int y, float middle, float wide, float high) =>
                Mathf.Clamp01((1 - new Vector2((x - 15.5f) / wide, (y - middle) / high).magnitude) * 6);
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(255, 255, 255, (byte)(255 * Mathf.Max(Oval(i % width, i / width, 42, 13, 20), Oval(i % width, i / width, 11, 9, 10))));
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one / 2);
        }

        private void OnDestroy()
        {
            if (!foot)
                return;
            Destroy(foot.texture);
            Destroy(foot);
        }
    }
}
