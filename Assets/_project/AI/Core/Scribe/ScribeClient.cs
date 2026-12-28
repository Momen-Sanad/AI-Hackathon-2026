using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Thoth.AI
{
    /// <summary>What the local model is asked with.</summary>
    public sealed class ScribeSettings
    {
        /// <summary>The number and not "localhost": some runtimes try the IPv6 address first and lose seconds.</summary>
        public string Address = "http://127.0.0.1:11434";
        public string Model = "qwen3.5:4b";
        public double LimitSeconds = 10;
        public double Temperature = 0.3;
        public int Seed = 29;
        /// <summary>When false, the model writes English only and the Arabic comes from the templates.</summary>
        public bool ModelWritesArabic = false;
        /// <summary>How long Ollama keeps the model in memory after a call.</summary>
        public string KeepAlive = "30m";
    }

    /// <summary>One line as the model wrote it. Nobody has checked it yet.</summary>
    public sealed class ModelLine
    {
        public string English { get; }
        public string Arabic { get; }
        public IReadOnlyList<string> Events { get; }

        public ModelLine(string english, string arabic, IReadOnlyList<string> events)
        {
            English = english;
            Arabic = arabic;
            Events = events;
        }
    }

    /// <summary>Asks a language model on this computer, through Ollama. Nothing leaves the computer.</summary>
    public sealed class ScribeClient
    {
        // One for the whole game, as Microsoft advises. The time limit is kept by the caller.
        // Made at the first call: a browser has no such client, and our own small model never needs one.
        private static HttpClient http;
        private static HttpClient Http => http ??= new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = Timeout.InfiniteTimeSpan };

        private static readonly ScribeRequest Practice = new ScribeRequest(new Dictionary<string, string> { ["meryt"] = "Meryt" },
            new[] { new ScribeEvent("e1", 1, "meryt", ScribeEvent.Complains), new ScribeEvent("e2", 2, "village", ScribeEvent.WagesLate) });

        public ScribeSettings Settings { get; }

        public ScribeClient(ScribeSettings settings = null) => Settings = settings ?? new ScribeSettings();

        /// <summary>
        /// Loads the model and lets it write one short record that nobody sees. Call it early, for example when the game
        /// starts: the very first answer can take a minute, because the graphics card prepares itself for the model, and
        /// only asking Ollama to load it does not do that. Returns false when there is no server or no model.
        /// </summary>
        public Task<bool> WarmUp(CancellationToken cancel = default) => Task.Run(async () =>
        {
            try
            {
                await Post(Body(Practice, ScribeFallback.Choose(Practice)), cancel).ConfigureAwait(false);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        });

        /// <summary>Asks for one line for each group of events. Throws when the answer is late, broken or missing.</summary>
        public async Task<IReadOnlyList<ModelLine>> Ask(ScribeRequest request, IReadOnlyList<IReadOnlyList<ScribeEvent>> chosen,
            CancellationToken cancel)
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            // On another thread, and raced against the clock: not every runtime stops a slow download when it is told to.
            var call = Task.Run(() => Post(Body(request, chosen), stop.Token), stop.Token);
            var clock = Task.Delay(TimeSpan.FromSeconds(Settings.LimitSeconds), stop.Token);
            var done = await Task.WhenAny(call, clock).ConfigureAwait(false);
            stop.Cancel();
            if (done != call)
            {
                _ = call.ContinueWith(late => late.Exception, TaskContinuationOptions.OnlyOnFaulted);
                cancel.ThrowIfCancellationRequested();
                throw new TimeoutException($"The model needed more than {Settings.LimitSeconds} seconds.");
            }
            return Read(await call.ConfigureAwait(false));
        }

        private async Task<string> Post(string body, CancellationToken cancel)
        {
            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            using var answer = await Http.PostAsync(Settings.Address.TrimEnd('/') + "/api/chat", content, cancel).ConfigureAwait(false);
            byte[] bytes = await answer.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            string text = Encoding.UTF8.GetString(bytes);
            if (!answer.IsSuccessStatusCode)
                throw new HttpRequestException($"Ollama answered {(int)answer.StatusCode}: {(text.Length > 200 ? text.Substring(0, 200) : text)}");
            return text;
        }

        internal static IReadOnlyList<ModelLine> Read(string answer)
        {
            string written = JsonValue.Parse(answer, "ollama")["message"]["content"].AsString();
            return JsonValue.Parse(written, "model")["lines"].Items.Select(line => new ModelLine(line["english"].AsString(),
                line.Find("arabic") is { IsNull: false } arabic ? arabic.AsString() : null,
                line["events"].Items.Select(id => id.AsString()).ToList())).ToList();
        }

        internal string Body(ScribeRequest request, IReadOnlyList<IReadOnlyList<ScribeEvent>> chosen) => new JsonText()
            .Open('{').Name("model").Value(Settings.Model).Name("messages").Open('[')
            .Open('{').Name("role").Value("system").Name("content").Value(Instructions()).Close('}')
            .Open('{').Name("role").Value("user").Name("content").Value(Facts(request, chosen)).Close('}')
            .Close(']').Name("stream").Value(false).Name("think").Value(false).Name("keep_alive").Value(Settings.KeepAlive)
            .Name("format").Raw(Schema(chosen.Count)).Name("options").Raw(Options(chosen.Count)).Close('}').ToString();

        // The size of the context must be the same in every call, or Ollama loads the model again.
        private string Options(int lines) => new JsonText().Open('{').Name("temperature").Value(Settings.Temperature)
            .Name("seed").Value(Settings.Seed).Name("num_ctx").Value(4096)
            .Name("num_predict").Value(Math.Max(1, lines) * (Settings.ModelWritesArabic ? 220 : 110)).Close('}').ToString();

        private string Schema(int lines)
        {
            const string text = "{\"type\":\"string\"}";
            return "{\"type\":\"object\",\"properties\":{\"lines\":{\"type\":\"array\",\"minItems\":" + lines + ",\"maxItems\":" + lines
                   + ",\"items\":{\"type\":\"object\",\"properties\":{\"events\":{\"type\":\"array\",\"items\":" + text + "},\"english\":" + text
                   + (Settings.ModelWritesArabic ? ",\"arabic\":" + text : "") + "},\"required\":[\"events\",\"english\""
                   + (Settings.ModelWritesArabic ? ",\"arabic\"" : "") + "]}}},\"required\":[\"lines\"]}";
        }

        private string Instructions() =>
            "You are a scribe in an Egyptian workers' village, around 1157 BCE. You get notes and write the record. "
            + "For each entry write exactly one line, in the same order, and copy all its event IDs.\n"
            + "Voice: plain, short and dry, in the past tense. One or two short sentences after \"Day N.\" Never tell another entry.\n"
            + "Every line is checked. A line with anything that is not in its notes is thrown away: no feelings, no reasons, no thoughts, "
            + "no weather, no places, no speech. Never use \"so\", \"not\", \"others\" or \"was hungry\".\n"
            + "Choose among these phrases, and do not always take the same:\n"
            + "- a word: X learned the word \"W\" from Y / Y taught X the word \"W\" / The word \"W\" passed from Y to X\n"
            + "- the grain: The grain did not come / No grain came\n"
            + "- food: X shared his (her) food with Y / X gave food to Y\n"
            + "- borrowing: X borrowed grain from Y\n"
            + "- complaining: X complained / X spoke out\n"
            + "- stopping: X put down his (her) tools / X and Y laid down their tools / X left his (her) work / X and Y stopped work\n"
            + "- the first: X was the first to put down his (her) tools / X was the first to stop work\n"
            + "- how many: Three of the five had stopped work\n"
            + "- lateness: The grain was five days late\n"
            + "Meryt is a woman. All others are men.\n"
            + "Examples:\n"
            + "Day 9. The tomb worker put down his tools. The grain was five days late.\n"
            + "Day 3. The word \"sun\" passed from the gardener to Meryt.\n"
            + "Day 16. The gardener and Amennakht laid down their tools. Four of the five had stopped work."
            + (Settings.ModelWritesArabic
                ? "\nAlso write each line in natural Egyptian Arabic (عامية مصرية), short enough for a subtitle, saying the same thing. Names: Meryt ميريت, "
                  + "Amennakht أمون نخت, tomb worker عامل المقابر, water carrier السقا, gardener الجنايني, stranger الغريب. "
                  + "Example: \"يوم 9: عامل المقابر ساب شغله. القمح متأخر 5 أيام.\""
                : "");

        /// <summary>The facts of each line as short notes, so the model has nothing to guess and no sentence to copy.</summary>
        private static string Facts(ScribeRequest request, IReadOnlyList<IReadOnlyList<ScribeEvent>> chosen)
        {
            var text = new StringBuilder();
            for (int i = 0; i < chosen.Count; i++)
            {
                text.Append("Entry ").Append(i + 1).Append(". events: ").Append(string.Join(", ", chosen[i].Select(item => item.Id)))
                    .Append(". ").Append(Notes(request, chosen[i]));
            }
            return text.ToString();
        }

        /// <summary>The notes about one line: the day, and what happened on it.</summary>
        internal static string Notes(ScribeRequest request, IReadOnlyList<ScribeEvent> events)
        {
            int day = events.Max(item => item.Day), late = request.DaysLate(day);
            var text = new StringBuilder().Append("Day ").Append(day).Append('\n');
            // Those who stopped work on earlier days are only counted, so the model does not tell them again.
            foreach (var group in events.Where(item => item.Day == day).GroupBy(item => (item.Action, item.Target)))
                text.Append("- ").Append(Note(request, group.ToList())).Append('\n');
            var strikers = events.Where(item => item.Action == ScribeEvent.JoinsStrike).ToList();
            if (strikers.Count == 1 && request.Strikers(day).Count == 1)
                text.Append("- the first of all to stop work\n");
            if (strikers.Count > request.Villagers.Count / 2)
                text.Append("- count: ").Append(ScribeFallback.Number(strikers.Count)).Append(" of the ")
                    .Append(ScribeFallback.Number(request.Villagers.Count)).Append(" had stopped work\n");
            else if (late > 0 && events[0].Action != ScribeEvent.WagesLate)
                text.Append("- grain: ").Append(ScribeFallback.Number(late)).Append(late == 1 ? " day late\n" : " days late\n");
            return text.ToString();
        }

        private static string Note(ScribeRequest request, List<ScribeEvent> events)
        {
            string who = string.Join(" and ", events.Select(item => item.Who).Distinct()
                .Select(id => request.Villagers.ContainsKey(id) ? ScribeFallback.Called(request, id) : id));
            string other = events[0].Target == null ? "" : ScribeFallback.Called(request, events[0].Target);
            switch (events[0].Action)
            {
                case ScribeEvent.WagesLate:
                    return "the grain: did not come";
                case ScribeEvent.Understood:
                case ScribeEvent.TaughtBy:
                    return $"new word: \"{events[0].Word}\"; learned by: {who}; taught by: {other}";
                case ScribeEvent.SharesFood:
                    return $"food; given by: {who}; to: {other}";
                case ScribeEvent.BorrowsGrain:
                    return $"grain; borrowed by: {who}; from: {other}";
                case ScribeEvent.Complains:
                    return $"complained: {who}";
                case ScribeEvent.Works:
                    return $"worked: {who}";
                default:
                    return $"stopped work: {who}";
            }
        }
    }
}
