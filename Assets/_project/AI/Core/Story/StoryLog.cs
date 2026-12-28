using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    public enum StoryEventKind
    {
        /// <summary>The player taught a villager a word for the first time.</summary>
        Taught,
        /// <summary>One villager taught another a word.</summary>
        Passed,
        /// <summary>The player read a villager's sign.</summary>
        Read,
        /// <summary>What a villager chose to do on a day, and why.</summary>
        Choice,
        Joined,
        /// <summary>The strike as a whole, on the day nobody else joined.</summary>
        Strike
    }

    /// <summary>One thing that happened in this game.</summary>
    public sealed class StoryEvent
    {
        public StoryEventKind Kind { get; internal set; }
        /// <summary>The day as the screen counts it, from 1.</summary>
        public int Day { get; internal set; }
        public string Who { get; internal set; }
        /// <summary>The other villager, or null.</summary>
        public string Target { get; internal set; }
        public string Concept { get; internal set; }
        public AgentAction Action { get; internal set; }
        /// <summary>The simulation's own reason for a choice.</summary>
        public string Reason { get; internal set; }
        public int Count { get; internal set; }
        public int DaysLate { get; internal set; }
        /// <summary>True when the presenter's shortcut did it and not the player. It never goes into the record.</summary>
        public bool IsSkipped { get; internal set; }
        /// <summary>True when the player chose this line in the journal.</summary>
        public bool IsConfirmed { get; internal set; }

        internal bool SaysTheSame(StoryEvent other) => Kind == other.Kind && Day == other.Day && Who == other.Who
            && Target == other.Target && Concept == other.Concept && (Kind != StoryEventKind.Choice || Action == other.Action);

        /// <summary>Takes what <see cref="SaysTheSame"/> does not look at from the same event of another game.</summary>
        internal void Update(StoryEvent other)
        {
            Action = other.Action;
            Reason = other.Reason;
            Count = other.Count;
            DaysLate = other.DaysLate;
            IsSkipped = other.IsSkipped;
            IsConfirmed = other.IsConfirmed;
        }

        internal void Write(JsonText json)
        {
            json.Open('{').Name("kind").Value(Kind.ToString()).Name("day").Value(Day);
            if (Who != null)
                json.Name("who").Value(Who);
            if (Target != null)
                json.Name("target").Value(Target);
            if (Concept != null)
                json.Name("concept").Value(Concept);
            if (Kind == StoryEventKind.Choice)
                json.Name("action").Value(Action.ToString());
            if (Reason != null)
                json.Name("reason").Value(Reason);
            if (Count != 0)
                json.Name("count").Value(Count);
            if (DaysLate != 0)
                json.Name("late").Value(DaysLate);
            if (IsSkipped)
                json.Name("skipped").Value(true);
            if (IsConfirmed)
                json.Name("confirmed").Value(true);
            json.Close('}');
        }

        internal static StoryEvent Read(JsonValue json) => new StoryEvent
        {
            Kind = SaveText.ReadName<StoryEventKind>(json["kind"]), Day = json["day"].AsInt(), Who = json.Find("who")?.AsString(),
            Target = json.Find("target")?.AsString(), Concept = json.Find("concept")?.AsString(),
            Action = json.Find("action") is { } action ? SaveText.ReadName<AgentAction>(action) : default,
            Reason = json.Find("reason")?.AsString(), Count = json.Find("count")?.AsInt() ?? 0, DaysLate = json.Find("late")?.AsInt() ?? 0,
            IsSkipped = json.Find("skipped")?.AsBool() ?? false, IsConfirmed = json.Find("confirmed")?.AsBool() ?? false
        };
    }

    /// <summary>
    /// The recorder's memory: everything that really happened in this game, in order. The journal and the stone are
    /// written from this and from nothing else.
    /// </summary>
    public sealed class StoryLog
    {
        private readonly List<StoryEvent> events = new List<StoryEvent>();

        public IReadOnlyList<StoryEvent> Events => events;
        /// <summary>While this is set, everything counts as skipped by the presenter.</summary>
        public bool IsSkipping { get; set; }
        public bool HasSkipped => events.Any(item => item.IsSkipped);

        /// <summary>Something was written down.</summary>
        public event Action<StoryEvent> Added;

        public void Taught(string villager, string concept) =>
            Once(new StoryEvent { Kind = StoryEventKind.Taught, Who = villager, Concept = concept });

        /// <param name="day">0 before the days of the village begin.</param>
        public void Passed(string from, string to, string concept, int day = 0) =>
            Once(new StoryEvent { Kind = StoryEventKind.Passed, Day = day, Who = from, Target = to, Concept = concept });

        public void Read(string teacher, string concept) =>
            Once(new StoryEvent { Kind = StoryEventKind.Read, Who = teacher, Concept = concept });

        /// <summary>
        /// Writes down a day of the village. Returns true when somebody did something they have not done before, so the
        /// day is worth a look.
        /// </summary>
        public bool DayPassed(DayReport report, IReadOnlyList<Agent> villagers)
        {
            int day = report.Day + 1;
            bool isNew = false;
            foreach (var villager in villagers)
            {
                var choice = villager.Chosen;
                isNew |= choice.Action != AgentAction.Work && events.All(item =>
                    item.Kind != StoryEventKind.Choice || item.Who != villager.Id || item.Action != choice.Action);
                Add(new StoryEvent
                {
                    Kind = StoryEventKind.Choice, Day = day, Who = villager.Id, Action = choice.Action, Target = choice.Target,
                    Reason = choice.Reason, DaysLate = report.DaysLate
                });
            }
            foreach (var word in report.Words)
                Passed(word.From, word.To, word.Concept, day);
            foreach (var villager in report.Joined)
                Add(new StoryEvent { Kind = StoryEventKind.Joined, Day = day, Who = villager.Id, DaysLate = report.DaysLate });
            return isNew;
        }

        /// <summary>The strike has as many people as it will get.</summary>
        public void Strike(VillageSociety village)
        {
            if (village.IsStrike && events.All(item => item.Kind != StoryEventKind.Strike))
                Add(new StoryEvent
                {
                    Kind = StoryEventKind.Strike, Day = village.Day + 1, Count = village.Joined, DaysLate = village.DaysLate
                });
        }

        /// <summary>The player recorded this as true.</summary>
        public void Confirm(StoryEvent item)
        {
            if (!events.Contains(item))
                throw new ArgumentException("Only something that happened can be recorded.");
            item.IsConfirmed = true;
        }

        internal void Write(JsonText json)
        {
            json.Open('[');
            foreach (var item in events)
                item.Write(json);
            json.Close(']');
        }

        internal void Read(JsonValue json)
        {
            events.Clear();
            events.AddRange(json.Items.Select(StoryEvent.Read));
        }

        /// <summary>
        /// Takes the other player's log, in its order. An event that was here already stays the same object, so that an
        /// open question of the journal still points into the log.
        /// </summary>
        public void Sync(JsonValue json)
        {
            // Read all of it first, so that a damaged message changes nothing.
            var incoming = json.Items.Select(StoryEvent.Read).ToList();
            var spare = events.ToList();
            events.Clear();
            foreach (var item in incoming)
            {
                var old = spare.FirstOrDefault(item.SaysTheSame);
                if (old != null)
                {
                    spare.Remove(old);
                    old.Update(item);
                }
                events.Add(old ?? item);
            }
        }

        /// <summary>True when this really happened in this game.</summary>
        public bool Happened(StoryEvent item) => events.Any(item.SaysTheSame);

        private void Once(StoryEvent item)
        {
            if (!events.Any(old => old.Kind == item.Kind && old.Who == item.Who && old.Target == item.Target
                && old.Concept == item.Concept))
                Add(item);
        }

        private void Add(StoryEvent item)
        {
            item.IsSkipped = IsSkipping;
            events.Add(item);
            Added?.Invoke(item);
        }
    }

    /// <summary>"What did you see today?" Three lines about one villager: one is true, two are not.</summary>
    public sealed class JournalQuestion
    {
        public const int Lines = 3;

        public string Villager { get; }
        public int Day { get; }
        public IReadOnlyList<StoryEvent> Choices { get; }
        public StoryEvent True { get; }

        private JournalQuestion(StoryEvent truth, IReadOnlyList<StoryEvent> choices)
        {
            True = truth;
            Villager = truth.Who;
            Day = truth.Day;
            Choices = choices;
        }

        /// <summary>The true line is a part of the log, so only its place there is written.</summary>
        internal void Write(JsonText json, StoryLog log)
        {
            json.Open('{').Name("true").Value(log.Events.ToList().IndexOf(True)).Name("lines").Open('[');
            foreach (var line in Choices)
                if (line == True)
                    json.Value(true);
                else
                    line.Write(json);
            json.Close(']').Close('}');
        }

        internal static JournalQuestion Read(JsonValue json, StoryLog log)
        {
            int place = json["true"].AsInt();
            if (place < 0 || place >= log.Events.Count || json["lines"].Items.Count != Lines)
                throw new AIDataException("The save has a question about nothing.");
            var truth = log.Events[place];
            return new JournalQuestion(truth, json["lines"].Items.Select(line => line.IsFlag ? truth : StoryEvent.Read(line)).ToList());
        }

        /// <summary>
        /// Asks about the last day, or returns null when there is nothing to ask. The false lines are other actions of the
        /// simulation: first what neighbours really did that day or before, then what else a villager can do.
        /// </summary>
        public static JournalQuestion Ask(StoryLog log, Random random)
        {
            var choices = log.Events.Where(item => item.Kind == StoryEventKind.Choice && !item.IsSkipped).ToList();
            if (choices.Count == 0)
                return null;
            int day = choices.Max(item => item.Day);
            var today = choices.Where(item => item.Day == day).ToList();
            // The most telling moment: somebody who joined today, then somebody who did something new.
            bool Joined(StoryEvent item) => log.Events.Any(old => old.Kind == StoryEventKind.Joined && old.Day == day && old.Who == item.Who);
            bool IsNew(StoryEvent item) => choices.All(old => old.Day == day || old.Who != item.Who || old.Action != item.Action);
            bool WasAsked(StoryEvent item) => choices.Any(old => old.IsConfirmed && old.Who == item.Who);
            var truth = today.OrderByDescending(item => (Joined(item) ? 4 : 0) + (item.Action != AgentAction.Work && IsNew(item) ? 2 : 0)
                + (WasAsked(item) ? 0 : 1)).ThenBy(_ => random.Next()).First();

            var others = choices.Where(item => item.Who != truth.Who).OrderByDescending(item => item.Day).ThenBy(_ => random.Next())
                .Select(item => Imagine(truth, item.Action, item.Target == null || item.Target == truth.Who ? item.Who : item.Target))
                .Concat(new[] { AgentAction.Complain, AgentAction.Work, AgentAction.Strike }.Select(action => Imagine(truth, action, null)));
            // Somebody who lent grain today gave something away, so "shared bread" would be half true. The same the other way round.
            bool gave = today.Any(item => item.Action == AgentAction.Borrow && item.Target == truth.Who);
            bool got = today.Any(item => item.Action == AgentAction.ShareFood && item.Target == truth.Who);
            var wrong = new List<StoryEvent>();
            foreach (var line in others)
                if (wrong.Count < Lines - 1 && line.Action != truth.Action && !log.Happened(line)
                    && !(gave && line.Action == AgentAction.ShareFood) && !(got && line.Action == AgentAction.Borrow)
                    && wrong.All(item => item.Action != line.Action))
                    wrong.Add(line);
            return new JournalQuestion(truth, wrong.Append(truth).OrderBy(_ => random.Next()).ToList());
        }

        private static StoryEvent Imagine(StoryEvent truth, AgentAction action, string target) => new StoryEvent
        {
            Kind = StoryEventKind.Choice, Day = truth.Day, Who = truth.Who, Action = action, DaysLate = truth.DaysLate,
            Target = action is AgentAction.ShareFood or AgentAction.Borrow ? target : null
        };
    }

    /// <summary>Puts what happened into words, in English and Arabic.</summary>
    public sealed class StoryWriter
    {
        public const int MaxStoneLines = 6;
        private const int MaxJournalLines = 3;

        private readonly StoryScript script;
        private readonly IReadOnlyList<Concept> concepts;

        public StoryWriter(StoryScript script, IReadOnlyList<Concept> concepts)
        {
            this.script = script;
            this.concepts = concepts;
        }

        /// <summary>A short sentence without the reason, as in the journal's question.</summary>
        /// <summary>A word of the shared language.</summary>
        public StoryText Word(string concept) => concepts.First(item => item.Id == concept) is var found ? new StoryText(found.English, found.Arabic) : null;

        public StoryText Line(StoryEvent item)
        {
            string key = item.Kind == StoryEventKind.Choice ? item.Action.ToString()
                : item.Kind == StoryEventKind.Strike ? "All" : item.Kind.ToString();
            return Fill(key, item);
        }

        /// <summary>With the day in front.</summary>
        public StoryText Short(StoryEvent item) =>
            item.Kind == StoryEventKind.Choice ? Fill("Day", item, ("line", Line(item))) : Line(item);

        /// <summary>With the day in front, and the villager's reason when they had one.</summary>
        public StoryText Entry(StoryEvent item)
        {
            if (item.Kind != StoryEventKind.Choice)
                return Line(item);
            return Reason(item.Reason) is { } reason
                ? Fill("DayAndReason", item, ("line", Line(item)), ("reason", reason))
                : Short(item);
        }

        /// <summary>The same line without saying who it was. What happened before the strike is no danger to anybody.</summary>
        public StoryText Nameless(StoryEvent item) => Entry(item.Day == 0 || item.Who == null ? item : new StoryEvent
        {
            Kind = item.Kind, Day = item.Day, Who = "somebody", Target = item.Target == null ? null : "somebody_else", Concept = item.Concept,
            Action = item.Action, Reason = item.Reason, DaysLate = item.DaysLate, Count = item.Count
        });

        /// <summary>
        /// The record for the stone: at most six lines, in the order in which they happened. Nothing that a shortcut did
        /// is in it. What the player chose in the journal always is. After a lie or silence in front of the official the
        /// days of the strike are missing.
        /// </summary>
        public List<StoryEvent> Record(StoryLog log, Answer? ending = null)
        {
            var real = log.Events.Where(item => !item.IsSkipped && (item.Day == 0 || ending is not (Answer.Lie or Answer.Silence))
                && (ending != Answer.Lie || !StrikeWords.Contains(item.Concept))).ToList();
            var lines = new List<StoryEvent>();
            void Take(IEnumerable<StoryEvent> from, int count) =>
                lines.AddRange(from.Where(item => !lines.Contains(item)).Take(Math.Min(count, MaxStoneLines - lines.Count)));
            Take(real.Where(item => item.Kind == StoryEventKind.Strike), 1);
            Take(real.Where(item => item.Kind == StoryEventKind.Taught), 1);
            Take(real.Where(item => item.Kind == StoryEventKind.Passed && item.Day == 0), 1);
            Take(real.Where(item => item.IsConfirmed), MaxJournalLines);
            // Whatever room is left goes to those who joined, and the player's other words.
            var told = lines.Where(item => item.Kind == StoryEventKind.Choice && item.Action == AgentAction.Strike).Select(item => item.Who).ToList();
            Take(real.Where(item => item.Kind == StoryEventKind.Joined && !told.Contains(item.Who)), 1);
            Take(real.Where(item => item.Kind == StoryEventKind.Read), 1);
            return lines.OrderBy(item => real.IndexOf(item)).ToList();
        }

        /// <summary>The words of this game, in the order in which they were learned. Skipped ones do not count.</summary>
        public static List<string> Words(StoryLog log) => log.Events
            .Where(item => !item.IsSkipped && (item.Kind is StoryEventKind.Taught or StoryEventKind.Read))
            .Select(item => item.Concept).Distinct().ToList();

        /// <summary>What the strike said. Who told the official that nobody was hungry cannot carve it.</summary>
        private static readonly string[] StrikeWords = { "hungry", "many" };

        /// <summary>
        /// The words for the player's own stone, after what they told the official. A lie leaves out the words of the strike,
        /// and silence leaves the stone as it was found.
        /// </summary>
        public static List<string> StoneWords(StoryLog log, Answer? ending) =>
            ending == Answer.Silence ? new List<string>() : Words(log).Where(word => ending != Answer.Lie || !StrikeWords.Contains(word)).ToList();

        /// <summary>The words whose sign the player read when a villager drew it. Skipped ones do not count.</summary>
        public static List<string> ReadWords(StoryLog log) => log.Events
            .Where(item => !item.IsSkipped && item.Kind == StoryEventKind.Read).Select(item => item.Concept).Distinct().ToList();

        /// <summary>The simulation's reason in the words of the story, or null when there is no text for it.</summary>
        public StoryText Reason(string reason)
        {
            if (reason == null)
                return null;
            string number = new string(reason.Where(char.IsDigit).ToArray());
            string pattern = number.Length > 0 ? reason.Replace(number, "{n}") : reason;
            if (pattern.StartsWith("trusts ", StringComparison.Ordinal))
                pattern = "trusts";
            // Two days have their own word in Arabic, so an exact text comes first.
            var found = script.Reasons.FirstOrDefault(item => item.from == reason).to
                ?? script.Reasons.FirstOrDefault(item => item.from == pattern).to;
            return found?.With(("n", new StoryText(number, number)));
        }

        private StoryText Fill(string key, StoryEvent item, params (string, StoryText)[] more)
        {
            var who = item.Who == null ? null : Person(item.Who);
            var template = who != null && who.IsFeminine && script.Record.TryGetValue(key + "Feminine", out var hers) ? hers : script.Record[key];
            var values = new List<(string, StoryText)>(more)
            {
                ("day", Number(item.Day)), ("count", Number(item.Count)), ("late", Number(item.DaysLate))
            };
            if (who != null)
                values.Add(("who", who.Name));
            if (item.Target != null)
                values.Add(("target", Person(item.Target).Name));
            if (item.Concept != null)
            {
                var concept = concepts.First(word => word.Id == item.Concept);
                values.Add(("word", new StoryText(concept.English, concept.Arabic)));
            }
            var text = template.With(values.ToArray());
            return new StoryText(char.ToUpperInvariant(text.English[0]) + text.English.Substring(1), text.Arabic);
        }

        private StoryPerson Person(string id) => script.People.TryGetValue(id, out var person) ? person
            : throw new AIDataException($"story does not know \"{id}\".");

        private static StoryText Number(int number) => new StoryText(number.ToString(), number.ToString());
    }
}
