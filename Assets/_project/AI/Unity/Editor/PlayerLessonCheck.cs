using System.Collections;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Thoth.AI.Game.Editor.PlayModeCheck;

namespace Thoth.AI.Game.Editor
{
    /// <summary>A villager teaching the player, for the checks of both scenes. The pad is open and nobody is thinking.</summary>
    internal static class PlayerLessonCheck
    {
        /// <summary>The player answers wrong once, the villager helps, and then the player knows.</summary>
        public static IEnumerator OneMistake(AIWorld world, VillagerMind villager, string word, string mistake, string picture)
        {
            var teacher = villager.Teacher;
            string who = villager.Brain.Profile.Name;
            var blue = villager.Overlay.Player;
            Require(!blue.IsVisible, "the blue panel is hidden at first");
            yield return Press(Key.F6);
            yield return Wait(0.6f);
            Require(blue.IsVisible && blue.Title == $"What {who} thinks you know", $"Player knowledge control shows \"{blue.Title}\"");
            float before = blue.Shown(word);
            Require(Near(before, teacher.PlayerKnowledge().First(belief => belief.Concept == word).Probability),
                $"its bar for {word} shows {before:0.00}");

            yield return Click(world.View.WorldToScreenPoint(world.FindObject(word, villager.transform.position).Middle));
            yield return Begin(world, villager);
            Require(teacher.Now.Concept.Id == word, $"pointing at something first makes {who} teach {teacher.Now.Concept.Id}");
            RequireLine(villager, SpeechEvent.TeachPlayer, word);
            Require(world.Pad.Card.IsVisible && world.Pad.Card.Caption.Length == 0, "the card shows a sign without its meaning");
            yield return Ready(villager);
            VillageSmoke.RequireOnScreen(world, villager);
            yield return Capture(picture + "-question");

            yield return Answer(world, villager, mistake);
            Require(teacher.Now.State == LessonState.Showing && teacher.Now.Try == 2 && teacher.Now.Strategy != null,
                $"a wrong answer makes {who} choose {teacher.Now.Strategy}");
            RequireLine(villager, SpeechEvent.PlayerWrong, word);
            yield return Help(world, villager);
            yield return Capture($"{picture}-{teacher.Now.Strategy}".ToLowerInvariant());

            var used = teacher.Now.Strategy.Value;
            yield return Answer(world, villager, word);
            Require(teacher.Now.State == LessonState.Correct, "the second answer is right");
            if (world.Player) Require(GameObject.Find("Shared glyph"), "villager teaching the player creates a real traveling glyph");
            RequireLine(villager, SpeechEvent.PlayerCorrect, word);
            Require(teacher.Strategies.Tries(used) == 1 && teacher.Strategies.SuccessRate(used) == 1,
                $"{who} remembers that {used} worked");
            var concept = world.Concept(word);
            Require(world.Pad.Card.Caption.Contains(concept.Gardiner), $"the card shows the hieroglyph {concept.Gardiner}");
            Require(DictionaryStorage.Now.Any(entry => entry.id.StartsWith("hieroglyph-" + concept.Gardiner)), "and so does the dictionary");
            yield return Wait(0.8f);
            Require(blue.Shown(word) > before + 0.15f, $"the blue bar for {word} grew to {blue.Shown(word):0.00}");
            yield return Capture(picture + "-correct");
            yield return Press(Key.F6);
            Require(!blue.IsVisible, "Player knowledge control hides the blue panel");
        }

        /// <summary>Wrong answers only, until every way of helping was used and the villager told the answer.</summary>
        public static IEnumerator OnlyMistakes(AIWorld world, VillagerMind villager, string picture)
        {
            var teacher = villager.Teacher;
            for (int lesson = 0; lesson < 5 && TeachingStrategyBandit.All.Any(way => teacher.Strategies.Tries(way) == 0); lesson++)
            {
                string previous = teacher.Now.Concept.Id;
                yield return Begin(world, villager);
                string word = teacher.Now.Concept.Id;
                Require(lesson > 0 || word != previous, $"after {previous} comes {word}");
                yield return Ready(villager);
                while (teacher.Now.State == LessonState.AwaitingAnswer)
                {
                    yield return Answer(world, villager, world.Concepts.First(concept => concept.Id != word).Id);
                    if (teacher.Now.State != LessonState.Showing)
                        continue;
                    yield return Help(world, villager);
                    yield return Capture($"{picture}-{teacher.Now.Strategy}-{word}".ToLowerInvariant());
                }
                Require(teacher.Now.State == LessonState.Revealed && teacher.Now.Try == world.Tuning.Teaching.MaxTries,
                    $"after {teacher.Now.Try} wrong answers the lesson is over");
                RequireLine(villager, SpeechEvent.ShowAnswer, word);
                yield return Wait(1);
                yield return Capture($"{picture}-answer-{word}");
            }
            Require(TeachingStrategyBandit.All.All(way => teacher.Strategies.Tries(way) > 0), "every way of helping was used");
        }

