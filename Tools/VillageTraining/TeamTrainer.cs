using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>
    /// The villagers learn together and depend on each other: value decomposition (VDN; Sunehag and others, 2017) with
    /// tables. The village has one value, the sum of the five tables, one reward, and one error. Every day that error
    /// changes the tables of all five, so what one does teaches the others, too. Playing needs no such sum: each still
    /// decides alone, from what they see. <see cref="VillageTrainer"/> is what the game uses; this
    /// one is only compared with it.
    /// </summary>
    public sealed class TeamTrainer : IVillagePolicy
    {
        private readonly TrainingVillage village;
        private readonly VillageReward reward = new VillageReward();
        private readonly double[][][] tables;
        private readonly int[][][] visits;
        private readonly Random random;
        private readonly int count;
        private readonly int[] states, actions, best;
        private double exploration;

        public double Discount = 0.95;

        public TeamTrainer(TrainingVillage village, int seed)
        {
            this.village = village;
            count = village.Count;
            random = new Random(seed);
            tables = village.Ids.Select(_ => new double[VillageState.Count][]).ToArray();
            visits = village.Ids.Select(_ => new int[VillageState.Count][]).ToArray();
            states = new int[count];
            actions = new int[count];
            best = new int[count];
        }

        public void Play(VillageStart start, double exploration)
        {
            this.exploration = exploration;
            village.Start(start);
            var lastStates = new int[count];
            var lastActions = new int[count];
            double lastReward = 0;
            for (int day = 1; day <= VillageTrainer.GameDays; day++)
            {
                village.NextDay(this);
                if (day > 1)
                    Learn(lastStates, lastActions, lastReward + Discount * Enumerable.Range(0, count).Sum(i => tables[i][states[i]][best[i]]));
                lastReward = 0;
                for (int i = 0; i < count; i++)
                {
                    lastStates[i] = states[i];
                    lastActions[i] = (int)village.Chosen[i].Action;
                    lastReward += reward.Of(village, i);
                }
            }
            // The last day has no tomorrow.
            Learn(lastStates, lastActions, lastReward);
        }

        VillageOption IVillagePolicy.Choose(TrainingVillage _, int villager, IReadOnlyList<VillageOption> options)
        {
            int state = VillageState.Of(village, villager);
            var row = tables[villager][state] ??= new double[LearnedPolicy.Actions];
            var can = options.Select(option => (int)option.Action).Distinct().OrderBy(action => action).ToList();
            int top = can[0];
            foreach (int action in can)
                if (row[action] > row[top])
                    top = action;
            states[villager] = state;
            best[villager] = top;
            int chosen = random.NextDouble() < exploration ? can[random.Next(can.Count)] : top;
            return TrainingVillage.BestOf(options, (AgentAction)chosen);
        }

        /// <summary>One error for the whole village, and everybody's table takes their part of it.</summary>
        private void Learn(int[] at, int[] did, double target)
        {
            double together = 0;
            for (int i = 0; i < count; i++)
                together += tables[i][at[i]][did[i]];
            double error = target - together;
            for (int i = 0; i < count; i++)
            {
                var seen = visits[i][at[i]] ??= new int[LearnedPolicy.Actions];
                double rate = Math.Max(0.02, 1.0 / (1 + 0.1 * seen[did[i]]++));
                tables[i][at[i]][did[i]] += rate * error / count;
            }
        }

        public LearnedPolicy Policy() => new LearnedPolicy(village.Ids.Select((id, i) => (id, i)).ToDictionary(item => item.id,
            item => tables[item.i].Select((row, state) => row == null ? null : row.Select((value, action) =>
                visits[item.i][state] == null || visits[item.i][state][action] == 0 ? -1000 : value).ToArray()).ToArray()), village.KeepsThresholds);
    }
}
