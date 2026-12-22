using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    /// <summary>The learned villagers beside our own: they may look, and only decide when somebody lets them.</summary>
    public sealed class LearnedNeighboursTests
    {
        private List<Concept> concepts;
        private List<VillagerProfile> villagers;
        private LearnedPolicy policy;

        [SetUp]
        public void SetUp()
        {
            concepts = Concept.ParseFile(TestData.Read("concepts.json"));
            villagers = VillagerProfile.ParseFile(TestData.Read("villagers.json"));
            policy = LearnedPolicy.Parse(TestData.Read("learned_villagers.json"));
        }

        private VillageSociety Village(int seed, bool looks, bool decides = false)
        {
            string text = TestData.Read("tuning.json");
            int society = text.IndexOf("\"society\"", StringComparison.Ordinal);
            var tuning = Tuning.Parse(text.Substring(0, society) + text.Substring(society).Replace("\"seed\": 1", "\"seed\": " + seed));
            var village = new VillageSociety(tuning, villagers.Where(villager => villager.Society != null)
                .Select(villager => new VillagerBrain(tuning, villager, concepts)).ToList());
            foreach (var (word, sign) in new[] { ("hungry", "g_figure"), ("many", "g_three_bars") })
                for (int lesson = 0; lesson < 20 && !village.Knows(village.Find("meryt"), word); lesson++)
                    village.Find("meryt").Mind.Lexicon.Teach(sign, word);
            if (looks)
                village.Learned = new LearnedNeighbours(policy) { Decide = decides };
            return village;
        }

        private static string Days(VillageSociety village) => string.Join("\n", Enumerable.Range(0, 20).Select(day =>
        {
            village.NextDay(day < 2);
            return string.Join(",", village.Agents.Select(agent => $"{agent.Chosen.Action} {agent.Chosen.Target} {agent.JoinedOn} {agent.Hunger:R} {agent.Food:R}"));
        }));

        [Test]
        public void LookingNeverChangesTheStrike()
        {
            for (int seed = 1; seed <= 20; seed++)
                Assert.That(Days(Village(seed, true)), Is.EqualTo(Days(Village(seed, false))), $"seed {seed}");
        }

        /// <summary>The same question to the policy, with the numbers of the evening taken back to the moment of the decision.</summary>
        [Test]
        public void TheLineIsWhatThePolicyChooses()
        {
            int differs = 0, unseen = 0, all = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var village = Village(seed, true);
                var training = new TrainingVillage(TestData.Tuning, villagers, concepts, new PayRule { DaysOfStrike = 0 });
                for (int day = 1; day <= 20; day++)
                {
                    var before = village.Agents.Select(agent => (agent.Hunger, agent.Food, share: village.ShareJoined(agent), agent.OnStrike)).ToList();
                    village.NextDay(day <= 2);
                    for (int i = 0; i < village.Agents.Count; i++)
                    {
                        var agent = village.Agents[i];
                        var choice = village.Learned.Of(agent.Id);
                        var society = TestData.Tuning.Society;
                        double food = day <= 2 ? Math.Min(society.FullStore + 1, before[i].Food + society.Ration) : before[i].Food;
                        double eaten = Math.Min(1, food);
                        double hunger = Math.Max(0, Math.Min(1, before[i].Hunger + society.HungerPerDay * (1 - eaten) - society.RecoveryPerDay * eaten));
                        var expected = policy.Choose(agent.Id, hunger, food - eaten, village.DaysLate, before[i].share, before[i].OnStrike,
                            agent.Options.Select(option => option.Action));
                        Assert.That(choice.Learned, Is.EqualTo(expected), $"seed {seed}, day {day}, {agent.Id}");
                        Assert.That((choice.Ours, choice.Day), Is.EqualTo((agent.Chosen.Action, day)));
                        all++;
                        differs += choice.Differs ? 1 : 0;
                        unseen += choice.Learned == null ? 1 : 0;
                    }
                }
            }
            TestContext.WriteLine($"{all} choices, {differs} different from ours, {unseen} not seen in training");
            Assert.That(differs, Is.GreaterThan(0));
        }

        [Test]
        public void WhenTheyDecideTheTableIsFollowed()
        {
            var village = Village(1, true, true);
            int learned = 0;
            for (int day = 1; day <= 20; day++)
            {
                village.NextDay(day <= 2);
                foreach (var agent in village.Agents)
                {
                    var choice = village.Learned.Of(agent.Id);
                    Assert.That(agent.Chosen.Action, Is.EqualTo(choice.Learned ?? choice.Ours), $"day {day}, {agent.Id}");
                    learned += choice.Differs ? 1 : 0;
                }
            }
            Assert.That(learned, Is.GreaterThan(0), "at least one of them did something else than ours");
        }

        [Test]
        public void ResetForgetsTheLines()
        {
            var village = Village(1, true);
            village.NextDay(true);
            Assert.That(village.Learned.Of("meryt"), Is.Not.Null);
            village.Reset();
            Assert.That(village.Learned.Of("meryt"), Is.Null);
        }
    }
}
