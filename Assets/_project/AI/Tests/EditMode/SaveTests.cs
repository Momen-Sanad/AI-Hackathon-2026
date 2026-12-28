using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class SaveTests
    {
        private List<Concept> concepts;

        [SetUp]
        public void SetUp() => concepts = Concept.ParseFile(TestData.Read("concepts.json"));

        /// <summary>The parts that the game has, without Unity.</summary>
        internal sealed class Game
        {
            public readonly Tuning Tuning = TestData.Tuning;
            public readonly StoryParts Parts = new StoryParts { Log = new StoryLog() };
            public readonly StorySave Save = new StorySave();
            public string Days = "";

            public Game(IReadOnlyList<Concept> concepts, bool hasDays = false)
            {
                var brains = VillagerProfile.ParseFile(TestData.Read("villagers.json")).Where(profile => profile.Society != null)
                    .Select(profile => new VillagerBrain(Tuning, profile, concepts)).ToList();
                Parts.Village = new VillageSociety(Tuning, brains);
                Parts.Recognizer = new PDollarRecognizer(Tuning.Recognizer, GlyphTemplateFile.Parse(TestData.Read("glyph_templates.json")));
                Parts.Help = new PlayerHelp(Tuning.Difficulty, Tuning.SharedLanguage.Belief, Difficulty.Adaptive);
                Parts.Teachers = brains.Where(brain => brain.Profile.Id is "meryt" or "amennakht")
                    .Select(brain => new Teacher(Tuning, brain, concepts)).ToList();
                Parts.Luck = new JournalLuck(Tuning.Society.Seed);
                if (hasDays)
                    Parts.Days = new StoryDays(Parts.Village, Parts.Log);
            }

            public VillagerBrain Brain(string id) => Parts.Village.Find(id).Mind;
            public Teacher Teacher(string id) => Parts.Teachers.First(teacher => teacher.Villager.Profile.Id == id);

            public void Teach(string word, IReadOnlyList<IReadOnlyList<Point>> drawing, string villager = "meryt", int lessons = 2)
            {
                string sign = Parts.Recognizer.Identify(drawing).GlyphId;
                for (int lesson = 0; lesson < lessons; lesson++)
                {
                    Brain(villager).Lexicon.Teach(sign, word);
                    Parts.Recognizer.Learn(sign, drawing);
                }
                Brain(villager).Places.Confirm("well", word);
                Teacher(villager).SawSign(sign, word, drawing);
                Parts.Log.Taught(villager, word);
            }

            /// <summary>One click on "Let a day pass", as StoryMode does it.</summary>
            public void Click(bool answers)
            {
                do
                {
                    Parts.Days.NextDay();
                    Days += Describe();
                } while (!Parts.Days.ShouldStop);
                if (!Parts.Days.ShouldAsk)
                    return;
                Parts.Question = Parts.Days.Ask(Parts.Luck);
                Days += "? " + string.Join(" / ", Parts.Question.Choices.Select(line => $"{line.Who} {line.Action} {line.Target}")) + "\n";
                if (answers)
                    Answer();
            }

            public void Answer()
            {
                if (Parts.Question != null)
                    Parts.Log.Confirm(Parts.Question.True);
                Parts.Question = null;
            }

            private string Describe() => $"{Parts.Village.Day} " + string.Join(", ", Parts.Village.Agents.Select(agent =>
                $"{agent.Id} {agent.Chosen.Action} {agent.Chosen.Target} {agent.Chosen.Reason} {agent.Hunger:R} {agent.Food:R} {agent.OnStrike}")) + "\n";

            public string Text() => Save.Write(Parts);
        }

        private static readonly Point[][] Zigzag = { new[] { new Point(0, 0), new Point(31.25, 80), new Point(60, 3), new Point(90, 85.5), new Point(120, 0) },
            new[] { new Point(10, 100), new Point(110, 100) } };

        private Game Load(string text, bool? hasDays = null)
        {
            var save = StorySave.Parse(text);
            var game = new Game(concepts, hasDays ?? save.HasDays);
            save.Restore(game.Parts);
            return game;
        }

        private static IReadOnlyList<IReadOnlyList<Point>> Template(string id) =>
            GlyphTemplateFile.Parse(TestData.Read("glyph_templates.json")).First(item => item.Id == id).Drawings[0];

        /// <summary>A game after chapter 5, with a right and a wrong lesson for the player and a sign that nobody knew before.</summary>
        private Game Played(bool hasDays)
        {
            var game = new Game(concepts, hasDays);
            game.Teach("water", Zigzag);
            string sign = game.Brain("meryt").Lexicon.KnownGlyphs.Single();
            Assert.That(sign, Does.StartWith("p_"), "a new sign");
            for (int i = 0; i < 3; i++)
                game.Brain("amennakht").Lexicon.Hear(sign, "water");
            game.Parts.Log.Passed("meryt", "amennakht", "water");
            game.Brain("meryt").Lexicon.Fail(sign, "bread", new[] { "sun", "water" });
            var lesson = game.Teacher("amennakht");
            Assert.That(lesson.Begin(SceneContext.Empty), Is.True);
            foreach (bool right in new[] { false, false, true })
            {
                string word = lesson.Now.Concept.Id;
                lesson.WaitForAnswer();
                lesson.Answer(right ? word : concepts.First(concept => concept.Id != word).Id);
            }
            lesson.Leave();
            game.Parts.Log.Read("amennakht", "water");
            game.Teach("hungry", Template(SeedGlyphs.Figure));
            game.Teach("many", Template(SeedGlyphs.ThreeBars));
            game.Parts.Help.Mistake();
            return game;
        }

        [Test]
        public void EveryBeliefIsExactlyTheSameAfterwards()
        {
            var before = Played(false);
            var after = Load(before.Text());
            foreach (var agent in before.Parts.Village.Agents)
            {
                var (old, now) = (agent.Mind, after.Brain(agent.Id));
                Assert.That(now.Lexicon.KnownGlyphs, Is.EqualTo(old.Lexicon.KnownGlyphs));
                foreach (string sign in old.Lexicon.KnownGlyphs)
                foreach (var concept in concepts)
                    Assert.That(now.Lexicon.Weight(sign, concept.Id), Is.EqualTo(old.Lexicon.Weight(sign, concept.Id)), $"{agent.Id} {sign} {concept.Id}");
                foreach (var concept in concepts)
                    Assert.That(now.Places.Count("well", concept.Id), Is.EqualTo(old.Places.Count("well", concept.Id)));
            }
            foreach (var teacher in before.Parts.Teachers)
            {
                var now = after.Teacher(teacher.Villager.Profile.Id);
                Assert.That(now.PlayerKnowledge().Select(belief => belief.Probability), Is.EqualTo(teacher.PlayerKnowledge().Select(belief => belief.Probability)));
                Assert.That(now.Player.OwnSigns.Keys, Is.EqualTo(teacher.Player.OwnSigns.Keys));
                Assert.That(now.Strategies.Choose(), Is.EqualTo(teacher.Strategies.Choose()));
                foreach (var way in TeachingStrategyBandit.All)
                    Assert.That((now.Strategies.Tries(way), now.Strategies.SuccessRate(way)), Is.EqualTo((teacher.Strategies.Tries(way), teacher.Strategies.SuccessRate(way))));
            }
            Assert.That(before.Teacher("amennakht").Strategies.Tries(TeachingStrategyBandit.All[0]) + TeachingStrategyBandit.All.Skip(1)
                .Sum(before.Teacher("amennakht").Strategies.Tries), Is.EqualTo(2), "the lesson taught him something about helping");
        }

        [Test]
        public void ASecondSaveIsTheSameText([Values] bool hasDays)
        {
            var game = Played(hasDays);
            if (hasDays)
                game.Click(false);
            string text = game.Text();
            Assert.That(Load(text).Text(), Is.EqualTo(text).NoClip);
            Assert.That(text.Length, Is.LessThan(60000));
            TestContext.WriteLine($"{text.Length} characters");
        }

        [Test]
        public void TheHandOfThePlayerIsStillKnown()
        {
            var before = Played(false);
            var after = Load(before.Text());
            var drawing = Zigzag.Select(stroke => (IReadOnlyList<Point>)stroke.Select(point => new Point(point.X * 1.1 + 4, point.Y * 0.93)).ToList()).ToList();
            var (old, now) = (before.Parts.Recognizer.Recognize(drawing), after.Parts.Recognizer.Recognize(drawing));
            Assert.That(now.Select(score => score.GlyphId), Is.EqualTo(old.Select(score => score.GlyphId)));
            Assert.That(now[0].GlyphId, Does.StartWith("p_"));
            for (int i = 0; i < old.Count; i++)
                Assert.That(now[i].Score, Is.EqualTo(old[i].Score).Within(1e-5));
            Assert.That(after.Parts.Recognizer.GlyphIds, Is.EquivalentTo(before.Parts.Recognizer.GlyphIds));
        }

        /// <summary>
        /// The heart of it: a village that was saved on any evening of the strike chooses, talks and asks exactly as the one that went on,
        /// down to the last digit.
        /// </summary>
        [Test]
        public void TheDaysGoOnAsIfNothingHadHappened([Range(0, 5)] int clicks, [Values] bool isQuestionOpen)
        {
            var game = Played(true);
            for (int i = 0; i < clicks && !game.Parts.Days.IsOver; i++)
                game.Click(i < clicks - 1 || !isQuestionOpen);
            var copy = Load(game.Text());
            Assert.That(copy.Parts.Question == null, Is.EqualTo(game.Parts.Question == null));
            Assert.That(copy.Parts.Days.IsOver, Is.EqualTo(game.Parts.Days.IsOver));
            game.Days = "";
            foreach (var one in new[] { game, copy })
            {
                one.Answer();
                for (int i = 0; i < 30 && !one.Parts.Days.IsOver; i++)
                    one.Click(true);
                Assert.That(one.Parts.Days.IsOver, Is.True);
            }
            Assert.That(copy.Days, Is.EqualTo(game.Days).NoClip);
            Assert.That(copy.Text(), Is.EqualTo(game.Text()).NoClip);
            var writer = new StoryWriter(StoryScript.Parse(TestData.Read("story.json")), concepts);
            Assert.That(writer.Record(copy.Parts.Log).Select(line => writer.Entry(line).English),
                Is.EqualTo(writer.Record(game.Parts.Log).Select(line => writer.Entry(line).English)));
        }

        [Test]
        public void EveryDayCanBeSavedAlsoWithinAClick()
        {
            var whole = Played(true);
            var steps = Played(true);
            for (int day = 0; day < 40 && !whole.Parts.Days.IsOver; day++)
            {
                whole.Parts.Days.NextDay();
                steps.Parts.Days.NextDay();
                Assert.That(steps.Text(), Is.EqualTo(whole.Text()).NoClip, $"day {day + 1}");
                steps = Load(steps.Text());
            }
            Assert.That(steps.Parts.Days.IsOver && steps.Parts.Village.Joined == 5, Is.True);
        }

        [Test]
        public void WhatWasTaughtInTheMiddleOfTheStrikeCounts()
        {
            var game = Played(true);
            game.Click(true);
            // A list of days alone could not know this lesson, nor the new difficulty.
            game.Teach("hungry", Template(SeedGlyphs.Figure), "amennakht");
            game.Tuning.Apply(Difficulty.Hard);
            var copy = Load(game.Text());
            copy.Tuning.Apply(Difficulty.Hard);
            game.Days = "";
            foreach (var one in new[] { game, copy })
                for (int i = 0; i < 30 && !one.Parts.Days.IsOver; i++)
                    one.Click(true);
            Assert.That(copy.Days, Is.EqualTo(game.Days).NoClip);
        }

        [Test]
        public void TheLuckOfTheJournalIsTheOneOfTheOldGame()
        {
            var (plain, counted) = (new Random(5), new JournalLuck(5));
            Assert.That(Enumerable.Range(0, 200).Select(_ => counted.Next()), Is.EqualTo(Enumerable.Range(0, 200).Select(_ => plain.Next())));
            Assert.That(counted.Used, Is.EqualTo(200));
        }

        [Test]
        public void TheValuesOfTheScreenAreThere()
        {
            var game = Played(false);
            var save = game.Save;
            save.Chapter = Chapter.EmptyBowl;
            save.Reached = Chapter.Stone;
            save.Difficulty = Difficulty.Hard;
            save.Answer = Answer.Lie;
            save.IsAnswerSkipped = save.IsFinished = save.SkippedDays = true;
            save.Meetings = 2;
            save.SeenSources = 3;
            save.Place = new Point(-1.5, 7.25);
            save.LastTaught = "meryt";
            save.LastWord = "many";
            save.Met = new[] { "Meryt", "West Lane Resident" };
            save.Variants = new[] { "p_007" };
            save.Drawings = new Dictionary<string, IReadOnlyList<IReadOnlyList<Point>>> { ["p_001"] = Zigzag };
            save.Dictionary = new[]
            {
                new SavedPage { Id = "a", CreatedAt = 1798400000123, Translation = "water", Concept = "water", Drawing = Zigzag },
                new SavedPage { Id = "hieroglyph-n35", CreatedAt = 2, Translation = "water", Concept = "water" },
                new SavedPage { Id = "b", CreatedAt = 3, Translation = "\"قطة\"\n\\ \u0001", Png = "iVBORw0KGgo=" }
            };
            var after = StorySave.Parse(game.Text());
            Assert.That((after.Chapter, after.Reached, after.Difficulty, after.Answer), Is.EqualTo((save.Chapter, save.Reached, save.Difficulty, save.Answer)));
            Assert.That(after.IsAnswerSkipped && after.IsFinished && after.SkippedDays, Is.True);
            Assert.That((after.Meetings, after.SeenSources, after.Place, after.LastTaught, after.LastWord), Is.EqualTo((2, 3, save.Place, "meryt", "many")));
            Assert.That(after.Met, Is.EqualTo(save.Met));
            Assert.That(after.Variants, Is.EqualTo(save.Variants));
            Assert.That(after.Drawings["p_001"], Is.EqualTo(Zigzag));
            Assert.That(after.Dictionary.Select(page => (page.Id, page.CreatedAt, page.Translation, page.Concept, page.Png)),
                Is.EqualTo(save.Dictionary.Select(page => (page.Id, page.CreatedAt, page.Translation, page.Concept, page.Png))));
            Assert.That(after.Dictionary[0].Drawing.Select(stroke => stroke.Count), Is.EqualTo(Zigzag.Select(stroke => stroke.Length)));
            var summary = JsonValue.Parse(save.Summary(game.Parts));
            Assert.That((summary["chapter"].AsInt(), summary["chapterId"].AsString(), summary["day"].AsInt(), summary["words"].AsInt(), summary["finished"].AsBool(),
                summary["difficulty"].AsString()), Is.EqualTo((5, "EmptyBowl", 1, 3, true, "Hard")));
        }

        [Test]
        public void SkippedStepsStaySkipped()
        {
            var game = new Game(concepts);
            game.Parts.Log.IsSkipping = true;
            game.Parts.Log.Taught("meryt", "water");
            game.Parts.Log.IsSkipping = false;
            var after = Load(game.Text());
            Assert.That(after.Parts.Log.HasSkipped, Is.True);
            Assert.That(StoryWriter.Words(after.Parts.Log), Is.Empty);
        }

        private static QuestBook Quests() => new QuestBook(StoryScript.Parse(TestData.Read("story.json")).Quests);

        [Test]
        public void TheQuestsAndTheLifeAfterTheStoryComeBack()
        {
            var game = new Game(concepts);
            game.Parts.Quests = Quests();
            game.Parts.Quests.Complete("market");
            game.Parts.Quests.Finish(Chapter.Arrival, false);
            game.Parts.Quests.Note(new StoryText("seen", "شفت"), 2);
            game.Save.IsStaying = game.Save.AtGathering = true;
            game.Save.Sides = new[] { new SavedSide { Id = "quarrel", State = SideState.Finished, Card = new[] { new StoryText("a", "b") } } };
            string text = game.Text();
            var save = StorySave.Parse(text);
            var after = new Game(concepts);
            after.Parts.Quests = Quests();
            save.Restore(after.Parts);
            Assert.That(save.IsStaying && save.AtGathering, Is.True);
            Assert.That(after.Parts.Quests.StateOf("market"), Is.EqualTo(QuestState.Done));
            Assert.That(after.Parts.Quests.Pieces, Is.EqualTo(1));
            Assert.That(after.Parts.Quests.Notes.Single().Text.Arabic, Is.EqualTo("شفت"));
            Assert.That((save.Sides.Single().Id, save.Sides.Single().State, save.Sides.Single().Card.Single().English),
                Is.EqualTo(("quarrel", SideState.Finished, "a")));
            after.Save.IsStaying = after.Save.AtGathering = true;
            after.Save.Sides = save.Sides;
            Assert.That(after.Text(), Is.EqualTo(text).NoClip);
        }

        [Test]
        public void ASaveFromBeforeTheQuestsStillLoads([Values(Chapter.Arrival, Chapter.Scribe, Chapter.Stone)] Chapter chapter)
        {
            var game = new Game(concepts);
            game.Save.Chapter = chapter;
            // As it was written then: no quests among the parts and none of the new names.
            string text = game.Text().Replace("\"staying\":false,\"atGathering\":false,\"sides\":[],", "");
            Assert.That(text, Does.Not.Contain("staying").And.Not.Contain("quests"));
            var save = StorySave.Parse(text);
            var after = new Game(concepts);
            after.Parts.Quests = Quests();
            save.Restore(after.Parts);
            Assert.That(save.IsStaying || save.AtGathering || save.Sides.Count > 0, Is.False);
            foreach (var quest in after.Parts.Quests.All)
                Assert.That(after.Parts.Quests.StateOf(quest.Id) == QuestState.Open, Is.EqualTo(quest.Chapter >= chapter), quest.Id);
        }

        [Test]
        public void ADamagedSaveIsRefusedInOneWay()
        {
            var game = Played(true);
            game.Click(false);
            string text = game.Text();
            var broken = new List<string> { null, "", "{}", "[]", "null", "42", "hello", text + "x", text.Replace("\"chapter\":\"Arrival\"", "\"chapter\":\"Title\""),
                text.Replace("\"chapter\":\"Arrival\"", "\"chapter\":\"99\""), text.Replace("\"kind\":\"Taught\"", "\"kind\":\"Stolen\""),
                text.Replace("\"water\":", "\"beer\":"), text.Replace("\"draws\":", "\"draws\":9999999"), text.Replace("\"amennakht\":{", "\"nobody\":{"),
                text.Replace("\"day\":", "\"day\":\"x\",\"day\":") };
            // Cut off anywhere, as when the power goes.
            broken.AddRange(Enumerable.Range(1, 60).Select(part => text.Substring(0, text.Length * part / 61)));
            foreach (string bad in broken)
                Assert.Throws<AIDataException>(() => Load(bad, true), bad?.Substring(0, Math.Min(80, bad.Length)));
        }

        [Test]
        public void AnotherVersionIsRefused([Values(0, 2)] int version)
        {
            string text = new Game(concepts).Text().Replace("\"version\":1,", $"\"version\":{version},");
            Assert.That(Assert.Throws<AIDataException>(() => StorySave.Parse(text)).Message, Does.Contain($"version {version}"));
        }
    }
}
