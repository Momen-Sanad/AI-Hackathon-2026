using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Thoth.AI
{
    public readonly struct GlyphScore
    {
        public readonly string GlyphId;
        public readonly double Score;

        public GlyphScore(string glyphId, double score)
        {
            GlyphId = glyphId;
            Score = score;
        }

        public override string ToString() => $"{GlyphId} {Score.ToString("0.00", CultureInfo.InvariantCulture)}";
    }

    public enum RecognitionLevel
    {
        /// <summary>Nothing usable was drawn.</summary>
        NoInk,
        /// <summary>No known sign is close enough: the player invented this one.</summary>
        NewGlyph,
        Unsure,
        Confident
    }

    public sealed class Recognition
    {
        public RecognitionLevel Level { get; }
        /// <summary>The sign the drawing stands for. A fresh ID when <see cref="Level"/> is NewGlyph.</summary>
        public string GlyphId { get; }
        /// <summary>Scores against the signs known before this drawing, best first.</summary>
        public IReadOnlyList<GlyphScore> Ranked { get; }
        public double BestScore => Ranked.Count > 0 ? Ranked[0].Score : 0;

        internal Recognition(RecognitionLevel level, string glyphId, IReadOnlyList<GlyphScore> ranked)
        {
            Level = level;
            GlyphId = glyphId;
            Ranked = ranked;
        }
    }

    /// <summary>
    /// The $P point-cloud recognizer (Vatavu, Anthony and Wobbrock, 2012). It knows shapes only. What a shape
    /// means is learned separately by each villager, so glyph IDs describe the drawing and never the meaning.
    /// </summary>
    public sealed class PDollarRecognizer
    {
        private const string InventedPrefix = "p_";

        private readonly RecognizerTuning tuning;
        private readonly Dictionary<string, List<Gesture>> glyphs = new Dictionary<string, List<Gesture>>();

        public IReadOnlyCollection<string> GlyphIds => glyphs.Keys;

        public PDollarRecognizer(RecognizerTuning tuning, IEnumerable<GlyphTemplates> templates = null)
        {
            this.tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            foreach (var glyph in templates ?? Enumerable.Empty<GlyphTemplates>())
            foreach (var drawing in glyph.Drawings)
                AddTemplate(glyph.Id, drawing);
        }

        /// <summary>Teaches one more example of a sign. Returns false when the drawing has no usable ink.</summary>
        public bool AddTemplate(string glyphId, IReadOnlyList<IReadOnlyList<Point>> strokes)
        {
            if (string.IsNullOrEmpty(glyphId))
                throw new ArgumentException("A glyph needs an ID.", nameof(glyphId));

            var gesture = Gesture.FromStrokes(strokes, tuning.SampleCount);
            if (gesture == null)
                return false;

            if (!glyphs.TryGetValue(glyphId, out var examples))
                glyphs.Add(glyphId, examples = new List<Gesture>());
            examples.Add(gesture);
            return true;
        }

        /// <summary>Scores the drawing against every known sign, best first. Changes nothing.</summary>
        public IReadOnlyList<GlyphScore> Recognize(IReadOnlyList<IReadOnlyList<Point>> strokes)
        {
            var gesture = Gesture.FromStrokes(strokes, tuning.SampleCount);
            if (gesture == null)
                return Array.Empty<GlyphScore>();

            // $P is not rotation invariant, so a few small tilts are tried as well.
            var tilted = tuning.RotationSearchDegrees.Select(gesture.Rotated).ToList();
            return glyphs
                .Select(glyph => new GlyphScore(glyph.Key, ToScore(glyph.Value
                    .Min(template => tilted.Min(candidate => Distance(candidate.Cloud, template.Cloud))))))
                .OrderByDescending(result => result.Score).ThenBy(result => result.GlyphId, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>Decides which sign was drawn, and learns the drawing as a new sign when none is close.</summary>
        public Recognition Identify(IReadOnlyList<IReadOnlyList<Point>> strokes)
        {
            var ranked = Recognize(strokes);
            double best = ranked.Count > 0 ? ranked[0].Score : 0;
            if (ranked.Count > 0 && best >= tuning.NewGlyphThreshold)
                return new Recognition(best >= tuning.ConfidentThreshold
                    ? RecognitionLevel.Confident
                    : RecognitionLevel.Unsure, ranked[0].GlyphId, ranked);

            string id = NextInventedId();
            return AddTemplate(id, strokes)
                ? new Recognition(RecognitionLevel.NewGlyph, id, ranked)
                : new Recognition(RecognitionLevel.NoInk, null, ranked);
        }

        private string NextInventedId()
        {
            for (int number = 1; ; number++)
            {
                string id = InventedPrefix + number.ToString("000", CultureInfo.InvariantCulture);
                if (!glyphs.ContainsKey(id))
                    return id;
            }
        }

        /// <summary>Turns the mean matched distance into 0 to 1, where 1 is a perfect match.</summary>
        private double ToScore(double distance)
        {
            double relative = distance / tuning.DistanceScale;
            return Math.Exp(-relative * relative);
        }

        /// <summary>Greedy cloud match: the cheapest alignment over several starting points, both ways round.</summary>
        private double Distance(IReadOnlyList<Point> a, IReadOnlyList<Point> b)
        {
            int count = a.Count;
            int step = Math.Max(1, (int)Math.Floor(Math.Pow(count, 1 - tuning.Epsilon)));
            double best = double.MaxValue;
            for (int start = 0; start < count; start += step)
                best = Math.Min(best, Math.Min(CloudDistance(a, b, start), CloudDistance(b, a, start)));
            return best;
        }

        private static double CloudDistance(IReadOnlyList<Point> a, IReadOnlyList<Point> b, int start)
        {
            int count = a.Count;
            var matched = new bool[count];
            double sum = 0;
            double weights = 0;
            for (int offset = 0; offset < count; offset++)
            {
                var point = a[(start + offset) % count];
                int nearest = -1;
                double shortest = double.MaxValue;
                for (int j = 0; j < count; j++)
                {
                    if (matched[j])
                        continue;
                    double distance = point.DistanceTo(b[j]);
                    if (distance < shortest)
                    {
                        shortest = distance;
                        nearest = j;
                    }
                }
                matched[nearest] = true;

                // Early matches have more free partners, so they are trusted more.
                double weight = 1 - (double)offset / count;
                sum += weight * shortest;
                weights += weight;
            }
            return sum / weights;
        }
    }
}