        public static IEnumerator Finish(AIWorld world, VillagerMind villager)
        {
            Require(world.Pad.SpeakButton.GetComponentInChildren<TMP_Text>().text == "Draw", "Speak is called Draw now");
            yield return Click(Centre(world.Pad.SpeakButton));
            Require(villager.Teacher.Now.State == LessonState.Idle && !world.Pad.Card.IsVisible
                && villager.Brain.Now.State == MindState.Listening, "and it goes back to the player drawing signs");
            yield return Wait(2.5f);
        }

        /// <summary>The player has enough while the villager is still turning or walking to help.</summary>
        public static IEnumerator Interrupt(AIWorld world, VillagerMind villager)
        {
            yield return Begin(world, villager);
            yield return Ready(villager);
            string word = villager.Teacher.Now.Concept.Id;
            yield return Answer(world, villager, world.Concepts.First(concept => concept.Id != word).Id);
            Log($"ok: the player leaves during {villager.Teacher.Now.Strategy}");
            yield return Finish(world, villager);
            Require(!villager.Arms.IsBusy && villager.Teacher.Now.State == LessonState.Idle, "she stops helping at once");
        }

        public static IEnumerator Begin(AIWorld world, VillagerMind villager)
        {
            Require(world.Pad.TeachButton.isActiveAndEnabled && world.Pad.TeachButton.interactable, "the pad offers a lesson");
            yield return Click(Centre(world.Pad.TeachButton));
            Require(villager.Teacher.Now.State == LessonState.Showing && villager.Teacher.Now.Try == 1,
                $"{villager.Brain.Profile.Name} starts a lesson");
        }

        /// <summary>Waits for the question, and until a lesson camera has arrived.</summary>
        public static IEnumerator Ready(VillagerMind villager)
        {
            yield return Until(() => villager.Teacher.Now.State == LessonState.AwaitingAnswer, 15, "the player may answer");
            yield return Wait(1.2f);
            var view = AIWorld.Instance.View;
            var near = AIWorld.Instance.NearestThings(villager.transform.position)
                .Where(thing => Vector3.Distance(thing.transform.position, villager.transform.position) < LessonCamera.FarAway).ToList();
            // What is asked for must be there to click. In the House of Life the market is far, and only what stands close counts.
            var lesson = villager.Teacher.Now.Concept;
            if (!lesson.IsGesture && near.All(thing => AIWorld.Instance.MeaningOf(thing) != lesson.Id))
                Require(false, $"a thing that means {lesson.English} is near {villager.Brain.Profile.Name}");
            foreach (var thing in near)
            {
                var at = view.WorldToViewportPoint(thing.Middle);
                if (at.x < AIWorld.Instance.Pad.FreeFrom || at.x > 0.98f || at.y < 0.03f || at.y > 0.97f)
                    Require(false, $"{thing.name} can be clicked, not at {at}");
            }
            Log("ok: everything the player can click is beside the pad");
        }

        public static IEnumerator Answer(AIWorld world, VillagerMind villager, string word) =>
            Click(world.View.WorldToScreenPoint(world.FindObject(word, villager.transform.position).Middle));

        /// <summary>Checks that the villager really does what they chose to do.</summary>
        private static IEnumerator Help(AIWorld world, VillagerMind villager)
        {
            var lesson = villager.Teacher.Now;
            yield return Until(() => villager.Teacher.Now.State == LessonState.AwaitingAnswer, 20, "the player may try again");
            yield return Wait(0.5f);
            var thing = world.FindObject(lesson.Concept.Id, villager.transform.position);
            if (lesson.Concept.IsGesture && lesson.Strategy != TeachingStrategy.Redraw)
            {
                Require(villager.Arms.IsBusy, $"the whole body acts out {lesson.Concept.Id}");
                yield break;
            }
            switch (lesson.Strategy)
            {
                case TeachingStrategy.Redraw:
                    Require(world.Pad.Card.Size > world.Tuning.Presentation.SignSize, "the sign is bigger now");
                    break;
                case TeachingStrategy.Point:
                    float off = Vector3.Angle(villager.Arms.PointingWay,
                        thing.Middle - villager.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.RightUpperArm).position);
                    Require(off < 10, $"the arm points at {thing.name}, {off:0} degrees off");
                    break;
                case TeachingStrategy.Mime:
                    Require(villager.Arms.IsBusy, $"the arms act out {lesson.Concept.Id}");
                    break;
                case TeachingStrategy.Bring:
                    float far = Vector3.ProjectOnPlane(thing.transform.position - villager.transform.position, Vector3.up).magnitude;
                    Require(far < world.Tuning.Presentation.StopDistance + 0.7f, $"and stands {far:0.0} m from {thing.name}");
                    break;
            }
        }
    }
}
