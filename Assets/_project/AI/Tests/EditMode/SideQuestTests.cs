using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Thoth.AI.Tests
{
    /// <summary>The eight side quests, each played by a player who walks to what the goal says and presses a button.</summary>
    public sealed class SideQuestTests
    {
        private static readonly string[] Ids = { "quarrel", "basket", "whoTold", "baker", "water", "record", "delivery", "doors" };

        [Test]
        public void ASavedBookKeepsWhatWasFoundAndFinished()
        {
            var old = new Game();
            old.Book.Load(new[]
            {
                new SavedSide { Id = "quarrel", State = SideState.Finished, Card = new[] { new StoryText("a", "b") } },
                new SavedSide { Id = "water", State = SideState.Active },
                new SavedSide { Id = "unknown", State = SideState.Found }
            });
            var copy = new Game();
            copy.Book.Load(old.Book.Save());
            Assert.That(copy.State("quarrel"), Is.EqualTo(SideState.Finished));
            Assert.That(copy.Book.CardOf("quarrel").Single().English, Is.EqualTo("a"));
            Assert.That(copy.State("water"), Is.EqualTo(SideState.Found), "a running one starts again");
            // Open in every chapter from here on.
            copy.Book.IsAfterStory = true;
            Assert.That(copy.Book.Follow("water"), Is.True);
            Assert.That(copy.Book.FinishedCount, Is.EqualTo(1));
        }

        private sealed class Game
        {
            public LifeSimulation Life;
            public VillageSociety Society;
            public SideQuestBook Book;
            public SideWorld World;
            public Chapter Chapter = Chapter.WordTravels;
            public Spot Player;
            public readonly List<string> Heard = new List<string>();
            public Func<SideGoal, int> Choice = goal => 0;
            private int said;

            public Game(int seed = 5, bool memory = true)
            {
                var script = LifeScript.Parse(TestData.Read("life.json"));
                Life = LifeTrainer.Village(script, seed);
                Life.DaysLate = 0;
                if (memory)
                    Life.GoOnLearning(LearnedLife.Parse(TestData.Read("learned_life.json")));
                Society = NewSociety();
                World = new SideWorld
                {
                    Life = Life, People = script, Society = Society, Script = SideQuestScript.Parse(TestData.Read("side_quests.json")), Spots = QuestSpot.ParseFile(TestData.Read("places.json")),
                    Chapter = () => Chapter, Baskets = () => (21 - Math.Min(18, 3 * Society.DaysLate), 28), MoveClock = share => Life.MoveClock(share)
                };
                Book = new SideQuestBook(World);
            }

            public SideState State(string id) => Book.StateOf(id);

            /// <summary>Goes on for some time, or until it is finished. The player walks and presses buttons.</summary>
            public void Play(double seconds, Func<bool> until = null, bool acts = true)
            {
                const double step = 0.25;
                for (double time = 0; time < seconds && !(until?.Invoke() ?? false); time += step)
                {
                    LifeTrainer.Run(Life, step);
                    if (acts && Book.Run?.Goal is { } goal)
                    {
                        var target = goal.Person?.Place ?? goal.Place;
                        if (target is { } to)
                        {
                            double left = Player.To(to), part = left < 1.5 ? 0 : Math.Min(1, 3.5 * step / left);
                            Player = new Spot(Player.X + (to.X - Player.X) * part, Player.Z + (to.Z - Player.Z) * part);
                        }
                        if (goal.Choices.Count > 0 && (goal.Within <= 0 || target is { } near && Player.To(near) <= goal.Within))
                            Book.Choose(Choice(goal));
                    }
                    Hear();
                    Book.Go(Player, step);
                    Hear();
                }
            }

            private void Hear()
            {
                if (Book.Run == null || Book.Run.SaidCount == said || Book.Run.SaidCount == 0)
                    return;
                said = Book.Run.SaidCount;
                Heard.Add($"{Book.Run.Said.who?.Id}: {Book.Run.Said.text.English}");
            }
        }

        private static VillageSociety NewSociety()
        {
            var tuning = Tuning.Parse(TestData.Read("tuning.json"));
            var concepts = Concept.ParseFile(TestData.Read("concepts.json"));
            return new VillageSociety(tuning, VillagerProfile.ParseFile(TestData.Read("villagers.json")).Select(profile => new VillagerBrain(tuning, profile, concepts)));
        }

        private static Chapter ChapterOf(string id) => id == "basket" ? Chapter.EmptyBowl : id is "water" or "record" ? Chapter.Scribe : Chapter.WordTravels;

        /// <summary>Picks what is right where there is a right one.</summary>
        private static int Right(SideWorld world, SideGoal goal)
        {
            var right = new[] { "reasonLate", "reasonFood", "reasonWord", "reasonDecide", "reasonStrike", "waterDonkeys", goal.Hieroglyph == "water" ? "yesWater" : "yesHungry" }.Select(key => world.Script.Text(key).English).ToList();
            foreach (string one in right)
                for (int i = 0; i < goal.Choices.Count; i++)
                    if (goal.Choices[i].English == one)
                        return i;
            return 0;
        }

        [TestCase("record")]
        [TestCase("delivery")]
        [TestCase("doors")]
        public void RegionalVisitsRequireTheirStopsAndCanResume(string id)
        {
            var game = Started(id);
            game.Book.Go(game.Player, 0);
            game.Book.Choose(0);
            Assert.That(game.Book.Run.Step, Is.Zero);
            game.Play(300, () => game.Book.Run.Step == 1);
            game.Book.Leave();
            Assert.That(game.Book.Follow(id));
            game.Play(300, () => game.Book.Run.Step == 2);
            if (id != "doors")
            {
                game.Book.Go(game.Book.Run.Goal.Place.Value, 0);
                game.Book.Choose(0);
                Assert.That(game.Book.Run.Step, Is.EqualTo(2));
            }
            PlayToTheEnd(game, id);
            Assert.That(game.State(id), Is.EqualTo(SideState.Finished));
            Assert.That(game.Book.RunOf(id).Card.Count, Is.InRange(3, 4));
            var after = new Game { Chapter = Chapter.Stone };
            Assert.That(after.Book.Follow(id), Is.False);
            after.Book.IsAfterStory = true;
            Assert.That(after.Book.Follow(id));
        }

        private static Game Started(string id, int seed = 5)
        {
            var game = new Game(seed) { Chapter = ChapterOf(id) };
            game.Choice = goal => Right(game.World, goal);
            // Some of the day went by before the player came.
            LifeTrainer.Run(game.Life, 20);
            game.Book.Discover(id);
            Assert.That(game.State(id), Is.EqualTo(SideState.Found));
            Assert.That(game.Book.Follow(id));
            return game;
        }

        private static void PlayToTheEnd(Game game, string id)
        {
            if (id == "basket")
            {
                game.Society.NextDay(false);
                game.Play(120, () => game.Book.Run?.Step == 1);
                game.Chapter = Chapter.WeAreHungry;
                game.Life.IsQuiet = true;
                while (game.Society.Day < 3)
                    game.Society.NextDay(false);
            }
            game.Play(1500, () => game.State(id) == SideState.Finished);
        }

        [Test]
        public void EveryQuestCanBeFinishedInEveryVillage([ValueSource(nameof(Ids))] string id)
        {
            var times = new List<double>();
            for (int seed = 1; seed <= 20; seed++)
            {
                var game = Started(id, seed);
                double begin = game.Life.Time;
                PlayToTheEnd(game, id);
                Assert.That(game.State(id), Is.EqualTo(SideState.Finished), $"{id} in village {seed}, at step {game.Book.RunOf(id).Step}: {game.Book.Run?.Goal?.Line.English}");
                times.Add(game.Life.Time - begin);
                var run = game.Book.RunOf(id);
                Assert.That(run.Card.Count, Is.InRange(3, 5));
                foreach (var line in run.Card)
                {
                    Assert.That(line.English, Does.Not.Match(@"[{}]"), line.English);
                    Assert.That(line.Arabic, Does.Not.Match(@"[{}]"), line.Arabic);
                }
                if (seed == 1)
                    TestContext.WriteLine(string.Join("\n", game.Heard) + "\nCARD\n" + string.Join("\n", run.Card.Select(line => line.English + "\n" + line.Arabic)));
            }
            times.Sort();
            TestContext.WriteLine($"{id}: {times[0]:0} to {times[^1]:0} seconds, half of them under {times[times.Count / 2]:0}");
        }

        [Test]
        public void WhatWasLeftGoesOnLater([ValueSource(nameof(Ids))] string id)
        {
            var game = Started(id);
            if (id == "basket")
                game.Society.NextDay(false);
            game.Play(600, () => game.Book.Run?.Step == 1);
            Assert.That(game.Book.Run.Step, Is.EqualTo(1));
            game.Book.Leave();
            Assert.That(game.State(id), Is.EqualTo(SideState.Found));
            Assert.That(game.Book.Followed, Is.Null);
            game.Play(30);
            Assert.That(game.Book.RunOf(id).Step, Is.EqualTo(1), "it waits");
            Assert.That(game.Book.Follow(id));
            PlayToTheEnd(game, id);
            Assert.That(game.State(id), Is.EqualTo(SideState.Finished));
        }

        [Test]
        public void OneIsFollowedAtATime()
        {
            var game = new Game();
            Assert.That(game.Book.Follow("quarrel") && game.Book.Follow("baker"));
            Assert.That(game.Book.Followed.Id, Is.EqualTo("baker"));
            Assert.That(game.State("quarrel"), Is.EqualTo(SideState.Found));
        }

        [Test]
        public void ClosedChaptersNeitherStartNorFinishIt()
        {
            var game = new Game { Chapter = Chapter.Arrival };
            foreach (string id in Ids)
            {
                game.Book.Discover(id);
                Assert.That(game.State(id), Is.EqualTo(SideState.NotFound), id);
                Assert.That(game.Book.Follow(id), Is.False, id);
                Assert.That(game.Book.IsOnMap(id), Is.False, id);
            }
            game = Started("quarrel");
            game.Chapter = Chapter.WeAreHungry;
            game.Play(1);
            Assert.That(game.Book.Followed, Is.Null);
            Assert.That(game.State("quarrel"), Is.EqualTo(SideState.Found));
            Assert.That(game.Book.RunOf("quarrel").Card, Is.Empty, "nothing is told that did not happen");
        }

        [Test]
        public void ARealQuarrelComesBeforeAMadeOne()
        {
            int real = 0;
            for (int seed = 1; seed <= 30; seed++)
            {
                var game = new Game(seed);
                // Until something happened by itself.
                bool Happened() => game.Life.PastQuarrels.Any(item => item.IsOver && (item.Cause == "bump" || item.Cause == "knock") && item.A.Profile.Lives && item.B.Profile.Lives);
                for (int i = 0; i < 3000 && !Happened(); i++)
                    LifeTrainer.Run(game.Life, 0.5);
                if (!Happened())
                    continue;
                game.Book.Follow("quarrel");
                game.Play(1500, () => game.State("quarrel") == SideState.Finished);
                var run = (QuarrelRun)game.Book.RunOf("quarrel");
                Assert.That(run.Record.WasStarted, Is.False);
                Assert.That(run.Card.Last().English, Does.StartWith("They quarrelled by themselves"));
                real++;
            }
            Assert.That(real, Is.GreaterThan(5), "villages with a quarrel of their own");
        }

        [Test]
        public void WithoutAnEventASmallOneStartsAndTheCardSaysSo()
        {
            int made = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                var game = Started("quarrel", seed);
                double begin = game.Life.Time;
                game.Play(400, () => game.Book.Run.Step > 0, acts: false);
                Assert.That(game.Book.Run.Step, Is.GreaterThan(0), "village " + seed);
                Assert.That(game.Life.Time - begin, Is.LessThan(150), "nobody waits long");
                game.Play(1500, () => game.State("quarrel") == SideState.Finished);
                var run = (QuarrelRun)game.Book.RunOf("quarrel");
                Assert.That(run.Card.Last().English.StartsWith("Nobody quarrelled"), Is.EqualTo(run.Record.WasStarted));
                made += run.Record.WasStarted ? 1 : 0;
            }
            Assert.That(made, Is.GreaterThan(0));
        }

        [Test]
        public void AnApologyHelpsAndLeavingThemAloneDoesNot()
        {
            double Now(int choice, out string card)
            {
                var game = Started("quarrel");
                game.Choice = goal => goal.Choices.Count == 3 ? choice : 0;
                double before = 0;
                QuarrelRecord record = null;
                game.Play(1500, () =>
                {
                    record ??= ((QuarrelRun)game.Book.RunOf("quarrel")).Record;
                    if (record != null && game.State("quarrel") != SideState.Finished)
                        before = record.A.Bond(record.B);
                    return game.State("quarrel") == SideState.Finished;
                });
                card = game.Book.RunOf("quarrel").Card[1].English;
                return record.A.Bond(record.B) - before;
            }
            Assert.That(Now(0, out string apology), Is.GreaterThan(0.08));
            Assert.That(apology, Does.Contain("apology"));
            Assert.That(Now(1, out string together), Is.GreaterThan(0.08));
            Assert.That(together, Does.Contain("together"));
            Assert.That(Now(2, out string alone), Is.InRange(-0.03, 0.03));
            Assert.That(alone, Does.Contain("alone"));
        }

        [Test]
        public void TheStoryIsFollowedInTheRightOrder()
        {
            for (int seed = 1; seed <= 12; seed++)
            {
                var game = Started("whoTold", seed);
                game.Play(1500, () => game.State("whoTold") == SideState.Finished);
                var chain = ((WhoToldRun)game.Book.RunOf("whoTold")).Chain;
                Assert.That(chain.Count, Is.InRange(1, 3));
                Assert.That(chain[0].Mouths, Is.Zero);
                for (int i = 1; i < chain.Count; i++)
                {
                    Assert.That(chain[i].Teller, Is.EqualTo(chain[i - 1].Listener));
                    Assert.That(chain[i].Time, Is.GreaterThanOrEqualTo(chain[i - 1].Time));
                    Assert.That(chain[i].Story, Is.EqualTo(chain[0].Story));
                }
                Assert.That(chain.Select(item => item.Listener).Append(chain[0].Teller).Distinct().Count(), Is.EqualTo(chain.Count + 1), "nobody twice");
            }
        }

        [Test]
        public void WithoutTheMemoryThereIsNoStoryToFollow()
        {
            var game = new Game(memory: false);
            Assert.That(game.State("whoTold"), Is.EqualTo(SideState.LeftOut));
            Assert.That(game.Book.All.Count, Is.EqualTo(Ids.Length - 1));
        }

        [Test]
        public void WrongAnswersNeverEndAQuest()
        {
            var game = Started("water");
            int tries = 0;
            game.Choice = goal => goal.Choices.Count == 3 ? tries++ % 3 : 0;
            game.Play(300, () => game.State("water") == SideState.Finished);
            Assert.That(game.State("water"), Is.EqualTo(SideState.Finished));
            Assert.That(tries, Is.EqualTo(2));

            game = new Game { Chapter = Chapter.EmptyBowl };
            game.Book.Follow("basket");
            int wrong = 0;
            game.Choice = goal => wrong++ % goal.Choices.Count;
            PlayToTheEnd(game, "basket");
            Assert.That(game.State("basket"), Is.EqualTo(SideState.Finished));
        }

        [Test]
        public void SideQuestsDoNotChangeTheStrike()
        {
            string Days(Game game, bool plays)
            {
                if (plays)
                    foreach (string id in new[] { "quarrel", "whoTold", "baker", "water" })
                    {
                        game.Chapter = ChapterOf(id);
                        game.Choice = goal => Right(game.World, goal);
                        Assert.That(game.Book.Follow(id));
                        game.Play(1500, () => game.State(id) == SideState.Finished);
                        Assert.That(game.State(id), Is.EqualTo(SideState.Finished), id);
                    }
                game.Chapter = Chapter.WeAreHungry;
                var all = new List<string>();
                for (int day = 1; day <= 8; day++)
                {
                    if (plays && day == 1)
                    {
                        game.Chapter = Chapter.EmptyBowl;
                        game.Book.Follow("basket");
                        game.Play(100);
                        game.Chapter = Chapter.WeAreHungry;
                    }
                    game.Society.NextDay(false);
                    if (plays)
                        game.Play(60);
                    all.Add(string.Join(" ", game.Society.Agents.Select(agent => $"{agent.Id} {agent.Hunger:R} {agent.Food:R} {agent.Chosen?.Action} {agent.OnStrike}")));
                }
                Assert.That(!plays || game.State("basket") == SideState.Finished);
                return string.Join("\n", all);
            }
            Assert.That(Days(new Game(), true), Is.EqualTo(Days(new Game(), false)));
        }

        [Test]
        public void TheBasketShowsWhatChanged()
        {
            var village = NewSociety();
            for (int day = 1; day <= 8; day++)
            {
                TestContext.WriteLine($"day {day}: " + string.Join(", ", village.Agents.Select(agent => $"{agent.Id} {agent.Food:0.0} days {agent.Hunger:P0}")));
                village.NextDay(false);
            }
            var game = Started("basket");
            PlayToTheEnd(game, "basket");
            var run = (BasketRun)game.Book.RunOf("basket");
            TestContext.WriteLine($"food {run.First.Food:0.0} to {run.Second.Food:0.0} days, hunger {run.First.Hunger:P0} to {run.Second.Hunger:P0}, pieces {run.First.Pieces} to {run.Second.Pieces}, praying {run.First.Praying} to {run.Second.Praying}");
            Assert.That(run.Second.Pieces, Is.LessThan(run.First.Pieces));
            Assert.That(run.Second.Hunger, Is.GreaterThanOrEqualTo(run.First.Hunger));
        }

        [Test]
        public void PeopleHaveWordsForEveryDeedOfThePlayer()
        {
            var news = JsonValue.Parse(TestData.Read("life.json"), "life")["talk"]["news"].Items.Select(item => item["when"].AsString()).ToList();
            foreach (DeedKind deed in Enum.GetValues(typeof(DeedKind)))
                Assert.That(news, Has.Member(deed.ToString()));

            // Somebody who saw the player make peace tells it to somebody who did not.
            var script = LifeScript.Parse(TestData.Read("life.json"));
            var life = LifeTrainer.Village(script, 3);
            var first = life.People[0];
            life.PeaceByPlayer(first, life.People[1]);
            var listener = life.People.First(person => life.NewsFor(first, person) == DeedKind.MadePeace);
            var lines = script.Talk.Between(life, first, listener, new Random(1));
            Assert.That(lines.Select(line => line.Text.English), Has.Some.Contains("brought them back together"));
        }

        [Test]
        public void EveryTextAndPlaceIsThere()
        {
            var script = SideQuestScript.Parse(TestData.Read("side_quests.json"));
            var spots = QuestSpot.ParseFile(TestData.Read("places.json"));
            Assert.That(script.Quests.Select(quest => quest.Id), Is.EquivalentTo(Ids));
            var life = LifeTrainer.Village(LifeScript.Parse(TestData.Read("life.json")), 1);
            foreach (var quest in script.Quests)
            {
                Assert.That(spots.Any(spot => spot.Id == quest.Spot), quest.Id);
                Assert.That(quest.Sign.SelectMany(stroke => stroke).All(point => point.X >= 0 && point.X <= 100 && point.Y >= 0 && point.Y <= 100));
            }
            // Markers at the beginning are apart from each other whenever two can be seen together.
            foreach (var one in script.Quests)
                foreach (var other in script.Quests.Where(other => other != one && other.From <= one.Until && one.From <= other.Until))
                    Assert.That(spots.First(spot => spot.Id == one.Spot).At(life).To(spots.First(spot => spot.Id == other.Spot).At(life)), Is.GreaterThan(2.5), one.Id + " and " + other.Id);
        }
    }
}
