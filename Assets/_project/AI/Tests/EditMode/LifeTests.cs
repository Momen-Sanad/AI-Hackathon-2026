using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    public sealed class LifeTests
    {
        private static LifeScript Script => LifeScript.Parse(TestData.Read("life.json"));

        private static readonly double Day = Script.Rules.DaySeconds;

        private static LifeSimulation Village(int seed = 1)
        {
            var life = new LifeSimulation(Script, seed);
            foreach (var (id, x, z) in new[] { ("meryt", 2.4, -1.7), ("amennakht", 4.2, 1.6), ("tomb_worker", -3.2, -8), ("water_carrier", -7.4, 0.2), ("gardener", 1.8, 8.9) })
                life[id].Place = new Spot(x, z);
            return life;
        }

        /// <summary>Walks everybody in straight lines. The game uses the streets.</summary>
        private static void Run(LifeSimulation life, double seconds, Action everyStep = null)
        {
            for (double time = 0; time < seconds; time += 0.1)
            {
                life.Step(0.1);
                foreach (var person in life.People.Where(item => item.IsWalking))
                {
                    double left = person.Place.To(person.Goal), stop = person.Partner == null ? 0.1 : 1.2;
                    if (left <= stop + 0.05)
                    {
                        life.Arrive(person);
                        continue;
                    }
                    double step = Math.Min(0.13, left - stop) / left;
                    person.Place = new Spot(person.Place.X + (person.Goal.X - person.Place.X) * step, person.Place.Z + (person.Goal.Z - person.Place.Z) * step);
                }
                everyStep?.Invoke();
            }
        }

        [Test]
        public void EverybodyHasADayOfTheirOwn()
        {
            var life = Village();
            var done = life.People.ToDictionary(person => person, _ => new HashSet<Doing>());
            Run(life, 5 * Day, () => { foreach (var person in life.People) done[person].Add(person.Doing); });
            foreach (var person in life.People.Where(item => item.Profile.Lives))
                foreach (var doing in new[] { Doing.Work, Doing.Rest, Doing.Buy, Doing.Pray, Doing.Talk, Doing.Fetch })
                    Assert.IsTrue(done[person].Contains(doing), $"{person.Id} never did this: {doing}");
        }

        [Test]
        public void NobodyIsEverStuck([Range(1, 12)] int seed)
        {
            var life = Village(seed);
            var since = life.People.ToDictionary(person => person, _ => (Doing.Work, 0.0));
            Run(life, 4 * Day, () =>
            {
                foreach (var person in life.People.Where(item => item.Profile.Lives))
                {
                    if (since[person].Item1 != person.Doing)
                        since[person] = (person.Doing, life.Time);
                    if (person.Doing is Doing.Talk or Doing.Quarrel or Doing.Down)
                        Assert.That(life.Time - since[person].Item2 < 70, $"{person.Id} is in {person.Doing} since {since[person].Item2:0}");
                }
            });
        }

        /// <summary>Two days without news of a fall for no reason, and not one quarrel after the other.</summary>
        [Test]
        public void TroubleIsRareAndHasAReason()
        {
            int fell = 0, bumps = 0, quarrels = 0;
            const int games = 12, days = 3;
            for (int seed = 1; seed <= games; seed++)
            {
                var life = Village(seed);
                life.Happened += what =>
                {
                    if (what.Kind == LifeEventKind.Fell)
                        Assert.That(Script.Things.Any(thing => thing.Name.English == what.About?.English), "there is always something to trip over");
                    if (what.Kind == LifeEventKind.KnockedDown)
                        Assert.IsNotNull(what.B);
                    fell += what.Kind is LifeEventKind.Fell or LifeEventKind.KnockedDown ? 1 : 0;
                    bumps += what.Kind == LifeEventKind.Apologized ? 1 : 0;
                    quarrels += what.Kind == LifeEventKind.Quarrel ? 1 : 0;
                };
                Run(life, days * Day);
            }
            double each = games * days;
            TestContext.WriteLine($"a day: {fell / each:0.0} falls, {bumps / each:0.0} bumps, {quarrels / each:0.0} quarrels");
            Assert.That(fell / each, Is.InRange(0.1, 1));
            Assert.That(bumps / each, Is.LessThan(2));
            Assert.That(quarrels / each, Is.LessThan(1.5));
        }

        [Test]
        public void AtNightTheVillageSleepsAndInTheMorningEverybodyWorks()
        {
            var life = Village(4);
            var people = life.People.Where(person => person.Profile.Lives).ToList();
            Run(life, 0.96 * Day);
            Assert.IsTrue(life.IsNight);
            Assert.That(people.Count(person => person.Sleeps) >= 6, $"{people.Count(person => person.Sleeps)} of 9 sleep");
            Run(life, 0.14 * Day);
            Assert.IsFalse(people.Any(person => person.Sleeps), string.Join(", ", people.Where(person => person.Sleeps).Select(person => person.Id + " " + person.Left)) + $" at {life.DayShare}");
            // Many fetch water first.
            Run(life, 0.08 * Day);
            Assert.That(people.Count(person => person.Doing == Doing.Work) >= 6, string.Join(", ", people.Select(person => person.Id + " " + person.Doing)));
            // The button for the next day wakes them, too.
            Run(life, 0.77 * Day);
            life.MoveClock(0.08);
            Run(life, 10);
            Assert.IsFalse(people.Any(person => person.Sleeps), string.Join(", ", people.Where(person => person.Sleeps).Select(person => person.Id + " " + person.Left)) + $" at {life.DayShare}");
        }

        [Test]
        public void EverybodyFindsWordsAtEveryHourAndPlace()
        {
            var script = Script;
            foreach (var line in script.Talk.All)
                Assert.That(line.Arabic, Is.Not.Empty);
            var life = Village(6);
            var random = new Random(1);
            var said = new HashSet<string>();
            void Check(List<TalkLine> lines)
            {
                foreach (var line in lines)
                {
                    Assert.IsFalse((line.Text.English + line.Text.Arabic).IndexOfAny(new[] { '{', '}', '|' }) >= 0, line.Text.English + line.Text.Arabic);
                    Assert.IsNotNull(line.Speaker);
                    said.Add(line.Text.English);
                }
            }
            var welcomes = new int[2];
            for (int hour = 0; hour < 20; hour++)
            {
                Run(life, Day / 20);
                for (int i = 0; i < 2; i++)
                    if (script.Talk.Welcome(life, i == 0, random) is { } welcome)
                    {
                        Check(welcome);
                        welcomes[i]++;
                    }
                foreach (var a in life.People.Where(person => person.Profile.Lives))
                {
                    foreach (var b in life.People.Where(person => person != a))
                        Check(script.Talk.Between(life, a, b, random));
                    if (script.Talk.Alone(life, a, random) is { } alone)
                        Check(alone);
                }
            }
            Assert.That(said.Count, Is.GreaterThan(150), "different lines in one day");
            // Whoever comes to the books or to the temple is welcomed there, at most hours of the day.
            Assert.That(welcomes.Min(), Is.GreaterThan(4), string.Join(" and ", welcomes));
        }

        [Test]
        public void TheSameSeedGivesTheSameDay()
        {
            string Diary()
            {
                var script = Script;
                var life = Village(5);
                var lines = new List<string>();
                life.Happened += what => lines.Add(script.Say(what).English);
                Run(life, 300);
                return string.Join("\n", lines);
            }
            Assert.AreEqual(Diary(), Diary());
        }

        [Test]
        public void HelpComesFromKindnessAndRankCounts()
        {
            var life = Village();
            // Both stand beside the one who fell, so that only who they are decides. The way there counts, too.
            life["healer"].Place = life["trader"].Place = life["potter"].Place;
            Assert.That(life.WishToHelp(life["healer"], life["potter"]) > life.WishToHelp(life["trader"], life["potter"]));
            var foreman = life["foreman"];
            life["washerman"].Place = life["healer"].Place = foreman.Place;
            Assert.That(life.WishToHelp(foreman, life["healer"]) > life.WishToHelp(foreman, life["washerman"]), "a step down in rank costs something");
        }

        [Test]
        public void HungerMakesQuarrelsAndRankHoldsThemBack()
        {
            var life = Village();
            double before = life.QuarrelRisk(life["potter"], life["trader"]);
            life.DaysLate = 6;
            Assert.That(life.QuarrelRisk(life["potter"], life["trader"]) > before);
            life.DaysLate = 0;
            Assert.That(life.QuarrelRisk(life["washerman"], life["foreman"]) < life.QuarrelRisk(life["foreman"], life["washerman"]));
        }

        [Test]
        public void NewsAboutThePlayerTravelsFromMouthToMouth()
        {
            var life = Village(3);
            double before = life.People.Average(person => person.TrustInPlayer);
            life.Taught("meryt");
            Assert.AreEqual(1, life.People.Count(person => person.TrustInPlayer > before + 0.02));
            Run(life, 3 * Day);
            Assert.That(life.People.Count(person => person.TrustInPlayer > before + 0.02) >= 5);
        }

        [Test]
        public void ThePlayerCanHelpAndWitnessesSeeIt()
        {
            var life = Village(2);
            Person fallen = null;
            Run(life, 6000, () => fallen ??= life.People.FirstOrDefault(person => person.Doing == Doing.Down) is { } one && life.HelpByPlayer(one) ? one : null);
            Assert.IsNotNull(fallen);
            Assert.That(fallen.TrustInPlayer > 0.6);
            Assert.AreEqual(LifeEventKind.GreetsWarmly, life.Greet(fallen));
            Assert.AreNotEqual(LifeEventKind.GreetsWarmly, Village().Greet(Village()["foreman"]));
        }

        [Test]
        public void AQuietVillageHasNoTrouble()
        {
            var life = Village();
            life.IsQuiet = true;
            var kinds = new HashSet<LifeEventKind>();
            life.Happened += what => kinds.Add(what.Kind);
            Run(life, 2 * Day);
            Assert.IsFalse(kinds.Where(kind => kind is LifeEventKind.Fell or LifeEventKind.Quarrel or LifeEventKind.Stung).Any());
        }

        [Test]
        public void EveryEventCanBeSaidInBothLanguages()
        {
            var script = Script;
            var life = new LifeSimulation(script, 1);
            foreach (LifeEventKind kind in Enum.GetValues(typeof(LifeEventKind)))
                foreach (string who in new[] { "baker", "trader" })
                {
                    var line = script.Say(new LifeEvent(kind, life[who], life["meryt"], script.Quarrels[0]));
                    Assert.IsFalse((line.English + line.Arabic).IndexOfAny(new[] { '{', '}', '|' }) >= 0, line.English + line.Arabic);
                }
        }
    }
}
