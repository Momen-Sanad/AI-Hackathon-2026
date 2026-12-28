using System;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class RisingTests
    {
        private static double Total((double r, double g, double b) light) => light.r + light.g + light.b;

        [Test]
        public void TheMarketGetsEmptierAndTheBirdsQuieter()
        {
            var way = new[] { (Chapter.WordTravels, 1), (Chapter.Scribe, 1), (Chapter.EmptyBowl, 1) }
                .Concat(Enumerable.Range(1, 8).Select(day => (Chapter.WeAreHungry, day))).Select(item => RisingStory.Of(item.Item1, item.Item2)).ToList();
            for (int i = 1; i < way.Count; i++)
            {
                Assert.That(way[i].Baskets, Is.LessThan(way[i - 1].Baskets));
                Assert.That(way[i].Life, Is.LessThan(way[i - 1].Life));
            }
            Assert.That(way.Last().Baskets, Is.Zero);
        }

        [Test]
        public void TheFirstThreeChaptersAreWarmAndTheSame()
        {
            var first = RisingStory.Of(Chapter.Arrival, 1);
            Assert.That(first.Light.r, Is.GreaterThan(first.Light.b), "warm light");
            Assert.That(first.Baskets, Is.EqualTo(1));
            foreach (var chapter in new[] { Chapter.FirstWord, Chapter.WordTravels })
                Assert.That(RisingStory.Of(chapter, 1), Is.EqualTo(first));
            Assert.That(first.Worry, Is.Zero);
            Assert.That(first.TradeSeconds, Is.EqualTo(new LifeSimulation(LifeScript.Parse(TestData.Read("life.json")), 1).TradeSeconds), "usual trades");
        }

        [Test]
        public void EveryDayOfChapterSixLooksAndSoundsDifferent()
        {
            var days = Enumerable.Range(1, 8).Select(day => RisingStory.Of(Chapter.WeAreHungry, day)).ToList();
            Assert.That(days.Select(day => day.Light).Distinct().Count(), Is.EqualTo(8));
            Assert.That(days.Select(day => day.Wind).Distinct().Count(), Is.EqualTo(8));
            for (int i = 1; i < 8; i++)
                Assert.That(Math.Abs(days[i].Light.b - days[i - 1].Light.b), Is.GreaterThan(0.03), $"day {i + 1} can be told from the day before");
            Assert.That(RisingStory.Of(Chapter.WeAreHungry, 30), Is.EqualTo(days.Last()), "a longer strike stays as on the last day");
            Assert.That(days.All(day => Total(day.Light) > 2.4), Is.True, "it is never too dark to see");
        }

        [Test]
        public void TheOfficialsArrivalIsShort()
        {
            var script = StoryScript.Parse(TestData.Read("story.json"));
            Assert.That(script.OfficialComes, Has.Count.InRange(2, 4));
            Assert.That(script.OfficialComes.Sum(shot => shot.Seconds), Is.LessThan(12));
        }

        [Test]
        public void WorryBringsMorePeopleToTheTemple()
        {
            double Devotion(double worry)
            {
                var life = new LifeSimulation(LifeScript.Parse(TestData.Read("life.json")), 3) { Worry = worry };
                double before = life["baker"].Devotion;
                life.Step(1);
                return life["baker"].Devotion - before;
            }
            Assert.That(Devotion(1), Is.EqualTo(2 * Devotion(0)).Within(1e-9));
        }
    }
}
