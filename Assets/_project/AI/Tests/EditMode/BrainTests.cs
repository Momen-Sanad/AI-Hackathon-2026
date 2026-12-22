using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class BrainTests
    {
        private const string Sign = "g_wave";
        /// <summary>Thirteen meanings, and the well is beside her.</summary>
        private const double FirstGuess = 1.25 / 13.25;
        private static readonly SceneContext AtTheWell = new SceneContext(new[] { "well" });

        private Tuning tuning;
        private List<Concept> concepts;
        private List<VillagerProfile> villagers;
        private VillagerBrain meryt;
        private List<MindSnapshot> seen;

        [SetUp]
        public void SetUp()
        {
            tuning = TestData.Tuning;
            concepts = Concept.ParseFile(TestData.Read("concepts.json"));
            villagers = VillagerProfile.ParseFile(TestData.Read("villagers.json"));
            meryt = new VillagerBrain(tuning, villagers[0], concepts);
            seen = new List<MindSnapshot>();
            meryt.Changed += seen.Add;
        }

        [Test]
        public void TheDemoConversationGoesAsPlanned()
        {
            // First drawing: she is unsure, so she asks about the well.
            Show(Sign);
            Assert.That(meryt.Now.Guess, Is.EqualTo("water"));
            Assert.That(meryt.Now.IsConfident, Is.False);
            Assert.That(Top(), Is.EqualTo(FirstGuess).Within(0.005));

            meryt.Answer(true);
            Assert.That(meryt.Now.State, Is.EqualTo(MindState.Understood));
            Assert.That(Top(), Is.EqualTo(0.593).Within(0.005));

            // Second drawing: she is almost sure and asks once more. Then she has learned it.
            Show(Sign);
            Assert.That(meryt.Now.Guess, Is.EqualTo("water"));
            Assert.That(meryt.Now.IsConfident, Is.False);
            meryt.Answer(true);
            Assert.That(Top(), Is.EqualTo(0.782).Within(0.005));
            Assert.That(meryt.Interpret(Sign, SceneContext.Empty)[0].Probability,
                Is.GreaterThan(tuning.Transmission.KnowThreshold), "after two lessons she can pass it on");

            // Third drawing: she acts on it, and the confirmation counts as teaching and as success.
            Show(Sign);
            Assert.That(meryt.Now.IsConfident, Is.True);
            meryt.Answer(true);
            Assert.That(Top(), Is.EqualTo(0.895).Within(0.005));
        }

        [Test]
        public void EveryStepIsAnnouncedWithTheWholeDistribution()
        {
            Show(Sign);
            meryt.Answer(true);
            Assert.That(seen.Select(moment => moment.State), Is.EqualTo(new[]
            {
                MindState.Listening, MindState.Thinking, MindState.Guessing, MindState.AwaitingConfirm,
                MindState.Understood
            }));
            foreach (var moment in seen.Skip(1))
            {
                Assert.That(moment.Beliefs.Count, Is.EqualTo(13));
                Assert.That(moment.Beliefs.Sum(belief => belief.Probability), Is.EqualTo(1).Within(1e-9));
            }
        }

        [Test]
        public void AfterTwoWrongGuessesSheIsConfused()
        {
            Show(Sign);
            string first = meryt.Now.Guess;
            meryt.Answer(false);
            Assert.That(meryt.Now.State, Is.EqualTo(MindState.Guessing));
            Assert.That(meryt.Now.Guess, Is.Not.EqualTo(first));
            Assert.That(meryt.Now.Beliefs.Single(belief => belief.Concept == first).Probability, Is.Zero);

            meryt.WaitForAnswer();
            meryt.Answer(false);
            Assert.That(meryt.Now.State, Is.EqualTo(MindState.Confused));
            Assert.That(meryt.Now.Guess, Is.Null);
        }

        [Test]
        public void ARejectedFirstGuessIsNotRepeatedNextTime()
        {
            Show(Sign);
            string first = meryt.Now.Guess;
            meryt.Answer(false);
            Show(Sign);
            Assert.That(meryt.Now.Guess, Is.Not.EqualTo(first));
        }

        [Test]
        public void PointingHelpsEvenAfterTwoWrongGuesses()
        {
            var atTheSun = new SceneContext(new[] { "well" }, concepts.First(concept => concept.Id == "sun").Objects[0]);
            meryt.Listen();
            for (int time = 0; time < 2; time++)
            {
                meryt.Hear("g_ring_dot", atTheSun);
                meryt.Decide();
                meryt.WaitForAnswer();
                Assert.That(meryt.Now.Guess, Is.EqualTo("sun"), time == 0 ? "at first" : "after two mistakes");
                if (time == 1)
                    break;
                meryt.Answer(false);
                meryt.WaitForAnswer();
                meryt.Answer(false);
                Assert.That(meryt.Now.State, Is.EqualTo(MindState.Confused));
            }
        }

        [Test]
        public void ThePlayerCanWalkAwayAtAnyTime()
        {
            Show(Sign);
            meryt.Leave();
            Assert.That(meryt.Now.State, Is.EqualTo(MindState.Idle));
            Show(Sign);
            Assert.That(meryt.Now.State, Is.EqualTo(MindState.AwaitingConfirm));
            Assert.That(meryt.Lexicon.KnownGlyphs, Is.Empty);
        }

        [Test]
        public void StepsOutOfOrderAreRefused()
        {
            Assert.Throws<InvalidOperationException>(() => meryt.Hear(Sign, AtTheWell));
            Assert.Throws<InvalidOperationException>(() => meryt.Answer(true));
            meryt.Listen();
            Assert.Throws<InvalidOperationException>(() => meryt.Decide());
        }

        [Test]
        public void ResetForgetsEverything()
        {
            Show(Sign);
            meryt.Answer(true);
            meryt.Reset();
            Assert.That(meryt.Lexicon.KnownGlyphs, Is.Empty);
            Show(Sign);
            Assert.That(Top(), Is.EqualTo(FirstGuess).Within(0.005));
        }

        [Test]
        public void MerytLearnsThirteenWordsInSixtyInteractions()
        {
            var templates = GlyphTemplateFile.Parse(TestData.Read("glyph_templates.json"));
            var curve = LearningCurve.Simulate(tuning, villagers[0], concepts, templates, 1);
            string folder = Path.Combine(TestData.ProjectFolder, "Logs");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "learning_curve.csv"), LearningCurve.ToCsv(curve));

            Assert.That(curve, Has.Count.EqualTo(61));
            Assert.That(curve[0].Accuracy, Is.Zero);
            Assert.That(curve[60].Accuracy, Is.GreaterThan(0.8));

            var again = LearningCurve.Simulate(tuning, villagers[0], concepts, templates, 1);
            Assert.That(LearningCurve.ToCsv(again), Is.EqualTo(LearningCurve.ToCsv(curve)), "runs must be repeatable");
        }

        private void Show(string sign)
        {
            meryt.Listen();
            meryt.Hear(sign, AtTheWell);
            meryt.Decide();
            meryt.WaitForAnswer();
        }

        private double Top() => meryt.Now.Beliefs[0].Probability;
    }
}
