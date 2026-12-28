using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class PlaceTests
    {
        private const string Unclear = "p_001";

        private Tuning tuning;
        private List<Concept> concepts;
        private List<Place> places;
        private VillagerBrain meryt;

        [SetUp]
        public void SetUp()
        {
            tuning = TestData.Tuning;
            concepts = Concept.ParseFile(TestData.Read("concepts.json"));
            places = Place.ParseFile(TestData.Read("places.json"));
            meryt = new VillagerBrain(tuning, VillagerProfile.ParseFile(TestData.Read("villagers.json"))[0], concepts);
        }

        [Test]
        public void AnUntrainedModelChangesNoNumber()
        {
            var pragmatics = new Pragmatics(tuning.Pragmatics, concepts);
            var lexicon = new Lexicon(tuning.Lexicon, 1, concepts.Select(concept => concept.Id));
            lexicon.Teach(Unclear, "sun");
            var untrained = new PlaceModel(tuning.Places, concepts.Select(concept => concept.Id));
            foreach (var place in places)
            {
                var scene = new SceneContext(new[] { "well" }, null, place.Id);
                var with = pragmatics.Interpret(lexicon, 1.5, Unclear, scene, null, untrained);
                var without = pragmatics.Interpret(lexicon, 1.5, Unclear, scene);
                Assert.That(with.Select(belief => belief.Probability), Is.EqualTo(without.Select(belief => belief.Probability)));
                Assert.That(concepts.Select(concept => untrained.Boost(place.Id, concept.Id)), Is.All.EqualTo(1));
            }
        }

        [Test]
        public void OnlyAConfirmedMeaningTeachesThePlace()
        {
            Ask("well");
            Assert.That(meryt.Places.KnownPlaces, Is.Empty, "a guess teaches nothing");
            string first = meryt.Now.Guess;
            meryt.Answer(false);
            Assert.That(meryt.Places.KnownPlaces, Is.Empty, "nor does a no");
            meryt.WaitForAnswer();
            string second = meryt.Now.Guess;
            meryt.Answer(true);
            Assert.That(meryt.Places.Count("well", second), Is.EqualTo(1));
            Assert.That(meryt.Places.Count("well", first), Is.Zero);
            Assert.That(meryt.Places.Boost("well", second), Is.GreaterThan(1));
            Assert.That(meryt.Places.Boost("market", second), Is.EqualTo(1), "other places are as before");
        }

        [Test]
        public void ItStaysNormalised()
        {
            var model = meryt.Places;
            var random = new Random(3);
            for (int i = 0; i < 300; i++)
            {
                model.Confirm(places[random.Next(places.Count)].Id, concepts[random.Next(concepts.Count)].Id);
                foreach (var place in places)
                {
                    Assert.That(concepts.Sum(concept => model.Probability(place.Id, concept.Id)), Is.EqualTo(1).Within(1e-9));
                    Assert.That(meryt.Interpret(Unclear, new SceneContext(new string[0], null, place.Id))
                        .Sum(belief => belief.Probability), Is.EqualTo(1).Within(1e-9));
                }
            }
        }

        [Test]
        public void TheSameUnclearSignMeansSomethingElseInAnotherPlace()
        {
            foreach (var lesson in PlaceLessons.Parse(TestData.Read("places.json")))
                meryt.Places.Confirm(lesson.Place, lesson.Concept, lesson.Times);

            Ask("well");
            Assert.That(meryt.Now.Guess, Is.EqualTo("water"));
            Assert.That(meryt.Now.PlaceBoost, Is.GreaterThan(1.5));
            meryt.Leave();
            Ask("house_of_life");
            Assert.That(meryt.Now.Guess, Is.EqualTo("book"));
            Assert.That(meryt.Now.Place, Is.EqualTo("house_of_life"));
            Assert.That(meryt.Now.Beliefs[0].Probability, Is.GreaterThan(2 * meryt.Now.Beliefs[1].Probability));
        }

        [Test]
        public void PointingBeatsTheHabitsOfAPlace()
        {
            meryt.Places.Confirm("well", "water", 50);
            var beliefs = meryt.Interpret(Unclear, new SceneContext(new[] { "well" }, "jar_row", "well"));
            Assert.That(beliefs[0].Concept, Is.EqualTo("many"));
        }

        [Test]
        public void ResetForgetsThePlaces()
        {
            meryt.Places.Confirm("well", "water", 5);
            meryt.Reset();
            Assert.That(meryt.Places.Boost("well", "water"), Is.EqualTo(1));
        }

        [TestCase(2.4, -1.7, "well")]
        [TestCase(4.2, 1.6, "market")]
        [TestCase(49, -20, "houses")]
        [TestCase(79, 3, "field")]
        [TestCase(98, 34, "docks")]
        [TestCase(63, 58, "grand_library")]
        [TestCase(-13.5, -12, null)]
        [TestCase(-31.0, 4.0, "house_of_life")]
        [TestCase(0, 30, null)]
        public void EveryPartOfTheVillageHasItsPlace(double x, double z, string expected) =>
            Assert.That(Place.At(places, x, z)?.Id, Is.EqualTo(expected));

        private void Ask(string place)
        {
            meryt.Listen();
            meryt.Hear(Unclear, new SceneContext(new string[0], null, place));
            meryt.Decide();
            meryt.WaitForAnswer();
        }
    }
}
