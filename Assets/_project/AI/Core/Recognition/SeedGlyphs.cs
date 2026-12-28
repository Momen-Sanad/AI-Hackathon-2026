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
        public const string OpenBox = "g_open_box";
        public const string FlatBox = "g_flat_box";
        public const string Vase = "g_vase";
        public const string TwinLines = "g_twin_lines";
        public const string Sprouts = "g_sprouts";
        public const string Roll = "g_roll";
        public const string Legs = "g_legs";
        public const string Eye = "g_eye";
        // For the words that come later than the story.
        public const string Tree = "g_tree";
        public const string Block = "g_block";
        public const string Flame = "g_flame";
        public const string Channel = "g_channel";
        public const string NightSky = "g_night_sky";
        public const string Load = "g_load";
        public const string Crossroads = "g_crossroads";

        /// <summary>more_glyphs.json: the signs for the words that come later.</summary>
        public static List<GlyphTemplates> CreateMore() => new List<GlyphTemplates>
        {
            Glyph(Tree,
                // A trunk with a round crown, as most people draw a tree, and the hieroglyph.
                new[] { Line(50, 3, 50, 46), Arc(50, 70, 29, 26, 270, 630) },
                new[] { Line(44, 3, 44, 42), Line(56, 3, 56, 42), Arc(50, 68, 30, 28, 240, 660) },
                new[]
                {
                    Path(42, 3, 47, 34), Path(58, 3, 53, 34),
                    Path(47, 34, 26, 40, 18, 58, 26, 80, 50, 97, 74, 80, 82, 58, 74, 40, 53, 34), Line(50, 34, 50, 74)
                }),
            Glyph(Block,
                // A block with a line across, so that it is not the door: a plain long box means that already.
                new[] { Path(12, 26, 12, 74, 88, 74, 88, 26, 12, 26), Line(12, 26, 88, 74) },
                new[] { Path(8, 32, 8, 68, 92, 68, 92, 32, 8, 32), Line(8, 32, 92, 68) },
                new[] { Path(12, 26, 12, 74, 88, 74, 88, 26, 12, 26), Line(12, 74, 88, 26) }),
            Glyph(Flame,
                // A bowl on a foot with a flame.
                new[]
                {
                    Line(26, 4, 74, 4), Line(50, 4, 50, 26), Arc(50, 46, 32, 20, 180, 360).Concat(Line(82, 46, 18, 46)).ToList(),
                    Path(38, 46, 32, 62, 42, 78, 52, 97, 56, 80, 66, 64, 62, 46)
                },
                new[] { Line(50, 3, 50, 28), Arc(50, 48, 32, 20, 180, 360).Concat(Line(82, 48, 18, 48)).ToList(), Path(36, 48, 50, 97, 64, 48) },
                new[] { Arc(50, 30, 40, 26, 180, 360).Concat(Line(90, 30, 10, 30)).ToList(), Path(30, 30, 34, 62, 50, 97, 66, 62, 70, 30) }),
            Glyph(Channel,
                // Two banks with water between them. The hieroglyph itself, a long basin, is too near to the door.
                new[] { Line(2, 78, 98, 78), Ripple(50, 11, 4), Line(2, 22, 98, 22) },
                new[] { Line(2, 84, 98, 84), Ripple(50, 14, 3), Line(2, 16, 98, 16) },
                new[] { Line(2, 78, 98, 78), Ripple(58, 6, 4), Ripple(40, 6, 4), Line(2, 22, 98, 22) }),
            Glyph(NightSky,
                // The sky with a star or a staff hanging from it.
                new[] { Path(2, 72, 12, 84, 88, 84, 98, 72), Line(50, 84, 50, 10) },
                new[] { Path(2, 72, 12, 82, 88, 82, 98, 72, 98, 96, 2, 96, 2, 72), Line(50, 82, 50, 6) },
                new[]
                {
                    Path(2, 72, 12, 82, 88, 82, 98, 72, 98, 96, 2, 96, 2, 72), Path(50, 82, 50, 56, 38, 48, 60, 38, 50, 30, 50, 14),
                    Path(42, 3, 50, 14, 58, 3)
                }),
            Glyph(Load,
                // A person with a load on the head.
                new[]
                {
                    Path(26, 97, 74, 97, 74, 80, 26, 80, 26, 97), Arc(50, 69, 10, 10, 90, 450), Line(50, 59, 50, 32),
                    Path(32, 3, 50, 32, 68, 3), Path(28, 80, 34, 54, 50, 52, 66, 54, 72, 80)
                },
                new[]
                {
                    Path(26, 97, 74, 97, 74, 80, 26, 80, 26, 97), Arc(50, 69, 10, 10, 90, 450), Line(50, 59, 50, 32),
                    Path(32, 3, 50, 32, 68, 3)
                },
                new[]
                {
                    Path(24, 96, 30, 78, 70, 78, 76, 96, 24, 96), Arc(50, 67, 9, 9, 90, 450), Path(48, 58, 44, 26, 74, 30, 76, 3),
                    Path(47, 50, 72, 54, 70, 78)
                }),
            Glyph(Crossroads,
                // A round village with two streets that cross.
                new[] { Arc(50, 50, 47, 47, 90, 450), Line(17, 17, 83, 83), Line(17, 83, 83, 17) },
                new[] { Arc(50, 50, 47, 47, 90, 450), Line(50, 3, 50, 97), Line(3, 50, 97, 50) })
        };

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
                new[] { Line(25, 95, 25, 5), Line(50, 95, 50, 5), Line(75, 95, 75, 5) }),
            Glyph(OpenBox,
                // A square with a gap in one side, and one without that side. A tilted square comes close to a ring for
                // a point-cloud recognizer, so it needs tilted examples as well.
                new[] { Path(34, 8, 8, 8, 8, 92, 92, 92, 92, 8, 66, 8) },
                new[] { Path(8, 8, 8, 92, 92, 92, 92, 8) },
                new[] { Tilted(-16, 34, 8, 8, 8, 8, 92, 92, 92, 92, 8, 66, 8) },
                new[] { Tilted(16, 34, 8, 8, 8, 8, 92, 92, 92, 92, 8, 66, 8) },
                new[] { Tilted(-16, 8, 8, 8, 92, 92, 92, 92, 8) },
                new[] { Tilted(16, 8, 8, 8, 92, 92, 92, 92, 8) }),
            Glyph(FlatBox,
                new[] { Path(4, 34, 4, 66, 96, 66, 96, 34, 4, 34) },
                new[] { Path(4, 38, 4, 62, 96, 62, 96, 38, 4, 38) },
                new[]
                {
                    Path(4, 34, 4, 64, 96, 64, 96, 34, 4, 34), Line(28, 34, 28, 64), Line(72, 34, 72, 64),
                    Line(10, 64, 10, 74), Line(90, 64, 90, 74)
                }),
            Glyph(Vase,
                new[]
                {
                    Path(61, 97, 56, 90, 56, 80, 68, 71, 74, 58, 70, 42, 61, 24, 57, 12, 62, 3, 38, 3, 43, 12, 39, 24, 30, 42,
                        26, 58, 32, 71, 44, 80, 44, 90, 39, 97, 61, 97)
                },
                // Without a lid, as most people draw a pot.
                new[] { Path(38, 97, 40, 80, 28, 64, 26, 44, 34, 20, 42, 3, 58, 3, 66, 20, 74, 44, 72, 64, 60, 80, 62, 97) },
                new[] { Path(30, 97, 34, 78, 20, 58, 20, 34, 34, 3, 66, 3, 80, 34, 80, 58, 66, 78, 70, 97, 30, 97) }),
            Glyph(TwinLines,
                new[]
                {
                    Line(2, 40, 98, 40), Line(2, 60, 98, 60), Line(22, 60, 22, 86), Line(78, 60, 78, 86),
                    Line(50, 40, 50, 14)
                },
                new[]
                {
                    Line(2, 40, 98, 40), Line(2, 60, 98, 60), Path(14, 84, 22, 60, 30, 84), Line(22, 60, 22, 88),
                    Path(70, 84, 78, 60, 86, 84), Line(78, 60, 78, 88), Path(42, 16, 50, 40, 58, 16), Line(50, 40, 50, 12)
                },
                new[]
                {
                    Line(2, 40, 98, 40), Line(2, 60, 98, 60), Path(14, 84, 22, 60, 30, 84), Path(70, 84, 78, 60, 86, 84),
                    Path(42, 16, 50, 40, 58, 16)
                }),
            Glyph(Sprouts,
                new[]
                {
                    Line(4, 16, 96, 16), Path(10, 66, 20, 16, 30, 66), Path(40, 66, 50, 16, 60, 66),
                    Path(70, 66, 80, 16, 90, 66)
                },
                new[]
                {
                    Line(4, 16, 96, 16), Line(20, 16, 20, 34),
                    Path(20, 34, 12, 48, 13, 72, 24, 90, 28, 70, 26, 46, 20, 34), Line(50, 16, 50, 34),
                    Path(50, 34, 42, 48, 43, 72, 54, 90, 58, 70, 56, 46, 50, 34), Line(80, 16, 80, 34),
                    Path(80, 34, 72, 48, 73, 72, 84, 90, 88, 70, 86, 46, 80, 34)
                }),
            Glyph(Roll,
                // The rolled ends, the paper between them and the string.
                new[]
                {
                    Arc(14, 50, 12, 20, 0, 360), Arc(86, 50, 12, 20, 0, 360), Line(14, 70, 86, 70), Line(14, 30, 86, 30),
                    Path(38, 92, 50, 70, 62, 92)
                },
                new[]
                {
                    Path(3, 32, 3, 58, 97, 58, 97, 32, 3, 32), Line(44, 32, 44, 58), Line(56, 32, 56, 58),
                    Path(36, 88, 50, 58, 64, 88)
                },
                new[]
                {
                    Path(3, 32, 3, 58, 97, 58, 97, 32, 3, 32), Path(36, 88, 50, 58, 64, 88)
                }),
            Glyph(Legs,
                new[] { Path(6, 5, 24, 5, 50, 95, 76, 5, 94, 5) },
                new[] { Path(52, 94, 30, 10, 8, 10), Path(52, 94, 66, 52, 76, 10, 54, 10) },
                new[] { Path(18, 5, 50, 95, 82, 5) }),
            Glyph(Eye,
                new[] { Lens(50, 48, 25), Arc(50, 49, 14, 14, 0, 360) },
                new[] { Lens(50, 48, 32), Arc(50, 49, 18, 18, 0, 360) },
                new[] { Lens(50, 48, 28), Arc(50, 49, 9, 9, 0, 360) })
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

        /// <summary>A line through these points, turned around the middle of the box and made to fit it again.</summary>
        private static List<Point> Tilted(double degrees, params double[] coordinates)
        {
            double angle = degrees * Math.PI / 180;
            double sin = Math.Sin(angle), cos = Math.Cos(angle);
            return Path(coordinates).Select(point => new Point(
                50 + 0.8 * ((point.X - 50) * cos - (point.Y - 50) * sin),
                50 + 0.8 * ((point.X - 50) * sin + (point.Y - 50) * cos))).ToList();
        }

        /// <summary>Two curves that meet in sharp corners, as an eye is drawn.</summary>
        private static List<Point> Lens(double halfWidth, double y, double height)
        {
            const int steps = 12;
            double Curve(int i) => height * (1 - Math.Pow(2.0 * i / steps - 1, 2));
            double X(int i) => 50 - halfWidth + 2 * halfWidth * i / steps;
            return Enumerable.Range(0, steps + 1).Select(i => new Point(X(i), y + Curve(i)))
                .Concat(Enumerable.Range(0, steps + 1).Select(i => new Point(X(steps - i), y - Curve(i)))).ToList();
        }

        private static List<Point> Line(double x1, double y1, double x2, double y2) => Path(x1, y1, x2, y2);
        private static List<Point> Dot(double x, double y) => Path(x, y);

        private static List<Point> Path(params double[] numbers) =>
            Enumerable.Range(0, numbers.Length / 2).Select(i => new Point(numbers[2 * i], numbers[2 * i + 1])).ToList();
    }
}
