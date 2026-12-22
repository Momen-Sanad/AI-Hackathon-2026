using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Thoth.AI;

/// <summary>
/// Lets a local model write the record of every example game and says how long it took and what Ma'at replaced.
/// dotnet run -c Release --project Tools/ScribeBench -- ../examples gemma4:e2b-it-qat [output folder] [arabic] [limit in seconds]
/// </summary>
internal static class ScribeBench
{
    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (args.Length < 2)
        {
            Console.WriteLine("Usage: ScribeBench <folder with game_XX.json> <model> [output folder] [arabic] [limit in seconds]");
            return 1;
        }
        string output = args.Length > 2 && args[2] != "arabic" ? args[2] : null;
        var settings = new ScribeSettings { Model = args[1], ModelWritesArabic = args.Contains("arabic") };
        if (double.TryParse(args[args.Length - 1], NumberStyles.Float, CultureInfo.InvariantCulture, out double limit))
            settings.LimitSeconds = limit;
        var writer = new ScribeWriter(settings);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        bool ready = await writer.WarmUp();
        Console.WriteLine(ready ? $"{settings.Model} loaded in {clock.Elapsed.TotalSeconds:0.0} s" : $"{settings.Model} is not there. Every record will be the fallback.");
        if (output != null)
            Directory.CreateDirectory(output);

        var records = new List<ScribeRecord>();
        foreach (string file in Directory.GetFiles(args[0], "game_*.json").OrderBy(name => name, StringComparer.Ordinal))
        {
            var record = await writer.Write(ScribeRequest.Parse(File.ReadAllText(file)));
            records.Add(record);
            Console.WriteLine($"\n{Path.GetFileNameWithoutExtension(file)}  {record.Seconds:0.0} s  accepted {record.Accepted}, replaced {record.Replaced}  {record.Problem}");
            foreach (var line in record.Lines)
            {
                Console.WriteLine($"  {(line.EnglishBy == ScribeAuthor.Model ? "model   " : "template")} {line.English}");
                Console.WriteLine($"  {(line.ArabicBy == ScribeAuthor.Model ? "model   " : "template")} {line.Arabic}");
                if (line.Rejected != null)
                    Console.WriteLine($"           REPLACED: {line.RejectedEnglish}\n           BECAUSE:  {line.Rejected}");
            }
            if (output != null)
                File.WriteAllText(Path.Combine(output, Path.GetFileNameWithoutExtension(file).Replace("game", "record") + ".json"), record.ToJson());
        }
        int lines = records.Sum(record => record.Lines.Count);
        var times = records.Select(record => record.Seconds).OrderBy(time => time).ToList();
        Console.WriteLine($"\nSUMMARY {settings.Model}: {records.Count} games, {lines} lines, {records.Sum(record => record.Accepted)} by the model, "
                          + $"{records.Sum(record => record.Replaced)} replaced by Ma'at, {records.Count(record => record.Problem != null)} games without an answer, "
                          + $"Arabic by the model {records.Sum(record => record.Lines.Count(line => line.ArabicBy == ScribeAuthor.Model))}, "
                          + $"seconds: median {times[times.Count / 2]:0.0}, slowest {times[times.Count - 1]:0.0}");
        return 0;
    }
}
