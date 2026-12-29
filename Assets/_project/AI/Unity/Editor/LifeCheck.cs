using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using static Thoth.AI.Game.Editor.PlayModeCheck;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// The daily life around the story, in free play: everybody walks, falls, is helped, quarrels and prays.
    /// Unity -batchmode -executeMethod Thoth.AI.Game.Editor.LifeCheck.Run
    /// </summary>
    internal static class LifeCheck
    {
        public static void Run() => Begin("life", VillageMenu.ScenePath);
        public static void RunDay() => Begin("lifeday", VillageMenu.ScenePath);

        private static AIWorld World => AIWorld.Instance;
        private static VillageResidents Residents => World.Residents;
        private static LifeSimulation Life => Residents.Life;

        private static void Stand(Vector3 place)
        {
            if (NavMesh.SamplePosition(place, out var ground, 3, NavMesh.AllAreas))
                World.Player.GetComponent<NavMeshAgent>().Warp(ground.position);
        }

        private static readonly System.Collections.Generic.Dictionary<Person, (Doing doing, Spot place, Spot goal)> stood = new();
        private static int stuck;

        /// <summary>What happens, and every ten seconds what everybody does, so that a failure explains itself.</summary>
        private static IEnumerator Watch()
        {
            var life = Life;
            life.Happened += what => Log($"      {Time.time:0} {what.Kind} {what.A?.Id} {what.B?.Id}");
            while (Residents && Life == life)
            {
                foreach (var person in Residents.People)
                {
                    bool stands = stood.TryGetValue(person, out var last) && person.IsWalking && last.doing == person.Doing && person.Place.To(last.place) < 0.6 && person.Goal.To(last.goal) < 0.1;
                    if (stands)
                    {
                        var agent = Residents.BodyOf(person.Id).GetComponent<NavMeshAgent>();
                        Log($"   stuck: {person.Id} {person.Doing} {person.Partner?.Id} at ({person.Place.X:0.0},{person.Place.Z:0.0}) to ({person.Goal.X:0.0},{person.Goal.Z:0.0}); path {agent.hasPath} {agent.pathStatus} "
                            + $"left {agent.remainingDistance:0.0} next {agent.steeringTarget - agent.transform.position} speed {agent.speed:0.0} moves {agent.velocity.magnitude:0.0}, on the ground {agent.isOnNavMesh}");
                    }
                    stuck += stands ? 1 : 0;
                    stood[person] = (person.IsWalking ? person.Doing : (Doing)(-1), person.Place, person.Goal);
                }
                Log($"      {Time.time:0} " + string.Join(", ", Residents.People.Select(person => $"{person.Id} {person.Doing}{(person.IsWalking ? "> " : " ")}{person.Partner?.Id} ({person.Place.X:0},{person.Place.Z:0})")));
                yield return Wait(10);
            }
        }

        /// <summary>One whole day, four times as fast: nobody gets stuck, the night comes, and in the morning they work again.</summary>
        public static IEnumerator CheckDay()
        {
            yield return Wait(2.5f);
            stuck = 0;
            stood.Clear();
            int trouble = 0, alone = 0;
            Life.Happened += what => trouble += what.Kind is LifeEventKind.Fell or LifeEventKind.KnockedDown or LifeEventKind.Quarrel ? 1 : 0;
            World.StartCoroutine(Watch());
            Time.timeScale = 4;
            foreach (var (hour, name, x, z) in new[] { (0.05, "dawn", 1.2f, -1.5f), (0.12, "library", -26.5f, 3.4f), (0.30, "noon", 5f, -1f), (0.62, "books", -26.5f, 3.4f), (0.765, "sunset", 2f, 1f),
                (0.86, "night", 2f, 2f), (0.90, "night-temple", -1.5f, 7f), (0.945, "night-well", 5f, -4f), (0.98, "first-light", 2f, 1f) })
            {
                Stand(new Vector3(x, 0, z));
                yield return Until(() => Life.DayShare >= hour, 400, $"the hour {hour:0.00}");
                Time.timeScale = 1;
                yield return Wait(1.5f);
                for (float end = Time.time + (name is "library" or "books" or "night-temple" ? 16 : 0); Time.time < end && !Residents.Bubbles.Visible.Any();)
                    yield return null;
                foreach (var line in Residents.Bubbles.Visible)
                {
                    alone++;
                    Log($"   {name}, {line.Speaker.Id}: {line.Text.English}");
                }
                yield return Capture(name);
                if (name == "night-well")
                {
                    // Some homes are now in the residential district, more than 50 m from where their people work, so at this
                    // hour they can still be on the way to bed.
                    int asleep = Residents.People.Count(person => person.Sleeps), going = Residents.People.Count(person => !person.Sleeps && person.Doing == Doing.Rest);
                    Require(asleep >= 3 && asleep + going >= 5, $"{asleep} of 9 sleep, {going} are on the way to bed");
                    Require(Residents.Night.Darkness > 0.9f, $"it is dark: {Residents.Night.Darkness:P0}");
                }
                Time.timeScale = 4;
            }
            yield return Until(() => Life.DayShare is > 0.05 and < 0.5, 200, "a new morning");
            Time.timeScale = 1;
            yield return Wait(3);
            Require(!Residents.People.Any(person => person.Sleeps) && Residents.Night.Darkness < 0.05f, "everybody is up, and it is light");
            Require(World.Village.Society.Day == 1, "the day of the village has moved on with it");
            yield return Capture("morning");
            Require(alone > 0, "words could be read");
            Require(trouble <= 6, $"{trouble} falls and quarrels in the whole day");
            Require(stuck == 0, $"nobody walked for ten seconds without getting on ({stuck})");
        }

        public static IEnumerator Check()
        {
            yield return Wait(2.5f);
            stuck = 0;
            stood.Clear();
            World.StartCoroutine(Watch());
            Require(Residents && Residents.People.Count == 9, "nine more people live here");
            var started = Residents.People.ToDictionary(person => person, person => person.Place);
            foreach (var person in Residents.People)
            {
                // The bank of the water is higher than the streets.
                var place = Residents.BodyOf(person.Id).position;
                Require(NavMesh.SamplePosition(place, out var ground, 1, NavMesh.AllAreas) && Mathf.Abs(ground.position.y - place.y) < 0.15f, $"{person.Id} stands on the ground");
            }
            // First of all everybody goes to work, each at a place of their own.
            int atWork = 0, looks = 0;
            Stand(new Vector3(1.2f, 0, -1.5f));
            yield return Wait(3);
            yield return Capture("morning");
            Stand(new Vector3(-12.6f, 0, -9.4f));
            yield return Wait(1);
            yield return Capture("field");
            Stand(new Vector3(-26.5f, 0, 3.4f));
            yield return Wait(1);
            yield return Capture("library");
            Stand(new Vector3(5, 0, 1));
            for (float end = Time.time + 30; Time.time < end; looks += 9)
            {
                yield return Wait(0.5f);
                atWork += Residents.People.Count(person => person.Doing == Doing.Work);
            }
            Require(atWork > 0.4f * looks, $"{(float)atWork / looks:P0} of the time in the morning at work");

            // And later in the day they live, too.
            var left = new System.Collections.Generic.HashSet<Person>();
            yield return Until(() =>
            {
                left.UnionWith(Residents.People.Where(person => person.Place.To(started[person]) > 2));
                return left.Count >= 6;
            }, 150, "six of nine have been somewhere else");

            // Words above their heads, for whoever is near.
            yield return Until(() =>
            {
                var speaker = Residents.People.FirstOrDefault(person => Residents.Bubbles.IsTalking(person));
                if (speaker != null)
                    Stand(Residents.BodyOf(speaker.Id).position + new Vector3(-2.6f, 0, -2));
                return Residents.Bubbles.Visible.Any();
            }, 90, "what two people say can be read");
            var line = Residents.Bubbles.Visible.First();
            Log($"   {line.Speaker.Id}: {line.Text.English}");
            yield return Wait(0.3f);
            yield return Capture("talk");
            World.Maps.Toggle();
            yield return Wait(0.3f);
            Require(!Residents.Bubbles.Visible.Any(), "but not over the map");
            World.Maps.Toggle();

            // Nobody falls without a reason. Two people who bump into each other: one falls, and is helped up or shouted at.
            Person one = Life["trader"], two = Life["washerman"];
            LifeEvent knock = null, after = null;
            void Hear(LifeEvent what)
            {
                if (what.Kind == LifeEventKind.KnockedDown)
                    knock = what;
                else if (knock != null && (what.A == knock.A || what.B == knock.A) && what.Kind is LifeEventKind.HelpedUp or LifeEventKind.Quarrel or LifeEventKind.GotUpAlone)
                    after ??= what;
            }
            Life.Happened += Hear;
            yield return Until(() => one.IsWalking && one.Doing is Doing.Work or Doing.Rest or Doing.Buy or Doing.Pray or Doing.Fetch
                && two.Doing is Doing.Work or Doing.Rest or Doing.Buy or Doing.Pray or Doing.Fetch, 90, "both are free");
            Residents.BodyOf(two.Id).GetComponent<NavMeshAgent>().Warp(Residents.BodyOf(one.Id).position + Vector3.right * 0.8f);
            yield return null;
            Life.Collide(one, two, true);
            Require(knock != null, "one is knocked over");
            Stand(Residents.BodyOf(knock.A.Id).position + new Vector3(-3.4f, 0, -2.6f));
            yield return Wait(1);
            yield return Capture("knocked");
            yield return Until(() => after != null, 60, "somebody helps, or they quarrel");
            Life.Happened -= Hear;
            Log($"   then: {after.Kind}");

            var potter = Life["potter"];
            var body = Residents.BodyOf("potter");
            yield return Until(() => potter.Doing is Doing.Work or Doing.Rest or Doing.Buy or Doing.Pray, 60, "the potter is free");
            Life.Trip(potter);
            Stand(body.position + new Vector3(-1.5f, 0, -1.2f));
            // The camera has to arrive first, or the button moves away under the pointer.
            yield return Wait(2.5f);
            Require(Residents.ActButton.isActiveAndEnabled, "a button to help beside him");
            yield return Capture("fall");
            yield return Click(Centre(Residents.ActButton));
            yield return Wait(1.2f);
            Require(potter.Doing != Doing.Down && potter.TrustInPlayer > 0.6, $"he stands up, and trusts the player {potter.TrustInPlayer:P0}");
            yield return Capture("up");

            var farmer = Life["farmer"];
            body = Residents.BodyOf("farmer");
            yield return Until(() => farmer.Doing is Doing.Work or Doing.Rest or Doing.Buy or Doing.Pray, 60, "the farmer is free");
            Stand(body.position + new Vector3(-3.6f, 0, -2.4f));
            Life.Trip(farmer);
            yield return Until(() => Residents.People.Any(person => person.Doing is Doing.Help && !person.IsWalking) || farmer.Doing != Doing.Down, 45, "somebody reaches him, or he gets up");
            yield return Wait(1);
            yield return Capture("help");
            yield return Until(() => farmer.Doing != Doing.Down, 45, "the farmer is up again");

            Person buyer = null;
            yield return Until(() => (buyer = Residents.People.FirstOrDefault(person => person.Doing == Doing.Buy && !person.IsWalking && person.Partner.Doing == Doing.Work)) != null,
                120, "somebody buys something");
            var seller = buyer.Partner;
            yield return Capture("market");
            Life.Provoke(buyer, seller);
            Stand(Residents.BodyOf(buyer.Id).position + new Vector3(-3.2f, 0, -2.6f));
            yield return Wait(2);
            yield return Capture("quarrel");
            yield return Until(() => buyer.Doing != Doing.Quarrel && seller.Doing != Doing.Quarrel, 60, "the quarrel ends");
            yield return Capture("calm");

            // Somebody tells a story, and the one who heard it knows it from then on.
            LifeEvent told = null;
            void Listen(LifeEvent what)
            {
                if (what.Kind is LifeEventKind.ToldStory or LifeEventKind.PassedOnStory && Residents.People.Any(person => person.Profile == what.B))
                    told = what;
            }
            Life.Happened += Listen;
            yield return Until(() => told != null, 150, "somebody tells a story");
            Life.Happened -= Listen;
            Log($"   {told.A.Id} to {told.B.Id}: {told.About.English}");
            Require(Life.Memory.Of(Life[told.B.Id]).Any(), $"{told.B.Id} remembers {Life.Memory.Of(Life[told.B.Id]).Count} stories");
            yield return Wait(1);
            yield return Capture("story");
            Person convinced = null;
            yield return Until(() => (convinced = Residents.People.FirstOrDefault(person => !person.IsWalking && person.Doing is Doing.Work or Doing.Rest
                && Life.Memory.ToldBy(person, person.Doing) != null)) != null, 150, "somebody does what a friend told them about");
            Stand(Residents.BodyOf(convinced.Id).position + new Vector3(-1.2f, 0, -0.8f));
            yield return Wait(1);
            yield return Capture("told");

            Stand(new Vector3(-3.2f, 0, 6.6f));
            yield return Until(() => Residents.People.Any(person => person.Doing == Doing.Pray && !person.IsWalking), 150, "somebody prays");
            yield return Wait(1.5f);
            yield return Capture("temple");
            Require(stuck == 0, $"nobody walked for ten seconds without getting on ({stuck})");
            Require(!World.Bar.IsAsking && World.Bar.Now == BottomBar.Mode.Free, "the rest of the game goes on");
        }
    }

    /// <summary>A whole day and a night: Unity -batchmode -executeMethod Thoth.AI.Game.Editor.LifeDay.Run</summary>
    internal static class LifeDay
    {
        public static void Run() => LifeCheck.RunDay();
    }
}
