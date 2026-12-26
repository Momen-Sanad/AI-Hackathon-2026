using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    /// <summary>The nine people of the daily life, deciding as they learned it.</summary>
    public sealed class LearnedLifeTests
    {
        private static LifeScript Script => LifeScript.Parse(TestData.Read("life.json"));
        private static LearnedLife Learned => LearnedLife.Parse(TestData.Read("learned_life.json"));

        /// <summary>How well the village is on average, and how often something is sold, in 20 games of three days.</summary>
        private static (double wellbeing, double trades) Live(ILifePolicy policy)
        {
            var script = Script;
            double sum = 0, trades = 0;
            int looks = 0;
            for (int seed = 2_000_000; seed < 2_000_020; seed++)
            {
                var life = LifeTrainer.Village(script, seed);
                life.Policy = policy;
                life.Happened += what => trades += what.Kind == LifeEventKind.Traded ? 1 / 60.0 : 0;
                for (int time = 0; time < 3 * 400; time += 2, looks++)
                {
                    LifeTrainer.Run(life, 2);
                    sum += life.People.Where(person => person.Profile.Lives).Average(person => person.Wellbeing);
                }
            }
            return (sum / looks, trades);
        }

        [Test]
        public void TheyDoAtLeastAsWellAsOurOwnRulesAndKeepTheMarketAlive()
        {
            var theirs = Live(Learned);
            var ours = Live(null);
            TestContext.WriteLine($"wellbeing: learned {theirs.wellbeing:0.000}, our rules {ours.wellbeing:0.000}; trades a day: {theirs.trades:0.0} and {ours.trades:0.0}");
            Assert.That(theirs.wellbeing, Is.GreaterThan(ours.wellbeing - 0.01));
            Assert.That(theirs.trades, Is.GreaterThan(3));
        }

        [Test]
        public void NobodyIsEverStuck([Range(1, 6)] int seed)
        {
            var life = LifeTrainer.Village(Script, seed);
            life.Policy = Learned;
            var since = new Dictionary<Person, (Doing doing, Person with, double time)>();
            for (double time = 0; time < 4 * 400; time += 0.5)
            {
                LifeTrainer.Run(life, 0.5);
                foreach (var person in life.People.Where(item => item.Profile.Lives))
                {
                    if (!since.TryGetValue(person, out var last) || last.doing != person.Doing || last.with != person.Partner
                        || person.Doing is Doing.Work or Doing.Rest or Doing.Buy or Doing.Pray or Doing.Fetch or Doing.Read)
                        since[person] = (person.Doing, person.Partner, time);
                    Assert.That(time - since[person].time, Is.LessThan(60), $"{person.Id} is stuck in {person.Doing}");
                }
            }
        }

        [Test]
        public void EveryReasonHasWords()
        {
            var script = Script;
            foreach (string reason in LifeSenses.Reasons.Where(item => item != null).Distinct())
                Assert.That(script.Text(reason).Arabic, Is.Not.Empty);
            var life = LifeTrainer.Village(script, 3);
            life.Policy = Learned;
            LifeTrainer.Run(life, 120);
            Assert.That(life.People.Count(person => person.Why != null), Is.GreaterThan(4));
        }

        [Test]
        public void WhatOthersDoChangesWhatSomebodyChooses()
        {
            // The same person with the same needs, after the work of the noon, and only the others are different.
            var learned = Learned;
            int changed = 0, asked = 0;
            for (int seed = 1; seed <= 10; seed++)
                foreach (string id in Script.People.Where(person => person.Lives).Select(person => person.Id))
                {
                    LifeSimulation At(bool hungry)
                    {
                        var life = LifeTrainer.Village(Script, seed);
                        LifeTrainer.Run(life, 0.4 * Script.Rules.DaySeconds);
                        life[id].Worked = 1000;
                        foreach (var other in life.People.Where(person => person.Profile.Lives && person.Id != id))
                            (other.Hunger, other.Lonely, other.Doing) = hungry ? (1, 1, Doing.Rest) : (0, 0, Doing.Work);
                        return life;
                    }
                    LifeSimulation one = At(true), two = At(false);
                    var a = one.Weigh(one[id]);
                    var b = two.Weigh(two[id]);
                    asked++;
                    var first = a[learned.Choose(one, one[id], a)];
                    var second = b[learned.Choose(two, two[id], b)];
                    changed += first.doing != second.doing || first.with?.Id != second.with?.Id ? 1 : 0;
                }
            TestContext.WriteLine($"{changed} of {asked} choices changed because of the others");
            Assert.That(changed, Is.GreaterThan(0));
        }
    }
}
