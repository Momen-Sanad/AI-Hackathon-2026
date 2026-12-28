using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>
    /// A multi-stroke drawing reduced to a fixed number of points. Stroke order and direction are
    /// forgotten here: only the cloud of points matters to the $P recognizer.
    /// </summary>
    public sealed class Gesture
    {
        private readonly Point[] resampled;

        /// <summary>The points scaled to a unit box (aspect ratio kept) and centred on their centroid.</summary>
        public IReadOnlyList<Point> Cloud => Points;
        internal readonly Point[] Points;

        private Gesture(Point[] resampled)
        {
            this.resampled = resampled;
            Points = Normalize(resampled);
        }

        /// <summary>The points before they are scaled, for <see cref="StorySave"/>.</summary>
        internal IReadOnlyList<Point> Samples => resampled;

        internal static Gesture FromSamples(IEnumerable<Point> samples) => new Gesture(samples.ToArray());

        /// <summary>Returns null when there is nothing to recognise: no points, or one single dot.</summary>
        public static Gesture FromStrokes(IReadOnlyList<IReadOnlyList<Point>> strokes, int sampleCount)
        {
            if (sampleCount < 2)
                throw new ArgumentOutOfRangeException(nameof(sampleCount));

            var drawn = strokes?.Where(stroke => stroke != null && stroke.Count > 0).ToList();
            if (drawn == null || drawn.Count == 0 || Size(drawn.SelectMany(stroke => stroke)) <= 0)
                return null;
            return new Gesture(Resample(drawn, sampleCount));
        }

        public Gesture Rotated(double degrees)
        {
            if (degrees == 0)
                return this;

            double angle = degrees * Math.PI / 180;
            double cos = Math.Cos(angle);
            double sin = Math.Sin(angle);
            return new Gesture(resampled
                .Select(p => new Point(p.X * cos - p.Y * sin, p.X * sin + p.Y * cos)).ToArray());
        }

        /// <summary>
        /// Spreads the samples over the strokes by length. Unlike the original paper, every stroke keeps at
        /// least one sample, otherwise zero-length strokes (the dot inside the sun sign) would vanish.
        /// </summary>
        private static Point[] Resample(List<IReadOnlyList<Point>> strokes, int count)
        {
            var lengths = strokes.Select(Length).ToList();
            if (strokes.Count > count)
            {
                var longest = Enumerable.Range(0, strokes.Count).OrderByDescending(i => lengths[i]).ThenBy(i => i)
                    .Take(count).ToList();
                strokes = longest.Select(i => strokes[i]).ToList();
                lengths = longest.Select(i => lengths[i]).ToList();
            }

            int spare = count - strokes.Count;
            double total = lengths.Sum();
            var exact = lengths.Select(length => total > 0 ? spare * length / total : (double)spare / strokes.Count)
                .ToList();
            var samples = exact.Select(share => 1 + (int)Math.Floor(share)).ToList();
            int missing = count - samples.Sum();
            foreach (int i in Enumerable.Range(0, strokes.Count)
                         .OrderByDescending(i => exact[i] - Math.Floor(exact[i])).ThenBy(i => i).Take(missing))
                samples[i]++;

            var result = new List<Point>(count);
            for (int i = 0; i < strokes.Count; i++)
                AddSamples(strokes[i], lengths[i], samples[i], result);
            return result.ToArray();
        }

        private static void AddSamples(IReadOnlyList<Point> stroke, double length, int count, List<Point> result)
        {
            if (count == 1 || length <= 0)
            {
                var middle = PointAt(stroke, length / 2);
                for (int i = 0; i < count; i++)
                    result.Add(middle);
                return;
            }

            for (int i = 0; i < count; i++)
                result.Add(PointAt(stroke, length * i / (count - 1)));
        }

        private static Point PointAt(IReadOnlyList<Point> stroke, double distance)
        {
            for (int i = 1; i < stroke.Count; i++)
            {
                double step = stroke[i - 1].DistanceTo(stroke[i]);
                if (step > 0 && distance <= step)
                    return Point.Lerp(stroke[i - 1], stroke[i], distance / step);
                distance -= step;
            }
            return stroke[stroke.Count - 1];
        }

        private static double Length(IReadOnlyList<Point> stroke)
        {
            double length = 0;
            for (int i = 1; i < stroke.Count; i++)
                length += stroke[i - 1].DistanceTo(stroke[i]);
            return length;
        }

        private static Point[] Normalize(Point[] points)
        {
            double size = Size(points);
            if (size <= 0)
                size = 1;
            double centreX = points.Average(p => p.X);
            double centreY = points.Average(p => p.Y);
            return points.Select(p => new Point((p.X - centreX) / size, (p.Y - centreY) / size)).ToArray();
        }

        private static double Size(IEnumerable<Point> points)
        {
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (var point in points)
            {
                minX = Math.Min(minX, point.X);
                minY = Math.Min(minY, point.Y);
                maxX = Math.Max(maxX, point.X);
                maxY = Math.Max(maxY, point.Y);
            }
            return Math.Max(maxX - minX, maxY - minY);
        }
    }
}
