using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>
    /// Redraws a sign the way a hurried hand would: moved, resized, tilted, stretched and wobbly, with strokes
    /// in any order and direction. Seeded, so every test and simulation can be repeated exactly.
    /// </summary>
    public sealed class HandNoise
    {
        private readonly HandNoiseTuning tuning;
        private readonly Random random;

        public HandNoise(HandNoiseTuning tuning, int seed)
        {
            this.tuning = tuning;
            random = new Random(seed);
        }

        public IReadOnlyList<IReadOnlyList<Point>> Redraw(IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            var all = drawing.SelectMany(stroke => stroke).ToList();
            double size = Math.Max(all.Max(p => p.X) - all.Min(p => p.X), all.Max(p => p.Y) - all.Min(p => p.Y));
            double angle = Between(-tuning.MaxRotationDegrees, tuning.MaxRotationDegrees) * Math.PI / 180;
            double scale = Between(tuning.MinScale, tuning.MaxScale);
            double stretch = Between(1 - tuning.MaxStretch, 1 + tuning.MaxStretch);
            double moveX = Between(-size, size);
            double moveY = Between(-size, size);

            return drawing.Select(stroke =>
            {
                // A slow wave reads as an unsteady hand. Independent noise per point would read as static.
                double wobble = tuning.Wobble * size;
                double phaseX = Between(0, 2 * Math.PI);
                double phaseY = Between(0, 2 * Math.PI);
                double speed = Between(1, 3) * 2 * Math.PI;
                double offsetX = Between(-wobble, wobble);
                double offsetY = Between(-wobble, wobble);
                var points = stroke.Select((p, i) =>
                {
                    double along = speed * i / Math.Max(1, stroke.Count - 1);
                    double x = (p.X + offsetX + wobble * Math.Sin(along + phaseX)) * stretch;
                    double y = p.Y + offsetY + wobble * Math.Sin(along + phaseY);
                    return new Point(
                        (x * Math.Cos(angle) - y * Math.Sin(angle)) * scale + moveX,
                        (x * Math.Sin(angle) + y * Math.Cos(angle)) * scale + moveY);
                }).ToList();
                if (random.Next(2) == 0)
                    points.Reverse();
                return (order: random.Next(), points: (IReadOnlyList<Point>)points);
            }).ToList().OrderBy(item => item.order).Select(item => item.points).ToList();
        }

        /// <summary>A meaningless scrawl that should not look like any known sign.</summary>
        public IReadOnlyList<IReadOnlyList<Point>> Scribble(int corners)
        {
            var points = new List<Point>();
            for (int i = 0; i < corners; i++)
                points.Add(new Point(Between(0, 100), Between(0, 100)));
            return new[] { points };
        }

        private double Between(double min, double max) => min + (max - min) * random.NextDouble();
    }
}
