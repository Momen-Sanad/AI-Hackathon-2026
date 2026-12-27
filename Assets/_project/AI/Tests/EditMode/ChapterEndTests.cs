using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class ChapterEndTests
    {
        private static readonly string[] Five = { "meryt", "amennakht", "tomb_worker", "water_carrier", "gardener" };
        private StoryScript script;
        private StoryWriter writer;
        private StoryLog log;
        private QuestBook book;

        [SetUp]
        public void SetUp()
        {
            script = StoryScript.Parse(TestData.Read("story.json"));
            writer = new StoryWriter(script, Concept.ParseFile(TestData.Read("concepts.json")));
            log = new StoryLog();
            book = new QuestBook(script.Quests);
        }

        private ChapterStart Begin(Chapter chapter, bool withQuests = true) => new(chapter, log, withQuests ? book : null, TrustModel.From(log, Five));

        private ChapterSummary End(ChapterStart start, Answer? answer = null, bool withQuests = true) => ChapterSummary.Of(start, log, withQuests ? book : null,
            TrustModel.From(log, Five), answer, script, writer, id => new StoryText(id, id));

        [Test]
        public void ItSaysWhatHappenedInThisChapterOnly()
        {
            log.Taught("meryt", "water");
            var start = Begin(Chapter.EmptyBowl);
            log.Taught("meryt", "hungry");
            log.Taught("meryt", "many");
            log.Taught("meryt", "many");
            log.Read("amennakht", "hungry");
            book.Step("askGrain", "baker");
            book.Step("askGrain", "farmer");
            var end = End(start);
            Assert.That(end.Signs, Is.EqualTo(new[] { "hungry", "many" }));
            Assert.That(end.Lines, Has.Count.EqualTo(3));
            Assert.That(end.Lines[0].English, Does.Contain("baker and farmer"));
            Assert.That(end.Lines[1].English, Does.Contain("hungry and many").And.Not.Contain("water"));
            var trust = end.Trust.Single();
            Assert.That(trust.Villager, Is.EqualTo("meryt"));
            Assert.That(trust.After, Is.GreaterThan(trust.Before));
        }

        [Test]
        public void NothingSkippedIsShownAsIfItHappened()
        {
            var start = Begin(Chapter.FirstWord);
            log.IsSkipping = true;
            log.Taught("meryt", "water");
            log.IsSkipping = false;
            book.Skip(Chapter.FirstWord);
            book.Finish(Chapter.FirstWord, true);
            var end = End(start);
            Assert.That(end.Lines, Is.Empty);
            Assert.That(end.Signs, Is.Empty);
            Assert.That(end.Trust, Is.Empty);
            Assert.That(end.HasPiece, Is.False);
        }

        [Test]
        public void TheLogIsEnoughWithoutQuests()
        {
            var start = Begin(Chapter.FirstWord, false);
            log.Taught("meryt", "water");
            var end = End(start, null, false);
            Assert.That(end.Lines, Has.Count.EqualTo(1));
            Assert.That(end.HasPiece, Is.False);
        }

        [Test]
        public void TheAnswerToTheOfficialIsAChoiceOfChapterSix([Values] Answer answer)
        {
            var end = End(Begin(Chapter.WeAreHungry), answer);
            Assert.That(end.Choice.English, Does.Contain(script.Text("official" + answer).English));
            Assert.That(End(Begin(Chapter.Scribe), answer).Choice, Is.Null);
        }

        [Test]
        public void EveryLineOfAnEndingIsFilledIn()
        {
            foreach (Chapter chapter in Enum.GetValues(typeof(Chapter)))
            {
                if (chapter is Chapter.Title or Chapter.Stone)
                    continue;
                // A word is written down once in a game, so every chapter gets its own.
                SetUp();
                var start = Begin(chapter);
                for (int i = 0; book.Next(chapter) is { } next; i++)
                    book.Step(next.Id, next.Id == "market" ? "market" : next.Id == "place" ? "temple" : "step" + i);
                book.Note(script.Text("questSack"), log.Events.Count);
                log.Taught("meryt", "water");
                log.Passed("meryt", "amennakht", "water");
                log.Read("amennakht", "water");
                book.Finish(chapter, false);
                var end = End(start);
                Assert.That(end.HasPiece, Is.True);
                Assert.That(end.Lines, Has.Count.InRange(chapter == Chapter.WeAreHungry ? 0 : 2, ChapterSummary.MaxLines), chapter.ToString());
                foreach (var line in end.Lines)
                {
                    Assert.That(line.English + line.Arabic, Does.Not.Contain("{"));
                    Assert.That(line.Arabic, Does.Match("[\u0600-\u06FF]"));
                }
            }
        }

        // ---------------------------------------------------------------- Trailers

        [Test]
        public void EveryChapterAfterTheFirstHasATrailer()
        {
            foreach (Chapter chapter in Enum.GetValues(typeof(Chapter)))
                Assert.That(script.Trailers.ContainsKey(chapter), Is.EqualTo(chapter > Chapter.Arrival), chapter.ToString());
            foreach (var trailer in script.Trailers.Values)
            {
                Assert.That(trailer.Shots, Has.Count.InRange(3, 4));
                Assert.That(trailer.Seconds, Is.InRange(10, 15));
                Assert.That(trailer.Shots.All(shot => shot.Line.English.Length <= 48), Is.True, "one short line each");
            }
        }

        [Test]
        public void ATrailerNeverTellsWhoStrikesTheAnswerOrTheEnding()
        {
            var secrets = new List<string> { "strike", "stop work", "official", "truth", "lie", "names", "silence", "museum", "temple" };
            secrets.AddRange(new[] { "Meryt", "Amennakht", "gardener", "carrier", "tomb" });
            var arabic = new[] { "إضراب", "مضرب", "المسؤول", "الحقيقة", "ميريت", "أمون", "المتحف", "المعبد" };
            foreach (var shot in script.Trailers.Values.SelectMany(trailer => trailer.Shots))
            {
                foreach (string secret in secrets)
                    Assert.That(shot.Line.English.ToLowerInvariant().Split(' ', '.', ',', '?'), Does.Not.Contain(secret.ToLowerInvariant()), shot.Line.English);
                foreach (string secret in arabic)
                    Assert.That(shot.Line.Arabic, Does.Not.Contain(secret));
            }
        }
    }
}
