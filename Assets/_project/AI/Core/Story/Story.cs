using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    public enum Chapter { Title, Arrival, FirstWord, WordTravels, Scribe, EmptyBowl, WeAreHungry, Stone }

    /// <summary>A line for the screen in English, with Arabic under it.</summary>
    public sealed class StoryText
    {
        public string English { get; }
        public string Arabic { get; }
        /// <summary>How sure we are of what this text says. Empty when it states nothing about history.</summary>
        public IReadOnlyList<TruthLabel> Labels { get; }

        public StoryText(string english, string arabic, IReadOnlyList<TruthLabel> labels = null)
        {
            English = english;
            Arabic = arabic;
            Labels = labels ?? Array.Empty<TruthLabel>();
        }

        internal static StoryText Parse(JsonValue json)
        {
            var text = new StoryText(json["english"].AsString(), json["arabic"].AsString(),
                json.Find("labels")?.Items.Select(TruthLabel.Parse).ToList());
            if (string.IsNullOrWhiteSpace(text.English) || string.IsNullOrWhiteSpace(text.Arabic))
                throw new AIDataException("story has a line that is not in both languages.");
            return text;
        }

        /// <summary>All the "texts" of a data file, by their names.</summary>
        public static IReadOnlyDictionary<string, StoryText> ParseTexts(string json) => JsonValue.Parse(json)["texts"].Members.ToDictionary(item => item.Key, item => Parse(item.Value));

        /// <summary>Puts values in place of {name}.</summary>
        public StoryText With(params (string name, StoryText value)[] values) => new StoryText(
            values.Aggregate(English, (line, item) => line.Replace("{" + item.name + "}", item.value.English)),
            values.Aggregate(Arabic, (line, item) => line.Replace("{" + item.name + "}", item.value.Arabic)), Labels);
    }

    public sealed class ChapterText
    {
        public Chapter Id { get; }
        public StoryText Title { get; }
        /// <summary>Short cards before the chapter begins. Most chapters have none.</summary>
        public IReadOnlyList<StoryText> Cards { get; }
        /// <summary>What to do now, by the step inside the chapter.</summary>
        public IReadOnlyDictionary<string, StoryText> Goals { get; }
        /// <summary>A gentle hint for the same steps.</summary>
        public IReadOnlyDictionary<string, StoryText> Hints { get; }

        internal ChapterText(JsonValue json)
        {
            if (!Enum.TryParse(json["id"].AsString(), out Chapter id))
                throw new AIDataException($"story has the unknown chapter \"{json["id"].AsString()}\".");
            Id = id;
            Title = StoryText.Parse(json["title"]);
            Cards = json.Find("cards")?.Items.Select(StoryText.Parse).ToList() ?? new List<StoryText>();
            Goals = Steps(json.Find("goals"));
            Hints = Steps(json.Find("hints"));
            string lost = Goals.Keys.FirstOrDefault(step => !Hints.ContainsKey(step));
            if (lost != null)
                throw new AIDataException($"story has no hint for \"{lost}\" in {id}.");
        }

        private static Dictionary<string, StoryText> Steps(JsonValue json) => json == null
            ? new Dictionary<string, StoryText>() : json.Members.ToDictionary(step => step.Key, step => StoryText.Parse(step.Value));
    }

    /// <summary>Every text of the story, from story.json.</summary>
    public sealed class StoryScript
    {
        private readonly IReadOnlyDictionary<string, StoryText> texts;
        internal IReadOnlyDictionary<string, StoryText> Record { get; }
        internal IReadOnlyDictionary<string, StoryPerson> People { get; }
        internal IReadOnlyList<(string from, StoryText to)> Reasons { get; }
        public IReadOnlyList<ChapterText> Chapters { get; }
        public IReadOnlyList<SourceCard> Sources { get; }
        public VillageMap Map { get; }
        /// <summary>What every chapter asks for, in order.</summary>
        public IReadOnlyList<QuestText> Quests { get; }
        /// <summary>The look ahead before a chapter.</summary>
        public IReadOnlyDictionary<Chapter, Trailer> Trailers { get; }
        /// <summary>The village just before the official asks.</summary>
        public IReadOnlyList<TrailerShot> OfficialComes { get; }

        private StoryScript(JsonValue json)
        {
            Chapters = json["chapters"].Items.Select(item => new ChapterText(item)).ToList();
            texts = json["texts"].Members.ToDictionary(item => item.Key, item => StoryText.Parse(item.Value));
            Record = json["record"].Members.ToDictionary(item => item.Key, item => StoryText.Parse(item.Value));
            People = json["people"].Members.ToDictionary(item => item.Key, item => new StoryPerson(item.Value));
            Reasons = json["reasons"].Items.Select(item => (item["reason"].AsString(), StoryText.Parse(item))).ToList();
            Sources = json["sources"].Items.Select(item => new SourceCard(item)).ToList();
            Map = new VillageMap(json["map"]);
            Quests = QuestText.ParseAll(json["quests"]);
            Trailers = Trailer.ParseAll(json["trailers"]);
            OfficialComes = json["officialComes"].Items.Select(shot => new TrailerShot(shot)).ToList();
            foreach (Chapter chapter in Enum.GetValues(typeof(Chapter)))
                if (chapter != Chapter.Title && Chapters.All(item => item.Id != chapter))
                    throw new AIDataException($"story has no chapter {chapter}.");
        }

        public static StoryScript Parse(string text) => new StoryScript(JsonValue.Parse(text, "story"));

        public ChapterText this[Chapter chapter] => Chapters.First(item => item.Id == chapter);

        public StoryText Text(string key) => texts.TryGetValue(key, out var text) ? text
            : throw new AIDataException($"story has no text \"{key}\".");
    }

    internal sealed class StoryPerson
    {
        public StoryText Name { get; }
        public bool IsFeminine { get; }

        internal StoryPerson(JsonValue json)
        {
            Name = StoryText.Parse(json);
            IsFeminine = json.Find("feminine")?.AsBool() ?? false;
        }
    }

    /// <summary>What is true in the game right now. The chapters end on these and on nothing else.</summary>
    public struct StoryFacts
    {
        public bool HasBegun;
        public bool ReachedMeryt;
        /// <summary>How sure Meryt is of the word water, with the sign she knows it by best.</summary>
        public double WaterBelief;
        public bool AmennakhtLearnedWater;
        public bool AnsweredRight;
        public bool MerytKnowsHungry;
        public bool MerytKnowsMany;
        /// <summary>The simulation itself reports the strike.</summary>
        public bool IsStrike;
        /// <summary>Everybody has joined, or some days have passed on which nobody else did.</summary>
        public bool NobodyElseJoins;
        public bool LastJoinerArrived;
    }

    /// <summary>The order of the chapters, and what ends each of them. It holds no clock and never forces anything.</summary>
    public sealed class StoryProgress
    {
        private readonly double knows;
        private readonly QuestBook quests;

        public Chapter Now { get; private set; } = Chapter.Title;

        /// <param name="knowThreshold">From here on a villager knows a word, as in <see cref="TransmissionTuning"/>.</param>
        /// <param name="quests">With them a chapter also waits for its required quests. Null: only for its condition.</param>
        public StoryProgress(double knowThreshold, QuestBook quests = null)
        {
            knows = knowThreshold;
            this.quests = quests;
        }

        /// <summary>True when the chapter is over.</summary>
        public bool IsDone(in StoryFacts facts) => IsReached(facts) && quests?.IsDone(Now) != false;

        /// <summary>True when only the scenes at the end of the chapter are left.</summary>
        public bool IsMainDone(in StoryFacts facts) => IsReached(facts) && quests?.IsMainDone(Now) != false;

        private bool IsReached(in StoryFacts facts) => Now switch
        {
            Chapter.Title => facts.HasBegun,
            Chapter.Arrival => facts.ReachedMeryt,
            Chapter.FirstWord => facts.WaterBelief >= knows,
            Chapter.WordTravels => facts.AmennakhtLearnedWater,
            Chapter.Scribe => facts.AnsweredRight,
            Chapter.EmptyBowl => facts.MerytKnowsHungry && facts.MerytKnowsMany,
            Chapter.WeAreHungry => facts.IsStrike && facts.NobodyElseJoins && facts.LastJoinerArrived,
            _ => false
        };

        /// <summary>Goes on from a saved game.</summary>
        public void Resume(Chapter chapter) => Now = chapter;

        /// <summary>Goes on to the next chapter when this one is really over. Returns false otherwise.</summary>
        public bool Advance(in StoryFacts facts)
        {
            if (!IsDone(facts))
                return false;
            Now++;
            return true;
        }
    }
}
