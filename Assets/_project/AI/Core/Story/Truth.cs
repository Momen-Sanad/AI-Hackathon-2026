using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    public enum Truth
    {
        /// <summary>A real source says it.</summary>
        Attested,
        /// <summary>Likely, from evidence.</summary>
        Inferred,
        /// <summary>Made for the game.</summary>
        Imagined
    }

    /// <summary>A label on a text, with a few words about what it covers when the text mixes both.</summary>
    public sealed class TruthLabel
    {
        public Truth Kind { get; }
        /// <summary>Null when the label covers everything.</summary>
        public StoryText About { get; }

        public TruthLabel(Truth kind, StoryText about = null)
        {
            Kind = kind;
            About = about;
        }

        internal static TruthLabel Parse(JsonValue json) => new TruthLabel(KindOf(json["truth"].AsString()),
            json.Find("english") == null ? null : StoryText.Parse(json));

        internal static Truth KindOf(string name) => Enum.TryParse(name, true, out Truth kind) ? kind
            : throw new AIDataException($"story has the label \"{name}\", which does not exist.");
    }

    /// <summary>A real object that the story leans on.</summary>
    public sealed class SourceCard
    {
        public string Id { get; }
        public StoryText Name { get; }
        /// <summary>The museum and the number.</summary>
        public StoryText Place { get; }
        public StoryText Text { get; }
        public Truth Truth { get; }

        internal SourceCard(JsonValue json)
        {
            Id = json["id"].AsString();
            Name = StoryText.Parse(json["name"]);
            Place = StoryText.Parse(json["place"]);
            Text = StoryText.Parse(json["text"]);
            Truth = TruthLabel.KindOf(json["truth"].AsString());
        }

        /// <summary>The cards open one by one, as the story reaches them.</summary>
        public static bool IsOpen(string id, Chapter chapter, int day, bool isStrike) => id switch
        {
            "dreamBook" => chapter >= Chapter.Scribe,
            "absences" => chapter > Chapter.WeAreHungry || chapter == Chapter.WeAreHungry && day > 0,
            "strikePapyrus" => isStrike,
            "naunakhte" => chapter == Chapter.Stone,
            _ => throw new AIDataException($"Nobody knows when the source \"{id}\" opens.")
        };
    }

    /// <summary>One line of the History Mirror.</summary>
    public sealed class MirrorRow
    {
        public StoryText Yours { get; }
        /// <summary>Null when the line has only one side.</summary>
        public StoryText Real { get; }
        public Truth Truth { get; }
        /// <summary>True when the presenter's shortcut did this step.</summary>
        public bool IsSkipped { get; }

        private MirrorRow(StoryText yours, StoryText real, Truth truth, bool isSkipped = false)
        {
            Yours = yours;
            Real = real;
            Truth = truth;
            IsSkipped = isSkipped;
        }

        /// <summary>This game beside the real strike. The left side comes from the log and from nothing else.</summary>
        public static List<MirrorRow> All(StoryScript script, StoryLog log)
        {
            var events = log.Events;
            var taught = events.FirstOrDefault(item => item.Kind == StoryEventKind.Taught && item.Who == "meryt" && item.Concept == "hungry");
            var began = events.FirstOrDefault(item => item.Kind == StoryEventKind.Joined);
            var strike = events.FirstOrDefault(item => item.Kind == StoryEventKind.Strike);
            int lines = events.Count(item => item.IsConfirmed && !item.IsSkipped);
            MirrorRow Row(string key, StoryEvent from, params (string, StoryText)[] values) => from == null || from.IsSkipped
                ? new MirrorRow(script.Text("mirrorSkipped"), script.Text(key + "Real"), Truth.Attested, true)
                : new MirrorRow(script.Text(key).With(values), script.Text(key + "Real"), Truth.Attested);
            return new List<MirrorRow>
            {
                Row("mirrorWord", taught),
                Row("mirrorBegan", began, ("day", Number(began?.Day ?? 0)), ("late", Number(began?.DaysLate ?? 0))),
                Row("mirrorJoined", strike, ("count", Number(strike?.Count ?? 0))),
                strike == null || strike.IsSkipped && lines == 0 ? Row("mirrorLines", null)
                    : new MirrorRow(script.Text("mirrorLines").With(("true", Number(lines))), script.Text("mirrorLinesReal"), Truth.Attested),
                new MirrorRow(script.Text("mirrorTalk"), null, Truth.Imagined)
            };
        }

        private static StoryText Number(int number) => new StoryText(number.ToString(), number.ToString());
    }

    /// <summary>The newer parts of the story. Each can be switched off here, and the story is complete without it.</summary>
    public sealed class FeatureTuning
    {
        /// <summary>The labels Attested, Inferred and Imagined, and the source cards.</summary>
        public bool TruthLabels { get; }
        public bool HistoryMirror { get; }
        /// <summary>Two signs above a striker who knows both words.</summary>
        public bool StrikeSentence { get; }
        /// <summary>The official, the trust of the villagers and the four endings.</summary>
        public bool Official { get; }
        /// <summary>The local language model that writes a record, and Ma'at, who checks it.</summary>
        public bool Scribe { get; }
        /// <summary>The film between the title and the village.</summary>
        public bool Film { get; }
        /// <summary>The villagers from reinforcement learning on the page of the AI, and their button in free play.</summary>
        public bool LearnedVillagers { get; }
        /// <summary>The marker over the target, the arrow at the edge of the screen and the footprints.</summary>
        public bool Waypoint { get; }
        public bool Minimap { get; }
        /// <summary>The choice on the title. Without it the game is always Normal.</summary>
        public bool Difficulty { get; }
        /// <summary>The page with the seven chapters, and starting from one that was reached.</summary>
        public bool ChapterMap { get; }
        /// <summary>The walk to the House of Life, and the strike in front of the temple.</summary>
        public bool ChapterPlaces { get; }
        /// <summary>The people who live around the story: the market, the temple, quarrels and help.</summary>
        public bool DailyLife { get; }
        /// <summary>Those people decide as they learned it. Without it they follow our own rules.</summary>
        public bool LearnedLife { get; }
        /// <summary>They go on learning in the game, from what happens to them, what they see and what they are told.</summary>
        public bool LiveLearning { get; }
        /// <summary>Amennakht asks for the real hieroglyphs of chapter 5, and only what the player read is carved.</summary>
        public bool RealSigns { get; }
        /// <summary>After the stone the student is back in the museum, in front of the same stone.</summary>
        public bool Homecoming { get; }
        /// <summary>Every chapter has quests of its own, a list of them, and a piece of the memory.</summary>
        public bool Quests { get; }
        /// <summary>A page at the end of every chapter, a look ahead to the next one, and the journey at the very end.</summary>
        public bool ChapterEndings { get; }
        /// <summary>Light, sounds, market and talk follow the story from warm to hungry, with short looks at the strike.</summary>
        public bool RisingStory { get; }
        /// <summary>Five small quests on the map that nobody has to do, and the village book with what was found out.</summary>
        public bool SideQuests { get; }
        /// <summary>The page with the prepared moments, and the key that hides everything on the screen.</summary>
        public bool Presenter { get; }
        /// <summary>Three questions before and after the story. The presenter can switch it on in the game, too.</summary>
        public bool LearningCheck { get; }
        /// <summary>After the last page the player can stay in the village with everything of this game. Free play is the AI demo.</summary>
        public bool FullGame { get; }
        /// <summary>Seven more signs in the village after the story and in the AI demo.</summary>
        public bool MoreSigns { get; }
        /// <summary>A button for large letters.</summary>
        public bool TextSize { get; }
        /// <summary>For a presenter: every chapter can be started.</summary>
        public bool AllChapters { get; }

        internal FeatureTuning(JsonValue json)
        {
            TruthLabels = json["truthLabels"].AsBool();
            HistoryMirror = json["historyMirror"].AsBool();
            StrikeSentence = json["strikeSentence"].AsBool();
            Official = json["official"].AsBool();
            Scribe = json["scribe"].AsBool();
            Film = json["film"].AsBool();
            LearnedVillagers = json["learnedVillagers"].AsBool();
            Waypoint = json["waypoint"].AsBool();
            Minimap = json["minimap"].AsBool();
            Difficulty = json["difficulty"].AsBool();
            ChapterMap = json["chapterMap"].AsBool();
            ChapterPlaces = json["chapterPlaces"].AsBool();
            DailyLife = json["dailyLife"].AsBool();
            LearnedLife = json["learnedLife"].AsBool();
            LiveLearning = json["liveLearning"].AsBool();
            RealSigns = json["realSigns"].AsBool();
            Homecoming = json["homecoming"].AsBool();
            Quests = json["quests"].AsBool();
            ChapterEndings = json["chapterEndings"].AsBool();
            RisingStory = json["risingStory"].AsBool();
            SideQuests = json["sideQuests"].AsBool();
            Presenter = json["presenter"].AsBool();
            LearningCheck = json["learningCheck"].AsBool();
            FullGame = json["fullGame"].AsBool();
            MoreSigns = json["moreSigns"].AsBool();
            TextSize = json["textSize"].AsBool();
            AllChapters = json["allChapters"].AsBool();
        }
    }
}
