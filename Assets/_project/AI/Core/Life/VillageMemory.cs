using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>Something that somebody lived through: what they chose, in which situation, and whether it went better than they expected.</summary>
    public sealed class LifeStory
    {
        internal int Id;
        internal Person Of;
        internal double[] Senses;
        /// <summary>How many mouths it went through. 0 for who lived it or saw it.</summary>
        internal int Mouths;
        internal double Time;

        public Doing What { get; internal set; }
        /// <summary>Above 0: it went better than expected.</summary>
        public double Surprise { get; internal set; }
    }

    /// <summary>One person told another one a story. Only a record, so that somebody can follow it back.</summary>
    public sealed class Telling
    {
        /// <summary>The same number for the same story, through every mouth.</summary>
        public int Story { get; internal set; }
        /// <summary>Who lived it.</summary>
        public Person Of { get; internal set; }
        public Person Teller { get; internal set; }
        public Person Listener { get; internal set; }
        public LifeStory What { get; internal set; }
        /// <summary>How much the listener trusts the teller, from 0.3 for somebody they hardly know to 1.</summary>
        public double Trust { get; internal set; }
        /// <summary>How much it counts for the listener beside something they lived through themselves, which counts 1.</summary>
        public double Weight { get; internal set; }
        /// <summary>How many mouths it had gone through before this one.</summary>
        public int Mouths { get; internal set; }
        public double Time { get; internal set; }
    }

    /// <summary>
    /// Learning while the game runs. Nobody knows anything by magic: people learn from what happens to them, less from what
    /// they see, and still less from what somebody they trust tells them in a talk. A story that went through more mouths
    /// counts less each time. Who dislikes the teller does not listen. Even the feeling for the village is only made of
    /// people they saw or heard about. Each story moves the learner's own weights a small step (a TD error that is passed on).
    /// </summary>
    public sealed class VillageMemory
    {
        private sealed class Mind
        {
            public readonly List<LifeStory> Stories = new List<LifeStory>();
            public readonly Dictionary<Person, (double wellbeing, double time)> Others = new Dictionary<Person, (double, double)>();
            public readonly Dictionary<Doing, (Person from, double time)> Told = new Dictionary<Doing, (Person, double)>();
            public bool IsLiving;
            public Doing Doing;
            public double[] Senses;
            public double Expected, Sum, Later;
            public double SawAt = double.NegativeInfinity;
        }

        private const double Discount = 0.99, TickSeconds = 2;
        private const double SeesPeople = 9, SeesDeeds = 6, Remembers = 480;
        private const int MostStories = 12;

        private readonly LifeSimulation life;
        private readonly LearnedLife learned;
        private readonly Dictionary<Person, Mind> minds;
        private double looked;
        private int stories;
        private const int MostTellings = 200;
        private readonly List<Telling> tellings = new List<Telling>();
        /// <summary>Who told whom what, oldest first.</summary>
        public IReadOnlyList<Telling> Tellings => tellings;

        /// <summary>How big a step one's own experience makes, and what something seen or told counts beside it.</summary>
        public double Rate = 0.1, Seen = 0.6, Heard = 0.5;
        /// <summary>How much of what people know about the others counts in how they judge a day. As in the training.</summary>
        public double VillageSense = 0.4;
        /// <summary>For the comparison: nobody tells anything.</summary>
        public bool IsSilent;

        internal VillageMemory(LifeSimulation life, LearnedLife learned)
        {
            this.life = life;
            this.learned = learned;
            minds = life.People.ToDictionary(person => person, _ => new Mind());
        }

        public IReadOnlyList<LifeStory> Of(Person person) => minds[person].Stories;

        /// <summary>Who told somebody lately that this is worth it, or null.</summary>
        public Person ToldBy(Person person, Doing doing) =>
            minds[person].Told.TryGetValue(doing, out var told) && life.Time - told.time < 300 ? told.from : null;

        /// <summary>For the tests: somebody who has heard and seen nothing yet.</summary>
        internal void Forget(Person person) => minds[person].Stories.Clear();

        /// <summary>How the others are, as far as somebody saw or heard. Without any news they only know themselves.</summary>
        private double Village(Person person, Mind mind)
        {
            double sum = 0;
            int count = 0;
            foreach (var other in mind.Others)
                if (life.Time - other.Value.time < Remembers)
                {
                    sum += other.Value.wellbeing;
                    count++;
                }
            return count == 0 ? person.Wellbeing : sum / count;
        }

        internal void Step(double seconds)
        {
            if ((looked += seconds) >= TickSeconds)
            {
                looked = 0;
                foreach (var person in life.People)
                    foreach (var other in life.People)
                        if (other != person && other.Profile.Lives && other.Place.To(person.Place) < SeesPeople)
                            minds[person].Others[other] = (other.Wellbeing, life.Time);
            }
            double part = seconds / TickSeconds, fade = Math.Pow(Discount, part);
            foreach (var person in life.People)
            {
                var mind = minds[person];
                if (!mind.IsLiving)
                    continue;
                mind.Sum += mind.Later * (1 - fade) * ((1 - VillageSense) * person.Wellbeing + VillageSense * Village(person, mind));
                mind.Later *= fade;
            }
        }

        /// <summary>Somebody stopped them in the middle, so there is nothing to learn from it.</summary>
        internal void Interrupt(Person person) => minds[person].IsLiving = false;

        /// <summary>Somebody begins something new. What they did before is now a story.</summary>
        internal void Begins(Person person)
        {
            var mind = minds[person];
            var senses = LifeSenses.Of(life, person, person.Doing, person.Partner, true, person.Goal);
            double expected = learned.Expects(person, person.Doing, senses);
            if (mind.IsLiving)
            {
                double surprise = mind.Sum + mind.Later * expected - mind.Expected;
                var story = new LifeStory
                {
                    Id = ++stories, Of = person, What = mind.Doing, Senses = mind.Senses, Time = life.Time,
                    Surprise = Math.Max(-0.1, Math.Min(0.1, surprise))
                };
                Learn(person, story, 1);
                Keep(mind, story);
                // Nobody looks into the houses.
                if (story.What != Doing.Rest)
                    foreach (var witness in life.People.Where(other => other != person && other.Place.To(person.Place) < SeesDeeds
                                 && other.Doing != Doing.Down && life.Time - minds[other].SawAt > 20))
                    {
                        minds[witness].SawAt = life.Time;
                        Learn(witness, story, Seen);
                        Keep(minds[witness], story);
                    }
            }
            (mind.IsLiving, mind.Doing, mind.Senses, mind.Expected, mind.Sum, mind.Later) = (true, person.Doing, senses, expected, 0, 1);
        }

        /// <summary>Two people have talked. Each tells the other the most surprising thing that is new to them.</summary>
        /// <returns>Who told whom what, for the one that counted more, or null.</returns>
        internal (Person teller, Person listener, LifeStory story)? Talk(Person one, Person two)
        {
            if (IsSilent)
                return null;
            var first = Tell(one, two);
            var second = Tell(two, one);
            if (first == null && second == null)
                return null;
            return second == null || first != null && Math.Abs(first.Surprise) >= Math.Abs(second.Surprise) ? (one, two, first) : (two, one, second);
        }

        /// <summary>What somebody would tell the other one now, or null.</summary>
        public LifeStory StoryFor(Person teller, Person listener) => IsSilent || listener.Bond(teller) < -0.15 ? null
            : minds[teller].Stories.Where(item => item.Of != listener && Math.Abs(item.Surprise) > 0.01 && life.Time - item.Time < Remembers
                && minds[listener].Stories.All(old => old.Id != item.Id)).OrderByDescending(item => Math.Abs(item.Surprise)).FirstOrDefault();

        private LifeStory Tell(Person teller, Person listener)
        {
            // Nobody believes somebody they are angry with.
            double bond = listener.Bond(teller);
            if (bond < -0.15)
                return null;
            double trust = 0.3 + 0.7 * Math.Max(0, bond);
            Mind from = minds[teller], to = minds[listener];
            foreach (var other in from.Others)
                if (other.Key != listener && (!to.Others.TryGetValue(other.Key, out var known) || known.time < other.Value.time))
                    to.Others[other.Key] = other.Value;
            var story = StoryFor(teller, listener);
            if (story == null)
                return null;
            double weight = Heard * trust * Math.Pow(0.5, story.Mouths);
            Learn(listener, story, weight);
            tellings.Add(new Telling
            {
                Story = story.Id, Of = story.Of, Teller = teller, Listener = listener, What = story, Trust = trust, Weight = weight, Mouths = story.Mouths, Time = life.Time
            });
            if (tellings.Count > MostTellings)
                tellings.RemoveAt(0);
            if (story.Surprise > 0)
                to.Told[story.What] = (teller, life.Time);
            Keep(to, new LifeStory
            {
                Id = story.Id, Of = story.Of, What = story.What, Senses = story.Senses, Time = story.Time, Surprise = story.Surprise,
                Mouths = story.Mouths + 1
            });
            return story;
        }

        private void Learn(Person person, LifeStory story, double weight)
        {
            // The five of the story remember and pass on, but their own choices belong to the story.
            if (!person.Profile.Lives)
                return;
            var row = learned.Weights[person.Id][(int)story.What];
            double step = Rate * weight * story.Surprise / story.Senses.Sum(value => value * value);
            for (int i = 0; i < row.Length; i++)
                row[i] += step * story.Senses[i];
        }

        private static void Keep(Mind mind, LifeStory story)
        {
            mind.Stories.Add(story);
            if (mind.Stories.Count > MostStories)
                mind.Stories.RemoveAt(0);
        }
    }
}
