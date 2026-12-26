using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>
    /// The nine people of the daily life learn by trying, in simulated days. They play some days, look at what came after
    /// every moment, fit their values to it, and play again with the better values (policy iteration, Monte Carlo, linear).
    /// Everybody has values of their own, and learns from three things: most from what happened to themselves; less from what
    /// happened to people they like, the more they like them (<see cref="FromFriends"/>); and what happens to the whole
    /// village counts in what they call good (<see cref="VillageSense"/>). The same idea as in <see cref="VillageTrainer"/>.
    /// </summary>
    public sealed class LifeTrainer : ILifePolicy
    {
        /// <summary>Seconds between two looks at how the village does.</summary>
        public const double Tick = 2;
        private const double StepSeconds = 0.5, WalkSpeed = 1.25;
        private static readonly int Doings = Enum.GetValues(typeof(Doing)).Length, Senses = LifeSenses.Count;
        // One row more than there are things to do: how good the moment is, whatever they do. It takes no part in choosing.
        private static readonly int Size = (Doings + 1) * Senses;

        private readonly LifeScript script;
        private readonly Random random;
        private readonly string[] ids;
        private readonly double[,] bonds;
        // For each person: what they went through themselves, as the two sides of a least squares fit.
        private readonly double[][][] square;
        private readonly double[][] right;
        private double exploration;
        private int rounds;

        public double Discount = 0.99, Keep = 0.5, Ridge = 10;
        /// <summary>How much of a best friend's experience counts beside one's own in the beginning. 0: nobody listens.</summary>
        public double FromFriends = 0;
        /// <summary>After so many rounds of their own, what friends tell counts half.</summary>
        public double OwnRounds = 3;
        /// <summary>How much of what happens to everybody counts in what somebody learns.</summary>
        public double VillageSense = 0;
        public LearnedLife Learned { get; }

        public LifeTrainer(LifeScript script, int seed)
        {
            this.script = script;
            random = new Random(seed);
            ids = script.People.Where(person => person.Lives).Select(person => person.Id).ToArray();
            Learned = new LearnedLife(ids);
            bonds = new double[ids.Length, ids.Length];
            foreach (var (a, b, bond) in script.Bonds)
                if (Array.IndexOf(ids, a) is >= 0 and var one && Array.IndexOf(ids, b) is >= 0 and var two)
                    bonds[one, two] = bonds[two, one] = bond;
            square = ids.Select(_ => Enumerable.Range(0, Size).Select(i => new double[i + 1]).ToArray()).ToArray();
            right = ids.Select(_ => new double[Size]).ToArray();
        }

        int ILifePolicy.Choose(LifeSimulation life, Person person, IReadOnlyList<(Doing doing, Person with, double worth)> options)
        {
            if (random.NextDouble() >= exploration)
                // In the first round they watch what our own rules would do. From then on they follow what they learned.
                return rounds > 0 ? Learned.Choose(life, person, options) : 0;
            // First the kind of thing, then with whom, or talk would be tried far more often than anything else.
            var kinds = options.Select(option => option.doing).Distinct().ToList();
            var kind = kinds[random.Next(kinds.Count)];
            var same = Enumerable.Range(0, options.Count).Where(i => options[i].doing == kind).ToList();
            return same[random.Next(same.Count)];
        }

        bool ILifePolicy.Joins(LifeSimulation life, Person person, Doing doing, Person with) =>
            random.NextDouble() < exploration || rounds == 0 ? random.Next(2) == 0 : Learned.Joins(life, person, doing, with);

        /// <summary>Plays one game and remembers every moment of it, with what came after.</summary>
        public void Play(int seed, double seconds, double exploration)
        {
            this.exploration = exploration;
            var life = Village(script, seed);
            life.Policy = this;
            var people = ids.Select(id => life[id]).ToArray();
            int count = people.Length, ticks = (int)(seconds / Tick), after = (int)(3 / (1 - Discount));
            var senses = new double[ticks + after][][];
            var did = new int[ticks + after][];
            var began = new bool[ticks + after][];
            var got = new double[ticks + after][];
            for (int t = 0; t < ticks + after; t++)
            {
                senses[t] = people.Select(person => LifeSenses.Of(life, person, person.Doing, person.Partner, person.IsWalking, person.Goal)).ToArray();
                did[t] = people.Select(person => (int)person.Doing).ToArray();
                // Only the moment of a decision teaches what that decision was worth.
                began[t] = people.Select(person => person.IsWalking && person.Since < Tick).ToArray();
                Run(life, Tick);
                got[t] = people.Select(person => person.Wellbeing).ToArray();
            }
            // What came after each moment, the near more than the far.
            var later = new double[count];
            for (int t = ticks + after - 1; t >= 0; t--)
            {
                for (int i = 0; i < count; i++)
                    later[i] = (1 - Discount) * got[t][i] + Discount * later[i];
                if (t < ticks)
                    Remember(senses[t], did[t], began[t], later);
            }
        }

        private void Remember(double[][] senses, int[] did, bool[] began, double[] later)
        {
            double all = later.Average();
            var at = new List<(int index, double value)>(2 * Senses);
            for (int i = 0; i < ids.Length; i++)
            {
                if (!began[i])
                    continue;
                at.Clear();
                foreach (int row in new[] { did[i], Doings })
                    for (int k = 0; k < Senses; k++)
                        if (senses[i][k] != 0)
                            at.Add((row * Senses + k, senses[i][k]));
                double target = (1 - VillageSense) * later[i] + VillageSense * all;
                for (int a = 0; a < at.Count; a++)
                {
                    var line = square[i][at[a].index];
                    double value = at[a].value;
                    for (int b = 0; b <= a; b++)
                        line[at[b].index] += value * at[b].value;
                    right[i][at[a].index] += value * target;
                }
            }
        }

        /// <summary>Everybody fits their values to what they and their friends went through, then forgets a part of it.</summary>
        public void Improve()
        {
            double listens = FromFriends * OwnRounds / (OwnRounds + rounds++);
            for (int i = 0; i < ids.Length; i++)
            {
                var low = Enumerable.Range(0, Size).Select(row => new double[row + 1]).ToArray();
                var answer = new double[Size];
                for (int other = 0; other < ids.Length; other++)
                {
                    double weight = other == i ? 1 : listens * Math.Max(0, bonds[i, other]);
                    if (weight <= 0)
                        continue;
                    for (int row = 0; row < Size; row++)
                    {
                        answer[row] += weight * right[other][row];
                        for (int k = 0; k <= row; k++)
                            low[row][k] += weight * square[other][row][k];
                    }
                }
                Solve(low, answer);
                for (int doing = 0; doing <= Doings; doing++)
                    Array.Copy(answer, doing * Senses, Learned.Weights[ids[i]][doing], 0, Senses);
            }
            for (int i = 0; i < ids.Length; i++)
                for (int row = 0; row < Size; row++)
                {
                    right[i][row] *= Keep;
                    for (int k = 0; k <= row; k++)
                        square[i][row][k] *= Keep;
                }
        }

        /// <summary>Least squares by Cholesky's method. The answer takes the place of the right side.</summary>
        private void Solve(double[][] low, double[] answer)
        {
            for (int i = 0; i < Size; i++)
            {
                low[i][i] += Ridge;
                for (int j = 0; j <= i; j++)
                {
                    double sum = low[i][j];
                    for (int k = 0; k < j; k++)
                        sum -= low[i][k] * low[j][k];
                    low[i][j] = i == j ? Math.Sqrt(sum) : sum / low[j][j];
                }
            }
            for (int i = 0; i < Size; i++)
            {
                for (int k = 0; k < i; k++)
                    answer[i] -= low[i][k] * answer[k];
                answer[i] /= low[i][i];
            }
            for (int i = Size - 1; i >= 0; i--)
            {
                answer[i] /= low[i][i];
                for (int k = 0; k < i; k++)
                    answer[k] -= low[i][k] * answer[i];
            }
        }

        public static LifeSimulation Village(LifeScript script, int seed)
        {
            var life = new LifeSimulation(script, seed) { DaysLate = seed % 4 == 0 ? 1 + seed / 4 % 7 : 0 };
            foreach (var (id, x, z) in new[] { ("meryt", 2.4, -1.7), ("amennakht", 4.2, 1.6), ("tomb_worker", -3.2, -8.0), ("water_carrier", -7.4, 0.2), ("gardener", 1.8, 8.9) })
                life[id].Place = new Spot(x, z);
            return life;
        }

        /// <summary>Walks everybody in straight lines, a little slower than on the streets.</summary>
        public static void Run(LifeSimulation life, double seconds)
        {
            for (double time = 0; time < seconds - 1e-6; time += StepSeconds)
            {
                life.Step(StepSeconds);
                foreach (var person in life.People)
                {
                    if (!person.IsWalking)
                        continue;
                    double left = person.Place.To(person.Goal), stop = person.Partner == null ? 0.1 : 1.2;
                    if (left <= stop + 0.05)
                    {
                        life.Arrive(person);
                        continue;
                    }
                    double part = Math.Min(WalkSpeed * StepSeconds, left - stop) / left;
                    person.Place = new Spot(person.Place.X + (person.Goal.X - person.Place.X) * part, person.Place.Z + (person.Goal.Z - person.Place.Z) * part);
                }
            }
        }
    }
}
