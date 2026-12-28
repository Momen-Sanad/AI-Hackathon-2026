using System;
using System.Collections;
using System.Linq;
using EgyptianVillage;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;
using static Thoth.AI.Game.Editor.PlayModeCheck;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Plays the learned places, the strike and the dashboard in the village, as in the live demo. It can run alone:
    /// Unity -batchmode -executeMethod Thoth.AI.Game.Editor.StrikeCheck.Run
    /// </summary>
    internal static class StrikeCheck
    {
        public static void Run() => Begin("strike", VillageMenu.ScenePath);

        public static IEnumerator Check()
        {
            yield return Wait(1.5f);
            var world = AIWorld.Instance;
            var meryt = world.Minds.First(mind => mind.Brain.Profile.Id == "meryt");
            var player = Object.FindFirstObjectByType<VillageInteractionUI>();
            Require(world.Concepts.Count == (world.Tuning.Features.MoreSigns ? 20 : 13)
                && world.Guide.SharedLanguageText == $"Shared language: 0 of {world.Concepts.Count} words", "the counter starts at 0");
            yield return Press(Key.F9);
            yield return Wait(0.5f);
            Require(world.Dashboard.IsOpen && world.Dashboard.Sections.Count == 0, "an empty dashboard shows no made-up values");
            yield return Capture("1-empty");
            yield return Press(Key.F9);

            yield return Places(world, meryt, player);
            yield return OnTime(world);
            yield return Learned(world);
            yield return Strike(world);
        }

        /// <summary>The same scribble means something else at the well and in the House of Life.</summary>
        private static IEnumerator Places(AIWorld world, VillagerMind meryt, VillageInteractionUI player)
        {
            yield return Press(Key.F10);
            yield return Wait(2);
            Require(world.Experience.IsInLibrary && world.Experience.Note.StartsWith("PRE-TRAINED"), "F10 says that Meryt is pre-trained");
            yield return Guess(world, meryt, player, "book", "House of Life", "2-library");
            yield return Press(Key.F9);
            yield return Wait(0.5f);
            Require(world.Dashboard.Sections.Any(section => section.StartsWith("Learned places")), "the dashboard shows the places");
            yield return Capture("3-places");
            yield return Press(Key.F9);
            yield return Press(Key.Escape);
            yield return Wait(0.3f);

            yield return Press(Key.F10);
            yield return Wait(2);
            Require(!world.Experience.IsInLibrary, "F10 again goes back");
            yield return Guess(world, meryt, player, "water", "Well", "4-well");
            yield return Press(Key.Escape);
            yield return Wait(0.3f);
        }

        private static IEnumerator Guess(AIWorld world, VillagerMind meryt, VillageInteractionUI player, string word,
            string place, string picture)
        {
            world.Pad.Open(meryt, player);
            yield return Wait(1.2f);
            yield return Draw(t => new Vector2(0.2f + 0.6f * t, 0.2f + 0.5f * Mathf.Abs(Mathf.Sin(9 * t))));
            yield return Draw(t => new Vector2(0.8f - 0.5f * t, 0.85f - 0.75f * t * t));
            yield return Click(Centre(world.Pad.SpeakButton));
            yield return Until(() => meryt.Brain.Now.State == MindState.AwaitingConfirm, 12, "a guess");
            yield return Wait(0.6f);
            Require(meryt.Brain.Now.Guess == word, $"in this place she guesses {meryt.Brain.Now.Guess}: "
                + string.Join(", ", meryt.Brain.Now.Beliefs.Take(3)));
            Require(meryt.Overlay.Reason.StartsWith($"Place: {place}") && meryt.Overlay.Reason.Contains(word),
                "the panel says why: " + meryt.Overlay.Reason);
            Require(meryt.Bubble.Word == world.Concept(word).Egyptian, $"her bubble shows the Egyptian word {meryt.Bubble.Word}");
            yield return Capture(picture);
        }

        /// <summary>The villagers from reinforcement learning, on the page of the AI and with their button.</summary>
        private static IEnumerator Learned(AIWorld world)
        {
            yield return Press(Key.F2);
            var village = world.Village;
            Require(!village.LearnedDecide, "our own villagers decide at first");
            yield return Press(Key.F11);
            yield return Press(Key.F9);
            yield return Wait(0.5f);
            string Page() => string.Join("\n", world.Dashboard.GetComponentsInChildren<TMPro.TMP_Text>().Select(text => text.text));
            Require(Page().Contains("Our villager: ") && Page().Contains("RL villager would: "), "two lines for each villager");
            yield return Capture("5-learned-lines");
            yield return Click(Centre(world.Dashboard.LearningButton));
            yield return Wait(0.5f);
            Require(world.Dashboard.IsOpen && world.Dashboard.ShowsLearning && Page().Contains("0.403") && Page().Contains("0.258") && Page().Contains("0.236")
                && Page().Contains("stopped sharing food"), "the page about the training");
            yield return Capture("5-learning");
            yield return Click(Centre(world.Dashboard.LearningButton));
            yield return Wait(0.4f);
            Require(world.Dashboard.IsOpen && !world.Dashboard.ShowsLearning, "and back");
            yield return Press(Key.F9);

            yield return Click(Centre(world.Bar["learned"].Button));
            yield return Wait(0.2f);
            Require(village.LearnedDecide && village.StripText.Contains("RL villagers, trained on 40,000 simulated games"), "the button lets them decide, and the strip says so");
            yield return Press(Key.L);
            int followed = 0, different = 0;
            for (int day = 0; day < 4; day++)
            {
                yield return Press(Key.F11);
                foreach (var agent in village.Society.Agents)
                {
                    var choice = village.Society.Learned.Of(agent.Id);
                    if (agent.Chosen.Action != (choice.Learned ?? choice.Ours))
                        throw new InvalidOperationException($"{agent.Name} did not follow the table");
                    followed++;
                    different += choice.Differs ? 1 : 0;
                }
            }
            Require(followed == 20, $"{followed} decisions by the learned villagers, {different} different from ours");
            yield return Press(Key.F9);
            yield return Wait(0.5f);
            Require(Page().Contains("RL villager decides: "), "the page says who decides");
            yield return Capture("5-learned-decide");
            yield return Press(Key.F9);
            yield return Press(Key.F2);
            Require(!village.LearnedDecide, "starting again gives the village back to ours");
        }

        private static IEnumerator OnTime(AIWorld world)
        {
            yield return Press(Key.F2);
            yield return Press(Key.F11);
            yield return Wait(1);
            Require(world.Village.Society.Day == 1 && world.Village.Society.Joined == 0, "F11 lets a day pass: " + world.Village.StripText);
            Require(world.Village.LabelOf("tomb_worker").Contains(":"), "a label says why: " + world.Village.LabelOf("tomb_worker").Replace("\n", " "));
            yield return Capture("5-on-time");
            yield return Press(Key.L);
            yield return Press(Key.F11);
            Require(world.Village.Society.DaysLate == 1, "L makes the rations late");
            yield return Wait(1.5f);
            yield return Capture("5-late");
        }

        private static IEnumerator Strike(AIWorld world)
        {
            var village = world.Village;
            yield return Press(Key.F10);
            yield return Wait(0.5f);
            Require(world.Experience.IsInLibrary, "Meryt is in the House of Life again");
            yield return Press(Key.F12);
            yield return Wait(1);
            Require(!world.Experience.IsInLibrary, "F12 brings her back to the village");
            Require(village.Society.DaysLate > 0 && village.Society.Joined == 0, "F12: nobody has stopped working yet: " + village.StripText);
            Require(world.Guide.SharedLanguageText.StartsWith("Shared language: 2 of"), "hungry and many are shared: " + world.Guide.SharedLanguageText);
            Require(village.StripText.Contains("late"), "the strip says that the wages are late");
            yield return Capture("6-before");

            float start = Time.time;
            for (int day = 0; day < 6 && !village.Society.IsStrike; day++)
            {
                yield return Press(Key.F11);
                yield return Wait(1.5f);
                Note(village);
            }
            Require(village.Society.IsStrike, "it became a strike: " + village.StripText);
            yield return Capture("7-walking");
            yield return Press(Key.F9);
            yield return Wait(0.5f);
            Require(world.Dashboard.Sections.Contains("On strike"), "the dashboard shows the strike");
            yield return Capture("8-dashboard");
            yield return Click(new Vector2(800, 300));
            Require(!world.Dashboard.IsOpen, "a click closes the dashboard");
            yield return Until(() => village.IsTitleVisible, 40 - (Time.time - start), "the title comes within 40 seconds");
            yield return Wait(0.6f);
            Note(village);
            Require(village.Arrived, $"everybody has arrived, {Time.time - start:0} seconds after the first key");
            yield return Capture("9-title");
            yield return Press(Key.F2);
            yield return Wait(0.5f);
            Require(village.Society.Day == 0 && village.StripText == "", "F2 starts the village again");
        }

        private static void Note(VillageLife village) => Require(true, village.StripText + " " + string.Join("; ",
            village.Society.Agents.Select(agent => village.LabelOf(agent.Id).Replace("\n", " "))));
    }
}
