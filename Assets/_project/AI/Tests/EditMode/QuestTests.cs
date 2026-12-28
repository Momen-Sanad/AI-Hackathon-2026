using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class QuestTests
    {
        private StoryScript script;
        private QuestBook book;
        private static readonly Chapter[] Chapters = Enum.GetValues(typeof(Chapter)).Cast<Chapter>().Where(chapter => chapter != Chapter.Title).ToArray();

        [SetUp]
        public void SetUp()
        {
            script = StoryScript.Parse(TestData.Read("story.json"));
            book = new QuestBook(script.Quests);
        }

        private static StoryFacts Everything => new()
        {
            HasBegun = true, ReachedMeryt = true, WaterBelief = 1, AmennakhtLearnedWater = true, AnsweredRight = true,
            MerytKnowsHungry = true, MerytKnowsMany = true, IsStrike = true, NobodyElseJoins = true, LastJoinerArrived = true
        };

        /// <summary>Does what is next again and again, as a player does.</summary>
        private void Play(Chapter chapter)
        {
            for (int i = 0; book.Next(chapter) is { } next; i++)
            {
                Assert.That(i, Is.LessThan(50), $"{chapter} never ends");
                Assert.That(book.Step(next.Id, "step " + i), Is.True);
            }
        }

        [Test]
        public void EveryChapterHasQuestsAndCanBeFinished()
        {
            foreach (var chapter in Chapters)
            {
                Assert.That(book.Of(chapter), Has.Count.InRange(1, 5), $"the list has room for five in {chapter}");
                Assert.That(book.IsDone(chapter), Is.False);
                Play(chapter);
                Assert.That(book.IsDone(chapter), Is.True, chapter.ToString());
                book.Finish(chapter, false);
            }
            Assert.That(book.Pieces, Is.EqualTo(QuestBook.AllPieces));
        }

        [Test]
        public void AChapterEndsOnlyWhenItsQuestsAreDone()
        {
            var story = new StoryProgress(0.6, book);
            Assert.That(story.Advance(Everything), Is.True, "the title has no quests");
            foreach (var chapter in Chapters.Where(chapter => chapter != Chapter.Stone))
            {
                Assert.That(story.Now, Is.EqualTo(chapter));
                foreach (var quest in book.Of(chapter))
                {
                    Assert.That(story.Advance(Everything), Is.False, $"{chapter} ended before {quest.Id}");
                    for (int i = 0; i < quest.Steps; i++)
                        Assert.That(book.Step(quest.Id, "step " + i), Is.True, quest.Id);
                }
                Assert.That(story.Advance(default), Is.False, "the old condition still counts");
                Assert.That(story.Advance(Everything), Is.True);
            }
        }

        [Test]
        public void ScenesComeAfterTheRest()
        {
            var story = new StoryProgress(0.6, book);
            while (story.Now != Chapter.Scribe)
            {
                Play(story.Now);
                story.Advance(Everything);
            }
            book.Complete("lesson");
            Assert.That(story.IsMainDone(Everything), Is.True);
            Assert.That(story.IsDone(Everything), Is.False, "the papyrus is still to come");
            book.Complete("papyrus");
            Assert.That(story.IsDone(Everything), Is.True);
        }

        [Test]
        public void WhatComesFirstComesFirst()
        {
            Assert.That(book.Complete("meryt"), Is.False, "Meryt waits until the village was seen");
            Assert.That(book.Next(Chapter.Arrival).Id, Is.EqualTo("market"));
            book.Complete("place");
            Assert.That(book.Next(Chapter.Arrival).Id, Is.EqualTo("market"), "the other place may come first");
            book.Complete("market");
            Assert.That(book.Next(Chapter.Arrival).Id, Is.EqualTo("meryt"));
            Assert.That(book.Complete("meryt"), Is.True);
            Assert.That(book.Complete("meryt"), Is.False, "nothing is done twice");
        }

        [Test]
        public void TheSamePersonCountsOnce()
        {
            Assert.That(book.Step("askGrain", "farmer"), Is.True);
            Assert.That(book.Step("askGrain", "farmer"), Is.False);
            Assert.That(book.StepsOf("askGrain"), Is.EqualTo(1));
            Assert.That(book.StateOf("askGrain"), Is.EqualTo(QuestState.Open));
            Assert.That(book.Step("askGrain", "baker"), Is.True);
            Assert.That(book.StateOf("askGrain"), Is.EqualTo(QuestState.Done));
        }

        [Test]
        public void SkippedIsNeverDoneAndNeverBlocks()
        {
            var story = new StoryProgress(0.6, book);
            story.Advance(Everything);
            foreach (var chapter in Chapters.Where(chapter => chapter != Chapter.Stone))
            {
                book.Skip(chapter);
                Assert.That(story.IsMainDone(Everything), Is.True, chapter.ToString());
                book.Finish(chapter, true);
                Assert.That(book.Of(chapter).Select(quest => book.StateOf(quest.Id)), Is.All.EqualTo(QuestState.Skipped));
                Assert.That(story.Advance(Everything), Is.True, chapter.ToString());
            }
            Assert.That(book.Pieces, Is.Zero, "a skipped chapter gives no piece");
        }

        [Test]
        public void DoneStaysDoneWhenTheRestIsSkipped()
        {
            book.Complete("market");
            book.Skip(Chapter.Arrival);
            Assert.That(book.StateOf("market"), Is.EqualTo(QuestState.Done));
            Assert.That(book.StateOf("place"), Is.EqualTo(QuestState.Skipped));
            book.Finish(Chapter.Arrival, false);
            Assert.That(book.HasPiece(Chapter.Arrival), Is.False);
        }

        [Test]
        public void WhatTheGameDoesNotHaveIsLeftOut()
        {
            book.LeaveOut("papyrus");
            Assert.That(book.Of(Chapter.Scribe).Select(quest => quest.Id), Is.EqualTo(new[] { "lesson" }));
            book.Complete("lesson");
            Assert.That(book.IsDone(Chapter.Scribe), Is.True);
            book.Finish(Chapter.Scribe, false);
            Assert.That(book.HasPiece(Chapter.Scribe), Is.True, "nobody loses a piece because of a missing file");
        }

        [Test]
        public void NotesRememberTheirPlaceAndReachNoScribe()
        {
            var log = new StoryLog();
            book.Note(script.Text("questWater"), log.Events.Count);
            Assert.That(book.Notes.Single().Events, Is.Zero);
            Assert.That(log.Events, Is.Empty);
        }

        [Test]
        public void MistakesInTheListAreFound()
        {
            string Quest(string id, string chapter, string after) =>
                $"{{\"chapter\":\"{chapter}\",\"id\":\"{id}\",\"english\":\"a\",\"arabic\":\"ا\",\"after\":[{after}]}}";
            string All(string extra) => "[" + string.Join(",", Chapters.Select(chapter => Quest("q" + chapter, chapter.ToString(), "")).Append(extra)) + "]";
            Assert.DoesNotThrow(() => QuestText.ParseAll(JsonValue.Parse(All(Quest("x", "Scribe", "\"qScribe\"")))));
            foreach (string wrong in new[] { Quest("qScribe", "Scribe", ""), Quest("x", "Scribe", "\"x\""), Quest("x", "Scribe", "\"qStone\""), Quest("x", "Nowhere", "") })
                Assert.Throws<AIDataException>(() => QuestText.ParseAll(JsonValue.Parse(All(wrong))), wrong);
        }

        [Test]
        public void WhoNeedsAHandIsTheirOwnLearnedWishAndChangesNothing([Range(1, 5)] int seed)
        {
            LifeSimulation Village() => new(LifeScript.Parse(TestData.Read("life.json")), seed);
            var life = Village();
            var learned = LearnedLife.Parse(TestData.Read("learned_life.json"));
            life.Step(20);
            var hand = learned.NeedsAHand(life, _ => true);
            Assert.That(hand.HasValue, Is.True);
            Assert.That(hand.Value.person.Profile.Lives, Is.True, "one of the nine");
            Assert.That(hand.Value.wants, Is.EqualTo(Doing.Rest).Or.EqualTo(Doing.Fetch).Or.EqualTo(Doing.Pray));
            Assert.That(learned.NeedsAHand(life, person => person != hand.Value.person).Value.person, Is.Not.EqualTo(hand.Value.person));
            Assert.That(learned.NeedsAHand(life, _ => false).HasValue, Is.False);
            var other = Village();
            other.Step(20);
            life.Step(20);
            other.Step(20);
            Assert.That(life.People.Select(person => (person.Hunger, person.Doing)), Is.EqualTo(other.People.Select(person => (person.Hunger, person.Doing))), "asking changes nobody's life");
        }

        [Test]
        public void CarryingASackIsRememberedButFeedsNobody()
        {
            var life = new LifeSimulation(LifeScript.Parse(TestData.Read("life.json")), 1);
            var trader = life["trader"];
            var before = (trader.Hunger, trader.Goods, trader.Purse, trust: trader.TrustInPlayer);
            life.CarriedByPlayer(trader);
            Assert.That((trader.Hunger, trader.Goods, trader.Purse), Is.EqualTo((before.Hunger, before.Goods, before.Purse)));
            Assert.That(trader.TrustInPlayer, Is.GreaterThan(before.trust));
        }

        [Test]
        public void ExpandedMapAndRegionalPrerequisites()
        {
            var map = script.Map;
            Assert.That(map.Contains(-104.4, -115.32) && map.Contains(106.2, 115.32), Is.True);
            Assert.That(map.Contains(135, 0), Is.True);
            foreach (var place in map.Landmarks)
            {
                Assert.That(map.West + map.Across(place.X) * map.Width, Is.EqualTo(place.X).Within(0.001));
                Assert.That(map.South + map.Up(place.Z) * map.Height, Is.EqualTo(place.Z).Within(0.001));
            }
            Assert.That(map["field"].X, Is.EqualTo(80));
            Assert.That(map["house_of_life"].X, Is.LessThan(0));
            Assert.That(map["grand_library"].X, Is.GreaterThan(0));
            Assert.That(book.Complete("teachHungry"), Is.False);
            Assert.That(book.Complete("days"), Is.False);
            Assert.That(book.Step("askGrain", "docks"), Is.True);
            Assert.That(book.Complete("teachMany"), Is.False);
            Assert.That(book.Step("askGrain", "field"), Is.True);
            Assert.That(book.Complete("teachHungry"), Is.True);
            Assert.That(book.Step("households", "baker"), Is.True);
            Assert.That(book.Complete("days"), Is.False);
            Assert.That(book.Step("households", "potter"), Is.True);
            Assert.That(book.Complete("days"), Is.True);
        }

        [Test]
        public void EveryGoalOfAQuestHasBothLanguages()
        {
            foreach (var (chapter, goal) in new[]
                { (Chapter.Arrival, "market"), (Chapter.Arrival, "place"), (Chapter.FirstWord, "ask"), (Chapter.WordTravels, "sack"),
                    (Chapter.WordTravels, "store"), (Chapter.EmptyBowl, "grain"), (Chapter.WeAreHungry, "mind") })
                foreach (var text in new[] { script[chapter].Goals[goal], script[chapter].Hints[goal] })
                {
                    Assert.That(text.English, Is.Not.Empty);
                    Assert.That(text.Arabic, Does.Match("[\u0600-\u06FF]"));
                }
        }
    }
}
