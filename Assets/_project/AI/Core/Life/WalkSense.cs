using System;
using System.Collections.Generic;

namespace Thoth.AI
{
    /// <summary>Somebody or something that a walker has to mind.</summary>
    public struct Neighbour
    {
        public Spot Place;
        /// <summary>Metres in a second. Zero for whoever stands.</summary>
        public double SpeedX, SpeedZ;
        /// <summary>How far away from them the walker would like to pass.</summary>
        public double Room;
        /// <summary>How much of getting out of the way is up to the walker: 1 for all of it, 0 for nothing.</summary>
        public double GivesWay;
        /// <summary>A number of the caller, to know who it was.</summary>
        public int Id;
    }

    /// <summary>What somebody does in the next moment.</summary>
    public struct Step
    {
        /// <summary>Metres in a second.</summary>
        public double SpeedX, SpeedZ;
        /// <summary>The neighbour that matters most now, or -1.</summary>
        public int Minds;
        /// <summary>True when the walker lets somebody go first.</summary>
        public bool Waits;
        public double Speed => Math.Sqrt(SpeedX * SpeedX + SpeedZ * SpeedZ);
    }

    /// <summary>
    /// What somebody minds on the way, as numbers. They were learned by Tools/WalkTraining: nine people walk through the village
    /// again and again, and what brings them on well without touching anybody is kept.
    /// </summary>
    public sealed class WalkHabits
    {
        public static readonly string[] Names =
        {
            "away", "turn", "right", "slow", "stop", "impatience", "near", "touch", "fades", "rough", "wall", "squeeze", "foresight"
        };
        /// <summary>What we thought of first. The training starts from here.</summary>
        private static readonly double[] First = { 1, 0.28, 0.015, 0.75, 1, 0.8, 1.2, 3.2, 0.75, 0.16, 1.3, 0.55, 2.8 };

        private readonly double[] values;
        public WalkHabits() : this(First) { }
        public WalkHabits(IReadOnlyList<double> values)
        {
            if (values.Count != Names.Length)
                throw new ArgumentException($"{Names.Length} numbers are needed.");
            this.values = new double[values.Count];
            for (int i = 0; i < values.Count; i++)
                this.values[i] = Math.Max(0, values[i]);
        }
        public IReadOnlyList<double> Values => values;

        /// <summary>To go away from the way, and to turn from where they go now.</summary>
        internal double Away => values[0];
        internal double Turn => values[1];
        /// <summary>To pass somebody on the left side.</summary>
        internal double Right => values[2];
        internal double Slow => values[3];
        internal double Stop => values[4];
        /// <summary>To stand still for another second.</summary>
        internal double Impatience => values[5];
        internal double Near => values[6];
        internal double Touch => values[7];
        /// <summary>How much less something counts that happens later.</summary>
        internal double Fades => Math.Min(0.95, values[8]);
        internal double Rough => values[9];
        internal double Wall => values[10];
        /// <summary>How much less room is enough for somebody who has waited.</summary>
        internal double Squeeze => Math.Min(0.8, values[11]);
        /// <summary>How many seconds ahead somebody looks.</summary>
        internal double Foresight => Math.Max(0.5, Math.Min(5, values[12]));

        public static WalkHabits Parse(string text)
        {
            var json = JsonValue.Parse(text);
            var values = new double[Names.Length];
            for (int i = 0; i < values.Length; i++)
                values[i] = json[Names[i]].AsDouble();
            return new WalkHabits(values);
        }

        public string ToJson(string note)
        {
            var lines = new List<string> { $"  \"note\": \"{note}\"" };
            for (int i = 0; i < Names.Length; i++)
                lines.Add($"  \"{Names[i]}\": {values[i].ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)}");
            return "{\n" + string.Join(",\n", lines) + "\n}\n";
        }
    }

    /// <summary>
    /// How somebody walks among others. They look at some directions and paces, foresee where everybody will be in the next
    /// seconds, and take what is best: on towards the goal, not into anybody, not over what lies on the ground, with a turn as
    /// small as possible, and on the right side of whoever comes towards them. Whoever waits for long makes do with less room, so
    /// two people never block each other for ever. Nothing here knows about Unity.
    /// </summary>
    public sealed class WalkSense
    {
        private static readonly double[] Turns = { 0, 10, -10, 20, -20, 32, -32, 46, -46, 62, -62, 82, -82, 110, -110 };
        private static readonly double[] Paces = { 1, 0.7, 0.4 };

        public WalkHabits Habits = new WalkHabits();
        /// <summary>1 for somebody who sees everything. Whoever carries something on the head sees less far.</summary>
        public double Attention = 1;
        private double Foresight => Attention * Habits.Foresight;
        /// <summary>What a place costs, as in <see cref="GroundMap.CostAt"/>. Null: all the same.</summary>
        public Func<Spot, double> Ground;
        /// <summary>How far somebody can go in a direction before a wall, up to a metre or so. Null: no walls.</summary>
        public Func<Spot, double, double, double> Free;

