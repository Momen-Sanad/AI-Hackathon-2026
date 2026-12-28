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
        private readonly RecognizerTuning tuning;
        private readonly Dictionary<string, List<Gesture>> glyphs = new Dictionary<string, List<Gesture>>();
        private readonly Dictionary<string, Queue<Gesture>> learned = new Dictionary<string, Queue<Gesture>>();
        /// <summary>The signs that came up in this game, in order, each with the drawing it began with.</summary>
        private readonly List<string> invented = new List<string>();

        public IReadOnlyCollection<string> GlyphIds => glyphs.Keys;

        /// <summary>
        /// What the IDs of new signs begin with. With two players, the guest's game takes another one, so that the two
        /// never give one ID to two signs.
        /// </summary>
        public string InventedPrefix { get; set; } = "p_";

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

        /// <summary>
        /// A sign that came up in the other player's game. It is listed with the signs of this game, so that a save keeps
        /// it. Returns false when the sign is known already, or the drawing has no usable ink.
        /// </summary>
        public bool Adopt(string id, IReadOnlyList<IReadOnlyList<Point>> strokes)
        {
            if (id != null && glyphs.ContainsKey(id) || !AddTemplate(id, strokes))
                return false;
            invented.Add(id);
            return true;
        }

        /// <summary>
        /// Adapts to the player's hand after a confirmed drawing. Only the newest few are kept, and the original
        /// templates are never dropped. The limit comes from Mohammed Soliman's PointCloudRecognizer.
        /// </summary>
        public void Learn(string glyphId, IReadOnlyList<IReadOnlyList<Point>> strokes)
        {
            if (!glyphs.TryGetValue(glyphId, out var examples))
                throw new ArgumentException($"Unknown glyph \"{glyphId}\".", nameof(glyphId));
            var gesture = Gesture.FromStrokes(strokes, tuning.SampleCount);
            if (gesture == null || tuning.MaxLearnedExamples == 0)
                return;

            if (!learned.TryGetValue(glyphId, out var recent))
                learned.Add(glyphId, recent = new Queue<Gesture>());
            if (recent.Count == tuning.MaxLearnedExamples)
                examples.Remove(recent.Dequeue());
            recent.Enqueue(gesture);
            examples.Add(gesture);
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
                    .Min(template => tilted.Min(candidate => Distance(candidate, template))))))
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
            if (!AddTemplate(id, strokes))
                return new Recognition(RecognitionLevel.NoInk, null, ranked);
            invented.Add(id);
            return new Recognition(RecognitionLevel.NewGlyph, id, ranked);
        }

        /// <summary>What this game added to the templates, for <see cref="StorySave"/>.</summary>
        internal void Write(JsonText json)
        {
            json.Open('{').Name("invented").Open('{');
            foreach (string id in invented)
                SaveText.Points(json.Name(id), glyphs[id][0].Samples);
            json.Close('}').Name("learned").Open('{');
            foreach (var sign in learned)
            {
                json.Name(sign.Key).Open('[');
                foreach (var gesture in sign.Value)
                    SaveText.Points(json, gesture.Samples);
                json.Close(']');
            }
            json.Close('}').Close('}');
        }

        /// <summary>Only for a recognizer that has seen nothing yet.</summary>
        internal void Read(JsonValue json)
        {
            foreach (var sign in json["invented"].Members)
            {
                if (glyphs.ContainsKey(sign.Key))
                    throw new AIDataException($"The save invents the sign \"{sign.Key}\" twice.");
                glyphs.Add(sign.Key, new List<Gesture> { ReadGesture(sign.Value) });
                invented.Add(sign.Key);
            }
            foreach (var sign in json["learned"].Members)
            {
                if (!glyphs.TryGetValue(sign.Key, out var examples))
                    throw new AIDataException($"The save has learned the unknown sign \"{sign.Key}\".");
                var recent = new Queue<Gesture>(sign.Value.Items.Select(ReadGesture));
                learned.Add(sign.Key, recent);
                examples.AddRange(recent);
            }
        }

        private Gesture ReadGesture(JsonValue json)
        {
            var points = SaveText.ReadPoints(json);
            // Matching compares point by point, so another number of points cannot be used.
            return points.Count == tuning.SampleCount ? Gesture.FromSamples(points)
                : throw new AIDataException($"The save has a drawing of {points.Count} points.");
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
        private double Distance(Gesture first, Gesture second)
        {
            int count = first.Points.Length;
            int step = Math.Max(1, (int)Math.Floor(Math.Pow(count, 1 - tuning.Epsilon)));
            // The weights below always add up to (count + 1) / 2, so dividing by that gives a mean distance.
            double totalWeight = (count + 1) / 2.0;
            double best = double.MaxValue;
            for (int start = 0; start < count; start += step)
            {
                best = Math.Min(best, CloudDistance(first.Points, second.Points, start, best));
                best = Math.Min(best, CloudDistance(second.Points, first.Points, start, best));
            }
            return best / totalWeight;
        }

        /// <summary>Stops early once the sum passes the limit, because that alignment can no longer win.</summary>
        private static double CloudDistance(Point[] a, Point[] b, int start, double limit)
        {
            int count = a.Length;
            var matched = new bool[count];
            double sum = 0;
            for (int offset = 0; offset < count && sum < limit; offset++)
            {
                var point = a[(start + offset) % count];
                int nearest = -1;
                double shortest = double.MaxValue;
                for (int j = 0; j < count; j++)
                {
                    if (matched[j])
                        continue;
                    double dx = point.X - b[j].X;
                    double dy = point.Y - b[j].Y;
                    double squared = dx * dx + dy * dy;
                    if (squared < shortest)
                    {
                        shortest = squared;
                        nearest = j;
                    }
                }
                matched[nearest] = true;

                // Early matches have more free partners, so they are trusted more.
                sum += (1 - (double)offset / count) * Math.Sqrt(shortest);
            }
            return sum;
        }
    }
}
