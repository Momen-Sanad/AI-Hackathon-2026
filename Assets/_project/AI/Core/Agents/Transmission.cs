using System;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>One word that went from one villager to another.</summary>
    public sealed class SharedWord
    {
        public string Concept { get; }
        /// <summary>The sign the teacher showed.</summary>
        public string ShownGlyph { get; }
        /// <summary>The sign the learner remembered. It differs from the shown one after a mutation.</summary>
        public string LearnedGlyph { get; }
        public bool Mutated => ShownGlyph != LearnedGlyph;

        internal SharedWord(string concept, string shownGlyph, string learnedGlyph)
        {
            Concept = concept;
            ShownGlyph = shownGlyph;
            LearnedGlyph = learnedGlyph;
        }
    }

    /// <summary>
    /// How words spread without the player. A villager who knows a word shows their sign for it to a neighbour,
    /// who learns from watching. Now and then the neighbour remembers a slightly different sign.
    /// </summary>
    public sealed class Transmission
    {
        private readonly TransmissionTuning tuning;
        private readonly Random random;

        public Transmission(TransmissionTuning tuning)
        {
            this.tuning = tuning;
            random = new Random(tuning.Seed);
        }

        /// <summary>
        /// The sign this villager would use for a meaning, or null when they do not know the word well enough.
        /// </summary>
        public string SignFor(VillagerBrain villager, string concept)
        {
            var best = villager.Lexicon.KnownGlyphs
                .Select(glyph => (glyph, belief: villager.Interpret(glyph, SceneContext.Empty)
                    .First(belief => belief.Concept == concept).Probability))
                .OrderByDescending(sign => sign.belief).ThenBy(sign => sign.glyph, StringComparer.Ordinal)
                .FirstOrDefault();
            return best.glyph != null && best.belief >= tuning.KnowThreshold ? best.glyph : null;
        }

        /// <summary>Passes a word on. Returns null, and changes nothing, when the teacher does not know it.</summary>
        /// <param name="vary">Makes an altered copy of a sign and returns its ID, or null if that is not possible.</param>
        public SharedWord Share(VillagerBrain teacher, VillagerBrain learner, string concept, Func<string, string> vary)
        {
            if (teacher == learner)
                throw new ArgumentException("A villager cannot teach themselves.", nameof(learner));
            string shown = SignFor(teacher, concept);
            if (shown == null)
                return null;

            string learned = random.NextDouble() < tuning.MutationProbability ? vary(shown) ?? shown : shown;
            learner.Learn(learned, concept);
            return new SharedWord(concept, shown, learned);
        }
    }
}
