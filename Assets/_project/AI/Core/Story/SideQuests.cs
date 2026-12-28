using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    public enum SideState
    {
        /// <summary>The player has not been at its place yet. The map only shows that something is there.</summary>
        NotFound,
        /// <summary>The player knows it, and does not follow it now.</summary>
        Found,
        Active,
        Finished,
        /// <summary>This game has no such quest, for example no talk to follow without the memory of the village.</summary>
        LeftOut
    }

    /// <summary>
    /// A place that a side quest needs, from "spots" in places.json: a point on the ground, or wherever somebody works or
    /// lives. The game looks for the nearest ground to walk on, so another village only needs other numbers.
    /// </summary>
    public sealed class QuestSpot
    {
        public string Id { get; }
        public StoryText Name { get; }
        private readonly Spot place;
        private readonly string person;
        private readonly bool isHome;

        private QuestSpot(JsonValue json)
        {
            Id = json["id"].AsString();
            Name = StoryText.Parse(json);
            person = json.Find("person")?.AsString();
            isHome = json.Find("home")?.AsBool() ?? false;
            if (person == null)
                place = Spot.Parse(json);
        }

        /// <summary>Where it is now. The working place of somebody changes with the hours.</summary>
        public Spot At(LifeSimulation life)
        {
            if (person == null)
                return place;
            var who = life[person];
            return isHome ? who.Profile.Home : (who.Shift ?? who.Profile.Day[0]).Place;
        }

        public static List<QuestSpot> ParseFile(string json)
        {
            var spots = JsonValue.Parse(json, "places").Find("spots")?.Items.Select(item => new QuestSpot(item)).ToList() ?? new List<QuestSpot>();
            if (spots.Select(spot => spot.Id).Distinct().Count() != spots.Count)
                throw new AIDataException("places.spots has the same ID twice.");
            return spots;
        }
    }

    /// <summary>What side_quests.json says about one side quest.</summary>
    public sealed class SideQuestText
    {
        public string Id { get; }
        public StoryText Name { get; }
        /// <summary>One short line that asks the player to come along.</summary>
        public StoryText Invite { get; }
        /// <summary>The first and the last chapter in which it can be played.</summary>
        public Chapter From { get; }
        public Chapter Until { get; }
        /// <summary>The spot where the player finds it.</summary>
        public string Spot { get; }
        public IReadOnlyList<StoryText> Steps { get; }
        /// <summary>Red, green and blue, from 0 to 1.</summary>
        public IReadOnlyList<double> Colour { get; }
        /// <summary>Its own symbol, in a box of 100 by 100. Nobody has to know the colour.</summary>
        public IReadOnlyList<IReadOnlyList<Point>> Sign { get; }
        /// <summary>What is real and what is imagined in it.</summary>
        public StoryText Truth { get; }

        internal SideQuestText(JsonValue json)
        {
            Id = json["id"].AsString();
            Name = StoryText.Parse(json["name"]);
            Invite = StoryText.Parse(json["invite"]);
            if (!Enum.TryParse(json["from"].AsString(), out Chapter from) || !Enum.TryParse(json["until"].AsString(), out Chapter until) || until < from)
                throw new AIDataException($"side_quests: \"{Id}\" has chapters that do not exist.");
            From = from;
            Until = until;
            Spot = json["spot"].AsString();
            Steps = json["steps"].Items.Select(StoryText.Parse).ToList();
            if (Steps.Count < 2 || Steps.Count > 4)
                throw new AIDataException($"side_quests: \"{Id}\" needs two to four steps.");
            Colour = json["colour"].Items.Select(part => part.AsDouble()).ToList();
            Sign = json["sign"].Items.Select(stroke =>
            {
                var numbers = stroke.Items.Select(number => number.AsDouble()).ToList();
                return (IReadOnlyList<Point>)Enumerable.Range(0, numbers.Count / 2).Select(i => new Point(numbers[2 * i], numbers[2 * i + 1])).ToList();
            }).ToList();
            Truth = StoryText.Parse(json["truth"]);
        }

        public bool IsOpenIn(Chapter chapter) => chapter >= From && chapter <= Until;
    }

    /// <summary>Everything in side_quests.json.</summary>
    public sealed class SideQuestScript
    {
        public IReadOnlyList<SideQuestText> Quests { get; }
        private readonly Dictionary<string, StoryText> texts;

        private SideQuestScript(JsonValue json)
        {
            Quests = json["quests"].Items.Select(item => new SideQuestText(item)).ToList();
            texts = json["texts"].Members.ToDictionary(item => item.Key, item => StoryText.Parse(item.Value));
            if (Quests.Select(quest => quest.Id).Distinct().Count() != Quests.Count)
                throw new AIDataException("side_quests has two quests with one ID.");
        }

        public static SideQuestScript Parse(string json) => new SideQuestScript(JsonValue.Parse(json, "side_quests"));
        public StoryText Text(string key) => texts.TryGetValue(key, out var text) ? text : throw new AIDataException($"side_quests has no text \"{key}\".");
        public StoryText Text(string key, Person a, Person b = null, StoryText about = null) => LifeScript.Fill(Text(key), a, b, about);
        public bool Has(string key) => texts.ContainsKey(key);
    }

    /// <summary>What the side quests can see and do. They never change the five of the story, their days or the strike.</summary>
    public sealed class SideWorld
    {
        public LifeSimulation Life;
        public LifeScript People;
        public SideQuestScript Script;
        public IReadOnlyList<QuestSpot> Spots;
        /// <summary>Only to read.</summary>
        public VillageSociety Society;
        public Func<Chapter> Chapter = () => Thoth.AI.Chapter.WordTravels;
        /// <summary>How many pieces lie in the baskets of the market, and how many a full market has.</summary>
        public Func<(int left, int full)> Baskets = () => (0, 0);
        /// <summary>Moves the clock of the daily life forward to this share of the day.</summary>
        public Action<double> MoveClock;

        /// <summary>The nearest ground that people can walk to.</summary>
        public Func<Spot, Spot> Ground = spot => spot;

        public Func<Spot> ScribePlace;
        public Spot At(string spot) => Ground(spot == "archive" && ScribePlace != null
            ? ScribePlace() : Spots.First(item => item.Id == spot).At(Life));
        public StoryText NameOf(string spot) => Spots.First(item => item.Id == spot).Name;
    }

    /// <summary>What the followed side quest wants now.</summary>
    public sealed class SideGoal
    {
        public StoryText Line;
        /// <summary>Where to go. Null when it is not about a place.</summary>
        public Spot? Place;
        /// <summary>Whom to go to. Their body shows where they are.</summary>
        public Person Person;
        /// <summary>The buttons only show when the player is this near. 0: they always show.</summary>
        public double Within;
        /// <summary>A question above the buttons, or null.</summary>
        public StoryText Question;
        public string Hieroglyph;
        public IReadOnlyList<StoryText> Choices = Array.Empty<StoryText>();
    }

    /// <summary>One side quest while it is played. It holds no picture and no clock of its own, so it can be tested.</summary>
    public abstract class SideRun
    {
        protected readonly SideWorld World;
        protected LifeSimulation Life => World.Life;
        protected readonly SideQuestText Quest;
        protected Spot Player;

        /// <summary>The step that is open now, from 0.</summary>
        public int Step { get; protected set; }
        public SideGoal Goal { get; protected set; }
        public bool IsFinished { get; private set; }
        /// <summary>The page for the village book, with the real values of this game.</summary>
        public IReadOnlyList<StoryText> Card { get; private set; } = Array.Empty<StoryText>();
        /// <summary>The last thing somebody said, or what the player saw. The person is null for the second.</summary>
        public (Person who, StoryText text) Said { get; private set; }
        /// <summary>Counts what was said, so that the game sees something new.</summary>
        public int SaidCount { get; private set; }

        protected SideRun(SideWorld world, SideQuestText quest)
        {
            World = world;
            Quest = quest;
        }

        public void Go(Spot player, double seconds)
        {
            if (IsFinished)
                return;
            Player = player;
            Look(seconds);
        }

        protected abstract void Look(double seconds);
        /// <summary>The player pressed one of the buttons of the goal.</summary>
        public abstract void Choose(int choice);
        /// <summary>The player does something else for a while.</summary>
        public virtual void Rest() { }

        protected void Say(Person who, StoryText text)
        {
            Said = (who, text);
            SaidCount++;
        }

        protected void Finish(params StoryText[] card)
        {
            Card = card.Where(line => line != null).ToList();
            Goal = null;
            Step = Quest.Steps.Count;
            IsFinished = true;
        }

        protected StoryText Text(string key, Person a = null, Person b = null, StoryText about = null) => a == null && b == null && about == null ? World.Script.Text(key) : World.Script.Text(key, a, b, about);
        protected static StoryText Number(double number) => new StoryText(number.ToString("0", System.Globalization.CultureInfo.InvariantCulture), number.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
        protected static StoryText Join(params StoryText[] parts)
        {
            var all = parts.Where(part => part != null).ToList();
            return new StoryText(string.Join(" ", all.Select(part => part.English)), string.Join(" ", all.Select(part => part.Arabic)));
        }
        protected double Away(Spot place) => Player.To(place);
        protected double Away(Person person) => Player.To(person.Place);

        /// <summary>Everybody the player needs is asleep, or nobody is about: a button passes the time until the morning.</summary>
        protected SideGoal UntilMorning(StoryText line) => new SideGoal { Line = line, Choices = World.MoveClock == null ? Array.Empty<StoryText>() : new[] { Text("waitMorning") } };
        protected void PassUntilMorning() => World.MoveClock?.Invoke(0.03);

        internal static SideRun Create(SideWorld world, SideQuestText quest) => quest.Id switch
        {
            "quarrel" => new QuarrelRun(world, quest),
            "basket" => new BasketRun(world, quest),
            "whoTold" => new WhoToldRun(world, quest),
            "baker" => new BakerRun(world, quest),
            "water" => new WaterRun(world, quest),
            "record" or "delivery" or "doors" => new VillageVisitRun(world, quest),
            _ => throw new AIDataException($"side_quests has the unknown quest \"{quest.Id}\".")
        };
    }

    /// <summary>What a saved game keeps of one side quest. A quest that was not finished starts again from its first step.</summary>
    public sealed class SavedSide
    {
        public string Id { get; set; }
        public SideState State { get; set; }
        /// <summary>The page of the village book. Empty until the quest is finished.</summary>
        public IReadOnlyList<StoryText> Card { get; set; } = Array.Empty<StoryText>();

        internal static void Write(JsonText json, IReadOnlyList<SavedSide> sides)
        {
            json.Open('[');
            foreach (var side in sides)
            {
                json.Open('{').Name("id").Value(side.Id).Name("state").Value(side.State.ToString()).Name("card").Open('[');
                foreach (var line in side.Card)
                    json.Open('[').Value(line.English).Value(line.Arabic).Close(']');
                json.Close(']').Close('}');
            }
            json.Close(']');
        }

        /// <summary>A save from before the side quests has none.</summary>
        internal static IReadOnlyList<SavedSide> Read(JsonValue json) => json == null ? new List<SavedSide>() : json.Items.Select(side => new SavedSide
        {
            Id = side["id"].AsString(),
            State = SaveText.ReadName<SideState>(side["state"]),
            Card = side["card"].Items.Select(line => line.Items.ToList()).Select(line => new StoryText(line[0].AsString(), line[1].AsString())).ToList()
        }).ToList();
    }

    /// <summary>
    /// The side quests of one game. They are never needed: no chapter waits for them, and what was not finished is never shown
    /// as if it had happened. One is followed at a time, and one that was left goes on where it stopped.
    /// </summary>
    public sealed class SideQuestBook
    {
        private sealed class Entry
        {
            public SideQuestText Text;
            public SideState State;
            public SideRun Run;
            /// <summary>The page of a quest that was finished before the game was saved.</summary>
            public IReadOnlyList<StoryText> Card;
        }

        private readonly SideWorld world;
        private readonly List<Entry> entries;

        public event Action<SideQuestText> Changed;

        public SideQuestBook(SideWorld world)
        {
            this.world = world;
            entries = world.Script.Quests.Select(quest => new Entry { Text = quest }).ToList();
            foreach (var entry in entries)
                if (world.Spots.All(spot => spot.Id != entry.Text.Spot) || entry.Text.Id == "whoTold" && world.Life.Memory == null)
                    entry.State = SideState.LeftOut;
        }

        private Entry Find(string id) => entries.First(entry => entry.Text.Id == id);
        public IReadOnlyList<SideQuestText> All => entries.Where(entry => entry.State != SideState.LeftOut).Select(entry => entry.Text).ToList();
        public SideState StateOf(string id) => Find(id).State;
        public SideRun RunOf(string id) => Find(id).Run;
        public SideQuestText Followed { get; private set; }
        public SideRun Run => Followed == null ? null : Find(Followed.Id).Run;
        /// <summary>The page of a finished quest.</summary>
        public IReadOnlyList<StoryText> CardOf(string id) => Find(id) is var entry && entry.Run != null ? entry.Run.Card : entry.Card ?? Array.Empty<StoryText>();

        /// <summary>Every quest that the player has found.</summary>
        public IReadOnlyList<SavedSide> Save() => entries.Where(entry => entry.State is SideState.Found or SideState.Active or SideState.Finished)
            .Select(entry => new SavedSide
            {
                Id = entry.Text.Id, State = entry.State,
                Card = entry.State == SideState.Finished ? CardOf(entry.Text.Id) : Array.Empty<StoryText>()
            }).ToList();

        /// <summary>Puts a saved game into a new book. Unknown quests are passed over.</summary>
        public void Load(IEnumerable<SavedSide> saved)
        {
            foreach (var side in saved)
            {
                var entry = entries.FirstOrDefault(item => item.Text.Id == side.Id);
                if (entry == null || entry.State == SideState.LeftOut)
                    continue;
                entry.State = side.State == SideState.Finished ? SideState.Finished : SideState.Found;
                entry.Card = side.State == SideState.Finished ? side.Card : null;
            }
        }

        public int FinishedCount => entries.Count(entry => entry.State == SideState.Finished);

        /// <summary>For a game that has no way to its place.</summary>
        public void LeaveOut(string id) => Find(id).State = SideState.LeftOut;

        /// <summary>True when it can be played now, or was finished.</summary>
        public bool IsOnMap(string id)
        {
            var entry = Find(id);
            return entry.State == SideState.Finished || entry.State != SideState.LeftOut && IsOpen(entry.Text);
        }

        /// <summary>After the last page everything is open again, for whoever stays in the village.</summary>
        public bool IsAfterStory { get; set; }

        public bool IsOpen(SideQuestText quest) => IsAfterStory ? quest.Id != "basket" : quest.IsOpenIn(world.Chapter());

        /// <summary>Where its marker stands on the maps: at the next step, or at the place where it begins.</summary>
        public Spot PlaceOf(string id)
        {
            var entry = Find(id);
            if (entry.State is SideState.Active or SideState.Found && entry.Run?.Goal is { } goal)
                if (goal.Person != null)
                    return goal.Person.Place;
                else if (goal.Place is { } place)
                    return place;
            return world.At(entry.Text.Spot);
        }

        /// <summary>The player came near its place.</summary>
        public void Discover(string id)
        {
            var entry = Find(id);
            if (entry.State == SideState.NotFound && IsOpen(entry.Text))
                Set(entry, SideState.Found);
        }

        /// <summary>Follows it, and puts another one aside. False when it cannot be played now.</summary>
        public bool Follow(string id)
        {
            var entry = Find(id);
            if (entry.State is SideState.Finished or SideState.LeftOut || !IsOpen(entry.Text))
                return false;
            if (Followed != null && Followed != entry.Text)
                Leave();
            entry.Run ??= SideRun.Create(world, entry.Text);
            Followed = entry.Text;
            Set(entry, SideState.Active);
            return true;
        }

        /// <summary>Puts the followed one aside. It keeps its step.</summary>
        public void Leave()
        {
            if (Followed == null)
                return;
            var entry = Find(Followed.Id);
            Followed = null;
            entry.Run.Rest();
            Set(entry, SideState.Found);
        }

        public void Go(Spot player, double seconds)
        {
            if (Followed == null)
                return;
            // Its chapters are over. Nothing of it is told as if it had happened.
            if (!IsOpen(Followed))
            {
                Leave();
                return;
            }
            var entry = Find(Followed.Id);
            int step = entry.Run.Step;
            entry.Run.Go(player, seconds);
            Settle(entry, step);
        }

        public void Choose(int choice)
        {
            if (Run?.Goal == null || choice < 0 || choice >= Run.Goal.Choices.Count)
                return;
            var entry = Find(Followed.Id);
            int step = entry.Run.Step;
            entry.Run.Choose(choice);
            Settle(entry, step);
        }

        private void Settle(Entry entry, int step)
        {
            if (entry.Run.IsFinished)
            {
                Followed = null;
                Set(entry, SideState.Finished);
            }
            else if (entry.Run.Step != step)
                Changed?.Invoke(entry.Text);
        }

        private void Set(Entry entry, SideState state)
        {
            if (entry.State == state)
                return;
            entry.State = state;
            Changed?.Invoke(entry.Text);
        }
    }

    // -------------------------------------------------------------------- The quarrel

    /// <summary>
    /// Two people quarrel after a bump. The player hears both and somebody who saw it, and then decides what to do. A quarrel
    /// that happened by itself comes first. When there is none for a while, two people who are likely to quarrel anyway bump
    /// into each other, by the simulation's own rules (<see cref="LifeSimulation.StartBump"/>).
    /// </summary>
    internal sealed class VillageVisitRun : SideRun
    {
        private static readonly string[] Homes = { "homeA", "homeB", "homeC" };
        private static readonly string[] Residents = { "baker", "healer", "potter" };
        private readonly List<StoryText> findings = new List<StoryText>();
        private bool IsRecord => Quest.Id == "record";
        private bool IsHousehold => Quest.Id == "doors";

        public VillageVisitRun(SideWorld world, SideQuestText quest) : base(world, quest) { }

        protected override void Look(double seconds)
        {
            Goal = new SideGoal { Line = Quest.Steps[Step], Within = 3 };
            if (IsHousehold)
            {
                if (Step < Homes.Length)
                {
                    Goal.Place = World.At(Homes[Step]);
                    Goal.Choices = new[] { Text("checkHome") };
                }
                else
                {
                    Goal.Within = 0;
                    Goal.Choices = new[] { Text("reflect") };
                }
                return;
            }
            if (Step < 2)
            {
                Goal.Place = World.At(IsRecord ? (Step == 0 ? "recordA" : "recordB") : (Step == 0 ? "boat" : "cargo"));
                Goal.Choices = new[] { Text("inspect") };
            }
            else if (Step == 2)
            {
                Goal.Place = World.At(IsRecord ? "recordB" : "dockTalk");
                Goal.Hieroglyph = IsRecord ? "water" : "hungry";
                Goal.Question = Text("readSign");
                Goal.Choices = new[] { Text("yesBread"), Text("yesWater"), Text("yesHungry") };
            }
            else
            {
                Goal.Place = World.At("archive");
                Goal.Choices = new[] { Text("report") };
            }
        }

        public override void Choose(int choice)
        {
            if (Goal.Place is { } place && Away(place) > Goal.Within)
                return;
            if (IsHousehold)
            {
                if (Step == Homes.Length)
                {
                    findings.Add(Text(World.Society.DaysLate > 0 || Life.DaysLate > 0 ? "homeCrisis" : "homeEnd"));
                    Finish(findings.ToArray());
                    return;
                }
                var who = Life[Residents[Step]];
                var need = Text(who.Hunger > 0.6 ? "homeHungry" : who.Purse <= 2 ? "homeLow" : "homeEnough");
                var memory = Life.Memory?.Of(who).LastOrDefault();
                var line = Join(need, memory == null ? World.People.Say(who) : World.People.Story(memory));
                Say(who, line);
                findings.Add(Join(who.Profile.Name, need));
            }
            else if (Step < 2)
            {
                var line = Text(IsRecord ? (Step == 0 ? "westRecord" : "eastRecord") : (Step == 0 ? "boatLook" : "cargoLook"));
                Say(null, line);
                findings.Add(line);
            }
            else if (Step == 2 && choice != (IsRecord ? 1 : 2))
            {
                Say(null, Text("tryAgain"));
                return;
            }
            else if (IsRecord || Step == 3)
            {
                findings.Add(Text(IsRecord ? "recordResult" : "deliveryResult"));
                Finish(findings.ToArray());
                return;
            }
            else
                Say(null, Text("deliveryResult"));
            Step++;
            Look(0);
        }
    }

    internal sealed class QuarrelRun : SideRun
    {
        private const double RealFirst = 12, Near = 3.2, Angry = -0.15, Fond = 0.15, NearMarket = 16;
        private enum Way { None, Apology, Together, Alone }

        private QuarrelRecord quarrel;
        private Person walker, target, witness;
        private bool heardA, heardB;
        private Way way;
        private double waited, sent, before;
        private StoryText saw;

        public QuarrelRun(SideWorld world, SideQuestText quest) : base(world, quest) { }

        internal QuarrelRecord Record => quarrel;

        protected override void Look(double seconds)
        {
            waited += seconds;
            if (quarrel == null)
            {
                FindOne(seconds);
                return;
            }
            if (!quarrel.IsOver)
            {
                Goal = new SideGoal { Line = Text("quarrelWatch", quarrel.A, quarrel.B), Person = quarrel.A };
                return;
            }
            if (!heardA || !heardB)
            {
                // Whoever is awake, and nearer.
                var who = new[] { (person: quarrel.A, heard: heardA), (person: quarrel.B, heard: heardB) }.Where(item => !item.heard)
                    .OrderBy(item => item.person.Sleeps).ThenBy(item => item.person == target ? -2 : 0).ThenBy(item => Away(item.person)).First().person;
                target = who;
                Goal = who.Sleeps ? UntilMorning(Text("sleeps", who))
                    : new SideGoal { Line = Text("quarrelHear", who), Person = who, Within = Near, Choices = new[] { Text("quarrelAsk", who) } };
                return;
            }
            if (saw == null && (witness = FindWitness()) != null)
            {
                Step = 2;
                Goal = new SideGoal { Line = Text("quarrelWitness", witness), Person = witness, Within = Near, Choices = new[] { Text("quarrelSaw", witness) } };
                return;
            }
            Step = 3;
            switch (way)
            {
                case Way.None:
                    Goal = new SideGoal
                    {
                        Line = Text("quarrelDecide"), Question = Text("quarrelWhat", quarrel.A, quarrel.B),
                        Choices = new[] { Text("quarrelApology", quarrel.A, quarrel.B), Text("quarrelTogether", quarrel.A, quarrel.B), Text("quarrelAlone") }
                    };
                    break;
                case Way.Apology:
                    Goal = quarrel.B.Sleeps ? UntilMorning(Text("sleeps", quarrel.B))
                        : new SideGoal { Line = Text("quarrelCarry", quarrel.A, quarrel.B), Person = quarrel.B, Within = Near, Choices = new[] { Text("quarrelGive", quarrel.A, quarrel.B) } };
                    break;
                case Way.Together:
                    Goal = new SideGoal { Line = Text("quarrelMeet", quarrel.A, quarrel.B), Person = quarrel.A };
                    MeetAgain(seconds);
                    break;
            }
        }

        private void FindOne(double seconds)
        {
            var market = World.At(Quest.Spot);
            Goal = new SideGoal { Line = Text("quarrelWait"), Place = market };
            quarrel = Life.PastQuarrels.LastOrDefault(item => item.Cause is "bump" or "knock" && item.A.Profile.Lives && item.B.Profile.Lives);
            if (quarrel != null)
            {
                before = quarrel.BondBefore;
                Step = 1;
                return;
            }
            if (waited < RealFirst || Life.IsQuiet)
                return;
            if (walker != null)
            {
                sent += seconds;
                if (walker.Place.To(target.Place) < 2 && Life.StartBump(walker, target))
                {
                    (walker, target) = (null, null);
                    return;
                }
                if (sent > 25 || walker.Doing != Doing.Talk || walker.Partner != target)
                    walker = target = null;
                return;
            }
            // Nobody quarrelled by themselves. The two for whom a quarrel is likeliest by the usual rules meet now.
            var free = Life.People.Where(person => Life.CanCome(person) && person.Place.To(market) < NearMarket).ToList();
            foreach (var (one, other) in free.SelectMany(one => free.Where(other => other != one).Select(other => (one, other)))
                         .OrderByDescending(pair => Life.QuarrelRisk(pair.one, pair.other) - 0.02 * pair.one.Place.To(pair.other.Place)))
                if (Life.Bring(one, other))
                {
                    (walker, target, sent) = (one, other, 0);
                    break;
                }
            if (free.Count < 2 && Life.IsNight)
                Goal = UntilMorning(Text("quarrelNight"));
        }

        private Person FindWitness()
        {
            var all = quarrel.Witnesses.Where(person => !person.Sleeps).ToList();
            return all.Contains(witness) ? witness : all.OrderBy(Away).FirstOrDefault();
        }

        private void MeetAgain(double seconds)
        {
            sent += seconds;
            Person a = quarrel.A, b = quarrel.B;
            if (walker == null)
            {
                if (a.Sleeps || b.Sleeps)
                    Goal = UntilMorning(Text("sleeps", a.Sleeps ? a : b));
                else if (Life.Bring(a, b))
                    (walker, target, sent) = (a, b, 0);
                else if (Life.Bring(b, a))
                    (walker, target, sent) = (b, a, 0);
                return;
            }
            // They stand together and talk.
            if (walker.Doing == Doing.Talk && walker.Partner == target && !walker.IsWalking)
            {
                Life.PeaceByPlayer(a, b);
                End("quarrelTogetherDone");
            }
            else if (sent > 60 || walker.Doing != Doing.Talk)
                walker = null;
        }

        public override void Choose(int choice)
        {
            if (Goal.Line.English == Text("sleeps", target ?? quarrel?.A).English || Goal.Choices.Count == 1 && Goal.Choices[0].English == Text("waitMorning").English)
            {
                PassUntilMorning();
                return;
            }
            if (!heardA || !heardB)
            {
                bool isA = target == quarrel.A;
                heardA |= isA;
                heardB |= !isA;
                Say(target, Tell(target, isA));
                target = null;
                return;
            }
            if (Step == 2)
            {
                saw = Saw(witness);
                Say(witness, saw);
                return;
            }
            if (way == Way.None)
            {
                way = choice == 0 ? Way.Apology : choice == 1 ? Way.Together : Way.Alone;
                walker = null;
                if (way == Way.Alone)
                    End("quarrelAloneDone");
                return;
            }
            if (way != Way.Apology)
                return;
            Life.PeaceByPlayer(quarrel.A, quarrel.B);
            Say(quarrel.B, Text("quarrelThanks", quarrel.B, quarrel.A));
            End("quarrelApologyDone");
        }

        /// <summary>Only what the simulation knows: where they were going, who walked into whom, how it ended and how they feel now.</summary>
        private StoryText Tell(Person who, bool isA)
        {
            Person other = isA ? quarrel.B : quarrel.A;
            string was = "was" + (isA ? quarrel.WasDoing : quarrel.OtherWasDoing);
            double bond = who.Bond(other);
            return Join(Text(World.Script.Has(was) ? was : "wasWalking", who, other), Text(quarrel.Cause == "knock" ? "quarrelKnock" : isA ? "quarrelIWalked" : "quarrelTheyWalked", who, other),
                quarrel.Judge != null ? Text("quarrelJudge", who, quarrel.Judge) : Text("quarrelWalkedOff", who, other),
                Text(bond < Angry ? "bondAngry" : bond < Fond ? "bondCool" : "bondFond", who, other));
        }

        private StoryText Saw(Person who)
        {
            double one = who.Bond(quarrel.A), two = who.Bond(quarrel.B);
            var liked = Math.Abs(one - two) > 0.1 ? one > two ? quarrel.A : quarrel.B : null;
            return Join(Text("quarrelWitnessSays", quarrel.A, quarrel.B), liked == null ? Text("quarrelNeither", quarrel.A, quarrel.B) : Text("quarrelLikes", who, liked));
        }

        private void End(string key)
        {
            StoryText Feeling(double bond) => Number(100 * bond);
            // What people saw, and who can tell it on by now.
            int know = way == Way.Alone ? 0 : quarrel.Witnesses.Count;
            Finish(Text(quarrel.Cause == "knock" ? "quarrelCardKnock" : "quarrelCard", quarrel.A, quarrel.B), Text(key, quarrel.A, quarrel.B),
                Text("quarrelFeeling", quarrel.A, quarrel.B).With(("before", Feeling(before)), ("after", Feeling(quarrel.BondAfter)), ("now", Feeling(quarrel.A.Bond(quarrel.B)))),
                know == 0 ? Text(quarrel.WasStarted ? "quarrelStarted" : "quarrelReal") : Join(Text(quarrel.WasStarted ? "quarrelStarted" : "quarrelReal"), Text("quarrelSpread")));
        }

        public override void Rest() => walker = null;
    }

    // -------------------------------------------------------------------- The empty basket

    /// <summary>What the player saw at the market, in a house and at the temple.</summary>
    public sealed class BasketLook
    {
        public int DaysLate, Pieces, FullPieces, Goods, Praying;
        /// <summary>The food in the house in days, how hungry the one who lives there is, and how much the nine miss a prayer. The last two from 0 to 1.</summary>
        public double Food, Hunger, Devotion;
        internal readonly HashSet<string> Seen = new HashSet<string>();
    }

    /// <summary>
    /// Three places when the wages are first late and once more when the strike is near. The numbers are those of the
    /// simulation. Then the player puts the reasons in order.
    /// </summary>
    internal sealed class BasketRun : SideRun
    {
        internal const string Home = "water_carrier";
        private const double Near = 4.2;
        private const int SecondDay = 3;
        private static readonly string[] Places = { "stall", "house", "temple" };
        internal static readonly string[] Reasons = { "reasonLate", "reasonFood", "reasonWord", "reasonDecide", "reasonStrike" };
        /// <summary>The order on the buttons. Not the right one, and the same in every game.</summary>
        private static readonly int[] Shuffled = { 3, 1, 4, 0, 2 };

        internal readonly BasketLook First = new BasketLook(), Second = new BasketLook();
        private readonly List<int> ordered = new List<int>();

        public BasketRun(SideWorld world, SideQuestText quest) : base(world, quest) { }

        private bool CanLookAgain => World.Chapter() == Chapter.WeAreHungry && World.Society.Day >= SecondDay;

        protected override void Look(double seconds)
        {
            if (First.Seen.Count < Places.Length)
            {
                Visit(First, "basketFirst");
                return;
            }
            if (Second.Seen.Count < Places.Length)
            {
                Step = 1;
                if (CanLookAgain)
                    Visit(Second, "basketAgain");
                else
                    Goal = new SideGoal { Line = Text("basketLater") };
                return;
            }
            Step = 2;
            Goal = new SideGoal
            {
                Line = Text("basketOrder").With(("n", Number(ordered.Count)), ("all", Number(Reasons.Length))), Question = Text(ordered.Count == 0 ? "basketWhatFirst" : "basketWhatNext"),
                Choices = Shuffled.Where(reason => !ordered.Contains(reason)).Select(reason => Text(Reasons[reason])).ToList()
            };
        }

        private void Visit(BasketLook look, string line)
        {
            string next = Places.Where(place => !look.Seen.Contains(place)).OrderBy(place => Away(World.At(place))).First();
            Goal = new SideGoal { Line = Text(line).With(("place", World.NameOf(next)), ("n", Number(look.Seen.Count)), ("all", Number(Places.Length))), Place = World.At(next) };
            if (Away(World.At(next)) > Near)
                return;
            look.Seen.Add(next);
            look.DaysLate = Math.Max(1, World.Society.DaysLate);
            var live = Life.People.Where(person => person.Profile.Lives).ToList();
            switch (next)
            {
                case "stall":
                    (look.Pieces, look.FullPieces) = World.Baskets();
                    look.Goods = live.Sum(person => person.Goods);
                    Say(null, Text("basketMarket").With(("n", Number(look.Pieces)), ("all", Number(look.FullPieces)), ("goods", Number(look.Goods))));
                    break;
                case "house":
                    var owner = World.Society.Find(Home);
                    (look.Food, look.Hunger) = (owner.Food, owner.Hunger);
                    Say(null, Text("basketHouse", Life[Home]).With(("food", Days(look.Food)), ("hunger", Number(100 * look.Hunger))));
                    break;
                default:
                    var temple = World.At("temple");
                    look.Praying = live.Count(person => person.Doing == Doing.Pray || person.Place.To(temple) < 5);
                    look.Devotion = live.Average(person => person.Devotion);
                    Say(null, Text("basketTemple").With(("n", Number(look.Praying)), ("need", Number(100 * look.Devotion))));
                    break;
            }
        }

        private static StoryText Days(double days)
        {
            string number = days.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            return new StoryText(number, number);
        }

        public override void Choose(int choice)
        {
            int reason = Shuffled.Where(item => !ordered.Contains(item)).ElementAt(choice);
            if (reason != ordered.Count)
            {
                Say(null, Text("basketWrong"));
                return;
            }
            ordered.Add(reason);
            if (ordered.Count < Reasons.Length)
            {
                Say(null, Text("basketRight"));
                return;
            }
            Finish(Text("basketCardMarket").With(("a", Number(First.Pieces)), ("b", Number(Second.Pieces)), ("all", Number(First.FullPieces))),
                Text("basketCardHouse", Life[Home]).With(("a1", Days(First.Food)), ("b1", Days(Second.Food)), ("c1", Number(100 * First.Hunger)), ("d1", Number(100 * Second.Hunger))),
                Text("basketCardTemple").With(("a", Number(First.Praying)), ("b", Number(Second.Praying))), Text("basketCardWhy"));
        }
    }

    // -------------------------------------------------------------------- Who told you?

    /// <summary>
    /// Follows one real story from whoever lived it to the last one who heard it. With every mouth it counts less, and it counts
    /// more from somebody they trust: these are the numbers with which the village learns (<see cref="VillageMemory"/>).
    /// </summary>
    internal sealed class WhoToldRun : SideRun
    {
        private const double RealFirst = 15, Patience = 90, Near = 3.2;
        private const int MostLinks = 3;

        private List<Telling> chain;
        private int asked;
        private Person walker, listener, target;
        private double waited, sent;
        private int wrong;

        public WhoToldRun(SideWorld world, SideQuestText quest) : base(world, quest) { }

        internal IReadOnlyList<Telling> Chain => chain;

        /// <summary>The longest way of one story through the village, from its first telling on.</summary>
        internal static List<Telling> Longest(IReadOnlyList<Telling> tellings)
        {
            var best = new List<Telling>();
            foreach (var first in tellings.Where(item => item.Mouths == 0))
            {
                var way = new List<Telling> { first };
                while (way.Count < MostLinks && tellings.Where(item => item.Story == first.Story && item.Teller == way[way.Count - 1].Listener && item.Time >= way[way.Count - 1].Time
                           && way.All(old => old.Teller != item.Listener) && item.Listener != first.Of).OrderByDescending(item => item.Weight).FirstOrDefault() is { } next)
                    way.Add(next);
                if (way.Count >= best.Count)
                    best = way;
            }
            return best;
        }

        protected override void Look(double seconds)
        {
            waited += seconds;
            if (chain == null)
            {
                FindOne(seconds);
                return;
            }
            // The one who tells it first, then everybody who heard it.
            if (asked <= chain.Count)
            {
                target = asked == 0 ? chain[0].Teller : chain[asked - 1].Listener;
                Step = asked == 0 ? 1 : 2;
                Goal = target.Sleeps ? UntilMorning(Text("sleeps", target))
                    : new SideGoal { Line = Text(asked == 0 ? "toldFirst" : "toldNext", target), Person = target, Within = Near, Choices = new[] { Text(asked == 0 ? "toldWhat" : "toldWho", target) } };
                return;
            }
            Step = 3;
            Goal = new SideGoal { Line = Text("toldGuess"), Question = Text("toldQuestion"), Choices = People().Select(person => Capital(person.Profile.Name)).ToList() };
        }

        private List<Person> People() => new[] { chain[0].Teller }.Concat(chain.Select(item => item.Listener)).ToList();

        private static StoryText Capital(StoryText name) => new StoryText(char.ToUpperInvariant(name.English[0]) + name.English.Substring(1), name.Arabic);

        private void FindOne(double seconds)
        {
            var place = World.At(Quest.Spot);
            Goal = new SideGoal { Line = Text("toldWait"), Place = place };
            var best = Longest(Life.Memory.Tellings);
            // A story that went through two talks shows more than one that went through a single one.
            if (best.Count >= 2 || best.Count == 1 && waited > Patience)
            {
                chain = best;
                Step = 1;
                return;
            }
            if (waited < RealFirst || Life.IsQuiet)
                return;
            if (walker != null)
            {
                sent += seconds;
                if (sent > 45 || walker.Doing != Doing.Talk || walker.Partner != listener)
                    walker = null;
                return;
            }
            // Nobody told one far enough. Two people who have time and something to tell go and talk, by the usual rules.
            var free = Life.People.Where(Life.CanCome).ToList();
            if (best.Count == 1 && best[0].Listener is { } knows && free.Contains(knows))
                foreach (var other in free.Where(other => other != knows && other != best[0].Teller && Life.Memory.StoryFor(knows, other)?.Id == best[0].Story)
                             .OrderBy(other => other.Place.To(knows.Place)))
                    if (Send(knows, other))
                        return;
            foreach (var (one, other) in free.SelectMany(one => free.Where(other => other != one).Select(other => (one, other)))
                         .Where(pair => Life.Memory.StoryFor(pair.one, pair.other) is { Mouths: 0 }).OrderBy(pair => pair.one.Place.To(pair.other.Place)))
                if (Send(one, other))
                    return;
            if (free.Count < 2 && Life.IsNight)
                Goal = UntilMorning(Text("quarrelNight"));
        }

        private bool Send(Person one, Person other)
        {
            if (!Life.Bring(one, other))
                return false;
            (walker, listener, sent) = (one, other, 0);
            return true;
        }

        public override void Choose(int choice)
        {
            if (chain == null || asked <= chain.Count && target.Sleeps)
            {
                PassUntilMorning();
                return;
            }
            if (asked <= chain.Count)
            {
                Say(target, asked == 0 ? First() : Heard(chain[asked - 1]));
                asked++;
                return;
            }
            // Who lived it learned most from it. Everybody after that less.
            if (choice != 0)
            {
                wrong++;
                Say(null, Text(wrong == 1 ? "toldWrong" : "toldWrongAgain"));
                return;
            }
            var lines = chain.Select(item => Text("toldCard", item.Listener, item.Teller).With(("trust", Number(100 * item.Trust)), ("n", Number(100 * item.Weight)))).ToList();
            Finish(new[] { Text(chain[0].Teller == chain[0].Of ? "toldCardFirst" : "toldCardSaw", chain[0].Teller, chain[0].Of, World.People.Story(chain[0].What)) }
                .Concat(lines).ToArray());
        }

        private StoryText First() => Text(chain[0].Teller == chain[0].Of ? "toldLived" : "toldSaw", chain[0].Teller, chain[0].Of, World.People.Story(chain[0].What));

        private StoryText Heard(Telling telling)
        {
            double bond = telling.Listener.Bond(telling.Teller);
            return Join(Text("toldHeard", telling.Listener, telling.Teller, World.People.Story(telling.What)),
                Text(bond > 0.3 ? "toldTrusts" : bond > 0.05 ? "toldKnows" : "toldHardly", telling.Listener, telling.Teller),
                Text("toldCounts").With(("n", Number(100 * telling.Weight))));
        }

        public override void Rest() => walker = null;
    }

    // -------------------------------------------------------------------- A day with the baker

    /// <summary>Her work, a trade, a talk and the night. All of it really happens in the simulation, and a button passes the hours.</summary>
    internal sealed class BakerRun : SideRun
    {
        private const string Who = "baker";
        private const double Near = 4.5, Sees = 9, HelpAfter = 12;
        private readonly List<string> buyers = new List<string>();
        private Person buyer, friend, sent;
        private double waited;
        private bool isListening;

        public BakerRun(SideWorld world, SideQuestText quest) : base(world, quest) => World.Life.Happened += Hear;

        private Person Baker => Life[Who];

        private void Hear(LifeEvent what)
        {
            if (what.Kind != LifeEventKind.Traded || what.B?.Id != Who || IsFinished || !isListening)
                return;
            buyers.Add(what.A.Id);
            if (Step == 1 && Away(Baker) < Sees)
                buyer = Life[what.A.Id];
        }

        protected override void Look(double seconds)
        {
            isListening = true;
            waited += seconds;
            if (Step < 3 && (Baker.Sleeps || Life.IsNight))
            {
                Goal = UntilMorning(Text("bakerSleeps"));
                return;
            }
            switch (Step)
            {
                case 0:
                    Goal = new SideGoal { Line = Text("bakerWork"), Person = Baker };
                    if (Baker.Doing != Doing.Work && waited > 25 && Life.CanCome(Baker) && Away(Baker) < Near || Baker.Doing == Doing.Work && !Baker.IsWalking && Away(Baker) < Near)
                    {
                        Say(null, Join(Baker.Doing == Doing.Work ? World.People.Say(Baker) is { } work ? new StoryText(work.English.TrimEnd('.') + ".", work.Arabic.TrimEnd('.') + ".") : null : null, Text("bakerGoods").With(("n", Number(Baker.Goods)), ("grain", Number(Baker.Purse)))));
                        Next();
                    }
                    break;
                case 1:
                    Goal = Pass(Text("bakerTrade"));
                    if (buyer != null)
                    {
                        Say(null, Text("bakerTraded", buyer, Baker, Baker.Profile.Sells).With(("n", Number(Baker.Goods))));
                        Next();
                    }
                    // Nobody came by themselves: whoever is hungriest and can pay goes shopping now.
                    else if (waited > HelpAfter && Away(Baker) < Sees)
                        Send(person => Life.SendToBuy(person, Baker), person => person.Hunger);
                    break;
                case 2:
                    Goal = Pass(Text("bakerTalk"));
                    var partner = Baker.Doing == Doing.Talk && !Baker.IsWalking ? Baker.Partner : null;
                    if (partner != null && !partner.IsWalking && Away(Baker) < Sees)
                    {
                        friend = partner;
                        double bond = Baker.Bond(friend);
                        Say(null, Text(bond > 0.15 ? "bakerFriend" : bond < -0.15 ? "bakerAngry" : "bakerNeighbour", Baker, friend));
                        Next();
                    }
                    else if (waited > HelpAfter && Away(Baker) < Sees)
                        Send(person => Life.Bring(person, Baker), person => person.Lonely + person.Bond(Baker));
                    break;
                default:
                    if (!Life.IsNight)
                    {
                        Goal = new SideGoal { Line = Text("bakerNight"), Place = Baker.Profile.Home, Choices = World.MoveClock == null ? Array.Empty<StoryText>() : new[] { Text("bakerPassNight") } };
                        break;
                    }
                    Goal = new SideGoal { Line = Text("bakerHome"), Place = Baker.Profile.Home };
                    if (Away(Baker.Profile.Home) < Near)
                        Finish(Text("bakerCardWork").With(("n", Number(buyers.Count))), Text("bakerCardTrade", buyer, Baker, Baker.Profile.Sells), Text("bakerCardTalk", Baker, friend),
                            Text(Baker.Sleeps ? "bakerCardSleeps" : "bakerCardAwake"));
                    break;
            }
        }

        private void Next()
        {
            Step++;
            waited = 0;
            sent = null;
        }

        /// <summary>Where she is, and a button that moves the day on when she has something else to do now.</summary>
        private SideGoal Pass(StoryText line) => new SideGoal
        {
            Line = line, Person = Baker, Choices = waited > 40 && World.MoveClock != null ? new[] { Text("bakerPass") } : Array.Empty<StoryText>()
        };

        private void Send(Func<Person, bool> goes, Func<Person, double> wish)
        {
            if (sent != null && (sent.Partner == Baker && sent.IsWalking) || Life.IsQuiet)
                return;
            sent = Life.People.Where(person => person != Baker && Life.CanCome(person)).OrderByDescending(person => wish(person) - 0.02 * person.Place.To(Baker.Place)).FirstOrDefault(goes);
        }

        public override void Choose(int choice)
        {
            if (Step < 3 && (Baker.Sleeps || Life.IsNight))
                PassUntilMorning();
            else if (Step == 3)
                World.MoveClock(0.9);
            else
            {
                // The next quarter of the day, and never into the night by surprise.
                World.MoveClock(Life.DayPart >= 2 ? 1.03 % 1 : (Life.DayPart + 1) / 4.0 + 0.01);
                waited = 0;
            }
        }

        public override void Rest() => sent = null;
    }

    // -------------------------------------------------------------------- Where does the water come from?

    /// <summary>The well of our village is a simplification. The water carrier and the way to the water say how it really was.</summary>
    internal sealed class WaterRun : SideRun
    {
        private const string Carrier = "water_carrier";
        private const double Near = 4;
        private static readonly string[] Answers = { "waterRain", "waterDonkeys", "waterWell" };

        public WaterRun(SideWorld world, SideQuestText quest) : base(world, quest) { }

        protected override void Look(double seconds)
        {
            switch (Step)
            {
                case 0:
                    Goal = new SideGoal { Line = Text("waterLook"), Place = World.At("well") };
                    if (Away(World.At("well")) < Near)
                    {
                        Say(null, Text("waterSeen"));
                        Step = 1;
                    }
                    break;
                case 1:
                    Goal = new SideGoal { Line = Text("waterAskLine"), Person = Life[Carrier], Within = 3.4, Choices = new[] { Text("waterAsk") } };
                    break;
                case 2:
                    Goal = new SideGoal { Line = Text("waterGo"), Place = World.At("nile") };
                    if (Away(World.At("nile")) < Near)
                    {
                        Say(null, Text("waterNile"));
                        Step = 3;
                    }
                    break;
                default:
                    Goal = new SideGoal { Line = Text("waterChoose"), Question = Text("waterQuestion"), Choices = Answers.Select(answer => Text(answer)).ToList() };
                    break;
            }
        }

        public override void Choose(int choice)
        {
            if (Step == 1)
            {
                Say(Life[Carrier], Text("waterSays"));
                Step = 2;
                return;
            }
            if (Answers[choice] != "waterDonkeys")
            {
                Say(null, Text("waterWrong"));
                return;
            }
            Finish(Text("waterCardHow"), Text("waterCardWhere"), Text("waterCardPit"), Text("waterCardGame"));
        }
    }
}
