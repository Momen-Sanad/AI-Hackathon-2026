using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Thoth.AI;

/// <summary>
/// Trains the learned villagers and compares them on 200 games they never saw.
/// dotnet run -c Release --project Tools/VillageTraining -- [output folder]     (from the project folder)
/// </summary>
internal static class VillageTraining
{
    private const int Games = 40000, FirstTestSeed = 1_000_000;

    private static readonly int[] CheckEarly = { 25, 50, 100, 200, 400, 700, 1000, 1500 };

    /// <summary>They try a lot at first, and hardly at the end.</summary>
    private static double Exploration(int game) => Math.Max(0.02, 0.5 * (1 - 1.2 * game / Games));

    private static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string output = args.Length > 0 ? args[0] : Path.Combine("Tools", "VillageTraining");
        string data = Path.Combine("Assets", "_project", "AI", "Data", "Resources", "ThothAI");
        var tuning = Tuning.Parse(File.ReadAllText(Path.Combine(data, "tuning.json")));
        var villagers = VillagerProfile.ParseFile(File.ReadAllText(Path.Combine(data, "villagers.json")));
        var concepts = Concept.ParseFile(File.ReadAllText(Path.Combine(data, "concepts.json")));
        TrainingVillage Village(bool keeps) => new TrainingVillage(tuning, villagers, concepts, keepsThresholds: keeps);

        // Three sets of games that never overlap: training, the checks along the curve, and the final test.
        var checks = Enumerable.Range(500_000, 200).ToList();
        var test = Enumerable.Range(FirstTestSeed, 200).ToList();
        var table = new StringBuilder("rules,policy,run,hunger,hunger_sd,days_until_paid,days_sd,never_paid,reward,reward_sd\n");
        var pairs = new StringBuilder();
        var curve = new StringBuilder("rules,run,games,hunger,days_until_paid,reward\n");
        Console.WriteLine($"{"",-34}{"hunger",16}{"days until paid",20}{"never paid",12}{"reward",18}");
        void Report(string rules, string policy, int run, VillageResult result)
        {
            double Mean(System.Collections.Generic.List<double> values) => VillageResult.Mean(values);
            double Spread(System.Collections.Generic.List<double> values) => VillageResult.Deviation(values);
            table.AppendLine($"{rules},{policy},{run},{Mean(result.Hunger):0.0000},{Spread(result.Hunger):0.0000},{Mean(result.DaysUntilPaid):0.00},"
                             + $"{Spread(result.DaysUntilPaid):0.00},{result.NeverPaid},{Mean(result.Reward):0.000},{Spread(result.Reward):0.000}");
            Console.WriteLine($"{rules + " " + policy + (run > 0 ? " run " + run : ""),-34}{Mean(result.Hunger),8:0.000} ±{Spread(result.Hunger),6:0.000}"
                              + $"{Mean(result.DaysUntilPaid),12:0.0} ±{Spread(result.DaysUntilPaid),5:0.0}{result.NeverPaid,12}{Mean(result.Reward),11:0.00} ±{Spread(result.Reward),5:0.00}"
                              + "   " + string.Join(" ", result.Actions.OrderBy(item => item.Key).Select(item => $"{item.Key} {100.0 * item.Value / result.Actions.Values.Sum():0}%")));
        }

