using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class TrustTests
    {
        private static readonly string[] Villagers = { "meryt", "amennakht", "tomb_worker", "water_carrier", "gardener" };

        [Test]
        public void EverybodyStartsUndecided()
        {
            var trust = new TrustModel(Villagers);
            Assert.That(Villagers.Select(trust.Trust), Is.All.EqualTo(0.5));
        }

        [TestCase(Answer.Truth, 3.0 / 5)]
        [TestCase(Answer.Silence, 2.0 / 5)]
        [TestCase(Answer.Names, 2.0 / 7)]
        [TestCase(Answer.Lie, 3.0 / 7)]
        public void EveryAnswerMovesTheTrust(Answer answer, double expected)
        {
            var trust = new TrustModel(Villagers);
            trust.Hear(answer);
            Assert.That(Villagers.Select(trust.Trust), Is.All.EqualTo(expected).Within(1e-12));
        }

        [Test]
        public void OnlyTheNamedOnesAreGivenAway()
        {
            var trust = new TrustModel(Villagers);
            trust.Hear(Answer.Names, new[] { "tomb_worker" });
            Assert.That(trust.Trust("tomb_worker"), Is.LessThan(trust.Trust("meryt")));
            Assert.That(trust.Trust("meryt"), Is.LessThan(0.5), "the others see it, too");
        }

        [Test]
        public void TheStoneShowsWhatTheOfficialWasTold()
        {
            var script = StoryScript.Parse(TestData.Read("story.json"));
            var writer = new StoryWriter(script, Concept.ParseFile(TestData.Read("concepts.json")));
            var log = Strike(out var village);
            log.Taught("meryt", "water");
            log.Read("amennakht", "water");
            var full = writer.Record(log, Answer.Names);
            Assert.That(full.Any(item => item.Kind == StoryEventKind.Strike));
            Assert.That(writer.Record(log, Answer.Truth), Is.EqualTo(full));
            string[] names = { "Meryt", "Amennakht", "tomb worker", "water carrier", "gardener" };
            foreach (var item in log.Events.Where(item => item.Day > 0))
            {
                var line = writer.Nameless(item);
                Assert.That(names.All(name => !line.English.Contains(name)), line.English);
                Assert.That(line.English + line.Arabic, Does.Not.Contain("{"));
            }
            foreach (var answer in new[] { Answer.Lie, Answer.Silence })
                Assert.That(writer.Record(log, answer).Select(item => item.Kind), Is.EquivalentTo(new[] { StoryEventKind.Taught, StoryEventKind.Read }), "the strike is missing");
        }

        [Test]
        public void EveryAnswerHasAllItsWordsAndItsPrice()
        {
            var script = StoryScript.Parse(TestData.Read("story.json"));
            foreach (Answer answer in Enum.GetValues(typeof(Answer)))
                foreach (string part in new[] { "official", "outcome", "gain", "cost", "ending", "endingText", "stoneEnding", "home" })
                    Assert.That(script.Text(part + answer).Arabic, Is.Not.Empty);
        }

        [Test]
        public void TrueWordsCountForTheVillagerTheyConcern()
        {
            var log = new StoryLog();
            foreach (string word in new[] { "water", "hungry", "many" })
                log.Taught("meryt", word);
            var trust = TrustModel.From(log, Villagers);
            Assert.That(trust.Trust("meryt"), Is.EqualTo(5.0 / 7).Within(1e-12));
            Assert.That(trust.Trust("gardener"), Is.EqualTo(0.5));
        }

        [Test]
        public void SkippedLessonsDoNotCount()
        {
            var log = new StoryLog { IsSkipping = true };
            log.Taught("meryt", "water");
            Assert.That(TrustModel.From(log, Villagers).Trust("meryt"), Is.EqualTo(0.5));
        }

        [Test]
        public void ATrueJournalLineCountsAndAnOpenOneDoesNot()
        {
            var log = Strike(out _);
            Assert.That(Villagers.Select(TrustModel.From(log, Villagers).Trust), Is.All.EqualTo(0.5));
            var line = log.Events.First(item => item.Kind == StoryEventKind.Choice);
            log.Confirm(line);
            Assert.That(TrustModel.From(log, Villagers).Trust(line.Who), Is.EqualTo(0.6).Within(1e-12));
        }

        [Test]
        public void TheSameGameGivesTheSameTrust()
        {
            double[] Play()
            {
                var log = Strike(out _);
                foreach (var line in log.Events.Where(item => item.Kind == StoryEventKind.Choice).Take(4).ToList())
                    log.Confirm(line);
                var trust = TrustModel.From(log, Villagers);
                trust.Hear(Answer.Lie);
                return Villagers.Select(trust.Trust).ToArray();
            }
            Assert.That(Play(), Is.EqualTo(Play()));
        }

        [Test]
        public void TheMirrorShowsWhatHappened()
        {
            var script = StoryScript.Parse(TestData.Read("story.json"));
            var log = Strike(out var village);
            log.Taught("meryt", "hungry");
            log.Confirm(log.Events.First(item => item.Kind == StoryEventKind.Choice));
            var rows = MirrorRow.All(script, log);
            var first = log.Events.First(item => item.Kind == StoryEventKind.Joined);
            Assert.That(rows.Count, Is.EqualTo(5));
            Assert.That(rows.All(row => !row.IsSkipped));
            Assert.That(rows[1].Yours.English, Does.Contain($"day {first.Day}.").And.Contain($"{first.DaysLate} days late"));
            Assert.That(rows[2].Yours.English, Does.StartWith($"{village.Joined} of 5"));
            Assert.That(rows[3].Yours.English, Does.EndWith("1"));
            Assert.That(rows[4].Truth, Is.EqualTo(Truth.Imagined));
            Assert.That(rows.Take(4).Select(row => row.Truth), Is.All.EqualTo(Truth.Attested));
        }

        [Test]
        public void TheMirrorSaysWhatWasSkipped()
        {
            var script = StoryScript.Parse(TestData.Read("story.json"));
            var rows = MirrorRow.All(script, Strike(out _, true));
            Assert.That(rows.Take(4).All(row => row.IsSkipped && row.Yours.English == script.Text("mirrorSkipped").English));
        }

        [Test]
        public void TheSourcesOpenOneByOne()
        {
            var script = StoryScript.Parse(TestData.Read("story.json"));
            Assert.That(script.Sources.Count, Is.EqualTo(4));
            int Open(Chapter chapter, int day, bool strike) => script.Sources.Count(card => SourceCard.IsOpen(card.Id, chapter, day, strike));
            Assert.That(new[]
            {
                Open(Chapter.WordTravels, 0, false), Open(Chapter.Scribe, 0, false), Open(Chapter.WeAreHungry, 0, false),
                Open(Chapter.WeAreHungry, 1, false), Open(Chapter.WeAreHungry, 6, true), Open(Chapter.Stone, 7, true)
            }, Is.EqualTo(new[] { 0, 1, 1, 2, 3, 4 }));
        }

        private static StoryLog Strike(out VillageSociety village, bool skipped = false)
        {
            var tuning = Tuning.Parse(TestData.Read("tuning.json"));
            var concepts = Concept.ParseFile(TestData.Read("concepts.json"));
            var brains = VillagerProfile.ParseFile(TestData.Read("villagers.json")).Where(profile => profile.Society != null)
                .Select(profile => new VillagerBrain(tuning, profile, concepts)).ToList();
            foreach (var brain in brains.Where(brain => brain.Profile.Id == "meryt"))
                for (int lesson = 0; lesson < 3; lesson++)
                {
                    brain.Lexicon.Teach(SeedGlyphs.Figure, "hungry");
                    brain.Lexicon.Teach(SeedGlyphs.ThreeBars, "many");
                }
            village = new VillageSociety(tuning, brains);
            var log = new StoryLog { IsSkipping = skipped };
            var days = new StoryDays(village, log);
            for (int day = 0; day < 40 && !days.IsOver; day++)
                days.NextDay();
            log.IsSkipping = false;
            return log;
        }
    }
}
