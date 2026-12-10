using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>
    /// Draws the starting templates, so the recognizer works before anyone records real drawings. Only used to
    /// write glyph_templates.json; at runtime the file is the source. Coordinates are in a 100 by 100 box.
    /// </summary>
    public static class SeedGlyphs
    {
        public const string Wave = "g_wave";
        public const string Dome = "g_dome";
        public const string RingDot = "g_ring_dot";
        public const string Figure = "g_figure";
        public const string ThreeBars = "g_three_bars";

        public static List<GlyphTemplates> Create() => new List<GlyphTemplates>
        {
            Glyph(Wave,
                new[] { Ripple(50, 9, 3) },
                new[] { Ripple(50, 9, 5) },
                new[] { Ripple(50, 17, 3) },
                // Big, loose waves: with few humps it matters whether the pen starts up or down.
                new[] { Swell(50, 20, 2) },
                new[] { Swell(50, -20, 2) },
                new[] { Swell(50, 30, 3) },
                new[] { Swell(50, -30, 3) },
                new[] { Ripple(80, 7, 4), Ripple(50, 7, 4), Ripple(20, 7, 4) }),
            Glyph(Dome,
                new[] { Arc(50, 25, 48, 48, 0, 180).Concat(Line(2, 25, 98, 25)).ToList() },
                new[] { Arc(50, 25, 48, 46, 0, 180) },
                new[] { Arc(50, 28, 48, 41, 0, 180).Concat(Line(2, 28, 98, 28)).ToList() }),
            Glyph(RingDot,
                new[] { Arc(50, 50, 48, 48, 90, 450), Dot(50, 50) },
                new[] { Arc(50, 50, 48, 48, 90, 450), Arc(50, 50, 9, 9, 0, 360) }),
            Glyph(Figure,
                // Seated person, hand to mouth: head, back and legs, arm.
                new[]
                {
                    Arc(40, 84, 14, 14, 0, 360),
                    Path(38, 70, 34, 30, 68, 34, 70, 4),
                    Path(37, 58, 66, 52, 54, 78)
                },
                // Standing stick person.
                new[]
                {
                    Arc(50, 85, 13, 13, 0, 360),
                    Line(50, 72, 50, 35),
                    Path(30, 2, 50, 35, 70, 2),
                    Line(24, 60, 76, 60)
                }),
            Glyph(ThreeBars,
                new[] { Line(15, 85, 15, 15), Line(50, 85, 50, 15), Line(85, 85, 85, 15) },
                new[] { Line(25, 95, 25, 5), Line(50, 95, 50, 5), Line(75, 95, 75, 5) })
        };

        private static GlyphTemplates Glyph(string id, params IReadOnlyList<Point>[][] drawings)
        {
            var glyph = new GlyphTemplates(id);
            glyph.Drawings.AddRange(drawings);
            return glyph;
        }

        private static List<Point> Ripple(double y, double height, int peaks)
        {
            var points = new List<Point>();
            for (int i = 0; i <= peaks * 2; i++)
                points.Add(new Point(100.0 * i / (peaks * 2), y + (i % 2 == 0 ? -height : height)));
            return points;
        }

        private static List<Point> Swell(double y, double height, int humps)
        {
            int steps = humps * 12;
            return Enumerable.Range(0, steps + 1).Select(i => new Point(100.0 * i / steps,
                y + height * Math.Sin(2 * Math.PI * humps * i / steps))).ToList();
        }

        private static List<Point> Arc(double x, double y, double radiusX, double radiusY, double from, double to)
        {
            const int steps = 24;
            return Enumerable.Range(0, steps + 1).Select(i =>
            {
                double angle = (from + (to - from) * i / steps) * Math.PI / 180;
                return new Point(x + radiusX * Math.Cos(angle), y + radiusY * Math.Sin(angle));
            }).ToList();
        }

        private static List<Point> Line(double x1, double y1, double x2, double y2) => Path(x1, y1, x2, y2);
        private static List<Point> Dot(double x, double y) => Path(x, y);

        private static List<Point> Path(params double[] numbers) =>
            Enumerable.Range(0, numbers.Length / 2).Select(i => new Point(numbers[2 * i], numbers[2 * i + 1])).ToList();
    }
}
