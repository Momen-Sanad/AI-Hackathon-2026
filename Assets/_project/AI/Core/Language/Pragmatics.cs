using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Thoth.AI
{
    public readonly struct Belief
    {
        public readonly string Concept;
        public readonly double Probability;

        public Belief(string concept, double probability)
        {
            Concept = concept;
            Probability = probability;
        }

        public override string ToString() => $"{Concept} {Probability.ToString("0.00", CultureInfo.InvariantCulture)}";
    }

    /// <summary>What both people can see while the player draws.</summary>
    public sealed class SceneContext
    {
        public static readonly SceneContext Empty = new SceneContext(Array.Empty<string>());

        public IReadOnlyCollection<string> NearbyObjects { get; }
        /// <summary>The object the player points at, or null.</summary>
        public string PointedObject { get; }
        /// <summary>The ID of the place they are in, or null.</summary>
        public string Place { get; }

        public SceneContext(IEnumerable<string> nearbyObjects, string pointedObject = null, string place = null)
        {
            Place = place;
            NearbyObjects = nearbyObjects.Distinct().ToList();
            PointedObject = pointedObject;
        }
    }

    /// <summary>
    /// A light Rational Speech Acts listener. It weighs what the villager remembers against what is in view:
    /// L1(c | g, context) is proportional to P(c | g)^λ × prior(c | context) × learned(c | place).
    /// </summary>
    public sealed class Pragmatics
    {
        private readonly PragmaticsTuning tuning;
        private readonly IReadOnlyList<Concept> concepts;

        public Pragmatics(PragmaticsTuning tuning, IReadOnlyList<Concept> concepts)
        {
            this.tuning = tuning;
            this.concepts = concepts;
        }

        /// <summary>Beliefs about the sign, most likely first. They always add up to 1.</summary>
        /// <param name="ruledOut">Meanings the player has just rejected for this drawing.</param>
        public IReadOnlyList<Belief> Interpret(Lexicon lexicon, double rationality, string glyph,
            SceneContext context, ICollection<string> ruledOut = null, PlaceModel places = null)
        {
            var scores = concepts.Select(concept => ruledOut != null && ruledOut.Contains(concept.Id)
                ? 0
                : Math.Pow(lexicon.Probability(glyph, concept.Id), rationality) * Prior(concept, context)
                    * Learned(places, concept, context)).ToList();
            double total = scores.Sum();
            return concepts.Select((concept, i) => new Belief(concept.Id, total > 0 ? scores[i] / total : 0))
                .OrderByDescending(belief => belief.Probability).ToList();
        }

        /// <summary>
        /// What the villager learned about this place, 1 when nothing. Pointing is a clear message, so then the habits of
        /// a place do not count. Otherwise a new word could never be taught where another one is often used.
        /// </summary>
        public static double Learned(PlaceModel places, Concept concept, SceneContext context) =>
            places == null || context.PointedObject != null ? 1 : places.Boost(context.Place, concept.Id);

        /// <summary>Concepts the scene brings to mind.</summary>
        public IEnumerable<string> InView(SceneContext context) =>
            concepts.Where(concept => concept.Objects.Any(item =>
                item == context.PointedObject || context.NearbyObjects.Contains(item))).Select(concept => concept.Id);

        /// <summary>How much the scene brings a concept to mind, where 1 is not at all.</summary>
        public double Prior(Concept concept, SceneContext context)
        {
            double prior = 1;
            foreach (string item in concept.Objects)
            {
                if (item == context.PointedObject)
                    prior = Math.Max(prior, tuning.PointedBoost);
                else if (context.NearbyObjects.Contains(item))
                    prior = Math.Max(prior, tuning.NearbyBoost);
            }
            return prior;
        }
    }
}
