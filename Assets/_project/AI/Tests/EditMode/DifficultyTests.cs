using System;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class DifficultyTests
    {
        private static PlayerHelp Help(Difficulty difficulty) => new PlayerHelp(TestData.Tuning.Difficulty, 0.6, difficulty);

        [Test]
        public void NormalAndAdaptiveKeepTheNumbersOfTheFile()
        {
            var file = TestData.Tuning;
            foreach (var difficulty in new[] { Difficulty.Normal, Difficulty.Adaptive })
            {
                var tuning = TestData.Tuning;
                tuning.Apply(Difficulty.Hard);
                tuning.Apply(difficulty);
                Assert.AreEqual(file.Brain.ActThreshold, tuning.Brain.ActThreshold);
                Assert.AreEqual(file.Transmission.MutationProbability, tuning.Transmission.MutationProbability);
                Assert.AreEqual(file.Society.HungerPerDay, tuning.Society.HungerPerDay);
            }
        }

        [Test]
        public void EasyIsEasierAndHardIsHarder()
        {
            var levels = TestData.Tuning.Difficulty;
            DifficultyPreset easy = levels[Difficulty.Easy], normal = levels[Difficulty.Normal], hard = levels[Difficulty.Hard];
            Assert.That(easy.ActThreshold < normal.ActThreshold && normal.ActThreshold < hard.ActThreshold);
            Assert.That(easy.MutationProbability < normal.MutationProbability && normal.MutationProbability < hard.MutationProbability);
            Assert.That(easy.HungerPerDay < normal.HungerPerDay && normal.HungerPerDay < hard.HungerPerDay);
            Assert.That(easy.Help > normal.Help && normal.Help > hard.Help);
        }

        [Test]
        public void TwoMistakesInARowBringHelp()
        {
            var help = Help(Difficulty.Adaptive);
            help.Mistake();
            help.Success(0, false);
            help.Mistake();
            Assert.IsFalse(help.ShowsFootprints, "they were not in a row");
            help.Mistake();
            Assert.IsTrue(help.ShowsFootprints);
            Assert.AreEqual(1, help.LastChange);
        }

        [Test]
        public void HelpGoesAwayOnlyWhenAVillagerBelievesThatThePlayerKnows()
        {
            var help = Help(Difficulty.Adaptive);
            for (int i = 0; i < 5; i++)
                help.Success(0.1, true);
            Assert.IsTrue(help.ShowsWaypoint);
            help.Success(0.8, true);
            Assert.IsFalse(help.ShowsWaypoint);
            for (int i = 0; i < 9; i++)
                help.Success(0.9, true);
            Assert.IsTrue(help.ShowsMinds, "Adaptive always shows what villagers think");
        }

        [Test]
        public void TheOthersNeverChange()
        {
            foreach (var difficulty in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
            {
                var help = Help(difficulty);
                int level = help.Level;
                for (int i = 0; i < 6; i++)
                    help.Mistake();
                for (int i = 0; i < 6; i++)
                    help.Success(1, true);
                Assert.AreEqual(level, help.Level);
            }
        }

        [Test]
        public void TheMapHasAStopForEveryChapter()
        {
            var script = StoryScript.Parse(TestData.Read("story.json"));
            CollectionAssert.AreEqual(Enum.GetValues(typeof(Chapter)).Cast<Chapter>().Where(chapter => chapter != Chapter.Title),
                script.Map.Stops.Select(stop => stop.Chapter));
            foreach (string key in Enum.GetNames(typeof(Difficulty)).Select(name => name.ToLowerInvariant()))
                Assert.IsNotNull(script.Text(key + "About"));
        }
    }
}
