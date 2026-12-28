using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>How far one villager trusts the player before and after a chapter, from 0 to 1.</summary>
    public readonly struct TrustChange
    {
        public string Villager { get; }
        public double Before { get; }
        public double After { get; }

        public TrustChange(string villager, double before, double after)
        {
            Villager = villager;
            Before = before;
            After = after;
        }

        /// <summary>True when a player can see it: half a percent or more.</summary>
        public bool IsVisible => Math.Abs(After - Before) >= 0.005;
    }

    /// <summary>What was true when a chapter began, so that its end can say what changed.</summary>
    public sealed class ChapterStart
    {
        public Chapter Chapter { get; }
        internal int Events { get; }
        internal int Notes { get; }
        internal IReadOnlyDictionary<string, double> Trust { get; }

        public ChapterStart(Chapter chapter, StoryLog log, QuestBook quests, TrustModel trust)
        {
            Chapter = chapter;
            Events = log.Events.Count;
            Notes = quests?.Notes.Count ?? 0;
            Trust = trust?.Villagers.ToDictionary(id => id, trust.Trust) ?? new Dictionary<string, double>();
        }
    }

    /// <summary>
    /// The end of one chapter: what really happened in it. Every line comes from the <see cref="StoryLog"/> or from a quest
    /// that is done, so nothing that was skipped can be on it.
    /// </summary>
    public sealed class ChapterSummary
    {
        public const int MaxLines = 3;

        public Chapter Chapter { get; private set; }
        public IReadOnlyList<StoryText> Lines { get; private set; }
        /// <summary>The words that the player taught in this chapter with signs of their own.</summary>
        public IReadOnlyList<string> Signs { get; private set; }
        public IReadOnlyList<TrustChange> Trust { get; private set; }
        /// <summary>An important choice of the player, or null.</summary>
        public StoryText Choice { get; private set; }
        public bool HasPiece { get; private set; }

        /// <param name="quests">Null without the quests. The log alone is enough then.</param>
        /// <param name="trust">Null without the official.</param>
        /// <param name="answer">What the player told the official, or null.</param>
        /// <param name="nameOf">The name of somebody who was asked, by the ID.</param>
        public static ChapterSummary Of(ChapterStart start, StoryLog log, QuestBook quests, TrustModel trust, Answer? answer,
            StoryScript script, StoryWriter writer, Func<string, StoryText> nameOf)
        {
            var events = log.Events.Skip(start.Events).Where(item => !item.IsSkipped).ToList();
            var lines = new List<StoryText>();
            bool IsDone(string quest) => quests != null && quests.StateOf(quest) == QuestState.Done;
            StoryText Number(int number) => new StoryText(number.ToString(), number.ToString());
            List<string> Words(StoryEventKind kind) => events.Where(item => item.Kind == kind).Select(item => item.Concept).Distinct().ToList();
            StoryText Join(IEnumerable<StoryText> parts)
            {
                var all = parts.ToList();
                return new StoryText(Row(all.Select(part => part.English).ToList(), ", ", " and "), Row(all.Select(part => part.Arabic).ToList(), "، ", " و"));
            }
            string Row(IReadOnlyList<string> parts, string comma, string and) => parts.Count == 0 ? "" : parts.Count == 1 ? parts[0]
                : string.Join(comma, parts.Take(parts.Count - 1)) + and + parts[parts.Count - 1];
            void Say(string key, params (string, StoryText)[] values) => lines.Add(script.Text(key).With(values));
            StoryText Quoted(IEnumerable<string> words) => Join(words.Select(word => writer.Word(word)));

            var taught = Words(StoryEventKind.Taught);
            var read = Words(StoryEventKind.Read);
            switch (start.Chapter)
            {
                case Chapter.Arrival:
                    var seen = quests == null ? new List<string>() : quests.StepsDone("market").Concat(quests.StepsDone("place")).ToList();
                    if (seen.Count > 0)
                        Say("endSaw", ("places", Join(seen.Select(place => script.Text("questPlace" + char.ToUpperInvariant(place[0]) + place.Substring(1))))));
                    Say("endMet");
                    break;
                case Chapter.FirstWord:
                    if (taught.Count > 0)
                        Say("endTaught", ("words", Quoted(taught)));
                    if (IsDone("askWater"))
                        Say("questWater");
                    break;
                case Chapter.WordTravels:
                    if (Words(StoryEventKind.Passed).Count > 0)
                        Say("endPassed");
                    // The last note is the thanks for the sack.
                    if (IsDone("carryGrain"))
                        lines.Add(quests.Notes[quests.Notes.Count - 1].Text);
                    break;
                case Chapter.Scribe:
                    if (read.Count > 0)
                        Say("endRead", ("words", Quoted(read)));
                    if (IsDone("papyrus"))
                        Say("endPapyrus");
                    break;
                case Chapter.EmptyBowl:
                    if (IsDone("askGrain"))
                        Say("endAsked", ("people", Join(quests.StepsDone("askGrain").Select(nameOf))));
                    if (taught.Count > 0)
                        Say("endTaught", ("words", Quoted(taught)));
                    if (read.Count > 0)
                        Say("endRead", ("words", Quoted(read)));
                    break;
                case Chapter.WeAreHungry:
                    var joined = events.Where(item => item.Kind == StoryEventKind.Joined).ToList();
                    if (joined.Count > 0)
                        Say("endStrike", ("first", Number(joined.Min(item => item.Day))), ("last", Number(joined.Max(item => item.Day))), ("n", Number(joined.Count)));
                    int wrote = log.Events.Count(item => item.IsConfirmed && !item.IsSkipped);
                    if (wrote > 0)
                        Say("endWrote", ("n", Number(wrote)));
                    break;
            }
            return new ChapterSummary
            {
                Chapter = start.Chapter,
                Lines = lines.Take(MaxLines).ToList(),
                Signs = taught,
                Trust = trust == null ? new List<TrustChange>() : trust.Villagers.Where(start.Trust.ContainsKey)
                    .Select(id => new TrustChange(id, start.Trust[id], trust.Trust(id))).Where(change => change.IsVisible).ToList(),
                Choice = answer is { } said && start.Chapter == Chapter.WeAreHungry ? script.Text("endAnswer").With(("answer", script.Text("official" + said))) : null,
                HasPiece = quests != null && quests.HasPiece(start.Chapter)
            };
        }
    }

    /// <summary>One moment of a trailer: the camera goes from one place in the village to another while one line is read.</summary>
    public sealed class TrailerShot
    {
        public StoryText Line { get; }
        public (double x, double z) From { get; }
        public (double x, double z) To { get; }
        /// <summary>Half the height of the picture, in metres.</summary>
        public double Size { get; }
        public double Seconds { get; }

        internal TrailerShot(JsonValue json)
        {
            (double, double) Place(string name) => json[name].Items is { Count: 2 } at ? (at[0].AsDouble(), at[1].AsDouble())
                : throw new AIDataException($"A trailer shot needs two numbers for \"{name}\".");
            Line = StoryText.Parse(json);
            From = Place("from");
            To = Place("to");
            Size = json["size"].AsDouble();
            Seconds = json["seconds"].AsDouble();
            if (Size < 2 || Size > 14 || Seconds < 2 || Seconds > 6)
                throw new AIDataException($"The trailer shot \"{Line.English}\" has a value out of range.");
        }
    }

    /// <summary>The short look ahead before a chapter, from "trailers" in story.json. It shows the real village and no film.</summary>
    public sealed class Trailer
    {
        /// <summary>The chapter that comes.</summary>
        public Chapter Chapter { get; }
        public IReadOnlyList<TrailerShot> Shots { get; }
        public double Seconds => Shots.Sum(shot => shot.Seconds);

        private Trailer(string chapter, JsonValue json)
        {
            if (!Enum.TryParse(chapter, out Chapter id) || id <= Chapter.Arrival)
                throw new AIDataException($"story.trailers has the unknown chapter \"{chapter}\".");
            Chapter = id;
            Shots = json.Items.Select(shot => new TrailerShot(shot)).ToList();
            if (Shots.Count < 3 || Shots.Count > 4 || Seconds < 10 || Seconds > 15)
                throw new AIDataException($"The trailer for {id} needs 3 or 4 shots and 10 to 15 seconds.");
        }

        internal static Dictionary<Chapter, Trailer> ParseAll(JsonValue json) =>
            json.Members.Select(item => new Trailer(item.Key, item.Value)).ToDictionary(trailer => trailer.Chapter);
    }
}
