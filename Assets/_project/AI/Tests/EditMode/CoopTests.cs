using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Game = Thoth.AI.Tests.SaveTests.Game;

namespace Thoth.AI.Tests
{
    public sealed class CoopTests
    {
        private List<Concept> concepts;

        [SetUp]
        public void SetUp() => concepts = Concept.ParseFile(TestData.Read("concepts.json"));

        private static readonly Point[][] Zigzag = { new[] { new Point(0, 0), new Point(31.25, 80), new Point(60, 3), new Point(90, 85.5), new Point(120, 0) },
            new[] { new Point(10, 100), new Point(110, 100) } };

        private static QuestBook Quests() => new QuestBook(StoryScript.Parse(TestData.Read("story.json")).Quests);

        private Game New(bool hasDays = false)
        {
            var game = new Game(concepts, hasDays);
            game.Parts.Quests = Quests();
            return game;
        }

        /// <summary>The guest's game, in which a new sign was taught to Meryt.</summary>
        private (Game game, string sign) Guest()
        {
            var guest = New();
            guest.Parts.Recognizer.InventedPrefix = "q_";
            guest.Teach("water", Zigzag);
            return (guest, guest.Brain("meryt").Lexicon.KnownGlyphs.Single());
        }

        private static CoopDid Lesson(Game guest, string sign) => CoopDid.Parse(JsonValue.Parse(new CoopDid
        {
            N = 7, Kind = CoopDid.Taught, Who = "meryt", Concept = "water", Sign = sign, Drawing = Zigzag,
            Mind = CoopDid.MindOf(guest.Teacher("meryt"))
        }.Write()));

        private static Game Load(Game fresh, string text)
        {
            StorySave.Parse(text).Restore(fresh.Parts);
            return fresh;
        }

        [Test]
        public void TheGuestsNewSignsHaveTheirOwnIds()
        {
            var (_, sign) = Guest();
            Assert.That(sign, Is.EqualTo("q_001"));
        }

        [Test]
        public void ASignIsAdoptedOnce()
        {
            var recognizer = New().Parts.Recognizer;
            int before = recognizer.GlyphIds.Count;
            Assert.That(recognizer.Adopt("q_001", Zigzag), Is.True);
            Assert.That(recognizer.Adopt("q_001", Zigzag), Is.False);
            Assert.That(recognizer.Adopt(recognizer.GlyphIds.First(), Zigzag), Is.False, "a sign from the templates");
            Assert.That(recognizer.Adopt("q_002", new[] { new Point[0] }), Is.False, "no ink");
            Assert.That(recognizer.GlyphIds.Count, Is.EqualTo(before + 1));
        }

        /// <summary>Without <see cref="PDollarRecognizer.Adopt"/> this save could not be loaded any more.</summary>
        [Test]
        public void ASaveKeepsTheFriendsSignAfterItWasLearned()
        {
            var (guest, sign) = Guest();
            var host = New();
            var did = Lesson(guest, sign);
            Assert.That(host.Parts.Recognizer.Adopt(did.Sign, did.Drawing), Is.True);
            did.ApplyMind(host.Teacher("meryt"));
            host.Parts.Recognizer.Learn(sign, Zigzag);

            string text = host.Text();
            var after = Load(New(), text);
            Assert.That(after.Parts.Recognizer.GlyphIds, Does.Contain(sign));
            Assert.That(after.Parts.Recognizer.Recognize(Zigzag)[0].GlyphId, Is.EqualTo(sign));
            Assert.That(after.Brain("meryt").Lexicon.Probability(sign, "water"),
                Is.EqualTo(guest.Brain("meryt").Lexicon.Probability(sign, "water")).Within(1e-12));
            Assert.That(after.Teacher("meryt").Player.OwnSigns.Keys, Does.Contain(sign));
            Assert.That(after.Text(), Is.EqualTo(text), "and saving again changes nothing");
        }

        [Test]
        public void AMindReplacesTheVillagersMind()
        {
            var (guest, sign) = Guest();
            var host = New();
            host.Brain("meryt").Lexicon.Teach("p_001", "bread");
            Lesson(guest, sign).ApplyMind(host.Teacher("meryt"));
            Assert.That(host.Brain("meryt").Lexicon.KnownGlyphs, Is.EqualTo(new[] { sign }));
            Assert.That(CoopDid.MindOf(host.Teacher("meryt")), Is.EqualTo(CoopDid.MindOf(guest.Teacher("meryt"))));
        }

        [Test]
        public void ADamagedMindChangesNothing()
        {
            var (guest, _) = Guest();
            var host = New();
            host.Brain("meryt").Lexicon.Teach("p_001", "bread");
            string before = CoopDid.MindOf(host.Teacher("meryt"));
            string mind = CoopDid.MindOf(guest.Teacher("meryt"));
            var damaged = new[] { mind.Replace("\"strategies\":[", "\"strategies\":[1,"),
                mind.Replace("\"water\":", "\"beer_of_another_game\":") };
            foreach (string text in damaged)
            {
                Assert.That(text, Is.Not.EqualTo(mind));
                Assert.That(() => new CoopDid { Mind = text }.ApplyMind(host.Teacher("meryt")), Throws.TypeOf<AIDataException>());
                Assert.That(CoopDid.MindOf(host.Teacher("meryt")), Is.EqualTo(before));
            }
        }

