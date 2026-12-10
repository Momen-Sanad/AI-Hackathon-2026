using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>Plays the scene where one villager walks to another and teaches them a word.</summary>
    internal sealed class WordSpreading : MonoBehaviour
    {
        private readonly HashSet<string> variants = new();
        private AIWorld world;
        private SignVariation variation;
        private Coroutine meeting;
        private VillagerMind teacher;
        private VillagerMind learner;

        public bool IsRunning => meeting != null;
        /// <summary>The last word that was passed on, or null.</summary>
        public SharedWord Last { get; private set; }
        /// <summary>Replaceable, so the Play mode check can force a mutation.</summary>
        public Transmission Transmission { get; set; }

        public static WordSpreading Create(AIWorld world)
        {
            var spreading = new GameObject("Word Spreading").AddComponent<WordSpreading>();
            spreading.transform.SetParent(world.transform, false);
            spreading.world = world;
            spreading.Restart();
            return spreading;
        }

        /// <summary>Forgets all variants and starts the random numbers again.</summary>
        public void Restart()
        {
            Cancel();
            variants.Clear();
            Last = null;
            var tuning = world.Tuning;
            Transmission = new Transmission(tuning.Transmission);
            variation = new SignVariation(tuning.Transmission.Variation, tuning.Recognizer.NewGlyphThreshold,
                tuning.Transmission.Seed);
        }

        /// <summary>True for a sign that a villager remembered wrongly.</summary>
        public bool IsVariant(string glyphId) => variants.Contains(glyphId);

        /// <summary>
        /// Sends a villager to their nearest neighbour. They teach the given word, or another one they know well if
        /// they are not sure of it. Returns a reason when nobody can go, or null when they are on their way.
        /// </summary>
        public string Begin(VillagerMind from, string conceptId)
        {
            if (IsRunning)
                return "A villager is already teaching.";
            if (!from)
                return "No villager has understood a word yet.";
            string word = new[] { conceptId }.Concat(world.Concepts.Select(concept => concept.Id))
                .FirstOrDefault(id => Transmission.SignFor(from.Brain, id) != null);
            if (word == null)
                return $"{from.Brain.Profile.Name} does not know any word well enough to teach it.";
            var to = world.Minds.Where(mind => mind != from)
                .OrderBy(mind => Vector3.Distance(mind.transform.position, from.transform.position)).FirstOrDefault();
            if (!to)
                return "There is nobody to teach.";

            world.Pad.Close();
            teacher = from;
            learner = to;
            meeting = StartCoroutine(Meet(word));
            return null;
        }

        /// <summary>Stops the scene. Both villagers go back to their places.</summary>
        public void Cancel()
        {
            if (!IsRunning)
                return;
            StopCoroutine(meeting);
            End();
        }

        private IEnumerator Meet(string conceptId)
        {
            var style = world.Tuning.Presentation;
            var ready = learner.LookAt(teacher.transform);
            yield return teacher.Visit(learner);
            yield return ready;

            string sign = Transmission.SignFor(teacher.Brain, conceptId);
            teacher.Brain.Teach(sign, conceptId);
            teacher.Say(conceptId, SpeechEvent.TaughtOther);
            learner.Brain.Watch(sign);
            yield return new WaitForSeconds(style.LessonSeconds);

            Last = Transmission.Share(teacher.Brain, learner.Brain, conceptId, Vary);
            learner.Say(conceptId, SpeechEvent.LearnedFromOther);
            yield return new WaitForSeconds(world.Tuning.Speech.BubbleSeconds);
            End();
        }

        private void End()
        {
            meeting = null;
            teacher.Leave();
            learner.Leave();
        }

        /// <summary>The learner remembers the sign a little differently. The recognizer learns it as a new sign.</summary>
        private string Vary(string glyphId)
        {
            var altered = variation.Create(world.DrawingOf(glyphId), world.Recognizer);
            if (altered == null)
                return null;
            string id = world.Recognizer.Identify(altered).GlyphId;
            world.RememberDrawing(id, altered);
            variants.Add(id);
            return id;
        }
    }
}
