using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Thoth.AI;

/// <summary>
/// Learns what the villagers mind on the way, and compares it with our first guess in 60 minutes of walking they never saw.
/// dotnet run -c Release --project Tools/WalkTraining -- [output folder]     (in the project folder; a few minutes on 8 cores)
/// </summary>
internal static class WalkTraining
{
    private const int Rounds = 24, Ideas = 48, Minutes = 6, Tests = 60;

    private static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string output = args.Length > 0 ? args[0] : Path.Combine("Tools", "WalkTraining");
        string data = Path.Combine("Assets", "_project", "AI", "Data", "Resources", "ThothAI");
        var script = LifeScript.Parse(File.ReadAllText(Path.Combine(data, "life.json")));
        string ground = File.ReadAllText(Path.Combine(data, "ground.txt"));
        WalkTrainer Make(int seed)
        {
            var map = GroundMap.Parse(ground);
            map.Add(script);
            return new WalkTrainer(map, script, seed);
        }
        // A map remembers its last search, so every thread has its own.
        var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount * 3 / 4) };
        WalkResult[][] Try(IReadOnlyList<WalkHabits> habits, int from, int minutes)
        {
            var results = habits.Select(_ => new WalkResult[minutes]).ToArray();
            Parallel.For(0, habits.Count * minutes, options, () => Make(0), (i, _, world) =>
            {
                results[i / minutes][i % minutes] = world.Walk(habits[i / minutes], from + i % minutes);
                return world;
            }, _ => { });
            return results;
        }

        var trainer = Make(7);
        var table = new StringBuilder("habits,score,progress,touching,too_near,turning,rough,standing\n");
        void Report(string name, WalkResult[] results)
        {
            string line = $"{name},{results.Average(r => r.Score):0.0000},{results.Average(r => r.Progress):0.0000},{results.Average(r => r.Touching):0.00000},{results.Average(r => r.TooNear):0.0000},"
                          + $"{results.Average(r => r.Turning):0.0000},{results.Average(r => r.Rough):0.0000},{results.Average(r => r.Standing):0.0000}";
            table.AppendLine(line);
            Console.WriteLine(line);
        }
        Console.Write(table);
        var first = new WalkHabits();
        Report("first guess", Try(new[] { first }, 900_000, Tests)[0]);
        WalkHabits best = first;
        double most = Try(new[] { first }, 800_000, 30)[0].Average(result => result.Score);
        for (int round = 0; round < Rounds; round++)
        {
            var ideas = trainer.Ideas(Ideas);
            trainer.Improve(ideas, Try(ideas, 1000 * round, Minutes).Select(results => results.Average(result => result.Score)).ToList());
            // Chosen on minutes that are neither for learning nor for the comparison.
            double now = Try(new[] { trainer.Learned }, 800_000, 30)[0].Average(result => result.Score);
            Console.Error.WriteLine($"round {round + 1} of {Rounds}: {now:0.0000}");
            if (now > most)
                (most, best) = (now, trainer.Learned);
        }
        Report("learned", Try(new[] { best }, 900_000, Tests)[0]);
        File.WriteAllText(Path.Combine(output, "learned_walk.json"), best.ToJson("Learned by walking in our own simulation of the village (Tools/WalkTraining), not from people."));
        File.WriteAllText(Path.Combine(output, "results.csv"), table.ToString());
    }
}
