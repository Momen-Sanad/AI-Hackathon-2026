using System;
using System.Collections.Generic;

namespace EgyptianVillage.AI
{
    /// <summary>
    /// Stores one villager's probabilistic associations between signs and concepts.
    /// Create a separate instance for each villager.
    /// </summary>
    public sealed class BayesianLexicon
    {
        private readonly Dictionary<string, Dictionary<string, double>> counts =
            new Dictionary<string, Dictionary<string, double>>();

        private readonly double prior;

        public BayesianLexicon(double prior = 0.5)
        {
            if (prior <= 0.0)
                throw new ArgumentOutOfRangeException(nameof(prior), "The prior must be greater than zero.");

            this.prior = prior;
        }

        public void Teach(string signId, string conceptId, double learningRate = 1.0)
        {
            ValidateId(signId, nameof(signId));
            ValidateId(conceptId, nameof(conceptId));
            ValidateWeight(learningRate, nameof(learningRate));

            AddCount(signId, conceptId, learningRate);
        }

        public void RecordSuccess(string signId, string conceptId, double learningRate = 0.6)
        {
            ValidateId(signId, nameof(signId));
            ValidateId(conceptId, nameof(conceptId));
            ValidateWeight(learningRate, nameof(learningRate));

            AddCount(signId, conceptId, learningRate);
        }

        public void RecordFailure(
            string signId,
            string incorrectConceptId,
            IEnumerable<string> contextConceptIds,
            double learningRate = 1.0,
            double failureDecay = 0.3,
            double contextSpread = 0.2)
        {
            ValidateId(signId, nameof(signId));
            ValidateId(incorrectConceptId, nameof(incorrectConceptId));
            ValidateWeight(learningRate, nameof(learningRate));

            if (failureDecay < 0.0 || failureDecay > 1.0)
                throw new ArgumentOutOfRangeException(nameof(failureDecay));

            if (contextSpread < 0.0)
                throw new ArgumentOutOfRangeException(nameof(contextSpread));

            Dictionary<string, double> signCounts = GetOrCreateSignCounts(signId);

            if (signCounts.TryGetValue(incorrectConceptId, out double currentCount))
                signCounts[incorrectConceptId] = currentCount * (1.0 - failureDecay);

            if (contextConceptIds == null)
                return;

            foreach (string conceptId in contextConceptIds)
            {
                if (string.IsNullOrWhiteSpace(conceptId) ||
                    string.Equals(conceptId, incorrectConceptId, StringComparison.Ordinal))
                    continue;

                AddCount(signId, conceptId, learningRate * contextSpread);
            }
        }

        public double GetProbability(
            string signId,
            string conceptId,
            IEnumerable<string> candidateConceptIds)
        {
            ValidateId(signId, nameof(signId));
            ValidateId(conceptId, nameof(conceptId));

            if (candidateConceptIds == null)
                throw new ArgumentNullException(nameof(candidateConceptIds));

            var uniqueConceptIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (string candidateId in candidateConceptIds)
            {
                if (!string.IsNullOrWhiteSpace(candidateId))
                    uniqueConceptIds.Add(candidateId);
            }

            if (uniqueConceptIds.Count == 0 || !uniqueConceptIds.Contains(conceptId))
                return 0.0;

            double total = 0.0;
            double target = prior;

            if (counts.TryGetValue(signId, out Dictionary<string, double> signCounts))
            {
                foreach (string candidateId in uniqueConceptIds)
                {
                    double count = signCounts.TryGetValue(candidateId, out double value)
                        ? value
                        : 0.0;

                    total += count + prior;

                    if (string.Equals(candidateId, conceptId, StringComparison.Ordinal))
                        target = count + prior;
                }
            }
            else
            {
                total = uniqueConceptIds.Count * prior;
            }

            return target / total;
        }

        public void Forget(double forgettingRate)
        {
            if (forgettingRate < 0.0 || forgettingRate > 1.0)
                throw new ArgumentOutOfRangeException(nameof(forgettingRate));

            double remaining = 1.0 - forgettingRate;

            foreach (Dictionary<string, double> signCounts in counts.Values)
            {
                var conceptIds = new List<string>(signCounts.Keys);

                foreach (string conceptId in conceptIds)
                    signCounts[conceptId] *= remaining;
            }
        }

        private void AddCount(string signId, string conceptId, double amount)
        {
            Dictionary<string, double> signCounts = GetOrCreateSignCounts(signId);

            if (signCounts.TryGetValue(conceptId, out double currentCount))
                signCounts[conceptId] = currentCount + amount;
            else
                signCounts.Add(conceptId, amount);
        }

        private Dictionary<string, double> GetOrCreateSignCounts(string signId)
        {
            if (!counts.TryGetValue(signId, out Dictionary<string, double> signCounts))
            {
                signCounts = new Dictionary<string, double>(StringComparer.Ordinal);
                counts.Add(signId, signCounts);
            }

            return signCounts;
        }

        private static void ValidateId(string value, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("An ID is required.", parameterName);
        }

        private static void ValidateWeight(double value, string parameterName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0)
                throw new ArgumentOutOfRangeException(parameterName);
        }
    }
}