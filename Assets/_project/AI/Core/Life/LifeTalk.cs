using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>One line of a talk between two people.</summary>
    public sealed class TalkLine
    {
        public Person Speaker { get; }
        public StoryText Text { get; }

        internal TalkLine(Person speaker, StoryText text)
        {
            Speaker = speaker;
            Text = text;
        }
    }

    /// <summary>
    /// What people say to each other, as the player reads it above their heads. The simulation decides what a talk is about:
    /// how much they like each other, the news about the player, a story of their own, the late grain, hunger or their work.
    /// The words are written by us, in life.json. Asking changes nothing in the simulation.
    /// </summary>
    public sealed class LifeTalk
    {
        private sealed class Exchange
        {
            public readonly string When;
            public readonly List<(bool isFirst, StoryText text)> Lines;

            public Exchange(JsonValue json)
            {
                When = json.Find("when")?.AsString();
                Lines = json["lines"].Items.Select(item => (item["who"].AsString() == "a", StoryText.Parse(item))).ToList();
            }
        }

        private readonly LifeScript script;
        private readonly Dictionary<string, List<Exchange>> parts;

        internal LifeTalk(LifeScript script, JsonValue json)
        {
            this.script = script;
            parts = json.Members.ToDictionary(item => item.Key, item => item.Value.Items.Select(part => new Exchange(part)).ToList());
        }

        /// <summary>For the tests: every line there is.</summary>
        internal IEnumerable<StoryText> All => parts.Values.SelectMany(list => list).SelectMany(exchange => exchange.Lines).Select(line => line.text);

        private static List<TalkLine> Say(Exchange exchange, Person a, Person b, StoryText about = null) =>
            exchange.Lines.Select(line => new TalkLine(line.isFirst ? a : b, LifeScript.Fill(line.text, a, b, about))).ToList();

        private List<TalkLine> Pick(string part, Person a, Person b, Random random, string when = null, StoryText about = null)
        {
            var fits = Fresh(parts[part].Where(item => when == null || item.When == when).ToList());
            return Say(Remember(fits[random.Next(fits.Count)]), a, b, about);
        }

        // What was said lately in the village. The player should not read the same words again so soon.
        private readonly Queue<Exchange> lately = new Queue<Exchange>();

        private List<Exchange> Fresh(List<Exchange> fits) => fits.Any(item => !lately.Contains(item)) ? fits.Where(item => !lately.Contains(item)).ToList() : fits;

        private Exchange Remember(Exchange said)
        {
            lately.Enqueue(said);
            if (lately.Count > 30)
                lately.Dequeue();
            return said;
        }

        private bool IsAt(IReadOnlyList<Spot> places, Person person) => places.Any(place => place.To(person.Place) < 6);

        /// <summary>A talk between two people who have just met. The last lines are what the talk is about.</summary>
        public List<TalkLine> Between(LifeSimulation life, Person a, Person b, Random random)
        {
            double bond = a.Bond(b);
            var lines = Pick("greet", a, b, random, bond < -0.15 ? "angry" : life.IsNight ? "night" : bond > 0.35 ? "warm" : "cool");
            foreach (var (teller, listener) in new[] { (a, b), (b, a) })
                if (life.NewsFor(teller, listener) is { } deed)
                    return lines.Concat(Pick("news", teller, listener, random, deed.ToString())).ToList();
            foreach (var (teller, listener) in new[] { (a, b), (b, a) })
                if (life.Memory?.StoryFor(teller, listener) is { } story && random.NextDouble() < 0.5)
                    return lines.Concat(Pick("story", teller, listener, random, listener.Bond(teller) > 0.1 ? "believes" : "doubts", script.Story(story))).ToList();
            var topics = Fresh(parts["topics"].Where(item => item.When switch
            {
                "any" => true,
                "late" => life.DaysLate > 0,
                "hungry" => a.Hunger > 0.6,
                "tired" => a.Tired > 0.6,
                "morning" => life.DayPart == LifeSimulation.Morning,
                "evening" => life.DayPart == LifeSimulation.Evening && !life.IsNight,
                "night" => life.IsNight,
                "temple" => IsAt(script.Prayer, a),
                "library" => IsAt(script.Library, a),
                // A question about the other one's job, whoever of the two asks it.
                _ => item.When == b.Id || item.When == a.Id
            }).ToList());
            // Late wages are on everybody's mind, and somebody's own job comes before the weather.
            // The night, the temple and the books come first where they belong.
            int Weight(Exchange item) => item.When switch { "any" => 1, "night" or "temple" or "library" => 8, "late" => 6, _ => 4 };
            int roll = random.Next(topics.Sum(Weight));
            var topic = Remember(topics.First(item => (roll -= Weight(item)) < 0));
            return lines.Concat(topic.When == a.Id ? Say(topic, b, a) : Say(topic, a, b)).ToList();
        }

        /// <summary>
        /// The player comes into the House of Life or to the temple. Whoever works there says something about books or about
        /// praying. Null when nobody is there.
        /// </summary>
        public List<TalkLine> Welcome(LifeSimulation life, bool isLibrary, Random random)
        {
            var places = isLibrary ? script.Library : script.Prayer;
            var host = life.People.FirstOrDefault(person => person.Doing == Doing.Work && !person.IsWalking && person.Shift != null
                && (isLibrary ? person.Profile.Reads : person.Shift.Mime == "pray") && IsAt(places, person));
            return host == null ? null : Pick(isLibrary ? "welcomeLibrary" : "welcomeTemple", host, null, random);
        }

        /// <summary>What somebody says to nobody: a prayer, a line of a book, or a word over the work at night. Null: nothing.</summary>
        public List<TalkLine> Alone(LifeSimulation life, Person person, Random random)
        {
            if (person.IsWalking || person.Sleeps)
                return null;
            // Nobody says the same thing to themselves twice in a row.
            List<TalkLine> Once(string part, string when = null) =>
                parts[part].Any(item => (when == null || item.When == when) && !lately.Contains(item)) ? Pick(part, person, null, random, when) : null;
            bool isNight = life.IsNight;
            if (person.Doing == Doing.Work && isNight)
                return Once("workNight", person.Id);
            if (person.Doing == Doing.Pray || person.Doing == Doing.Work && person.Shift.Mime == "pray")
                return Once(life.DaysLate > 0 && random.NextDouble() < 0.5 ? "prayLate" : isNight && random.NextDouble() < 0.6 ? "prayNight" : "pray");
            if (person.Doing == Doing.Read || person.Doing == Doing.Work && IsAt(script.Library, person))
                return Once(person.Profile.Reads ? "read" : "look");
            return null;
        }

        /// <summary>What is said while something happens, or null when nobody says anything.</summary>
        public List<TalkLine> During(LifeEvent what, Person a, Person b, Random random) => what.Kind switch
        {
            LifeEventKind.Fell => Pick("trip", a, b, random, null, what.About),
            LifeEventKind.KnockedDown => Pick("knocked", a, b, random),
            LifeEventKind.Apologized => Pick("sorry", a, b, random),
            LifeEventKind.Stung => Pick("stung", a, b, random),
            LifeEventKind.HelpedUp => Pick("helped", a, b, random),
            LifeEventKind.Healed => Pick("healed", a, b, random),
            LifeEventKind.GotUpAlone => Pick("alone", a, b, random),
            LifeEventKind.YouHelped => Pick("thanks", a, b, random),
            LifeEventKind.Calmed => Pick("calmed", a, b, random),
            LifeEventKind.Quarrel => Pick("quarrel", a, b, random, script.KeyOf(what.About)),
            _ => null
        };

        /// <summary>What the story puts into people's mouths: "soon" for the first sign, "hush" when somebody of the officials comes near.</summary>
        public List<TalkLine> Rising(string when, Person a, Person b, Random random) => Pick("rising", a, b, random, when);

        /// <summary>At the stall.</summary>
        public List<TalkLine> Trade(Person buyer, Person seller, Random random) => Pick("buy", buyer, seller, random, null, seller.Profile.Sells);
    }
}
