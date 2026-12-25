using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class TeachingTests
    {
        private const string Wave = "g_wave";
        private static readonly Point[][] WaveDrawing =
        {
            new[] { new Point(0, 50), new Point(25, 60), new Point(50, 50), new Point(75, 40), new Point(100, 50) }
        };

        private Tuning tuning;
        private List<Concept> concepts;
        private List<VillagerProfile> villagers;
        private VillagerBrain amennakht;
        private Teacher teacher;

        [SetUp]
        public void SetUp()
        {
            tuning = TestData.Tuning;
            concepts = Concept.ParseFile(TestData.Read("concepts.json"));
            villagers = VillagerProfile.ParseFile(TestData.Read("villagers.json"));
            // He is the scribe: he can teach every hieroglyph from the beginning.
            amennakht = new VillagerBrain(tuning, villagers[1], concepts);
            teacher = new Teacher(tuning, amennakht, concepts);
        }

        // The player model

        [Test]
        public void ThePlayerModelStartsWithoutAnOpinion()
        {
            Assert.That(teacher.Player.HasEvidence, Is.False);
            foreach (var concept in concepts)
                Assert.That(teacher.Player.Probability(Sign("sun"), concept.Id), Is.EqualTo(1.0 / 13).Within(1e-9));
        }

        [Test]
        public void EveryKindOfEvidenceMovesThePlayerModel()
        {
            var player = teacher.Player;
            player.AnsweredRight(Sign("sun"), "sun");
            Assert.That(player.Probability(Sign("sun"), "sun"), Is.EqualTo(1.25 / 4.25).Within(1e-9), "right counts 1");

            player.UsedSign(Wave, "water", WaveDrawing);
            Assert.That(player.Probability(Wave, "water"), Is.EqualTo(0.85 / 3.85).Within(1e-9), "drawing it counts 0.6");
            Assert.That(player.Probability(Sign("water"), "water"), Is.EqualTo(1.0 / 13).Within(1e-9),
                "knowing their own sign says nothing about the real one");

            // Wrong: 30% of the weight on the right meaning is lost, and the one they chose gains a little.
            player.AnsweredWrong(Sign("sun"), "sun", "bread");
            Assert.That(player.Probability(Sign("sun"), "sun"), Is.EqualTo(0.95 / 4.05).Within(1e-9));
            Assert.That(player.Probability(Sign("sun"), "bread"), Is.EqualTo(0.35 / 4.05).Within(1e-9));
        }

        [Test]
        public void ThePlayerModelAlwaysAddsUpToOne()
        {
            var random = new Random(4);
            var signs = concepts.Select(concept => concept.HieroglyphId).Append(Wave).ToList();
            for (int i = 0; i < 300; i++)
            {
                string sign = signs[random.Next(signs.Count)];
                string concept = concepts[random.Next(concepts.Count)].Id;
                string other = concepts[random.Next(concepts.Count)].Id;
                if (i % 3 == 0)
                    teacher.Player.AnsweredRight(sign, concept);
                else if (i % 3 == 1)
                    teacher.Player.UsedSign(sign, concept, WaveDrawing);
                else if (other != concept)
                    teacher.Player.AnsweredWrong(sign, concept, other);
                foreach (string any in signs)
                {
                    var beliefs = teacher.Player.Beliefs(any);
                    Assert.That(beliefs.Sum(belief => belief.Probability), Is.EqualTo(1).Within(1e-9));
                    Assert.That(beliefs.All(belief => belief.Probability > 0));
                }
            }
        }

        // The speaker

        [Test]
        public void SheTeachesTheRealHieroglyphFirst()
        {
            Assert.That(teacher.Begin(SceneContext.Empty));
            Assert.That(teacher.Now.Sign.Sign, Is.EqualTo(teacher.Now.Concept.HieroglyphId));
            Assert.That(teacher.Now.Sign.Drawing, Is.SameAs(teacher.Now.Concept.Hieroglyph));
        }

        [Test]
        public void HeCanAskForTheRealHieroglyphAlsoWhenThePlayerHasAnOwnSign()
        {
            TeachHer(Wave, "water");
            Assert.That(teacher.BeginHieroglyph("water"));
            Assert.That(teacher.Now.Concept.Id, Is.EqualTo("water"));
            Assert.That(teacher.Now.Sign.Sign, Is.EqualTo(Sign("water")));
            Assert.That(teacher.Now.State, Is.EqualTo(LessonState.Showing));
            Assert.That(teacher.Now.Try, Is.EqualTo(1));
            foreach (string word in new[] { "hungry", "many" })
            {
                Assert.That(teacher.BeginHieroglyph(word), word);
                Assert.That(teacher.Now.Sign.Drawing, Is.SameAs(Find(word).Hieroglyph));
            }
        }

        [Test]
        public void SheUsesThePlayersOwnSignWhenTheyShareOne()
        {
            TeachHer(Wave, "water");
            var signs = teacher.Speaker.RateSigns(Find("water"));
            Assert.That(signs.Select(sign => sign.Sign), Is.EqualTo(new[] { Wave, Sign("water") }));
            Assert.That(signs.Sum(sign => sign.Probability), Is.EqualTo(1).Within(1e-9));
            double expected = Math.Log(0.85 / 3.85) - teacher.Speaker.Cost(signs[0].Drawing);
            Assert.That(signs[0].Utility, Is.EqualTo(expected).Within(1e-9));
        }

        [Test]
        public void SheGoesBackToTheHieroglyphWhenThePlayerKnowsItBetter()
        {
            TeachHer(Wave, "water");
            for (int i = 0; i < 4; i++)
                teacher.Player.AnsweredRight(Sign("water"), "water");
            Assert.That(teacher.Speaker.RateSigns(Find("water"))[0].Sign, Is.EqualTo(Sign("water")));
        }

        [Test]
        public void ASignSheHasNotLearnedIsNotUsed()
        {
            // The player drew it for her, but her own lexicon says nothing about it.
            teacher.SawSign(Wave, "water", WaveDrawing);
            Assert.That(teacher.Speaker.RateSigns(Find("water")).Single().Sign, Is.EqualTo(Sign("water")));
        }

        [Test]
        public void OneVillagersLessonsTellAnotherNothing()
        {
            TeachHer(Wave, "water");
            var his = new Teacher(tuning, new VillagerBrain(tuning, villagers[1], concepts), concepts);
            Assert.That(his.Player.HasEvidence, Is.False);
            Assert.That(his.Speaker.RateSigns(Find("water")).Single().Sign, Is.EqualTo(Sign("water")));
        }

        [Test]
        public void AComplexSignCostsMore()
        {
            double Cost(string concept) => teacher.Speaker.Cost(Find(concept).Hieroglyph);
            Assert.That(Cost("water"), Is.GreaterThan(Cost("bread")));
            Assert.That(teacher.Speaker.Cost(WaveDrawing), Is.LessThan(Cost("water")));
            Assert.That(Cost("hungry"), Is.GreaterThan(Cost("sun")));
        }

        [Test]
        public void AMoreRationalVillagerIsSurerOfTheSameSign()
        {
            double Best(double rationality)
            {
                string file = TestData.Read("villagers.json").Replace("\"rationality\": 3.0", $"\"rationality\": {rationality}");
                var villager = new VillagerBrain(tuning, VillagerProfile.ParseFile(file)[1], concepts);
                Assert.That(villager.Profile.Rationality, Is.EqualTo(rationality));
                var theirs = new Teacher(tuning, villager, concepts);
                for (int i = 0; i < 4; i++)
                    villager.Lexicon.Teach(Wave, "water");
                theirs.SawSign(Wave, "water", WaveDrawing);
                var signs = theirs.Speaker.RateSigns(Find("water"));
                Assert.That(signs[0].Sign, Is.EqualTo(Wave));
                return signs[0].Probability;
            }
            Assert.That(Best(3), Is.GreaterThan(Best(1.5)));
        }

        [Test]
        public void SheTeachesWhatThePlayerDoesNotKnow()
        {
            foreach (var concept in concepts.Where(concept => concept.Id != "hungry"))
                teacher.Player.AnsweredRight(concept.HieroglyphId, concept.Id);
            Assert.That(teacher.Speaker.ChooseConcept(SceneContext.Empty).Id, Is.EqualTo("hungry"));
        }

        [Test]
        public void ThingsInViewComeFirstWhenNothingElseDecides()
        {
            var bySunShrine = new SceneContext(new[] { "sun" });
            Assert.That(teacher.Speaker.ChooseConcept(bySunShrine).Id, Is.EqualTo("sun"));
            var pointing = new SceneContext(new[] { "sun" }, "jar_row");
            Assert.That(teacher.Speaker.ChooseConcept(pointing).Id, Is.EqualTo("many"));
            // The bonus is small: standing at the well does not make up for knowing water already.
            TeachHer(Wave, "water");
            Assert.That(teacher.Speaker.ChooseConcept(new SceneContext(new[] { "well" })).Id, Is.Not.EqualTo("water"));
        }

        [Test]
        public void TheScribeTeachesWritingAndMerytDoesNot()
        {
            var hers = new Teacher(tuning, new VillagerBrain(tuning, villagers[0], concepts), concepts);
            Assert.That(concepts.All(teacher.Speaker.CanTeach), "he knows all thirteen hieroglyphs");
            Assert.That(concepts.Any(hers.Speaker.CanTeach), Is.False, "she learns from the player");
            Assert.That(amennakht.Lexicon.KnownGlyphs, Is.Empty, "and nobody knows the player's own signs yet");
        }

        [Test]
        public void AVillagerWhoCannotWriteTeachesOnlyWhatTheyLearned()
        {
            string file = TestData.Read("villagers.json").Replace("\"literacy\": 4.0", "\"literacy\": 0.0");
            var villager = new VillagerBrain(tuning, VillagerProfile.ParseFile(file)[0], concepts);
            teacher = new Teacher(tuning, villager, concepts);
            Assert.That(teacher.HasLesson, Is.False);
            Assert.That(teacher.Begin(SceneContext.Empty), Is.False);
            for (int i = 0; i < 3; i++)
                villager.Lexicon.Teach(Wave, "water");
            teacher.SawSign(Wave, "water", WaveDrawing);
            Assert.That(teacher.Begin(SceneContext.Empty));
            Assert.That(teacher.Now.Sign.Sign, Is.EqualTo(Wave));
        }

        // The lesson

        [Test]
        public void ARightAnswerEndsTheLessonAndIsNotRepeated()
        {
            teacher.Begin(SceneContext.Empty);
            string word = teacher.Now.Concept.Id;
            teacher.WaitForAnswer();
            teacher.Answer(word);
            Assert.That(teacher.Now.State, Is.EqualTo(LessonState.Correct));
            Assert.That(teacher.Now.Strategy, Is.Null);
            Assert.That(teacher.Player.Probability(teacher.Now.Sign.Sign, word), Is.EqualTo(1.25 / 4.25).Within(1e-9));

            var pointing = new SceneContext(new string[0], Find(word).Objects[0]);
            Assert.That(teacher.Begin(pointing));
            Assert.That(teacher.Now.Concept.Id, Is.Not.EqualTo(word));
        }

        [Test]
        public void AWrongAnswerBringsHelpAndTeachesTheBandit()
        {
            teacher.Begin(SceneContext.Empty);
            string word = teacher.Now.Concept.Id;
            teacher.WaitForAnswer();
            teacher.Answer(NotThis(word));
            Assert.That(teacher.Now.State, Is.EqualTo(LessonState.Showing));
            Assert.That(teacher.Now.Try, Is.EqualTo(2));
            Assert.That(teacher.Now.Concept.Id, Is.EqualTo(word));
            var first = teacher.Now.Strategy.Value;
            Assert.That(teacher.Strategies.Tries(first), Is.Zero, "nothing is known until the player answers");

            teacher.WaitForAnswer();
            teacher.Answer(NotThis(word));
            var second = teacher.Now.Strategy.Value;
            Assert.That(second, Is.Not.EqualTo(first));
            teacher.WaitForAnswer();
            teacher.Answer(word);
            Assert.That(teacher.Now.State, Is.EqualTo(LessonState.Correct));
            Assert.That(teacher.Strategies.SuccessRate(first), Is.Zero);
            Assert.That(teacher.Strategies.Tries(first), Is.EqualTo(1));
            Assert.That(teacher.Strategies.SuccessRate(second), Is.EqualTo(1));
        }

        [Test]
        public void AfterThreeWrongAnswersSheTellsThePlayer()
        {
            teacher.Begin(SceneContext.Empty);
            string word = teacher.Now.Concept.Id;
            for (int i = 0; i < 3; i++)
            {
                Assert.That(teacher.Now.State, Is.EqualTo(LessonState.Showing));
                teacher.WaitForAnswer();
                teacher.Answer(NotThis(word));
            }
            Assert.That(teacher.Now.State, Is.EqualTo(LessonState.Revealed));
            Assert.That(TeachingStrategyBandit.All.Sum(teacher.Strategies.Tries), Is.EqualTo(2));
            Assert.That(teacher.Speaker.PlayerKnows(Find(word)), Is.LessThan(0.2));
        }

        [Test]
        public void StepsOutOfOrderAreRefused()
        {
            Assert.Throws<InvalidOperationException>(() => teacher.WaitForAnswer());
            teacher.Begin(SceneContext.Empty);
            Assert.Throws<InvalidOperationException>(() => teacher.Answer("sun"));
            teacher.Leave();
            Assert.That(teacher.Now.State, Is.EqualTo(LessonState.Idle));
        }

        [Test]
        public void SheStopsWhenThePlayerKnowsEverything()
        {
            int lessons = 0;
            while (teacher.HasLesson && lessons < 200)
            {
                teacher.Begin(SceneContext.Empty);
                teacher.WaitForAnswer();
                teacher.Answer(teacher.Now.Concept.Id);
                teacher.Leave();
                lessons++;
            }
            Assert.That(lessons, Is.EqualTo(39), "three right answers for each of thirteen words");
            Assert.That(teacher.PlayerKnowledge().All(word => word.Probability >= tuning.Teaching.LearnedThreshold));

            teacher.Reset();
            Assert.That(teacher.HasLesson);
            Assert.That(teacher.Player.HasEvidence, Is.False);
        }

        // The bandit

        [Test]
        public void TheBanditTriesEverythingBeforeItRepeats()
        {
            var bandit = new TeachingStrategyBandit(tuning.Teaching.Exploration, 1);
            var tried = new List<TeachingStrategy>();
            for (int i = 0; i < 4; i++)
            {
                tried.Add(bandit.Choose());
                bandit.Learn(tried[i], false);
            }
            Assert.That(tried, Is.EquivalentTo(TeachingStrategyBandit.All));
        }

        [Test]
        public void TheBanditFindsWhatWorksForAPlayerWhoOnlyUnderstandsPointing()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var random = new Random(seed);
                var bandit = new TeachingStrategyBandit(tuning.Teaching.Exploration, seed);
                var used = new List<TeachingStrategy>();
                for (int i = 0; i < 200; i++)
                {
                    var strategy = bandit.Choose();
                    used.Add(strategy);
                    // They answer correctly after pointing, and otherwise only by luck.
                    bandit.Learn(strategy, random.NextDouble() < (strategy == TeachingStrategy.Point ? 0.95 : 0.2));
                }
                Assert.That(used.Skip(100).Count(strategy => strategy == TeachingStrategy.Point), Is.GreaterThan(85), $"seed {seed}");
                Assert.That(TeachingStrategyBandit.All.OrderByDescending(bandit.SuccessRate).First(),
                    Is.EqualTo(TeachingStrategy.Point));
            }
        }

        [Test]
        public void TheSameSeedGivesTheSameBandit()
        {
            string Play(int seed)
            {
                var bandit = new TeachingStrategyBandit(tuning.Teaching.Exploration, seed);
                return string.Join(",", Enumerable.Range(0, 50).Select(i =>
                {
                    var strategy = bandit.Choose();
                    bandit.Learn(strategy, i % 3 == 0);
                    return strategy;
                }));
            }
            Assert.That(Play(5), Is.EqualTo(Play(5)));
            Assert.That(Enumerable.Range(0, 10).Select(Play).Distinct().Count(), Is.GreaterThan(1));
        }

        // Everything together

        [Test]
        public void ThePlayerGetsBetterOverTheLessons()
        {
            var curve = PlayerLearningCurve.Simulate(tuning, villagers[1], concepts, 1);
            string folder = Path.Combine(TestData.ProjectFolder, "Logs");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "player_learning_curve.csv"), PlayerLearningCurve.ToCsv(curve));

            Assert.That(curve, Has.Count.EqualTo(81));
            Assert.That(curve[0].Accuracy, Is.EqualTo(1.0 / 13).Within(1e-9), "the player starts by guessing");
            for (int i = 5; i < curve.Count; i += 5)
                Assert.That(curve[i].Accuracy, Is.GreaterThanOrEqualTo(curve[i - 5].Accuracy - 0.005), $"lesson {i}");
            Assert.That(curve[80].Accuracy, Is.GreaterThan(0.85));
            Assert.That(curve.Skip(66).Average(step => step.FirstTry),
                Is.GreaterThan(curve.Skip(1).Take(5).Average(step => step.FirstTry) + 0.5));

            var again = PlayerLearningCurve.Simulate(tuning, villagers[1], concepts, 1);
            Assert.That(PlayerLearningCurve.ToCsv(again), Is.EqualTo(PlayerLearningCurve.ToCsv(curve)), "runs must be repeatable");
        }

        /// <summary>The player teaches her a word with their own sign until she knows it.</summary>
        private void TeachHer(string sign, string concept)
        {
            for (int lesson = 0; lesson < 3; lesson++)
                amennakht.Lexicon.Teach(sign, concept);
            teacher.SawSign(sign, concept, WaveDrawing);
            Assert.That(amennakht.Interpret(sign, SceneContext.Empty)[0].Probability, Is.GreaterThan(0.6));
        }

        private Concept Find(string id) => concepts.Single(concept => concept.Id == id);
        private string Sign(string concept) => Find(concept).HieroglyphId;
        private string NotThis(string word) => concepts.First(concept => concept.Id != word).Id;
    }
}
