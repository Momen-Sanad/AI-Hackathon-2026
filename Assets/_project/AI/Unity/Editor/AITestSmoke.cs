using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EgyptianVillage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Plays AITest by itself with a virtual mouse: it opens the pad, draws, presses the buttons and teaches Meryt.
    /// EditMode tests cannot see Assembly-CSharp, so this covers the Unity side. Run it in batch mode, without
    /// -nographics and without -quit: -executeMethod Thoth.AI.Game.Editor.AITestSmoke.Run.
    /// Results go to Logs/aitest-smoke.txt and Logs/aitest-*.png.
    /// </summary>
    [InitializeOnLoad]
    public static class AITestSmoke
    {
        private const string Running = "ThothAI.Smoke";
        private const string SavedDictionary = "ThothAI.Smoke.Dictionary";
        private const string Report = "Logs/aitest-smoke.txt";
        private static readonly Stack<IEnumerator> Steps = new();
        private static readonly List<string> Errors = new();
        private static int lastFrame;
        private static float startedAt;
        private static Mouse mouse;
        private static Keyboard keyboard;

        private static string DictionaryPath =>
            Path.Combine(Application.persistentDataPath, "village-dictionary.json");

        static AITestSmoke()
        {
            // Entering Play mode reloads scripts, so the run continues from here.
            if (SessionState.GetBool(Running, false))
                EditorApplication.update += Step;
        }

        public static void Run()
        {
            Directory.CreateDirectory("Logs");
            File.WriteAllText(Report, "");
            // The lesson writes to the player's real dictionary file, so put that back afterwards.
            SessionState.SetString(SavedDictionary,
                File.Exists(DictionaryPath) ? Convert.ToBase64String(File.ReadAllBytes(DictionaryPath)) : "");
            File.Delete(DictionaryPath);
            EditorSceneManager.OpenScene(AITestMenu.ScenePath);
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
                Application.logMessageReceived += (text, _, type) =>
                {
                    if (type is LogType.Error or LogType.Exception or LogType.Assert)
                        Errors.Add(text);
                };
                Steps.Push(Check());
            }

            try
            {
                if (Time.realtimeSinceStartup - startedAt > 400)
                    throw new TimeoutException("The check took too long.");
                if (!Steps.Peek().MoveNext())
                    Steps.Pop();
                else if (Steps.Peek().Current is IEnumerator inner)
                    Steps.Push(inner);
                if (Steps.Count > 0)
                    return;
                Require(Errors.Count == 0, "no errors in the console" + string.Concat(Errors.Select(text => "\n  " + text)));
                Log("PASSED");
                Finish(0);
            }
            catch (Exception exception)
            {
                Log("FAILED " + exception);
                Finish(1);
            }
        }

        private static void Finish(int result)
        {
            EditorApplication.update -= Step;
            SessionState.SetBool(Running, false);
            string saved = SessionState.GetString(SavedDictionary, "");
            if (saved.Length > 0)
                File.WriteAllBytes(DictionaryPath, Convert.FromBase64String(saved));
            else
                File.Delete(DictionaryPath);
            if (Application.isBatchMode)
                EditorApplication.Exit(result);
            else
                EditorApplication.ExitPlaymode();
        }

        private static IEnumerator Check()
        {
            // A copy, so the project's input settings stay as they are. Batch mode never has focus.
            var settings = UnityEngine.Object.Instantiate(InputSystem.settings);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            mouse = InputSystem.AddDevice<Mouse>("Test Mouse");
            mouse.MakeCurrent();
            keyboard = InputSystem.AddDevice<Keyboard>("Test Keyboard");
            keyboard.MakeCurrent();

            var world = AIWorld.Instance;
            var meryt = world.Minds.First(mind => mind.Brain.Profile.Id == "meryt");
            var amennakht = world.Minds.First(mind => mind.Brain.Profile.Id == "amennakht");
            var player = UnityEngine.Object.FindFirstObjectByType<VillageInteractionUI>();
            var agent = player.GetComponent<NavMeshAgent>();
            Require(world && meryt && player, "the world, Meryt and the player are in the scene");
            Require(agent.isOnNavMesh && meryt.GetComponent<NavMeshAgent>().isOnNavMesh, "both stand on the NavMesh");

            // Click-to-walk works with the panels of this module in the scene.
            var start = player.transform.position;
            var destination = new Vector3(-0.8f, 0, -0.7f);
            yield return Click(world.View.WorldToScreenPoint(destination));
            yield return Until(() => Vector3.Distance(player.transform.position, destination) < 0.5f, 15,
                "the player walks to Meryt");
            yield return Wait(1);

            var label = player.GetComponentsInChildren<Button>().FirstOrDefault(button => button.name == "Meryt");
            Require(label, "Meryt's name label appears");
            yield return Capture("1-village");
            yield return Click(Centre((RectTransform)label.transform));
            Require(world.Pad.IsOpen, "clicking her name opens the pad");
            Require(meryt.Brain.Now.State == MindState.Listening, "she listens");

            // The pad must hold the player in place.
            yield return Click(new Vector2(Screen.width * 0.6f, Screen.height * 0.92f));
            yield return Wait(0.5f);
            Require(agent.velocity.magnitude < 0.1f && !agent.hasPath, "clicking beside the pad does not walk");

            // Lesson 1: she guesses from what is nearby and asks.
            yield return Draw(Wave);
            Require(world.Pad.Source.Strokes.Count == 1, "one stroke on the pad");
            yield return Capture("2-drawing");
            yield return Click(Centre(world.Pad.SpeakButton));
            yield return Until(() => meryt.Brain.Now.State == MindState.AwaitingConfirm, 10, "she makes a guess");
            Require(meryt.Brain.Now.Guess == "water" && !meryt.Brain.Now.IsConfident,
                "first she asks: " + string.Join(", ", meryt.Brain.Now.Beliefs));
            yield return Wait(0.6f);
            Require(Near(meryt.Overlay.Shown("water"), 0.24), "the water bar shows 24%");
            RequireLine(meryt, SpeechEvent.Asking, "water");
            yield return Capture("3-asking");
            yield return Click(Centre(world.Pad.YesButton));
            Require(meryt.Brain.Now.State == MindState.Understood, "yes teaches her");
            yield return Wait(0.6f);
            Require(Near(meryt.Overlay.Shown("water"), 0.66), "the water bar grew to 66%");
            RequireLine(meryt, SpeechEvent.Understood, "water");
            yield return Capture("4-understood");
            Require(File.Exists(DictionaryPath) && File.ReadAllText(DictionaryPath).Contains("\"translation\":\"water\""),
                "the word is in the dictionary file");

            // Lesson 2: now she knows, so she walks to the well.
            var well = world.FindObject("water", meryt.transform.position).transform.position;
            float before = Vector3.Distance(meryt.transform.position, well);
            yield return Draw(Wave);
            yield return Click(Centre(world.Pad.SpeakButton));
            yield return Until(() => meryt.Brain.Now.State == MindState.AwaitingConfirm, 10, "she guesses again");
            Require(meryt.Brain.Now.IsConfident, "this time she is sure");
            Log($"ok: she went from {before:0.0} m to {Vector3.Distance(meryt.transform.position, well):0.0} m from the well");
            yield return Capture("5-knows");
            yield return Click(Centre(world.Pad.YesButton));
            yield return Wait(0.6f);
            Require(Near(meryt.Overlay.Shown("water"), 0.86), "the water bar grew to 86%");
            yield return Capture("6-gold");

            yield return CheckSpreading(world, meryt, amennakht, player);

            // Pointing beats standing nearby, and a ring with a dot needs a single click to draw.
            var sun = world.FindObject("sun", Vector3.zero);
            yield return Click(world.View.WorldToScreenPoint(sun.Middle));
            yield return DrawSun();
            Require(world.Pad.Source.Strokes.Count == 2, "a single click leaves a dot");
            yield return Capture("7-pointing");
            yield return Click(Centre(world.Pad.SpeakButton));
            yield return Until(() => meryt.Brain.Now.State == MindState.AwaitingConfirm, 10, "she guesses a second sign");
            Require(meryt.Brain.Now.GlyphId == SeedGlyphs.RingDot && meryt.Brain.Now.Guess == "sun",
                $"pointing at the sun makes {meryt.Brain.Now.GlyphId} mean {meryt.Brain.Now.Guess}");

            // Two wrong guesses confuse her.
            yield return Click(Centre(world.Pad.NoButton));
            yield return Until(() => meryt.Brain.Now.State == MindState.AwaitingConfirm, 10, "she tries another meaning");
            yield return Click(Centre(world.Pad.NoButton));
            Require(meryt.Brain.Now.State == MindState.Confused, "two wrong guesses confuse her");
            yield return Wait(0.6f);
            RequireLine(meryt, SpeechEvent.Confused, "water");
            yield return Capture("8-confused");

            // She recovers, and the transliteration of "sun" needs letters outside plain ASCII.
            yield return Click(world.View.WorldToScreenPoint(sun.Middle));
            yield return DrawSun();
            yield return Click(Centre(world.Pad.SpeakButton));
            yield return Until(() => meryt.Brain.Now.State == MindState.AwaitingConfirm, 10, "she tries again");
            Require(meryt.Brain.Now.Guess == "sun", "pointing helps: " + string.Join(", ", meryt.Brain.Now.Beliefs));
            yield return Click(Centre(world.Pad.YesButton));
            yield return Wait(0.6f);
            yield return Capture("9-sun");
            Require(File.ReadAllText(DictionaryPath).Split(new[] { "\"translation\"" }, StringSplitOptions.None).Length == 3,
                "the dictionary has two words");

            yield return Press(Key.F1);
            Require(!world.ShowMinds && !meryt.Overlay.IsVisible, "F1 hides the minds");
            yield return Press(Key.F1);
            Require(meryt.Overlay.IsVisible, "F1 shows them again");

            yield return Press(Key.Escape);
            Require(!world.Pad.IsOpen, "Escape closes the pad");
            yield return Until(() => Vector3.Distance(meryt.transform.position, new Vector3(0, 0, 0.4f)) < 0.4f, 10,
                "she walks back to her place");

            yield return CheckMutation(world, meryt, amennakht);

            yield return Press(Key.F3);
            string curve = Path.GetFullPath("Logs/learning_curve.csv");
            File.Delete(curve);
            yield return Press(Key.F4);
            yield return Until(() => File.Exists(curve) && File.ReadAllLines(curve).Length == 32, 180,
                "F4 exports the learning curve");

            yield return Press(Key.F2);
            Require(world.Minds.All(mind => mind.Brain.Lexicon.KnownGlyphs.Count == 0), "F2 makes everyone forget");
            Require(world.SpreadLastWord() != null, "nobody can teach a forgotten word");

            // The same pad on the team's dictionary sketch.
            var fallback = SpeakPad.Create(world, useDictionarySketch: true);
            fallback.Open(meryt, player);
            yield return null;
            yield return Draw(Wave, fallback.Paper);
            yield return Click(Centre(fallback.SpeakButton));
            Require(meryt.Brain.Now.GlyphId == SeedGlyphs.Wave, "the pad also works with DictionarySketch");
            fallback.Close();

            foreach (var line in AIData.LoadLines().Lines.Values.SelectMany(lines => lines))
            {
                meryt.Bubble.Say(line);
                if (meryt.Bubble.MissingLetters().Length > 0)
                    Require(false, "the font has every letter of: " + line.English);
            }
            Log("ok: the font can draw every line");
            yield return Wait(AIWorld.Instance.Tuning.Speech.BubbleSeconds + 0.2f);
            Require(!meryt.Bubble.IsVisible, "the bubble goes away by itself");

            yield return CheckBench();
        }

        /// <summary>Meryt teaches Amennakht, and the player notices the difference.</summary>
        private static IEnumerator CheckSpreading(AIWorld world, VillagerMind meryt, VillagerMind amennakht,
            VillageInteractionUI player)
        {
            var bakery = world.LookAround(new Vector3(2.0f, 0, -4.9f), amennakht.transform.position, null);
            var before = amennakht.Brain.Interpret(SeedGlyphs.Wave, bakery);
            Require(before[0].Concept == "bread", "before, Amennakht would guess: " + string.Join(", ", before));

            yield return Press(Key.F5);
            Require(world.Spreading.IsRunning && !world.Pad.IsOpen, "F5 closes the pad and sends Meryt off");
            yield return Until(() => meryt.Brain.Now.State == MindState.Teaching, 15, "Meryt reaches Amennakht");
            RequireOnGround(meryt.transform);
            float apart = Vector3.Distance(meryt.transform.position, amennakht.transform.position);
            Require(apart > 1.2f && apart < 2.4f, $"they stand {apart:0.0} m apart");
            float hers = AngleTo(meryt, amennakht), his = AngleTo(amennakht, meryt);
            Require(hers < 15 && his < 15, $"they face each other, {hers:0} and {his:0} degrees off");
            yield return Wait(0.9f);
            RequireLine(meryt, SpeechEvent.TaughtOther, "water");
            Require(Near(amennakht.Overlay.Shown("water"), 0.20), "his water bar shows 20%");
            yield return Capture("10-teaching");
            yield return Until(() => amennakht.Brain.Now.State == MindState.Learned, 10, "Amennakht learns the word");
            yield return Wait(0.9f);
            RequireLine(amennakht, SpeechEvent.LearnedFromOther, "water");
            Require(Math.Abs(amennakht.Overlay.Shown("water") - 0.52) < 0.01, "his water bar grew to 52%");
            Require(!world.Spreading.Last.Mutated, "the sign did not change");
            yield return Capture("11-learned");
            yield return Until(() => !world.Spreading.IsRunning, 10, "the lesson ends");

            // The player draws the same sign for Amennakht, who stands beside the bread.
            yield return WalkTo(world, player, new Vector3(2.0f, 0, -4.9f));
            yield return OpenPad(world, player, "Amennakht");
            yield return Draw(Wave);
            yield return Click(Centre(world.Pad.SpeakButton));
            yield return Until(() => amennakht.Brain.Now.State == MindState.AwaitingConfirm, 10, "Amennakht guesses");
            var after = amennakht.Brain.Now;
            Require(after.Guess == "water" && after.Beliefs[0].Probability > 0.45,
                "now he guesses: " + string.Join(", ", after.Beliefs));
            yield return Wait(0.6f);
            yield return Capture("12-amennakht");
            yield return Click(Centre(world.Pad.YesButton));
            yield return Wait(0.6f);
            RequireLine(amennakht, SpeechEvent.Understood, "water");
            yield return Press(Key.Escape);

            yield return WalkTo(world, player, new Vector3(-0.8f, 0, -0.7f));
            yield return OpenPad(world, player, "Meryt");
        }

        private static void RequireOnGround(Transform who) =>
            Require(who.position.y < 0.2f, $"{who.name} stands on the ground, at {who.position.y:0.00} m");

        private static float AngleTo(VillagerMind from, VillagerMind to) =>
            Vector3.Angle(from.transform.forward, Vector3.ProjectOnPlane(to.transform.position - from.transform.position, Vector3.up));

        private static IEnumerator CheckMutation(AIWorld world, VillagerMind meryt, VillagerMind amennakht)
        {
            string json = Resources.Load<TextAsset>("ThothAI/tuning").text;
            world.Spreading.Transmission = new Transmission(Tuning.Parse(
                json.Replace("\"mutationProbability\": 0.05", "\"mutationProbability\": 1")).Transmission);
            Require(world.Spreading.Begin(meryt, "water") == null, "Meryt sets off again");
            yield return Until(() => amennakht.Brain.Now.State == MindState.Learned, 20, "Amennakht learns again");
            Require(world.Spreading.Last.Mutated, "a forced mutation gives him " + world.Spreading.Last.LearnedGlyph);
            yield return Wait(0.9f);
            yield return Capture("13-mutation");
            yield return Until(() => !world.Spreading.IsRunning, 10, "that lesson ends too");
        }

        private static IEnumerator WalkTo(AIWorld world, VillageInteractionUI player, Vector3 place)
        {
            yield return Click(world.View.WorldToScreenPoint(place));
            yield return Until(() => Vector3.Distance(player.transform.position, place) < 0.5f, 15, $"the player walks to {place}");
            RequireOnGround(player.transform);
            yield return Wait(1);
        }

        private static IEnumerator OpenPad(AIWorld world, VillageInteractionUI player, string name)
        {
            Button Label() => player.GetComponentsInChildren<Button>().FirstOrDefault(button => button.name == name);
            yield return Until(() => Label(), 10, $"{name}'s name label appears");
            yield return Click(Centre(Label()));
            Require(world.Pad.IsOpen, $"the pad opens for {name}");
        }

        private static void RequireLine(VillagerMind villager, SpeechEvent moment, string concept)
        {
            var lines = AIData.LoadLines().Find(villager.Brain.Profile.Id, concept, moment);
            Require(villager.Bubble.IsVisible && lines.Any(line => line.Arabic == villager.Bubble.Line.Arabic),
                $"{villager.Brain.Profile.Name} says: {villager.Bubble.Line?.English}");
        }

        private static IEnumerator DrawSun()
        {
            yield return Draw(t => new Vector2(0.5f + 0.3f * Mathf.Cos(t * 2 * Mathf.PI),
                0.5f + 0.3f * Mathf.Sin(t * 2 * Mathf.PI)));
            yield return Draw(_ => new Vector2(0.5f, 0.5f));
        }

        private static IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        private static IEnumerator CheckBench()
        {
            var bench = UnityEngine.Object.FindFirstObjectByType<RecognizerBench>();
            bench.IsOpen = true;
            yield return null;
            yield return Draw(Wave, (RectTransform)bench.DrawingPaper.transform);
            Require(bench.Verdict.Contains(SeedGlyphs.Wave), "the bench still recognises a wave: " + bench.Verdict);
            bench.IsOpen = false;
        }

        private static Vector2 Wave(float t) => new(0.15f + 0.7f * t, 0.5f + 0.1f * Mathf.Sin(t * Mathf.PI * 6));

        private static IEnumerator Draw(Func<float, Vector2> path, RectTransform paper = null)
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

        private static IEnumerator Click(Vector2 at)
        {
            yield return Move(at, false);
            yield return Move(at, true);
            yield return Move(at, false);
            yield return null;
        }

        private static IEnumerator Move(Vector2 at, bool pressed)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left, pressed));
            yield return null;
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float end = Time.time + seconds; Time.time < end;)
                yield return null;
        }

        private static IEnumerator Until(Func<bool> condition, float seconds, string what)
        {
            for (float end = Time.time + seconds; !condition() && Time.time < end;)
                yield return null;
            Require(condition(), what);
        }

        private static Vector2 Centre(Component control)
        {
            var corners = new Vector3[4];
            ((RectTransform)control.transform).GetWorldCorners(corners);
            return (corners[0] + corners[2]) / 2;
        }

        private static bool Near(double value, double expected) => Math.Abs(value - expected) < 0.006;

        /// <summary>A picture of the game with its panels. Batch mode has no Game view to copy from.</summary>
        private static IEnumerator Capture(string name)
        {
            yield return null;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                yield break;
            var camera = AIWorld.Instance.View;
            var target = new RenderTexture(1600, 900, 24);
            var overlays = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(canvas => canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay).ToList();
            camera.targetTexture = target;
            foreach (var canvas in overlays)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1 - canvas.sortingOrder * 0.01f;
            }
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            File.WriteAllBytes($"Logs/aitest-{name}.png", image.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            foreach (var canvas in overlays)
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.ForceUpdateCanvases();
            yield return null;
        }

        private static void Require(bool condition, string what)
        {
            if (!condition)
                throw new InvalidOperationException("Expected: " + what);
            Log("ok: " + what);
        }

        private static void Log(string line)
        {
            Debug.Log("[AITest] " + line);
            File.AppendAllText(Report, line + "\n");
        }
    }
}