        /// <param name="wayX">Where the way goes on from here. Together with wayZ a unit vector.</param>
        /// <param name="pace">Metres in a second, when nothing is in the way.</param>
        /// <param name="nowX">How they move now.</param>
        /// <param name="left">Metres to the goal. Nobody looks at what comes after it.</param>
        /// <param name="waited">Seconds since they last got on well.</param>
        public Step Decide(Spot place, double wayX, double wayZ, double pace, double nowX, double nowZ, double left, double waited,
            IReadOnlyList<Neighbour> neighbours)
        {
            double now = Math.Sqrt(nowX * nowX + nowZ * nowZ);
            // Whoever waits for long squeezes past.
            double narrow = 1 - Habits.Squeeze * Math.Min(1, Math.Max(0, waited - 0.6) / 2.5);
            double here = Ground == null ? 1 : Math.Min(6, Ground(place));
            // To stand still costs nothing at first, except the time.
            double best = Meetings(place, 0, 0, left, pace, narrow, neighbours, out int minds) + Habits.Stop + Habits.Impatience * Math.Min(3, waited);
            var step = new Step { Minds = minds, Waits = true };
            foreach (double turn in Turns)
            {
                double angle = turn * Math.PI / 180, cos = Math.Cos(angle), sin = Math.Sin(angle);
                // A positive turn goes to the right.
                double x = wayX * cos + wayZ * sin, z = wayZ * cos - wayX * sin;
                double cost = Habits.Away * (1 - cos) + (turn < 0 ? Habits.Right : 0);
                if (now > 0.2)
                    cost += Habits.Turn * (1 - (x * nowX + z * nowZ) / now);
                if (Free != null)
                {
                    double reach = Math.Min(0.9, Math.Max(left, 0.2)), free = Free(place, x, z);
                    if (free < 0.12)
                        continue;
                    if (free < reach)
                        cost += Habits.Wall * (1 - free / reach);
                }
                if (Ground != null)
                {
                    double rough = 0;
                    foreach (double ahead in new[] { 0.35, 0.7, 1.1 })
                        rough += Math.Min(6, Ground(new Spot(place.X + x * Math.Min(ahead, left), place.Z + z * Math.Min(ahead, left)))) / 3;
                    cost += Habits.Rough * Math.Max(0, rough - Math.Min(here, 2));
                }
                foreach (double part in Paces)
                {
                    double all = cost + Habits.Slow * (1 - part);
                    if (all >= best)
                        continue;
                    all += Meetings(place, x * pace * part, z * pace * part, left, pace, narrow, neighbours, out int who);
                    if (all >= best)
                        continue;
                    best = all;
                    step = new Step { SpeedX = x * pace * part, SpeedZ = z * pace * part, Minds = who };
                }
            }
            if (step.Minds < 0)
                step.Minds = minds;
            return step;
        }

        /// <summary>What it costs to go on like this among the others, and because of whom.</summary>
        private double Meetings(Spot place, double speedX, double speedZ, double left, double pace, double narrow, IReadOnlyList<Neighbour> neighbours, out int who)
        {
            double sum = 0, worst = 0.05, until = Math.Min(Foresight, left / Math.Max(pace, 0.1) + 0.4);
            who = -1;
            for (int i = 0; i < neighbours.Count; i++)
            {
                var other = neighbours[i];
                double x = other.Place.X - place.X, z = other.Place.Z - place.Z;
                double vx = speedX - other.SpeedX, vz = speedZ - other.SpeedZ, fast = vx * vx + vz * vz;
                double when = fast < 1e-6 ? 0 : Math.Max(0, Math.Min(until, (x * vx + z * vz) / fast));
                double dx = x - when * vx, dz = z - when * vz, near = Math.Sqrt(dx * dx + dz * dz), room = other.Room * narrow;
                if (near >= room)
                    continue;
                // What happens soon counts more, and a touch counts more than a narrow pass.
                double tight = 1 - near / room, soon = 1 - Habits.Fades * when / Foresight;
                double cost = (0.4 + 0.6 * other.GivesWay) * soon * (Habits.Near * tight + Habits.Touch * tight * tight);
                // Already too near: every way out is a good one.
                if (when == 0 && fast > 1e-6)
                    cost *= 0.35;
                sum += cost;
                if (cost > worst)
                    (worst, who) = (cost, other.Id);
            }
            return sum;
        }

        /// <summary>
        /// The point on the way that somebody walks towards: a little ahead of the nearest point, so corners become curves.
        /// </summary>
        /// <param name="way">The corners, with the place where the way begins as the first one.</param>
        /// <param name="next">The corner that they walk to now, 1 at first. It goes on when a corner is passed.</param>
        /// <param name="off">How far away from the way they are.</param>
        /// <param name="left">Metres to the end along the way.</param>
        public static Spot Ahead(Spot place, IReadOnlyList<Spot> way, ref int next, double ahead, out double off, out double left)
        {
            // Never back to a part that lies behind.
            int best = next;
            double nearest = double.PositiveInfinity, bestPart = 0;
            for (int i = next; i < way.Count && i <= next + 2; i++)
            {
                Spot from = way[i - 1], to = way[i];
                double x = to.X - from.X, z = to.Z - from.Z, long2 = x * x + z * z;
                double part = long2 < 1e-9 ? 1 : Math.Max(0, Math.Min(1, ((place.X - from.X) * x + (place.Z - from.Z) * z) / long2));
                double far = place.To(new Spot(from.X + part * x, from.Z + part * z));
                if (far >= nearest - 0.02)
                    continue;
                (nearest, best, bestPart) = (far, i, part);
            }
            next = best;
            off = nearest;
            Spot start = way[next - 1];
            var on = new Spot(start.X + bestPart * (way[next].X - start.X), start.Z + bestPart * (way[next].Z - start.Z));
            left = on.To(way[next]);
            for (int i = next + 1; i < way.Count; i++)
                left += way[i - 1].To(way[i]);
            for (int i = next; ; i++)
            {
                double rest = on.To(way[i]);
                if (rest >= ahead)
                    return new Spot(on.X + ahead / rest * (way[i].X - on.X), on.Z + ahead / rest * (way[i].Z - on.Z));
                if (i == way.Count - 1)
                    return way[i];
                ahead -= rest;
                on = way[i];
            }
        }
    }
}
