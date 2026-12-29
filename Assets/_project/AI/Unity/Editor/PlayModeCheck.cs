using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EgyptianVillage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Plays a scene by itself with a virtual mouse and keyboard. EditMode tests cannot see Assembly-CSharp, so this
    /// covers the Unity side. Run a check in batch mode, without -nographics and without -quit.
    /// Results go to Logs/[name]-smoke.txt and Logs/[name]-*.png. Any error in the console fails the check.
    /// With the environment variable THOTH_UPRIGHT, for example 390x844, it is played on a phone of this size held upright.
    /// </summary>
    [InitializeOnLoad]
    internal static class PlayModeCheck
    {
        private const string Running = "ThothAI.Smoke";
        private const string CheckName = "ThothAI.Smoke.Name";
        private static readonly Stack<IEnumerator> Steps = new();
        private static readonly List<string> Errors = new();
        private static int lastFrame;
        private static float startedAt;
        private static string failure;
        private static Mouse mouse;
        private static Keyboard keyboard;
        private static Touchscreen touchscreen;

        internal static string Name => SessionState.GetString(CheckName, "aitest");
        private static string Report => $"Logs/{Name}-smoke.txt";

        /// <summary>The size of the phone held upright, or null for the usual screen.</summary>
        private static readonly Vector2Int? Upright = Environment.GetEnvironmentVariable("THOTH_UPRIGHT")?.Split('x') is { Length: 2 } size
            ? new Vector2Int(int.Parse(size[0]), int.Parse(size[1])) : null;

        static PlayModeCheck()
        {
            // Entering Play mode reloads scripts, so the run continues from here.
            if (!SessionState.GetBool(Running, false))
                return;
            if (Upright != null)
                Portrait.Forced = true;
            EditorApplication.update += Step;
            StoryMode.Next = Name.StartsWith("story") || Name == "save" ? StoryMode.Opening.Title : StoryMode.Opening.FreePlay;
        }

        /// <param name="name">"aitest" or "village". The report and the pictures start with it.</param>
        public static void Begin(string name, string scene)
        {
            Directory.CreateDirectory("Logs");
            SessionState.SetString(CheckName, name);
            File.WriteAllText(Report, "");
            EditorSceneManager.OpenScene(scene);
            // The size the UI is made for. Batch mode would use 640 by 480.
            var screen = Upright ?? new Vector2Int(1600, 900);
            PlayModeWindow.SetCustomRenderingResolution((uint)screen.x, (uint)screen.y, "Thoth AI check");
            SessionState.SetBool(Running, true);
            EditorApplication.EnterPlaymode();
        }

        private static void Step()
        {
            if (!EditorApplication.isPlaying || Time.frameCount < 10 || Time.frameCount == lastFrame)
                return;
            lastFrame = Time.frameCount;
            if (startedAt == 0)
            {
                startedAt = Time.realtimeSinceStartup;
                // A package may change its script symbols now. The scripts would load again and forget the running game.
                EditorApplication.LockReloadAssemblies();
                Application.logMessageReceived += (text, _, type) =>
                {
                    // The film that a check breaks on purpose.
                    if ((type is LogType.Error or LogType.Exception or LogType.Assert) && !text.Contains(IntroFilm.NoFilm))
                        Errors.Add(text);
                };
                Steps.Push(Name switch
                {
                    "village" => VillageSmoke.Check(),
                    "strike" => StrikeCheck.Check(),
                    "sound" => SoundCheck.Check(),
                    "bar" => BarCheck.Check(),
                    "menu" => MenuCheck.Check(),
                    "museum" => MuseumCheck.Check(),
                    "life" => LifeCheck.Check(),
                    "lifeday" => LifeCheck.CheckDay(),
                    "story" or "storyeasy" or "storynormal" or "storyhard" => StoryCheck.Check(),
                    "walk" => WalkCheck.Check(),
                    "storyend" => StoryCheck.CheckEnding(),
                    "storyfilm" => StoryCheck.CheckFilm(),
                    "storywrong" => StoryCheck.CheckMistakes(),
                    "save" => SaveCheck.Check(),
                    "storyfrom" => StoryCheck.CheckStarts(),
                    "storyside" => SideQuestCheck.Check(),
                    "storybasket" => SideQuestCheck.CheckBasket(),
                    "storyshow" => PresenterCheck.Check(),
                    "storystay" => StayCheck.Check(),
                    "moresigns" => MoreSignsCheck.Check(),
                    "storycoop" => CoopCheck.Check(),
                    "portrait" => PortraitCheck.Check(),
                    "crossings" => CrossingCheck.Check(),
                    _ => AITestSmoke.Check()
                });
                Steps.Push(UseVirtualInput());
                Log($"ok: the game runs at {Screen.width} by {Screen.height}");
                // A check goes on when its window is not in front, but Unity would stop the sound. The check of a build does the same.
                Application.runInBackground = true;
                Application.focusChanged += isInFront => Log($"   the window is {(isInFront ? "" : "not ")}in front");
            }

            if (Name.StartsWith("story"))
                StoryCheck.Listen();
            try
            {
                // The whole story takes longer since it has quests, endings and trailers.
                if (Time.realtimeSinceStartup - startedAt > (Name == "save" ? 2400 : Name.StartsWith("story") ? 1800 : 900))
                    throw new TimeoutException("The check took too long.");
                if (Name != "aitest" && AIWorld.Instance && Time.frameCount % 5 == 0)
                    LanguageCheck.Scan();
                if (!Steps.Peek().MoveNext())
                    Steps.Pop();
                else if (Steps.Peek().Current is IEnumerator inner)
                    Steps.Push(inner);
                if (Steps.Count > 0)
                    return;
                if (failure != null)
                {
                    Finish(1);
                    return;
                }
                Require(Errors.Count == 0, "no errors in the console" + string.Concat(Errors.Select(text => "\n  " + text)));
                Log("PASSED");
                Finish(0);
            }
            catch (Exception exception)
            {
                if (failure == null)
                {
                    // One picture of how it looked, and then the end.
                    failure = "FAILED " + exception;
                    Log(failure);
                    Steps.Clear();
                    Steps.Push(Capture("failed"));
                    return;
                }
                Finish(1);
            }
        }

        private static void Finish(int result)
        {
            EditorApplication.update -= Step;
            EditorApplication.UnlockReloadAssemblies();
            SessionState.SetBool(Running, false);
            RemoveVirtualInput();
            if (Application.isBatchMode)
                EditorApplication.Exit(result);
            else
                EditorApplication.ExitPlaymode();
        }

        /// <summary>The editor keeps devices between runs. Too many touchscreens break the bindings of the UI.</summary>
        private static void RemoveVirtualInput()
        {
            foreach (var device in InputSystem.devices.Where(device => device.name.StartsWith("Test ")).ToList())
                InputSystem.RemoveDevice(device);
        }

        private static IEnumerator UseVirtualInput()
        {
            // A copy, so the project's input settings stay as they are. Batch mode never has focus.
            var settings = UnityEngine.Object.Instantiate(InputSystem.settings);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            RemoveVirtualInput();
            mouse = InputSystem.AddDevice<Mouse>("Test Mouse");
            mouse.MakeCurrent();
            keyboard = InputSystem.AddDevice<Keyboard>("Test Keyboard");
            keyboard.MakeCurrent();
            touchscreen = InputSystem.AddDevice<Touchscreen>("Test Touchscreen");
            touchscreen.MakeCurrent();
            yield break;
        }

        public static IEnumerator WalkTo(AIWorld world, VillageInteractionUI player, Vector3 place)
        {
            // The label of somebody who stands there can cover the middle of the place. Then the click goes right beside it.
            var beside = new[] { Vector3.zero, Vector3.back, Vector3.left, Vector3.right, Vector3.forward }.Select(way => place + 0.35f * way).ToList();
            Vector2 At() => world.View.WorldToScreenPoint(beside.FirstOrDefault(spot => !VillageInteractionUI.PointerOverUI(world.View.WorldToScreenPoint(spot))) is var free
                && free != default ? free : place);
            // The name label of a villager who walks past can cover the place. A player would wait for it, too.
            if (VillageInteractionUI.PointerOverUI(At()))
            {
                Log($"   something covers {place}: " + string.Join(", ", player.GetComponentsInChildren<Button>()
                    .Select(button => $"{button.name} at {Centre(button)}")) + $", and the click goes to {At()}");
                yield return Until(() => !VillageInteractionUI.PointerOverUI(At()), 15, "it moves away");
            }
            // While the picture still moves, as after a lesson, a click lands elsewhere. A player waits, too.
            var brain = world.View.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            if (brain && brain.IsBlending)
            {
                Log($"   the picture is still moving: the click on {place} waits");
                yield return Until(() => !brain.IsBlending, 5, "the picture rests");
            }
            // The click must hit the ground. A player clicks beside somebody who stands there, or waits.
            string Hit() => Physics.Raycast(world.View.ScreenPointToRay(At()), out var hit, 200, 1, QueryTriggerInteraction.Ignore)
                && (Vector3.Distance(hit.point, place) > 0.6f || hit.collider.GetComponentInParent<Animator>()) ? $"{hit.collider.name} at {hit.point}" : null;
            if (Hit() is { } inTheWay)
            {
                Log($"   the click on {place} would hit {inTheWay}");
                for (float end = Time.time + 15; Hit() != null && Time.time < end;)
                    yield return null;
            }
            // Somebody may stand in the way of the click. Then it is a click on them: the player walks up to them, and the pad opens.
            bool IsWithSomebody() => world.Pad.IsOpen && world.Pad.Villager && Vector3.Distance(world.Pad.Villager.transform.position, place) < 2
                && Vector3.Distance(world.Pad.Villager.transform.position, player.transform.position) < 2.5f;
            // Upright the picture is narrow: a player walks towards a place beside it until it is in view, then clicks it.
            bool IsInView() => new Rect(0, 0, Screen.width, Screen.height).Contains(At());
            if (!IsInView())
            {
                Log($"   {place} is outside the picture: the player walks towards it until it is in view");
                yield return Travel(world, player, place, () => IsInView() && !VillageInteractionUI.PointerOverUI(At()));
                yield return Wait(1.5f);
            }
            string clicked = Hit();
            var at = At();
            yield return Click(at);
            var was = player.transform.position;
            float still = 0;
            bool isTold = false;
            for (float end = Time.time + 15; Vector3.Distance(player.transform.position, place) >= 0.5f && Time.time < end;)
            {
                yield return null;
                still = Vector3.Distance(was, player.transform.position) < 0.01f ? still + Time.deltaTime : 0;
                was = player.transform.position;
                if (still > 3 && !isTold)
                {
                    isTold = true;
                    ReportStall(world, player, at, place);
                }
            }
            Require(IsWithSomebody() || Vector3.Distance(player.transform.position, place) < 0.5f,
                $"the player walks to {place} and is at {player.transform.position}" + (world.Pad.IsOpen ? $" with the pad open for {world.Pad.Villager.name}" : "") + (clicked == null ? "" : $", the click hit {clicked}"));
            RequireOnGround(player.transform);
            yield return Wait(1);
        }

        /// <summary>What can be seen when the player stands still after a click. It only writes it down.</summary>
        internal static void ReportStall(AIWorld world, VillageInteractionUI player, Vector2 clicked, Vector3 place)
        {
            var agent = player.GetComponent<UnityEngine.AI.NavMeshAgent>();
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            UnityEngine.EventSystems.EventSystem.current.RaycastAll(
                new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = clicked }, hits);
            var ray = world.View.ScreenPointToRay(clicked);
            string hit = Physics.Raycast(ray, out var under, world.View.farClipPlane, 1, QueryTriggerInteraction.Ignore)
                ? $"{under.collider.name} at {under.point}" : "nothing";
            Log($"   STALL: the click at {clicked} is now on {hit}; the way ends at {agent.destination}");
            Log($"   STALL: at {player.transform.position} going to {place}; on the walking map {agent.isOnNavMesh}, path {agent.hasPath} "
                + $"{agent.pathStatus}, stopped {agent.isStopped}, left {(agent.isOnNavMesh ? agent.remainingDistance : -1):0.00}, speed {agent.velocity.magnitude:0.00}; "
                + $"pad open {world.Pad.IsOpen}; under the click: {string.Join(", ", hits.Select(hit => hit.gameObject.name))}");
        }

        /// <summary>A longer way, in as many clicks as it takes: always the furthest free place of the way that can be seen.</summary>
        public static IEnumerator Travel(AIWorld world, VillageInteractionUI player, Vector3 place, Func<bool> isThere)
        {
            var path = new UnityEngine.AI.NavMeshPath();
            // The last click that moved nobody: a slope or a roof in front of the way. Then a nearer place is tried, as a player would.
            int clicks = 0, limit = int.MaxValue;
            var seen = player.transform.position;
            float movedAt = Time.time, toldAt = 0;
            for (float end = Time.time + 60; !isThere() && Time.time < end;)
            {
                if (Vector3.Distance(seen, player.transform.position) > 0.1f)
                    (seen, movedAt) = (player.transform.position, Time.time);
                else if (Time.time - movedAt > 3 && Time.time - toldAt > 3)
                {
                    toldAt = Time.time;
                    Log($"   STALL: nobody has moved for {Time.time - movedAt:0.0} s on the way to {place}");
                    ReportStall(world, player, world.View.WorldToScreenPoint(place), place);
                }
                UnityEngine.AI.NavMesh.SamplePosition(player.transform.position, out var from, 2, UnityEngine.AI.NavMesh.AllAreas);
                UnityEngine.AI.NavMesh.SamplePosition(place, out var to, 2, UnityEngine.AI.NavMesh.AllAreas);
                Require(from.hit && to.hit && UnityEngine.AI.NavMesh.CalculatePath(from.position, to.position, UnityEngine.AI.NavMesh.AllAreas, path)
                    && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete, $"there is a way to {place}");
                var points = new List<Vector3>();
                for (int i = 1; i < path.corners.Length; i++)
                    for (float t = 0; t < 1; t += 0.5f / Mathf.Max(0.5f, Vector3.Distance(path.corners[i - 1], path.corners[i])))
                        points.Add(Vector3.Lerp(path.corners[i - 1], path.corners[i], t));
                points.Add(to.position);
                bool IsFree(Vector3 point) => world.View.WorldToViewportPoint(point) is { x: > 0.04f and < 0.96f, y: > 0.12f and < 0.92f }
                    && !VillageInteractionUI.PointerOverUI(world.View.WorldToScreenPoint(point));
                int next = points.FindLastIndex(Mathf.Min(points.Count - 1, Mathf.Max(0, limit)), IsFree);
                limit = int.MaxValue;
                if (next < 0)
                {
                    yield return Wait(0.5f);
                    continue;
                }
                clicks++;
                yield return Click(world.View.WorldToScreenPoint(points[next]));
                var last = player.transform.position;
                var before = last;
                for (float still = 0; still < 0.6f && !isThere() && Vector3.Distance(player.transform.position, points[next]) > 0.4f;)
                {
                    yield return null;
                    still = Vector3.Distance(last, player.transform.position) < 0.01f ? still + Time.deltaTime : 0;
                    last = player.transform.position;
                }
                if (Vector3.Distance(before, player.transform.position) < 0.05f && !isThere())
                {
                    Log($"   a click at {points[next]} moved nobody");
                    limit = next - 1;
                }
            }
            Require(isThere(), $"the player goes to {place} with {clicks} clicks and is at {player.transform.position}");
            RequireOnGround(player.transform);
            yield return Wait(0.5f);
        }

        public static IEnumerator OpenPad(AIWorld world, VillageInteractionUI player, string name)
        {
            // The last click of the way may have hit the villager. Then the pad is open already.
            if (world.Pad.IsOpen && world.Pad.Villager.Brain.Profile.Name == name)
            {
                Log($"   the pad is already open for {name}");
                yield break;
            }
            Button Label() => player.GetComponentsInChildren<Button>().FirstOrDefault(button => button.name == name);
            yield return Until(() => Label(), 10, $"{name}'s name label appears");
            yield return Click(Centre(Label()));
            Require(world.Pad.IsOpen, $"the pad opens for {name}");
        }

        public static void RequireLine(VillagerMind villager, SpeechEvent moment, string concept)
        {
            var lines = AIData.LoadLines().Find(villager.Brain.Profile.Id, concept, moment);
            Require(villager.Bubble.IsVisible && lines.Any(line => line.Arabic == villager.Bubble.Line.Arabic),
                $"{villager.Brain.Profile.Name} says: {villager.Bubble.Line?.English}");
        }

        public static IEnumerator DrawSun()
        {
            yield return Draw(t => new Vector2(0.5f + 0.3f * Mathf.Cos(t * 2 * Mathf.PI),
                0.5f + 0.3f * Mathf.Sin(t * 2 * Mathf.PI)));
            yield return Draw(_ => new Vector2(0.5f, 0.5f));
        }

        public static IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        /// <param name="with">Another key that is held, too.</param>
        public static IEnumerator PressCtrl(Key key, Key with = Key.LeftCtrl)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftCtrl, with));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftCtrl, with, key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        public static void RequireOnGround(Transform who) =>
            Require(who.position.y < (IsOn("Rug Display", who.position, out float top) || IsOn("Oasis Water and Stone Bank", who.position, out top) ? top
                : IsOn("Walkable Stone Entrance", who.position, out top) ? top + 0.1f : IsInLibrary(who.position, out top) ? top : IsOnDuneOrQuay(who.position, out top) ? top : 0.2f), $"{who.name} stands on the ground, at {who.position.y:0.00} m");

        /// <summary>
        /// The dunes are hills of sand that one walks over. On one, the feet are on the sand. At its cut edge the ground to walk
        /// on reaches a little beyond the sand, so the sand just beside the feet counts too. The fishing quay has a floor of planks.
        /// </summary>
        private static bool IsOnDuneOrQuay(Vector3 place, out float top)
        {
            top = 0;
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            foreach (var hit in Physics.RaycastAll(new Vector3(place.x + 0.4f * x, 10, place.z + 0.4f * z), Vector3.down, 12))
            {
                if (hit.collider.GetComponent<MeshFilter>() is { } sand && sand && AssetDatabase.GetAssetPath(sand.sharedMesh).Contains("sand_dune"))
                    top = Mathf.Max(top, hit.point.y + 0.15f);
                if (hit.collider.name == "Walkable planks")
                    top = Mathf.Max(top, hit.point.y + 0.05f);
            }
            return top > 0;
        }

        /// <summary>A little above the ground to walk on right here.</summary>
        private static bool NavMeshFloor(Vector3 place, out float top)
        {
            bool isThere = UnityEngine.AI.NavMesh.SamplePosition(place, out var floor, 0.3f, UnityEngine.AI.NavMesh.AllAreas);
            top = floor.position.y + 0.1f;
            return isThere;
        }

        /// <summary>The library's floor is raised. Its height is where the runner lies, and its walls are those of the reading room.</summary>
        private static bool IsInLibrary(Vector3 place, out float top)
        {
            top = 0;
            if (GameObject.Find("Library Runner") is not { } runner || !runner.TryGetComponent<Renderer>(out var cloth))
            {
                // The rebuilt village has its own runner. The floor of the hall is the same.
                if (!NavMeshFloor(place, out top) || GameObject.Find("Great Library Hall") is not { } hall || !hall.TryGetComponent<Renderer>(out var walls))
                    return false;
                return walls.bounds.Contains(new Vector3(place.x, walls.bounds.center.y, place.z));
            }
            var room = cloth.bounds;
            foreach (var part in runner.transform.parent.GetComponentsInChildren<Renderer>())
                room.Encapsulate(part.bounds);
            top = cloth.bounds.max.y + 0.1f;
            return room.Contains(new Vector3(place.x, room.center.y, place.z));
        }

        /// <summary>
        /// One can walk over the pile of rugs beside the well and along the stone bank of the water, but nobody may be higher than their top.
        /// The library has a raised stone floor, and the walking surface lies a little above it. Everywhere else 0.2 m is too high.
        /// </summary>
        private static bool IsOn(string name, Vector3 place, out float top)
        {
            var pile = GameObject.Find(name) is { } rugs ? rugs.GetComponent<Renderer>() : null;
            top = pile ? pile.bounds.max.y : 0;
            return pile && pile.bounds.Contains(new Vector3(place.x, pile.bounds.center.y, place.z));
        }

        public static float AngleTo(VillagerMind from, VillagerMind to) =>
            Vector3.Angle(from.Facing, Vector3.ProjectOnPlane(to.transform.position - from.transform.position, Vector3.up));

        public static Vector2 Wave(float t) => new(0.15f + 0.7f * t, 0.5f + 0.1f * Mathf.Sin(t * Mathf.PI * 6));

        public static Func<float, Vector2>[] ThreeBars => new[] { 0.3f, 0.5f, 0.7f }
            .Select(x => (Func<float, Vector2>)(t => new Vector2(x, 0.2f + 0.6f * t))).ToArray();

        public static IEnumerator Draw(Func<float, Vector2> path, RectTransform paper = null)
        {
            const int steps = 50;
            paper = paper ? paper : AIWorld.Instance.Pad.Paper;
            var corners = new Vector3[4];
            paper.GetWorldCorners(corners);
            Vector2 At(float t)
            {
                var point = path(t);
                return new Vector2(Mathf.Lerp(corners[0].x, corners[2].x, point.x),
                    Mathf.Lerp(corners[0].y, corners[2].y, point.y));
            }

            yield return Move(At(0), false);
            for (int i = 0; i <= steps; i++)
                yield return Move(At((float)i / steps), true);
            yield return Move(At(1), false);
            yield return null;
        }

        public static IEnumerator Tap(Vector2 at)
        {
            InputSystem.QueueStateEvent(touchscreen, new TouchState { touchId = 1, position = at, phase = UnityEngine.InputSystem.TouchPhase.Began });
            yield return null;
            InputSystem.QueueStateEvent(touchscreen, new TouchState { touchId = 1, position = at, phase = UnityEngine.InputSystem.TouchPhase.Ended });
            yield return null;
            yield return null;
        }

        public static IEnumerator TouchDraw(Func<float, Vector2> path)
        {
            var corners = new Vector3[4];
            AIWorld.Instance.Pad.Paper.GetWorldCorners(corners);
            Vector2 At(float t)
            {
                var point = path(t);
                return new Vector2(Mathf.Lerp(corners[0].x, corners[2].x, point.x), Mathf.Lerp(corners[0].y, corners[2].y, point.y));
            }
            InputSystem.QueueStateEvent(touchscreen, new TouchState { touchId = 1, position = At(0), phase = UnityEngine.InputSystem.TouchPhase.Began });
            yield return null;
            for (int i = 1; i <= 50; i++)
            {
                InputSystem.QueueStateEvent(touchscreen, new TouchState { touchId = 1, position = At(i / 50f), phase = UnityEngine.InputSystem.TouchPhase.Moved });
                yield return null;
            }
            InputSystem.QueueStateEvent(touchscreen, new TouchState { touchId = 1, position = At(1), phase = UnityEngine.InputSystem.TouchPhase.Ended });
            yield return null;
            yield return null;
        }

        public static IEnumerator Click(Vector2 at)
        {
            yield return Move(at, false);
            yield return Move(at, true);
            yield return Move(at, false);
            yield return null;
        }

        public static IEnumerator Point(Vector2 at)
        {
            yield return Move(at, false);
            yield return null;
        }

        /// <summary>Two clicks in quick succession, which make the player run.</summary>
        public static IEnumerator DoubleClick(Vector2 at)
        {
            for (int i = 0; i < 2; i++)
            {
                yield return Move(at, true);
                yield return Move(at, false);
            }
        }

        /// <summary>Turns the camera the way the player does, with the right mouse button.</summary>
        public static IEnumerator DragRight(Vector2 from, Vector2 by)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = from }.WithButton(MouseButton.Right));
            yield return null;
            InputSystem.QueueStateEvent(mouse,
                new MouseState { position = from + by, delta = by }.WithButton(MouseButton.Right));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = from + by });
            yield return null;
        }

        public static IEnumerator Scroll(Vector2 at, float amount)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at, scroll = new Vector2(0, amount) });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return null;
        }

        private static IEnumerator Move(Vector2 at, bool pressed)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left, pressed));
            yield return null;
        }

        public static IEnumerator Wait(float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end;)
                yield return null;
        }

        public static IEnumerator Until(Func<bool> condition, float seconds, string what)
        {
            for (float end = Time.time + seconds; !condition() && Time.time < end;)
                yield return null;
            Require(condition(), what);
        }

        public static Vector2 Centre(Component control)
        {
            var corners = new Vector3[4];
            ((RectTransform)control.transform).GetWorldCorners(corners);
            return (corners[0] + corners[2]) / 2;
        }

        public static bool Near(double value, double expected) => Math.Abs(value - expected) < 0.006;

        /// <summary>A place on the screen of 1600 by 900 the checks were written for, on the screen there is.</summary>
        public static Vector2 At(float x, float y) => new(x / 1600 * Screen.width, y / 900 * Screen.height);

        /// <summary>Upright only: the phone is turned sideways, looked at, and held upright again.</summary>
        public static IEnumerator Turned(string name)
        {
            if (Upright is not { } size)
                yield break;
            foreach (bool sideways in new[] { true, false })
            {
                var (width, height) = sideways ? (size.y, size.x) : (size.x, size.y);
                Portrait.Forced = !sideways;
                PlayModeWindow.SetCustomRenderingResolution((uint)width, (uint)height, "Thoth AI check");
                yield return Until(() => Screen.width == width && Screen.height == height, 5, $"the screen is {width} by {height}");
                yield return Wait(2);
                yield return Capture(name + (sideways ? "-sideways" : "-upright-again"));
            }
        }

        /// <summary>A picture of the game with its panels. Batch mode has no Game view to copy from.</summary>
        public static IEnumerator Capture(string name, int width = 1600, int height = 900)
        {
            if (Upright != null)
                (width, height) = (Screen.width, Screen.height);
            yield return null;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                yield break;
            var camera = AIWorld.Instance.View;
            var target = new RenderTexture(width, height, 24);
            var overlays = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(canvas => canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay).ToList();
            camera.targetTexture = target;
            // In the museum this camera sees nothing, and the pages would be missing in the picture, too.
            int seen = camera.cullingMask;
            if (seen == 0)
                camera.cullingMask = ~0;
            foreach (var canvas in overlays)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                // The highest layer must stay behind the near plane of the camera, or it is missing in the picture.
                canvas.planeDistance = 1 - canvas.sortingOrder * 0.008f;
            }
            Canvas.ForceUpdateCanvases();
            if (width != 1600)
            {
                // The bar arranges itself for the width of the canvas at the end of a frame.
                yield return null;
                Canvas.ForceUpdateCanvases();
            }
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            File.WriteAllBytes($"Logs/{Name}-{name}.png", image.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            camera.cullingMask = seen;
            foreach (var canvas in overlays)
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.ForceUpdateCanvases();
            yield return null;
        }

        public static void Require(bool condition, string what)
        {
            if (!condition)
                throw new InvalidOperationException("Expected: " + what);
            Log("ok: " + what);
        }

        public static void Log(string line)
        {
            Debug.Log("[Check] " + line);
            File.AppendAllText(Report, line + "\n");
        }
    }
}
