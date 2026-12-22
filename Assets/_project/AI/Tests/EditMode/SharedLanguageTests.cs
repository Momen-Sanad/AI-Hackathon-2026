using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class SharedLanguageTests
    {
        private Tuning tuning;
        private List<string> words;
        private List<VillagerBrain> villagers;

        [SetUp]
        public void SetUp()
        {
            tuning = TestData.Tuning;
            var concepts = Concept.ParseFile(TestData.Read("concepts.json"));
            words = concepts.Select(concept => concept.Id).ToList();
            villagers = VillagerProfile.ParseFile(TestData.Read("villagers.json")).Take(2)
                .Select(profile => new VillagerBrain(tuning, profile, concepts)).ToList();
        }

        private IReadOnlyList<string> Shared => SharedLanguage.Words(tuning.SharedLanguage, villagers, words);

        [Test]
        public void AWordCountsWhenTwoVillagersAreSureOfIt()
        {
            Assert.That(Shared, Is.Empty);
            Teach(villagers[0], "g_wave", "water");
            Assert.That(SharedLanguage.Belief(villagers[0], "water"), Is.GreaterThan(0.6));
            Assert.That(Shared, Is.Empty, "one villager is not a language");
            Teach(villagers[1], "g_wave", "water");
            Assert.That(Shared, Is.EqualTo(new[] { "water" }));
        }

        [Test]
        public void TwoMeetingsMakeAWordShared()
        {
            Teach(villagers[0], "g_wave", "water");
            var spreading = new Transmission(tuning.Transmission);
            spreading.Share(villagers[0], villagers[1], "water", _ => null);
            Assert.That(Shared, Is.Empty, "after one meeting Amennakht is at 50%");
            spreading.Share(villagers[0], villagers[1], "water", _ => null);
            Assert.That(Shared, Is.EqualTo(new[] { "water" }));
        }

        [Test]
        public void AVagueIdeaDoesNotCount()
        {
            foreach (var villager in villagers)
                villager.Lexicon.Hear("g_wave", "water");
            Assert.That(Shared, Is.Empty);
        }

        private static void Teach(VillagerBrain villager, string sign, string word)
        {
            for (int lesson = 0; lesson < 3; lesson++)
                villager.Lexicon.Teach(sign, word);
        }
    }
}
