using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class LearningTests
    {
        private Tuning tuning;
        private List<Concept> concepts;
        private List<VillagerProfile> villagers;

        [SetUp]
        public void SetUp()
        {
            tuning = TestData.Tuning;
            concepts = Concept.ParseFile(TestData.Read("concepts.json"));
            villagers = VillagerProfile.ParseFile(TestData.Read("villagers.json"));
        }

        private TrainingVillage Village(PayRule pay = null) => new TrainingVillage(tuning, villagers, concepts, pay);

        /// <summary>With our utilities and without the added pay rule, the training world is the village of the game.</summary>
        [Test]
        public void WithOurUtilitiesItIsTheSameVillage([Values(true, false)] bool words)
        {
            string text = TestData.Read("tuning.json");
            int society = text.IndexOf("\"society\"", StringComparison.Ordinal);
            var training = Village(new PayRule { DaysOfStrike = 0 });
            int decisions = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var seeded = Tuning.Parse(text.Substring(0, society) + text.Substring(society).Replace("\"seed\": 1", "\"seed\": " + seed));
                var real = new VillageSociety(seeded, villagers.Where(villager => villager.Society != null)
                    .Select(villager => new VillagerBrain(seeded, villager, concepts)).ToList());
                if (words)
                    foreach (string id in new[] { "meryt", "amennakht" })
                    foreach (var (word, sign) in new[] { ("hungry", "g_figure"), ("many", "g_three_bars") })
                        for (int lesson = 0; lesson < 20 && !real.Knows(real.Find(id), word); lesson++)
                            real.Find(id).Mind.Lexicon.Teach(sign, word);
                int lateFrom = 1 + seed % 5;
                training.Start(new VillageStart { Seed = seed, LateFrom = lateFrom, WordsTaught = words });
                for (int day = 1; day <= 30; day++)
                {
                    real.NextDay(day < lateFrom);
                    training.NextDay(new HandWrittenPolicy());
                    for (int i = 0; i < training.Count; i++)
                    {
                        var agent = real.Agents[i];
                        string target = training.Chosen[i].Target < 0 ? null : training.Ids[training.Chosen[i].Target];
                        Assert.That((training.Chosen[i].Action, target, training.OnStrike(i)),
                            Is.EqualTo((agent.Chosen.Action, agent.Chosen.Target, agent.OnStrike)), $"seed {seed}, day {day}, {agent.Id}");
                        Assert.That(training.Hunger(i), Is.EqualTo(agent.Hunger).Within(1e-9));
                        Assert.That(training.Food(i), Is.EqualTo(agent.Food).Within(1e-9));
                        Assert.That(training.ShareJoined(i), Is.EqualTo(real.ShareJoined(agent)).Within(1e-9));
                        decisions++;
                    }
                }
            }
            TestContext.WriteLine($"{decisions} decisions, all the same");
        }

        [Test]
        public void GrainComesAfterEnoughDaysOfStrike()
        {
            var village = Village(new PayRule { DaysOfStrike = 3 });
            village.Start(new VillageStart { LateFrom = 3 });
            while (village.PaidOn == 0 && village.Day < 40)
                village.NextDay(new HandWrittenPolicy());
            Assert.That(village.StrikeOn, Is.GreaterThan(0));
            Assert.That(village.PaidOn, Is.EqualTo(village.StrikeOn + 3));
            Assert.That(village.DaysLate, Is.Zero);
            Assert.That(village.Strikers, Is.Zero, "they go back to work");
        }

        [Test]
        public void TheSameSeedLearnsTheSame()
        {
            string Train()
            {
                var trainer = new VillageTrainer(Village(), 5);
                for (int game = 0; game < 200; game++)
                    trainer.Play(VillageStart.From(game), 0.3);
                return trainer.Policy().ToJson("test");
            }
            string first = Train();
            Assert.That(Train(), Is.EqualTo(first));
            Assert.That(LearnedPolicy.Parse(first).ToJson("test"), Is.EqualTo(first), "reading and writing changes nothing");
        }

        [Test]
        public void NeighboursTeachWhatSomebodyNeverTried()
        {
            int Known(double fromNeighbours)
            {
                var trainer = new VillageTrainer(Village(), 5) { FromNeighbours = fromNeighbours };
                for (int game = 0; game < 20; game++)
                    trainer.Play(VillageStart.From(game), 0.3);
                var villagers = JsonValue.Parse(trainer.Policy().ToJson("test"), "test")["villagers"];
                return villagers.Members.Sum(villager => villager.Value.Members.Sum(row => row.Value.Items.Count(value => value.AsDouble() > -1000)));
            }
            int alone = Known(0), together = Known(1);
            TestContext.WriteLine($"known after 20 games: alone {alone}, from each other {together}");
            Assert.That(together, Is.GreaterThan(alone));
        }

        [Test]
        public void SomebodyListensOnlyToNeighboursTheyTrust()
        {
            var village = Village();
            int scribe = village.Ids.ToList().IndexOf("amennakht");
            Assert.That(village.Talks(scribe, village.Ids.ToList().IndexOf("meryt")), Is.True);
            Assert.That(village.Talks(scribe, village.Ids.ToList().IndexOf("water_carrier")), Is.False);
        }

        [Test]
        public void EverySituationHasItsOwnState()
        {
            var states = new HashSet<int>();
            foreach (double hunger in new[] { 0, 0.3, 0.5, 1 })
            foreach (double food in new[] { 0, 1.5, 4 })
            foreach (int late in new[] { 0, 1, 4, 8, 20 })
            foreach (double joined in new[] { 0, 0.25, 0.5, 1 })
            foreach (bool strikes in new[] { true, false })
                states.Add(VillageState.Of(hunger, food, late, joined, strikes));
            Assert.That(states, Has.Count.EqualTo(VillageState.Count));
            Assert.That(states.Min(), Is.Zero);
            Assert.That(states.Max(), Is.EqualTo(VillageState.Count - 1));
        }

        [Test]
        public void TheDeliveredVillagersKeepUpWithOurNumbers()
        {
            string file = Path.Combine(TestData.ProjectFolder, "Tools", "VillageTraining", "learned_villagers.json");
            if (!File.Exists(file))
                Assert.Ignore("Tools/VillageTraining is not in this copy of the project.");
            var learned = LearnedPolicy.Parse(File.ReadAllText(file));
            // Seeds of neither the training nor the reported comparison.
            var seeds = Enumerable.Range(2_000_000, 200).ToList();
            double theirs = VillageResult.Mean(VillageResult.Of(Village(), learned, seeds).Hunger);
            double ours = VillageResult.Mean(VillageResult.Of(Village(), new HandWrittenPolicy(), seeds).Hunger);
            double chance = VillageResult.Mean(VillageResult.Of(Village(), new RandomPolicy(1), seeds).Hunger);
            TestContext.WriteLine($"hunger: learned {theirs:0.000}, hand-written {ours:0.000}, random {chance:0.000}");
            Assert.That(theirs, Is.LessThan(ours));
            Assert.That(ours, Is.LessThan(chance));
        }

        [Test]
        public void AnUnknownSituationIsLeftToTheGame()
        {
            var policy = new VillageTrainer(Village(), 1).Policy();
            Assert.That(policy.Choose("meryt", 0.5, 1, 3, 0, false, new[] { AgentAction.Work }), Is.Null);
            Assert.That(policy.Choose("nobody", 0.5, 1, 3, 0, false, new[] { AgentAction.Work }), Is.Null);
            Assert.That(() => LearnedPolicy.Parse("{\"states\": 3, \"actions\": []}"), Throws.TypeOf<AIDataException>());
        }
    }
}
