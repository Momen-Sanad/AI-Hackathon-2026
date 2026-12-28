using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>One page of the player's dictionary.</summary>
    public sealed class SavedPage
    {
        public string Id { get; set; }
        public double CreatedAt { get; set; }
        public string Translation { get; set; }
        /// <summary>The word the game wrote here, or null for a page that the player drew.</summary>
        public string Concept { get; set; }
        /// <summary>The player's sign for that word. Null for a real hieroglyph, which the game can draw again.</summary>
        public IReadOnlyList<IReadOnlyList<Point>> Drawing { get; set; }
        /// <summary>The picture itself, only for a page that the player drew.</summary>
        public string Png { get; set; }
    }

    /// <summary>The living parts of a game. Each of them writes and reads itself.</summary>
    public sealed class StoryParts
    {
        public StoryLog Log { get; set; }
        public PlayerHelp Help { get; set; }
        public VillageSociety Village { get; set; }
        public PDollarRecognizer Recognizer { get; set; }
        /// <summary>Those who can teach the player.</summary>
        public IReadOnlyList<Teacher> Teachers { get; set; }
        /// <summary>Null before the chapter of the strike.</summary>
        public StoryDays Days { get; set; }
        /// <summary>The question that is open in the journal, or null.</summary>
        public JournalQuestion Question { get; set; }
        public JournalLuck Luck { get; set; }
        /// <summary>Null when the quests are switched off.</summary>
        public QuestBook Quests { get; set; }
    }

    /// <summary>The random numbers of the journal. It counts them, so that a saved game goes on with the next one.</summary>
    public sealed class JournalLuck : Random
    {
        public int Used { get; private set; }

        public JournalLuck(int seed) : base(seed)
        {
        }

        public override int Next()
        {
            Used++;
            return base.Next();
        }

        internal void Skip(int count)
        {
            if (count < 0 || count > 1000000)
                throw new AIDataException($"The save has used {count} random numbers.");
            while (Used < count)
                Next();
        }
    }

    /// <summary>
    /// A game that can go on later. It holds what the villagers believe, what they think the player knows, everything that
    /// happened, and the village on this day of the strike with its luck. The end of a chapter follows from these
    /// facts, so nothing says that a chapter is over. A conversation that is still going on is not saved, only what it has taught.
    /// </summary>
    public sealed class StorySave
    {
        public const int Version = 1;

        public Chapter Chapter { get; set; } = Chapter.Arrival;
        /// <summary>The furthest chapter of this player, for the page of the chapters.</summary>
        public Chapter Reached { get; set; } = Chapter.Arrival;
        public Difficulty Difficulty { get; set; }
        /// <summary>What the player told the official, or null.</summary>
        public Answer? Answer { get; set; }
        public bool IsAnswerSkipped { get; set; }
        /// <summary>The presenter's shortcut let the days of the strike pass.</summary>
        public bool SkippedDays { get; set; }
        public bool IsFinished { get; set; }
        /// <summary>How often Meryt has shown the first word to Amennakht.</summary>
        public int Meetings { get; set; }
        public int SeenSources { get; set; }
        /// <summary>Where the player stands, as x and z. Null when nobody knows.</summary>
        public Point? Place { get; set; }
        /// <summary>The story is over, and the player lives on in the village.</summary>
        public bool IsStaying { get; set; }
        /// <summary>The player has come to the temple in chapter 6.</summary>
        public bool AtGathering { get; set; }
        public IReadOnlyList<SavedSide> Sides { get; set; } = Array.Empty<SavedSide>();
        public string LastTaught { get; set; }
        public string LastWord { get; set; }
        public IReadOnlyList<string> Met { get; set; } = Array.Empty<string>();
        /// <summary>The signs that a villager remembered wrongly.</summary>
        public IReadOnlyList<string> Variants { get; set; } = Array.Empty<string>();
        /// <summary>Each sign as it was drawn last.</summary>
        public IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<Point>>> Drawings { get; set; } =
            new Dictionary<string, IReadOnlyList<IReadOnlyList<Point>>>();
        public IReadOnlyList<SavedPage> Dictionary { get; set; } = Array.Empty<SavedPage>();

        private JsonValue parts;

        /// <summary>True when the saved game had reached the days of the strike. While the card of that chapter is shown it has not.</summary>
        public bool HasDays => parts?.Find("days") != null;

        public string Write(StoryParts now)
        {
            var json = new JsonText().Open('{').Name("version").Value(Version).Name("chapter").Value(Chapter.ToString())
                .Name("reached").Value(Reached.ToString()).Name("difficulty").Value(Difficulty.ToString());
            if (Answer is { } answer)
                json.Name("answer").Value(answer.ToString()).Name("answerSkipped").Value(IsAnswerSkipped);
            json.Name("skippedDays").Value(SkippedDays).Name("finished").Value(IsFinished).Name("meetings").Value(Meetings).Name("seenSources").Value(SeenSources);
            json.Name("staying").Value(IsStaying).Name("atGathering").Value(AtGathering);
            SavedSide.Write(json.Name("sides"), Sides);
            if (Place is { } place)
                SaveText.Points(json.Name("place"), new[] { place });
            if (LastTaught != null)
                json.Name("lastTaught").Value(LastTaught);
            if (LastWord != null)
                json.Name("lastWord").Value(LastWord);
            SaveText.Names(json.Name("met"), Met);
            SaveText.Names(json.Name("variants"), Variants);
            SaveText.Drawings(json.Name("drawings"), Drawings);
            json.Name("dictionary").Open('[');
            foreach (var page in Dictionary)
                Write(json, page);
            json.Close(']');

            json.Name("parts").Open('{');
            now.Log.Write(json.Name("log"));
            now.Help.Write(json.Name("help"));
            now.Village.Write(json.Name("village"));
            now.Recognizer.Write(json.Name("recognizer"));
            json.Name("teachers").Open('{');
            // Unity finds them in any order. The same game is always the same text.
            foreach (var teacher in now.Teachers.OrderBy(teacher => teacher.Villager.Profile.Id, StringComparer.Ordinal))
            {
                teacher.Player.Write(json.Name(teacher.Villager.Profile.Id).Open('{').Name("player"));
                teacher.Strategies.Write(json.Name("strategies"));
                json.Close('}');
            }
            json.Close('}').Name("luck").Value(now.Luck.Used);
            now.Quests?.Write(json.Name("quests"));
            now.Days?.Write(json.Name("days"));
            now.Question?.Write(json.Name("question"), now.Log);
            return json.Close('}').Close('}').ToString();
        }

        /// <summary>What a list of saves shows about this one.</summary>
        public string Summary(StoryParts now) => new JsonText().Open('{').Name("chapter").Value((int)Chapter).Name("chapterId").Value(Chapter.ToString())
            .Name("day").Value(now.Village.Day + 1).Name("words").Value(StoryWriter.Words(now.Log).Count).Name("finished").Value(IsFinished)
            .Name("difficulty").Value(Difficulty.ToString()).Close('}').ToString();

        /// <summary>Throws <see cref="AIDataException"/> when the text is no save, is damaged or comes from another version.</summary>
        public static StorySave Parse(string text)
        {
            var json = JsonValue.Parse(text, "save");
            int version = json["version"].AsInt();
            if (version != Version)
                throw new AIDataException($"The save has version {version}, and this game reads version {Version}.");
            var save = new StorySave
            {
                Chapter = SaveText.ReadName<Chapter>(json["chapter"]),
                Reached = SaveText.ReadName<Chapter>(json["reached"]),
                Difficulty = SaveText.ReadName<Difficulty>(json["difficulty"]),
                Answer = json.Find("answer") is { } answer ? SaveText.ReadName<Answer>(answer) : (Answer?)null,
                IsAnswerSkipped = json.Find("answerSkipped")?.AsBool() ?? false,
                SkippedDays = json["skippedDays"].AsBool(),
                IsFinished = json["finished"].AsBool(),
                Meetings = json["meetings"].AsInt(),
                SeenSources = json["seenSources"].AsInt(),
                Place = json.Find("place") is { } place ? SaveText.ReadPoints(place)[0] : (Point?)null,
                IsStaying = json.Find("staying")?.AsBool() ?? false,
                AtGathering = json.Find("atGathering")?.AsBool() ?? false,
                Sides = SavedSide.Read(json.Find("sides")),
                LastTaught = json.Find("lastTaught")?.AsString(),
                LastWord = json.Find("lastWord")?.AsString(),
                Met = json["met"].Items.Select(item => item.AsString()).ToList(),
                Variants = json["variants"].Items.Select(item => item.AsString()).ToList(),
                Dictionary = json["dictionary"].Items.Select(ReadPage).ToList(),
                parts = json["parts"]
            };
            var drawings = new Dictionary<string, IReadOnlyList<IReadOnlyList<Point>>>(StringComparer.Ordinal);
            SaveText.ReadDrawings(json["drawings"], drawings);
            save.Drawings = drawings;
            if (save.Chapter == Chapter.Title)
                throw new AIDataException("The save has not begun.");
            return save;
        }

        /// <summary>
        /// Puts everything into the parts of a new game. When it throws, a part of them may have changed already, so the
        /// caller has to begin with new ones.
        /// </summary>
        public void Restore(StoryParts now)
        {
            if (parts == null)
                throw new InvalidOperationException("Only a save that was read can be restored.");
            now.Log.Read(parts["log"]);
            now.Help.Read(parts["help"]);
            now.Recognizer.Read(parts["recognizer"]);
            foreach (var teacher in now.Teachers)
            {
                var json = parts["teachers"][teacher.Villager.Profile.Id];
                teacher.Player.Read(json["player"]);
                teacher.Strategies.Read(json["strategies"]);
            }
            now.Luck.Skip(parts["luck"].AsInt());
            now.Days?.Read(parts["days"]);
            if (now.Quests != null)
                if (parts.Find("quests") is { } quests)
                    now.Quests.Read(quests);
                else
                    // A save from before the quests: the chapters that are over ask for nothing any more.
                    for (var chapter = Chapter.Arrival; chapter < Chapter; chapter++)
                        now.Quests.Finish(chapter, false);
            now.Question = parts.Find("question") is { } question ? JournalQuestion.Read(question, now.Log) : null;
            // Last, because the screen follows the village as soon as it changes.
            now.Village.Read(parts["village"]);
        }

        private static void Write(JsonText json, SavedPage page)
        {
            json.Open('{').Name("id").Value(page.Id).Name("at").Value(page.CreatedAt).Name("translation").Value(page.Translation ?? "");
            if (page.Concept != null)
                json.Name("concept").Value(page.Concept);
            if (page.Drawing != null)
                SaveText.Drawing(json.Name("drawing"), SaveText.ForPage(page.Drawing));
            if (page.Png != null)
                json.Name("png").Value(page.Png);
            json.Close('}');
        }

        private static SavedPage ReadPage(JsonValue json) => new SavedPage
        {
            Id = json["id"].AsString(), CreatedAt = json["at"].AsDouble(), Translation = json["translation"].AsString(),
            Concept = json.Find("concept")?.AsString(), Png = json.Find("png")?.AsString(),
            Drawing = json.Find("drawing") is { } drawing ? SaveText.ReadDrawing(drawing) : null
        };
    }
}
