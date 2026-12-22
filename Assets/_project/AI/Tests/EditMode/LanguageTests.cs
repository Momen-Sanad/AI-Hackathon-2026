using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class LanguageTests
    {
        private const string Sign = "g_wave";
        private const string OtherSign = "g_dome";
        /// <summary>The chance of each of the thirteen meanings when nothing is known.</summary>
        private const double Unknown = 1.0 / 13;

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

        [Test]
        public void DataMatchesTheDesign()
        {
            Assert.That(concepts.Select(c => c.Id), Is.EqualTo(new[]
            {
                "water", "bread", "sun", "hungry", "many", "jar", "house",
                "book", "walk", "road", "door", "field", "see"
            }));
            Assert.That(concepts.All(c => c.Hieroglyph.Count > 0 && c.Objects.Count > 0 && c.Arabic.Length > 0));
            Assert.That(concepts[0].Gardiner, Is.EqualTo("N35A"));
            Assert.That(concepts[0].Arabic, Is.EqualTo("مية"));

            var meryt = Villager("meryt");
            Assert.That(new[] { meryt.LearningRate, meryt.ForgettingRate, meryt.Rationality, meryt.Trust },
                Is.EqualTo(new[] { 1.2, 0.06, 1.5, 40 }));
            Assert.That(meryt.Temperature, Is.Null);
            Assert.That(Villager("amennakht").Temperature, Is.EqualTo(0.5));
            Assert.That(Villager("naunakhte").Trust, Is.EqualTo(10));
        }

        [Test]
        public void EverySignMeansEverythingAtTheStart()
        {
            var lexicon = NewLexicon();
            foreach (string concept in lexicon.Concepts)
                Assert.That(lexicon.Probability(Sign, concept), Is.EqualTo(Unknown).Within(1e-12));
        }

        [Test]
        public void ProbabilitiesAlwaysAddUpToOne()
        {
            var lexicon = NewLexicon();
            var pragmatics = new Pragmatics(tuning.Pragmatics, concepts);
            var random = new Random(5);
            for (int i = 0; i < 500; i++)
            {
                string sign = random.Next(2) == 0 ? Sign : OtherSign;
                string concept = lexicon.Concepts[random.Next(lexicon.Concepts.Count)];
                switch (random.Next(5))
                {
                    case 0: lexicon.Teach(sign, concept); break;
                    case 1: lexicon.Succeed(sign, concept); break;
                    case 2: lexicon.Hear(sign, concept); break;
                    case 3: lexicon.Fail(sign, concept, lexicon.Concepts.Take(random.Next(6))); break;
                    case 4: lexicon.Forget(random.NextDouble() / 4); break;
                }
                Assert.That(lexicon.Concepts.Sum(c => lexicon.Probability(sign, c)), Is.EqualTo(1).Within(1e-9));
                var beliefs = pragmatics.Interpret(lexicon, 3, sign, new SceneContext(new[] { "well" }, "bread"));
                Assert.That(beliefs.Sum(belief => belief.Probability), Is.EqualTo(1).Within(1e-9));
            }
        }

        [Test]
        public void TeachingRaisesOnlyThatMeaningOfThatSign()
        {
            var lexicon = NewLexicon();
            lexicon.Teach(Sign, "water");
            Assert.That(lexicon.Probability(Sign, "water"), Is.EqualTo(1.45 / 4.45).Within(1e-9));
            foreach (string other in lexicon.Concepts.Where(c => c != "water"))
                Assert.That(lexicon.Probability(Sign, other), Is.LessThan(Unknown));
            Assert.That(lexicon.Probability(OtherSign, "water"), Is.EqualTo(Unknown).Within(1e-12));
        }

        [Test]
        public void FailureLowersALearnedMeaning()
        {
            var lexicon = NewLexicon();
            lexicon.Teach(Sign, "water");
            double before = lexicon.Probability(Sign, "water");
            lexicon.Fail(Sign, "water", Array.Empty<string>());
            Assert.That(lexicon.Weight(Sign, "water"), Is.EqualTo(1.2 * 0.7).Within(1e-9));
            Assert.That(lexicon.Probability(Sign, "water"), Is.LessThan(before));
        }

        [Test]
        public void FailureAlsoCountsWhenNothingWasLearnedYet()
        {
            var lexicon = NewLexicon();
            lexicon.Fail(Sign, "water", new[] { "water", "bread" });
            Assert.That(lexicon.Probability(Sign, "water"), Is.LessThan(Unknown));
            Assert.That(lexicon.Probability(Sign, "bread"), Is.GreaterThan(Unknown));
            Assert.That(lexicon.Weight(Sign, "bread"), Is.EqualTo(1.2 * 0.1).Within(1e-9));
            Assert.That(lexicon.Weight(Sign, "water"), Is.Zero);
        }

        [Test]
        public void UpdatesHaveTheDesignedSizes()
        {
            var lexicon = NewLexicon();
            lexicon.Succeed(Sign, "sun");
            lexicon.Hear(Sign, "bread");
            Assert.That(lexicon.Weight(Sign, "sun"), Is.EqualTo(1.2 * 0.6).Within(1e-9));
            Assert.That(lexicon.Weight(Sign, "bread"), Is.EqualTo(1.2 * 0.4).Within(1e-9));
        }

        [Test]
        public void FasterLearnersLearnFaster()
        {
            var order = new[] { "meryt", "amennakht", "naunakhte" }.Select(id =>
            {
                var lexicon = NewLexicon(id);
                lexicon.Teach(Sign, "water");
                return lexicon.Probability(Sign, "water");
            }).ToList();
            Assert.That(order, Is.Ordered.Descending);
            Assert.That(order.Distinct().Count(), Is.EqualTo(3));
        }

        [Test]
        public void ANightFadesMemoriesTowardsNotKnowing()
        {
            var lexicon = NewLexicon();
            lexicon.Teach(Sign, "water");
            lexicon.Forget(Villager("meryt").ForgettingRate);
            Assert.That(lexicon.Weight(Sign, "water"), Is.EqualTo(1.2 * 0.94).Within(1e-9));
            for (int night = 0; night < 300; night++)
                lexicon.Forget(Villager("meryt").ForgettingRate);
            Assert.That(lexicon.Probability(Sign, "water"), Is.EqualTo(Unknown).Within(0.001));
            Assert.Throws<ArgumentOutOfRangeException>(() => lexicon.Forget(double.NaN));
        }

        [TestCase("well", "water")]
        [TestCase("water_jar", "water")]
        [TestCase("bread", "bread")]
        [TestCase("jar_row", "many")]
        public void SceneBreaksTies(string thing, string concept)
        {
            var pragmatics = new Pragmatics(tuning.Pragmatics, concepts);
            var beliefs = pragmatics.Interpret(NewLexicon(), 1.5, Sign, new SceneContext(new[] { thing }));
            Assert.That(beliefs[0].Concept, Is.EqualTo(concept));
            Assert.That(beliefs[0].Probability, Is.GreaterThan(beliefs[1].Probability));
        }

        [Test]
        public void PointingIsStrongerThanStandingNearby()
        {
            var pragmatics = new Pragmatics(tuning.Pragmatics, concepts);
            var beliefs = pragmatics.Interpret(NewLexicon(), 1.5, Sign, new SceneContext(new[] { "well", "bread" }, "bread"));
            Assert.That(beliefs.Take(2).Select(belief => belief.Concept), Is.EqualTo(new[] { "bread", "water" }));
        }

        [Test]
        public void WhatWasLearnedBeatsWhatIsInView()
        {
            var lexicon = NewLexicon();
            lexicon.Teach(Sign, "water");
            lexicon.Teach(Sign, "water");
            var beliefs = new Pragmatics(tuning.Pragmatics, concepts)
                .Interpret(lexicon, 1.5, Sign, new SceneContext(new[] { "bread" }));
            Assert.That(beliefs[0].Concept, Is.EqualTo("water"));
        }

        [Test]
        public void UnknownConceptsAreRejected() =>
            Assert.Throws<ArgumentException>(() => NewLexicon().Teach(Sign, "camel"));

        private Lexicon NewLexicon(string villager = "meryt") =>
            new Lexicon(tuning.Lexicon, Villager(villager).LearningRate, concepts.Select(concept => concept.Id));

        private VillagerProfile Villager(string id) => villagers.Single(villager => villager.Id == id);
    }
}
