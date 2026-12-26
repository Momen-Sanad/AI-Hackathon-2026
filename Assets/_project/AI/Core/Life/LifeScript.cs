using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Thoth.AI
{
    /// <summary>A place on the ground, in metres. X goes east and Z goes north.</summary>
    public readonly struct Spot
    {
        public readonly double X, Z;
        public Spot(double x, double z) { X = x; Z = z; }
        internal static Spot Parse(JsonValue json) => new Spot(json["x"].AsDouble(), json["z"].AsDouble());
        public double To(Spot other) => System.Math.Sqrt((X - other.X) * (X - other.X) + (Z - other.Z) * (Z - other.Z));
    }

    /// <summary>What somebody's job is in one quarter of the day: where, how much of the time, and what it looks like.</summary>
    public sealed class WorkShift
    {
        public Spot Place { get; }
        /// <summary>How much of the quarter belongs to the job, from 0 to 1. Before that is done, only something urgent stops it.</summary>
        public double Share { get; }
        public string Mime { get; }
        public StoryText Text { get; }
        /// <summary>True where others can get what this person makes.</summary>
        public bool Sells { get; }
        /// <summary>True for the few who still work when the others sleep.</summary>
        public bool AtNight { get; }

        internal WorkShift(JsonValue json)
        {
            Place = Spot.Parse(json);
            Share = json["share"].AsDouble();
            Mime = json["mime"].AsString();
            Text = StoryText.Parse(json);
            Sells = json.Find("sells")?.AsBool() ?? false;
            AtNight = json.Find("night")?.AsBool() ?? false;
        }
    }

    /// <summary>Something on the ground that somebody can trip over.</summary>
    public sealed class LooseThing
    {
        public Spot Place { get; }
        /// <summary>stone, jar, rope or basket.</summary>
        public string Kind { get; }
        public StoryText Name { get; }

        internal LooseThing(JsonValue json)
        {
            Place = Spot.Parse(json);
            Kind = json["kind"].AsString();
            Name = StoryText.Parse(json);
        }
    }

    /// <summary>Somebody of the village, as life.json describes them.</summary>
    public sealed class PersonProfile
    {
        public string Id { get; }
        public StoryText Name { get; }
        /// <summary>3 leads the village, 2 belongs to the crew, 1 serves it.</summary>
        public int Rank { get; }
        public bool IsWoman { get; }
        /// <summary>False for the five of the story. They stay where they are, but they talk and carry news.</summary>
        public bool Lives { get; }
        /// <summary>Morning, noon, afternoon and evening.</summary>
        public IReadOnlyList<WorkShift> Day { get; }
        /// <summary>Where the day begins.</summary>
        public Spot Work => Day[0].Place;
        public Spot Home { get; }
        public IReadOnlyList<double> Cloth { get; }
        public string Carries { get; }
        public double Temper { get; }
        public double Kindness { get; }
        public double Piety { get; }
        public double Company { get; }
        /// <summary>How often somebody goes to the library.</summary>
        public double Learning { get; }
        /// <summary>Few people could. The others go to the library to have a letter written.</summary>
        public bool Reads { get; }
        /// <summary>What others get here, or null.</summary>
        public StoryText Sells { get; }
        public StoryText About { get; }

        internal PersonProfile(JsonValue json, bool lives)
        {
            Id = json["id"].AsString();
            Name = StoryText.Parse(json);
            Rank = json["rank"].AsInt();
            IsWoman = json["woman"].AsBool();
            Temper = json["temper"].AsDouble();
            Kindness = json["kindness"].AsDouble();
            Lives = lives;
            if (!lives)
                return;
            Day = json["day"].Items.Select(item => new WorkShift(item)).ToList();
            if (Day.Count != 4)
                throw new AIDataException($"life: the day of \"{Id}\" needs four parts.");
            Home = Spot.Parse(json["home"]);
            Cloth = json["cloth"].Items.Select(part => part.AsDouble()).ToList();
            Carries = json["carries"].AsString();
            Piety = json["piety"].AsDouble();
            Company = json["company"].AsDouble();
            Learning = json["learning"].AsDouble();
            Reads = json["reads"].AsBool();
            Sells = json.Find("sells") is { } goods ? StoryText.Parse(goods) : null;
            About = StoryText.Parse(json["about"]);
        }
    }

    public sealed class LifeRules
    {
        public double DaySeconds { get; }
        /// <summary>The share of the day at which the night begins. The clock on the screen says so at the same time.</summary>
        public double NightFrom { get; }
        /// <summary>At least this many seconds between two things that go wrong.</summary>
        public double IncidentEvery { get; }
        /// <summary>Two people who pass each other closer than this may bump into each other.</summary>
        public double BumpWithin { get; }
        /// <summary>Each time that they pass so closely.</summary>
        public double BumpChance { get; }
        /// <summary>How often a bump knocks one of the two over.</summary>
        public double BumpFall { get; }
        public double TripWithin { get; }
        /// <summary>Each time that somebody steps past a thing on the ground.</summary>
        public double TripChance { get; }
        /// <summary>For each second of walking.</summary>
        public double StingChance { get; }
        /// <summary>Somebody helps when their wish to help is at least this strong.</summary>
        public double HelpFrom { get; }
        public double HelpWithin { get; }
        public double CalmWithin { get; }
        public double WaitForHelp { get; }
        public double QuarrelChance { get; }
        public double GreetAgain { get; }

        internal LifeRules(JsonValue json)
        {
            DaySeconds = json["daySeconds"].AsDouble();
            NightFrom = json["nightFrom"].AsDouble();
            IncidentEvery = json["incidentEvery"].AsDouble();
            BumpWithin = json["bumpWithin"].AsDouble();
            BumpChance = json["bumpChance"].AsDouble();
            BumpFall = json["bumpFall"].AsDouble();
            TripWithin = json["tripWithin"].AsDouble();
            TripChance = json["tripChance"].AsDouble();
            StingChance = json["stingChance"].AsDouble();
            HelpFrom = json["helpFrom"].AsDouble();
            HelpWithin = json["helpWithin"].AsDouble();
            CalmWithin = json["calmWithin"].AsDouble();
            WaitForHelp = json["waitForHelp"].AsDouble();
            QuarrelChance = json["quarrelChance"].AsDouble();
            GreetAgain = json["greetAgain"].AsDouble();
        }
    }

    /// <summary>Everything that life.json says: who lives here, how they feel about each other, and the words for it.</summary>
    public sealed class LifeScript
    {
        public LifeRules Rules { get; }
        public IReadOnlyList<PersonProfile> People { get; }
        public IReadOnlyDictionary<int, StoryText> Ranks { get; }
        public IReadOnlyList<(string a, string b, double bond)> Bonds { get; }
        public IReadOnlyList<Spot> Prayer { get; }
        /// <summary>Where water is fetched.</summary>
        public IReadOnlyList<Spot> Water { get; }
        public IReadOnlyList<Spot> Library { get; }
        public IReadOnlyList<LooseThing> Things { get; }
        /// <summary>Two corners of the farmer's field.</summary>
        public (Spot from, Spot to) Field { get; }
        /// <summary>What people say to each other.</summary>
        public LifeTalk Talk { get; }
        /// <summary>What people quarrel about when they talk or trade. The first one is the price.</summary>
        public IReadOnlyList<StoryText> Quarrels { get; }
        private readonly Dictionary<string, StoryText> events, deeds, texts, doing, goodStories, badStories;

        private LifeScript(JsonValue json)
        {
            Rules = new LifeRules(json["rules"]);
            People = json["people"].Items.Select(item => new PersonProfile(item, true))
                .Concat(json["anchors"].Items.Select(item => new PersonProfile(item, false))).ToList();
            Ranks = json["ranks"].Items.ToDictionary(item => item["rank"].AsInt(), StoryText.Parse);
            Bonds = json["bonds"].Items.Select(item => (item.Items[0].AsString(), item.Items[1].AsString(), item.Items[2].AsDouble())).ToList();
            Prayer = json["prayer"].Items.Select(Spot.Parse).ToList();
            Water = json["water"].Items.Select(Spot.Parse).ToList();
            Library = json["library"].Items.Select(Spot.Parse).ToList();
            Things = json["things"].Items.Select(item => new LooseThing(item)).ToList();
            Field = (Spot.Parse(json["field"].Items[0]), Spot.Parse(json["field"].Items[1]));
            Talk = new LifeTalk(this, json["talk"]);
            Quarrels = json["quarrels"].Items.Select(StoryText.Parse).ToList();
            events = Read(json["events"]);
            deeds = Read(json["deeds"]);
            texts = Read(json["texts"]);
            doing = Read(json["doing"]);
            goodStories = Read(json["stories"]["good"]);
            badStories = Read(json["stories"]["bad"]);
            if (People.Select(person => person.Id).Distinct().Count() != People.Count || People.Any(person => !Ranks.ContainsKey(person.Rank)))
                throw new AIDataException("life has two people with one ID, or a rank without a name.");
            foreach (var (a, b, _) in Bonds)
                if (People.All(person => person.Id != a) || People.All(person => person.Id != b))
                    throw new AIDataException($"life has a bond with somebody unknown: {a}, {b}.");
        }

        private static Dictionary<string, StoryText> Read(JsonValue json) => json.Members.ToDictionary(item => item.Key, item => StoryText.Parse(item.Value));

        public static LifeScript Parse(string json) => new LifeScript(JsonValue.Parse(json, "life"));

        public StoryText Text(string key) => texts[key];
        /// <summary>The part of a talk about this cause of a quarrel: "bump", "knock", or its number.</summary>
        internal string KeyOf(StoryText cause) => cause == texts["bump"] ? "bump" : cause == texts["knock"] ? "knock" : Quarrels.ToList().IndexOf(cause).ToString();
        public StoryText Deed(DeedKind deed) => deeds[deed.ToString()];
        /// <summary>What a story says: whether something was worth it.</summary>
        public StoryText Story(LifeStory story) => (story.Surprise > 0 ? goodStories : badStories)[story.What.ToString()];

        /// <summary>Who told somebody about what they do now.</summary>
        public StoryText HeardFrom(Person person, Person teller)
        {
            var line = texts["heardFrom"];
            var what = new LifeEvent(default, person, teller);
            return new StoryText(Fill(line.English, what, name => name.English), Fill(line.Arabic, what, name => name.Arabic));
        }

        /// <summary>A line about something that happened. {a:he|she} follows the person a.</summary>
        public StoryText Say(LifeEvent what)
        {
            var line = events[what.Kind.ToString()];
            return new StoryText(Fill(line.English, what, name => name.English), Fill(line.Arabic, what, name => name.Arabic));
        }

        /// <summary>What somebody does now.</summary>
        public StoryText Say(Person person)
        {
            return Fill(person.Doing == Doing.Work && person.Shift != null ? person.Shift.Text
                : doing[person.Doing == Doing.Read && !person.Profile.Reads ? "Letter" : person.Sleeps ? "Sleep" : person.Doing.ToString()], person, null);
        }

        /// <summary>Puts the names of two people into a line, and what it is about.</summary>
        internal static StoryText Fill(StoryText line, Person a, Person b, StoryText about = null)
        {
            var what = new LifeEvent(default, a, b, about);
            return new StoryText(Fill(line.English, what, name => name.English), Fill(line.Arabic, what, name => name.Arabic));
        }

        private static readonly Regex Forms = new Regex(@"\{([ab]):([^|}]*)\|([^}]*)\}");

        private static string Fill(string line, LifeEvent what, System.Func<StoryText, string> of)
        {
            line = Forms.Replace(line, match =>
                ((match.Groups[1].Value == "a" ? what.A : what.B)?.IsWoman == true ? match.Groups[3] : match.Groups[2]).Value);
            line = line.Replace("{a}", what.A == null ? "" : of(what.A.Name)).Replace("{b}", what.B == null ? "" : of(what.B.Name))
                .Replace("{c}", what.About == null ? "" : of(what.About));
            // Arabic writes "to the" as one word.
            line = line.Replace("لـال", "لل");
            // A sentence can begin with a job: "the priest".
            return line.Length == 0 ? line : char.ToUpperInvariant(line[0]) + line.Substring(1);
        }
    }
}
