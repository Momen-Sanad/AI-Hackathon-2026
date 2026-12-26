using System;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    /// <summary>Learning in the game: only from what somebody lived through, saw or was told.</summary>
    public sealed class VillageMemoryTests
    {
        private static LifeSimulation Village(out LearnedLife learned, int seed = 5)
        {
            var life = LifeTrainer.Village(LifeScript.Parse(TestData.Read("life.json")), seed);
            learned = LearnedLife.Parse(TestData.Read("learned_life.json"));
            life.GoOnLearning(learned);
            return life;
        }

        private static double Changed(LearnedLife learned, string person, Action act)
        {
            var before = learned.Weights[person].Select(row => row.ToArray()).ToArray();
            act();
            return learned.Weights[person].Select((row, i) => row.Select((value, k) => Math.Abs(value - before[i][k])).Sum()).Sum();
        }

        /// <summary>After a day, the potter meets the washerman, who has heard nothing yet.</summary>
        private static double AfterATalk(double bond, bool passedOn = false)
        {
            var life = Village(out var learned);
            LifeTrainer.Run(life, 400);
            Person potter = life["potter"], washerman = life["washerman"], between = life["gardener"];
            life.Memory.Forget(washerman);
            life.Memory.Forget(between);
            washerman.Bonds[potter] = washerman.Bonds[between] = bond;
            between.Bonds[potter] = 1;
            if (passedOn)
                life.Memory.Talk(potter, between);
            return Changed(learned, "washerman", () => life.Memory.Talk(passedOn ? between : potter, washerman));
        }

        [Test]
        public void AFriendIsBelievedMoreAndAnEnemyNotAtAll()
        {
            double friend = AfterATalk(0.9), stranger = AfterATalk(0), enemy = AfterATalk(-0.5);
            TestContext.WriteLine($"a friend moves the weights by {friend:0.00000}, a stranger by {stranger:0.00000}, an enemy by {enemy:0.00000}");
            Assert.That(stranger, Is.GreaterThan(0));
            Assert.That(friend, Is.GreaterThan(2 * stranger));
            Assert.That(enemy, Is.Zero);
        }

        [Test]
        public void AStoryThatWentThroughMoreMouthsCountsLess()
        {
            Assert.That(AfterATalk(0.9, true), Is.EqualTo(AfterATalk(0.9) / 2).Within(1e-9));
        }

        [Test]
        public void TheSameStoryIsNotNewsTwice()
        {
            var life = Village(out var learned);
            LifeTrainer.Run(life, 400);
            Person teller = life["baker"], listener = life["washerman"];
            listener.Bonds[teller] = teller.Bonds[listener] = 0.9;
            for (int i = 0; i < 20; i++)
                life.Memory.Talk(teller, listener);
            Assert.That(Changed(learned, "washerman", () => life.Memory.Talk(teller, listener)), Is.Zero);
        }

        [Test]
        public void LearningInTheGameDoesNotHurtTheVillage()
        {
            double Live(bool learns)
            {
                double sum = 0;
                for (int seed = 3_000_000; seed < 3_000_020; seed++)
                {
                    var life = Village(out var learned, seed);
                    if (!learns)
                        life.Memory.Rate = 0;
                    for (int time = 0; time < 5 * 400; time += 2)
                    {
                        LifeTrainer.Run(life, 2);
                        sum += life.People.Where(person => person.Profile.Lives).Average(person => person.Wellbeing) / 800 / 20;
                    }
                }
                return sum;
            }
            double with = Live(true), without = Live(false);
            TestContext.WriteLine($"wellbeing in five days: {with:0.000} learning, {without:0.000} not learning");
            Assert.That(with, Is.GreaterThan(without - 0.02));
        }

        [Test]
        public void EveryStoryHasWords()
        {
            var life = Village(out _);
            int told = 0;
            life.Happened += what =>
            {
                if (what.Kind is LifeEventKind.ToldStory or LifeEventKind.PassedOnStory)
                {
                    Assert.That(what.About.Arabic, Is.Not.Empty);
                    told++;
                }
            };
            LifeTrainer.Run(life, 3 * 400);
            Assert.That(told, Is.GreaterThan(5));
        }
    }
}
