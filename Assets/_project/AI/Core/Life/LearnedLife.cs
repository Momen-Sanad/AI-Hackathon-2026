using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>
    /// What somebody notices before a decision, as numbers around 0 to 1. A good half of it is about the others: how they
    /// are, what they do and where they go. So what one person does changes what the next one chooses.
    /// </summary>
    public static class LifeSenses
    {
        public static readonly string[] Names =
        {
            "always", "hunger", "hunger2", "hungryWithGrain", "hungryWithoutGrain", "tired", "tired2", "devotion", "lonely", "lonely2", "purse", "noPurse", "goods", "noGoods",
            "noon", "evening", "late", "distance", "walking",
            "theirBond", "lonelyWithFriend", "theirHunger", "theirLoneliness", "theirGoods", "theirRank", "othersGoingThere", "othersAtWork", "othersHungry", "foodInTheVillage",
            "thirst", "thirst2", "wonder", "onDuty"
        };
        /// <summary>For each sense, the reason that people would name: one of the texts "why..." in life.json.</summary>
        internal static readonly string[] Reasons =
        {
            null, "whyHungry", "whyHungry", "whyGrain", "whyNoGrain", "whyTired", "whyTired", "whyDevotion", "whyLonely", "whyLonely",
            "whyGrain", "whyNoGrain", "whyGoods", "whyGoods", "whyDay", "whyDay", "whyLate", "whyNear", "whyNear",
            "whyFriend", "whyFriend", "whyThem", "whyThem", "whyGoods", "whyThem", "whyVillage", "whyVillage", "whyVillage", "whyVillage",
            "whyThirst", "whyThirst", "whyWonder", "whyDuty"
        };
        public static int Count => Names.Length;

        public static double[] Of(LifeSimulation life, Person person, Doing doing, Person with, bool walks, Spot goal)
        {
            // Plain loops: the training asks this many millions of times.
            int count = 0, going = 0, working = 0, food = 0;
            double hungry = 0;
            foreach (var other in life.People)
            {
                food += other.Goods;
                if (other == person || !other.Profile.Lives)
                    continue;
                count++;
                hungry += other.Hunger;
                if (other.Doing == doing && other.Partner == with)
                    going++;
                if (other.Doing == Doing.Work)
                    working++;
            }
            return new[]
            {
                1, person.Hunger, person.Hunger * person.Hunger, person.Purse > 0 ? person.Hunger : 0, person.Purse == 0 ? person.Hunger : 0, person.Tired, person.Tired * person.Tired, person.Devotion,
                person.Lonely, person.Lonely * person.Lonely, person.Purse / (double)Person.MostPurse, person.Purse == 0 ? 1 : 0,
                person.Goods / (double)Person.MostGoods, person.Profile.Sells != null && person.Goods == 0 ? 1 : 0,
                life.DayPart == LifeSimulation.Noon ? 1 : 0, life.DayPart == LifeSimulation.Evening ? 1 : 0, Math.Min(life.DaysLate, 8) / 8.0,
                walks ? Math.Min(1, person.Place.To(goal) / 25) : 0, walks ? 1 : 0,
                with == null ? 0 : person.Bond(with), with == null ? 0 : person.Lonely * person.Bond(with), with == null || !with.Profile.Lives ? 0 : with.Hunger,
                with == null || !with.Profile.Lives ? 0 : with.Lonely, with == null ? 0 : with.Goods / (double)Person.MostGoods,
                with == null ? 0 : (with.Profile.Rank - person.Profile.Rank) / 2.0,
                going / (double)count, working / (double)count, hungry / count, Math.Min(1, food / 8.0),
                person.Thirst, person.Thirst * person.Thirst, person.Wonder, life.IsOnDuty(person) ? 1 : 0
            };
        }
    }

    /// <summary>
    /// The nine people as they learned it (see LifeTrainer): from their own days, from friends, and from the good of the
    /// village. Each has weights of their own, so the farmer and the priest decide differently. In the game they go on learning
    /// in small steps, but only from what they live through, see or are told (see <see cref="VillageMemory"/>).
    /// </summary>
    public sealed class LearnedLife : ILifePolicy
    {
        /// <summary>One row for each thing to do, and a last one for how good the moment is, whatever they do.</summary>
        internal readonly Dictionary<string, double[][]> Weights;

        public LearnedLife(IEnumerable<string> people) => Weights = people.ToDictionary(id => id, _ => Empty());

        private LearnedLife(Dictionary<string, double[][]> weights) => Weights = weights;

        private static double[][] Empty() => Enumerable.Range(0, Enum.GetValues(typeof(Doing)).Length + 1).Select(_ => new double[LifeSenses.Count]).ToArray();

        public double Value(Person person, Doing doing, double[] senses) => Weigh(Weights[person.Id][(int)doing], senses);

        /// <summary>What somebody expects of the time to come, and not only which choice is better.</summary>
        internal double Expects(Person person, Doing doing, double[] senses) => Value(person, doing, senses) + Weigh(Weights[person.Id].Last(), senses);

        private static double Weigh(double[] row, double[] senses)
        {
            double sum = 0;
            for (int i = 0; i < row.Length; i++)
                sum += row[i] * senses[i];
            return sum;
        }

        public int Choose(LifeSimulation life, Person person, IReadOnlyList<(Doing doing, Person with, double worth)> options)
        {
            var parts = options.Select(option => LifeSenses.Of(life, person, option.doing, option.with, true, life.GoalOf(person, option.doing, option.with))
                .Zip(Weights[person.Id][(int)option.doing], (sense, weight) => sense * weight).ToArray()).ToList();
            var values = parts.Select(part => part.Sum()).ToList();
            int best = values.IndexOf(values.Max());
            // What spoke most for it, against the best other thing to do.
            int second = Enumerable.Range(0, options.Count).Where(i => options[i].doing != options[best].doing)
                .OrderByDescending(i => values[i]).DefaultIfEmpty(-1).First();
            person.Why = second < 0 ? life.IsOnDuty(person) ? "whyDuty" : null : Enumerable.Range(0, LifeSenses.Count).Where(i => LifeSenses.Reasons[i] != null)
                .GroupBy(i => LifeSenses.Reasons[i], i => parts[best][i] - parts[second][i]).OrderByDescending(group => group.Sum()).First().Key;
            return best;
        }

        /// <summary>
        /// Who would most like to leave the job now, by their own learned weights: for a rest, for water or for a prayer. That
        /// is who can use a hand. It only looks: nobody decides anything because of it. Null when nobody fits.
        /// </summary>
        public (Person person, Doing wants)? NeedsAHand(LifeSimulation life, Func<Person, bool> fits)
        {
            (Person person, Doing wants)? best = null;
            double most = double.NegativeInfinity;
            foreach (var person in life.People.Where(item => item.Profile.Lives && fits(item)))
            {
                double Worth(Doing doing) => Value(person, doing, LifeSenses.Of(life, person, doing, null, true, life.GoalOf(person, doing, null)));
                double work = Worth(Doing.Work);
                foreach (var doing in new[] { Doing.Rest, Doing.Fetch, Doing.Pray })
                {
                    double margin = Worth(doing) - work;
                    if (margin <= most)
                        continue;
                    most = margin;
                    best = (person, doing);
                }
            }
            return best;
        }

        public bool Joins(LifeSimulation life, Person person, Doing doing, Person with) => Margin(life, person, doing, with) > 0;

        /// <summary>How much better it is to go there than to go on.</summary>
        internal double Margin(LifeSimulation life, Person person, Doing doing, Person with) =>
            Value(person, doing, LifeSenses.Of(life, person, doing, with, true, with.Place))
            - Value(person, person.Doing, LifeSenses.Of(life, person, person.Doing, person.Partner, person.IsWalking, person.Goal));

        public static LearnedLife Parse(string text)
        {
            var json = JsonValue.Parse(text, "learned_life");
            if (!json["senses"].Items.Select(item => item.AsString()).SequenceEqual(LifeSenses.Names)
                || !json["doings"].Items.Select(item => item.AsString()).SequenceEqual(Enum.GetNames(typeof(Doing))))
                throw new AIDataException("learned_life was made for other senses or other things to do.");
            return new LearnedLife(json["people"].Members.ToDictionary(item => item.Key,
                item => item.Value.Items.Select(row => row.Items.Select(value => value.AsDouble()).ToArray()).ToArray()));
        }

        public string ToJson(string note)
        {
            var json = new JsonText().Open('{').Name("note").Value(note).Name("senses").Open('[');
            foreach (string name in LifeSenses.Names)
                json.Value(name);
            json.Close(']').Name("doings").Open('[');
            foreach (string name in Enum.GetNames(typeof(Doing)))
                json.Value(name);
            json.Close(']').Name("people").Open('{');
            foreach (var person in Weights)
            {
                json.Name(person.Key).Open('[');
                foreach (var row in person.Value)
                {
                    json.Open('[');
                    foreach (double value in row)
                        json.Value(Math.Round(value, 4));
                    json.Close(']');
                }
                json.Close(']');
            }
            return json.Close('}').Close('}').ToString();
        }
    }
}
