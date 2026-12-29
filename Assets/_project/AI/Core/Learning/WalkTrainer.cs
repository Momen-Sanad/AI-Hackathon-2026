using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>How a minute of walking went.</summary>
    public sealed class WalkResult
    {
        /// <summary>How fast they came nearer to their goals, as a share of their pace.</summary>
        public double Progress;
        /// <summary>Shares of the walking time: touching somebody, and nearer than most people like.</summary>
        public double Touching, TooNear;
        /// <summary>Radians in a second.</summary>
        public double Turning;
        /// <summary>How much worse than a lane the ground was.</summary>
        public double Rough;
        /// <summary>Share of the time without getting on at all.</summary>
        public double Standing;
        /// <summary>To get there counts, and to touch somebody counts most.</summary>
        public double Score => 2 * Progress - 6 * Touching - 1.2 * TooNear - 0.12 * Turning - 0.15 * Rough - 0.5 * Standing;
    }

    /// <summary>
    /// Nine people walk through the real map of the village, with two who stand about and a player who runs. The bodies turn,
    /// speed up and slow down as those of the game do. <see cref="Improve"/> looks for better <see cref="WalkHabits"/> by the
    /// cross-entropy method: try many, keep the best quarter, and look around those.
    /// </summary>
    public sealed class WalkTrainer
    {
        private const double Tick = 0.05, Accelerates = 1.6, TurnsHead = 3.6;
        private readonly GroundMap map;
        private readonly List<Spot> places;
        private readonly Random random;
        private readonly double[] mean, spread;

        public WalkTrainer(GroundMap map, LifeScript script, int seed)
        {
            this.map = map;
            random = new Random(seed);
            places = script.People.Where(person => person.Lives).SelectMany(person => person.Day.Select(shift => shift.Place).Append(person.Home))
                .Concat(script.Water).Concat(script.Prayer).Where(place => place.X > -20).ToList();
            mean = new WalkHabits().Values.ToArray();
            spread = mean.Select(value => 0.45 * value + 0.02).ToArray();
        }

        public WalkHabits Learned => new WalkHabits(mean);

        /// <summary>The habits to try in this round.</summary>
        public List<WalkHabits> Ideas(int count) => Enumerable.Range(0, count)
            .Select(i => i == 0 ? Learned : new WalkHabits(mean.Select((value, j) => value + spread[j] * Normal()).ToArray())).ToList();

        public void Improve(IReadOnlyList<WalkHabits> ideas, IReadOnlyList<double> scores)
        {
            var best = Enumerable.Range(0, ideas.Count).OrderByDescending(i => scores[i]).Take(Math.Max(2, ideas.Count / 4)).Select(i => ideas[i].Values).ToList();
            for (int j = 0; j < mean.Length; j++)
            {
                double middle = best.Average(values => values[j]);
                double wide = Math.Sqrt(best.Average(values => (values[j] - middle) * (values[j] - middle)));
                mean[j] = 0.2 * mean[j] + 0.8 * middle;
                spread[j] = 0.3 * spread[j] + 0.7 * wide;
            }
        }

        private double Normal() => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());

        // ---------------------------------------------------------------- One minute

        private sealed class Walker
        {
            public Spot Place, Got;
            public double Pace, Speed, HeadX, HeadZ, Facing, Waits, ThinksAt, GotAt, PlannedAt;
            public List<Spot> Way;
            public int Next;
            public Step Step;
            public readonly WalkSense Sense = new WalkSense();
            public double X => HeadX * Speed;
            public double Z => HeadZ * Speed;
        }

        /// <summary>The same seed is always the same minute. The map is used by one thread at a time.</summary>
        public static WalkResult Walk(GroundMap map, IReadOnlyList<Spot> places, WalkHabits habits, int seed, double seconds = 60)
        {
            var random = new Random(seed);
            Spot Somewhere() => places[random.Next(places.Count)];
            var walkers = Enumerable.Range(0, 9).Select(i => new Walker { Place = map.Open(new Spot(0.5, -6), Somewhere(), 2.5) ?? new Spot(0.5, -6 + 0.8 * i), Pace = 1.3 * (0.93 + 0.14 * random.NextDouble()) }).ToList();
            var standing = new[] { new Spot(0.5 + 2 * random.NextDouble(), -4 + 3 * random.NextDouble()), Somewhere() };
            var player = new Walker { Place = new Spot(0.5, -8), Pace = 3.1 };
            foreach (var walker in walkers)
            {
                walker.Sense.Habits = habits;
                walker.Sense.Ground = place => map.CostAt(place);
                walker.Sense.Free = (place, x, z) => Free(map, place, x, z);
                walker.Waits = 3 * random.NextDouble();
            }
            var result = new WalkResult();
            double walking = 0;
            var near = new List<Neighbour>();
            for (double time = 0; time < seconds; time += Tick)
            {
                Run(player, time);
                foreach (var walker in walkers)
                {
                    if (walker.Way == null)
                    {
                        if (time < walker.Waits)
                            continue;
                        var goal = Somewhere();
                        if (standing.Concat(walkers.Where(other => other != walker).Select(other => other.Way?.Last() ?? other.Place)).Any(place => place.To(goal) < 0.8))
                            continue;
                        Plan(walker, goal, time);
                        if (walker.Way == null)
                            continue;
                    }
                    var ahead = WalkSense.Ahead(walker.Place, walker.Way, ref walker.Next, 0.9, out double off, out double left);
                    left += off;
                    double x = ahead.X - walker.Place.X, z = ahead.Z - walker.Place.Z, far = Math.Sqrt(x * x + z * z);
                    if (left < 0.12 || far < 1e-6)
                    {
                        walker.Way = null;
                        walker.Speed = 0;
                        walker.Waits = time + 1.5 * random.NextDouble();
                        continue;
                    }
                    (x, z) = (x / far, z / far);
                    if (time >= walker.ThinksAt)
                    {
                        walker.ThinksAt = time + 0.1;
                        double waited = time - walker.GotAt;
                        if ((off > 1.3 || waited > 1.6) && time - walker.PlannedAt > 1.6)
                            Plan(walker, walker.Way.Last(), time);
                        near.Clear();
                        foreach (var other in walkers)
                            if (other != walker && other.Place.To(walker.Place) < 5)
                                near.Add(new Neighbour { Place = other.Place, SpeedX = other.X, SpeedZ = other.Z, Room = other.Way == null ? 0.8 : 0.88, GivesWay = other.Way == null ? 1 : 0.5 });
                        foreach (var place in standing)
                            near.Add(new Neighbour { Place = place, Room = 0.8, GivesWay = 1 });
                        near.Add(new Neighbour { Place = player.Place, SpeedX = player.X, SpeedZ = player.Z, Room = 0.95, GivesWay = 1 });
                        walker.Step = walker.Sense.Decide(walker.Place, x, z, walker.Pace * GroundMap.PaceOn(map.At(walker.Place)), walker.X, walker.Z, left, waited, near);
                    }
                    double wanted = 0, wx = x, wz = z, speed = walker.Step.Speed;
                    if (speed > 0.05)
                        (wx, wz) = (walker.Step.SpeedX / speed, walker.Step.SpeedZ / speed);
                    double angle = Math.Atan2(wx, wz), turn = Wrap(angle - walker.Facing);
                    walker.Facing += Math.Max(-3.4 * Tick, Math.Min(3.4 * Tick, 0.35 * turn));
                    double degrees = Math.Abs(turn) * 180 / Math.PI;
                    if (walker.Speed > 0.05 || degrees < 15)
                        wanted = speed * Math.Max(0, Math.Min(1, (70 - degrees) / 55));
                    wanted = Math.Min(wanted, Math.Max(0.25, Math.Sqrt(2 * Accelerates * left)));
                    walker.Speed += Math.Max(-1.6 * Accelerates * Tick, Math.Min(Accelerates * Tick, wanted - walker.Speed));
                    double head = Math.Atan2(walker.HeadX, walker.HeadZ), bend = walker.Speed < 0.1 ? 0 : Math.Max(-TurnsHead * Tick, Math.Min(TurnsHead * Tick, Wrap(angle - head)));
                    head = walker.Speed < 0.1 ? angle : head + bend;
                    (walker.HeadX, walker.HeadZ) = (Math.Sin(head), Math.Cos(head));
                    var to = new Spot(walker.Place.X + walker.X * Tick, walker.Place.Z + walker.Z * Tick);
                    if (map.At(to) == Ground.Blocked)
                        to = map.At(new Spot(to.X, walker.Place.Z)) != Ground.Blocked ? new Spot(to.X, walker.Place.Z)
                            : map.At(new Spot(walker.Place.X, to.Z)) != Ground.Blocked ? new Spot(walker.Place.X, to.Z) : walker.Place;
                    walker.Place = to;
                    if (walker.Place.To(walker.Got) > 0.4)
                        (walker.Got, walker.GotAt) = (walker.Place, time);

                    walking += Tick;
                    result.Progress += Tick * (walker.X * x + walker.Z * z) / walker.Pace;
                    result.Turning += Math.Abs(bend);
                    result.Rough += Tick * Math.Min(4, Math.Max(0, map.CostAt(walker.Place) - 1.35));
                    result.Standing += walker.Speed < 0.15 && time - walker.GotAt > 1 ? Tick : 0;
                    double nearest = walkers.Where(other => other != walker).Select(other => other.Place).Concat(standing).Append(player.Place).Min(place => place.To(walker.Place));
                    result.Touching += nearest < 0.52 ? Tick : 0;
                    result.TooNear += nearest < 0.72 ? Tick : 0;
                }
            }
            result.Progress /= walking;
            result.Touching /= walking;
            result.TooNear /= walking;
            result.Turning /= walking;
            result.Rough /= walking;
            result.Standing /= walking;
            return result;

            void Plan(Walker walker, Spot goal, double time)
            {
                map.Crowd(standing.Concat(walkers.Where(other => other != walker && other.Way == null).Select(other => other.Place)).Where(place => place.To(goal) > 0.5));
                (walker.Way, walker.Next, walker.PlannedAt, walker.ThinksAt) = (map.Way(walker.Place, goal), 1, time, 0);
                (walker.Got, walker.GotAt) = (walker.Place, time);
            }

            // A player looks at the goal, not at the people.
            void Run(Walker one, double time)
            {
                if (one.Way == null)
                {
                    one.Speed = 0;
                    if (time < one.Waits)
                        return;
                    map.Crowd(new Spot[0]);
                    (one.Way, one.Next) = (map.Way(one.Place, Somewhere()), 1);
                    if (one.Way == null)
                        return;
                }
                var ahead = WalkSense.Ahead(one.Place, one.Way, ref one.Next, 0.5, out _, out double left);
                double x = ahead.X - one.Place.X, z = ahead.Z - one.Place.Z, far = Math.Sqrt(x * x + z * z);
                if (left < 0.2 || far < 1e-6)
                {
                    (one.Way, one.Waits, one.Speed) = (null, time + 5 * random.NextDouble(), 0);
                    return;
                }
                (one.HeadX, one.HeadZ, one.Speed) = (x / far, z / far, one.Pace);
                one.Place = new Spot(one.Place.X + one.X * Tick, one.Place.Z + one.Z * Tick);
            }
        }

        public WalkResult Walk(WalkHabits habits, int seed) => Walk(map, places, habits, seed);

        private static double Wrap(double angle) => Math.Atan2(Math.Sin(angle), Math.Cos(angle));

        private static double Free(GroundMap map, Spot place, double x, double z)
        {
            for (double far = 0.12; far < 0.95; far += 0.12)
                if (map.At(new Spot(place.X + far * x, place.Z + far * z)) == Ground.Blocked)
                    return far - 0.12;
            return 0.95;
        }
    }
}
