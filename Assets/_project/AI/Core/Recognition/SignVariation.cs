using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>
    /// Alters a sign the way copying by memory does: it leans, stretches and bends. The change grows until the
    /// recognizer no longer takes the result for a sign it knows, so the copy is the closest one that counts as new.
    /// </summary>
    public sealed class SignVariation
    {
        private readonly VariationTuning tuning;
        private readonly double newGlyphThreshold;
        private readonly Random random;

        public SignVariation(VariationTuning tuning, double newGlyphThreshold, int seed)
        {
            this.tuning = tuning;
            this.newGlyphThreshold = newGlyphThreshold;
            random = new Random(seed);
        }

        /// <summary>The altered drawing, or null when even the largest change still looks like a known sign.</summary>
        public IReadOnlyList<IReadOnlyList<Point>> Create(IReadOnlyList<IReadOnlyList<Point>> drawing,
            PDollarRecognizer recognizer)
        {
            double turn = Side() * tuning.MaxTurnDegrees * Math.PI / 180;
            double bend = Side() * tuning.MaxBend;
            bool wide = Side() > 0;
            for (int step = 1; step <= tuning.Steps; step++)
            {
                double amount = (double)step / tuning.Steps;
                double stretch = 1 + amount * tuning.MaxStretch;
                var altered = Alter(drawing, amount * turn, amount * bend, wide ? stretch : 1, wide ? 1 : stretch);
                var ranked = recognizer.Recognize(altered);
                if (ranked.Count == 0 || ranked[0].Score < newGlyphThreshold)
                    return altered;
            }
            return null;
        }

        private int Side() => random.Next(2) * 2 - 1;

        private static IReadOnlyList<IReadOnlyList<Point>> Alter(IReadOnlyList<IReadOnlyList<Point>> drawing,
            double turn, double bend, double stretchX, double stretchY)
        {
            var all = drawing.SelectMany(stroke => stroke).ToList();
            double middleX = (all.Min(p => p.X) + all.Max(p => p.X)) / 2;
            double middleY = (all.Min(p => p.Y) + all.Max(p => p.Y)) / 2;
            double half = Math.Max(all.Max(p => p.X) - middleX, all.Max(p => p.Y) - middleY);
            if (half <= 0)
                return drawing;

            return drawing.Select(stroke => (IReadOnlyList<Point>)stroke.Select(p =>
            {
                double x = (p.X - middleX) / half * stretchX;
                double y = (p.Y - middleY) / half * stretchY + bend * x * x;
                return new Point(middleX + half * (x * Math.Cos(turn) - y * Math.Sin(turn)),
                    middleY + half * (x * Math.Sin(turn) + y * Math.Cos(turn)));
            }).ToList()).ToList();
        }
    }
}
