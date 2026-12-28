using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>One sign of a message as the player sees it.</summary>
    public readonly struct ReadSign
    {
        public Concept Concept { get; }
        /// <summary>Known signs show their meaning. The others stay a hieroglyph.</summary>
        public bool IsKnown { get; }
        /// <summary>The Arabic word, or null when the player does not know the sign.</summary>
        public string Translation => IsKnown ? Concept.Arabic : null;

        public ReadSign(Concept concept, bool isKnown)
        {
            Concept = concept;
            IsKnown = isKnown;
        }
    }

    /// <summary>A message as the player can read it right now.</summary>
    public sealed class Reading
    {
        public IReadOnlyList<IReadOnlyList<ReadSign>> Lines { get; }
        public int Total { get; }
        public int Understood { get; }
        public string Summary => $"{Understood} of {Total} signs understood";

        internal Reading(IReadOnlyList<IReadOnlyList<ReadSign>> lines)
        {
            Lines = lines;
            Total = lines.Sum(line => line.Count);
            Understood = lines.Sum(line => line.Count(sign => sign.IsKnown));
        }
    }

    /// <summary>
    /// The words the player shares with the village. A word counts when it is in their dictionary, or when a villager
    /// is sure enough that they know it. Words that nobody can teach yet never count.
    /// </summary>
    public sealed class PlayerVocabulary
    {
        private readonly double threshold;
        private readonly IReadOnlyList<Teacher> villagers;
        private readonly HashSet<string> dictionary = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private readonly HashSet<string> opened = new HashSet<string>(StringComparer.Ordinal);

        /// <param name="villagers">The caller may add to this list later.</param>
        public PlayerVocabulary(TeachingTuning tuning, IReadOnlyList<Teacher> villagers)
        {
            threshold = tuning.LearnedThreshold;
            this.villagers = villagers;
        }

        /// <param name="translations">What the player's dictionary says now, in English or in Arabic.</param>
        public void SetDictionary(IEnumerable<string> translations)
        {
            dictionary.Clear();
            dictionary.UnionWith(translations.Where(word => !string.IsNullOrWhiteSpace(word)).Select(word => word.Trim()));
        }

        /// <summary>Words that can be learned from now on.</summary>
        public void Open(IEnumerable<Concept> more) => opened.UnionWith(more.Select(concept => concept.Id));

        public bool Knows(Concept concept) => (concept.IsLearnable || opened.Contains(concept.Id))
            && (dictionary.Contains(concept.English) || dictionary.Contains(concept.Arabic)
                || villagers.Any(villager => villager.Speaker.PlayerKnows(concept) >= threshold));

        public Reading Read(WorldText text) => new Reading(text.Lines.Select(line => (IReadOnlyList<ReadSign>)line
            .Select(concept => new ReadSign(concept, Knows(concept))).ToList()).ToList());
    }
}
