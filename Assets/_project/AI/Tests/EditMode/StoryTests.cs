using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class StoryTests
    {
        private List<Concept> concepts;
        private StoryScript script;
        private StoryWriter writer;

        [SetUp]
        public void SetUp()
        {
            concepts = Concept.ParseFile(TestData.Read("concepts.json"));
            script = StoryScript.Parse(TestData.Read("story.json"));
            writer = new StoryWriter(script, concepts);
        }

        [Test]
        public void ChaptersAdvanceOnlyOnTheirOwnCondition()
        {
            var ends = new Func<StoryFacts, StoryFacts>[]
            {
                facts => { facts.HasBegun = true; return facts; },
                facts => { facts.ReachedMeryt = true; return facts; },
                facts => { facts.WaterBelief = 0.6; return facts; },
                facts => { facts.AmennakhtLearnedWater = true; return facts; },
                facts => { facts.AnsweredRight = true; return facts; },
                facts => { facts.MerytKnowsHungry = facts.MerytKnowsMany = true; return facts; },
                facts => { facts.IsStrike = facts.NobodyElseJoins = facts.LastJoinerArrived = true; return facts; }
            };
            for (int chapter = 0; chapter < ends.Length; chapter++)
            {
                var story = new StoryProgress(0.6);
                for (int done = 0; done < chapter; done++)
                    Assert.That(story.Advance(ends[done](default)), Is.True);
                Assert.That((int)story.Now, Is.EqualTo(chapter));
                var others = ends.Where((_, i) => i != chapter).Aggregate(default(StoryFacts), (facts, end) => end(facts));
                Assert.That(story.Advance(others), Is.False, $"{story.Now} ended on another chapter's condition");
                Assert.That(story.Advance(ends[chapter](default)), Is.True, story.Now.ToString());
                Assert.That((int)story.Now, Is.EqualTo(chapter + 1));
            }
        }

        [Test]
        public void HalfAConditionIsNotEnough()
        {
            var story = new StoryProgress(0.6);
            story.Advance(new StoryFacts { HasBegun = true });
            story.Advance(new StoryFacts { ReachedMeryt = true });
            Assert.That(story.Advance(new StoryFacts { WaterBelief = 0.59 }), Is.False);
            story.Advance(new StoryFacts { WaterBelief = 0.6 });
            story.Advance(new StoryFacts { AmennakhtLearnedWater = true });
            story.Advance(new StoryFacts { AnsweredRight = true });
            Assert.That(story.Advance(new StoryFacts { MerytKnowsHungry = true }), Is.False);
            story.Advance(new StoryFacts { MerytKnowsHungry = true, MerytKnowsMany = true });
            Assert.That(story.Advance(new StoryFacts { IsStrike = true, NobodyElseJoins = true }), Is.False);
            Assert.That(story.Advance(new StoryFacts { NobodyElseJoins = true, LastJoinerArrived = true }), Is.False);
            story.Advance(new StoryFacts { IsStrike = true, NobodyElseJoins = true, LastJoinerArrived = true });
            Assert.That(story.Now, Is.EqualTo(Chapter.Stone));
            Assert.That(story.Advance(new StoryFacts { HasBegun = true }), Is.False, "nothing comes after the stone");
        }

        [Test]
        public void TheVillageStrikesByItselfInAFewClicks([Range(1, 20)] int seed)
        {
            var game = Play(seed);
            Assert.That(game.Village.Joined, Is.EqualTo(5));
            Assert.That(game.Clicks, Is.LessThanOrEqualTo(6), "clicks on \"Let a day pass\"");
            Assert.That(game.Questions, Has.Count.InRange(1, 3));
        }

        [Test]
        public void TheLogHoldsOnlyWhatHappened([Range(1, 20)] int seed)
        {
            var game = Play(seed);
            foreach (var item in game.Log.Events.Where(item => item.Kind == StoryEventKind.Choice))
                Assert.That(game.Truth, Does.Contain($"{item.Day} {item.Who} {item.Action} {item.Target} {item.Reason}"));
            foreach (var item in game.Log.Events.Where(item => item.Kind == StoryEventKind.Joined))
                Assert.That(game.Village.Find(item.Who).JoinedOn + 1, Is.EqualTo(item.Day));
            Assert.That(game.Log.Events.Count(item => item.Kind == StoryEventKind.Joined), Is.EqualTo(5));
        }

        [Test]
        public void FalseLinesAreReallyFalse([Range(1, 20)] int seed)
        {
            foreach (var question in Play(seed).Questions)
            {
                Assert.That(question.Item1.Choices, Has.Count.EqualTo(JournalQuestion.Lines));
                Assert.That(question.Item1.Choices.Select(line => writer.Line(line).English).Distinct().Count(), Is.EqualTo(3));
                foreach (var line in question.Item1.Choices)
                {
                    bool happened = question.Item2.Any(truth => truth.StartsWith($"{line.Day} {line.Who} {line.Action} {line.Target} "));
                    Assert.That(happened, Is.EqualTo(line == question.Item1.True), writer.Line(line).English);
                    Assert.That(line.Who, Is.EqualTo(question.Item1.Villager));
                }
            }
        }

        [Test]
        public void TheStoneHasAtMostSixTrueLines([Range(1, 20)] int seed)
        {
            var game = Play(seed);
            var record = writer.Record(game.Log);
            Assert.That(record, Has.Count.InRange(3, StoryWriter.MaxStoneLines));
            Assert.That(record, Is.Unique);
            Assert.That(record.All(line => game.Log.Events.Contains(line) && !line.IsSkipped), Is.True);
            foreach (var question in game.Questions)
                Assert.That(record, Does.Contain(question.Item1.True), "what the player recorded is on the stone");
            Assert.That(record.Any(line => line.Kind == StoryEventKind.Strike && line.Count == 5), Is.True);
            foreach (var line in record.Select(writer.Entry))
            {
                Assert.That(line.English + line.Arabic, Does.Not.Contain("{"));
                Assert.That(line.English.Length, Is.LessThan(100), line.English);
            }
        }

        [Test]
        public void TheSameSeedGivesTheSameRecord()
        {
            string Record(int seed) => string.Join("\n", writer.Record(Play(seed).Log).Select(line => writer.Entry(line).English));
            Assert.That(Record(3), Is.EqualTo(Record(3)));
            TestContext.WriteLine(Record(1));
        }

        [Test]
        public void SkippedStepsAreNotInTheRecord()
        {
            var log = new StoryLog { IsSkipping = true };
            log.Taught("meryt", "water");
            log.Passed("meryt", "amennakht", "water");
            log.IsSkipping = false;
            log.Read("amennakht", "water");
            log.Taught("meryt", "water");
            Assert.That(log.HasSkipped, Is.True);
            Assert.That(writer.Record(log).Single().Kind, Is.EqualTo(StoryEventKind.Read));
            Assert.That(StoryWriter.Words(log), Is.EqualTo(new[] { "water" }), "the player did read this one");
            Assert.That(writer.Record(new StoryLog()), Is.Empty);
        }

        [Test]
        public void ALieAndSilenceLeaveNothingOfTheStrikeOnTheStone()
        {
            var log = new StoryLog();
            foreach (string word in new[] { "water", "hungry", "many" })
            {
                log.Taught("meryt", word);
                log.Read("amennakht", word);
            }
            Assert.That(StoryWriter.StoneWords(log, Answer.Silence), Is.Empty);
            Assert.That(StoryWriter.StoneWords(log, Answer.Lie), Is.EqualTo(new[] { "water" }));
            Assert.That(writer.Record(log, Answer.Lie).All(item => item.Concept == "water"), Is.True);
            foreach (var ending in new Answer?[] { null, Answer.Names, Answer.Truth })
                Assert.That(StoryWriter.StoneWords(log, ending), Is.EqualTo(StoryWriter.Words(log)));
        }

        [Test]
        public void OnlyRealEventsCanBeRecorded() =>
            Assert.Throws<ArgumentException>(() => new StoryLog().Confirm(new StoryEvent { Kind = StoryEventKind.Joined, Who = "meryt" }));

        [Test]
        public void EveryReasonOfTheSimulationHasWords()
        {
            for (int seed = 1; seed <= 20; seed++)
                foreach (var item in Play(seed).Log.Events.Where(item => item.Kind == StoryEventKind.Choice))
                    Assert.That(writer.Reason(item.Reason), Is.Not.Null, item.Reason);
        }

        [Test]
        public void EveryLineIsInBothLanguages()
        {
            foreach (var chapter in script.Chapters)
            foreach (var text in chapter.Goals.Values.Concat(chapter.Hints.Values).Concat(chapter.Cards).Append(chapter.Title))
            {
                Assert.That(Regex.IsMatch(text.Arabic, "[\u0621-\u064A]"), text.English);
                Assert.That(Regex.IsMatch(text.English, "[\u0621-\u064A]"), Is.False, text.English);
                Assert.That(text.English, Has.No.Member('\u2014'));
            }
        }

        [Test]
        public void OnlyWhatThePlayerReadCountsAsRead()
        {
            var log = new StoryLog();
            foreach (string word in new[] { "water", "hungry", "many" })
                log.Taught("meryt", word);
            Assert.That(StoryWriter.ReadWords(log), Is.Empty);
            log.Read("amennakht", "water");
            log.Read("amennakht", "water");
            log.Read("amennakht", "many");
            log.IsSkipping = true;
            log.Read("amennakht", "hungry");
            Assert.That(StoryWriter.ReadWords(log), Is.EqualTo(new[] { "water", "many" }));
            Assert.That(TestData.Tuning.Features.RealSigns, Is.True);
        }

        [Test]
        public void TheEndingKeepsToTheHistory()
        {
            string all = TestData.Read("story.json");
            Assert.That(script.Text("realRecord").English, Does.Contain("Cat. 1880").And.Contain("Turin"));
            Assert.That(script.Text("realStone").English, Does.Contain("196 BCE").And.Contain("1799").And.Contain("1822"));
            Assert.That(Regex.Matches(all, "Rosetta").Count, Is.EqualTo(1), "the player's stone is never called that");
            Assert.That(Regex.Matches(all, "These conversations are imagined").Count, Is.EqualTo(1));
            Assert.That(all, Does.Not.Contain("no food").IgnoreCase);
        }

        [Test]
        public void TheMetersFollowTheVillage()
        {
            var game = NewVillage(1);
            double granary = game.Granary, maat = game.Maat;
            Assert.That(granary, Is.InRange(0.4, 1));
            Assert.That(maat, Is.InRange(0.8, 1));
            for (int day = 0; day < 10; day++)
                game.NextDay(false);
            Assert.That(game.Granary, Is.LessThan(0.05));
            Assert.That(game.Maat, Is.InRange(0, 0.2));
            game.Reset();
            Assert.That(game.Granary, Is.EqualTo(granary));
        }

        // The same steps as in chapter 6 of the game. Only Meryt has been taught the two words.
        private sealed class Game
        {
            public VillageSociety Village;
            public StoryLog Log;
            public int Clicks;
            public readonly HashSet<string> Truth = new HashSet<string>();
            public readonly List<(JournalQuestion, HashSet<string>)> Questions = new List<(JournalQuestion, HashSet<string>)>();
        }

        private VillageSociety NewVillage(int seed)
        {
            var tuning = Tuning.Parse(Regex.Replace(TestData.Read("tuning.json"), "(\"society\": \\{\\s*\"seed\": )1,", "${1}" + seed + ","));
            Assert.That(tuning.Society.Seed, Is.EqualTo(seed));
            var brains = VillagerProfile.ParseFile(TestData.Read("villagers.json")).Where(profile => profile.Society != null)
                .Select(profile => new VillagerBrain(tuning, profile, concepts)).ToList();
            foreach (var (sign, word) in new[] { ("g_wave", "water"), ("g_figure", "hungry"), ("g_three_bars", "many") })
                for (int lesson = 0; lesson < 2; lesson++)
                    brains.First(brain => brain.Profile.Id == "meryt").Lexicon.Teach(sign, word);
            return new VillageSociety(tuning, brains);
        }

        private Game Play(int seed)
        {
            var game = new Game { Village = NewVillage(seed), Log = new StoryLog() };
            game.Log.Taught("meryt", "water");
            game.Log.Passed("meryt", "amennakht", "water");
            game.Log.Read("amennakht", "water");
            game.Log.Taught("meryt", "hungry");
            game.Log.Taught("meryt", "many");
            var diary = new StoryDays(game.Village, game.Log);
            var random = new Random(seed);
            while (!diary.IsOver && game.Clicks < 30)
            {
                game.Clicks++;
                do
                {
                    diary.NextDay();
                    foreach (var agent in game.Village.Agents)
                        game.Truth.Add($"{game.Village.Day + 1} {agent.Id} {agent.Chosen.Action} {agent.Chosen.Target} {agent.Chosen.Reason}");
                } while (!diary.ShouldStop);
                if (diary.ShouldAsk)
                {
                    var question = diary.Ask(random);
                    game.Questions.Add((question, new HashSet<string>(game.Truth)));
                    game.Log.Confirm(question.True);
                }
            }
            return game;
        }
    }
}
