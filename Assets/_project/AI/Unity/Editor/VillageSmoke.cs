using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EgyptianVillage;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Thoth.AI.Game.Editor.PlayModeCheck;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Plays the demo in the village with a virtual mouse, and checks that the rest of the game still works: walking,
    /// the camera, buildings that fade, the other villagers, the dictionary and the HUD.
    /// Run it with -executeMethod Thoth.AI.Game.Editor.VillageSmoke.Run, see <see cref="PlayModeCheck"/>.
    /// </summary>
    public static class VillageSmoke
    {
        private static readonly Vector3 BesideMeryt = new(1.0f, 0, -2.8f);
        private static readonly Vector3 BesideAmennakht = new(4.5f, 0, 0.6f);

        /// <summary>The word that Amennakht taught the player.</summary>
        private static string learned;

        public static void Run() => Begin("village", VillageMenu.ScenePath);

        public static IEnumerator Check()
        {
            var world = AIWorld.Instance;
            var meryt = world.Minds.First(mind => mind.Brain.Profile.Id == "meryt");
            var amennakht = world.Minds.First(mind => mind.Brain.Profile.Id == "amennakht");
            var player = Object.FindFirstObjectByType<VillageInteractionUI>();
            Require(world.Minds.All(mind => mind.GetComponent<NavMeshAgent>().isOnNavMesh), "both villagers stand on the NavMesh");

            yield return CheckArrival(world, player);
            yield return CheckCamera(world);
            yield return CheckOtherVillager(player, world);
            yield return CheckFading(world, player);
            yield return CheckLesson(world, meryt, player);
            yield return CheckSpreading(world, meryt, amennakht, player);
            yield return CheckGaze(world, amennakht, player);
            yield return CheckDictionary();
            yield return CheckHud();
        }

        /// <summary>The player walks in through the gate and runs on.</summary>
        private static IEnumerator CheckArrival(AIWorld world, VillageInteractionUI player)
        {
            var agent = player.GetComponent<NavMeshAgent>();
            var animator = player.GetComponent<Animator>();
            float fastest = 0;

            IEnumerator Go(Vector3 place, bool run)
            {
                var at = world.View.WorldToScreenPoint(place);
                yield return run ? DoubleClick(at) : Click(at);
                yield return Until(() =>
                {
                    fastest = Mathf.Max(fastest, animator.GetFloat("Speed"));
                    return Vector3.Distance(player.transform.position, place) < 0.5f;
                }, 20, $"the player {(run ? "runs" : "walks")} to {place}");
            }

            yield return Go(new Vector3(-0.3f, 0, -13), false);
            Require(fastest > 2.5f && fastest < 3.5f, $"the player walks at {fastest:0.0} m/s");
            yield return Go(new Vector3(0, 0, -6.4f), true);
            Require(fastest > 4, $"a double click makes the player run, at {fastest:0.0} m/s");
            yield return Wait(1);
            Require(!agent.hasPath || agent.remainingDistance < 0.5f, "the player has arrived");
        }

        private static IEnumerator CheckCamera(AIWorld world)
        {
            var view = world.View;
            var middle = new Vector2(Screen.width / 2f, Screen.height * 0.7f);
            float yaw = view.transform.eulerAngles.y;
            float zoom = view.orthographicSize;
            yield return DragRight(middle, new Vector2(100, 0));
            yield return Wait(1);
            Require(Mathf.Abs(Mathf.DeltaAngle(yaw, view.transform.eulerAngles.y)) > 10,
                $"dragging turns the camera to {view.transform.eulerAngles.y:0} degrees");
            yield return DragRight(middle, new Vector2(-100, 0));
            yield return Scroll(middle, 120);
            yield return Wait(1);
            Require(view.orthographicSize < zoom - 0.2f, $"scrolling zooms from {zoom:0.0} to {view.orthographicSize:0.0}");
            yield return Scroll(middle, -120);
            yield return Wait(1);
            Require(Mathf.Abs(Mathf.DeltaAngle(yaw, view.transform.eulerAngles.y)) < 1
                && Mathf.Abs(view.orthographicSize - zoom) < 0.05f, "and back");
        }

        /// <summary>A house in front of the player turns see-through, and comes back when they walk on.</summary>
        private static IEnumerator CheckFading(AIWorld world, VillageInteractionUI player)
        {
            var occlusion = world.View.GetComponent<IsometricOcclusion>();
            var house = GameObject.Find("Southwest Mudbrick Home").GetComponent<Collider>();
            var agent = player.GetComponent<NavMeshAgent>();
            Require(!occlusion.IsFaded(house), "the house is solid");
            // A click on the ground behind the house would hit the house, so send the player there directly.
            agent.SetDestination(new Vector3(-6, 0, -3.2f));
            yield return Until(() => occlusion.IsFaded(house), 12, "the house fades in front of the player");
            yield return Wait(1);
            yield return Capture("1-fading");
            agent.SetDestination(new Vector3(0, 0, -5.5f));
            yield return Until(() => Vector3.Distance(player.transform.position, new Vector3(0, 0, -5.5f)) < 0.5f, 15,
                "the player comes back");
            yield return Until(() => !occlusion.IsFaded(house), 3, "and the house is solid again");
        }

        private static IEnumerator CheckOtherVillager(VillageInteractionUI player, AIWorld world)
        {
            yield return WalkTo(world, player, new Vector3(-1.6f, 0, -8.3f));
            yield return Click(Centre(Labelled(player, "West Lane Resident")));
            yield return Wait(0.2f);
            Require(player.transform.GetComponentsInChildren<RectTransform>().Any(item => item.name == "Parchment"),
                "the other villagers still talk");
            yield return Capture("0-other-villager");
            yield return Press(Key.Escape);
            yield return WalkTo(world, player, new Vector3(0, 0, -5.5f));
        }

        private static IEnumerator CheckLesson(AIWorld world, VillagerMind meryt, VillageInteractionUI player)
        {
            yield return WalkTo(world, player, BesideMeryt);
            var head = meryt.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
            var toPlayer = Flat(player.transform.position - meryt.transform.position);
            yield return Wait(1);
            float gaze = Vector3.Angle(Flat(head.forward), toPlayer);
            Require(gaze < 15, $"she looks at the player who came near, {gaze:0} degrees off");
            yield return Capture("2-arriving");
            yield return OpenPad(world, player, "Meryt");
            yield return Say(world, meryt, "water", 0.24, sure: false);
            RequireLine(meryt, SpeechEvent.Asking, "water");
            RequireOnScreen(world, meryt);
            yield return Capture("3-asking");
            yield return Click(Centre(world.Pad.YesButton));
            yield return Wait(0.6f);
            Require(Near(meryt.Overlay.Shown("water"), 0.66), "the water bar grew to 66%");
            RequireLine(meryt, SpeechEvent.Understood, "water");
            yield return Capture("4-understood");
            Require(File.ReadAllText(DictionaryPath).Contains("\"translation\":\"water\""), "the word is in the dictionary file");

            yield return Say(world, meryt, "water", 0.66, sure: true);
            yield return Click(Centre(world.Pad.YesButton));
            yield return Wait(0.6f);
            Require(Near(meryt.Overlay.Shown("water"), 0.86), "the water bar grew to 86%");

            // Every other word has something to point at.
            foreach (string word in new[] { "bread", "sun", "hungry", "many" })
            {
                var thing = world.FindObject(word, meryt.transform.position);
                Vector2 at = world.View.WorldToScreenPoint(thing.Middle);
                Require(at.x > Screen.width * 0.36f && at.x < Screen.width && at.y > 0 && at.y < Screen.height,
                    $"{thing.name} is in view beside the pad, at {at.x / Screen.width:0.00}, {at.y / Screen.height:0.00}");
                Require(Vector3.Distance(thing.transform.position, meryt.transform.position) > 3.5f,
                    "and far enough not to change her first guess");
            }

            // The other way round: she teaches the player a word.
            yield return PlayerLessonCheck.OneMistake(world, meryt, "sun", "bread", "10");
            yield return Wait(0.5f);
            RequireOnScreen(world, meryt);
            yield return PlayerLessonCheck.Finish(world, meryt);
        }

        private static IEnumerator CheckSpreading(AIWorld world, VillagerMind meryt, VillagerMind amennakht,
            VillageInteractionUI player)
        {
            var around = world.LookAround(BesideAmennakht, amennakht.transform.position, null);
            double before = Chance(amennakht.Brain.Interpret(SeedGlyphs.Wave, around), "water");
            var home = meryt.transform.position;

            var walk = new MotionWatch(meryt);
            yield return Press(Key.F5);
            Require(world.Spreading.IsRunning && !world.Pad.IsOpen, "F5 closes the pad and sends Meryt off");
            for (float end = Time.time + 2; Time.time < end;)
            {
                walk.Look();
                yield return null;
            }
            yield return Capture("5-walking");
            yield return Until(() =>
            {
                walk.Look();
                return meryt.Brain.Now.State == MindState.Teaching;
            }, 20, "Meryt reaches Amennakht");
            walk.RequireWalk();
            float apart = Flat(meryt.transform.position - amennakht.transform.position).magnitude;
            Require(apart > 1.2f && apart < 2.2f, $"they stand {apart:0.0} m apart");
            float hers = AngleTo(meryt, amennakht), his = AngleTo(amennakht, meryt);
            Require(hers < 15 && his < 15, $"they face each other, {hers:0} and {his:0} degrees off");
            yield return Wait(0.9f);
            RequireLine(meryt, SpeechEvent.TaughtOther, "water");
            // The player is still south of the well, where the panels used to leave the screen.
            RequireOnScreen(world, meryt);
            RequireOnScreen(world, amennakht);
            yield return Capture("5-teaching");
            yield return Until(() => amennakht.Brain.Now.State == MindState.Learned, 10, "Amennakht learns the word");
            yield return Wait(0.9f);
            RequireLine(amennakht, SpeechEvent.LearnedFromOther, "water");
            Require(Mathf.Abs((float)amennakht.Overlay.Shown("water") - 0.52f) < 0.01f, "his water bar grew from 20% to 52%");
            RequireOnScreen(world, amennakht);
            yield return Capture("6-learned");
            yield return Until(() => !world.Spreading.IsRunning, 10, "the lesson ends");

            yield return WalkTo(world, player, BesideAmennakht);
            yield return OpenPad(world, player, "Amennakht");
            yield return Say(world, amennakht, "water", 0, sure: false);
            double after = Chance(amennakht.Brain.Now.Beliefs, "water");
            Require(after > 0.45 && after > before + 0.2, $"his guess \"water\" went from {before:0.00} to {after:0.00}");
            RequireOnScreen(world, amennakht);
            yield return Capture("7-amennakht");
            yield return Click(Centre(world.Pad.YesButton));
            yield return Wait(0.6f);
            RequireLine(amennakht, SpeechEvent.Understood, "water");

            // From here the pad covers the well and the sun, so the camera has to move for his lesson.
            yield return PlayerLessonCheck.Begin(world, amennakht);
            string word = amennakht.Teacher.Now.Concept.Id;
            RequireLine(amennakht, SpeechEvent.TeachPlayer, word);
            yield return PlayerLessonCheck.Ready(amennakht.Teacher);
            RequireOnScreen(world, amennakht);
            yield return Capture("11-question");
            yield return PlayerLessonCheck.Answer(world, amennakht, word);
            Require(amennakht.Teacher.Now.State == LessonState.Correct, $"the player knows {word} at once");
            RequireLine(amennakht, SpeechEvent.PlayerCorrect, word);
            learned = word;
            yield return Wait(1);
            yield return Capture("11-correct");
            yield return Press(Key.Escape);
            Require(!world.Pad.IsOpen && amennakht.Teacher.Now.State == LessonState.Idle, "Escape ends the lesson");
            yield return Wait(2.5f);
            yield return Until(() => Flat(meryt.transform.position - home).magnitude < 0.3f, 10, "Meryt is back at the well");
        }

        /// <summary>A villager follows a player who passes in front of them with the head, and stands as before.</summary>
        private static IEnumerator CheckGaze(AIWorld world, VillagerMind amennakht, VillageInteractionUI player)
        {
            yield return WalkTo(world, player, new Vector3(5.6f, 0, -0.3f));
            yield return Wait(1);
            var toPlayer = Flat(player.transform.position - amennakht.transform.position);
            var head = amennakht.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
            float body = Vector3.Angle(amennakht.Facing, toPlayer), gaze = Vector3.Angle(Flat(head.forward), toPlayer);
            Require(body > 20 && gaze < 15, $"Amennakht's head follows the player, {gaze:0} degrees off, his body {body:0}");
        }

        /// <summary>Rana's dictionary shows the word, and a drawing can still be added by hand.</summary>
        private static IEnumerator CheckDictionary()
        {
            var book = Object.FindFirstObjectByType<DictionaryController>();
            yield return Click(Centre(book));
            Require(DictionaryController.IsAnyOpen, "the dictionary opens");
            yield return Wait(0.5f);
            int Entries() => Object.FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None).Length;
            var words = Object.FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None).Select(field => field.text).ToList();
            Require(words.Contains("water") && words.Contains("sun") && words.Contains(learned) && words.Count == 3,
                "it has the words " + string.Join(", ", words));
            yield return Capture("8-dictionary");

            Button Find(string name) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(item => item.name == name);
            yield return Click(Centre(Find("Draw")));
            yield return Draw(Wave, (RectTransform)Object.FindFirstObjectByType<DictionarySketch>().transform);
            yield return Click(Centre(Find("Save")));
            yield return Wait(0.5f);
            Require(Entries() == 4, "a drawing made in the dictionary is saved");
            yield return Press(Key.Escape);
            Require(!DictionaryController.IsAnyOpen, "Escape closes it");
        }

        private static IEnumerator CheckHud()
        {
            var clock = Object.FindFirstObjectByType<DayTimeHudController>();
            var meters = Object.FindFirstObjectByType<ResourceMetersController>();
            float time = clock.NormalizedDayProgress;
            yield return Press(Key.T);
            Require(clock.NormalizedDayProgress > time, "T moves the day on");
            yield return Press(Key.N);
            Require(clock.CurrentDay == 2, "N starts the next day");
            float maat = meters.Maat;
            meters.ModifyMaat(-5);
            Require(Mathf.Approximately(meters.Maat, maat - 5), "the Ma'at meter moves");
            yield return Capture("9-hud");
        }

        /// <summary>Draws the wave, presses Speak and waits for the guess.</summary>
        private static IEnumerator Say(AIWorld world, VillagerMind villager, string guess, double chance, bool sure)
        {
            yield return Draw(Wave);
            yield return Click(Centre(world.Pad.SpeakButton));
            yield return Until(() => villager.Brain.Now.State == MindState.AwaitingConfirm, 12, "a guess");
            var now = villager.Brain.Now;
            Require(now.Guess == guess && now.IsConfident == sure && (chance == 0 || Near(Chance(now.Beliefs, guess), chance)),
                $"{villager.Brain.Profile.Name} {(sure ? "knows" : "asks")}: " + string.Join(", ", now.Beliefs));
            yield return Wait(0.6f);
        }

        private static double Chance(IEnumerable<Belief> beliefs, string concept) =>
            beliefs.First(belief => belief.Concept == concept).Probability;

        private static Vector3 Flat(Vector3 way) => Vector3.ProjectOnPlane(way, Vector3.up);

        private static Button Labelled(VillageInteractionUI player, string name)
        {
            var label = player.GetComponentsInChildren<Button>().FirstOrDefault(button => button.name == name);
            Require(label, $"the label \"{name}\" appears");
            return label;
        }

        internal static void RequireOnScreen(AIWorld world, VillagerMind villager)
        {
            foreach (var canvas in new Component[] { villager.Overlay, villager.Bubble }
                         .SelectMany(item => item.GetComponentsInChildren<Canvas>()))
            {
                var corners = new Vector3[4];
                foreach (var part in canvas.GetComponentsInChildren<Image>())
                {
                    part.rectTransform.GetWorldCorners(corners);
                    foreach (var corner in corners)
                    {
                        var at = world.View.WorldToViewportPoint(corner);
                        if (at.x < world.Pad.FreeFrom || at.x > 1 || at.y < 0 || at.y > 1)
                            Require(false, $"{villager.Brain.Profile.Name}'s {canvas.name} is on the screen beside the pad, not at {at}");
                    }
                }
            }
            Log($"ok: {villager.Brain.Profile.Name}'s panels are on the screen");
        }
    }
}
