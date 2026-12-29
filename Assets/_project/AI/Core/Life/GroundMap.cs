using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Thoth.AI
{
    /// <summary>What somebody walks on.</summary>
    public enum Ground
    {
        /// <summary>A wall, water, or a place that nobody can stand on.</summary>
        Blocked,
        Sand, Lane, Floor, Shore,
        /// <summary>Can be stepped on, but nobody does it who can go around: goods lie there, or something grows.</summary>
        Rug, Crops,
        /// <summary>A jar, a lantern or a basket. People go around it.</summary>
        Thing
    }

    /// <summary>
    /// The ground of the village as squares of a quarter of a metre, so that people know what they walk on. It is made from the
    /// scene by "Thoth AI/Map the ground of the village", and is a text that can be read. The way through it is the cheapest one,
    /// not the shortest: people keep to the lanes, go around rugs, crops and jars, and stay an arm away from the walls.
    /// </summary>
    public sealed class GroundMap
    {
        /// <summary>One letter for each <see cref="Ground"/>.</summary>
        private const string Letters = "#.=+~r\"o";
        // How long one metre feels. The shortest way over a rug has to save three metres before somebody takes it.
        private static readonly float[] Costs = { float.PositiveInfinity, 1.35f, 1, 1, 1.7f, 4, 4.5f, 14 };
        private const float BesideWall = 0.7f;
        private const float Diagonal = 1.41421356f;

        private readonly Ground[] squares;
        private readonly bool[] besideWall;
        // Squares with the same number are connected. A house has walls around it, and nobody gets in.
        private readonly int[] region;
        // Things that lie about. Who carries something on the head, does not see them.
        private readonly bool[] loose;
        private readonly float[] crowd;
        private readonly List<int> crowded = new List<int>();
        // For the search. A square counts as new when its stamp is an old one, so nothing has to be cleared.
        private readonly float[] walked, hoped;
        private readonly int[] from, stamp;
        private readonly bool[] done;
        private readonly List<int> heap = new List<int>();
        private int search;

        public double Left { get; }
        public double Bottom { get; }
        public double Size { get; }
        public int Wide { get; }
        public int Deep { get; }

        public GroundMap(double left, double bottom, double size, int wide, int deep, Func<int, int, Ground> ground)
        {
            (Left, Bottom, Size, Wide, Deep) = (left, bottom, size, wide, deep);
            int all = wide * deep;
            squares = new Ground[all];
            (besideWall, loose, done) = (new bool[all], new bool[all], new bool[all]);
            (crowd, walked, hoped) = (new float[all], new float[all], new float[all]);
            (from, stamp, region) = (new int[all], new int[all], new int[all]);
            for (int i = 0; i < all; i++)
                squares[i] = ground(i % wide, i / wide);
            for (int i = 0; i < all; i++)
                Touch(i);
            FindRegions();
        }

        private void FindRegions()
        {
            var open = new Stack<int>();
            int number = 0;
            for (int i = 0; i < squares.Length; i++)
            {
                if (squares[i] == Ground.Blocked || region[i] > 0)
                    continue;
                region[i] = ++number;
                open.Push(i);
                while (open.Count > 0)
                {
                    int square = open.Pop(), x = square % Wide, z = square / Wide;
                    foreach (var (nx, nz) in new[] { (x - 1, z), (x + 1, z), (x, z - 1), (x, z + 1) })
                        if (At(nx, nz) != Ground.Blocked && region[nz * Wide + nx] == 0)
                        {
                            region[nz * Wide + nx] = number;
                            open.Push(nz * Wide + nx);
                        }
                }
            }
        }

        private void Touch(int square)
        {
            besideWall[square] = false;
            int x = square % Wide, z = square / Wide;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    besideWall[square] |= At(x + dx, z + dz) is Ground.Blocked or Ground.Thing;
        }

        // ---------------------------------------------------------------- The text

        /// <summary>The first line has the corner, the size of a square and how many there are. North is at the top.</summary>
        public static GroundMap Parse(string text)
        {
            var lines = text.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => line.Length > 0 && !line.StartsWith("//")).ToArray();
            var head = lines[0].Split(' ').Select(part => double.Parse(part, CultureInfo.InvariantCulture)).ToArray();
            int wide = (int)head[3], deep = (int)head[4];
            if (lines.Length != deep + 1 || lines.Skip(1).Any(line => line.Length != wide))
                throw new FormatException("The map of the ground has rows of a wrong length.");
            return new GroundMap(head[0], head[1], head[2], wide, deep, (x, z) =>
            {
                int kind = Letters.IndexOf(lines[deep - z][x]);
                return kind >= 0 ? (Ground)kind : throw new FormatException($"Nobody knows the ground '{lines[deep - z][x]}'.");
            });
        }

        public string Write()
        {
            var text = new StringBuilder("// Made by \"Thoth AI/Map the ground of the village\". Make it again when houses, lanes or things in the scene move.\n"
                + "// # nobody can stand here   . sand   = lane   + stone floor   ~ shore   r rug or goods   \" crops   o thing\n");
            text.Append(string.Join(" ", new[] { Left, Bottom, Size, Wide, Deep }.Select(number => number.ToString(CultureInfo.InvariantCulture)))).Append('\n');
            for (int z = Deep - 1; z >= 0; z--)
            {
                for (int x = 0; x < Wide; x++)
                    text.Append(Letters[(int)squares[z * Wide + x]]);
                text.Append('\n');
            }
            return text.ToString();
        }

        // ---------------------------------------------------------------- Asking

        private Ground At(int x, int z) => x < 0 || z < 0 || x >= Wide || z >= Deep ? Ground.Blocked : squares[z * Wide + x];
        private int Column(double x) => (int)Math.Floor((x - Left) / Size);
        private int Row(double z) => (int)Math.Floor((z - Bottom) / Size);
        private Spot Middle(int square) => new Spot(Left + (square % Wide + 0.5) * Size, Bottom + (square / Wide + 0.5) * Size);

        public bool Covers(Spot place) => Column(place.X) >= 0 && Row(place.Z) >= 0 && Column(place.X) < Wide && Row(place.Z) < Deep;
        public Ground At(Spot place) => At(Column(place.X), Row(place.Z));

        /// <summary>How much somebody minds this place: 1 is a lane, and a wall is infinite.</summary>
        public double CostAt(Spot place, bool seesLoose = true)
        {
            int x = Column(place.X), z = Row(place.Z);
            return x < 0 || z < 0 || x >= Wide || z >= Deep ? double.PositiveInfinity : Cost(z * Wide + x, seesLoose);
        }

        private float Cost(int square, bool seesLoose) => (loose[square] && !seesLoose ? Costs[(int)Ground.Sand] : Costs[(int)squares[square]])
            + (besideWall[square] ? BesideWall : 0);

        /// <summary>How fast people walk on it, as a share of their pace on a lane.</summary>
        public static double PaceOn(Ground ground) => ground switch
        {
            Ground.Sand => 0.95, Ground.Shore => 0.88, Ground.Crops => 0.75, Ground.Rug => 0.85, Ground.Thing => 0.7, _ => 1
        };

        // ---------------------------------------------------------------- Changes

        /// <summary>The field and the things that the game adds to the scene when it starts.</summary>
        public void Add(LifeScript script)
        {
            var (a, b) = script.Field;
            Fill(place => place.X >= a.X && place.X <= b.X && place.Z >= a.Z && place.Z <= b.Z, Ground.Crops, false);
            foreach (var thing in script.Things)
                Fill(place => place.To(thing.Place) < 0.45, Ground.Thing, true);
        }

        /// <summary>Something that the game puts there and that nobody can walk through, like the storehouse.</summary>
        public void Block(Func<Spot, bool> covers)
        {
            for (int i = 0; i < squares.Length; i++)
                if (covers(Middle(i)))
                    (squares[i], loose[i]) = (Ground.Blocked, false);
            for (int i = 0; i < squares.Length; i++)
                Touch(i);
            Array.Clear(region, 0, region.Length);
            FindRegions();
        }

        private void Fill(Func<Spot, bool> covers, Ground ground, bool isLoose)
        {
            for (int i = 0; i < squares.Length; i++)
                if (squares[i] != Ground.Blocked && covers(Middle(i)))
                    (squares[i], loose[i]) = (ground, isLoose);
            for (int i = 0; i < squares.Length; i++)
                Touch(i);
        }

        /// <summary>People who stand somewhere now. The next searches go around them.</summary>
        public void Crowd(IEnumerable<Spot> standing, double around = 0.75, float cost = 5)
        {
            foreach (int square in crowded)
                crowd[square] = 0;
            crowded.Clear();
            int reach = (int)Math.Ceiling(around / Size);
            foreach (var place in standing)
                for (int z = Row(place.Z) - reach; z <= Row(place.Z) + reach; z++)
                    for (int x = Column(place.X) - reach; x <= Column(place.X) + reach; x++)
                    {
                        if (x < 0 || z < 0 || x >= Wide || z >= Deep || Middle(z * Wide + x).To(place) > around)
                            continue;
                        crowd[z * Wide + x] = cost;
                        crowded.Add(z * Wide + x);
                    }
        }

        // ---------------------------------------------------------------- The way

        /// <summary>The nearest place to stand on that somebody gets to from here, or null when there is none within reach.</summary>
        public Spot? Open(Spot here, Spot place, double within = 1.5, bool avoidsThings = false)
        {
            int start = OpenSquare(here, 1.5);
            int square = start < 0 ? -1 : OpenSquare(place, within, avoidsThings, region[start]);
            return square < 0 ? (Spot?)null : square == Row(place.Z) * Wide + Column(place.X) ? place : Middle(square);
        }

        private int OpenSquare(Spot place, double within, bool avoidsThings = false, int inRegion = 0)
        {
            int cx = Column(place.X), cz = Row(place.Z), reach = (int)Math.Ceiling(within / Size), best = -1;
            double nearest = double.PositiveInfinity;
            for (int z = cz - reach; z <= cz + reach; z++)
                for (int x = cx - reach; x <= cx + reach; x++)
                {
                    var ground = At(x, z);
                    if (ground == Ground.Blocked || avoidsThings && ground == Ground.Thing || inRegion > 0 && region[z * Wide + x] != inRegion)
                        continue;
                    double far = x == cx && z == cz ? 0 : Middle(z * Wide + x).To(place);
                    if (far < nearest && far <= within + Size)
                        (nearest, best) = (far, z * Wide + x);
                }
            return best;
        }

        /// <summary>
        /// The corners of the cheapest way, from the start to the goal, or null when there is none. When nobody can get to the goal,
        /// the way ends beside it. A* over the squares, and then every corner is left out that saves nothing.
        /// </summary>
        public List<Spot> Way(Spot start, Spot goal, bool seesLoose = true)
        {
            if (!Covers(start) || !Covers(goal))
                return null;
            int first = OpenSquare(start, 1.5), last = first < 0 ? -1 : OpenSquare(goal, 2.5, false, region[first]);
            if (last < 0)
                return null;
            search++;
            heap.Clear();
            Reach(first, 0, first, last);
            while (heap.Count > 0)
            {
                int square = Pop();
                if (done[square])
                    continue;
                done[square] = true;
                if (square == last)
                    return Corners(first, last, start, goal, seesLoose);
                int x = square % Wide, z = square / Wide;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0 || At(x + dx, z + dz) == Ground.Blocked)
                            continue;
                        // Nobody squeezes through where two walls touch.
                        if (dx != 0 && dz != 0 && (At(x + dx, z) == Ground.Blocked || At(x, z + dz) == Ground.Blocked))
                            continue;
                        int next = (z + dz) * Wide + x + dx;
                        if (stamp[next] == search && done[next])
                            continue;
                        float cost = walked[square] + (dx != 0 && dz != 0 ? Diagonal : 1) * (Cost(next, seesLoose) + crowd[next]);
                        if (stamp[next] != search || cost < walked[next])
                            Reach(next, cost, square, last);
                    }
            }
            return null;
        }

        private void Reach(int square, float cost, int before, int last)
        {
            int dx = Math.Abs(square % Wide - last % Wide), dz = Math.Abs(square / Wide - last / Wide);
            walked[square] = cost;
            hoped[square] = cost + Math.Max(dx, dz) + (Diagonal - 1) * Math.Min(dx, dz);
            from[square] = before;
            stamp[square] = search;
            done[square] = false;
            heap.Add(square);
            for (int i = heap.Count - 1; i > 0;)
            {
                int above = (i - 1) / 2;
                if (hoped[heap[above]] <= hoped[heap[i]])
                    break;
                (heap[above], heap[i]) = (heap[i], heap[above]);
                i = above;
            }
        }

        private int Pop()
        {
            int top = heap[0], end = heap.Count - 1;
            heap[0] = heap[end];
            heap.RemoveAt(end);
            for (int i = 0; ;)
            {
                int least = i, left = 2 * i + 1;
                if (left < end && hoped[heap[left]] < hoped[heap[least]]) least = left;
                if (left + 1 < end && hoped[heap[left + 1]] < hoped[heap[least]]) least = left + 1;
                if (least == i)
                    return top;
                (heap[least], heap[i]) = (heap[i], heap[least]);
                i = least;
            }
        }

        private List<Spot> Corners(int first, int last, Spot start, Spot goal, bool seesLoose)
        {
            var squaresOnTheWay = new List<int>();
            for (int square = last; ; square = from[square])
            {
                squaresOnTheWay.Add(square);
                if (square == first)
                    break;
            }
            squaresOnTheWay.Reverse();
            var corners = new List<Spot> { start };
            for (int i = 0; i < squaresOnTheWay.Count - 1;)
            {
                // The furthest square that a straight line reaches for the same price. A long way is looked at in parts.
                int best = i + 1;
                for (int j = Math.Min(squaresOnTheWay.Count - 1, i + 60); j > i + 1; j--)
                    if (Straight(squaresOnTheWay[i], squaresOnTheWay[j], seesLoose) <= (walked[squaresOnTheWay[j]] - walked[squaresOnTheWay[i]]) * 1.03f + 0.2f)
                    {
                        best = j;
                        break;
                    }
                i = best;
                corners.Add(Middle(squaresOnTheWay[i]));
            }
            bool exact = Row(goal.Z) * Wide + Column(goal.X) == last;
            if (corners.Count == 1)
                corners.Add(exact ? goal : Middle(last));
            else if (exact)
                corners[corners.Count - 1] = goal;
            return corners;
        }

        /// <summary>What a straight line costs, in squares. Infinite when it goes through a wall.</summary>
        private float Straight(int a, int b, bool seesLoose)
        {
            Spot start = Middle(a), end = Middle(b);
            double length = start.To(end);
            int steps = Math.Max(1, (int)Math.Ceiling(length / (0.5 * Size)));
            float sum = 0;
            for (int i = 1; i <= steps; i++)
            {
                double part = (double)i / steps;
                int square = Row(start.Z + part * (end.Z - start.Z)) * Wide + Column(start.X + part * (end.X - start.X));
                if (squares[square] == Ground.Blocked)
                    return float.PositiveInfinity;
                sum += Cost(square, seesLoose) + crowd[square];
            }
            return (float)(sum / steps * length / Size);
        }
    }
}
