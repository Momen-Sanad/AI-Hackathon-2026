using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Thoth.AI
{
    /// <summary>The example drawings of one sign.</summary>
    public sealed class GlyphTemplates
    {
        public string Id { get; }
        /// <summary>Each drawing is a list of strokes, and each stroke a list of points.</summary>
        public List<IReadOnlyList<IReadOnlyList<Point>>> Drawings { get; } =
            new List<IReadOnlyList<IReadOnlyList<Point>>>();

        public GlyphTemplates(string id) => Id = id;
    }

    /// <summary>glyph_templates.json. Points are stored flat as x, y, x, y to keep the file small.</summary>
    public static class GlyphTemplateFile
    {
        private const string Note =
            "Shapes only: glyph IDs never carry a meaning. Villagers learn the meaning while playing.";

        public static List<GlyphTemplates> Parse(string json)
        {
            var result = new List<GlyphTemplates>();
            foreach (var item in JsonValue.Parse(json, "glyph_templates")["glyphs"].Items)
            {
                var glyph = new GlyphTemplates(item["id"].AsString());
                if (glyph.Id.Length == 0 || result.Exists(other => other.Id == glyph.Id))
                    throw new AIDataException($"glyph_templates has an empty or repeated ID \"{glyph.Id}\".");
                foreach (var drawing in item["drawings"].Items)
                    glyph.Drawings.Add(ReadDrawing(drawing));
                result.Add(glyph);
            }
            return result;
        }

        internal static IReadOnlyList<IReadOnlyList<Point>> ReadDrawing(JsonValue drawing) =>
            drawing.Items.Select(ReadStroke).ToList();

        private static IReadOnlyList<Point> ReadStroke(JsonValue stroke)
        {
            var numbers = stroke.Items;
            if (numbers.Count == 0 || numbers.Count % 2 != 0)
                throw new AIDataException("A drawing has a stroke without x, y pairs.");
            var points = new List<Point>(numbers.Count / 2);
            for (int i = 0; i < numbers.Count; i += 2)
                points.Add(new Point(numbers[i].AsDouble(), numbers[i + 1].AsDouble()));
            return points;
        }

        public static string Write(IReadOnlyList<GlyphTemplates> glyphs)
        {
            var text = new StringBuilder();
            text.Append("{\n  \"note\": \"").Append(Note).Append("\",\n  \"glyphs\": [");
            for (int i = 0; i < glyphs.Count; i++)
            {
                if (glyphs[i].Id.Any(letter => letter == '"' || letter == '\\' || letter < ' '))
                    throw new ArgumentException("A glyph ID may not contain quotes or control characters.");
                text.Append(i == 0 ? "\n" : ",\n").Append("    {\n      \"id\": \"").Append(glyphs[i].Id)
                    .Append("\",\n      \"drawings\": [");
                text.Append(string.Join(",", glyphs[i].Drawings.Select(drawing =>
                    "\n        [" + string.Join(", ", drawing.Select(WriteStroke)) + "]")));
                text.Append("\n      ]\n    }");
            }
            return text.Append("\n  ]\n}\n").ToString();
        }

        /// <summary>Fits a drawing into a 100 by 100 box, so recorded templates look like the seeded ones.</summary>
        public static IReadOnlyList<IReadOnlyList<Point>> FitToBox(IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            var all = drawing.SelectMany(stroke => stroke).ToList();
            if (all.Count == 0)
                return drawing;
            double minX = all.Min(p => p.X);
            double minY = all.Min(p => p.Y);
            double size = Math.Max(all.Max(p => p.X) - minX, all.Max(p => p.Y) - minY);
            double scale = size > 0 ? 100 / size : 1;
            return drawing.Select(stroke => (IReadOnlyList<Point>)stroke
                .Select(p => new Point((p.X - minX) * scale, (p.Y - minY) * scale)).ToList()).ToList();
        }

        private static string WriteStroke(IReadOnlyList<Point> stroke) =>
            "[" + string.Join(", ", stroke.SelectMany(point => new[] { point.X, point.Y })
                .Select(number => number.ToString("0.#", CultureInfo.InvariantCulture))) + "]";
    }
}
