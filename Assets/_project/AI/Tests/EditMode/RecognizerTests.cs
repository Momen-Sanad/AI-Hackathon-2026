using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    using Drawing = IReadOnlyList<IReadOnlyList<Point>>;

    public sealed class RecognizerTests
    {
        private static readonly string[] SeedIds =
        {
            SeedGlyphs.Wave, SeedGlyphs.Dome, SeedGlyphs.RingDot, SeedGlyphs.Figure, SeedGlyphs.ThreeBars,
            SeedGlyphs.OpenBox, SeedGlyphs.FlatBox, SeedGlyphs.Vase, SeedGlyphs.TwinLines, SeedGlyphs.Sprouts,
            SeedGlyphs.Roll, SeedGlyphs.Legs, SeedGlyphs.Eye
        };

        private Tuning tuning;
        private List<GlyphTemplates> templates;
        private PDollarRecognizer recognizer;

        [SetUp]
        public void SetUp()
        {
            tuning = TestData.Tuning;
            templates = GlyphTemplateFile.Parse(TestData.Read("glyph_templates.json"));
            recognizer = new PDollarRecognizer(tuning.Recognizer, templates);
        }

        [Test]
        public void ThresholdsMatchTheDesign()
        {
            Assert.That(tuning.Recognizer.SampleCount, Is.EqualTo(32));
            Assert.That(tuning.Recognizer.Epsilon, Is.EqualTo(0.5));
            Assert.That(tuning.Recognizer.NewGlyphThreshold, Is.EqualTo(0.65));
            Assert.That(tuning.Recognizer.ConfidentThreshold, Is.EqualTo(0.80));
        }

        [TestCaseSource(nameof(SeedIds))]
        public void IdenticalDrawingScoresOne(string id)
        {
            foreach (var drawing in Seed(id).Drawings)
            {
                var best = recognizer.Recognize(drawing)[0];
                Assert.That(best.GlyphId, Is.EqualTo(id));
                Assert.That(best.Score, Is.GreaterThan(0.999));
            }
        }

        [TestCaseSource(nameof(SeedIds))]
        public void MovedAndResizedDrawingScoresOne(string id)
        {
            foreach (var drawing in Seed(id).Drawings)
            {
                var best = recognizer.Recognize(Change(drawing, p => new Point(p.X * 3.7 + 412, p.Y * 3.7 - 95)))[0];
                Assert.That(best.GlyphId, Is.EqualTo(id));
                // Rounding can move a point of a drawing with many strokes to the next stroke.
                Assert.That(best.Score, Is.GreaterThan(0.95));
            }
        }

        [Test]
        public void SlightlyRotatedDrawingIsStillTheTopMatch(
            [ValueSource(nameof(SeedIds))] string id, [Values(-20, -10, 10, 20)] double degrees)
        {
            double angle = degrees * Math.PI / 180;
            foreach (var drawing in Seed(id).Drawings)
            {
                var turned = Change(drawing, p => new Point(p.X * Math.Cos(angle) - p.Y * Math.Sin(angle),
                    p.X * Math.Sin(angle) + p.Y * Math.Cos(angle)));
                var best = recognizer.Recognize(turned)[0];
                Assert.That(best.GlyphId, Is.EqualTo(id));
                Assert.That(best.Score, Is.GreaterThan(tuning.Recognizer.NewGlyphThreshold));
            }
        }

        [TestCaseSource(nameof(SeedIds))]
        public void SeedSignsAreNeverMistakenForEachOther(string id)
        {
            foreach (var drawing in Seed(id).Drawings)
            {
                var runnerUp = recognizer.Recognize(drawing)[1];
                // With thirteen signs some shapes are related, such as a dome and a flat box. The right one scores 1.
                Assert.That(runnerUp.Score, Is.LessThan(0.9), runnerUp.ToString());
            }
        }

        [TestCaseSource(nameof(SeedIds))]
        public void DirectionAndStrokeOrderDoNotMatter(string id)
        {
            foreach (var drawing in Seed(id).Drawings)
            {
                Drawing backwards = drawing.Reverse().Select(s => (IReadOnlyList<Point>)s.Reverse().ToList()).ToList();
                var best = recognizer.Recognize(backwards)[0];
                Assert.That(best.GlyphId, Is.EqualTo(id));
                // Not exactly 1: the greedy matching visits the points in a different order.
                Assert.That(best.Score, Is.GreaterThanOrEqualTo(tuning.Recognizer.ConfidentThreshold));
            }
        }

        [TestCaseSource(nameof(SeedIds))]
        public void ShakyHandIsRecognised(string id)
        {
            var hand = new HandNoise(tuning.HandNoise, 7);
            var drawings = Seed(id).Drawings;
            int correct = 0;
            const int tries = 200;
            for (int i = 0; i < tries; i++)
            {
                var best = recognizer.Recognize(hand.Redraw(drawings[i % drawings.Count]))[0];
                if (best.GlyphId == id && best.Score >= tuning.Recognizer.NewGlyphThreshold)
                    correct++;
            }
            Assert.That(correct, Is.GreaterThanOrEqualTo(tries * 0.95));
        }

        [TestCase(8, 2)]
        [TestCase(20, 2)]
        [TestCase(12, 3)]
        [TestCase(30, 3)]
        [TestCase(8, 8)]
        public void AnyLooseWaveIsTheWaveSign(double height, int humps)
        {
            // These curves are not in the template file. The demo starts with this sign.
            var wave = Enumerable.Range(0, 80).Select(i => new Point(i, height * 0.8
                * Math.Sin(2 * Math.PI * humps * i / 79.0))).ToList();
            var result = recognizer.Identify(new[] { wave });
            Assert.That(result.GlyphId, Is.EqualTo(SeedGlyphs.Wave), string.Join(", ", result.Ranked));
        }

        [Test]
        public void ScribbleBecomesANewSignAndIsRememberedInOneShot()
        {
            var hand = new HandNoise(tuning.HandNoise, 3);
            int invented = 0;
            for (int i = 0; i < 20; i++)
            {
                // Each scribble meets a fresh recognizer. A few look like a known sign by chance: see the next test.
                recognizer = new PDollarRecognizer(tuning.Recognizer, templates);
                var scribble = hand.Scribble(12);
                var first = recognizer.Identify(scribble);
                if (first.Level != RecognitionLevel.NewGlyph)
                    continue;

                invented++;
                Assert.That(SeedIds, Does.Not.Contain(first.GlyphId));
                Assert.That(first.BestScore, Is.LessThan(tuning.Recognizer.NewGlyphThreshold));
                var again = recognizer.Identify(Change(scribble, p => new Point(p.X * 2 + 5, p.Y * 2)));
                Assert.That(again.Level, Is.EqualTo(RecognitionLevel.Confident));
                Assert.That(again.GlyphId, Is.EqualTo(first.GlyphId));
            }
            Assert.That(invented, Is.GreaterThanOrEqualTo(15));
        }

        [Test]
        public void MostScribblesAreNew()
        {
            var hand = new HandNoise(tuning.HandNoise, 11);
            int invented = Enumerable.Range(0, 200).Count(_ =>
                recognizer.Recognize(hand.Scribble(12))[0].Score < tuning.Recognizer.NewGlyphThreshold);
            Assert.That(invented, Is.GreaterThanOrEqualTo(180));
        }

        [Test]
        public void InventedSignsGetDifferentIds()
        {
            var plus = new[] { Line(50, 0, 50, 100), Line(0, 50, 100, 50) };
            var triangle = new[] { Line(0, 0, 50, 90, 100, 0, 0, 0) };
            var one = recognizer.Identify(plus);
            var two = recognizer.Identify(triangle);
            Assert.That(one.Level, Is.EqualTo(RecognitionLevel.NewGlyph));
            Assert.That(two.Level, Is.EqualTo(RecognitionLevel.NewGlyph));
            Assert.That(one.GlyphId, Is.Not.EqualTo(two.GlyphId));
        }

        [Test]
        public void AdaptsToThePlayersHandButKeepsTheOriginals()
        {
            // A tall, narrow loaf that the templates only half recognise.
            var loaf = new[] { Line(0, 0, 8, 60, 25, 82, 42, 60, 50, 0, 0, 0) };
            double before = Score(loaf, SeedGlyphs.Dome);
            recognizer.Learn(SeedGlyphs.Dome, loaf);
            Assert.That(Score(loaf, SeedGlyphs.Dome), Is.GreaterThan(before).And.GreaterThan(0.999));

            var hand = new HandNoise(tuning.HandNoise, 2);
            for (int i = 0; i < tuning.Recognizer.MaxLearnedExamples; i++)
                recognizer.Learn(SeedGlyphs.Dome, hand.Redraw(Seed(SeedGlyphs.Dome).Drawings[0]));
            Assert.That(Score(loaf, SeedGlyphs.Dome), Is.LessThan(0.999), "the oldest learned drawing is dropped");
            foreach (var original in Seed(SeedGlyphs.Dome).Drawings)
                Assert.That(Score(original, SeedGlyphs.Dome), Is.GreaterThan(0.999));
        }

        [Test]
        public void RecognizeNeverLearns()
        {
            recognizer.Recognize(new HandNoise(tuning.HandNoise, 3).Scribble(12));
            Assert.That(recognizer.GlyphIds, Is.EquivalentTo(SeedIds));
        }

        [Test]
        public void EmptyPaperAndSingleDotsAreIgnored()
        {
            Drawing empty = new List<IReadOnlyList<Point>>();
            Drawing dot = new[] { Line(5, 5, 5, 5) };
            Assert.That(recognizer.Identify(empty).Level, Is.EqualTo(RecognitionLevel.NoInk));
            Assert.That(recognizer.Identify(null).Level, Is.EqualTo(RecognitionLevel.NoInk));
            Assert.That(recognizer.Identify(dot).Level, Is.EqualTo(RecognitionLevel.NoInk));
            Assert.That(recognizer.GlyphIds, Is.EquivalentTo(SeedIds));
        }

        [Test]
        public void ResamplingKeepsEveryStrokeIncludingDots()
        {
            var ring = Seed(SeedGlyphs.RingDot).Drawings[0];
            var gesture = Gesture.FromStrokes(ring, 32);
            Assert.That(gesture.Cloud.Count, Is.EqualTo(32));
            Assert.That(gesture.Cloud.Count(p => Math.Abs(p.X) < 0.05 && Math.Abs(p.Y) < 0.05), Is.EqualTo(1));
            Assert.That(gesture.Cloud.Average(p => p.X), Is.EqualTo(0).Within(1e-9));

            var manyStrokes = Enumerable.Range(0, 50).Select(i => Line(i, 0, i, 10 + i)).ToList();
            Assert.That(Gesture.FromStrokes(manyStrokes, 32).Cloud.Count, Is.EqualTo(32));
        }

        [Test]
        public void TemplateFileSurvivesSavingAndLoading()
        {
            string saved = GlyphTemplateFile.Write(templates);
            var loaded = GlyphTemplateFile.Parse(saved);
            Assert.That(GlyphTemplateFile.Write(loaded), Is.EqualTo(saved));
            Assert.That(loaded.Select(glyph => glyph.Id), Is.EqualTo(templates.Select(glyph => glyph.Id)));
        }

        [Test]
        public void ButtonClicksOutsideThePaperAreDropped()
        {
            var drawing = new[] { Line(150, 10, 150, 10), Line(10, 10, 50, 50, 120, 50, 60, 60), Line(50, 50) };
            var kept = StrokeClip.Inside(drawing, 0, 0, 100, 100);
            Assert.That(kept.Select(stroke => stroke.Count), Is.EqualTo(new[] { 2, 1, 1 }));
        }

        private double Score(Drawing drawing, string id) =>
            recognizer.Recognize(drawing).Single(result => result.GlyphId == id).Score;

        private GlyphTemplates Seed(string id) => templates.Single(glyph => glyph.Id == id);

        private static IReadOnlyList<Point> Line(params double[] xy) =>
            Enumerable.Range(0, xy.Length / 2).Select(i => new Point(xy[2 * i], xy[2 * i + 1])).ToList();

        private static Drawing Change(Drawing drawing, Func<Point, Point> change) =>
            drawing.Select(stroke => (IReadOnlyList<Point>)stroke.Select(change).ToList()).ToList();
    }
}
