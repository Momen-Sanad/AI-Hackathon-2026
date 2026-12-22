using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>What a villager wants. Chosen by us.</summary>
    public sealed class VillageReward
    {
        /// <summary>How much the hunger of trusted neighbours counts beside one's own.</summary>
        public double Neighbours = 0.5;
        /// <summary>The price of each day on strike while nobody else is.</summary>
        public double StrikingAlone = 0.5;

        public double Of(TrainingVillage village, int villager)
        {
            double trust = 0, theirs = 0;
            for (int other = 0; other < village.Count; other++)
                if (other != villager)
                {
                    trust += village.Trust(villager, other);
                    theirs += village.Trust(villager, other) * village.Hunger(other);
                }
            bool alone = village.OnStrike(villager) && village.Strikers == 1;
            return -village.Hunger(villager) - Neighbours * theirs / trust - (alone ? StrikingAlone : 0);
        }
    }

    /// <summary>
    /// Independent tabular Q-learning (Watkins, 1989): every villager has a table of their own and learns while the others
    /// learn too. Q(s, a) moves towards reward + discount * max Q(s', a').
    /// </summary>
    public sealed class VillageTrainer : IVillagePolicy
    {
        public const int GameDays = 30;

        private readonly TrainingVillage village;
        private readonly VillageReward reward = new VillageReward();
        private readonly double[][][] tables;
        private readonly int[][][] visits;
        private readonly Random random;
        private readonly bool[][] possible;
        private double exploration;

        public double Discount = 0.95;

        public VillageTrainer(TrainingVillage village, int seed)
        {
            this.village = village;
            random = new Random(seed);
            tables = village.Ids.Select(_ => new double[VillageState.Count][]).ToArray();
            visits = village.Ids.Select(_ => new int[VillageState.Count][]).ToArray();
            possible = village.Ids.Select(_ => new bool[LearnedPolicy.Actions]).ToArray();
        }

        /// <summary>Plays one game and learns from every day of it.</summary>
        /// <param name="exploration">How often a villager tries something at random.</param>
        public void Play(VillageStart start, double exploration)
        {
            this.exploration = exploration;
            village.Start(start);
            int count = village.Count;
            var states = new int[count];
            var actions = new int[count];
            var rewards = new double[count];
            for (int day = 1; day <= GameDays; day++)
            {
                if (day > 1)
                    learnFrom = (states, actions, rewards);
                else
                    learnFrom = null;
                village.NextDay(this);
                for (int i = 0; i < count; i++)
                {
                    states[i] = deciding[i];
                    actions[i] = (int)village.Chosen[i].Action;
                    rewards[i] = reward.Of(village, i);
                }
            }
            // The last day has no tomorrow.
            for (int i = 0; i < count; i++)
                Learn(i, states[i], actions[i], rewards[i]);
        }

        private (int[] states, int[] actions, double[] rewards)? learnFrom;
        private readonly int[] deciding = new int[64];

        VillageOption IVillagePolicy.Choose(TrainingVillage _, int villager, IReadOnlyList<VillageOption> options)
        {
            int state = VillageState.Of(village, villager);
            var can = possible[villager];
            Array.Clear(can, 0, can.Length);
            foreach (var option in options)
                can[(int)option.Action] = true;
            var row = tables[villager][state] ??= new double[LearnedPolicy.Actions];
            int best = -1;
            for (int action = 0; action < can.Length; action++)
                if (can[action] && (best < 0 || row[action] > row[best]))
                    best = action;
            // Yesterday's choice led here, so now its worth is known.
            if (learnFrom is { } yesterday)
                Learn(villager, yesterday.states[villager], yesterday.actions[villager], yesterday.rewards[villager] + Discount * row[best]);
            deciding[villager] = state;
            if (random.NextDouble() < exploration)
            {
                int pick = random.Next(can.Count(allowed => allowed));
                best = Enumerable.Range(0, can.Length).Where(action => can[action]).ElementAt(pick);
            }
            return TrainingVillage.BestOf(options, (AgentAction)best);
        }

        private void Learn(int villager, int state, int action, double target)
        {
            var row = tables[villager][state] ??= new double[LearnedPolicy.Actions];
            var seen = visits[villager][state] ??= new int[LearnedPolicy.Actions];
            double rate = Math.Max(0.02, 1.0 / (1 + 0.1 * seen[action]++));
            row[action] += rate * (target - row[action]);
        }

        /// <summary>What they know so far. Later training does not change it.</summary>
        public LearnedPolicy Policy() => new LearnedPolicy(village.Ids.Select((id, i) => (id, i)).ToDictionary(item => item.id,
            item => tables[item.i].Select((row, state) => row == null ? null : row.Select((value, action) =>
                // Something nobody ever tried is not good just because its number is still 0.
                visits[item.i][state] == null || visits[item.i][state][action] == 0 ? -1000 : value).ToArray()).ToArray()), village.KeepsThresholds);
    }

    /// <summary>How one policy did in many games.</summary>
    public sealed class VillageResult
    {
        /// <summary>For each game: the average hunger of the village over all 30 days.</summary>
        public readonly List<double> Hunger = new List<double>();
        /// <summary>For each game: days from the first day without grain until it came. A game without pay counts to its end.</summary>
        public readonly List<double> DaysUntilPaid = new List<double>();
        public readonly List<double> Reward = new List<double>();
        public readonly Dictionary<AgentAction, int> Actions = new Dictionary<AgentAction, int>();
        public int NeverPaid;

        public static double Mean(List<double> values) => values.Average();

        public static double Deviation(List<double> values)
        {
            double mean = values.Average();
            return Math.Sqrt(values.Sum(value => (value - mean) * (value - mean)) / Math.Max(1, values.Count - 1));
        }

        public static VillageResult Of(TrainingVillage village, IVillagePolicy policy, IEnumerable<int> seeds)
        {
            var result = new VillageResult();
            var reward = new VillageReward();
            foreach (int seed in seeds)
            {
                var start = VillageStart.From(seed);
                village.Start(start);
                double hunger = 0, total = 0;
                for (int day = 1; day <= VillageTrainer.GameDays; day++)
                {
                    village.NextDay(policy);
                    for (int i = 0; i < village.Count; i++)
                    {
                        hunger += village.Hunger(i);
                        total += reward.Of(village, i);
                        var action = village.Chosen[i].Action;
                        if (village.DaysLate > 0)
                            result.Actions[action] = result.Actions.TryGetValue(action, out int times) ? times + 1 : 1;
                    }
                }
                result.Hunger.Add(hunger / VillageTrainer.GameDays / village.Count);
                result.Reward.Add(total / village.Count);
                result.DaysUntilPaid.Add((village.PaidOn > 0 ? village.PaidOn : VillageTrainer.GameDays + 1) - start.LateFrom);
                if (village.PaidOn == 0)
                    result.NeverPaid++;
            }
            return result;
        }
    }
}
