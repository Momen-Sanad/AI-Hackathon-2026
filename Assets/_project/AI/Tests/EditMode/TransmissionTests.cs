using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class TransmissionTests
    {
        private const string Sign = "g_wave";
        private const string Variant = "p_001";

        private Tuning tuning;
        private List<Concept> concepts;
        private VillagerBrain meryt;
        private VillagerBrain amennakht;

        [SetUp]
        public void SetUp()
        {
            tuning = TestData.Tuning;
            concepts = Concept.ParseFile(TestData.Read("concepts.json"));
            meryt = NewVillager("meryt");
            amennakht = NewVillager("amennakht");
        }

        [Test]
        public void ThePlannedDemoWorks()
        {
            TeachMeryt();
            meryt.Teach(Sign, "water");
            amennakht.Watch(Sign);
            Assert.That(Belief(amennakht, Sign, "water"), Is.EqualTo(1.0 / 13).Within(0.001));

            var shared = WithMutation(0).Share(meryt, amennakht, "water", _ => Variant);
            Assert.That(shared.ShownGlyph, Is.EqualTo(Sign));
            Assert.That(shared.Mutated, Is.False);
            Assert.That(amennakht.Lexicon.Weight(Sign, "water"), Is.EqualTo(0.4 * 0.8).Within(1e-9));
            Assert.That(Belief(amennakht, Sign, "water"), Is.EqualTo(0.497).Within(0.01));
            Assert.That(amennakht.Now.State, Is.EqualTo(MindState.Learned));
            Assert.That(amennakht.Now.Beliefs[0].Concept, Is.EqualTo("water"));
        }

        [Test]
        public void TheLearnerGuessesBetterAfterwards()
        {
            // Beside the bread, a sign he never saw looks like it means bread.
            var bakery = new SceneContext(new[] { "bread" });
            Assert.That(amennakht.Interpret(Sign, bakery)[0].Concept, Is.EqualTo("bread"));
            TeachMeryt();
            WithMutation(0).Share(meryt, amennakht, "water", _ => Variant);
            Assert.That(amennakht.Interpret(Sign, bakery)[0].Concept, Is.EqualTo("water"));
        }

        [Test]
        public void NothingHappensWhenTheTeacherDoesNotKnowTheWord()
        {
            meryt.Lexicon.Hear(Sign, "water");
            Assert.That(Belief(meryt, Sign, "water"), Is.LessThan(tuning.Transmission.KnowThreshold));
            bool varied = false;
            var transmission = WithMutation(1);
            Assert.That(transmission.Share(meryt, amennakht, "water", _ => { varied = true; return Variant; }), Is.Null);
            Assert.That(transmission.Share(meryt, amennakht, "sun", _ => Variant), Is.Null);
            Assert.That(varied, Is.False);
            Assert.That(amennakht.Lexicon.KnownGlyphs, Is.Empty);
            Assert.That(amennakht.Now.State, Is.EqualTo(MindState.Idle));
        }

        [Test]
        public void ATeacherShowsTheirStrongestSign()
        {
            meryt.Lexicon.Teach("p_007", "water");
            meryt.Lexicon.Teach(Sign, "water");
            meryt.Lexicon.Teach(Sign, "water");
            Assert.That(WithMutation(0).SignFor(meryt, "water"), Is.EqualTo(Sign));
            Assert.That(WithMutation(0).SignFor(amennakht, "water"), Is.Null);
        }

        [Test]
        public void AMutationTeachesTheVariantInstead()
        {
            TeachMeryt();
            var shared = WithMutation(1).Share(meryt, amennakht, "water", _ => Variant);
            Assert.That(shared.Mutated, Is.True);
            Assert.That(shared.LearnedGlyph, Is.EqualTo(Variant));
            Assert.That(amennakht.Lexicon.Weight(Sign, "water"), Is.Zero);
            Assert.That(Belief(amennakht, Variant, "water"), Is.EqualTo(0.497).Within(0.01));
        }

        [Test]
        public void AFailedMutationKeepsTheOriginal()
        {
            TeachMeryt();
            Assert.That(WithMutation(1).Share(meryt, amennakht, "water", _ => null).Mutated, Is.False);
        }

        [Test]
        public void MutationsHappenAtTheDesignedRateAndAreRepeatable()
        {
            const int count = 20000;
            Assert.That(tuning.Transmission.MutationProbability, Is.EqualTo(0.05));
            var first = Mutations(count);
            Assert.That(first.Count(mutated => mutated) / (double)count, Is.EqualTo(0.05).Within(0.006));
            Assert.That(Mutations(count), Is.EqualTo(first));
            Assert.That(first.Take(10), Has.None.True, "the first few shares of the demo go well");
        }

        [Test]
        public void AVillagerCannotTeachThemselves() =>
            Assert.Throws<ArgumentException>(() => WithMutation(0).Share(meryt, meryt, "water", _ => null));

        [Test]
        public void VillagersOnlyShareWhenNobodyTalksToThem()
        {
            amennakht.Listen();
            Assert.Throws<InvalidOperationException>(() => amennakht.Watch(Sign));
            Assert.Throws<InvalidOperationException>(() => amennakht.Teach(Sign, "water"));
            amennakht.Leave();
            amennakht.Watch(Sign);
            amennakht.Listen();
            Assert.That(amennakht.Now.State, Is.EqualTo(MindState.Listening), "the player can always interrupt");
        }

        [TestCase(SeedGlyphs.Wave)]
        [TestCase(SeedGlyphs.Dome)]
        [TestCase(SeedGlyphs.RingDot)]
        [TestCase(SeedGlyphs.Figure)]
        [TestCase(SeedGlyphs.ThreeBars)]
        public void AVariantIsItsOwnSignAndLeavesTheOriginalAlone(string id)
        {
            var templates = GlyphTemplateFile.Parse(TestData.Read("glyph_templates.json"));
            var original = templates.Single(glyph => glyph.Id == id).Drawings[0];
            for (int seed = 0; seed < 8; seed++)
            {
                var recognizer = new PDollarRecognizer(tuning.Recognizer, templates);
                var variant = NewVariation(seed).Create(original, recognizer);
                Assert.That(variant, Is.Not.Null, $"seed {seed}");

                var result = recognizer.Identify(variant);
                Assert.That(result.Level, Is.EqualTo(RecognitionLevel.NewGlyph));
                Assert.That(result.BestScore, Is.GreaterThan(0.3), "the change is small");
                Assert.That(recognizer.Recognize(variant)[0].GlyphId, Is.EqualTo(result.GlyphId));
                Assert.That(recognizer.Recognize(original)[0].GlyphId, Is.EqualTo(id));
                Assert.That(GlyphTemplateFile.Write(new[] { Template(variant) }),
                    Is.EqualTo(GlyphTemplateFile.Write(new[] { Template(NewVariation(seed).Create(original,
                        new PDollarRecognizer(tuning.Recognizer, templates))) })), "repeatable");
            }
        }

        [Test]
        public void TheLexiconPrintsAsATable()
        {
            meryt.Lexicon.Teach(Sign, "water");
            string[] rows = meryt.Lexicon.ToTable().TrimEnd('\n').Split('\n');
            Assert.That(rows, Has.Length.EqualTo(2));
            Assert.That(rows[0], Does.Contain("water").And.Contain("many"));
            Assert.That(rows[1], Does.StartWith(Sign).And.Contain("0.33").And.Contain("0.06"));
        }

        /// <summary>Two lessons, as in the demo: with thirteen meanings one is not enough to pass a word on.</summary>
        private void TeachMeryt()
        {
            for (int lesson = 0; lesson < 2; lesson++)
                meryt.Lexicon.Teach(Sign, "water");
        }

        private static GlyphTemplates Template(IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            var template = new GlyphTemplates("g_test");
            template.Drawings.Add(drawing);
            return template;
        }

        private SignVariation NewVariation(int seed) =>
            new SignVariation(tuning.Transmission.Variation, tuning.Recognizer.NewGlyphThreshold, seed);

        private List<bool> Mutations(int count)
        {
            TeachMeryt();
            var transmission = new Transmission(tuning.Transmission);
            return Enumerable.Range(0, count)
                .Select(_ => transmission.Share(meryt, amennakht, "water", glyph => Variant).Mutated).ToList();
        }

        private static Transmission WithMutation(double probability)
        {
            string json = TestData.Read("tuning.json");
            string changed = json.Replace("\"mutationProbability\": 0.05", $"\"mutationProbability\": {probability}");
            Assert.That(changed, Is.Not.EqualTo(json));
            return new Transmission(Tuning.Parse(changed).Transmission);
        }

        private static double Belief(VillagerBrain villager, string sign, string concept) =>
            villager.Interpret(sign, SceneContext.Empty).Single(belief => belief.Concept == concept).Probability;

        private VillagerBrain NewVillager(string id) => new VillagerBrain(tuning,
            VillagerProfile.ParseFile(TestData.Read("villagers.json")).Single(profile => profile.Id == id), concepts);
    }
}
