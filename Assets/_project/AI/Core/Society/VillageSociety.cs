using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    public enum AgentAction { Work, ShareFood, Borrow, Complain, Strike }

    /// <summary>One action a villager weighed up, and the reasons for and against it.</summary>
    public sealed class ActionOption
    {
        public AgentAction Action { get; }
        /// <summary>The neighbour it concerns, or null.</summary>
        public string Target { get; }
        public double Utility { get; }
        /// <summary>The reason that added most to the utility, in a few words.</summary>
        public string Reason { get; }

        internal ActionOption(AgentAction action, string target, params (double value, string reason)[] terms)
        {
            Action = action;
            Target = target;
            Utility = terms.Sum(term => term.value);
            Reason = terms.OrderByDescending(term => term.value).First().reason;
        }

        internal ActionOption(JsonValue json)
        {
            Action = SaveText.ReadName<AgentAction>(json["action"]);
            Target = json.Find("target")?.AsString();
            Utility = json["utility"].AsDouble();
            Reason = json["reason"].AsString();
        }

        internal void Write(JsonText json)
        {
            json.Open('{').Name("action").Value(Action.ToString()).Name("utility").Value(Utility).Name("reason").Value(Reason);
            if (Target != null)
                json.Name("target").Value(Target);
            json.Close('}');
        }
    }

    /// <summary>One villager in the simulation. Everything here can change from day to day.</summary>
    public sealed class Agent
    {
        internal readonly HashSet<string> HeardComplaints = new HashSet<string>(StringComparer.Ordinal);
        internal readonly HashSet<string> KnownStrikers = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>The same mind the player talks to, so words learned in the game count here.</summary>
        public VillagerBrain Mind { get; }
        public string Id => Mind.Profile.Id;
        public string Name => Mind.Profile.Name;
        /// <summary>For the middle of a sentence: a name, or "the gardener" for somebody known by their job.</summary>
        public string Called => string.Equals(Name, Profile.Job, StringComparison.OrdinalIgnoreCase) ? "the " + Profile.Job : Name;
        public AgentProfile Profile => Mind.Profile.Society;
        public double Hunger { get; internal set; }
        public double Food { get; internal set; }
        public bool OnStrike { get; internal set; }
        /// <summary>The day this villager joined, or 0.</summary>
        public int JoinedOn { get; internal set; }
        /// <summary>What they did on the last day, or null before the first.</summary>
        public ActionOption Chosen { get; internal set; }
        /// <summary>Every action they weighed up that day, best first.</summary>
        public IReadOnlyList<ActionOption> Options { get; internal set; } = Array.Empty<ActionOption>();
        public int ComplaintsHeard => HeardComplaints.Count;
        public int StrikersKnown => KnownStrikers.Count;

        internal Agent(VillagerBrain mind)
        {
            Mind = mind;
            Reset();
        }

        internal void Reset()
        {
            Hunger = Profile.Hunger;
            Food = Profile.Food;
            OnStrike = false;
            JoinedOn = 0;
            Chosen = null;
            Options = Array.Empty<ActionOption>();
            HeardComplaints.Clear();
            KnownStrikers.Clear();
        }

        internal void Write(JsonText json)
        {
            json.Open('{').Name("hunger").Value(Hunger).Name("food").Value(Food).Name("onStrike").Value(OnStrike).Name("joinedOn").Value(JoinedOn);
            SaveText.Names(json.Name("complaints"), HeardComplaints);
            SaveText.Names(json.Name("strikers"), KnownStrikers);
            json.Name("chosen").Value(Options.ToList().IndexOf(Chosen)).Name("options").Open('[');
            foreach (var option in Options)
                option.Write(json);
            json.Close(']');
            Mind.Lexicon.Write(json.Name("lexicon"));
            Mind.Places.Write(json.Name("places"));
            json.Close('}');
        }

        internal void Read(JsonValue json)
        {
            Hunger = json["hunger"].AsDouble();
            Food = json["food"].AsDouble();
            OnStrike = json["onStrike"].AsBool();
            JoinedOn = json["joinedOn"].AsInt();
            HeardComplaints.Clear();
            HeardComplaints.UnionWith(json["complaints"].Items.Select(item => item.AsString()));
            KnownStrikers.Clear();
            KnownStrikers.UnionWith(json["strikers"].Items.Select(item => item.AsString()));
            Options = json["options"].Items.Select(option => new ActionOption(option)).ToList();
            int chosen = json["chosen"].AsInt();
            Chosen = chosen < 0 ? null : Options.ElementAtOrDefault(chosen) ?? throw new AIDataException($"The save has no choice {chosen}.");
            Mind.Lexicon.Read(json["lexicon"]);
            Mind.Places.Read(json["places"]);
        }
    }

    /// <summary>A word that went from one villager to another during a day.</summary>
    public readonly struct WordPassed
    {
        public readonly string From;
        public readonly string To;
        public readonly string Concept;

        internal WordPassed(string from, string to, string concept)
        {
            From = from;
            To = to;
            Concept = concept;
        }
    }

    public sealed class DayReport
    {
        public int Day { get; internal set; }
        public bool RationsCame { get; internal set; }
        public int DaysLate { get; internal set; }
        /// <summary>Those who joined the strike today.</summary>
        public IReadOnlyList<Agent> Joined { get; internal set; }
        public IReadOnlyList<WordPassed> Words { get; internal set; }
    }

    /// <summary>
    /// The village from day to day. Every villager scores what they could do with their own numbers and does the best of
    /// it. Nobody decides that there is a strike: it happens when enough of them choose it, each with their own threshold
    /// (Granovetter, 1978). Complaints and news of the strike only travel in words the village has learned.
    /// </summary>
    public sealed class VillageSociety
    {
        private const string HungryWord = "hungry";
        private const string ManyWord = "many";

        private readonly SocietyTuning tuning;
        private readonly Transmission words;
        private Random random;
        /// <summary>How many random numbers were used, so that a saved village goes on with the same luck.</summary>
        private int draws;

        public IReadOnlyList<Agent> Agents { get; }
        public int Day { get; private set; }
        /// <summary>Days since grain should have come. 0 when the rations are on time.</summary>
        public int DaysLate { get; private set; }
        public DayReport Last { get; private set; }
        public int Joined => Agents.Count(agent => agent.OnStrike);
        /// <summary>True once enough of the village has stopped working.</summary>
        public bool IsStrike => Joined >= tuning.StrikeShare * Agents.Count;

        public event Action Changed;

        /// <summary>
        /// The villagers who learned by themselves, or null. They look at every decision and only make it when
        /// <see cref="LearnedNeighbours.Decide"/> is on. They use no random number, so ours choose the same with or without them.
        /// </summary>
        public LearnedNeighbours Learned { get; set; }

        public VillageSociety(Tuning tuning, IEnumerable<VillagerBrain> villagers)
        {
            this.tuning = tuning.Society;
            words = new Transmission(tuning.Transmission);
            Agents = villagers.Where(villager => villager.Profile.Society != null).Select(villager => new Agent(villager)).ToList();
            random = new Random(this.tuning.Seed);
        }

        public Agent Find(string id) => Agents.First(agent => agent.Id == id);

        /// <summary>True when this villager is sure enough of a word to use it with the others.</summary>
        public bool Knows(Agent agent, string word) => words.SignFor(agent.Mind, word) != null;

        /// <summary>Starts again at day 0. The words the villagers know stay.</summary>
        public void Reset()
        {
            random = new Random(tuning.Seed);
            draws = 0;
            Day = DaysLate = 0;
            Last = null;
            foreach (var agent in Agents)
                agent.Reset();
            Learned?.Reset();
            Changed?.Invoke();
        }

        /// <summary>One day passes.</summary>
        /// <param name="rationsCome">False when the grain, their wage, is late again.</param>
        public DayReport NextDay(bool rationsCome)
        {
            Day++;
            DaysLate = rationsCome ? 0 : DaysLate + 1;
            foreach (var agent in Agents)
                Eat(agent, rationsCome);

            // Everybody decides with what they knew in the morning, so the order of the list does not matter.
            foreach (var agent in Agents)
            {
                agent.Options = Weigh(agent).Select(option => (option, luck: tuning.Noise * (2 * Draw() - 1)))
                    .OrderByDescending(item => item.option.Utility + item.luck).Select(item => item.option).ToList();
                agent.Chosen = agent.Options[Learned?.Look(this, agent, agent.Options) ?? 0];
            }
            var joined = new List<Agent>();
            foreach (var agent in Agents)
                Act(agent, joined);
            var passed = Talk();
            Last = new DayReport { Day = Day, RationsCame = rationsCome, DaysLate = DaysLate, Joined = joined, Words = passed };
            Changed?.Invoke();
            return Last;
        }

        private double Draw()
        {
            draws++;
            return random.NextDouble();
        }

        /// <summary>The whole village as it is now. The next day after <see cref="Read"/> is the same as without it.</summary>
        internal void Write(JsonText json)
        {
            json.Open('{').Name("day").Value(Day).Name("late").Value(DaysLate).Name("draws").Value(draws).Name("villagers").Open('{');
            foreach (var agent in Agents)
                agent.Write(json.Name(agent.Id));
            json.Close('}');
            Learned?.Write(json.Name("learned"));
            json.Close('}');
        }

        internal void Read(JsonValue json)
        {
            int used = json["draws"].AsInt();
            if (used < 0 || used > MaxDraws)
                throw new AIDataException($"The save has used {used} random numbers.");
            foreach (var agent in Agents)
                agent.Read(json["villagers"][agent.Id]);
            Day = json["day"].AsInt();
            DaysLate = json["late"].AsInt();
            Last = null;
            Learned?.Read(json.Find("learned"));
            random = new Random(tuning.Seed);
            for (draws = 0; draws < used;)
                Draw();
            Changed?.Invoke();
        }

        private const int MaxDraws = 1000000;

        /// <summary>0 when the house is full and the villager is well fed, 1 when both are at their worst.</summary>
        public double Need(Agent agent) =>
            tuning.HungerWeight * agent.Hunger + (1 - tuning.HungerWeight) * (1 - Math.Min(1, agent.Food / tuning.FullStore));

        /// <summary>The grain in the village's houses, as a share of full stores.</summary>
        public double Granary => Agents.Average(agent => Math.Min(1, agent.Food / tuning.FullStore));

        /// <summary>
        /// How far the village is in balance: 1 when the wages come and nobody is hungry. It falls with late wages, with
        /// hunger and with those who stop working. It only describes the village and changes nothing in it.
        /// </summary>
        public double Maat => 1 - (tuning.MaatLateness * Lateness + tuning.MaatHunger * Agents.Average(agent => agent.Hunger)
            + tuning.MaatStrike * Joined / Agents.Count);

        /// <summary>The share of the others this villager knows to be on strike.</summary>
        public double ShareJoined(Agent agent) => (double)agent.KnownStrikers.Count / (Agents.Count - 1);

        private double Lateness => (double)DaysLate / (DaysLate + tuning.PatienceDays);

        private void Eat(Agent agent, bool rationsCome)
        {
            if (rationsCome)
                agent.Food = Math.Min(tuning.FullStore + 1, agent.Food + tuning.Ration);
            double eaten = Math.Min(1, agent.Food);
            agent.Food -= eaten;
            agent.Hunger = Math.Max(0, Math.Min(1, agent.Hunger + tuning.HungerPerDay * (1 - eaten) - tuning.RecoveryPerDay * eaten));
        }

        private IEnumerable<ActionOption> Weigh(Agent agent)
        {
            var self = agent.Profile;
            double need = Need(agent);
            double grievance = need * Lateness;
            string late = DaysLate == 1 ? "rations are a day late" : $"rations are {DaysLate} days late";

            yield return new ActionOption(AgentAction.Work, null,
                (self.Loyalty, "loyal to the work"), (0.5 * self.Fear, "fears the officials"), (-need, "hungry"));

            foreach (var other in Agents.Where(other => other != agent))
            {
                double trust = Trust(agent, other);
                if (agent.Food >= tuning.CanSpare && other.Food <= 1)
                    yield return new ActionOption(AgentAction.ShareFood, other.Id,
                        (1.6 * trust * Need(other), $"trusts {other.Called}"), (0.3 * agent.Food / tuning.FullStore, "has grain to spare"),
                        (-0.8 * need, "hungry"));
                if (agent.Food < 1 && other.Food >= tuning.CanSpare)
                    yield return new ActionOption(AgentAction.Borrow, other.Id,
                        (0.9 * need, "the grain jar is empty"), (0.5 * trust, $"trusts {other.Called}"), (-0.3 * self.Loyalty, "proud"));
            }

            yield return new ActionOption(AgentAction.Complain, null,
                (1.5 * grievance, late), (0.4 * agent.ComplaintsHeard / (Agents.Count - 1.0), "others are hungry too"),
                (-0.5 * self.Fear, "fears the officials"));

            // Granovetter: their own need is great enough, and enough others have joined already.
            double joined = ShareJoined(agent);
            if (DaysLate > 0 && need >= tuning.StrikeNeed && joined >= self.Threshold)
                yield return new ActionOption(AgentAction.Strike, null,
                    (1.6 * grievance, late), (1.2 * joined, $"{agent.StrikersKnown} already joined"),
                    (0.3 * agent.ComplaintsHeard / (Agents.Count - 1.0), "others are hungry too"),
                    (-0.35 * self.Fear, "fears the officials"));
        }

        private void Act(Agent agent, List<Agent> joined)
        {
            var other = agent.Chosen.Target == null ? null : Find(agent.Chosen.Target);
            switch (agent.Chosen.Action)
            {
                case AgentAction.ShareFood when agent.Food >= 1:
                    Give(agent, other);
                    break;
                case AgentAction.Borrow when other.Food >= 1:
                    Give(other, agent);
                    break;
                case AgentAction.Strike when !agent.OnStrike:
                    agent.OnStrike = true;
                    agent.JoinedOn = Day;
                    joined.Add(agent);
                    break;
            }
            if (agent.Chosen.Action != AgentAction.Strike && DaysLate == 0)
                agent.OnStrike = false;
        }

        private static void Give(Agent from, Agent to)
        {
            from.Food--;
            to.Food++;
        }

        /// <summary>
        /// In the evening neighbours talk. "Hungry" carries a complaint, and "hungry" with "many" carries the news who has
        /// stopped working. Somebody without the words is only noticed after some days. Each use also teaches the word.
        /// </summary>
        private List<WordPassed> Talk()
        {
            var passed = new List<WordPassed>();
            // What everybody can say this evening, before anybody learns something new.
            var says = Agents.ToDictionary(agent => agent, agent => (
                hungry: words.SignFor(agent.Mind, HungryWord), many: words.SignFor(agent.Mind, ManyWord)));
            foreach (var agent in Agents)
            {
                var (hungry, many) = says[agent];
                bool complains = agent.Chosen.Action is AgentAction.Complain or AgentAction.Strike;
                foreach (var other in Agents.Where(other => other != agent && Trust(other, agent) >= tuning.TalkTrust))
                {
                    if (complains && hungry != null)
                        other.HeardComplaints.Add(agent.Id);
                    if (hungry != null && many != null)
                    {
                        // "We are hungry, and we are many": they tell of everybody on strike whom they know.
                        if (agent.OnStrike)
                            other.KnownStrikers.Add(agent.Id);
                        other.KnownStrikers.UnionWith(agent.KnownStrikers.Where(id => id != other.Id));
                    }
                    Pass(agent, other, HungryWord, hungry, passed);
                    Pass(agent, other, ManyWord, many, passed);
                }
                // A place that stays empty is noticed in the end, also without a word.
                if (agent.OnStrike && Day - agent.JoinedOn >= tuning.NoticedAfterDays)
                    foreach (var other in Agents.Where(other => other != agent))
                        other.KnownStrikers.Add(agent.Id);
            }
            foreach (var agent in Agents)
                agent.KnownStrikers.RemoveWhere(id => !Find(id).OnStrike);
            return passed;
        }

        private void Pass(Agent from, Agent to, string concept, string sign, List<WordPassed> passed)
        {
            // Wages that come are nothing to talk about.
            if (sign == null || DaysLate == 0 || Knows(to, concept))
                return;
            to.Mind.Lexicon.Hear(sign, concept);
            passed.Add(new WordPassed(from.Id, to.Id, concept));
        }

        private double Trust(Agent from, Agent to) =>
            from.Profile.Trust.TryGetValue(to.Id, out double trust) ? trust : tuning.StrangerTrust;
    }
}
