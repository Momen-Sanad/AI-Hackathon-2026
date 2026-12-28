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
        internal VillagerMind Teacher => teacher;
        internal VillagerMind Learner => learner;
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

        internal IReadOnlyCollection<string> Variants
        {
            get => variants;
            set
            {
                variants.Clear();
                variants.UnionWith(value);
            }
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
            if (Coop.IsOn && (Coop.Instance.FriendTalksTo == from.Brain.Profile.Id || Coop.Instance.FriendTalksTo == to.Brain.Profile.Id))
                return "Your friend is talking with one of them.";

            world.Pad.Close();
            teacher = from;
            learner = to;
            // The guest sees the walk. What is learned on it is decided by the host's game.
            meeting = StartCoroutine(Meet(word, Coop.IsGuest));
            if (Coop.IsHost)
                Coop.Instance.Send(new JsonText().Open('{').Name("t").Value("scene").Name("what").Value("spread")
                    .Name("from").Value(from.Brain.Profile.Id).Name("to").Value(to.Brain.Profile.Id)
                    .Name("concept").Value(word).Close('}').ToString());
            return null;
        }

        /// <summary>The guest's picture of a walk that happens in the host's game. Nobody learns anything from it here.</summary>
        internal void Show(VillagerMind from, VillagerMind to, string conceptId)
        {
            var mine = world.Pad.Villager;
            if (IsRunning || !from || !to || from == to || mine && (mine == from || mine == to))
                return;
            teacher = from;
            learner = to;
            meeting = StartCoroutine(Meet(conceptId, true));
        }

        /// <summary>Stops the scene. Both villagers go back to their places.</summary>
        public void Cancel()
        {
            if (!IsRunning)
                return;
            StopCoroutine(meeting);
            End();
        }

        private IEnumerator Meet(string conceptId, bool isPicture)
        {
            var style = world.Tuning.Presentation;
            var ready = learner.LookAt(teacher.transform);
            yield return teacher.Visit(learner);
            yield return ready;

            string sign = Transmission.SignFor(teacher.Brain, conceptId);
            if (!isPicture)
                teacher.Brain.Teach(sign, conceptId);
            teacher.Say(conceptId, SpeechEvent.TaughtOther);
            if (!isPicture)
                learner.Brain.Watch(sign);
            BeginArc();
            // The camera stays with a conversation of the guest.
            if (!isPicture || !world.Pad.IsOpen)
                world.Pad.FrameMeeting(teacher.transform.position, learner.transform.position);
            yield return new WaitForSeconds(style.LessonSeconds);

            Last = isPicture ? null : Transmission.Share(teacher.Brain, learner.Brain, conceptId, Vary);
            if (isPicture)
            {
                learner.Say(conceptId, SpeechEvent.LearnedFromOther);
                world.Sound.Cue("word_travels");
                if (sign != null)
                    world.Effects.Transfer(teacher.transform, learner.transform, world.DisplayDrawing(sign));
            }
            if (Last != null)
            {
                learner.Say(conceptId, SpeechEvent.LearnedFromOther);
                world.Guide.Shared(Last.Concept);
                world.Sound.Cue("word_travels");
                world.Story.Passed(teacher, learner, Last.Concept);
                world.Effects.Transfer(teacher.transform, learner.transform, world.DisplayDrawing(Last.ShownGlyph));
            }
            yield return new WaitForSeconds(world.Tuning.Speech.BubbleSeconds);
            End();
        }

        private LineRenderer arc;

        private void BeginArc()
        {
            if (!world.LearningMaterial)
                return;
            var line = new GameObject("Communication arc");
            line.transform.SetParent(transform, false);
            arc = line.AddComponent<LineRenderer>();
            arc.sharedMaterial = world.LearningMaterial;
            arc.useWorldSpace = true;
            arc.positionCount = 20;
            arc.startWidth = arc.endWidth = 0.026f;
        }

        private void LateUpdate()
        {
            if (!arc || !teacher || !learner)
                return;
            var from = teacher.transform.position + Vector3.up * 1.8f;
            var to = learner.transform.position + Vector3.up * 1.8f;
            float opacity = 0.32f + Mathf.Sin(Time.time * 4) * 0.12f;
            arc.startColor = arc.endColor = new Color(1f, 0.75f, 0.24f, opacity);
            for (int i = 0; i < arc.positionCount; i++)
            {
                float t = (float)i / (arc.positionCount - 1);
                float lift = Mathf.Sin(t * Mathf.PI) * (0.5f + Mathf.Sin(Time.time * 2.5f) * 0.09f);
                arc.SetPosition(i, Vector3.Lerp(from, to, t) + Vector3.up * lift);
            }
        }

        private void End()
        {
            meeting = null;
            if (!Coop.IsGuest || !world.Pad.IsOpen)
                world.Pad.ReleaseMeetingFrame();
            if (arc)
                Destroy(arc.gameObject);
            arc = null;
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