        [Test]
        public void AMindFitsIntoAMessageAlsoAfterManyLongDrawings()
        {
            var game = New();
            var scribble = new[] { Enumerable.Range(0, 1500).Select(i => new Point(i * 0.173, 40 * System.Math.Sin(i * 0.02))).ToArray() };
            for (int i = 1; i <= 8; i++)
                game.Teacher("meryt").SawSign("q_00" + i, "water", scribble);
            Assert.That(CoopDid.MindOf(game.Teacher("meryt")).Length, Is.LessThan(64 * 1024));
        }

        [Test]
        public void ADidKeepsItsFieldsAndBeginsWithItsKind()
        {
            var step = new CoopDid { N = 10, Kind = CoopDid.Quest, QuestId = "carryGrain", Step = "lift" };
            Assert.That(step.Write(), Does.StartWith("{\"t\":\"did\","));
            var read = CoopDid.Parse(JsonValue.Parse(step.Write()));
            Assert.That((read.N, read.Kind, read.QuestId, read.Step), Is.EqualTo((10, "quest", "carryGrain", "lift")));
            Assert.That(read.HasMind, Is.False);
            var whole = CoopDid.Parse(JsonValue.Parse(new CoopDid { N = 1, Kind = CoopDid.Quest, QuestId = "carryGrain" }.Write()));
            Assert.That(whole.Step, Is.Null);
        }

        [Test]
        public void TheGuestsJournalLineIsRecordedInTheHostsLog()
        {
            var host = New();
            host.Parts.Log.Passed("meryt", "amennakht", "water");
            var guest = New();
            guest.Parts.Log.Passed("meryt", "amennakht", "water");
            var did = CoopDid.Parse(JsonValue.Parse(new CoopDid { N = 1, Kind = CoopDid.Journal, Line = guest.Parts.Log.Events[0] }.Write()));
            Assert.That(did.ConfirmIn(host.Parts.Log), Is.True);
            Assert.That(host.Parts.Log.Events[0].IsConfirmed, Is.True);
            Assert.That(did.ConfirmIn(New().Parts.Log), Is.False, "nothing like it happened there");
        }

        [Test]
        public void ASyncedLogKeepsItsEvents()
        {
            var host = New();
            host.Parts.Log.Taught("meryt", "bread");
            host.Parts.Log.Passed("meryt", "amennakht", "water");
            var guest = New();
            guest.Parts.Log.Passed("meryt", "amennakht", "water");
            var kept = guest.Parts.Log.Events[0];
            host.Parts.Log.Confirm(host.Parts.Log.Events[1]);
            var message = new CoopWorld();
            message.Take(new StoryParts { Log = host.Parts.Log });
            CoopWorld.Parse(JsonValue.Parse(message.Write())).Apply(new StoryParts { Log = guest.Parts.Log });
            Assert.That(guest.Parts.Log.Events.Count, Is.EqualTo(2));
            Assert.That(guest.Parts.Log.Events[1], Is.SameAs(kept));
            Assert.That(kept.IsConfirmed, Is.True);
            Assert.That(() => guest.Parts.Log.Sync(JsonValue.Parse("[{\"kind\":\"Taught\"}]")), Throws.TypeOf<AIDataException>());
            Assert.That(guest.Parts.Log.Events.Count, Is.EqualTo(2), "a damaged log changes nothing");
        }

        [Test]
        public void TheFriendsQuestStepsCount()
        {
            var book = Quests();
            var first = book.Next(Chapter.Arrival);
            Assert.That(book.Accept("no such quest", "a"), Is.False);
            for (int i = 0; i < first.Steps; i++)
                Assert.That(book.Accept(first.Id, "step " + i), Is.True);
            Assert.That(book.StateOf(first.Id), Is.EqualTo(QuestState.Done));
            Assert.That(book.Accept(first.Id, "again"), Is.False);
            var next = book.Next(Chapter.FirstWord);
            Assert.That(book.Accept(next.Id, null), Is.True, "the whole quest");
            Assert.That(book.StateOf(next.Id), Is.EqualTo(QuestState.Done));
        }

        /// <summary>The host's village after some days of the strike, with an open question of the journal.</summary>
        private Game Striking()
        {
            var host = New(true);
            host.Teach("water", Zigzag);
            host.Parts.Quests.Finish(Chapter.Arrival, false);
            do
                host.Click(false);
            while (host.Parts.Question == null);
            return host;
        }

        private static string Living(Game game)
        {
            var world = new CoopWorld();
            world.Take(game.Parts);
            return world.Write();
        }

