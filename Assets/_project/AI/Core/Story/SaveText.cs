using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>The pieces that the parts of a <see cref="StorySave"/> have in common.</summary>
    internal static class SaveText
    {
        /// <summary>The closest a page of the dictionary needs its points to be, as a share of the drawing.</summary>
        private const double PageStep = 0.006;

        public static void Table(JsonText json, IReadOnlyDictionary<string, Dictionary<string, double>> rows)
        {
            json.Open('{');
            foreach (var row in rows)
            {
                json.Name(row.Key).Open('{');
                foreach (var cell in row.Value)
                    json.Name(cell.Key).Value(cell.Value);
                json.Close('}');
            }
            json.Close('}');
        }

        public static void ReadTable(JsonValue json, Dictionary<string, Dictionary<string, double>> rows, string[] concepts)
        {
            rows.Clear();
            foreach (var row in json.Members)
            {
                var cells = new Dictionary<string, double>(StringComparer.Ordinal);
                foreach (var cell in row.Value.Members)
                {
                    double value = cell.Value.AsDouble();
                    if (Array.IndexOf(concepts, cell.Key) < 0 || !(value >= 0) || double.IsInfinity(value))
                        throw new AIDataException($"The save has a wrong number for \"{cell.Key}\".");
                    cells.Add(cell.Key, value);
                }
                rows.Add(row.Key, cells);
            }
        }

        /// <summary>Flat, as in glyph_templates.json. Seven digits are far finer than any screen.</summary>
        public static void Points(JsonText json, IEnumerable<Point> points) => json.Open('[').Raw(string.Join(",",
            points.SelectMany(point => new[] { point.X, point.Y }).Select(number => number.ToString("G7", CultureInfo.InvariantCulture)))).Close(']');

        public static List<Point> ReadPoints(JsonValue json)
        {
            var numbers = json.Items;
            if (numbers.Count == 0 || numbers.Count % 2 != 0)
                throw new AIDataException("The save has a stroke without x, y pairs.");
            return Enumerable.Range(0, numbers.Count / 2).Select(i => new Point(numbers[2 * i].AsDouble(), numbers[2 * i + 1].AsDouble())).ToList();
        }

        public static void Drawing(JsonText json, IReadOnlyList<IReadOnlyList<Point>> strokes)
        {
            json.Open('[');
            foreach (var stroke in strokes.Where(stroke => stroke.Count > 0))
                Points(json, stroke);
            json.Close(']');
        }

        public static IReadOnlyList<IReadOnlyList<Point>> ReadDrawing(JsonValue json)
        {
            var strokes = json.Items.Select(stroke => (IReadOnlyList<Point>)ReadPoints(stroke)).ToList();
            return strokes.Count > 0 ? strokes : throw new AIDataException("The save has an empty drawing.");
        }

        public static void Drawings(JsonText json, IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<Point>>> drawings)
        {
            json.Open('{');
            foreach (var item in drawings)
                Drawing(json.Name(item.Key), item.Value);
            json.Close('}');
        }

        public static void ReadDrawings(JsonValue json, IDictionary<string, IReadOnlyList<IReadOnlyList<Point>>> drawings)
        {
            drawings.Clear();
            foreach (var item in json.Members)
                drawings.Add(item.Key, ReadDrawing(item.Value));
        }

        /// <summary>The same drawing in a 100 by 100 box, without the points that nobody would miss.</summary>
        public static IReadOnlyList<IReadOnlyList<Point>> ForPage(IReadOnlyList<IReadOnlyList<Point>> drawing) =>
            GlyphTemplateFile.FitToBox(drawing).Where(stroke => stroke.Count > 0).Select(stroke =>
            {
                var kept = new List<Point> { stroke[0] };
                for (int i = 1; i < stroke.Count; i++)
                    if (i == stroke.Count - 1 || stroke[i].DistanceTo(kept[kept.Count - 1]) >= 100 * PageStep)
                        kept.Add(stroke[i]);
                return (IReadOnlyList<Point>)kept;
            }).ToList();

        public static void Names(JsonText json, IEnumerable<string> names)
        {
            json.Open('[');
            foreach (string name in names)
                json.Value(name);
            json.Close(']');
        }

        public static T ReadName<T>(JsonValue json) where T : struct, Enum
        {
            string name = json.AsString();
            return Enum.TryParse(name, out T value) && Enum.IsDefined(typeof(T), value) ? value
                : throw new AIDataException($"The save has the unknown {typeof(T).Name} \"{name}\".");
        }
    }
}
