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
        private static readonly Vector3 BesideAmennakht = new(4.6f, 0, 1.3f);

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

            yield return LanguageCheck.AtTheStart(world);
            Require(GameObject.Find("Water quest marker"), "the available opening quest has its exclamation marker");
            var atmosphere = Object.FindFirstObjectByType<VillageAtmosphere>();
            Require(atmosphere && atmosphere.GetComponentsInChildren<AudioSource>().Count(source => source.loop && source.isPlaying) == 3,
                "the desert has three playing ambient loops");
            Require(atmosphere.GetComponentsInChildren<ParticleSystem>().Count() >= 8, "environmental particles are placed and active");
            yield return CheckArrival(world, player);
            yield return CheckCamera(world);
            yield return CheckOtherVillager(player, world);
            yield return CheckFading(world, player);
            yield return LanguageCheck.WaterCarrier(world, player, new string[0], "1-before");
            yield return CheckLesson(world, meryt, player);
            yield return CheckSpreading(world, meryt, amennakht, player);
            yield return CheckGaze(world, amennakht, player);
            yield return CheckDictionary();
            yield return CheckHud();
            var known = new HashSet<string> { "water", "bread", "many", learned };
            yield return LanguageCheck.WaterCarrier(world, player, known, "12-after");
            yield return LanguageCheck.Library(world, player, known);
            LanguageCheck.RequireClean();
            var restart = world.Bar["restart"].Button;
            yield return Tap(Centre(restart));
            yield return Until(() => AIWorld.Instance && AIWorld.Instance != world && AIWorld.Instance.Guide.ShowsVillager,
                15, "Restart reloads the village and restores the opening guide");
            var fresh = AIWorld.Instance;
            Require(!fresh.Pad.IsOpen && !fresh.Spreading.IsRunning && fresh.Minds.All(mind => mind.Brain.Lexicon.KnownGlyphs.Count == 0),
                "Restart clears conversations, transmissions and villagers' learned signs");
            Require(!GameObject.Find("Shared glyph"), "Restart removes the transmission effect");
            yield return Capture("13-restart");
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
                yield return run ? DoubleClick(at) : Tap(at);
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
                && Mathf.Abs(view.orthographicSize - zoom) < 0.05f, $"and back: from {yaw:0.0} degrees and {zoom:0.00} to {view.transform.eulerAngles.y:0.0} and {view.orthographicSize:0.00}");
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
            yield return LanguageCheck.Directions(world, player, "West Lane Resident");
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
            // Calculated with the same data outside of the game: 13 words without the later signs, 20 with them.
            var (first, once, twice) = world.HasMoreSigns ? (0.062, 0.739, 0.938) : (0.094, 0.686, 0.912);
            yield return Say(world, meryt, "water", first, sure: false, touch: true);
            RequireLine(meryt, SpeechEvent.Asking, "water");
            RequireOnScreen(world, meryt);
            yield return Capture("3-asking");
            yield return Tap(Centre(world.Pad.YesButton));
            Require(GameObject.Find("Shared glyph"), "player teaching creates a real traveling glyph");
            Require(GameObject.Find("Discovered glyph"), "new dictionary entry starts a screen-space discovery flight");
            yield return Wait(0.95f);
            Require(GameObject.Find("New dictionary entry"), "new dictionary discovery arrives with its notification");
            Require(!GameObject.Find("Water quest marker"), "completed opening quest hides the exclamation mark");
            Require(Near(meryt.Overlay.Shown("water"), once), $"the water bar grew from {first:P0} to {once:P0}, with a little help from the place");
            yield return Press(Key.F1);
            Require(!world.ShowMinds && !meryt.Overlay.IsVisible, "F1 hides the mind overlay");
            yield return Press(Key.F1);
            Require(world.ShowMinds && meryt.Overlay.IsVisible, "F1 again restores the actual confidence bars");
            RequireLine(meryt, SpeechEvent.Understood, "water");
            yield return Capture("4-understood");
            Require(DictionaryStorage.Now.Any(entry => entry.translation == "water"), "the word is in the dictionary");

            Require(world.SpreadLastWord() != null, "after one lesson she is not sure enough to teach it");
            yield return Say(world, meryt, "water", once, sure: true);
            Require(meryt.Overlay.Reason.StartsWith("Place: Well"), "the panel names the place: " + meryt.Overlay.Reason);
            yield return Click(Centre(world.Pad.YesButton));
            yield return Wait(0.6f);
            Require(Near(meryt.Overlay.Shown("water"), twice), $"after two lessons she has learned it: {twice:P0}");

            // The other words. All of them can be shown, and those that are things have one to point at.
            foreach (string word in world.Concepts.Where(concept => concept.Id != "water" && !concept.IsGesture).Select(concept => concept.Id))
            {
                var thing = world.FindObject(word, meryt.transform.position);
                Vector2 at = world.View.WorldToScreenPoint(thing.Middle);
                Require(at.x > Screen.width * 0.36f && at.x < Screen.width && at.y > 0 && at.y < Screen.height,
                    $"{thing.name} is in view beside the pad, at {at.x / Screen.width:0.00}, {at.y / Screen.height:0.00}");
                Require(Vector3.Distance(thing.transform.position, meryt.transform.position) > 3.5f,
                    "and far enough not to change her first guess");
                yield return PointAt(world, word);
            }
            foreach (string word in new[] { "walk", "see" })
                yield return PointAt(world, word);

            // A new sign, and the player points at the row of jars and not at the single one.
            yield return Teach(world, meryt, "many", ThreeBars, "4-many");
        }

        /// <summary>A click on the thing means that word and no other.</summary>
        private static IEnumerator PointAt(AIWorld world, string word)
        {
            Vector2 at = world.View.WorldToScreenPoint(world.FindObject(word, world.Pad.Villager.transform.position).Middle);
            yield return Click(at);
            var target = world.Pad.PointedAt;
            Require(target && world.MeaningOf(target) == word, $"a click on {(target ? target.name : "nothing")} means {word}");
            yield return Click(at);
            Require(!world.Pad.PointedAt, "a second click takes it back");
        }

        /// <summary>Draws a sign, points at the thing and confirms, until the villager is sure enough to pass it on.</summary>
        private static IEnumerator Teach(AIWorld world, VillagerMind villager, string word, System.Func<float, Vector2>[] sign, string picture)
        {
            for (int lesson = 0; lesson < 2; lesson++)
            {
                yield return Click(world.View.WorldToScreenPoint(world.FindObject(word, villager.transform.position).Middle));
                foreach (var stroke in sign)
                    yield return Draw(stroke);
                yield return Click(Centre(world.Pad.SpeakButton));
                yield return Until(() => villager.Brain.Now.State == MindState.AwaitingConfirm, 12, "a guess");
                Require(villager.Brain.Now.Guess == word, $"pointing makes it mean {villager.Brain.Now.Guess}: "
                    + string.Join(", ", villager.Brain.Now.Beliefs.Take(3)));
                yield return Click(Centre(world.Pad.YesButton));
                yield return Wait(0.8f);
            }
            yield return Capture(picture);
        }

        private static IEnumerator CheckSpreading(AIWorld world, VillagerMind meryt, VillagerMind amennakht,
            VillageInteractionUI player)
        {
            var around = world.LookAround(BesideAmennakht, amennakht.transform.position, null);
            double before = Chance(amennakht.Brain.Interpret(SeedGlyphs.Wave, around), "water");
            var home = meryt.Home;

            var walk = new MotionWatch(meryt);
            Require(world.CanShareWord, "the real lesson enables the visible Share glyph button");
            if (world.Pad.IsOpen)
                yield return Press(Key.F5);
            else
                yield return Tap(Centre(world.Bar["share"].Button));
            Require(world.Spreading.IsRunning && !world.Pad.IsOpen, "Share sign closes the pad and sends Meryt off");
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
            Require(GameObject.Find("Communication arc"), "active NPC communication has its golden arc");
            // The player is still south of the well, where the panels used to leave the screen.
            RequireOnScreen(world, meryt);
            RequireOnScreen(world, amennakht);
            yield return Capture("5-teaching");
            yield return Until(() => amennakht.Brain.Now.State == MindState.Learned, 10, "Amennakht learns the word");
            Require(GameObject.Find("Shared glyph"), "the actual transmission creates its traveling glyph");
            yield return Capture("6-transferring");
            yield return Wait(0.9f);
            RequireLine(amennakht, SpeechEvent.LearnedFromOther, "water");
            // Also calculated outside of the game, for 13 and for 20 words.
            var (from, to) = world.HasMoreSigns ? (0.05f, 0.579f) : (0.077f, 0.497f);
            Require(Mathf.Abs((float)amennakht.Overlay.Shown("water") - to) < 0.01f, $"his water bar grew from {from:P0} to {to:P0}: {amennakht.Overlay.Shown("water"):P1}");
            RequireOnScreen(world, amennakht);
            yield return Capture("6-learned");
            yield return Until(() => !world.Spreading.IsRunning, 10, "the lesson ends");

            yield return WalkTo(world, player, BesideAmennakht);
            yield return OpenPad(world, player, "Amennakht");
            // With 13 words his belief is just under the 60 % that he needs to be sure, with 20 words it is 63 %.
            yield return Say(world, amennakht, "water", 0, sure: world.HasMoreSigns);
            double after = Chance(amennakht.Brain.Now.Beliefs, "water");
            Require(after > 0.45 && after > before + 0.2, $"his guess \"water\" went from {before:0.00} to {after:0.00}");
            RequireOnScreen(world, amennakht);
            yield return Capture("7-amennakht");
            yield return Click(Centre(world.Pad.YesButton));
            yield return Wait(0.6f);
            if (!world.HasMoreSigns)
                RequireLine(amennakht, SpeechEvent.Understood, "water");

            // The player's own sign stands beside the real hieroglyph.
            yield return Click(world.View.WorldToScreenPoint(world.FindObject("water", amennakht.transform.position).Middle));
            yield return Click(Centre(world.Pad.TeachButton));
            Require(amennakht.Teacher.Now.Concept.Id == "water", "pointing at the well asks for the word water");
            yield return PlayerLessonCheck.Ready(amennakht);
            yield return PlayerLessonCheck.Answer(world, amennakht, "water");
            Require(world.Pad.Card.IsPair, "the card shows \"Your sign\" beside \"The Egyptian sign\"");
            yield return Wait(0.8f);
            yield return Capture("8-pair");
            yield return Click(Centre(world.Pad.SpeakButton));

            // The other way round: he is the scribe, so he teaches the player to write.
            yield return PlayerLessonCheck.OneMistake(world, amennakht, "bread", "sun", "10");

            // From here the pad covers the well and the sun, so the camera has to move for his lesson.
            yield return PlayerLessonCheck.Begin(world, amennakht);
            string word = amennakht.Teacher.Now.Concept.Id;
            RequireLine(amennakht, SpeechEvent.TeachPlayer, word);
            yield return PlayerLessonCheck.Ready(amennakht);
            RequireOnScreen(world, amennakht);
            yield return Capture("11-question");
            yield return PlayerLessonCheck.Answer(world, amennakht, word);
            Require(amennakht.Teacher.Now.State == LessonState.Correct, $"the player knows {word} at once");
            RequireLine(amennakht, SpeechEvent.PlayerCorrect, word);
            learned = word;
            yield return Wait(1);
            yield return Capture("11-correct");
            yield return Tap(Centre(world.Pad.GetComponentsInChildren<Button>().Single(button => button.name == "X")));
            Require(!world.Pad.IsOpen && amennakht.Teacher.Now.State == LessonState.Idle, "the touch close button ends the lesson");
            yield return Wait(2.5f);
            yield return Until(() => Flat(meryt.transform.position - home).magnitude < 0.3f, 10, "Meryt is back at the well");
            Require(NavMesh.SamplePosition(home, out var ground, 0.3f, NavMesh.AllAreas), "and one can stand there");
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

        /// <summary>Rana's dictionary shows the words. Its page for drawing has no button.</summary>
        private static IEnumerator CheckDictionary()
        {
            var book = Object.FindFirstObjectByType<DictionaryController>();
            yield return Click(Centre(book));
            Require(DictionaryController.IsAnyOpen, "the dictionary opens");
            yield return Wait(0.5f);
            var words = Object.FindObjectsByType<TMP_InputField>(FindObjectsSortMode.None).Select(field => field.text).ToList();
            Require(words.Contains("water") && words.Contains("bread") && words.Contains(learned) && words.Contains("many")
                && words.Count(word => word == "water") == 2 && words.Count == 5 && words.GroupBy(word => word).All(group => group.Count() <= 2),
                "it has the words " + string.Join(", ", words));
            yield return Capture("8-dictionary");

            var titles = Object.FindObjectsByType<RectTransform>(FindObjectsSortMode.None).Where(part => part.name == "Whose sign")
                .Select(part => part.GetComponentInChildren<TMP_Text>().text).OrderBy(text => text).ToList();
            // With twenty signs the scribe may ask a word that the player drew before, "many": then that word has two pictures, too.
            int twice = words.GroupBy(word => word).Count(group => group.Count() == 2);
            Require(titles.SequenceEqual(Enumerable.Repeat("The Egyptian sign", twice).Concat(Enumerable.Repeat("Your sign", twice))),
                "only a word with two pictures says whose they are: " + string.Join(", ", titles));
            Require(Object.FindObjectsByType<Button>(FindObjectsSortMode.None).All(item => item.name != "Draw")
                && !Object.FindFirstObjectByType<DictionarySketch>(), "the page for drawing is hidden");
            yield return Tap(Centre(book));
            Require(!DictionaryController.IsAnyOpen, "the dictionary icon closes it on touch");
        }

        private static IEnumerator CheckHud()
        {
            var clock = Object.FindFirstObjectByType<DayTimeHudController>();
            var meters = Object.FindFirstObjectByType<ResourceMetersController>();
            float time = clock.NormalizedDayProgress;
            var bar = AIWorld.Instance.Bar;
            yield return Tap(Centre(bar["more"].Button));
            yield return Tap(Centre(bar["time"].Button));
            Require(clock.NormalizedDayProgress > time, "touch Later moves the day on");
            yield return Tap(Centre(bar["nextDay"].Button));
            Require(clock.CurrentDay == 2, "touch Next day starts the next day");
            yield return Tap(Centre(bar["more"].Button));
            float maat = meters.Maat;
            meters.ModifyMaat(-5);
            Require(Mathf.Approximately(meters.Maat, maat - 5), "the Ma'at meter moves");
            yield return Capture("9-hud");
        }

        /// <summary>Draws the wave, presses Speak and waits for the guess.</summary>
        private static IEnumerator Say(AIWorld world, VillagerMind villager, string guess, double chance, bool sure, bool touch = false)
        {
            var player = world.Player;
            var position = player.position;
            if (touch)
            {
                yield return TouchDraw(Wave);
                yield return Tap(Centre(world.Pad.SpeakButton));
                Require(Vector3.Distance(position, player.position) < 0.05f, "touch drawing and Submit do not move the player");
            }
            else
            {
                yield return Draw(Wave);
                yield return Click(Centre(world.Pad.SpeakButton));
            }
            if (sure)
            {
                // Somebody who is sure says so at once and walks to the thing.
                yield return Until(() => villager.Brain.Now.State is MindState.Guessing or MindState.AwaitingConfirm, 12, "a sure guess");
                yield return Wait(0.2f);
                RequireLine(villager, SpeechEvent.Understood, guess);
            }
            yield return Until(() => villager.Brain.Now.State == MindState.AwaitingConfirm, 12, "a guess");
            var now = villager.Brain.Now;
            Require(now.Guess == guess && now.IsConfident == sure && (chance == 0 || Near(Chance(now.Beliefs, guess), chance)),
                $"{villager.Brain.Profile.Name} {(sure ? "knows" : "asks")}: " + string.Join(", ", now.Beliefs));
            yield return Wait(0.6f);
        }

        private static double Chance(IEnumerable<Belief> beliefs, string concept) =>
            beliefs.First(belief => belief.Concept == concept).Probability;

        private static Vector3 Flat(Vector3 way) => Vector3.ProjectOnPlane(way, Vector3.up);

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
