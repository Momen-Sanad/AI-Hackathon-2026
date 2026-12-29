using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    /// <summary>The map of the ground, the way over it, and the steps among other people.</summary>
    public class WalkTests
    {
        private static GroundMap Map(params string[] rows) => GroundMap.Parse($"0 0 1 {rows[0].Length} {rows.Length}\n" + string.Join("\n", rows));

        /// <summary>How many metres of the way lie on this ground.</summary>
        private static double On(GroundMap map, List<Spot> way, Ground ground)
        {
            double sum = 0;
            for (int i = 1; i < way.Count; i++)
                for (double part = 0.005; part < 1; part += 0.01)
                    if (map.At(new Spot(way[i - 1].X + part * (way[i].X - way[i - 1].X), way[i - 1].Z + part * (way[i].Z - way[i - 1].Z))) == ground)
                        sum += 0.01 * way[i - 1].To(way[i]);
            return sum;
        }

        [Test]
        public void TheMapIsTheSameAfterWriting()
        {
            var map = Map("#..=", "~r\"o", "++..");
            Assert.AreEqual(Ground.Floor, map.At(new Spot(0.5, 0.5)));
            Assert.AreEqual(Ground.Blocked, map.At(new Spot(0.5, 2.5)));
            Assert.AreEqual(Ground.Thing, map.At(new Spot(3.5, 1.5)));
            Assert.AreEqual(Ground.Blocked, map.At(new Spot(-1, 0)));
            Assert.AreEqual(map.Write(), GroundMap.Parse(map.Write()).Write());
            Assert.Throws<FormatException>(() => GroundMap.Parse("0 0 1 3 1\n.."));
        }

        [Test]
        public void TheWayGoesAroundAWall()
        {
            var map = Map(".......", ".......", "...#...", "...#...", "...#...");
            Spot start = new(1.5, 0.5), goal = new(5.5, 0.5);
            var way = map.Way(start, goal);
            Assert.AreEqual(0, On(map, way, Ground.Blocked), 0.1);
            Assert.AreEqual(0, way.Last().To(goal), 1e-9);
            Assert.IsNull(Map(".#....", ".#....").Way(new Spot(0.5, 0.5), new Spot(4.5, 0.5)));
        }

        [Test]
        public void WhatTheGamePutsThereIsAWallToo()
        {
            var map = Map(".......", ".......", ".......", ".......", ".......");
            Spot start = new(1.5, 0.5), goal = new(5.5, 0.5);
            Assert.Less(On(map, map.Way(start, goal), Ground.Sand), 4.7);
            map.Block(place => place.X > 3 && place.X < 4 && place.Z < 3);
            var way = map.Way(start, goal);
            Assert.AreEqual(0, On(map, way, Ground.Blocked), 0.1);
            Assert.Greater(On(map, way, Ground.Sand), 5);
            map.Block(place => place.X > 3 && place.X < 4);
            Assert.Less(map.Way(start, goal).Last().X, 3, "the way ends beside the wall");
        }

        [Test]
        public void PeopleGoAroundARugButCrossOneThatIsEverywhere()
        {
            var map = Map(".........", ".........", "...rrr...", "...rrr...", ".........", ".........");
            Spot start = new(0.5, 2.5), goal = new(8.5, 2.5);
            Assert.Less(On(map, map.Way(start, goal), Ground.Rug), 0.4);
            map = Map("...rrr...", "...rrr...", "...rrr...");
            Assert.AreEqual(3, On(map, map.Way(new Spot(0.5, 1.5), new Spot(8.5, 1.5)), Ground.Rug), 0.1);
        }

        [Test]
        public void PeopleKeepToTheLane()
        {
            var map = Map("............", "============", "............", "............", "............");
            Spot start = new(0.5, 2.5), goal = new(11.5, 2.5);
            var way = map.Way(start, goal);
            Assert.Greater(On(map, way, Ground.Lane), 6, "the lane is worth a small step aside");
        }

        [Test]
        public void SomebodyWhoStandsThereIsPlannedAround()
        {
            var map = Map(Enumerable.Repeat(new string('.', 13), 7).ToArray());
            Spot start = new(0.5, 3.5), goal = new(12.5, 3.5), standing = new(6.5, 3.5);
            Assert.AreEqual(2, map.Way(start, goal).Count);
            map.Crowd(new[] { standing }, 1.2);
            Assert.Greater(map.Way(start, goal).Count, 2);
            map.Crowd(new Spot[0]);
            Assert.AreEqual(2, map.Way(start, goal).Count);
        }

        [Test]
        public void TheVillageIsConnectedAndTheLakeIsNot()
        {
            var map = GroundMap.Parse(TestData.Read("ground.txt"));
            var life = LifeScript.Parse(TestData.Read("life.json"));
            map.Add(life);
            Assert.AreEqual(Ground.Blocked, map.At(new Spot(-12, 2.5)), "the lake");
            Assert.AreEqual(Ground.Lane, map.At(new Spot(0.5, -6)));
            var places = life.People.Where(person => person.Lives).SelectMany(person => person.Day.Select(shift => shift.Place).Append(person.Home))
                .Concat(life.Water).Concat(life.Prayer).Concat(life.Library).ToList();
            foreach (var place in places)
            {
                var way = map.Way(new Spot(0.5, -6), place);
                Assert.IsNotNull(way, $"nobody gets to ({place.X}, {place.Z})");
                Assert.IsTrue(way.Last().To(place) < 2.2, $"the way ends at ({way.Last().X}, {way.Last().Z}), not at ({place.X}, {place.Z})");
            }
        }

        // ---------------------------------------------------------------- Steps

        private sealed class Walker
        {
            public Spot Place, Goal;
            public double X, Z, Waited;
        }

        /// <summary>Everybody walks to their goal. Returns the smallest distance between two people, and whether all arrived.</summary>
        private static (double nearest, bool arrived) Walk(double seconds, params Walker[] people)
        {
            const double dt = 0.05;
            var sense = new WalkSense();
            double nearest = double.PositiveInfinity;
            for (double time = 0; time < seconds; time += dt)
            {
                var steps = people.Select(person =>
                {
                    double x = person.Goal.X - person.Place.X, z = person.Goal.Z - person.Place.Z, left = Math.Sqrt(x * x + z * z);
                    if (left < 0.1)
                        return default;
                    var others = people.Where(other => other != person).Select(other => new Neighbour
                        { Place = other.Place, SpeedX = other.X, SpeedZ = other.Z, Room = 0.85, GivesWay = 0.5 }).ToList();
                    return sense.Decide(person.Place, x / left, z / left, 1.3, person.X, person.Z, left, person.Waited, others);
                }).ToList();
                for (int i = 0; i < people.Length; i++)
                {
                    var person = people[i];
                    (person.X, person.Z) = (person.X + 0.3 * (steps[i].SpeedX - person.X), person.Z + 0.3 * (steps[i].SpeedZ - person.Z));
                    person.Waited = Math.Sqrt(person.X * person.X + person.Z * person.Z) > 0.5 ? 0 : person.Waited + dt;
                    person.Place = new Spot(person.Place.X + person.X * dt, person.Place.Z + person.Z * dt);
                }
                for (int i = 0; i < people.Length; i++)
                    for (int j = 0; j < i; j++)
                        nearest = Math.Min(nearest, people[i].Place.To(people[j].Place));
            }
            return (nearest, people.All(person => person.Place.To(person.Goal) < 0.35));
        }

        [Test]
        public void TwoWhoMeetPassOnTheRight()
        {
            var one = new Walker { Place = new Spot(-5, 0), Goal = new Spot(5, 0) };
            var two = new Walker { Place = new Spot(5, 0), Goal = new Spot(-5, 0) };
            Walk(3.9, one, two);
            // Whoever walks to the east has the south on the right.
            Assert.IsTrue(one.Place.Z < 0 && two.Place.Z > 0, $"{one.Place.Z:0.00} and {two.Place.Z:0.00}");
            var (nearest, arrived) = Walk(8, one, two);
            Assert.IsTrue(arrived);
            Assert.Greater(nearest, 0.6);
        }

        [Test]
        public void SixWhoCrossInOnePlaceDoNotTouch()
        {
            var people = Enumerable.Range(0, 6).Select(i => i * Math.PI / 3 + 0.05 * i).Select(angle => new Walker
                { Place = new Spot(5 * Math.Cos(angle), 5 * Math.Sin(angle)), Goal = new Spot(-5 * Math.Cos(angle), -5 * Math.Sin(angle)) }).ToArray();
            var (nearest, arrived) = Walk(25, people);
            Assert.IsTrue(arrived);
            Assert.Greater(nearest, 0.4);
        }

        [Test]
        public void SomebodyWhoStandsInTheWayIsWalkedAround()
        {
            var one = new Walker { Place = new Spot(-4, 0), Goal = new Spot(4, 0) };
            var two = new Walker { Place = new Spot(0, 0), Goal = new Spot(0, 0) };
            var (nearest, arrived) = Walk(10, one, two);
            Assert.IsTrue(arrived);
            Assert.Greater(nearest, 0.6);
        }

        [Test]
        public void TheWayIsFollowedAroundItsCorners()
        {
            var way = new List<Spot> { new(0, 0), new(4, 0), new(4, 4) };
            int next = 1;
            var ahead = WalkSense.Ahead(new Spot(0, 0), way, ref next, 1, out _, out double left);
            Assert.AreEqual(1, ahead.X, 1e-9);
            Assert.AreEqual(8, left, 1e-9);
            ahead = WalkSense.Ahead(new Spot(3.5, 0), way, ref next, 1, out double off, out left);
            Assert.IsTrue(ahead.Z > 0.4 && off < 0.01 && Math.Abs(left - 4.5) < 1e-9);
            WalkSense.Ahead(new Spot(4.2, 2), way, ref next, 1, out off, out left);
            Assert.AreEqual(2, next);
            Assert.AreEqual(0.2, off, 1e-9);
        }
    }
}
