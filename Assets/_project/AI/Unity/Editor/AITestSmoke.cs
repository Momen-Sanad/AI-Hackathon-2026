using System;
using System.Collections;
using System.IO;
using System.Linq;
using EgyptianVillage;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Thoth.AI.Game.Editor.PlayModeCheck;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Plays AITest by itself with a virtual mouse: it opens the pad, draws, presses the buttons and teaches Meryt.
    /// Run it with -executeMethod Thoth.AI.Game.Editor.AITestSmoke.Run, see <see cref="PlayModeCheck"/>.
    /// </summary>
    public static class AITestSmoke
    {
        public static void Run() => Begin("aitest", AITestMenu.ScenePath);

        public static IEnumerator Check()
        {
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
            // Calculated with the same data outside of the game: 13 words without the later signs, 20 with them. With them she
            // is sure a lesson earlier and walks to the well then, so the third lesson counts the place, too.
            var (first, once, twice, thrice) = world.HasMoreSigns ? (0.062, 0.615, 0.857, 0.955) : (0.094, 0.593, 0.782, 0.895);
            Require(Near(meryt.Overlay.Shown("water"), first), $"the water bar shows {first:P0}");
            RequireLine(meryt, SpeechEvent.Asking, "water");
            yield return Capture("3-asking");
            yield return Click(Centre(world.Pad.YesButton));
            Require(meryt.Brain.Now.State == MindState.Understood, "yes teaches her");
            yield return Wait(0.6f);
            Require(Near(meryt.Overlay.Shown("water"), once), $"the water bar grew to {once:P0}: {meryt.Overlay.Shown("water"):0.000}");
            RequireLine(meryt, SpeechEvent.Understood, "water");
            yield return Capture("4-understood");
            Require(DictionaryStorage.Now.Any(entry => entry.translation == "water"),
                "the word is in the dictionary");

            // Lesson 2: she is almost sure, and asks once more. With the later signs one lesson has made her sure already.
            yield return Draw(Wave);
            yield return Click(Centre(world.Pad.SpeakButton));
            yield return Until(() => meryt.Brain.Now.State == MindState.AwaitingConfirm, 10, "she asks again");
            Require(meryt.Brain.Now.Guess == "water" && meryt.Brain.Now.IsConfident == world.HasMoreSigns,
                $"with {once:P0} she " + (world.HasMoreSigns ? "is sure" : "still asks"));
            yield return Click(Centre(world.Pad.YesButton));
            yield return Wait(0.6f);
            Require(Near(meryt.Overlay.Shown("water"), twice), $"the water bar grew to {twice:P0}: {meryt.Overlay.Shown("water"):0.000}");

            // Lesson 3: now she knows, so she walks to the well.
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
            Require(Near(meryt.Overlay.Shown("water"), thrice), $"the water bar grew to {thrice:P0}: {meryt.Overlay.Shown("water"):0.000}");
            yield return Capture("6-gold");

            yield return CheckSpreading(world, meryt, amennakht, player);

            foreach (var concept in world.Concepts)
            {
                meryt.Arms.Mime(concept.Id);
                yield return Wait(concept.Id == "sun" ? 2.8f : 1.15f);
                yield return Capture("22-mime-" + concept.Id);
            }
            meryt.Arms.Rest();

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
            // Among twenty words the "no" to the sun still outweighs the pointing: she asks about the water beside her first.
            if (world.HasMoreSigns)
            {
                Require(meryt.Brain.Now.Guess == "water", "with the later signs she asks about the water first");
                yield return Click(Centre(world.Pad.NoButton));
                yield return Until(() => meryt.Brain.Now.State == MindState.AwaitingConfirm, 10, "and then about another word");
            }
            Require(meryt.Brain.Now.Guess == "sun", "pointing helps: " + string.Join(", ", meryt.Brain.Now.Beliefs));
            yield return Click(Centre(world.Pad.YesButton));
            yield return Wait(0.6f);
            yield return Capture("9-sun");
            Require(DictionaryStorage.Now.Count == 3,
                "the dictionary has the player's two signs and one hieroglyph");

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
            yield return Until(() => File.Exists(curve) && File.ReadAllLines(curve).Length == 62, 180,
                "F4 exports the learning curve");

            yield return Press(Key.F2);
            Require(world.Minds.All(mind => mind.Brain.Lexicon.KnownGlyphs.Count == 0 && !mind.Teacher.Player.HasEvidence),
                "F2 makes everyone forget");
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
                meryt.Bubble.Say(line, null);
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

            var walk = new MotionWatch(meryt);
            yield return Press(Key.F5);
            Require(world.Spreading.IsRunning && !world.Pad.IsOpen, "F5 closes the pad and sends Meryt off");
            yield return Until(() =>
            {
                walk.Look();
                return meryt.Brain.Now.State == MindState.Teaching;
            }, 15, "Meryt reaches Amennakht");
            walk.RequireWalk();
            RequireOnGround(meryt.transform);
            float apart = Vector3.Distance(meryt.transform.position, amennakht.transform.position);
            Require(apart > 1.2f && apart < 2.4f, $"they stand {apart:0.0} m apart");
            float hers = AngleTo(meryt, amennakht), his = AngleTo(amennakht, meryt);
            Require(hers < 15 && his < 15, $"they face each other, {hers:0} and {his:0} degrees off");
            yield return Wait(0.9f);
            RequireLine(meryt, SpeechEvent.TaughtOther, "water");
            double unknown = 1.0 / world.Concepts.Count, heard = world.HasMoreSigns ? 0.579 : 0.497;
            Require(Near(amennakht.Overlay.Shown("water"), unknown), $"his water bar shows {unknown:P0}");
            yield return Capture("10-teaching");
            yield return Until(() => amennakht.Brain.Now.State == MindState.Learned, 10, "Amennakht learns the word");
            yield return Wait(0.9f);
            RequireLine(amennakht, SpeechEvent.LearnedFromOther, "water");
            Require(Math.Abs(amennakht.Overlay.Shown("water") - heard) < 0.01, $"his water bar grew to {heard:P0}");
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

            // Now the other way round: the scribe teaches the player.
            yield return PlayerLessonCheck.OneMistake(world, amennakht, "bread", "sun", "20");
            yield return PlayerLessonCheck.OnlyMistakes(world, amennakht, "21");
            yield return PlayerLessonCheck.Finish(world, amennakht);
            yield return PlayerLessonCheck.Interrupt(world, amennakht);
            yield return Press(Key.Escape);

            yield return WalkTo(world, player, new Vector3(-0.8f, 0, -0.7f));
            yield return OpenPad(world, player, "Meryt");
        }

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

        private static IEnumerator CheckBench()
        {
            var bench = UnityEngine.Object.FindFirstObjectByType<RecognizerBench>();
            bench.IsOpen = true;
            yield return null;
            yield return Draw(Wave, (RectTransform)bench.DrawingPaper.transform);
            Require(bench.Verdict.Contains(SeedGlyphs.Wave), "the bench still recognises a wave: " + bench.Verdict);
            bench.IsOpen = false;
        }
    }
}