        [Test]
        public void OnlyWhatChangedGoesAgain()
        {
            var host = Striking();
            var sent = new Dictionary<string, string>();
            var world = new CoopWorld { Ack = 1 };
            world.Take(host.Parts);
            Assert.That(world.Write(sent), Is.EqualTo(world.Write()), "the first time everything");
            Assert.That(world.Write(sent), Is.Null);
            world.Ack = 2;
            Assert.That(world.Write(sent), Is.EqualTo("{\"t\":\"world\",\"ack\":2}"));
            host.Parts.Log.Taught("meryt", "bread");
            world.Take(host.Parts);
            var changed = JsonValue.Parse(world.Write(sent));
            Assert.That(changed.Find("log"), Is.Not.Null);
            Assert.That(changed.Find("village") ?? changed.Find("teachers"), Is.Null);
        }

        [Test]
        public void ALargeVillageGoesInPartsThatTheGuestJoins()
        {
            var host = Striking();
            var world = new CoopWorld { Ack = 1, Signs = new Dictionary<string, IReadOnlyList<IReadOnlyList<Point>>> { ["p_001"] = Zigzag } };
            world.Take(host.Parts);
            var sent = new Dictionary<string, string>();
            CoopWorld joined = null;
            int messages = 0;
            for (string text; (text = world.Write(sent, 1)) != null; messages++)
            {
                var next = CoopWorld.Parse(JsonValue.Parse(text));
                if (joined == null)
                    joined = next;
                else
                    joined.Merge(next);
            }
            Assert.That(messages, Is.GreaterThan(3));
            var guest = New(true);
            guest.Parts.Recognizer.Adopt("p_001", Zigzag);
            joined.Apply(guest.Parts);
            Assert.That(joined.Signs.Keys, Is.EqualTo(new[] { "p_001" }));
            Assert.That(Living(guest), Is.EqualTo(Living(host)));
        }

        [Test]
        public void TheGuestsVillageBecomesTheHosts()
        {
            var host = Striking();
            var guest = New();
            var sent = new CoopWorld
            {
                Ack = 3, Chapter = Chapter.WeAreHungry, Done = Chapter.EmptyBowl, More = false, Late = true, Passing = false,
                Answer = Answer.Truth, Variants = new[] { "v_001" },
                Signs = new Dictionary<string, IReadOnlyList<IReadOnlyList<Point>>> { ["p_001"] = Zigzag },
                Book = new[] { new CoopPage { Concept = "water", Drawing = Zigzag }, new CoopPage { Concept = "sun", IsReal = true } }
            };
            sent.Take(host.Parts);
            string text = sent.Write();
            Assert.That(text, Does.StartWith("{\"t\":\"world\",\"ack\":3,"));

            var got = CoopWorld.Parse(JsonValue.Parse(text));
            Assert.That((got.Ack, got.Chapter, got.Done, got.More, got.Late, got.Passing, got.Answer),
                Is.EqualTo((3, (Chapter?)Chapter.WeAreHungry, (Chapter?)Chapter.EmptyBowl, (bool?)false, (bool?)true, (bool?)false, (Answer?)Answer.Truth)));
            Assert.That(got.Variants, Is.EqualTo(new[] { "v_001" }));
            Assert.That(got.Book.Select(page => (page.Concept, page.IsReal, page.Drawing == null)),
                Is.EqualTo(new[] { ("water", false, false), ("sun", true, true) }));
            Assert.That(got.HasDays && got.HasQuestion, Is.True);
            guest.Parts.Days = new StoryDays(guest.Parts.Village, guest.Parts.Log);
            got.Apply(guest.Parts);

            Assert.That(guest.Parts.Recognizer.GlyphIds, Does.Contain("p_001"));
            Assert.That(guest.Parts.Question.Choices.Count, Is.EqualTo(JournalQuestion.Lines));
            Assert.That(guest.Parts.Log.Events, Does.Contain(guest.Parts.Question.True));
            Assert.That(Living(guest), Is.EqualTo(Living(host)));
        }

        [Test]
        public void WhatAMessageLeavesOutStaysAsItIs()
        {
            var host = Striking();
            string before = Living(host);
            var question = host.Parts.Question;
            CoopWorld.Parse(JsonValue.Parse("{\"t\":\"world\",\"ack\":1}")).Apply(host.Parts);
            Assert.That(Living(host), Is.EqualTo(before));
            Assert.That(host.Parts.Question, Is.SameAs(question));
            CoopWorld.Parse(JsonValue.Parse("{\"t\":\"world\",\"question\":null}")).Apply(host.Parts);
            Assert.That(host.Parts.Question, Is.Null, "the host has closed it");
        }

        [Test]
        public void ASaveSaysWhichStoryItIs()
        {
            var host = Striking();
            string save = new StorySave { Chapter = Chapter.WeAreHungry }.Write(host.Parts);
            string marked = CoopWorld.MarkStory(save, -123);
            Assert.That(CoopWorld.StoryOf(marked), Is.EqualTo(-123));
            Assert.That(StorySave.Parse(marked).Chapter, Is.EqualTo(Chapter.WeAreHungry), "the save reads as before");
            Assert.That(CoopWorld.MarkStory(save, 0), Is.EqualTo(save), "a game of one has no mark");
            Assert.That((CoopWorld.StoryOf(save), CoopWorld.StoryOf(null), CoopWorld.StoryOf("")), Is.EqualTo((0, 0, 0)));
        }
    }
}
