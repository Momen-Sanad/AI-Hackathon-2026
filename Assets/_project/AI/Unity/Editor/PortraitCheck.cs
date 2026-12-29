using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EgyptianVillage;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using static Thoth.AI.Game.Editor.PlayModeCheck;
using Object = UnityEngine.Object;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// The village on a phone held upright, in three sizes: what is on the screen, the lessons, walking, and turning the
    /// phone. It needs a graphics device. Unity -batchmode -executeMethod Thoth.AI.Game.Editor.PortraitCheck.Run
    /// Everything that is wrong is listed before the check fails. The story's screens are not visited.
    /// </summary>
    internal static class PortraitCheck
    {
        public static void Run() => Begin("portrait", VillageMenu.ScenePath);

        private static readonly (int Width, int Height)[] Sizes = { (390, 844), (390, 664), (360, 600) };
        private static readonly List<string> Problems = new();
        private static AIWorld World => AIWorld.Instance;

        public static IEnumerator Check()
        {
            yield return Wait(2.5f);
            Problems.Clear();
            yield return Turn(1600, 900, false);
            yield return ThereAndBack("landscape again");

            var teachers = World.Minds.Where(mind => mind.Brain.Profile.Id is "meryt" or "amennakht").ToList();
            var meryt = teachers.First(mind => mind.Brain.Profile.Id == "meryt");
            foreach (var (width, height) in Sizes)
            {
                string size = $"{width}x{height}";
                yield return Turn(width, height, true);
                yield return Screenful(size + "-free");
                foreach (var mind in teachers)
                    yield return Lesson(mind, $"{size}-{mind.Brain.Profile.Id}");

                yield return TurnCamera(140);
                yield return Lesson(meryt, size + "-turned");

                Commands.PlaceDemo(World);
                yield return Wait(2);
                var guide = World.Minds.First(mind => mind.Brain.Profile.Id == World.Tuning.Guide.Villager);
                yield return Lesson(guide, size + "-library");
                Commands.PlaceDemo(World);
                yield return Wait(2);

                World.Maps.Toggle();
                yield return Wait(1);
                yield return Screenful(size + "-map");
                World.Maps.Toggle();
                yield return Wait(0.5f);

                if (height < 844)
                    yield return Walk(size);
            }

            yield return TurnDuringThings(meryt);

            yield return Turn(360, 600, true);
            yield return Dragged("360x600-mind", () => World.Dashboard.Toggle(), () => World.Dashboard.CloseButton);
            if (World.Presenter)
                yield return Dragged("360x600-presenter", () => World.Presenter.Toggle(), () => World.Presenter.CloseButton);

            yield return Turn(1600, 900, false);
            // The pad opens only for somebody who has walked up to the villager, and the walks above led far away.
            Require(NavMesh.SamplePosition(meryt.transform.position + Vector3.back * 1.5f, out var beside, 3, NavMesh.AllAreas)
                && World.Player.GetComponent<NavMeshAgent>().Warp(beside.position), "the player stands beside Meryt again");
            yield return Wait(2);
            World.Pad.Open(meryt, World.Player.GetComponent<VillageInteractionUI>());
            yield return Wait(2);
            Log($"   the camera of the wide lesson is turned to {World.View.transform.eulerAngles.y:0}");
            RequireGround("landscape with the pad");
            yield return Capture("landscape-pad-before", 1600, 900);
            yield return ThereAndBack("landscape again with the pad");
            yield return Wait(2);
            RequireGround("landscape again with the pad");
            yield return Capture("landscape-pad-after", 1600, 900);
            World.Pad.Close();
            for (int i = 0; i < 6; i++)
            {
                RequireGround($"landscape, {0.4f * i:0.0} s after the pad");
                yield return Wait(0.4f);
            }
            yield return Capture("landscape-free-after", 1600, 900);

            Portrait.Forced = null;
            Require(Problems.Count == 0, $"nothing is wrong in portrait ({Problems.Count} problems)\n  " + string.Join("\n  ", Problems));
        }

        private static void Problem(string where, string what)
        {
            string line = $"{where}: {what}";
            if (Problems.Contains(line))
                return;
            Problems.Add(line);
            Log("   PROBLEM " + line);
        }

        private static Vector2Int asked;
        private static bool HasSize => Screen.width == asked.x && Screen.height == asked.y;

        private static IEnumerator Turn(int width, int height, bool upright)
        {
            Portrait.Forced = upright;
            PlayModeWindow.SetCustomRenderingResolution((uint)width, (uint)height, "Thoth portrait check");
            asked = new Vector2Int(width, height);
            yield return Until(() => HasSize, 5, $"the screen is {width} by {height}");
            yield return Wait(1);
            Canvas.ForceUpdateCanvases();
        }

        // ---------------------------------------------------------------- What is on the screen

        private static List<Canvas> Overlays() => Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
            .Where(canvas => canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay).ToList();

        private static Rect OnScreen(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        /// <summary>What can be seen of it, after the masks of the scroll views.</summary>
        private static Rect Seen(RectTransform rect) => Masked(OnScreen(rect), rect);

        /// <summary>What is left of this area after the masks above this box.</summary>
        private static Rect Masked(Rect seen, Transform rect)
        {
            for (var parent = rect.parent; parent; parent = parent.parent)
                if (parent.TryGetComponent<RectMask2D>(out _) || parent.TryGetComponent<Mask>(out _))
                {
                    var mask = OnScreen((RectTransform)parent);
                    seen = Rect.MinMaxRect(Mathf.Max(seen.xMin, mask.xMin), Mathf.Max(seen.yMin, mask.yMin),
                        Mathf.Min(seen.xMax, mask.xMax), Mathf.Min(seen.yMax, mask.yMax));
                }
            return seen;
        }

        private static bool IsShown(Graphic graphic) => graphic.isActiveAndEnabled && graphic.color.a > 0.05f
            && graphic.canvasRenderer.GetInheritedAlpha() > 0.05f && !(graphic is TMP_Text text && string.IsNullOrEmpty(text.text));

        private static bool IsWholeScreen(Rect rect) => rect.width >= 0.95f * Screen.width && rect.height >= 0.95f * Screen.height;

        /// <summary>The highest layer that fills the screen: everything under it is hidden.</summary>
        private static int FullPage() => Overlays()
            .Where(canvas => canvas.GetComponentsInChildren<Image>().Any(image => IsShown(image) && image.color.a > 0.5f && IsWholeScreen(Seen(image.rectTransform))))
            .Select(canvas => canvas.sortingOrder).DefaultIfEmpty(int.MinValue).Max();

        /// <summary>The outermost boxes: a panel with all that is in it, or a text that stands by itself.</summary>
        private static List<(string Name, Rect Area)> Boxes()
        {
            int page = FullPage();
            var boxes = new Dictionary<Transform, (string, Rect)>();
            foreach (var canvas in Overlays().Where(canvas => canvas.sortingOrder >= page))
                foreach (var graphic in canvas.GetComponentsInChildren<Graphic>().Where(IsShown))
                {
                    if (IsWholeScreen(Seen(graphic.rectTransform)))
                        continue;
                    Transform box = graphic.transform;
                    for (var up = box.parent; up && up != canvas.transform; up = up.parent)
                        if (up.TryGetComponent<TwoLanguages>(out _)
                            || up.TryGetComponent<Graphic>(out var outer) && IsShown(outer) && !IsWholeScreen(Seen(outer.rectTransform)))
                            box = up;
                    var area = Seen((RectTransform)box);
                    if (area.width > 1 && area.height > 1)
                        boxes[box] = ($"{canvas.name}/{box.name}", area);
                }
            return boxes.Values.ToList();
        }

        private static bool Overlap(Rect one, Rect other) => one.xMin < other.xMax - 1 && other.xMin < one.xMax - 1
            && one.yMin < other.yMax - 1 && other.yMin < one.yMax - 1;

        /// <summary>Where the letters themselves are on the screen.</summary>
        private static Rect Ink(TMP_Text text)
        {
            Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
            for (int i = 0; i < text.textInfo.characterCount; i++)
            {
                var letter = text.textInfo.characterInfo[i];
                if (!letter.isVisible)
                    continue;
                foreach (var corner in new[] { letter.bottomLeft, letter.topRight })
                {
                    Vector2 at = text.transform.TransformPoint(corner);
                    (low, high) = (Vector2.Min(low, at), Vector2.Max(high, at));
                }
            }
            return low.x > high.x ? new Rect(text.transform.position, Vector2.zero) : Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        /// <summary>The nearest box with a colour behind the text, or null when it stands on the village.</summary>
        private static Rect? Panel(TMP_Text text)
        {
            for (var up = text.transform.parent; up && !up.GetComponent<Canvas>(); up = up.parent)
                if (up.TryGetComponent<Image>(out var image) && IsShown(image))
                    return OnScreen(image.rectTransform);
            return null;
        }

        private static bool IsInside(Rect area) =>
            area.xMin >= -1 && area.yMin >= -1 && area.xMax <= Screen.width + 1 && area.yMax <= Screen.height + 1;

        private static IEnumerator Screenful(string where)
        {
            yield return null;
            // For a moment the editor may give the size of its own window.
            if (!HasSize)
                yield return Until(() => HasSize, 5, $"the screen is {asked.x} by {asked.y} again");
            Canvas.ForceUpdateCanvases();
            int page = FullPage();
            var canvases = Overlays().Where(canvas => canvas.sortingOrder >= page).ToList();
            var buttons = new List<(Button Button, string Name, Rect Area)>();
            var inks = new List<(Canvas Canvas, string Name, Rect Area)>();
            foreach (var canvas in canvases)
            {
                foreach (var button in canvas.GetComponentsInChildren<Button>())
                {
                    if (!button.targetGraphic || !IsShown(button.targetGraphic))
                        continue;
                    var area = Seen((RectTransform)button.transform);
                    // A page or a background that closes with a click is no button to aim at.
                    if (area.width <= 1 || area.height <= 1 || IsWholeScreen(area))
                        continue;
                    string name = $"{canvas.name}/{button.name}";
                    buttons.Add((button, name, area));
                    if (!IsInside(area))
                        Problem(where, $"the button {name} leaves the screen: {area}");
                    float tall = OnScreen((RectTransform)button.transform).height / canvas.scaleFactor;
                    if (tall < 75.5f)
                        Problem(where, $"the button {name} is {tall:0} units high");
                }
                foreach (var text in canvas.GetComponentsInChildren<TMP_Text>().Where(IsShown))
                {
                    var area = Seen(text.rectTransform);
                    if (area.width <= 1 || area.height <= 1)
                        continue;
                    string name = $"{canvas.name}/{text.transform.parent.name}/{text.name} \"{text.text.Split('\n')[0]}\"";
                    if (!IsInside(area))
                        Problem(where, $"the text {name} leaves the screen: {area}");
                    text.ForceMeshUpdate();
                    bool isInScroll = text.GetComponentInParent<ScrollRect>();
                    if (isInScroll)
                        continue;
                    // The Arabic font's lines are much higher than its letters, so what counts is where the ink is.
                    if (text.isTextTruncated || text.isTextOverflowing && text.overflowMode != TextOverflowModes.Overflow)
                        Problem(where, $"the text {name} is cut");
                    // Letters that a window cuts off, as at the edge of the map, are not on the screen.
                    var ink = Masked(Ink(text), text.transform);
                    if (ink.width <= 0 || ink.height <= 0)
                        continue;
                    // Not a failure by itself (see above), but each of these is to be looked at in its picture.
                    if (text.isTextOverflowing || text.textWrappingMode == TextWrappingModes.NoWrap && text.textBounds.size.x > text.rectTransform.rect.width + 2)
                        Log($"   note {where}: the text {name} is larger than its box");
                    // Text that grows out of its box must not run into another one.
                    if (ink.width > 1 && ink.height > 1)
                        inks.Add((canvas, name, ink));
                    if (!IsInside(ink))
                        Problem(where, $"the letters of {name} leave the screen: {ink}");
                    if (Panel(text) is { } panel && (ink.xMin < panel.xMin - 1 || ink.xMax > panel.xMax + 1 || ink.yMin < panel.yMin - 1 || ink.yMax > panel.yMax + 1))
                        Problem(where, $"the letters of {name} leave their panel: {ink} and {panel}");
                }
            }
            for (int i = 0; i < buttons.Count; i++)
                for (int j = i + 1; j < buttons.Count; j++)
                    if (Overlap(buttons[i].Area, buttons[j].Area) && !buttons[i].Button.transform.IsChildOf(buttons[j].Button.transform)
                        && !buttons[j].Button.transform.IsChildOf(buttons[i].Button.transform))
                        Problem(where, $"the buttons {buttons[i].Name} and {buttons[j].Name} overlap");
            for (int i = 0; i < inks.Count; i++)
                for (int j = i + 1; j < inks.Count; j++)
                    if (inks[i].Canvas == inks[j].Canvas && Overlap(inks[i].Area, inks[j].Area))
                        Problem(where, $"the letters of {inks[i].Name} {inks[i].Area} and {inks[j].Name} {inks[j].Area} cover each other");
            // On a full page one box lies on another by design.
            if (page == int.MinValue)
            {
                var boxes = Boxes();
                for (int i = 0; i < boxes.Count; i++)
                    for (int j = i + 1; j < boxes.Count; j++)
                        if (Overlap(boxes[i].Area, boxes[j].Area))
                            Problem(where, $"{boxes[i].Name} {boxes[i].Area} and {boxes[j].Name} {boxes[j].Area} cover each other");
            }
            yield return Capture(where, asked.x, asked.y);
        }

        /// <summary>A wide page that is dragged: only its way out must be on the screen, and work.</summary>
        private static IEnumerator Dragged(string where, System.Action open, System.Func<Button> close)
        {
            open();
            yield return Wait(1.5f);
            yield return Capture(where, asked.x, asked.y);
            var button = close();
            var area = Seen((RectTransform)button.transform);
            if (!button.gameObject.activeInHierarchy || !IsInside(area) || area.width < 1)
            {
                Problem(where, $"the close button is not on the screen: {area}");
                open();
            }
            else
            {
                yield return Tap(area.center);
                yield return Wait(0.5f);
                if (button.gameObject.activeInHierarchy)
                {
                    Problem(where, "a tap on the close button leaves the page open");
                    open();
                }
            }
            yield return Wait(0.5f);
        }

        // ---------------------------------------------------------------- The lessons

        private static IEnumerator Lesson(VillagerMind mind, string where)
        {
            World.Pad.Open(mind, World.Player.GetComponent<VillageInteractionUI>());
            yield return Wait(2.5f);
            yield return Screenful(where);

            var view = World.View;
            var room = Portrait.Room;
            var free = Rect.MinMaxRect(0.04f, (Portrait.PadTop + 8) / room.y, 0.96f, 1 - Portrait.LessonReserve / room.y);
            Log($"   {where}: camera size {view.orthographicSize:0.0}, {Screen.height / (2 * view.orthographicSize):0.0} px per metre");

            var things = World.NearestThings(mind.transform.position)
                .Where(thing => Vector3.Distance(thing.transform.position, mind.transform.position) < LessonCamera.FarAway).ToList();
            foreach (var thing in things)
            {
                foreach (var place in new[] { thing.Middle, thing.MarkerPosition })
                    if (!free.Contains((Vector2)view.WorldToViewportPoint(place)))
                        Problem(where, $"{thing.name} is outside the free part, at {(Vector2)view.WorldToViewportPoint(place)}");

                Vector2 at = view.WorldToScreenPoint(thing.Middle);
                var ray = view.ScreenPointToRay(at);
                // A hint only: the pictures decide whether something hides it.
                if (Physics.Raycast(ray, out var hit, Vector3.Dot(thing.Middle - ray.origin, ray.direction) - 1)
                    && !hit.transform.IsChildOf(thing.transform) && !thing.transform.IsChildOf(hit.transform))
                    Log($"   {where}: {hit.collider.name} may hide {thing.name}");

                yield return Tap(at);
                if (World.Pad.PointedAt != thing)
                    Problem(where, $"a tap on {thing.name} picks {(World.Pad.PointedAt ? World.Pad.PointedAt.name : "nothing")}");
                // A second tap takes it back.
                if (World.Pad.PointedAt)
                    yield return Tap(view.WorldToScreenPoint(World.Pad.PointedAt.Middle));
            }

            RequireGround(where);

            World.Pad.Close();
            yield return Wait(1.5f);
        }

        /// <summary>Where a ray from the lower edge finds no ground, the near plane has cut it away.</summary>
        private static void RequireGround(string where)
        {
            var view = World.View;
            var ground = new Plane(Vector3.up, Vector3.zero);
            foreach (float x in new[] { 0f, 0.5f, 1f })
                if (!ground.Raycast(view.ViewportPointToRay(new Vector3(x, 0, 0)), out _))
                    Problem(where, $"no ground at the lower edge, at x {x}; the camera is at {view.transform.position}, turned {view.transform.eulerAngles}, size {view.orthographicSize:0.0}");
        }

        private static IEnumerator TurnCamera(float yaw)
        {
            var from = new Vector2(Screen.width / 2f, Screen.height * 0.6f);
            float drag = Screen.width * 0.1f;
            for (int i = 0; i < 20; i++)
            {
                float left = Mathf.DeltaAngle(World.View.transform.eulerAngles.y, yaw);
                if (Mathf.Abs(left) < 8)
                    break;
                float was = World.View.transform.eulerAngles.y;
                yield return DragRight(from, new Vector2(drag, 0));
                yield return Wait(0.6f);
                // Toward the goal, and not past it.
                float turned = Mathf.DeltaAngle(was, World.View.transform.eulerAngles.y);
                if (Mathf.Abs(turned) > 0.5f)
                    drag *= Mathf.Clamp(Mathf.DeltaAngle(World.View.transform.eulerAngles.y, yaw) / turned, -2, 2);
                // A drag that ends outside the screen turns nothing.
                drag = Mathf.Clamp(drag, -Screen.width * 0.45f, Screen.width * 0.45f);
            }
            float reached = World.View.transform.eulerAngles.y;
            Log($"   the camera is turned to {reached:0}");
            if (Mathf.Abs(Mathf.DeltaAngle(reached, yaw)) > 8)
                Problem("turning the camera", $"it stops at {reached:0} and not at {yaw:0}");
        }

        // ---------------------------------------------------------------- Walking

        private static IEnumerator Walk(string size)
        {
            var player = World.Player;
            var agent = player.GetComponent<NavMeshAgent>();
            foreach (var place in World.Places)
            {
                if (!NavMesh.SamplePosition(new Vector3((float)place.X, 0, (float)place.Z), out var ground, 3, NavMesh.AllAreas))
                    continue;
                agent.SetDestination(ground.position);
                for (float end = Time.time + 20; Time.time < end && (agent.pathPending || agent.remainingDistance > 0.5f);)
                {
                    yield return Wait(0.25f);
                    RequireGround(size + "-walking");
                    Vector2 feet = World.View.WorldToScreenPoint(player.position);
                    Vector2 head = World.View.WorldToScreenPoint(player.position + Vector3.up * 1.6f);
                    foreach (var (name, area) in Boxes())
                        // A villager's name is meant to stand over them.
                        if (!name.Contains("Village Interaction") && (area.Contains(feet) || area.Contains(head)))
                            Problem(size + "-walking", $"the player is under {name}");
                }
            }
        }

        // ---------------------------------------------------------------- Turning the phone

        private static IEnumerator TurnDuringThings(VillagerMind mind)
        {
            yield return Turn(390, 844, true);
            World.Pad.Open(mind, World.Player.GetComponent<VillageInteractionUI>());
            yield return Wait(2);
            yield return Draw(Wave);
            yield return Turn(844, 390, false);
            yield return Turn(390, 844, true);
            yield return Wait(2);
            yield return Screenful("turned-during-a-drawing");
            World.Pad.Close();
            yield return Wait(1.5f);

            yield return Turn(844, 390, false);
            World.Maps.Toggle();
            yield return Wait(1);
            yield return Turn(390, 844, true);
            yield return Screenful("turned-during-the-map");
            World.Maps.Toggle();
            yield return Wait(0.5f);
        }

        /// <summary>A computer's screen, a phone held upright, and the computer's screen again: nothing may stay changed.</summary>
        private static IEnumerator ThereAndBack(string where)
        {
            var before = Geometry();
            yield return Wait(1);
            // What moves by itself cannot be compared.
            var still = Geometry();
            yield return Turn(390, 844, true);
            yield return Turn(1600, 900, false);
            var after = Geometry();
            foreach (var pair in before)
                if (still.TryGetValue(pair.Key, out var same) && same == pair.Value
                    && after.TryGetValue(pair.Key, out var now) && now != pair.Value)
                    Problem(where, $"{pair.Key.Name} was {pair.Value} and is {now}");
        }

        /// <summary>Where the buttons and texts stand.</summary>
        private static Dictionary<(Object Of, string Name), string> Geometry()
        {
            Canvas.ForceUpdateCanvases();
            var all = new Dictionary<(Object Of, string Name), string>();
            foreach (var canvas in Overlays())
            {
                if (canvas.TryGetComponent<CanvasScaler>(out var scaler))
                    all[(canvas, canvas.name)] =
                        $"{scaler.uiScaleMode} {scaler.referenceResolution} {scaler.screenMatchMode} {scaler.matchWidthOrHeight}";
                foreach (var rect in canvas.GetComponentsInChildren<RectTransform>(true)
                             .Where(rect => rect.GetComponent<Button>() || rect.GetComponent<TwoLanguages>()))
                {
                    // The names follow the villagers.
                    var place = rect.parent.name == "Nearby Names" ? Vector2.zero : rect.anchoredPosition;
                    all[(rect, $"{canvas.name}/{rect.name}")] =
                        $"{rect.anchorMin:F2} {rect.anchorMax:F2} {place:F0} {rect.sizeDelta:F0} {rect.localScale:F2}";
                }
            }
            return all;
        }
    }
}
