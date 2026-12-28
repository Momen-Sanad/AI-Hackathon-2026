using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Thoth.AI
{
    /// <summary>
    /// What one villager believes each sign means. Reinforcement weights (Roth and Erev) are read through a
    /// Dirichlet prior: P(c | g) = (N[g,c] + a) / sum over c' of (N[g,c'] + a).
    /// Storing only the pairs that were seen, and spreading a rejected guess over the alternatives, come from
    /// Mohammed Soliman's BayesianLexicon.
    /// </summary>
    public sealed class Lexicon
    {
        private readonly LexiconTuning tuning;
        private readonly double learningRate;
        private string[] concepts;
        private double prior;
        private readonly Dictionary<string, Dictionary<string, double>> weights =
            new Dictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);

        public IReadOnlyList<string> Concepts => concepts;
        public IReadOnlyCollection<string> KnownGlyphs => weights.Keys;

        public Lexicon(LexiconTuning tuning, double learningRate, IEnumerable<string> concepts)
        {
            this.tuning = tuning;
            this.learningRate = learningRate;
            this.concepts = concepts.ToArray();
            prior = tuning.Prior;
        }

        /// <summary>
        /// More words can be learned from now on. What was learned stays. All the words together keep the same share of
        /// doubt, so one lesson counts about as much as before.
        /// </summary>
        public void Extend(IEnumerable<string> more)
        {
            int before = concepts.Length;
            concepts = concepts.Union(more).ToArray();
            prior *= (double)before / concepts.Length;
        }

        public double Weight(string glyph, string concept) =>
            weights.TryGetValue(glyph, out var row) && row.TryGetValue(concept, out double weight) ? weight : 0;

        public double Probability(string glyph, string concept)
        {
            Check(glyph, concept);
            return (Weight(glyph, concept) + prior) / concepts.Sum(other => Weight(glyph, other) + prior);
        }

        /// <summary>The player confirmed this meaning.</summary>
        public void Teach(string glyph, string concept) => Add(glyph, concept, tuning.Teach);

        /// <summary>The villager used the sign with confidence and was right.</summary>
        public void Succeed(string glyph, string concept) => Add(glyph, concept, tuning.Success);

        /// <summary>The villager learned this meaning from a neighbour.</summary>
        public void Hear(string glyph, string concept) => Add(glyph, concept, tuning.Social);

        /// <summary>
        /// The player said no. Shrinking the weight alone would do nothing for a first guess, whose weight is still
        /// zero, so the other possible meanings also gain a little.
        /// </summary>
        public void Fail(string glyph, string concept, IEnumerable<string> alternatives)
        {
            Check(glyph, concept);
            if (weights.TryGetValue(glyph, out var row) && row.TryGetValue(concept, out double weight))
                row[concept] = weight * (1 - tuning.Failure);
            foreach (string other in alternatives.Where(other => other != concept).Distinct().ToList())
                Add(glyph, other, tuning.FailureSpread);
        }

        /// <summary>One night passes: every memory fades by the given share.</summary>
        public void Forget(double share)
        {
            if (!(share >= 0 && share <= 1))
                throw new ArgumentOutOfRangeException(nameof(share));
            foreach (var row in weights.Values)
            foreach (string concept in row.Keys.ToList())
                row[concept] *= 1 - share;
        }

        public void Reset() => weights.Clear();

        /// <summary>Every weight, exactly, for <see cref="StorySave"/>.</summary>
        internal void Write(JsonText json) => SaveText.Table(json, weights);

        internal void Read(JsonValue json) => SaveText.ReadTable(json, weights, concepts);

        /// <summary>P(c | g) for every sign this villager has experienced, one row for each sign.</summary>
        public string ToTable()
        {
            var table = new StringBuilder("sign".PadRight(14)).Append(string.Concat(concepts.Select(c => c.PadLeft(9)))).Append('\n');
            foreach (string glyph in weights.Keys.OrderBy(glyph => glyph, StringComparer.Ordinal))
                table.Append(glyph.PadRight(14)).Append(string.Concat(concepts.Select(concept =>
                    Probability(glyph, concept).ToString("0.00", CultureInfo.InvariantCulture).PadLeft(9)))).Append('\n');
            return table.ToString();
        }

        private void Add(string glyph, string concept, double amount)
        {
            Check(glyph, concept);
            if (!weights.TryGetValue(glyph, out var row))
                weights.Add(glyph, row = new Dictionary<string, double>(StringComparer.Ordinal));
            row.TryGetValue(concept, out double before);
            row[concept] = before + learningRate * amount;
        }

        private void Check(string glyph, string concept)
        {
            if (string.IsNullOrEmpty(glyph))
                throw new ArgumentException("A glyph ID is required.", nameof(glyph));
            if (Array.IndexOf(concepts, concept) < 0)
                throw new ArgumentException($"Unknown concept \"{concept}\".", nameof(concept));
        }
    }
}
