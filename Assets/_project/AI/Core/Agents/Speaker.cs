using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>One sign a villager could show for a meaning.</summary>
    public sealed class SignOption
    {
        public string Sign { get; }
        public IReadOnlyList<IReadOnlyList<Point>> Drawing { get; }
        /// <summary>ln P(c | m) of the player, minus the cost of drawing the sign.</summary>
        public double Utility { get; }
        /// <summary>The share this sign gets from a speaker who chooses in proportion to exp(λ × utility).</summary>
        public double Probability { get; }

        internal SignOption(string sign, IReadOnlyList<IReadOnlyList<Point>> drawing, double utility, double probability)
        {
            Sign = sign;
            Drawing = drawing;
            Utility = utility;
            Probability = probability;
        }
    }

    /// <summary>
    /// The Rational Speech Acts speaker: one villager choosing what to teach the player and with which sign. It picks
    /// what the player will most likely understand, and not simply what the villager would write.
    /// </summary>
    public sealed class Speaker
    {
        private readonly TeachingTuning tuning;
        private readonly VillagerBrain villager;
        private readonly PlayerModel player;
        private readonly IReadOnlyList<Concept> concepts;
        private readonly Pragmatics pragmatics;
        /// <summary>The villager's schooling: what they know about the real hieroglyphs. The player cannot change it.</summary>
        private readonly Lexicon writing;

        public Speaker(Tuning tuning, VillagerBrain villager, PlayerModel player, IReadOnlyList<Concept> concepts)
        {
            this.tuning = tuning.Teaching;
            this.villager = villager;
            this.player = player;
            this.concepts = concepts;
            pragmatics = new Pragmatics(tuning.Pragmatics, concepts);
            var first = concepts.Where(concept => !concept.IsLater).ToList();
            writing = new Lexicon(tuning.Lexicon, villager.Profile.Literacy, first.Select(concept => concept.Id));
            foreach (var concept in first)
                writing.Teach(concept.HieroglyphId, concept.Id);
        }

        /// <summary>The villager can write the new words as well as the others.</summary>
        internal void Extend(IReadOnlyList<Concept> more)
        {
            writing.Extend(more.Select(concept => concept.Id));
            foreach (var concept in more)
                writing.Teach(concept.HieroglyphId, concept.Id);
        }

        /// <summary>How sure the player is of a word, judged by the sign for it that they know best.</summary>
        public double PlayerKnows(Concept concept)
        {
            var signs = Candidates(concept).Select(sign => sign.id).DefaultIfEmpty(concept.HieroglyphId);
            return signs.Max(sign => player.Probability(sign, concept.Id));
        }

        /// <summary>True for a word the villager knows and the player has not learned.</summary>
        public bool CanTeach(Concept concept) =>
            Candidates(concept).Any() && PlayerKnows(concept) < tuning.LearnedThreshold;

        /// <summary>
        /// What to teach now, or null when there is nothing. The less the player knows a word the better, and things
        /// in view get a small bonus.
        /// </summary>
        /// <param name="justLearned">The word the player has just got right, which would be dull to repeat.</param>
        public Concept ChooseConcept(SceneContext scene, string justLearned = null) =>
            concepts.Where(concept => concept.Id != justLearned && CanTeach(concept))
                .OrderByDescending(concept => 1 - PlayerKnows(concept)
                    + tuning.ContextWeight * (pragmatics.Prior(concept, scene) - 1))
                .FirstOrDefault();

        /// <summary>
        /// Every sign the villager could show, best first: m* = argmax [ ln P(c | m) − cost(m) ]. λ does not change which
        /// sign wins. It says how clearly the winner stands out for this villager.
        /// </summary>
        public IReadOnlyList<SignOption> RateSigns(Concept concept)
        {
            var rated = Candidates(concept).Select(sign => (sign.id, sign.drawing,
                utility: Math.Log(player.Probability(sign.id, concept.Id)) - Cost(sign.drawing))).ToList();
            if (rated.Count == 0)
                return Array.Empty<SignOption>();
            double best = rated.Max(sign => sign.utility);
            double Weight(double utility) => Math.Exp(villager.Profile.Rationality * (utility - best));
            double total = rated.Sum(sign => Weight(sign.utility));
            return rated.Select(sign => new SignOption(sign.id, sign.drawing, sign.utility, Weight(sign.utility) / total))
                .OrderByDescending(sign => sign.Utility).ToList();
        }

        /// <summary>Signs with more strokes and longer lines take more work to draw and to remember.</summary>
        public double Cost(IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            double length = drawing.Sum(stroke => stroke.Zip(stroke.Skip(1), (from, to) =>
                Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y))).Sum());
            return tuning.StrokeCost * drawing.Count + tuning.InkCost * length / 100;
        }

        /// <summary>
        /// The real hieroglyph, and the player's own signs that this villager has learned from them. A villager only
        /// uses signs they know well themselves.
        /// </summary>
        private IEnumerable<(string id, IReadOnlyList<IReadOnlyList<Point>> drawing)> Candidates(Concept concept)
        {
            if (writing.Probability(concept.HieroglyphId, concept.Id) >= tuning.KnowThreshold)
                yield return (concept.HieroglyphId, concept.Hieroglyph);
            foreach (var sign in player.OwnSigns.OrderBy(sign => sign.Key, StringComparer.Ordinal))
                if (villager.Interpret(sign.Key, SceneContext.Empty)
                        .First(belief => belief.Concept == concept.Id).Probability >= tuning.KnowThreshold)
                    yield return (sign.Key, sign.Value);
        }
    }
}
