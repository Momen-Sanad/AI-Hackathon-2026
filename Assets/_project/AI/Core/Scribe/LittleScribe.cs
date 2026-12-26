using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Thoth.AI
{
    /// <summary>
    /// Our own very small language model: a transformer with a few hundred thousand weights, trained by us from nothing for
    /// one job only, to turn the notes about one entry into one line of the record (Tools/ScribeTraining). It runs in this
    /// class, on the processor, without a server and without internet. What it writes is only a proposal: Ma'at checks it.
    /// </summary>
    public sealed class LittleScribe
    {
        /// <summary>The longest notes and line together, in pieces.</summary>
        public const int Longest = 112;
        private const int End = 0, Begin = 1;
        private static readonly Regex Piece = new Regex(@" ?[A-Za-z]+| ?\d+| ?[^\sA-Za-z\d]|\n", RegexOptions.CultureInvariant);

        private sealed class Layer
        {
            public float[] Norm1, Bias1, Attention, AttentionBias, Out, OutBias, Norm2, Bias2, Up, UpBias, Down, DownBias;
        }

        private readonly string[] pieces;
        private readonly Dictionary<string, int> ids = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly int width, heads, inner;
        private readonly float[] embedding, positions, lastNorm, lastBias;
        private readonly Layer[] layers;

        public string Name { get; }
        public int Weights { get; }

        private LittleScribe(BinaryReader file)
        {
            if (new string(file.ReadChars(4)) != "SCRB")
                throw new AIDataException("This is not a little scribe.");
            Name = file.ReadString();
            pieces = Enumerable.Range(0, file.ReadInt32()).Select(_ => file.ReadString()).ToArray();
            for (int i = 0; i < pieces.Length; i++)
                ids.Add(pieces[i], i);
            width = file.ReadInt32();
            heads = file.ReadInt32();
            inner = file.ReadInt32();
            layers = new Layer[file.ReadInt32()];
            int count = 0;
            float[] Read(int size)
            {
                var values = new float[size];
                for (int i = 0; i < size; i++)
                    values[i] = file.ReadSingle();
                count += size;
                return values;
            }
            embedding = Read(pieces.Length * width);
            positions = Read(Longest * width);
            for (int i = 0; i < layers.Length; i++)
                layers[i] = new Layer
                {
                    Norm1 = Read(width), Bias1 = Read(width), Attention = Read(3 * width * width), AttentionBias = Read(3 * width),
                    Out = Read(width * width), OutBias = Read(width), Norm2 = Read(width), Bias2 = Read(width),
                    Up = Read(inner * width), UpBias = Read(inner), Down = Read(width * inner), DownBias = Read(width)
                };
            lastNorm = Read(width);
            lastBias = Read(width);
            Weights = count;
        }

        public static LittleScribe Parse(byte[] file)
        {
            try
            {
                using var reader = new BinaryReader(new MemoryStream(file), Encoding.UTF8);
                return new LittleScribe(reader);
            }
            catch (Exception error) when (error is IOException || error is ArgumentException)
            {
                throw new AIDataException("The little scribe's file is broken: " + error.Message);
            }
        }

        public static IEnumerable<string> Split(string text) => Piece.Matches(text).Cast<Match>().Select(match => match.Value);

        /// <summary>
        /// Writes one line for these notes, or returns null when the notes hold something it never learned. A low temperature
        /// keeps to the likeliest words, and still does not always choose the same phrase.
        /// </summary>
        public string Write(string notes, double temperature, Random random)
        {
            var before = new List<int>();
            foreach (string piece in Split(notes))
            {
                if (!ids.TryGetValue(piece, out int id))
                    return null;
                before.Add(id);
            }
            before.Add(Begin);
            if (before.Count >= Longest)
                return null;
            var keys = layers.Select(_ => new float[Longest * width]).ToArray();
            var values = layers.Select(_ => new float[Longest * width]).ToArray();
            float[] scores = null;
            for (int i = 0; i < before.Count; i++)
                scores = Next(before[i], i, keys, values);
            var line = new StringBuilder();
            for (int at = before.Count; ; at++)
            {
                int next = Pick(scores, temperature, random);
                if (next == End)
                    return line.ToString();
                line.Append(pieces[next]);
                if (at >= Longest)
                    return line.ToString();
                scores = Next(next, at, keys, values);
            }
        }

        private static int Pick(float[] scores, double temperature, Random random)
        {
            float top = scores.Max();
            double sum = 0;
            var chances = new double[scores.Length];
            for (int i = 0; i < scores.Length; i++)
                sum += chances[i] = Math.Exp((scores[i] - top) / temperature);
            double point = random.NextDouble() * sum;
            for (int i = 0; i < scores.Length; i++)
                if ((point -= chances[i]) < 0)
                    return i;
            return Array.IndexOf(scores, top);
        }

        /// <summary>One step of the network: reads one more piece and scores every piece that could come next.</summary>
        private float[] Next(int id, int at, float[][] keys, float[][] values)
        {
            var x = new float[width];
            for (int i = 0; i < width; i++)
                x[i] = embedding[id * width + i] + positions[at * width + i];
            for (int l = 0; l < layers.Length; l++)
            {
                var layer = layers[l];
                var three = Multiply(layer.Attention, layer.AttentionBias, Normal(x, layer.Norm1, layer.Bias1), 3 * width);
                Array.Copy(three, width, keys[l], at * width, width);
                Array.Copy(three, 2 * width, values[l], at * width, width);
                var seen = new float[width];
                int size = width / heads;
                var weights = new double[at + 1];
                for (int h = 0; h < heads; h++)
                {
                    double most = double.NegativeInfinity, sum = 0;
                    for (int t = 0; t <= at; t++)
                    {
                        float dot = 0;
                        for (int i = h * size; i < (h + 1) * size; i++)
                            dot += three[i] * keys[l][t * width + i];
                        weights[t] = dot / Math.Sqrt(size);
                        most = Math.Max(most, weights[t]);
                    }
                    for (int t = 0; t <= at; t++)
                        sum += weights[t] = Math.Exp(weights[t] - most);
                    for (int t = 0; t <= at; t++)
                    {
                        float share = (float)(weights[t] / sum);
                        for (int i = h * size; i < (h + 1) * size; i++)
                            seen[i] += share * values[l][t * width + i];
                    }
                }
                Add(x, Multiply(layer.Out, layer.OutBias, seen, width));
                var up = Multiply(layer.Up, layer.UpBias, Normal(x, layer.Norm2, layer.Bias2), inner);
                for (int i = 0; i < inner; i++)
                    up[i] = Math.Max(0, up[i]);
                Add(x, Multiply(layer.Down, layer.DownBias, up, width));
            }
            return Multiply(embedding, null, Normal(x, lastNorm, lastBias), pieces.Length);
        }

        private static float[] Normal(float[] x, float[] scale, float[] shift)
        {
            float mean = 0, spread = 0;
            foreach (float value in x)
                mean += value;
            mean /= x.Length;
            foreach (float value in x)
                spread += (value - mean) * (value - mean);
            float by = 1 / (float)Math.Sqrt(spread / x.Length + 1e-5f);
            var result = new float[x.Length];
            for (int i = 0; i < x.Length; i++)
                result[i] = (x[i] - mean) * by * scale[i] + shift[i];
            return result;
        }

        private static float[] Multiply(float[] matrix, float[] bias, float[] x, int rows)
        {
            var result = new float[rows];
            for (int row = 0, at = 0; row < rows; row++)
            {
                float sum = bias == null ? 0 : bias[row];
                for (int i = 0; i < x.Length; i++)
                    sum += matrix[at++] * x[i];
                result[row] = sum;
            }
            return result;
        }

        private static void Add(float[] x, float[] more)
        {
            for (int i = 0; i < x.Length; i++)
                x[i] += more[i];
        }
    }
}
