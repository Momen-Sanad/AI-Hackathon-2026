using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>What the player can choose. Adaptive has the villagers of Normal, and changes only the help.</summary>
    public enum Difficulty { Adaptive, Easy, Normal, Hard }

    /// <summary>The numbers of one difficulty. Whatever tuning.json does not name stays as it is in the rest of the file.</summary>
    public sealed class DifficultyPreset
    {
        /// <summary>From this belief on a villager acts instead of asking.</summary>
        public double ActThreshold { get; }
        /// <summary>How often a neighbour remembers a sign a little wrongly.</summary>
        public double MutationProbability { get; }
        /// <summary>How fast hunger grows on a day without grain.</summary>
        public double HungerPerDay { get; }
        /// <summary>The help at the start. See <see cref="PlayerHelp"/>.</summary>
        public int Help { get; }

        internal DifficultyPreset(JsonValue json, Tuning normal)
        {
            ActThreshold = json?.Find("actThreshold")?.AsDouble() ?? normal.Brain.ActThreshold;
            MutationProbability = json?.Find("mutationProbability")?.AsDouble() ?? normal.Transmission.MutationProbability;
            HungerPerDay = json?.Find("hungerPerDay")?.AsDouble() ?? normal.Society.HungerPerDay;
            Help = json?.Find("help")?.AsInt() ?? PlayerHelp.Usual;
            if (ActThreshold <= 0 || ActThreshold > 1 || MutationProbability < 0 || MutationProbability > 1 || HungerPerDay <= 0
                || Help < PlayerHelp.Least || Help > PlayerHelp.Most)
                throw new AIDataException("tuning.difficulty has a value out of range.");
        }
    }

    public sealed class DifficultyTuning
    {
        private readonly IReadOnlyDictionary<Difficulty, DifficultyPreset> presets;

        /// <summary>This many mistakes in a row bring one more kind of help.</summary>
        public int MistakesForMore { get; }
        /// <summary>This many right answers at the first try take one kind of help away.</summary>
        public int SuccessesForLess { get; }

        public DifficultyPreset this[Difficulty difficulty] => presets[difficulty];

        internal DifficultyTuning(JsonValue json, Tuning normal)
        {
            presets = Enum.GetValues(typeof(Difficulty)).Cast<Difficulty>().ToDictionary(item => item,
                item => new DifficultyPreset(json?.Find(item.ToString().ToLowerInvariant()), normal));
            MistakesForMore = json?.Find("mistakesForMore")?.AsInt() ?? 2;
            SuccessesForLess = json?.Find("successesForLess")?.AsInt() ?? 3;
            if (MistakesForMore < 1 || SuccessesForLess < 1)
                throw new AIDataException("tuning.difficulty must count at least one answer.");
        }
    }
}