        foreach (bool keeps in new[] { true, false })
        {
            string rules = keeps ? "game" : "free";
            Report(rules, "random", 0, VillageResult.Of(Village(keeps), new RandomPolicy(1), test));
            Report(rules, "hand-written", 0, VillageResult.Of(Village(keeps), new HandWrittenPolicy(), test));
            foreach (var (name, policy) in new (string, IVillagePolicy)[] { ("random", new RandomPolicy(1)), ("hand-written", new HandWrittenPolicy()) })
            {
                var result = VillageResult.Of(Village(keeps), policy, checks);
                curve.AppendLine($"{rules},{name},,{VillageResult.Mean(result.Hunger):0.0000},{VillageResult.Mean(result.DaysUntilPaid):0.00},{VillageResult.Mean(result.Reward):0.000}");
            }
            // Two other ways to learn, only to compare: everybody alone, and all five with one shared reward.
            foreach (var (name, together) in new[] { ("learned alone", false), ("learned as a team (VDN)", true) })
            {
                var others = new VillageResult[5];
                System.Threading.Tasks.Parallel.For(0, others.Length, run =>
                {
                    var alone = new VillageTrainer(Village(keeps), 100 + run);
                    var team = new TeamTrainer(Village(keeps), 100 + run);
                    for (int game = 0; game < Games; game++)
                        if (together)
                            team.Play(VillageStart.From(run * Games + game), Exploration(game));
                        else
                            alone.Play(VillageStart.From(run * Games + game), Exploration(game));
                    others[run] = VillageResult.Of(Village(keeps), together ? team.Policy() : alone.Policy(), test);
                });
                for (int run = 0; run < others.Length; run++)
                    Report(rules, name, run + 1, others[run]);
            }
            var runs = new (LearnedPolicy policy, double onChecks)[5];
            var curves = new string[runs.Length];
            System.Threading.Tasks.Parallel.For(0, runs.Length, run =>
            {
                var trainer = new VillageTrainer(Village(keeps), 100 + run) { FromNeighbours = 1, VillageSense = 0.4 };
                var lines = new StringBuilder();
                for (int game = 0; game <= Games; game++)
                {
                    if (game % 2000 == 0 || CheckEarly.Contains(game))
                    {
                        var result = VillageResult.Of(Village(keeps), trainer.Policy(), checks);
                        lines.AppendLine($"{rules},{run + 1},{game},{VillageResult.Mean(result.Hunger):0.0000},{VillageResult.Mean(result.DaysUntilPaid):0.00},{VillageResult.Mean(result.Reward):0.000}");
                        runs[run] = (trainer.Policy(), VillageResult.Mean(result.Reward));
                    }
                    if (game < Games)
                        trainer.Play(VillageStart.From(run * Games + game), Exploration(game));
                }
                curves[run] = lines.ToString();
            });
            for (int run = 0; run < runs.Length; run++)
            {
                curve.Append(curves[run]);
                Report(rules, "own days + neighbours + village", run + 1, VillageResult.Of(Village(keeps), runs[run].policy, test));
            }
            // The delivered tables are the run that did best on the checks, not on the test.
            int chosen = Enumerable.Range(0, runs.Length).OrderByDescending(run => runs[run].onChecks).First();
            Console.WriteLine($"{rules}: run {chosen + 1} is saved, chosen on the check games");
            // The same 200 games for both, so the difference of each pair says more than the two averages.
            var ours = VillageResult.Of(Village(keeps), new HandWrittenPolicy(), test);
            var theirs = VillageResult.Of(Village(keeps), runs[chosen].policy, test);
            foreach (var (name, a, b) in new[] { ("hunger", theirs.Hunger, ours.Hunger), ("days until paid", theirs.DaysUntilPaid, ours.DaysUntilPaid) })
            {
                var difference = a.Zip(b, (x, y) => x - y).ToList();
                double error = 1.96 * VillageResult.Deviation(difference) / Math.Sqrt(difference.Count);
                string line = $"{rules}: learned minus hand-written, {name}: {VillageResult.Mean(difference):0.000} ± {error:0.000} (95%), "
                              + $"better in {difference.Count(value => value < -1e-9)}, same in {difference.Count(value => Math.Abs(value) <= 1e-9)}, worse in {difference.Count(value => value > 1e-9)} of {difference.Count}";
                Console.WriteLine(line);
                pairs.AppendLine(line);
            }
            if (keeps)
                File.WriteAllText(Path.Combine(output, "learned_villagers.json"), runs[chosen].policy.ToJson(
                "Imagined. Learned by tabular Q-learning in our own simulation, from their own days, from neighbours they trust and from the good of the village, not from history. The rule that grain is paid after three evenings of strike is our assumption."));
        }
        // Does it depend on the pay rule we made up? Trained and tested again with other numbers.
        foreach (int days in new[] { 1, 2, 5, 8 })
        {
            TrainingVillage Other() => new TrainingVillage(tuning, villagers, concepts, new PayRule { DaysOfStrike = days });
            var trainer = new VillageTrainer(Other(), 100) { FromNeighbours = 1, VillageSense = 0.4 };
            for (int game = 0; game < Games; game++)
                trainer.Play(VillageStart.From(game), Exploration(game));
            Report($"paid after {days}", "hand-written", 0, VillageResult.Of(Other(), new HandWrittenPolicy(), test));
            Report($"paid after {days}", "own days + neighbours + village", 0, VillageResult.Of(Other(), trainer.Policy(), test));
        }
        File.WriteAllText(Path.Combine(output, "paired_differences.txt"), pairs.ToString());
        File.WriteAllText(Path.Combine(output, "results.csv"), table.ToString());
        File.WriteAllText(Path.Combine(output, "learning_curve.csv"), curve.ToString());
    }
}
