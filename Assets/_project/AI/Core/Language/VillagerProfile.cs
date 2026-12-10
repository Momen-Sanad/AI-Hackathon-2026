using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>How one villager learns and listens.</summary>
    public sealed class VillagerProfile
    {
        public string Id { get; }
        public string Name { get; }
        /// <summary>η: how much each experience counts.</summary>
        public double LearningRate { get; }
        /// <summary>d: the share of every memory lost each night.</summary>
        public double ForgettingRate { get; }
        /// <summary>λ: how sharply the villager trusts their own lexicon, and how strictly they choose a sign to show.</summary>
        public double Rationality { get; }
        /// <summary>How well the villager knows the real hieroglyphs, in lessons they once had for each.</summary>
        public double Literacy { get; }
        /// <summary>τ: kept for the final version's teaching strategy. Null when the design gives none.</summary>
        public double? Temperature { get; }
        /// <summary>Starting trust, 0 to 100. Kept for the final version's trust system.</summary>
        public double Trust { get; }

        private VillagerProfile(JsonValue json)
        {
            Id = json["id"].AsString();
            Name = json["name"].AsString();
            LearningRate = json["learningRate"].AsDouble();
            ForgettingRate = json["forgettingRate"].AsDouble();
            Rationality = json["rationality"].AsDouble();
            Literacy = json["literacy"].AsDouble();
            Temperature = json.Find("temperature")?.AsDouble();
            Trust = json["trust"].AsDouble();
            if (LearningRate < 0 || ForgettingRate < 0 || ForgettingRate > 1 || Rationality <= 0
                || Literacy < 0)
                throw new AIDataException($"villagers has a value out of range for \"{Id}\".");
        }

        public static List<VillagerProfile> ParseFile(string json)
        {
            var villagers = JsonValue.Parse(json, "villagers")["villagers"].Items
                .Select(item => new VillagerProfile(item)).ToList();
            if (villagers.Select(villager => villager.Id).Distinct().Count() != villagers.Count)
                throw new AIDataException("villagers has the same ID twice.");
            return villagers;
        }
    }
}
