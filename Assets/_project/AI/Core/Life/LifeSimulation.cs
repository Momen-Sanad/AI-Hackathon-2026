using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>What the player did that people talk about.</summary>
    public enum DeedKind
    {
        Helped, Taught, PassedBy,
        /// <summary>Carried something for somebody.</summary>
        Carried,
        /// <summary>Helped two people to make up after a quarrel.</summary>
        MadePeace
    }

    public enum Doing
    {
        Work, Rest, Buy, Pray, Talk,
        /// <summary>Gets water for the house.</summary>
        Fetch,
        /// <summary>Is in the library: to read, or to have a letter written.</summary>
        Read,
        /// <summary>Walks to somebody who fell and helps them up.</summary>
        Help,
        Heal, Calm, Quarrel,
        /// <summary>Lies on the ground until somebody comes.</summary>
        Down
    }

    public enum LifeEventKind
    {
        /// <summary>Somebody tripped over a thing.</summary>
        Fell,
        /// <summary>Somebody was knocked over by somebody else.</summary>
        KnockedDown,
        /// <summary>Two people bumped into each other, and one of them says sorry.</summary>
        Apologized,
        Helps, HelpedUp, GotUpAlone, Stung, Healed, Quarrel, Calmed, WalkedOff, MadeUp, Traded, ToldNews,
        GreetsWarmly, Nods, LooksAway, YouHelped,
        /// <summary>Somebody tells what they lived through or saw, or passes on what they were told.</summary>
        ToldStory, PassedOnStory
    }

    public sealed class LifeEvent
    {
        public LifeEventKind Kind { get; }
        public PersonProfile A { get; }
        public PersonProfile B { get; }
        public StoryText About { get; }

        internal LifeEvent(LifeEventKind kind, Person a, Person b = null, StoryText about = null)
        {
            Kind = kind;
            A = a?.Profile;
            B = b?.Profile;
            About = about;
        }
    }

    /// <summary>A quarrel as it was: who and why, how the two felt, who saw it and how it ended. Only a record, it decides nothing.</summary>
    public sealed class QuarrelRecord
    {
        /// <summary>The one who came, or walked into the other.</summary>
        public Person A { get; internal set; }
        public Person B { get; internal set; }
        /// <summary>"bump", "knock", or the number of the cause in life.json.</summary>
        public string Cause { get; internal set; }
        /// <summary>What the two were doing before it.</summary>
        public Doing WasDoing { get; internal set; }
        public Doing OtherWasDoing { get; internal set; }
        public bool OtherWalked { get; internal set; }
        /// <summary>How they felt about each other before and right after it began, from -1 to 1.</summary>
        public double BondBefore { get; internal set; }
        public double BondAfter { get; internal set; }
        public IReadOnlyList<Person> Witnesses { get; internal set; }
        public bool IsOver { get; internal set; }
        /// <summary>Who calmed them down, or null when they walked off.</summary>
        public Person Judge { get; internal set; }
        /// <summary>True when a side quest let the two bump into each other, because nobody had quarrelled by themselves.</summary>
        public bool WasStarted { get; internal set; }
    }

    /// <summary>One person on one day: what they need, what they do now, and what they think of the others and of the player.</summary>
    public sealed class Person
    {
        internal readonly Dictionary<Person, double> Bonds = new Dictionary<Person, double>();
        internal readonly HashSet<int> Knows = new HashSet<int>();
        /// <summary>What they miss, from 0 to 1.</summary>
        public double Hunger { get; internal set; }
        public double Tired { get; internal set; }
        public double Devotion { get; internal set; }
        public double Lonely { get; internal set; }
        public double Thirst { get; internal set; }
        /// <summary>How long ago somebody was in the library.</summary>
        public double Wonder { get; internal set; }
        /// <summary>The job in this quarter of the day. Null for the five of the story.</summary>
        public WorkShift Shift { get; internal set; }
        /// <summary>Seconds that went into the job in this quarter.</summary>
        internal double Worked;
        internal int Quarter = -1;
        internal readonly Dictionary<Person, double> Met = new Dictionary<Person, double>();
        /// <summary>When the last talk with somebody ended.</summary>
        internal readonly Dictionary<Person, double> Spoke = new Dictionary<Person, double>();
        internal readonly HashSet<LooseThing> Beside = new HashSet<LooseThing>();
        /// <summary>Who knocked them over.</summary>
        internal Person Blames;
        /// <summary>What a seller has made and not sold yet.</summary>
        public int Goods { get; internal set; }
        /// <summary>Grain to swap for something. It comes from work, and without wages only from selling.</summary>
        public int Purse { get; internal set; }
        public const int MostGoods = 4, MostPurse = 5;
        internal double Left, Since;
        internal double GreetedAt = double.NegativeInfinity;
        /// <summary>A Beta distribution, as in <see cref="TrustModel"/>: good and bad things they know about the player.</summary>
        internal double Good = 1, Bad = 1.6;
        internal Person HelpComing;
        internal Person RanFrom;

        public PersonProfile Profile { get; }
        public string Id => Profile.Id;
        public Doing Doing { get; internal set; } = Doing.Work;
        /// <summary>The other one in a talk, a quarrel or a trade, or the one to help.</summary>
        public Person Partner { get; internal set; }
        public Spot Goal { get; internal set; }
        /// <summary>True on the way to <see cref="Goal"/>. The game says when they get there.</summary>
        public bool IsWalking { get; internal set; }
        /// <summary>In a talk: true for the one who walked up to the other.</summary>
        public bool CameOver => !double.IsPositiveInfinity(Left);
        /// <summary>Where the person is. The game keeps this up to date.</summary>
        public Spot Place { get; set; }
        public bool IsStung { get; internal set; }
        /// <summary>What spoke most for the last choice of a learned person: a text of life.json, or null.</summary>
        public string Why { get; internal set; }

        /// <summary>From 0 to 1.</summary>
        public double TrustInPlayer => Good / (Good + Bad);
        public double Bond(Person other) => Bonds.TryGetValue(other, out double bond) ? bond : 0;
        /// <summary>Asleep in the house, until the morning.</summary>
        public bool Sleeps { get; internal set; }
        internal bool IsFree => !Sleeps && (Doing is Doing.Work or Doing.Rest or Doing.Buy or Doing.Pray or Doing.Fetch or Doing.Read);
        internal bool Carries => Profile.Carries is not (null or "none");

        /// <summary>How well somebody is, 1 at best. The learned villagers were trained to make the sum of all of these large.</summary>
        public double Wellbeing => 1 - 0.5 * Hunger - 0.15 * Thirst - 0.15 * Tired - 0.1 * Devotion - 0.12 * Lonely
            - 0.05 * Wonder
            - (Doing == Doing.Down ? 0.9 : Doing == Doing.Quarrel ? 0.35 : 0) + (Bonds.Count == 0 ? 0 : 0.15 * Bonds.Values.Average());

        internal Person(PersonProfile profile) => Profile = profile;
    }

    /// <summary>Decides for the people of <see cref="LifeSimulation"/>.</summary>
    public interface ILifePolicy
    {
        /// <summary>One of the options, by its number.</summary>
        int Choose(LifeSimulation life, Person person, IReadOnlyList<(Doing doing, Person with, double worth)> options);
        /// <summary>Whether somebody leaves what they do now to help or to calm.</summary>
        bool Joins(LifeSimulation life, Person person, Doing doing, Person with);
    }

    /// <summary>
    /// The daily life of the village. Every person has needs, a job, a rank and a character, and always does what is worth
    /// most to them now. Out of that come the market, the temple, talk, quarrels and help. News about the player travels only
    /// when two people meet, and counts more from somebody they like or look up to. Without a
    /// <see cref="Policy"/> the rules are written by us, not trained.
    /// The strike does not depend on any of this. Repeatable for every seed.
    /// </summary>
    public sealed class LifeSimulation
    {
        /// <summary>One day has four parts.</summary>
        public const int Morning = 0, Noon = 1, Afternoon = 2, Evening = 3;

        private readonly LifeScript script;
        private readonly LifeRules rules;
        private readonly Random random;
        private readonly List<DeedKind> deeds = new List<DeedKind>();
        private double lastIncident, lastBump = double.NegativeInfinity;

        public IReadOnlyList<Person> People { get; }
        public double Time { get; private set; }
        /// <summary>From 0 in the morning to 1 at the end of the night.</summary>
        public double DayShare => (Time + clockAhead) / rules.DaySeconds % 1;
        public int DayPart => Math.Min(3, (int)(4 * DayShare));
        /// <summary>The last hours of the day. Most people go home and sleep, not all at the same moment.</summary>
        public bool IsNight => DayShare >= rules.NightFrom;
        private double Bedtime(Person person) => rules.NightFrom + 0.008 * People.TakeWhile(item => item != person).Count();
        private double clockAhead;
        /// <summary>Somebody moved the clock of the game. It only goes forward.</summary>
        public void MoveClock(double share) => clockAhead += ((share - DayShare) % 1 + 1) % 1 * rules.DaySeconds;

        /// <summary>True until the job has had its share of this quarter of the day.</summary>
        public bool IsOnDuty(Person person) => person.Shift != null && (!IsNight || person.Shift.AtNight) && person.Worked < person.Shift.Share * rules.DaySeconds / 4;
        /// <summary>How many days the grain is late. Hungry people quarrel sooner.</summary>
        public int DaysLate { get; set; }
        /// <summary>How long a trade takes. It gets short when there is little to sell.</summary>
        public double TradeSeconds { get; set; } = 6;
        /// <summary>In a worried village the need for a prayer grows faster. 0: as always.</summary>
        public double Worry { get; set; }
        /// <summary>While the story needs the village, everybody only works, rests or prays.</summary>
        public bool IsQuiet { get; set; }

        /// <summary>Who decides. Null: the rules below. <see cref="LearnedLife"/>: what the nine learned together.</summary>
        public ILifePolicy Policy { get; set; }

        /// <summary>What everybody lived through, saw and was told, when they go on learning in the game. Otherwise null.</summary>
        public VillageMemory Memory { get; private set; }

        /// <summary>From now on they decide as they learned it, and learn more from every day. The weights change, so each game needs its own.</summary>
        public VillageMemory GoOnLearning(LearnedLife learned)
        {
            Policy = learned;
            return Memory = new VillageMemory(this, learned);
        }

        public event Action<LifeEvent> Happened;

        private const int MostQuarrels = 20;
        private const double SeesQuarrel = 9;
        private readonly List<QuarrelRecord> quarrels = new List<QuarrelRecord>();
        /// <summary>The last quarrels, oldest first.</summary>
        public IReadOnlyList<QuarrelRecord> PastQuarrels => quarrels;

        public Person this[string id] => People.First(person => person.Id == id);

        public LifeSimulation(LifeScript script, int seed)
        {
            this.script = script;
            rules = script.Rules;
            random = new Random(seed);
            People = script.People.Select(profile => new Person(profile)).ToList();
            foreach (var (a, b, bond) in script.Bonds)
                this[a].Bonds[this[b]] = this[b].Bonds[this[a]] = bond;
            foreach (var person in People.Where(item => item.Profile.Lives))
            {
                person.Place = person.Goal = person.Profile.Work;
                person.Hunger = random.NextDouble() * 0.5;
                person.Tired = random.NextDouble() * 0.3;
                person.Devotion = random.NextDouble() * 0.6;
                person.Lonely = random.NextDouble() * 0.6;
                person.Thirst = random.NextDouble() * 0.5;
                person.Wonder = random.NextDouble() * 0.5 * person.Profile.Learning;
                person.Shift = person.Profile.Day[0];
                person.Quarter = 0;
                person.Left = 4 + 14 * random.NextDouble();
                person.Goods = person.Profile.Sells == null ? 0 : 1 + random.Next(2);
                person.Purse = 1 + random.Next(2);
            }
        }

        // ---------------------------------------------------------------- Time

        public void Step(double seconds)
        {
            Time += seconds;
            double part = seconds / rules.DaySeconds;
            Memory?.Step(seconds);
            foreach (var person in People.Where(item => item.Profile.Lives))
            {
                // Without wages the food at home gets less.
                person.Hunger = Math.Min(1, person.Hunger + part * (1.7 + 0.25 * Math.Min(DaysLate, 8)));
                person.Tired = Math.Min(1, person.Tired + part * 1.3);
                person.Devotion = Math.Min(1, person.Devotion + part * 1.6 * person.Profile.Piety * (1 + Worry));
                person.Lonely = Math.Min(1, person.Lonely + part * 3.5 * person.Profile.Company);
                person.Thirst = Math.Min(1, person.Thirst + part * 1.6);
                person.Wonder = Math.Min(1, person.Wonder + part * person.Profile.Learning);
                person.Since += seconds;
                // Somebody moved the clock on to the morning.
                if (person.Sleeps && !IsNight && person.Left > 8)
                    person.Left = 1 + 6 * random.NextDouble();
                if (person.Quarter != DayPart)
                {
                    person.Quarter = DayPart;
                    person.Shift = person.Profile.Day[DayPart];
                    person.Worked = 0;
                }
                if (person.Doing == Doing.Work)
                    person.Worked += seconds;
                if (person.IsWalking)
                    OnTheWay(person, seconds);
                else if ((person.Left -= seconds) <= 0)
                    Finish(person);
            }
        }

        /// <summary>The game calls this when somebody has walked to their goal, or cannot get any closer.</summary>
        public void Arrive(Person person)
        {
            if (!person.IsWalking)
                return;
            person.IsWalking = false;
            var other = person.Partner;
            switch (person.Doing)
            {
                case Doing.Work: person.Left = 14 + 14 * random.NextDouble(); break;
                case Doing.Rest:
                    person.Sleeps = IsNight && DayShare >= Bedtime(person);
                    person.Left = person.Sleeps ? (1 - DayShare) * rules.DaySeconds + 6 * random.NextDouble() : 10 + 8 * random.NextDouble();
                    break;
                case Doing.Pray: person.Left = 9; break;
                case Doing.Fetch: person.Left = 7; break;
                case Doing.Read: person.Left = 12 + 8 * random.NextDouble(); break;
                case Doing.Buy:
                    // The seller may have left.
                    person.Left = other.Place.To(person.Place) < 3.5 && !other.IsWalking ? TradeSeconds : 0;
                    break;
                case Doing.Talk:
                    if (!CanJoin(other) || other.Place.To(person.Place) > 3.5)
                    {
                        Choose(person);
                        break;
                    }
                    person.Left = 9 + 3 * random.NextDouble();
                    if (other.Profile.Lives)
                    {
                        Memory?.Interrupt(other);
                        other.Doing = Doing.Talk;
                        other.Partner = person;
                        // The one who came decides when it ends.
                        other.Left = double.PositiveInfinity;
                    }
                    break;
                case Doing.Help: person.Left = 3.2; break;
                case Doing.Heal: person.Left = 5; break;
                case Doing.Calm: person.Left = 5; break;
            }
        }

        private void OnTheWay(Person person, double seconds)
        {
            if (person.Since > 80)
            {
                // Something is in the way.
                Arrive(person);
                return;
            }
            if (IsQuiet || !person.IsFree)
                return;
            // Nobody falls for no reason: somebody or something has to be in the way.
            if (Collides(person) || Trips(person) || Time - lastIncident < rules.IncidentEvery)
                return;
            if (person.Id != "healer" && random.NextDouble() < rules.StingChance * seconds)
                GoDown(person, true);
        }

        /// <summary>Looks at everybody who comes too close on the way. Each meeting counts once.</summary>
        private bool Collides(Person person)
        {
            foreach (var other in People)
            {
                if (other == person || !other.Profile.Lives || other.Sleeps || other.Place.To(person.Place) > rules.BumpWithin)
                    continue;
                bool isNew = !person.Met.TryGetValue(other, out double met) || Time - met > 20;
                person.Met[other] = other.Met[person] = Time;
                // Who is on the way to somebody, or nearly there, has seen them.
                if (!isNew || !other.IsFree || person.Partner == other || other.Partner == person || person.Place.To(person.Goal) < 1.5
                    || person.Since < 1.5 || Time - lastBump < 8 || random.NextDouble() >= rules.BumpChance)
                    continue;
                Collide(person, other);
                return true;
            }
            return false;
        }

        private bool Trips(Person person)
        {
            foreach (var thing in script.Things)
            {
                if (thing.Place.To(person.Place) > rules.TripWithin)
                {
                    person.Beside.Remove(thing);
                    continue;
                }
                // Who carries something on the head, does not see the ground.
                if (!person.Beside.Add(thing) || Time - lastIncident < rules.IncidentEvery
                    || random.NextDouble() >= rules.TripChance * (person.Carries ? 1.4 : 0.8))
                    continue;
                GoDown(person, false, thing.Name);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Two people bump into each other. Mostly one says sorry. Sometimes one falls, or they quarrel: a hot temper, hunger
        /// and an old grudge make that likelier. Public for the checks, which choose what comes of it.
        /// </summary>
        public void Collide(Person person, Person other, bool? falls = null)
        {
            lastBump = Time;
            bool canGoWrong = falls != null || Time - lastIncident >= rules.IncidentEvery;
            var down = other.Carries && !person.Carries ? other : person;
            if (falls ?? canGoWrong && random.NextDouble() < rules.BumpFall * (down.Carries ? 1.3 : 0.8))
            {
                var by = down == person ? other : person;
                Like(down, by, -0.08);
                down.Blames = by;
                GoDown(down, false, null, by);
            }
            else if (canGoWrong && random.NextDouble() < 0.7 * QuarrelRisk(person, other))
                StartQuarrel(person, other, script.Text("bump"));
            else
            {
                Like(person, other, 0.02);
                Tell(LifeEventKind.Apologized, person, other);
            }
        }

        private void Finish(Person person)
        {
            var other = person.Partner;
            switch (person.Doing)
            {
                case Doing.Work:
                    person.Tired = Math.Min(1, person.Tired + 0.08);
                    // Who sells something makes more of it. The others get their wages, and little when the grain is late.
                    if (person.Profile.Sells != null)
                        person.Goods = Math.Min(Person.MostGoods, person.Goods + 1);
                    else if (DaysLate == 0 || random.NextDouble() < 0.4)
                        person.Purse = Math.Min(Person.MostPurse, person.Purse + 1);
                    break;
                case Doing.Rest:
                    person.Tired = 0;
                    // The food at home is their own grain, too.
                    if (person.Purse > 0 && person.Hunger > 0.3)
                    {
                        person.Purse--;
                        person.Hunger = Math.Max(0, person.Hunger - 0.4);
                    }
                    break;
                case Doing.Pray: person.Devotion = 0; break;
                case Doing.Fetch: person.Thirst = 0; break;
                case Doing.Read: person.Wonder = 0; break;
                case Doing.Buy:
                    Trade(person, other);
                    if (person.Doing == Doing.Quarrel)
                        return;
                    break;
                case Doing.Talk: EndTalk(person, other); return;
                case Doing.Help:
                    if (other.Doing == Doing.Down && other.HelpComing == person)
                    {
                        Like(person, other, 0.2);
                        Tell(LifeEventKind.HelpedUp, other, person);
                        Raise(other);
                        // The two may have words with each other now.
                        if (person.Doing == Doing.Quarrel)
                            return;
                    }
                    break;
                case Doing.Heal:
                    if (other.Doing == Doing.Down)
                    {
                        Like(person, other, 0.25);
                        Raise(other);
                        Tell(LifeEventKind.Healed, other, person);
                    }
                    break;
                case Doing.Calm: EndQuarrel(other, person); break;
                case Doing.Quarrel:
                    // Only one of the two ends it.
                    if (other.Doing != Doing.Quarrel || other.Partner != person)
                        break;
                    EndQuarrel(person, null);
                    return;
                case Doing.Down:
                    foreach (var passer in Near(person, 8).Where(item => item.IsFree))
                        Like(person, passer, -0.05);
                    Tell(LifeEventKind.GotUpAlone, person);
                    Raise(person);
                    return;
            }
            Choose(person);
        }

        // ---------------------------------------------------------------- Decisions

        /// <summary>
        /// What everything is worth to somebody now, best first. In the hours of their job they only leave it for something
        /// urgent, or to talk to somebody who stands beside them.
        /// </summary>
        public IReadOnlyList<(Doing doing, Person with, double worth)> Weigh(Person person)
        {
            var who = person.Profile;
            var options = new List<(Doing, Person, double)>
            {
                (Doing.Work, null, (DayPart == Evening ? 0.2 : DayPart == Noon ? 0.42 : 0.55) - 0.25 * person.Tired + (person.Purse == 0 ? 0.15 : 0)),
                (Doing.Rest, null, 0.75 * person.Tired + (DayPart == Evening ? 0.35 : DayPart == Noon ? 0.12 : 0)),
                (Doing.Pray, null, 0.85 * person.Devotion),
                (Doing.Fetch, null, 0.9 * person.Thirst)
            };
            // The scribe's own day is spent there.
            if (who.Learning > 0 && !IsQuiet)
                options.Add((Doing.Read, null, 0.8 * person.Wonder));
            if (!IsQuiet)
            {
                foreach (var seller in People.Where(other => person.Purse > 0 && other != person && other.Goods > 0 && other.Shift.Sells && other.Doing == Doing.Work && !other.IsWalking))
                    options.Add((Doing.Buy, seller, 0.95 * person.Hunger + 0.15 * person.Bond(seller) - 0.008 * person.Place.To(seller.Place)));
                foreach (var other in People.Where(other => other != person && CanJoin(other) && person.RanFrom != other && HasNews(person, other)
                    && person.Place.To(other.Place) <= TalkWithin))
                    options.Add((Doing.Talk, other, 0.8 * person.Lonely + 0.3 * person.Bond(other) - 0.06 * Math.Abs(who.Rank - other.Profile.Rank)
                                                    - 0.012 * person.Place.To(other.Place)));
            }
            // At night it is home and sleep, a prayer, or a last word with somebody near.
            if (IsNight)
                options.RemoveAll(option => option.Item1 switch
                {
                    Doing.Rest => false,
                    Doing.Work => !person.Shift.AtNight || DayShare > 0.95,
                    Doing.Pray => person.Devotion < 0.6,
                    Doing.Talk => option.Item2.Place.To(person.Place) > 9 || DayShare >= Bedtime(person),
                    _ => true
                });
            if (IsOnDuty(person))
                options.RemoveAll(option => option.Item1 switch
                {
                    Doing.Work => false,
                    Doing.Buy => person.Hunger < Urgent,
                    Doing.Fetch => person.Thirst < Urgent,
                    Doing.Rest => person.Tired < Urgent && !(IsNight && DayShare > 0.95),
                    Doing.Talk => option.Item2.Place.To(person.Place) > 5,
                    _ => true
                });
            return options.OrderByDescending(option => option.Item3).ToList();
        }

        private const double Urgent = 0.9;

        /// <summary>
        /// Nobody sets out across the village for a chat. Somebody who learned to decide stops telling distances apart at 25 steps
        /// (see <see cref="LifeSenses"/>), so this holds for them, too.
        /// </summary>
        private const double TalkWithin = 30;

        /// <summary>Right after a talk the two have nothing new to say to each other.</summary>
        private bool HasNews(Person person, Person other) => !person.Spoke.TryGetValue(other, out double last) || Time - last > 50;

        private bool CanJoin(Person other) => other.Profile.Lives ? !other.Sleeps && (other.Doing is Doing.Work or Doing.Rest) && !other.IsWalking
            // Two people at once are enough for somebody who has work to do.
            : People.Count(person => person.Partner == other && !person.IsWalking) < 2;

        private void Choose(Person person)
        {
            var options = Weigh(person);
            var best = Policy != null ? options[Policy.Choose(this, person, options)]
                : options.Select(option => (option.doing, option.with, worth: option.worth + 0.12 * random.NextDouble()))
                    .OrderByDescending(option => option.worth).First();
            person.RanFrom = null;
            var spots = best.doing switch { Doing.Pray => script.Prayer, Doing.Fetch => script.Water, Doing.Read => script.Library, _ => null };
            Start(person, best.doing, best.with, spots != null ? spots[random.Next(spots.Count)] : GoalOf(person, best.doing, best.with));
        }

        internal Spot GoalOf(Person person, Doing doing, Person with) => doing switch
        {
            Doing.Work => person.Shift.Place,
            Doing.Fetch => script.Water[0],
            Doing.Read => script.Library[0],
            Doing.Rest => person.Profile.Home,
            Doing.Pray => script.Prayer[0],
            _ => with?.Place ?? person.Place
        };

        private void Start(Person person, Doing doing, Person with, Spot goal)
        {
            person.Doing = doing;
            person.Sleeps = false;
            person.Partner = with;
            person.Goal = goal;
            person.IsWalking = true;
            person.Since = 0;
            if (person.Profile.Lives)
                Memory?.Begins(person);
        }

        // ---------------------------------------------------------------- Together

        private void Trade(Person buyer, Person seller)
        {
            if (seller.Doing != Doing.Work || seller.IsWalking || seller.Goods == 0 || buyer.Purse == 0 || seller.Place.To(buyer.Place) > 3.5)
                return;
            seller.Goods--;
            buyer.Purse--;
            seller.Purse = Math.Min(Person.MostPurse, seller.Purse + 1);
            buyer.Hunger = Math.Max(0, buyer.Hunger - 0.7);
            if (Quarrels(buyer, seller, 0.8))
            {
                StartQuarrel(buyer, seller, script.Quarrels[0]);
                return;
            }
            Like(buyer, seller, 0.04);
            Tell(LifeEventKind.Traded, buyer, seller, seller.Profile.Sells);
        }

        private void EndTalk(Person person, Person other)
        {
            person.Spoke[other] = other.Spoke[person] = Time;
            person.Lonely = Math.Max(0, person.Lonely - 0.8);
            other.Lonely = Math.Max(0, other.Lonely - 0.5);
            ShareNews(person, other);
            ShareNews(other, person);
            if (Memory?.Talk(person, other) is { } told)
                Tell(told.story.Mouths == 0 ? LifeEventKind.ToldStory : LifeEventKind.PassedOnStory, told.teller, told.listener, script.Story(told.story));
            if (other.Profile.Lives && Quarrels(person, other, 0.45))
            {
                StartQuarrel(person, other, script.Quarrels[1 + random.Next(script.Quarrels.Count - 1)]);
                return;
            }
            bool wereAngry = person.Bond(other) < -0.15;
            Like(person, other, 0.06);
            if (wereAngry && person.Bond(other) >= -0.15)
                Tell(LifeEventKind.MadeUp, person, other);
            if (other.Doing == Doing.Talk && other.Partner == person)
                Choose(other);
            Choose(person);
        }

        /// <summary>
        /// Temper, hunger and an old grudge make a quarrel likelier. Somebody of a lower rank swallows their anger more often
        /// in front of a higher one.
        /// </summary>
        public double QuarrelRisk(Person person, Person other)
        {
            int down = person.Profile.Rank - other.Profile.Rank;
            double respect = down < 0 ? 0.35 : down > 0 ? 0.8 : 1;
            double heat = (person.Profile.Temper + other.Profile.Temper) / 2 * (0.6 + 0.5 * person.Hunger + 0.05 * Math.Min(DaysLate, 8));
            return Math.Max(0, Math.Min(1, rules.QuarrelChance * respect * heat * (1 - person.Bond(other))));
        }

        private bool Quarrels(Person person, Person other, double share) => !IsQuiet && other.Profile.Lives
            && Time - lastIncident > rules.IncidentEvery && random.NextDouble() < share * QuarrelRisk(person, other);

        private void StartQuarrel(Person person, Person other, StoryText cause)
        {
            lastIncident = Time;
            var record = new QuarrelRecord
            {
                A = person, B = other, Cause = script.KeyOf(cause), WasDoing = person.Doing, OtherWasDoing = other.Doing, OtherWalked = other.IsWalking,
                BondBefore = person.Bond(other), Witnesses = Near(person, SeesQuarrel).Where(item => item != other).ToList()
            };
            quarrels.Add(record);
            if (quarrels.Count > MostQuarrels)
                quarrels.RemoveAt(0);
            foreach (var (one, two) in new[] { (person, other), (other, person) })
            {
                one.Doing = Doing.Quarrel;
                one.Partner = two;
                one.IsWalking = false;
                one.Goal = one.Place;
                one.Left = 17;
            }
            other.Left = 17.5;
            Like(person, other, -0.22);
            record.BondAfter = person.Bond(other);
            Tell(LifeEventKind.Quarrel, person, other, cause);
            // The one with the highest rank who is near steps in, and a kind heart counts, too.
            var judge = Near(person, rules.CalmWithin).Where(item => item != other && item.Profile.Lives && item.IsFree)
                .OrderByDescending(item => 0.3 * item.Profile.Rank + 0.5 * item.Profile.Kindness - 0.02 * item.Place.To(person.Place)).FirstOrDefault();
            if (Policy != null)
                judge = Near(person, rules.CalmWithin).Where(item => item != other && item.Profile.Lives && item.IsFree)
                    .OrderBy(item => item.Place.To(person.Place)).FirstOrDefault(item => Policy.Joins(this, item, Doing.Calm, person));
            if (judge != null && (Policy != null || judge.Profile.Kindness + 0.2 * judge.Profile.Rank > 1))
                Start(judge, Doing.Calm, person, person.Place);
        }

        private void EndQuarrel(Person person, Person judge)
        {
            var other = person.Partner;
            if (person.Doing != Doing.Quarrel || other == null || other.Doing != Doing.Quarrel)
                return;
            if (quarrels.LastOrDefault(item => !item.IsOver && (item.A == person && item.B == other || item.A == other && item.B == person)) is { } record)
            {
                record.IsOver = true;
                record.Judge = judge;
            }
            if (judge == null)
                Tell(LifeEventKind.WalkedOff, person, other);
            else
            {
                Like(person, other, 0.12);
                Like(judge, person, 0.05);
                Like(judge, other, 0.05);
                Tell(LifeEventKind.Calmed, person, judge);
            }
            person.RanFrom = other;
            other.RanFrom = person;
            foreach (var one in new[] { person, other })
            {
                var from = one.RanFrom;
                Start(one, Doing.Work, null, one.Shift.Place);
                one.RanFrom = from;
            }
        }

        // ---------------------------------------------------------------- For the side quests

        // These use no random number of the village's days, and the five of the story are never hungrier or braver for them.

        /// <summary>True when somebody is awake and does nothing that must not be interrupted.</summary>
        public bool CanCome(Person person) => person.Profile.Lives && person.IsFree;

        /// <summary>
        /// Somebody walks over to talk, as they would by themselves when it is worth most to them. False when one of the two has
        /// no time.
        /// </summary>
        public bool Bring(Person person, Person other)
        {
            if (IsQuiet || person == other || !CanCome(person) || !CanJoin(other))
                return false;
            Start(person, Doing.Talk, other, other.Place);
            return true;
        }

        /// <summary>Somebody goes shopping now. The trade itself follows the usual rules. False when there is nothing to buy or to pay with.</summary>
        public bool SendToBuy(Person buyer, Person seller)
        {
            if (IsQuiet || !CanCome(buyer) || buyer == seller || buyer.Purse == 0 || seller.Goods == 0 || !(seller.Shift?.Sells ?? false)
                || seller.Doing != Doing.Work || seller.IsWalking || seller.Sleeps)
                return false;
            Start(buyer, Doing.Buy, seller, seller.Place);
            return true;
        }

        /// <summary>
        /// Two people who stand close bump into each other, and it becomes a quarrel. The quarrel, who sees it and how it ends
        /// are what they always are; only that it happens now is not by chance.
        /// </summary>
        public bool StartBump(Person person, Person other)
        {
            if (IsQuiet || !person.Profile.Lives || !other.Profile.Lives || person.Sleeps || other.Sleeps || person.Place.To(other.Place) > 2.2
                || !(person.IsFree || person.Doing == Doing.Talk && person.Partner == other) || !(other.IsFree || other.Doing == Doing.Talk && other.Partner == person))
                return false;
            lastBump = Time;
            StartQuarrel(person, other, script.Text("bump"));
            quarrels[quarrels.Count - 1].WasStarted = true;
            return true;
        }

        /// <summary>How much better two people feel about each other when somebody makes peace. The same as after a judge.</summary>
        public const double PeaceCounts = 0.12;

        /// <summary>The player helped two people to make up. Both know it, and so does everybody near, who can tell others.</summary>
        public void PeaceByPlayer(Person person, Person other)
        {
            bool wereAngry = person.Bond(other) < -0.15;
            Like(person, other, PeaceCounts);
            int deed = Remember(DeedKind.MadePeace);
            foreach (var one in new[] { person, other })
                Learn(one, deed, 2);
            foreach (var witness in Near(person, 9).Where(item => item != other))
                Learn(witness, deed, 1);
            if (wereAngry && person.Bond(other) >= -0.15)
                Tell(LifeEventKind.MadeUp, person, other);
        }

        // ---------------------------------------------------------------- Trouble

        /// <summary>For the checks: somebody trips now.</summary>
        public void Trip(Person person) => GoDown(person, false, script.Things[0].Name);

        /// <summary>For the checks: two people quarrel now.</summary>
        public void Provoke(Person person, Person other) => StartQuarrel(person, other, script.Quarrels[1]);

        /// <param name="over">What they tripped over, or null.</param>
        /// <param name="by">Who knocked them over, or null.</param>
        private void GoDown(Person person, bool stung, StoryText over = null, Person by = null)
        {
            lastIncident = Time;
            person.IsWalking = false;
            person.Doing = Doing.Down;
            person.Partner = null;
            person.Goal = person.Place;
            person.IsStung = stung;
            person.HelpComing = null;
            person.Left = rules.WaitForHelp;
            Tell(stung ? LifeEventKind.Stung : by != null ? LifeEventKind.KnockedDown : LifeEventKind.Fell, person, by, over);
            var helper = stung ? People.FirstOrDefault(item => item.Id == "healer" && item.IsFree)
                : Near(person, rules.HelpWithin).Where(item => item.Profile.Lives && item.IsFree && WishToHelp(item, person) >= rules.HelpFrom)
                    .OrderByDescending(item => WishToHelp(item, person)).FirstOrDefault();
            // The healer always comes to a sting. Whether to help somebody up is a choice that was learned, too.
            if (Policy != null && !stung)
                helper = Near(person, rules.HelpWithin).Where(item => item.Profile.Lives && item.IsFree)
                    .OrderBy(item => item.Place.To(person.Place)).FirstOrDefault(item => Policy.Joins(this, item, Doing.Help, person));
            // Who knocked somebody over feels bad about it, and is the first one there.
            if (by != null && by.IsFree && WishToHelp(by, person) + 0.35 * (1 - by.Profile.Temper) + 0.1 >= rules.HelpFrom)
                helper = by;
            if (helper == null)
                return;
            person.HelpComing = helper;
            person.Left = 40;
            Start(helper, stung ? Doing.Heal : Doing.Help, person, person.Place);
            Tell(LifeEventKind.Helps, person, helper);
        }

        /// <summary>A kind heart and a friend help. Somebody of a higher rank bends down for a lower one less often.</summary>
        public double WishToHelp(Person helper, Person fallen) => 0.7 * helper.Profile.Kindness + 0.5 * helper.Bond(fallen)
            - 0.12 * Math.Max(0, helper.Profile.Rank - fallen.Profile.Rank) - 0.012 * helper.Place.To(fallen.Place);

        private void Raise(Person person)
        {
            var (by, helper) = (person.Blames, person.HelpComing);
            person.IsStung = false;
            person.HelpComing = null;
            person.Blames = null;
            // A hand that helps makes up for a lot. Who was left lying there is angry.
            if (by != null && !IsQuiet && (by.IsFree || by == helper && by.Doing == Doing.Help) && by.Place.To(person.Place) < 6
                && random.NextDouble() < (by == helper ? 0.3 : 1.4) * QuarrelRisk(person, by))
            {
                StartQuarrel(person, by, script.Text("knock"));
                return;
            }
            Choose(person);
        }

        // ---------------------------------------------------------------- The player

        /// <summary>The player helps somebody up. Everybody near sees it, and the news goes on from there.</summary>
        public bool HelpByPlayer(Person person)
        {
            if (person.Doing != Doing.Down)
                return false;
            var helper = person.HelpComing;
            Tell(LifeEventKind.YouHelped, person);
            int deed = Remember(DeedKind.Helped);
            Learn(person, deed, 2.5);
            person.Blames = null;
            foreach (var witness in Near(person, 9))
                Learn(witness, deed, 1);
            Raise(person);
            if (helper is { Doing: Doing.Help or Doing.Heal } && helper.Partner == person)
                Choose(helper);
            return true;
        }

        /// <summary>The player stood beside somebody who fell, and went on.</summary>
        public void PassedBy(Person person)
        {
            int deed = Remember(DeedKind.PassedBy);
            Learn(person, deed, 1);
        }

        /// <summary>The player carried something heavy for somebody, who can tell others about it. Nothing else changes for them.</summary>
        public void CarriedByPlayer(Person person)
        {
            int deed = Remember(DeedKind.Carried);
            Learn(person, deed, 2);
            foreach (var witness in Near(person, 9))
                Learn(witness, deed, 1);
        }

        /// <summary>A villager of the story learned a sign. From now on they can tell others about it.</summary>
        public void Taught(string villager)
        {
            if (People.FirstOrDefault(person => person.Id == villager) is { } who)
                Learn(who, Remember(DeedKind.Taught), 1);
        }

        /// <summary>Somebody of a higher rank expects more before they greet a stranger.</summary>
        public LifeEventKind Greet(Person person)
        {
            double wants = 0.36 + 0.06 * (person.Profile.Rank - 1);
            var answer = person.TrustInPlayer >= wants + 0.14 ? LifeEventKind.GreetsWarmly : person.TrustInPlayer >= wants ? LifeEventKind.Nods
                : LifeEventKind.LooksAway;
            if (Time - person.GreetedAt > rules.GreetAgain)
            {
                // A greeting is a small kindness, and nobody learns more from the second one.
                person.GreetedAt = Time;
                person.Good += 0.15;
            }
            Tell(answer, person);
            return answer;
        }

        private int Remember(DeedKind deed)
        {
            deeds.Add(deed);
            return deeds.Count - 1;
        }

        private void Learn(Person person, int deed, double weight)
        {
            if (!person.Knows.Add(deed))
                return;
            if (deeds[deed] == DeedKind.PassedBy)
                person.Bad += weight;
            else
                person.Good += weight;
        }

        /// <summary>The newest thing about the player that somebody can tell the other one, or null.</summary>
        public DeedKind? NewsFor(Person teller, Person listener) => News(teller, listener) is >= 0 and var news ? deeds[news] : (DeedKind?)null;

        private static int News(Person teller, Person listener) => teller.Knows.Where(deed => !listener.Knows.Contains(deed)).DefaultIfEmpty(-1).Max();

        private void ShareNews(Person teller, Person listener)
        {
            int news = News(teller, listener);
            if (news < 0)
                return;
            // Hearing it counts less than seeing it, and more from a friend or from somebody important.
            Learn(listener, news, Math.Max(0.15, 0.3 + 0.3 * listener.Bond(teller) + 0.12 * teller.Profile.Rank));
            Tell(LifeEventKind.ToldNews, teller, listener, script.Deed(deeds[news]));
        }

        private IEnumerable<Person> Near(Person person, double within) =>
            People.Where(other => other != person && !other.Sleeps && other.Place.To(person.Place) <= within);

        private static void Like(Person a, Person b, double more)
        {
            a.Bonds[b] = Math.Max(-1, Math.Min(1, a.Bond(b) + more));
            b.Bonds[a] = Math.Max(-1, Math.Min(1, b.Bond(a) + more));
        }

        private void Tell(LifeEventKind kind, Person a, Person b = null, StoryText about = null) =>
            Happened?.Invoke(new LifeEvent(kind, a, b, about));
    }
}
