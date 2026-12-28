using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    public enum QuestState
    {
        Open,
        Done,
        /// <summary>The presenter's shortcut went past it. It never counts as done.</summary>
        Skipped,
        /// <summary>This game has no such quest, for example no papyrus without its local folder.</summary>
        LeftOut
    }

    /// <summary>One thing that a chapter asks for, from "quests" in story.json.</summary>
    public sealed class QuestText
    {
        public Chapter Chapter { get; }
        public string Id { get; }
        /// <summary>The line in the list.</summary>
        public StoryText Line { get; }
        /// <summary>How many different times it has to be done.</summary>
        public int Steps { get; }
        /// <summary>True for what comes in a scene of its own, after the rest of the chapter.</summary>
        public bool IsScene { get; }
        /// <summary>The quests of the same chapter that come before this one.</summary>
        public IReadOnlyList<string> After { get; }

        internal QuestText(JsonValue json)
        {
            if (!Enum.TryParse(json["chapter"].AsString(), out Chapter chapter) || chapter == Chapter.Title)
                throw new AIDataException($"story.quests has the unknown chapter \"{json["chapter"].AsString()}\".");
            Chapter = chapter;
            Id = json["id"].AsString();
            Line = StoryText.Parse(json);
            Steps = json.Find("steps")?.AsInt() ?? 1;
            IsScene = json.Find("scene")?.AsBool() ?? false;
            After = json.Find("after")?.Items.Select(item => item.AsString()).ToList() ?? new List<string>();
            if (Steps < 1)
                throw new AIDataException($"story.quests: \"{Id}\" needs at least one step.");
        }

        internal static List<QuestText> ParseAll(JsonValue json)
        {
            var quests = json.Items.Select(item => new QuestText(item)).ToList();
            if (quests.Select(quest => quest.Id).Distinct().Count() != quests.Count)
                throw new AIDataException("story.quests has two quests with one ID.");
            foreach (Chapter chapter in Enum.GetValues(typeof(Chapter)))
                if (chapter != Chapter.Title && quests.All(quest => quest.Chapter != chapter || quest.IsScene))
                    throw new AIDataException($"story.quests has nothing for {chapter}.");
            for (int i = 0; i < quests.Count; i++)
                foreach (string before in quests[i].After)
                    // Only something further up in the list, so that nothing can wait for itself.
                    if (!quests.Take(i).Any(quest => quest.Id == before && quest.Chapter == quests[i].Chapter))
                        throw new AIDataException($"story.quests: \"{quests[i].Id}\" comes after \"{before}\", which is not above it in the same chapter.");
            return quests;
        }
    }

    /// <summary>A line for the journal about something the player did in a quest.</summary>
    public sealed class QuestNote
    {
        public StoryText Text { get; }
        /// <summary>How many events the <see cref="StoryLog"/> had then, so that the journal can put both in order.</summary>
        public int Events { get; }

        internal QuestNote(StoryText text, int events)
        {
            Text = text;
            Events = events;
        }
    }

    /// <summary>
    /// The required quests of one game. It holds no clock and does nothing by itself: the game says what happened. A chapter
    /// is over when none of its quests is open any more. Its notes are for the player's journal and never reach the scribe,
    /// because Ma'at cannot prove them from the <see cref="StoryLog"/>.
    /// </summary>
    public sealed class QuestBook
    {
        public const int AllPieces = 7;

        private sealed class Entry
        {
            public QuestText Text;
            public QuestState State;
            public readonly List<string> Steps = new List<string>();
        }

        private readonly List<Entry> entries;
        private readonly HashSet<Chapter> pieces = new HashSet<Chapter>();
        private readonly List<QuestNote> notes = new List<QuestNote>();

        /// <summary>A quest was done, skipped or left out, or one step of it was done.</summary>
        public event Action<QuestText> Changed;

        public QuestBook(IEnumerable<QuestText> quests) =>
            entries = quests.Select(quest => new Entry { Text = quest }).ToList();

        public IReadOnlyList<QuestText> All => entries.Select(entry => entry.Text).ToList();
        public IReadOnlyList<QuestNote> Notes => notes;
        /// <summary>One for each chapter that was finished without a shortcut.</summary>
        public int Pieces => pieces.Count;
        public bool HasPiece(Chapter chapter) => pieces.Contains(chapter);

        private Entry Find(string id) => entries.FirstOrDefault(entry => entry.Text.Id == id)
            ?? throw new ArgumentException($"There is no quest \"{id}\".");

        public QuestState StateOf(string id) => Find(id).State;
        public int StepsOf(string id) => Find(id).Steps.Count;
        /// <summary>What was done for it, in order.</summary>
        public IReadOnlyList<string> StepsDone(string id) => Find(id).Steps;
        public bool HasStep(string id, string step) => Find(id).Steps.Contains(step);

        /// <summary>The quests of a chapter in their order, without those that this game does not have.</summary>
        public IReadOnlyList<QuestText> Of(Chapter chapter) => entries
            .Where(entry => entry.Text.Chapter == chapter && entry.State != QuestState.LeftOut).Select(entry => entry.Text).ToList();

        /// <summary>True when it is open, and nothing that comes before it is.</summary>
        public bool IsReady(string id)
        {
            var entry = Find(id);
            return entry.State == QuestState.Open && entry.Text.After.All(before => Find(before).State != QuestState.Open);
        }

        /// <summary>What the player does next in this chapter, or null.</summary>
        public QuestText Next(Chapter chapter) => entries
            .FirstOrDefault(entry => entry.Text.Chapter == chapter && IsReady(entry.Text.Id))?.Text;

        /// <summary>One step of a quest. The same step counts once. Returns false when it changed nothing.</summary>
        public bool Step(string id, string step)
        {
            var entry = Find(id);
            if (!IsReady(id) || entry.Steps.Contains(step))
                return false;
            entry.Steps.Add(step);
            if (entry.Steps.Count >= entry.Text.Steps)
                entry.State = QuestState.Done;
            Changed?.Invoke(entry.Text);
            return true;
        }

        /// <summary>
        /// What the other player did: one step, or with no step the whole quest. A quest that this game does not know, or
        /// whose turn it is not, changes nothing.
        /// </summary>
        public bool Accept(string id, string step) =>
            entries.Any(entry => entry.Text.Id == id) && (step == null ? Complete(id) : Step(id, step));

        /// <summary>The whole quest is done. Returns false when it was not its turn.</summary>
        public bool Complete(string id) => IsReady(id) && Set(Find(id), QuestState.Done);

        /// <summary>This game cannot have it, so nothing waits for it.</summary>
        public bool LeaveOut(string id) => Find(id).State == QuestState.Open && Set(Find(id), QuestState.LeftOut);

        /// <summary>The shortcut: what is still open in this chapter was not done. Scenes may still come.</summary>
        public void Skip(Chapter chapter, bool withScenes = false)
        {
            foreach (var entry in entries.Where(entry => entry.Text.Chapter == chapter && entry.State == QuestState.Open
                && (withScenes || !entry.Text.IsScene)).ToList())
                Set(entry, QuestState.Skipped);
        }

        /// <summary>One quest that a shortcut made impossible.</summary>
        public bool Skip(string id) => Find(id).State == QuestState.Open && Set(Find(id), QuestState.Skipped);

        /// <summary>A piece that does not wait for the end of its chapter.</summary>
        public void GivePiece(Chapter chapter) => pieces.Add(chapter);

        private bool Set(Entry entry, QuestState state)
        {
            entry.State = state;
            Changed?.Invoke(entry.Text);
            return true;
        }

        /// <summary>True when the chapter waits for nothing but its scenes.</summary>
        public bool IsMainDone(Chapter chapter) => !entries.Any(entry =>
            entry.Text.Chapter == chapter && !entry.Text.IsScene && entry.State == QuestState.Open);

        public bool IsDone(Chapter chapter) => !entries.Any(entry => entry.Text.Chapter == chapter && entry.State == QuestState.Open);

        /// <summary>
        /// The end of a chapter. Nothing in it can hold the story up any more: what is still open was skipped, or could not
        /// be played. Its memory piece is there when nothing of it was skipped.
        /// </summary>
        public void Finish(Chapter chapter, bool skipped)
        {
            foreach (var entry in entries.Where(entry => entry.Text.Chapter == chapter && entry.State == QuestState.Open).ToList())
                Set(entry, skipped ? QuestState.Skipped : QuestState.LeftOut);
            if (chapter != Chapter.Title && entries.All(entry => entry.Text.Chapter != chapter || entry.State != QuestState.Skipped))
                pieces.Add(chapter);
        }

        /// <param name="events">How many events the story has written down so far.</param>
        public void Note(StoryText text, int events) => notes.Add(new QuestNote(text, events));

        public void Write(JsonText json)
        {
            json.Open('{').Name("quests").Open('{');
            foreach (var entry in entries)
            {
                json.Name(entry.Text.Id).Open('{').Name("state").Value(entry.State.ToString());
                SaveText.Names(json.Name("steps"), entry.Steps);
                json.Close('}');
            }
            json.Close('}').Name("pieces");
            SaveText.Names(json, pieces.OrderBy(chapter => chapter).Select(chapter => chapter.ToString()));
            json.Name("notes").Open('[');
            foreach (var note in notes)
                json.Open('[').Value(note.Text.English).Value(note.Text.Arabic).Value(note.Events).Close(']');
            json.Close(']').Close('}');
        }

        /// <summary>Quests that this game does not know are passed over, and what it cannot have stays left out.</summary>
        public void Read(JsonValue json)
        {
            foreach (var saved in json["quests"].Members)
            {
                var entry = entries.FirstOrDefault(item => item.Text.Id == saved.Key);
                if (entry == null)
                    continue;
                if (entry.State != QuestState.LeftOut)
                    entry.State = SaveText.ReadName<QuestState>(saved.Value["state"]);
                entry.Steps.Clear();
                entry.Steps.AddRange(saved.Value["steps"].Items.Select(step => step.AsString()));
            }
            pieces.Clear();
            pieces.UnionWith(json["pieces"].Items.Select(SaveText.ReadName<Chapter>));
            notes.Clear();
            notes.AddRange(json["notes"].Items.Select(note => note.Items.ToList())
                .Select(note => new QuestNote(new StoryText(note[0].AsString(), note[1].AsString()), note[2].AsInt())));
        }
    }
}
