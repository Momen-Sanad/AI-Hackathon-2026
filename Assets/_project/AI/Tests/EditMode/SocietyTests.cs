using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class SocietyTests
    {
        private Tuning tuning;
        private List<Concept> concepts;

        [SetUp]
        public void SetUp()
        {
            tuning = TestData.Tuning;
            concepts = Concept.ParseFile(TestData.Read("concepts.json"));
        }

        [Test]
        public void TheSameSeedGivesTheSameVillage()
        {
            string Play()
            {
                var village = NewVillage(withWords: true);
                return string.Join("\n", Enumerable.Range(0, 12).Select(day =>
                {
                    village.NextDay(day % 5 == 0);
                    return string.Join(",", village.Agents.Select(agent =>
                        $"{agent.Chosen.Action} {agent.Chosen.Target} {agent.Hunger:R} {agent.Food:R}"));
                }));
            }
            Assert.That(Play(), Is.EqualTo(Play()));
        }

        [Test]
        public void ThereAreFiveVillagersWithAllowedJobs()
        {
            var village = NewVillage(false);
            Assert.That(village.Agents.Select(agent => agent.Id), Is.EquivalentTo(new[]
                { "meryt", "amennakht", "tomb_worker", "water_carrier", "gardener" }));
            Assert.That(village.Agents.Select(agent => agent.Profile.Job), Is.EquivalentTo(new[]
                { "villager", "scribe of the Tomb", "tomb worker", "water carrier", "gardener" }));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void RationsOnTimeCauseNoStrike(bool withWords)
        {
            var village = NewVillage(withWords);
            for (int day = 0; day < 60; day++)
            {
                village.NextDay(rationsCome: true);
                Assert.That(village.Joined, Is.Zero, $"day {village.Day}");
            }
            Assert.That(village.Agents.All(agent => agent.Hunger < 0.2));
        }

        [Test]
        public void LateRationsCanLeadToAStrikeThatGrowsOneByOne()
        {
            var village = NewVillage(withWords: true);
            int first = DaysUntil(village, 1);
            Assert.That(first, Is.InRange(2, 6), "nobody strikes on the first day");
            Assert.That(village.Joined, Is.LessThan(3), "and not all at once");
            Assert.That(village.IsStrike, Is.False);
            int strike = first + DaysUntil(village, 3);
            Assert.That(village.IsStrike, $"day {strike}");
            Assert.That(strike, Is.InRange(first + 1, 10));
            Assert.That(village.Agents.Where(agent => agent.OnStrike).All(agent =>
                village.Need(agent) >= tuning.Society.StrikeNeed), "each of them has a reason of their own");
        }

        [Test]
        public void WithoutSharedWordsTheStrikeSpreadsMoreSlowly()
        {
            VillageSociety with = NewVillage(true), without = NewVillage(false);
            int fast = DaysUntil(with, 3), slow = DaysUntil(without, 3);
            Assert.That(slow, Is.GreaterThanOrEqualTo(fast + 3), $"{fast} days with words, {slow} without");
            TestContext.WriteLine($"## strike after {fast} days with shared words, {slow} without");
            Assert.That(without.Agents.Any(agent => without.Knows(agent, "hungry")), Is.False, "nobody invents a word");
        }

        [Test]
        public void OneWordIsNotEnoughToCallTheOthers()
        {
            var village = NewVillage(false);
            Teach(village, "hungry", "g_figure");
            int one = DaysUntil(village, 3);
            Assert.That(village.Agents.All(agent => village.Knows(agent, "hungry")), "the word travels");
            Assert.That(one, Is.GreaterThan(DaysUntil(NewVillage(true), 3)), "without \"many\" the news of the strike does not");
        }

        [Test]
        public void TheVillageLearnsTheWordsWhileItComplains()
        {
            var village = NewVillage(true);
            Assert.That(village.Agents.Count(agent => village.Knows(agent, "hungry")), Is.EqualTo(2));
            var passed = new List<WordPassed>();
            for (int day = 0; day < 6; day++)
                passed.AddRange(village.NextDay(false).Words);
            Assert.That(village.Agents.Count(agent => village.Knows(agent, "hungry")), Is.EqualTo(5));
            Assert.That(passed.Select(word => word.Concept).Distinct(), Is.EquivalentTo(new[] { "hungry", "many" }));
        }

        [Test]
        public void TwoVillagersChooseDifferentlyInTheSameSituation()
        {
            var village = NewVillage(false);
            for (int day = 0; day < 3; day++)
                village.NextDay(false);
            foreach (var agent in village.Agents)
            {
                agent.Hunger = 0.5;
                agent.Food = 0;
                agent.OnStrike = false;
            }
            village.NextDay(false);
            Assert.That(village.Find("tomb_worker").Chosen.Action, Is.EqualTo(AgentAction.Strike));
            Assert.That(village.Find("amennakht").Chosen.Action, Is.Not.EqualTo(AgentAction.Strike));
            Assert.That(village.Agents.Select(agent => agent.Chosen.Action).Distinct().Count(), Is.GreaterThan(1));
        }

        [Test]
        public void EveryChoiceIsTheBestOneAndHasAReason()
        {
            var village = NewVillage(true);
            var seen = new HashSet<AgentAction>();
            for (int day = 0; day < 8; day++)
            {
                village.NextDay(false);
                foreach (var agent in village.Agents)
                {
                    seen.Add(agent.Chosen.Action);
                    Assert.That(agent.Chosen.Reason, Is.Not.Empty);
                    Assert.That(agent.Chosen.Utility, Is.GreaterThanOrEqualTo(
                        agent.Options.Max(option => option.Utility) - 2 * tuning.Society.Noise), "luck only breaks ties");
                }
            }
            Assert.That(seen, Is.SupersetOf(new[]
                { AgentAction.Work, AgentAction.ShareFood, AgentAction.Complain, AgentAction.Strike }));
        }

        [Test]
        public void GrainNeitherAppearsNorDisappears()
        {
            var village = NewVillage(true);
            for (int day = 0; day < 10; day++)
            {
                double before = village.Agents.Sum(agent => agent.Food);
                village.NextDay(false);
                double eaten = before - village.Agents.Sum(agent => agent.Food);
                Assert.That(eaten, Is.InRange(-1e-9, village.Agents.Count + 1e-9));
                Assert.That(village.Agents.All(agent => agent.Food >= -1e-9 && agent.Hunger is >= 0 and <= 1));
            }
        }

        [Test]
        public void GrainEndsTheStrike()
        {
            var village = NewVillage(true);
            DaysUntil(village, 5);
            village.NextDay(rationsCome: true);
            Assert.That(village.Joined, Is.Zero, "they are paid and go back to work");
        }

        [Test]
        public void ResetStartsTheSameStoryAgain()
        {
            var village = NewVillage(true);
            int first = DaysUntil(village, 3);
            village.Reset();
            Assert.That(village.Day, Is.Zero);
            Assert.That(village.Joined, Is.Zero);
            Assert.That(DaysUntil(village, 3), Is.InRange(first - 2, first + 2), "the words they learned stay, so nothing can be exactly the same");
        }

        [Test]
        public void EveryDetailSaysHowSureItIs()
        {
            var profiles = VillagerProfile.ParseFile(TestData.Read("villagers.json"));
            foreach (var profile in profiles)
            foreach (var field in profile.Sources)
            {
                bool isFact = field.Key is "id" or "name" or "society.job";
                Assert.That(isFact || field.Value.Tag != Evidence.Attested, $"{profile.Id}.{field.Key} is a number we chose");
            }
            var meryt = profiles.Single(profile => profile.Id == "meryt");
            Assert.That(meryt.Sources["name"].Tag, Is.EqualTo(Evidence.Imagined));
            Assert.That(profiles.Single(profile => profile.Id == "amennakht").Sources["society.job"].Tag, Is.EqualTo(Evidence.Attested));

            string untagged = TestData.Read("villagers.json").Replace("\"trust\": 40,", "\"trust\": 40, \"height\": 160,");
            Assert.That(() => VillagerProfile.ParseFile(untagged),
                Throws.TypeOf<AIDataException>().With.Message.Contains("meryt.height"));
        }

        /// <summary>Late rations until this many have joined. 100 when it never happens.</summary>
        private static int DaysUntil(VillageSociety village, int joined)
        {
            for (int day = 1; day <= 40; day++)
            {
                village.NextDay(rationsCome: false);
                if (village.Joined >= joined)
                    return day;
            }
            return 100;
        }

        private VillageSociety NewVillage(bool withWords)
        {
            var village = new VillageSociety(tuning, VillagerProfile.ParseFile(TestData.Read("villagers.json"))
                .Select(profile => new VillagerBrain(tuning, profile, concepts)));
            if (withWords)
            {
                Teach(village, "hungry", "g_figure");
                Teach(village, "many", "g_three_bars");
            }
            return village;
        }

        /// <summary>The player taught Meryt a word, and she passed it on to Amennakht.</summary>
        private static void Teach(VillageSociety village, string word, string sign)
        {
            foreach (string id in new[] { "meryt", "amennakht" })
            for (int lesson = 0; lesson < 3; lesson++)
                village.Find(id).Mind.Lexicon.Teach(sign, word);
        }
    }
}
