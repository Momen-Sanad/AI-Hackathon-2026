using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Thoth.AI;

/// <summary>
/// Makes the examples that our own small scribe learns from, and tests it afterwards. Run in the project folder:
/// dotnet run -c Release --project Tools/ScribeTraining -- data [folder]        then train.py
/// dotnet run -c Release --project Tools/ScribeTraining -- test [folder] [little_scribe.bytes]
/// The examples are not history and not the text of another model: made-up games, and lines put together from our own
/// phrases. Ma'at read every line before it was allowed into the examples.
/// </summary>
internal static class ScribeTraining
{
    private static readonly string[] Ids = { "meryt", "amennakht", "tomb_worker", "water_carrier", "gardener" };
    private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
    {
        ["meryt"] = "Meryt", ["amennakht"] = "Amennakht", ["tomb_worker"] = "Tomb worker", ["water_carrier"] = "Water carrier", ["gardener"] = "Gardener"
    };

    private static async Task Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        string folder = args.Length > 1 ? args[1] : Path.Combine("Tools", "ScribeTraining");
        if (args[0] == "data")
            Make(folder);
        else
            await Test(folder, args[2]);
    }

    /// <summary>A tenth of all notes is never trained with, whatever game they come from.</summary>
    private static bool IsForTest(string notes)
    {
        uint hash = 2166136261;
        foreach (char letter in notes)
            hash = (hash ^ letter) * 16777619;
        return hash % 10 == 0;
    }

    // ---------------------------------------------------------------- Examples

    private static void Make(string folder)
    {
        var random = new Random(1);
        int kept = 0, held = 0, refused = 0;
        using var file = new StreamWriter(Path.Combine(folder, "examples.txt"), false, new UTF8Encoding(false)) { NewLine = "\n" };
        for (int game = 0; game < 60000; game++)
        {
            var request = MadeUpGame(random);
            var maat = new MaatVerifier(request);
            foreach (var events in ScribeFallback.Choose(request))
            {
                string notes = ScribeClient.Notes(request, events);
                if (IsForTest(notes))
                {
                    held++;
                    continue;
                }
                string line = Phrase(request, events, random);
                if (ScribeWriter.WhyNot(maat.CheckEnglish(line, events.Select(item => item.Id)), events) is { } reason)
                {
                    if (refused++ < 5)
                        Console.WriteLine($"Ma'at refused an example: {line} ({reason})");
                    continue;
                }
                kept++;
                file.WriteLine(notes.Replace("\n", "|") + "\t" + line);
            }
        }
        Console.WriteLine($"{kept} examples, {held} kept back for the test, {refused} refused by Ma'at");
    }

    private static ScribeRequest MadeUpGame(Random random)
    {
        var events = new List<ScribeEvent>();
        void Add(int day, string who, string action, string target = null, string word = null, string reason = null) =>
            events.Add(new ScribeEvent("e" + (events.Count + 1), day, who, action, target, word, reason));
        string Any(params string[] without) => Ids.Except(without).OrderBy(_ => random.Next()).First();
        var words = ScribeFallback.ArabicWords.Keys.ToList();
        int late = 1 + random.Next(random.Next(2) == 0 ? 8 : 40);
        if (random.Next(3) > 0)
        {
            string pupil = Any();
            Add(1 + random.Next(late), pupil, ScribeEvent.Understood, random.Next(5) == 0 ? Any(pupil) : ScribeRequest.Player, words[random.Next(words.Count)]);
        }
        if (random.Next(4) > 0)
        {
            string teacher = Any();
            Add(1 + random.Next(late + 6), Any(teacher), ScribeEvent.TaughtBy, teacher, words[random.Next(words.Count)]);
        }
        bool saysWhen = random.Next(6) > 0;
        if (saysWhen)
            Add(late, "village", ScribeEvent.WagesLate);
        string Reason(int day) => saysWhen && random.Next(2) == 0 ? null : day == late ? "rations are a day late" : $"rations are {day - late + 1} days late";
        if (random.Next(8) > 0)
        {
            int day = late + random.Next(random.Next(3) == 0 ? 18 : 8);
            string who = Any(), action = new[] { ScribeEvent.SharesFood, ScribeEvent.BorrowsGrain, ScribeEvent.Complains, ScribeEvent.Works }[random.Next(4)];
            bool withOther = action == ScribeEvent.SharesFood || action == ScribeEvent.BorrowsGrain;
            Add(day, who, action, withOther ? Any(who) : null, null, Reason(day));
        }
        int joins = late + 1 + random.Next(random.Next(3) == 0 ? 18 : 9);
        foreach (string who in Ids.OrderBy(_ => random.Next()).Take(random.Next(5) == 0 ? random.Next(5) : 5))
        {
            Add(joins, who, ScribeEvent.JoinsStrike, null, null, Reason(joins));
            joins += random.Next(2) == 0 ? 0 : 1 + random.Next(4);
        }
        return new ScribeRequest(Names, events);
    }

    /// <summary>One of many true ways to say it, from the phrases that the scribe of the game has always been allowed.</summary>
    private static string Phrase(ScribeRequest request, IReadOnlyList<ScribeEvent> events, Random random)
    {
        string One(params string[] ways) => ways[random.Next(ways.Length)];
        string Capital(string text) => char.ToUpperInvariant(text[0]) + text.Substring(1);
        int day = events.Max(item => item.Day), late = request.DaysLate(day);
        var today = events.Where(item => item.Day == day).ToList();
        var first = today[0];
        var people = today.Select(item => item.Who).Distinct().ToList();
        var called = people.Select(id => request.Villagers.ContainsKey(id) ? ScribeFallback.Called(request, id) : id).ToList();
        string who = called.Count < 2 ? called[0] : string.Join(", ", called.Take(called.Count - 1)) + " and " + called[called.Count - 1];
        string other = first.Target == null ? null : ScribeFallback.Called(request, first.Target);
        string own = people.Count > 1 ? "their" : people[0] == "meryt" ? "her" : "his", they = people[0] == "meryt" ? "She" : "He";
        string start = $"Day {day}. ", word = $"the word \"{first.Word}\"";
        string grain = $"The grain was {ScribeFallback.Number(late)} {(late == 1 ? "day" : "days")} late.";
        switch (first.Action)
        {
            case ScribeEvent.WagesLate:
                return start + One("The grain did not come.", "No grain came.", "No grain came.", "The grain did not arrive.");
            case ScribeEvent.Understood:
            case ScribeEvent.TaughtBy:
                return start + One($"{Capital(who)} learned {word} from {other}.", $"{Capital(other)} taught {who} {word}.",
                    $"{Capital(word)} passed from {other} to {who}.", $"{Capital(word)} passed from {other} to {who}.");
            case ScribeEvent.SharesFood:
            case ScribeEvent.BorrowsGrain:
            case ScribeEvent.Complains:
            case ScribeEvent.Works:
                string deed = first.Action == ScribeEvent.SharesFood ? One($"{Capital(who)} shared {own} food with {other}.", $"{Capital(who)} gave food to {other}.")
                    : first.Action == ScribeEvent.BorrowsGrain ? One($"{Capital(who)} borrowed grain from {other}.", $"{Capital(who)} borrowed some grain from {other}.")
                    : first.Action == ScribeEvent.Complains ? One($"{Capital(who)} complained.", $"{Capital(who)} spoke out.")
                    : One($"{Capital(who)} worked.", $"{Capital(who)} went to work.", $"{Capital(who)} kept working.");
                return start + (late == 0 || random.Next(2) == 0 ? deed : random.Next(3) == 0 ? $"{grain} {deed}" : $"{deed} {grain}");
            default:
                string stops = One($"put down {own} tools", $"laid down {own} tools", $"left {own} work", "stopped work");
                var all = events.Where(item => item.Action == ScribeEvent.JoinsStrike).ToList();
                if (all.Count > request.Villagers.Count / 2)
                    return start + $"{Capital(who)} {stops}. " + (all.Count == request.Villagers.Count
                        ? One("All five had stopped work.", "Everybody had stopped work.") : $"{Capital(ScribeFallback.Number(all.Count))} of the five had stopped work.");
                bool isFirst = people.Count == 1 && request.Strikers(day).Count == 1;
                string line = !isFirst ? $"{Capital(who)} {stops}."
                    : One($"{Capital(who)} was the first to {One($"put down {own} tools", $"lay down {own} tools", $"leave {own} work", "stop work")}.",
                        $"{Capital(who)} {One($"put down {own} tools", $"laid down {own} tools")}. {they} was the first to stop work.");
                return start + line + (late > 0 && random.Next(5) > 0 ? " " + grain : "");
        }
    }

    // ---------------------------------------------------------------- Test

    private static async Task Test(string folder, string model)
    {
        var scribe = LittleScribe.Parse(File.ReadAllBytes(model));
        var writer = new ScribeWriter(scribe);
        var seen = new HashSet<string>(File.ReadLines(Path.Combine(folder, "examples.txt")).Select(line => line.Split('\t')[0].Replace("|", "\n")));
        var report = new StringBuilder();
        void Say(string text)
        {
            Console.WriteLine(text);
            report.Append(text).Append('\n');
        }
        Say($"{scribe.Name}: {scribe.Weights} weights, {new FileInfo(model).Length / 1024} KB");
        var random = new Random(2_000_000);
        var games = new List<(string kind, List<ScribeRequest> requests)>
        {
            ("made-up games", Enumerable.Range(0, 1000).Select(_ => MadeUpGame(random)).ToList()),
            ("games of the village in our game", Enumerable.Range(1000, 200).Select(VillageGame).Where(game => game != null).ToList())
        };
        foreach (var (kind, requests) in games)
        {
            int lines = 0, accepted = 0, newNotes = 0, newAccepted = 0, sameAsTemplate = 0;
            var why = new Dictionary<string, int>();
            var times = new List<double>();
            var ways = new HashSet<string>();
            string example = null;
            foreach (var request in requests)
            {
                var record = await writer.Write(request);
                var chosen = ScribeFallback.Choose(request);
                var templates = ScribeFallback.Write(request);
                times.Add(record.Seconds);
                for (int i = 0; i < record.Lines.Count; i++)
                {
                    bool good = record.Lines[i].EnglishBy == ScribeAuthor.Model, isNew = !seen.Contains(ScribeClient.Notes(request, chosen[i]));
                    lines++;
                    accepted += good ? 1 : 0;
                    newNotes += isNew ? 1 : 0;
                    newAccepted += isNew && good ? 1 : 0;
                    sameAsTemplate += good && record.Lines[i].English == templates.Lines[i].English ? 1 : 0;
                    ways.Add(record.Lines[i].English);
                    if (!good)
                    {
                        why[record.Lines[i].Rejected] = why.TryGetValue(record.Lines[i].Rejected, out int count) ? count + 1 : 1;
                        example ??= $"{record.Lines[i].RejectedEnglish}  ({record.Lines[i].Rejected}) for {ScribeClient.Notes(request, chosen[i]).Replace("\n", "|")}";
                    }
                }
            }
            times.Sort();
            Say($"\n{kind}: {requests.Count} games, {lines} lines, {accepted} accepted by Ma'at ({100.0 * accepted / lines:0.0}%), {lines - accepted} replaced");
            Say($"   notes that were never in the training: {newNotes}, accepted {newAccepted} ({100.0 * newAccepted / Math.Max(1, newNotes):0.0}%)");
            Say($"   {100.0 * sameAsTemplate / lines:0}% are word for word the template; {ways.Count} different lines");
            Say($"   seconds for one record: median {times[times.Count / 2]:0.000}, slowest {times[times.Count - 1]:0.000}");
            if (example != null)
                Say($"   refused, for example: {example}");
        }
        foreach (var line in (await writer.Write(VillageGame(1234))).Lines)
            Say("   " + line.English);
        File.WriteAllText(Path.Combine(folder, "results.txt"), report.ToString());
    }

    /// <summary>The village of the game plays its own days, with another seed each time, and the story's log is read.</summary>
    private static ScribeRequest VillageGame(int seed)
    {
        string data = Path.Combine("Assets", "_project", "AI", "Data", "Resources", "ThothAI"), text = File.ReadAllText(Path.Combine(data, "tuning.json"));
        int society = text.IndexOf("\"society\"", StringComparison.Ordinal);
        var tuning = Tuning.Parse(text.Substring(0, society) + text.Substring(society).Replace("\"seed\": 1", "\"seed\": " + seed));
        var concepts = Concept.ParseFile(File.ReadAllText(Path.Combine(data, "concepts.json")));
        var village = new VillageSociety(tuning, VillagerProfile.ParseFile(File.ReadAllText(Path.Combine(data, "villagers.json")))
            .Where(profile => profile.Society != null).Select(profile => new VillagerBrain(tuning, profile, concepts)).ToList());
        var log = new StoryLog();
        var meryt = village.Find("meryt");
        // Sometimes the player taught only some of the words, so the strike comes later.
        foreach (var (word, sign, chance) in new[] { ("water", "g_wave", 1), ("hungry", "g_figure", seed % 3), ("many", "g_three_bars", seed % 4) })
            for (int lesson = 0; chance > 0 && lesson < 5 && !village.Knows(meryt, word); lesson++)
                meryt.Mind.Lexicon.Teach(sign, word);
        for (int day = 1; day <= 25 && village.Joined < 5; day++)
            log.DayPassed(village.NextDay(day <= seed % 6), village.Agents);
        return StoryScribe.Ask(log, village.Agents.ToDictionary(agent => agent.Id, agent => agent.Name));
    }
}
