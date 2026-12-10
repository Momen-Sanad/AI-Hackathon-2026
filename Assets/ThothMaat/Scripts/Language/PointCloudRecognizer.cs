using System;
using System.Collections.Generic;

namespace EgyptianVillage.AI
{
    public struct Point2D
    {
        public double X { get; private set; }
        public double Y { get; private set; }

        public Point2D(double x, double y)
        {
            X = x;
            Y = y;
        }
    }

    public enum SignMatchStatus
    {
        Match,
        PossibleMatch,
        NewSign
    }

    public sealed class SignRecognition
    {
        public SignMatchStatus Status { get; private set; }
        public string SignId { get; private set; }
        public double Similarity { get; private set; }

        internal SignRecognition(SignMatchStatus status, string signId, double similarity)
        {
            Status = status;
            SignId = signId;
            Similarity = similarity;
        }
    }

    /// <summary>
    /// A $P-style point-cloud recognizer. It compares a drawing with registered
    /// sign examples and returns the closest sign and its similarity score.
    /// </summary>
    public sealed class PointCloudRecognizer
    {
        private const int SampleCount = 64;
        private const int MaxExemplarsPerSign = 5;
        private const double Epsilon = 0.000001;

        private readonly Dictionary<string, List<Point2D[]>> exemplars =
            new Dictionary<string, List<Point2D[]>>(StringComparer.Ordinal);

        private readonly double sameSignThreshold;
        private readonly double possibleSignThreshold;

        public int TemplateCount
        {
            get
            {
                int count = 0;
                foreach (List<Point2D[]> signExamples in exemplars.Values)
                    count += signExamples.Count;
                return count;
            }
        }

        public PointCloudRecognizer(
            double sameSignThreshold = 0.80,
            double possibleSignThreshold = 0.65)
        {
            if (sameSignThreshold <= possibleSignThreshold ||
                sameSignThreshold > 1.0 ||
                possibleSignThreshold < 0.0)
                throw new ArgumentOutOfRangeException(
                    nameof(sameSignThreshold),
                    "Thresholds must satisfy 0 <= possible < same <= 1.");

            this.sameSignThreshold = sameSignThreshold;
            this.possibleSignThreshold = possibleSignThreshold;
        }

        public void AddTemplate(string signId, IList<Point2D[]> strokes)
        {
            if (string.IsNullOrWhiteSpace(signId))
                throw new ArgumentException("A sign ID is required.", nameof(signId));

            Point2D[] points = Prepare(strokes);

            if (!exemplars.TryGetValue(signId, out List<Point2D[]> signExamples))
            {
                signExamples = new List<Point2D[]>();
                exemplars.Add(signId, signExamples);
            }

            if (signExamples.Count == MaxExemplarsPerSign)
                signExamples.RemoveAt(0);

            signExamples.Add(points);
        }

        public SignRecognition Recognize(IList<Point2D[]> strokes)
        {
            Point2D[] candidate = Prepare(strokes);
            string bestSignId = null;
            double bestSimilarity = 0.0;

            foreach (KeyValuePair<string, List<Point2D[]>> entry in exemplars)
            {
                foreach (Point2D[] example in entry.Value)
                {
                    double similarity = Similarity(candidate, example);
                    if (similarity > bestSimilarity)
                    {
                        bestSimilarity = similarity;
                        bestSignId = entry.Key;
                    }
                }
            }

            if (bestSimilarity >= sameSignThreshold)
                return new SignRecognition(SignMatchStatus.Match, bestSignId, bestSimilarity);

            if (bestSimilarity >= possibleSignThreshold)
                return new SignRecognition(SignMatchStatus.PossibleMatch, bestSignId, bestSimilarity);

            return new SignRecognition(SignMatchStatus.NewSign, null, bestSimilarity);
        }

        private static Point2D[] Prepare(IList<Point2D[]> strokes)
        {
            if (strokes == null)
                throw new ArgumentNullException(nameof(strokes));

            var validStrokes = new List<Point2D[]>();
            var lengths = new List<double>();
            double totalLength = 0.0;

            foreach (Point2D[] stroke in strokes)
            {
                if (stroke == null || stroke.Length == 0)
                    continue;

                double length = PathLength(stroke);
                validStrokes.Add(stroke);
                lengths.Add(length);
                totalLength += length;
            }

            if (validStrokes.Count == 0)
                throw new ArgumentException("At least one non-empty stroke is required.", nameof(strokes));

            if (validStrokes.Count > SampleCount)
                throw new ArgumentException("The drawing has too many separate strokes.", nameof(strokes));

            int[] allocations = AllocateSamples(lengths, totalLength);
            var sampled = new List<Point2D>(SampleCount);

            for (int i = 0; i < validStrokes.Count; i++)
                sampled.AddRange(ResampleStroke(validStrokes[i], allocations[i]));

            while (sampled.Count < SampleCount)
                sampled.Add(sampled[sampled.Count - 1]);

            if (sampled.Count > SampleCount)
                sampled.RemoveRange(SampleCount, sampled.Count - SampleCount);

            return Normalize(sampled);
        }

