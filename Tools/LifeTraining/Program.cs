using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Thoth.AI;

/// <summary>
/// Trains the nine people of the daily life and compares ways to learn, in 100 games of three days they never saw.
/// dotnet run -c Release --project Tools/LifeTraining -- [output folder] [only]     (in the project folder; about 20 minutes on 8 cores)
/// With "only", it trains just what the game uses, and leaves the comparison as it is.
/// </summary>
internal static class LifeTraining
{
    private const double Days = 3, Seconds = Days * 400;
    private const int Runs = 4, Rounds = 24, GamesPerRound = 400;

    private sealed class RandomLife : ILifePolicy
    {
        private readonly Random random = new Random(1);

        public int Choose(LifeSimulation life, Person person, IReadOnlyList<(Doing doing, Person with, double worth)> options)
        {
            var kinds = options.Select(option => option.doing).Distinct().ToList();
            var kind = kinds[random.Next(kinds.Count)];
            var same = Enumerable.Range(0, options.Count).Where(i => options[i].doing == kind).ToList();
            return same[random.Next(same.Count)];
        }

        public bool Joins(LifeSimulation life, Person person, Doing doing, Person with) => random.Next(2) == 0;
    }

    private sealed class Result
    {
        public double Wellbeing, Worst, Hunger, Works;
        public readonly Dictionary<LifeEventKind, double> PerDay = new Dictionary<LifeEventKind, double>();
        public double Of(LifeEventKind kind) => PerDay.TryGetValue(kind, out double count) ? count : 0;
    }

    private static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        bool only = args.Contains("only");
        string output = args.Length > 0 && args[0] != "only" ? args[0] : Path.Combine("Tools", "LifeTraining");
        var script = LifeScript.Parse(File.ReadAllText(Path.Combine("Assets", "_project", "AI", "Data", "Resources", "ThothAI", "life.json")));
        var table = new StringBuilder("policy,run,wellbeing,worst_off,hunger,share_of_time_at_work,trades_a_day,quarrels_a_day,knocked_over_a_day,tripped_a_day,helped_up_a_day\n");
        void Report(string policy, string run, Result result)
        {
            string line = $"{policy},{run},{result.Wellbeing:0.0000},{result.Worst:0.0000},{result.Hunger:0.0000},{result.Works:0.000},{result.Of(LifeEventKind.Traded):0.00},"
                          + $"{result.Of(LifeEventKind.Quarrel):0.00},{result.Of(LifeEventKind.KnockedDown):0.00},{result.Of(LifeEventKind.Fell):0.00},{result.Of(LifeEventKind.HelpedUp):0.00}";
            table.AppendLine(line);
            Console.WriteLine(line);
        }

        // Training, choosing and testing never see the same game.
        Report("random", "", Try(script, new RandomLife(), 900_000, 100));
        Report("our own rules", "", Try(script, null, 900_000, 100));
        var ways = new[] { ("alone", 0.0, 0.0), ("own days + friends", 0.5, 0.0), ("own days + friends + village", 0.5, 0.4) }.Skip(only ? 2 : 0).ToList();
        var trained = ways.Select(way => (name: way.Item1, village: way.Item3, best: new LearnedLife[Runs], onChecks: Enumerable.Repeat(double.NegativeInfinity, Runs).ToArray())).ToList();
        void Train(int way, int run)
        {
            var (_, _, best, onChecks) = trained[way];
            var trainer = new LifeTrainer(script, 50 + run) { FromFriends = ways[way].Item2, VillageSense = ways[way].Item3 };
            int seed = run * 100_000;
            for (int round = 0; round < Rounds; round++)
            {
                for (int game = 0; game < GamesPerRound; game++)
                    trainer.Play(++seed, Seconds, Math.Max(0.1, 0.5 * Math.Pow(0.8, round)));
                trainer.Improve();
                double now = Try(script, trainer.Learned, 800_000, 40).Wellbeing;
                Console.Error.WriteLine($"{trained[way].name}, run {run + 1}, round {round + 1} of {Rounds}: {now:0.0000}");
                if (now <= onChecks[run])
                    continue;
                onChecks[run] = now;
                best[run] = LearnedLife.Parse(trainer.Learned.ToJson(""));
            }
        }
        // Every run has seeds of its own, so the order in which they end changes nothing. A thread for each.
        var threads = Enumerable.Range(0, ways.Count * Runs).Select(i => new Thread(() => Train(i / Runs, i % Runs))).ToList();
        threads.ForEach(thread => thread.Start());
        threads.ForEach(thread => thread.Join());
        foreach (var (name, village, best, onChecks) in trained)
        {
            var results = best.Select(policy => Try(script, policy, 900_000, 100)).ToList();
            for (int run = 0; run < Runs; run++)
                Report(name, (run + 1).ToString(), results[run]);
            Console.WriteLine($"   {name}: mean wellbeing {results.Average(result => result.Wellbeing):0.0000}, worst off {results.Average(result => result.Worst):0.0000}, "
                              + $"trades {results.Average(result => result.Of(LifeEventKind.Traded)):0.0}");
            if (village <= 0)
                continue;
            int chosen = Enumerable.Range(0, Runs).OrderByDescending(run => onChecks[run]).First();
            Console.WriteLine($"   run {chosen + 1} is saved, chosen on the check games");
            File.WriteAllText(Path.Combine(output, "learned_life.json"), best[chosen].ToJson("Imagined. Learned by reinforcement learning in our own simulation, "
                + "from their own days, from friends and from the good of the village, not from history."));
        }
        if (!only)
            File.WriteAllText(Path.Combine(output, "results.csv"), table.ToString());
    }

    private static Result Try(LifeScript script, ILifePolicy policy, int from, int games)
    {
        var result = new Result();
        double looks = 0;
        for (int seed = from; seed < from + games; seed++)
        {
            var life = LifeTrainer.Village(script, seed);
            life.Policy = policy;
            life.Happened += what => result.PerDay[what.Kind] = result.Of(what.Kind) + 1.0 / games / Days;
            var people = life.People.Where(person => person.Profile.Lives).ToList();
            var each = new double[people.Count];
            int ticks = 0;
            for (double time = 0; time < Seconds; time += LifeTrainer.Tick, ticks++)
            {
                LifeTrainer.Run(life, LifeTrainer.Tick);
                for (int i = 0; i < people.Count; i++)
                {
                    each[i] += people[i].Wellbeing;
                    result.Hunger += people[i].Hunger;
                    result.Works += people[i].Doing == Doing.Work ? 1 : 0;
                    looks++;
                }
            }
            result.Wellbeing += each.Average() / ticks / games;
            result.Worst += each.Min() / ticks / games;
        }
        result.Hunger /= looks;
        result.Works /= looks;
        return result;
    }
}
