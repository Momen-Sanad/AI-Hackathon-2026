using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// What the screen says about the friend: a line under the goal, and, when they are out of view, an arrow at the edge with
    /// their name and how far they are. A click on it walks there.
    /// </summary>
    internal sealed class CoopHud : MonoBehaviour
    {
        private const float NewsSeconds = 4, RunSpeed = 6.2f;

        private AIWorld world;
        private Coop coop;
        private RectTransform banner, arrow, point;
        private TwoLanguages words, way;
        private StoryText news;
        private float newsUntil;
        private string bannerKey, wayKey;
        private bool hadFriend;
        private Texture2D head;

        internal static CoopHud Create(AIWorld world, Coop coop)
        {
            var hud = new GameObject("Friend HUD").AddComponent<CoopHud>();
            hud.transform.SetParent(world.transform, false);
            hud.world = world;
            hud.coop = coop;
            hud.Build();
            return hud;
        }

        /// <summary>A line with the friend's name in both languages.</summary>
        internal static StoryText Line(string english, string arabic, string name)
        {
            // The English font has no Arabic letters.
            bool isArabic = name != null && name.Any(letter => letter >= '؀' && letter <= 'ۿ');
            return new StoryText(english, arabic).With(("name",
                new StoryText(name == null || isArabic ? "Your friend" : name, name ?? "صاحبك")));
        }

        private void Build()
        {
            var canvas = UIKit.Canvas("Friend", transform, 30, clickable: true);

            banner = UIKit.Box("News", canvas.transform, 0, 0, 640, 64);
            banner.anchorMin = banner.anchorMax = banner.pivot = new Vector2(0.5f, 1);
            UIKit.Fill(banner, UIKit.Night);
            words = TwoLanguages.Create(UIKit.Box("Words", banner, 10, 3, 620, 58), 22, UIKit.Paper);
            banner.gameObject.SetActive(false);
            Portrait.Layout(this, () =>
            {
                bool up = Portrait.IsOn;
                banner.sizeDelta = up ? new Vector2(Portrait.PageWidth, 46) : new Vector2(640, 64);
                words.Widen(up ? 604 : 620);
                words.Raise(up ? 44 : 58);
            });

            arrow = UIKit.Box("Go to friend", canvas.transform, 0, 0, 280, 100);
            arrow.pivot = new Vector2(0.5f, 0.5f);
            var button = UIKit.Button(arrow, "", UIKit.TeachBlue);
            button.onClick.AddListener(() =>
            {
                world.PlayClick();
                Walk();
            });
            point = UIKit.Box("Point", arrow, 0, 0, 40, 40);
            point.anchorMin = point.anchorMax = new Vector2(0, 0.5f);
            point.pivot = new Vector2(0.5f, 0.5f);
            point.anchoredPosition = new Vector2(34, 0);
            var image = point.gameObject.AddComponent<RawImage>();
            image.texture = head = Triangle(64);
            image.color = UIKit.Paper;
            image.raycastTarget = false;
            way = TwoLanguages.Create(UIKit.Box("Way", arrow, 64, 4, 208, 92), 21, UIKit.Paper, share: 0.5f);
            arrow.gameObject.SetActive(false);
        }

        /// <summary>A plain arrow head that points up. The fonts have none.</summary>
        private static Texture2D Triangle(int size)
        {
            var picture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var colours = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    colours[y * size + x] = Mathf.Abs(x - (size - 1) / 2f) <= (size - 1 - y) / 2f
                        ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            picture.SetPixels32(colours);
            picture.Apply();
            return picture;
        }

        private void OnDestroy()
        {
            if (head)
                Destroy(head);
        }

        private void Update()
        {
            // A page or the dictionary lies under this canvas, so nothing of it may show over them.
            bool covered = world.Story.CoversGame || world.Maps.IsOpen || world.Dashboard.IsOpen || DictionaryController.IsAnyOpen
                || world.Player.TryGetComponent<EgyptianVillage.VillageInteractionUI>(out var pages) && pages.IsReading;
            // News waits until the drawing pad is closed: the line would lie over it.
            Say(covered || world.Pad.IsOpen);
            // A lesson between villagers shows its own panels.
            Point(covered || world.Pad.IsOpen || world.Spreading.IsRunning);
        }

        private void Say(bool covered)
        {
            hadFriend |= coop.FriendIsHere;
            if (!covered && Time.unscaledTime >= newsUntil)
            {
                news = coop.News.Count > 0 ? coop.News.Dequeue() : null;
                if (news != null)
                    newsUntil = Time.unscaledTime + NewsSeconds;
            }
            var line = news ?? Standing();
            bool shown = line != null && !covered;
            banner.gameObject.SetActive(shown);
            if (shown)
            {
                if (Portrait.IsOn)
                {
                    // In the place of the hint or of the day strip when it is free, and else under the lists, but over the dock.
                    var screen = world.Story.Screen;
                    bool hasHint = screen && screen.Hint.Length > 0, hasStrip = world.Village.StripText.Length > 0;
                    float from = !hasHint ? Portrait.HintTop : !hasStrip ? Portrait.StripTop
                        : Mathf.Min(world.Bar.ListsEnd + 4, Portrait.Room.y - world.Bar.DockEnd - banner.sizeDelta.y - 4);
                    banner.anchoredPosition = new Vector2(0, -from);
                }
                else
                {
                    // A quarter down the screen, and lower when the goal, its hint or the day's line reach that far.
                    float above = Mathf.Max(world.Story.Screen ? world.Story.Screen.GoalBottom : 0, world.Village.StripBottom);
                    float usual = 0.245f * ((RectTransform)banner.parent).rect.height - banner.sizeDelta.y / 2;
                    banner.anchoredPosition = new Vector2(0, -Mathf.Max(usual, above + 6));
                }
            }
            if (shown && line.English != bannerKey)
            {
                bannerKey = line.English;
                words.Show(line);
            }
        }

        /// <summary>What holds as long as it is so, or null.</summary>
        private StoryText Standing()
        {
            string name = coop.FriendName;
            if (!coop.FriendIsHere)
                return hadFriend && Coop.IsGuest ? Line("The story waits for {name}", "الحكاية مستنية {name}", name) : null;
            if (coop.FriendIsAway)
                return Line("{name} is away for a moment", "{name} بعيد عن اللعبة شوية", name);
            var villager = world.Minds.FirstOrDefault(mind => mind.Brain.Profile.Id == coop.FriendTalksTo);
            if (!villager)
                return null;
            string other = villager.Brain.Profile.Name;
            return Line("{name} is talking with {villager}", "{name} بيتكلم مع {villager}", name)
                .With(("villager", new StoryText(other, other)));
        }

        private void Point(bool hidden)
        {
            var friend = coop.Friend;
            var view = world.View;
            if (hidden || !friend || !view)
            {
                arrow.gameObject.SetActive(false);
                return;
            }
            var at = view.WorldToViewportPoint(friend.position + Vector3.up);
            // Upright the free part is between the dock and the lists.
            bool up = Portrait.IsOn;
            var room = Portrait.Room;
            float low = 0.14f, top = 0.82f;
            if (up)
            {
                float above = world.Bar.ListsEnd;
                if (banner.gameObject.activeSelf)
                    above = Mathf.Max(above, banner.sizeDelta.y - banner.anchoredPosition.y);
                low = (world.Bar.DockEnd + 8) / room.y;
                // Open lists may leave no room at all. Then the arrow stands over them.
                top = Mathf.Max(1 - (above + 8) / room.y, low + (arrow.sizeDelta.y + 4) / room.y);
            }
            float edge = up ? 0.06f : 0.03f;
            if (at.x > edge && at.x < 1 - edge && at.y > low && at.y < top)
            {
                arrow.gameObject.SetActive(false);
                return;
            }
            arrow.gameObject.SetActive(true);
            // Clear of the goal above, the quests and the journal on the left, the map, the meters and the bar below.
            float x = at.x - 0.5f, y = at.y - 0.5f;
            if (up)
            {
                // The whole button stays inside, and at the edge it leaves the player free, who walks in the middle.
                var half = arrow.sizeDelta / 2;
                float side = Portrait.Edge + half.x;
                var place = new Vector2(Mathf.Clamp(at.x * room.x, side, room.x - side), Mathf.Clamp(at.y * room.y, low * room.y + half.y, top * room.y - half.y));
                // A villager's name is a button, too, and must not lie under this one.
                if (world.Player.TryGetComponent<EgyptianVillage.VillageInteractionUI>(out var village))
                {
                    var canvas = (RectTransform)arrow.parent;
                    // The names are measured from the canvas's middle.
                    var card = new Rect(place - room / 2 - half, arrow.sizeDelta);
                    place.y = Clear(card, village.ShownNames.Select(name => Within(canvas, name)).ToList(),
                        low * room.y - room.y / 2, top * room.y - room.y / 2 - card.height) + room.y / 2 + half.y;
                }
                arrow.anchorMin = arrow.anchorMax = new Vector2(place.x / room.x, place.y / room.y);
                // It points from where it stands.
                x = at.x - place.x / room.x;
                y = at.y - place.y / room.y;
            }
            else
            {
                float share = Mathf.Min(1, (x < 0 ? 0.16f : 0.22f) / Mathf.Max(0.001f, Mathf.Abs(x)), (y > 0 ? 0.16f : 0.15f) / Mathf.Max(0.001f, Mathf.Abs(y)));
                var place = new Vector2(x * share, y * share);
                // A side quest's card takes the middle of the right side. The arrow goes above it, and not onto the player.
                if (place.x > 0.07f && world.Sides && world.Sides.IsPanelVisible)
                    place.y = 0.16f;
                // And it stays under the friend's news while that is up.
                var canvas = (RectTransform)arrow.parent;
                var area = canvas.rect.size;
                float highest = 0.2f;
                if (banner.gameObject.activeSelf)
                    highest = Mathf.Min(highest, 0.5f + (banner.anchoredPosition.y - banner.sizeDelta.y - arrow.sizeDelta.y / 2 - 4) / area.y);
                place.y = Mathf.Min(place.y, highest);
                // A villager's name is a button, too, and the card must not lie on it.
                if (world.Player.TryGetComponent<EgyptianVillage.VillageInteractionUI>(out var village))
                {
                    var card = new Rect(Vector2.Scale(place, area) - arrow.sizeDelta / 2, arrow.sizeDelta);
                    // Over a side quest's card it only goes higher.
                    float lowest = place.x > 0.07f && world.Sides && world.Sides.IsPanelVisible ? place.y : -0.22f;
                    place.y = (Clear(card, village.ShownNames.Select(name => Within(canvas, name)).ToList(),
                        lowest * area.y - card.height / 2, highest * area.y - card.height / 2) + card.height / 2) / area.y;
                }
                arrow.anchorMin = arrow.anchorMax = new Vector2(0.5f, 0.5f) + place;
            }
            arrow.anchoredPosition = Vector2.zero;
            point.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(y * view.pixelHeight, x * view.pixelWidth) * Mathf.Rad2Deg - 90);
            int metres = Mathf.RoundToInt(Vector3.ProjectOnPlane(friend.position - world.Player.position, Vector3.up).magnitude);
            string key = coop.FriendName + metres;
            if (key == wayKey)
                return;
            wayKey = key;
            string far = metres.ToString();
            way.Show(Line("Go to {name}\n{metres} m", "روح عند {name}\n{metres} متر", coop.FriendName)
                .With(("metres", new StoryText(far, far))));
        }

        /// <summary>Where a control lies, in the measures of the canvas of this screen part.</summary>
        internal static Rect Within(RectTransform canvas, RectTransform control)
        {
            var corners = new Vector3[4];
            control.GetWorldCorners(corners);
            Vector2 from = canvas.InverseTransformPoint(corners[0]), to = canvas.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(from.x, from.y, to.x, to.y);
        }

        /// <summary>
        /// The lower edge for the card: its own, or else the nearest one just above or below a name where it covers none.
        /// Without such a place it stays.
        /// </summary>
        internal static float Clear(Rect card, IReadOnlyList<Rect> names, float lowest, float highest)
        {
            bool Free(float y) => names.All(name => !new Rect(card.x, y, card.width, card.height).Overlaps(name));
            return Free(card.y) ? card.y : names.SelectMany(name => new[] { name.yMax + 4, name.yMin - 4 - card.height })
                .Where(y => y >= lowest && y <= highest && Free(y))
                .OrderBy(y => Mathf.Abs(y - card.y)).DefaultIfEmpty(card.y).First();
        }

        private void Walk()
        {
            var friend = coop.Friend;
            if (!friend || !world.Player.TryGetComponent<NavMeshAgent>(out var agent) || !agent.isOnNavMesh)
                return;
            // A step short of them, and not inside them.
            var back = Vector3.ProjectOnPlane(world.Player.position - friend.position, Vector3.up).normalized;
            var path = new NavMeshPath();
            if (!NavMesh.SamplePosition(friend.position + back * 1.2f, out var spot, 2, agent.areaMask)
                || !agent.CalculatePath(spot.position, path) || path.status != NavMeshPathStatus.PathComplete)
                return;
            agent.speed = RunSpeed;
            if (agent.SetPath(path))
                world.MarkDestination(spot.position);
        }
    }
}