        private static int[] AllocateSamples(IList<double> lengths, double totalLength)
        {
            int[] allocations = new int[lengths.Count];
            int remaining = SampleCount - lengths.Count;

            for (int i = 0; i < allocations.Length; i++)
                allocations[i] = 1;

            if (remaining == 0)
                return allocations;

            double totalWeight = totalLength > Epsilon ? totalLength : lengths.Count;
            var fractions = new double[lengths.Count];
            int assigned = 0;

            for (int i = 0; i < lengths.Count; i++)
            {
                double weight = totalLength > Epsilon ? lengths[i] : 1.0;
                double exactShare = remaining * weight / totalWeight;
                int wholeShare = (int)Math.Floor(exactShare);

                allocations[i] += wholeShare;
                fractions[i] = exactShare - wholeShare;
                assigned += wholeShare;
            }

            int leftovers = remaining - assigned;
            while (leftovers > 0)
            {
                int bestIndex = 0;

                for (int i = 1; i < fractions.Length; i++)
                {
                    if (fractions[i] > fractions[bestIndex])
                        bestIndex = i;
                }

                allocations[bestIndex]++;
                fractions[bestIndex] = -1.0;
                leftovers--;
            }

            return allocations;
        }

        private static List<Point2D> ResampleStroke(Point2D[] stroke, int count)
        {
            var result = new List<Point2D>(count);

            if (count == 1 || stroke.Length == 1)
            {
                for (int i = 0; i < count; i++)
                    result.Add(stroke[0]);

                return result;
            }

            var cumulative = new double[stroke.Length];
            for (int i = 1; i < stroke.Length; i++)
                cumulative[i] = cumulative[i - 1] + Distance(stroke[i - 1], stroke[i]);

            double pathLength = cumulative[cumulative.Length - 1];
            if (pathLength <= Epsilon)
            {
                for (int i = 0; i < count; i++)
                    result.Add(stroke[0]);

                return result;
            }

            int segment = 1;
            for (int i = 0; i < count; i++)
            {
                double target = pathLength * i / (count - 1);

                while (segment < cumulative.Length - 1 && cumulative[segment] < target)
                    segment++;

                double segmentLength = cumulative[segment] - cumulative[segment - 1];
                double t = segmentLength <= Epsilon
                    ? 0.0
                    : (target - cumulative[segment - 1]) / segmentLength;

                result.Add(new Point2D(
                    stroke[segment - 1].X + (stroke[segment].X - stroke[segment - 1].X) * t,
                    stroke[segment - 1].Y + (stroke[segment].Y - stroke[segment - 1].Y) * t));
            }

            return result;
        }

        private static Point2D[] Normalize(IList<Point2D> points)
        {
            double minX = points[0].X;
            double maxX = points[0].X;
            double minY = points[0].Y;
            double maxY = points[0].Y;
            double centerX = 0.0;
            double centerY = 0.0;

            foreach (Point2D point in points)
            {
                minX = Math.Min(minX, point.X);
                maxX = Math.Max(maxX, point.X);
                minY = Math.Min(minY, point.Y);
                maxY = Math.Max(maxY, point.Y);
                centerX += point.X;
                centerY += point.Y;
            }

            centerX /= points.Count;
            centerY /= points.Count;

            double scale = Math.Max(maxX - minX, maxY - minY);
            if (scale <= Epsilon)
                scale = 1.0;

            var normalized = new Point2D[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                normalized[i] = new Point2D(
                    (points[i].X - centerX) / scale,
                    (points[i].Y - centerY) / scale);
            }

            return normalized;
        }

        private static double Similarity(Point2D[] first, Point2D[] second)
        {
            double distance = Math.Min(
                GreedyCloudMatch(first, second),
                GreedyCloudMatch(second, first));

            double maximumDistance = first.Length * Math.Sqrt(2.0);
            return Math.Max(0.0, 1.0 - distance / maximumDistance);
        }

        private static double GreedyCloudMatch(Point2D[] first, Point2D[] second)
        {
            int step = Math.Max(1, (int)Math.Floor(Math.Pow(first.Length, 0.5)));
            double minimum = double.MaxValue;

            for (int start = 0; start < first.Length; start += step)
            {
                double distance = CloudDistance(first, second, start);
                if (distance < minimum)
                    minimum = distance;

                distance = CloudDistance(second, first, start);
                if (distance < minimum)
                    minimum = distance;
            }

            return minimum;
        }

        private static double CloudDistance(Point2D[] first, Point2D[] second, int start)
        {
            var matched = new bool[second.Length];
            double sum = 0.0;
            int index = start;

            do
            {
                int nearest = -1;
                double nearestDistance = double.MaxValue;

                for (int i = 0; i < second.Length; i++)
                {
                    if (matched[i])
                        continue;

                    double distance = Distance(first[index], second[i]);
                    if (distance < nearestDistance)
                    {
                        nearestDistance = distance;
                        nearest = i;
                    }
                }

                matched[nearest] = true;
                double weight = 1.0 - (double)((index - start + first.Length) % first.Length) / first.Length;
                sum += weight * nearestDistance;
                index = (index + 1) % first.Length;
            }
            while (index != start);

            return sum;
        }

        private static double PathLength(Point2D[] stroke)
        {
            double length = 0.0;

            for (int i = 1; i < stroke.Length; i++)
                length += Distance(stroke[i - 1], stroke[i]);

            return length;
        }

        private static double Distance(Point2D first, Point2D second)
        {
            double dx = first.X - second.X;
            double dy = first.Y - second.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }
    }
}