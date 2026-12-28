using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>How a villager helps when the player did not understand a sign.</summary>
    public enum TeachingStrategy
    {
        /// <summary>Draws the sign again, bigger and slower.</summary>
        Redraw,
        /// <summary>Points at the thing.</summary>
        Point,
        /// <summary>Acts the meaning out.</summary>
        Mime,
        /// <summary>Goes to the thing.</summary>
        Bring
    }

    /// <summary>
    /// Learns which way of helping works for this player. It is a multi-armed bandit with the UCB1 rule (Auer and
    /// others, 2002): try everything once, then take the strategy with the highest mean reward plus a bonus that shrinks
    /// the more often it was tried. UCB1 never explores at random, so with few tries every one of them counts.
    /// </summary>
    public sealed class TeachingStrategyBandit
    {
        public static readonly IReadOnlyList<TeachingStrategy> All =
            (TeachingStrategy[])Enum.GetValues(typeof(TeachingStrategy));

        private readonly double exploration;
        private readonly int seed;
        private readonly int[] tries = new int[All.Count];
        private readonly double[] rewards = new double[All.Count];
        private List<TeachingStrategy> order;

        /// <param name="exploration">Scales the bonus. 1 is the textbook rule, and less settles sooner.</param>
        /// <param name="seed">Decides the order of the first tries, and who wins a tie.</param>
        public TeachingStrategyBandit(double exploration, int seed)
        {
            this.exploration = exploration;
            this.seed = seed;
            Reset();
        }

        public int Tries(TeachingStrategy strategy) => tries[(int)strategy];

        /// <summary>The share of tries after which the player understood, or 0 before the first one.</summary>
        public double SuccessRate(TeachingStrategy strategy) =>
            Tries(strategy) == 0 ? 0 : rewards[(int)strategy] / Tries(strategy);

        /// <summary>The strategy to use next. Nothing is learned until <see cref="Learn"/> is called.</summary>
        public TeachingStrategy Choose() => order.OrderByDescending(Score).First();

        /// <summary>Reward 1 when the player then answered correctly, otherwise 0.</summary>
        public void Learn(TeachingStrategy strategy, bool understood)
        {
            tries[(int)strategy]++;
            rewards[(int)strategy] += understood ? 1 : 0;
        }

        public void Reset()
        {
            Array.Clear(tries, 0, tries.Length);
            Array.Clear(rewards, 0, rewards.Length);
            var random = new Random(seed);
            order = All.OrderBy(_ => random.Next()).ToList();
        }

        internal void Write(JsonText json)
        {
            json.Open('[');
            for (int i = 0; i < tries.Length; i++)
                json.Value(tries[i]).Value(rewards[i]);
            json.Close(']');
        }

        internal void Read(JsonValue json)
        {
            if (json.Items.Count != 2 * tries.Length)
                throw new AIDataException("The save has other ways of helping.");
            for (int i = 0; i < tries.Length; i++)
            {
                tries[i] = json.Items[2 * i].AsInt();
                rewards[i] = json.Items[2 * i + 1].AsDouble();
                if (tries[i] < 0 || rewards[i] < 0 || rewards[i] > tries[i])
                    throw new AIDataException("The save has an impossible number of tries.");
            }
        }

        private double Score(TeachingStrategy strategy) => Tries(strategy) == 0
            ? double.PositiveInfinity
            : SuccessRate(strategy) + exploration * Math.Sqrt(2 * Math.Log(tries.Sum()) / Tries(strategy));
    }
}
