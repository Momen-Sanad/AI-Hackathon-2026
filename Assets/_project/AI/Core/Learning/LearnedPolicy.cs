using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>
    /// What a learned villager looks at: hunger, grain, days late, the share on strike, and whether they stopped work
    /// themselves. Each in a few steps, so a table is enough and every number in it can be read.
    /// </summary>
    public static class VillageState
    {
        public const int Count = 4 * 3 * 5 * 4 * 2;

        public static int Of(double hunger, double food, int daysLate, double shareJoined, bool onStrike)
        {
            int hungry = hunger < 0.2 ? 0 : hunger < 0.45 ? 1 : hunger < 0.7 ? 2 : 3;
            int grain = food < 1 ? 0 : food < 2 ? 1 : 2;
            int late = daysLate == 0 ? 0 : daysLate <= 2 ? 1 : daysLate <= 5 ? 2 : daysLate <= 9 ? 3 : 4;
            int joined = shareJoined <= 0 ? 0 : shareJoined < 0.375 ? 1 : shareJoined < 0.625 ? 2 : 3;
            return (((hungry * 3 + grain) * 5 + late) * 4 + joined) * 2 + (onStrike ? 1 : 0);
        }

        internal static int Of(TrainingVillage village, int villager) => Of(village.Hunger(villager), village.Food(villager),
            village.DaysLate, village.ShareJoined(villager), village.OnStrike(villager));
    }

    /// <summary>Villagers who act by what they learned in training: learned_villagers.json, one table for each.</summary>
    public sealed class LearnedPolicy : IVillagePolicy
    {
        public const int Actions = 5;

        private readonly Dictionary<string, double[][]> tables;

        /// <summary>True when they were trained with the thresholds of the game. See <see cref="TrainingVillage.KeepsThresholds"/>.</summary>
        public bool KeepsThresholds { get; }

        internal LearnedPolicy(Dictionary<string, double[][]> tables, bool keepsThresholds)
        {
            this.tables = tables;
            KeepsThresholds = keepsThresholds;
        }

        /// <summary>
        /// The best of the possible actions. In a situation this villager never met in training, it returns null: then the
        /// game should use its own utilities.
        /// </summary>
        public AgentAction? Choose(string villager, double hunger, double food, int daysLate, double shareJoined, bool onStrike,
            IEnumerable<AgentAction> possible)
        {
            if (!tables.TryGetValue(villager, out var table)
                || !(table[VillageState.Of(hunger, food, daysLate, shareJoined, onStrike)] is { } values))
                return null;
            AgentAction? best = null;
            foreach (var action in possible)
                if (best == null || values[(int)action] > values[(int)best.Value])
                    best = action;
            return best;
        }

        VillageOption IVillagePolicy.Choose(TrainingVillage village, int villager, IReadOnlyList<VillageOption> options)
        {
            var action = Choose(village.Ids[villager], village.Hunger(villager), village.Food(villager), village.DaysLate,
                village.ShareJoined(villager), village.OnStrike(villager), options.Select(option => option.Action));
            return action == null ? new HandWrittenPolicy().Choose(village, villager, options) : TrainingVillage.BestOf(options, action.Value);
        }

        public static LearnedPolicy Parse(string json)
        {
            var file = JsonValue.Parse(json, "learned_villagers");
            if (file["states"].AsInt() != VillageState.Count
                || !file["actions"].Items.Select(item => item.AsString()).SequenceEqual(Enum.GetNames(typeof(AgentAction))))
                throw new AIDataException("learned_villagers was made for other states or actions.");
            var tables = new Dictionary<string, double[][]>(StringComparer.Ordinal);
            foreach (var villager in file["villagers"].Members)
            {
                var table = new double[VillageState.Count][];
                foreach (var row in villager.Value.Members)
                {
                    var values = row.Value.Items.Select(value => value.AsDouble()).ToArray();
                    if (!int.TryParse(row.Key, out int state) || state < 0 || state >= table.Length || values.Length != Actions)
                        throw new AIDataException($"learned_villagers has a wrong row \"{row.Key}\" for {villager.Key}.");
                    table[state] = values;
                }
                tables.Add(villager.Key, table);
            }
            return new LearnedPolicy(tables, file["keepsThresholds"].AsBool());
        }

        public string ToJson(string note)
        {
            var json = new JsonText().Open('{').Name("note").Value(note).Name("keepsThresholds").Value(KeepsThresholds)
                .Name("states").Value(VillageState.Count).Name("actions").Open('[');
            foreach (string action in Enum.GetNames(typeof(AgentAction)))
                json.Value(action);
            json.Close(']').Name("villagers").Open('{');
            foreach (var villager in tables)
            {
                json.Name(villager.Key).Open('{');
                for (int state = 0; state < villager.Value.Length; state++)
                {
                    if (villager.Value[state] == null)
                        continue;
                    json.Name(state.ToString()).Open('[');
                    foreach (double value in villager.Value[state])
                        json.Value(Math.Round(value, 3));
                    json.Close(']');
                }
                json.Close('}');
            }
            return json.Close('}').Close('}').ToString();
        }
    }
}
