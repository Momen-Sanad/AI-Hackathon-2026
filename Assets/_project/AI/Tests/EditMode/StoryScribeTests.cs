using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class StoryScribeTests
    {
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            ["meryt"] = "Meryt", ["amennakht"] = "Amennakht", ["tomb_worker"] = "Tomb worker", ["water_carrier"] = "Water carrier",
            ["gardener"] = "Gardener"
        };

        /// <summary>The story's own strike: lessons without a day, and then the days of the village until all have joined.</summary>
        private static StoryLog Play(int seed = 1, int skipDay = -1, int grainOn = -1)
        {
            string text = TestData.Read("tuning.json");
            int society = text.IndexOf("\"society\"", System.StringComparison.Ordinal);
            var tuning = Tuning.Parse(text.Substring(0, society) + text.Substring(society).Replace("\"seed\": 1", "\"seed\": " + seed));
            var concepts = Concept.ParseFile(TestData.Read("concepts.json"));
            var village = new VillageSociety(tuning, VillagerProfile.ParseFile(TestData.Read("villagers.json"))
                .Where(profile => profile.Society != null).Select(profile => new VillagerBrain(tuning, profile, concepts)).ToList());
            var log = new StoryLog();
            var meryt = village.Find("meryt");
            foreach (var (word, sign) in new[] { ("water", "g_wave"), ("hungry", "g_figure"), ("many", "g_three_bars") })
            {
                for (int lesson = 0; lesson < 5 && !village.Knows(meryt, word); lesson++)
                    meryt.Mind.Lexicon.Teach(sign, word);
                log.Taught("meryt", word);
            }
            log.Passed("meryt", "amennakht", "water");
            log.Read("amennakht", "water");
            for (int day = 1; day <= 12 && village.Joined < 5; day++)
            {
                log.IsSkipping = day == skipDay;
                log.DayPassed(village.NextDay(day == grainOn), village.Agents);
            }
            log.IsSkipping = false;
            log.Strike(village);
            return log;
        }

        [Test]
        public void OnlyWhatHasADayIsSent()
        {
            var log = Play();
            var request = StoryScribe.Ask(log, Names);
            Assert.That(request.Villagers.Count, Is.EqualTo(5));
            Assert.That(request.Events.Min(item => item.Day), Is.GreaterThanOrEqualTo(1));
            Assert.That(request.Events.Select(item => item.Day).ToList(), Is.Ordered);
            Assert.That(request.Events.Any(item => item.Action == ScribeEvent.Understood), Is.False, "the lessons have no day, and none is made up");
            Assert.That(request.Events.Count(item => item.Action == ScribeEvent.TaughtBy),
                Is.EqualTo(log.Events.Count(item => item.Kind == StoryEventKind.Passed && item.Day > 0)));
            Assert.That(request.Events.Count(item => item.Action == ScribeEvent.JoinsStrike), Is.EqualTo(5));
        }

        [Test]
        public void EveryEventOfTheScribeHappened()
        {
            var log = Play();
            foreach (var item in StoryScribe.Ask(log, Names).Events)
                switch (item.Action)
                {
                    case ScribeEvent.WagesLate:
                        Assert.That(log.Events.Where(old => old.DaysLate == 1).Min(old => old.Day), Is.EqualTo(item.Day));
                        break;
                    case ScribeEvent.TaughtBy:
                        Assert.That(log.Events.Any(old => old.Kind == StoryEventKind.Passed && old.Day == item.Day && old.Target == item.Who
                            && old.Who == item.Target && old.Concept == item.Word));
                        break;
                    case ScribeEvent.JoinsStrike:
                        Assert.That(log.Events.Any(old => old.Kind == StoryEventKind.Joined && old.Day == item.Day && old.Who == item.Who));
                        Assert.That(log.Events.Any(old => old.Kind == StoryEventKind.Choice && old.Day == item.Day && old.Who == item.Who
                            && old.Action == AgentAction.Strike && old.Reason == item.Reason), "with the villager's own reason");
                        break;
                    default:
                        Assert.That(log.Events.Any(old => old.Kind == StoryEventKind.Choice && old.Day == item.Day && old.Who == item.Who
                            && old.Target == item.Target && old.Reason == item.Reason));
                        break;
                }
        }

        [Test]
        public void TheScribeCountsTheSameDaysOfLateness([Range(1, 12)] int seed, [Values(-1, 4)] int grainOn)
        {
            var log = Play(seed, grainOn: grainOn);
            var request = StoryScribe.Ask(log, Names);
            var told = request.Events.Where(item => item.Action == ScribeEvent.JoinsStrike).Select(item => item.Day).ToHashSet();
            bool says = request.Events.Any(item => item.Action == ScribeEvent.WagesLate);
            if (grainOn < 0)
                Assert.That(says, "the grain never came, so the day it stopped is told");
            foreach (var item in log.Events.Where(item => item.Day > 0 && item.Kind != StoryEventKind.Passed && (says || told.Contains(item.Day))))
                Assert.That(request.DaysLate(item.Day), Is.EqualTo(item.DaysLate), "day " + item.Day);
        }

        [Test]
        public void MaatLetsTheTemplatesThrough([Range(1, 12)] int seed, [Values(-1, 4)] int grainOn)
        {
            var request = StoryScribe.Ask(Play(seed, grainOn: grainOn), Names);
            var maat = new MaatVerifier(request);
            var record = ScribeFallback.Write(request);
            Assert.That(record.Lines, Is.Not.Empty);
            foreach (var line in record.Lines)
            {
                Assert.That(maat.CheckEnglish(line.English, line.Events).Reason, Is.Null, line.English);
                Assert.That(maat.CheckArabic(line.Arabic, line.Events).Reason, Is.Null, line.Arabic);
            }
        }

        [Test]
        public void ASkippedStrikeIsNotGivenToTheScribe()
        {
            Assert.That(StoryScribe.Ask(Play(skipDay: 3), Names), Is.Null);
            Assert.That(StoryScribe.Ask(new StoryLog(), Names), Is.Null);
        }

        [Test]
        public void SkippedLessonsBeforeTheStrikeDoNotMatter()
        {
            var log = new StoryLog { IsSkipping = true };
            log.Taught("meryt", "water");
            log.IsSkipping = false;
            Assert.That(StoryScribe.Ask(log, Names), Is.Null, "nothing with a day has happened yet");
        }
    }
}
