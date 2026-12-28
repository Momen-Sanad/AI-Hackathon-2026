using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Thoth.AI
{
    /// <summary>
    /// The one entry point for the game. The templates write a true record first. Then the model may write each line more
    /// freely, and Ma'at decides line by line which of the two goes on the stone. Whatever goes wrong, there is a record.
    /// </summary>
    public sealed class ScribeWriter
    {
        private readonly ScribeClient client;
        private readonly LittleScribe little;
        private readonly bool hasThreads = true;

        /// <summary>Our own small model writes. This is what the game uses.</summary>
        /// <param name="hasThreads">False in a browser, where a task on another thread would never run. Then one line is written per frame.</param>
        public ScribeWriter(LittleScribe little, bool hasThreads = true)
        {
            this.little = little ?? throw new ArgumentNullException(nameof(little));
            this.hasThreads = hasThreads;
        }

        /// <summary>A large model behind Ollama writes. Only Tools/ScribeBench still uses it, to compare the two.</summary>
        public ScribeWriter(ScribeSettings settings = null) => client = new ScribeClient(settings);

        /// <summary>Loads the model early, so that the record itself is quick. See <see cref="ScribeClient.WarmUp"/>.</summary>
        public Task<bool> WarmUp(CancellationToken cancel = default) => little != null ? Task.FromResult(true) : client.WarmUp(cancel);

        /// <summary>
        /// Never throws for a problem with the model, and never takes longer than the limit in the settings. A cancelled
        /// call returns the templates at once.
        /// </summary>
        public async Task<ScribeRecord> Write(ScribeRequest request, CancellationToken cancel = default)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));
            var clock = Stopwatch.StartNew();
            var chosen = ScribeFallback.Choose(request);
            var lines = chosen.Select(events => ScribeFallback.Tell(request, events)).ToList();
            string model = little?.Name ?? client.Settings.Model, problem = null;
            if (chosen.Count == 0)
                return new ScribeRecord(lines, null, clock.Elapsed.TotalSeconds, "nothing happened that can be told");
            try
            {
                // Without threads the rest has to come back to the caller's own thread, so no ConfigureAwait there.
                var written = little == null ? await client.Ask(request, chosen, cancel).ConfigureAwait(false)
                    : hasThreads ? await Task.Run(() => Write(little, request, chosen, cancel), cancel).ConfigureAwait(false)
                    : await WriteSlowly(little, request, chosen, cancel);
                lines = Judge(request, chosen, lines, written);
            }
            catch (OperationCanceledException)
            {
                problem = "cancelled";
            }
            catch (Exception error)
            {
                problem = $"{error.GetType().Name}: {error.Message}";
            }
            return new ScribeRecord(lines, model, clock.Elapsed.TotalSeconds, problem);
        }

        private static List<ModelLine> Write(LittleScribe little, ScribeRequest request, IReadOnlyList<IReadOnlyList<ScribeEvent>> chosen,
            CancellationToken cancel)
        {
            var random = new Random(29);
            var lines = new List<ModelLine>();
            foreach (var events in chosen)
            {
                cancel.ThrowIfCancellationRequested();
                lines.Add(Line(little, request, events, random));
            }
            return lines;
        }

        /// <summary>The same lines on the caller's own thread, with a frame between them.</summary>
        private static async Task<List<ModelLine>> WriteSlowly(LittleScribe little, ScribeRequest request,
            IReadOnlyList<IReadOnlyList<ScribeEvent>> chosen, CancellationToken cancel)
        {
            var random = new Random(29);
            var lines = new List<ModelLine>();
            foreach (var events in chosen)
            {
                await Task.Yield();
                cancel.ThrowIfCancellationRequested();
                lines.Add(Line(little, request, events, random));
            }
            return lines;
        }

        private static ModelLine Line(LittleScribe little, ScribeRequest request, IReadOnlyList<ScribeEvent> events, Random random) =>
            new ModelLine(little.Write(ScribeClient.Notes(request, events), 0.3, random) ?? "", null, events.Select(item => item.Id).ToList());

        /// <summary>Lets Ma'at choose between each line of the model and its template.</summary>
        internal static List<ScribeLine> Judge(ScribeRequest request, IReadOnlyList<IReadOnlyList<ScribeEvent>> chosen,
            IReadOnlyList<ScribeLine> templates, IReadOnlyList<ModelLine> written)
        {
            var maat = new MaatVerifier(request);
            var verdicts = written.Select(item => maat.CheckEnglish(item.English, item.Events)).ToList();
            // First the line in the same place. If a model skipped or added a line, the right one may stand elsewhere.
            var used = new HashSet<int>();
            var places = new List<int>();
            for (int i = 0; i < templates.Count; i++)
            {
                int found = Enumerable.Range(0, written.Count).OrderBy(at => at == i ? 0 : 1)
                    .Where(at => !used.Contains(at) && WhyNot(verdicts[at], chosen[i]) == null).DefaultIfEmpty(-1).First();
                used.Add(found);
                places.Add(found);
            }
            var result = new List<ScribeLine>();
            for (int i = 0; i < templates.Count; i++)
            {
                var template = templates[i];
                int found = places[i];
                if (found < 0)
                {
                    result.Add(i < written.Count && !used.Contains(i)
                        ? template.Replacing(WhyNot(verdicts[i], chosen[i]), written[i].English)
                        : template.Replacing("the model did not write this line", null));
                    continue;
                }
                var line = written[found];
                var verdict = verdicts[found];
                // The Arabic has to tell the same events. If it does not, only the Arabic is replaced.
                bool sameInArabic = line.Arabic != null
                                    && maat.CheckArabic(line.Arabic, line.Events).Events.SequenceEqual(verdict.Events);
                result.Add(new ScribeLine(line.English.Trim(), sameInArabic ? line.Arabic.Trim() : template.Arabic, template.Events,
                    ScribeAuthor.Model, sameInArabic ? ScribeAuthor.Model : ScribeAuthor.Template));
            }
            return result;
        }

        /// <summary>
        /// Why a line cannot stand for these events, or null. A true line about something else would leave a hole in the story,
        /// or tell one thing twice.
        /// </summary>
        internal static string WhyNot(Verdict verdict, IReadOnlyList<ScribeEvent> events) =>
            !verdict.Passed ? verdict.Reason
            : !Needed(events).All(verdict.Events.Contains) ? "it is true, but it leaves out what this line is for"
            : verdict.Events.Any(id => events.All(item => item.Id != id)) ? "it is true, but it belongs to another line" : null;

        /// <summary>What a line may not leave out: the events of its last day.</summary>
        private static IEnumerable<string> Needed(IReadOnlyList<ScribeEvent> events)
        {
            int last = events.Max(item => item.Day);
            return events.Where(item => item.Day == last).Select(item => item.Id);
        }
    }
}
