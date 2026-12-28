using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Thoth.AI;

/// <summary>
/// How long one day takes for 10, 50 and 100 villagers, and how much memory they need. The people are copies of ours with
/// a street of their own, so nobody is new: it measures the time and says nothing about whether such a village is alive.
/// dotnet run -c Release --project Tools/ScaleBench     (in the project folder; about a minute)
/// </summary>
internal static class ScaleBench
{
    private const string Data = "Assets/_project/AI/Data/Resources/ThothAI/";

    private static void Main()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Console.WriteLine($"{Environment.ProcessorCount} threads, .NET {Environment.Version}, one thread used");
        Console.WriteLine("daily life: people, one day of 400 s with 10 steps a second (ms), for each step (ms), the slowest step of that day (ms), memory (KB)");
        // The very first run is slower, because the program is still being compiled.
        var print = Console.Out;
        Console.SetOut(TextWriter.Null);
        Life(10);
        Strike(10);
        Console.SetOut(print);
        foreach (int count in new[] { 10, 50, 100 })
            Life(count);
        Console.WriteLine("the strike: villagers, one day (ms), memory (KB)");
        foreach (int count in new[] { 10, 50, 100 })
            Strike(count);
    }

    private static string Read(string file) => File.ReadAllText(Data + file);

    private static void Life(int count)
    {
        var json = JsonNode.Parse(Read("life.json"))!;
        var weights = JsonNode.Parse(Read("learned_life.json"))!;
        var first = json["people"]!.AsArray().Select(person => person!.ToJsonString()).ToList();
        int anchors = json["anchors"]!.AsArray().Count;
        var people = new JsonArray();
        for (int i = 0; i < count - anchors; i++)
        {
            var person = JsonNode.Parse(first[i % first.Count])!;
            int copy = i / first.Count;
            string id = (string)person["id"]!;
            if (copy > 0)
            {
                person["id"] = id + copy;
                weights["people"]![id + copy] = JsonNode.Parse(weights["people"]![id]!.ToJsonString());
                foreach (var place in person["day"]!.AsArray().Append(person["home"]))
                    place!["x"] = (double)place["x"]! + 6 * copy;
            }
            people.Add(person);
        }
        if (count - anchors < first.Count)
        {
            // Fewer people than ours: the friendships of the others go, too.
            var ids = people.Select(person => (string)person!["id"]!).Concat(json["anchors"]!.AsArray().Select(person => (string)person!["id"]!)).ToHashSet();
            var bonds = json["bonds"]!.AsArray().Where(bond => ids.Contains((string)bond![0]!) && ids.Contains((string)bond[1]!)).Select(bond => JsonNode.Parse(bond!.ToJsonString())).ToArray();
            json["bonds"] = new JsonArray(bonds);
        }
        json["people"] = people;
        string script = json.ToJsonString(), learned = weights.ToJsonString();

        long before = GC.GetTotalMemory(true);
        var life = new LifeSimulation(LifeScript.Parse(script), 1);
        life.GoOnLearning(LearnedLife.Parse(learned));
        // The first two days only warm up. Then the middle one of five days counts.
        Walk(life, null);
        Walk(life, null);
        var days = new List<(double day, double slowest)>();
        for (int i = 0; i < 5; i++)
        {
            var steps = new List<double>();
            var watch = Stopwatch.StartNew();
            Walk(life, steps);
            days.Add((watch.Elapsed.TotalMilliseconds, steps.Max()));
        }
        var (day, slowest) = days.OrderBy(item => item.day).ElementAt(2);
        long after = GC.GetTotalMemory(true);
        Console.WriteLine($"{life.People.Count}, {day:0} (from {days.Min(item => item.day):0} to {days.Max(item => item.day):0}), {day / 4000:0.000}, {slowest:0.00}, {(after - before) / 1024}");
        GC.KeepAlive(life);
    }

    private static void Walk(LifeSimulation life, List<double> steps)
    {
        for (double time = 0; time < 400; time += 0.1)
        {
            long start = Stopwatch.GetTimestamp();
            life.Step(0.1);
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
                double part = Math.Min(0.13, left - stop) / left;
                person.Place = new Spot(person.Place.X + (person.Goal.X - person.Place.X) * part, person.Place.Z + (person.Goal.Z - person.Place.Z) * part);
            }
            steps?.Add((Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
        }
    }

    private static void Strike(int count)
    {
        var json = JsonNode.Parse(Read("villagers.json"))!;
        var list = json["villagers"]!.AsArray();
        var five = list.Where(item => item!["society"] != null).Select(item => item!.ToJsonString()).ToList();
        var many = new JsonArray();
        for (int i = 0; i < count; i++)
        {
            var villager = JsonNode.Parse(five[i % five.Count])!;
            if (i >= five.Count)
                villager["id"] = (string)villager["id"]! + i / five.Count;
            many.Add(villager);
        }
        json["villagers"] = many;
        var tuning = Tuning.Parse(Read("tuning.json"));
        var words = Concept.ParseFile(Read("concepts.json"));
        var profiles = VillagerProfile.ParseFile(json.ToJsonString());
        long before = GC.GetTotalMemory(true);
        var society = new VillageSociety(tuning, profiles.Select(profile => new VillagerBrain(tuning, profile, words)).ToList());
        foreach (var agent in society.Agents)
            for (int lesson = 0; lesson < 3; lesson++)
            {
                agent.Mind.Lexicon.Teach(SeedGlyphs.Figure, "hungry");
                agent.Mind.Lexicon.Teach(SeedGlyphs.ThreeBars, "many");
            }
        society.NextDay(false);
        var watch = Stopwatch.StartNew();
        for (int day = 0; day < 9; day++)
            society.NextDay(false);
        double time = watch.Elapsed.TotalMilliseconds / 9;
        Console.WriteLine($"{society.Agents.Count}, {time:0.0}, {(GC.GetTotalMemory(true) - before) / 1024}");
        GC.KeepAlive(society);
    }
}
