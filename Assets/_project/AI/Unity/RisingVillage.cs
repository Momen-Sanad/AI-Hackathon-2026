using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Shows <see cref="RisingStory"/>: the baskets of the sellers, talk that stops when somebody of the officials comes near,
    /// the first sign in chapter 4, and the short moments of the strike. What is in a basket is what its seller really has left.
    /// </summary>
    internal sealed class RisingVillage : MonoBehaviour
    {
        private const int Pieces = 7;
        private const float HearsWithin = 3.4f, TellsWithin = 11, QuietSeconds = 30;
        /// <summary>The two of the nine who work for the king's offices.</summary>
        private static readonly string[] Officials = { "foreman", "scribe" };

        private AIWorld world;
        private StoryMode story;
        private readonly List<(Person seller, List<GameObject> pieces)> baskets = new();
        private readonly Dictionary<string, float> quietSince = new();
        private readonly List<Material> paints = new();
        private readonly System.Random words = new(11);
        private float chapterSince;
        private Chapter seen;
        private bool hasCalled;

        internal VillageMood Mood { get; private set; } = RisingStory.Of(Chapter.Title, 1);
        /// <summary>How often a talk ended because an official came near.</summary>
        internal int FellSilent { get; private set; }
        /// <summary>True when the first sign of chapter 4 was told.</summary>
        internal bool WasTold { get; private set; }
        /// <summary>How many had joined at each short camera moment.</summary>
        internal List<int> Moments { get; } = new();
        internal int PiecesShown => baskets.Sum(basket => basket.pieces.Count(piece => piece.activeSelf));
        internal int BasketCount => baskets.Count;

        public static RisingVillage Create(AIWorld world, StoryMode story)
        {
            var village = new GameObject("Rising story").AddComponent<RisingVillage>();
            village.transform.SetParent(story.transform, false);
            village.world = world;
            village.story = story;
            return village;
        }

        private LifeSimulation Life => world.Residents ? world.Residents.Life : null;

        private void Update()
        {
            if (!story.IsRunning && !story.IsStaying)
                return;
            if (story.Now != seen)
            {
                seen = story.Now;
                chapterSince = Time.time;
            }
            // Whoever stays sees the market as it was before the grain was late.
            Mood = story.IsStaying ? RisingStory.Of(Chapter.Arrival, 1) : RisingStory.Of(story.Now, world.Village.Society.Day + 1);
            if (Life == null || story.CoversGame)
                return;
            if (baskets.Count == 0)
                Build();
            Life.TradeSeconds = Mood.TradeSeconds;
            Life.Worry = Mood.Worry;
            foreach (var (seller, pieces) in baskets)
            {
                // A full market in the good days. Later it is what the seller still has.
                double has = 0.6 + 0.4 * seller.Goods / Person.MostGoods;
                int count = Mathf.RoundToInt((float)(Pieces * Mood.Baskets * (Mood.Baskets >= 1 ? 1 : has)));
                for (int i = 0; i < pieces.Count; i++)
                    if (pieces[i].activeSelf != i < count)
                        pieces[i].SetActive(i < count);
            }
            if (story.Now == Chapter.Scribe && !WasTold && Time.time - chapterSince > 2 && !world.Pad.IsOpen)
                Tell();
            if (story.Now == Chapter.EmptyBowl)
                FallSilent();
        }

        /// <summary>The first sign that something is wrong, from two who are near the player.</summary>
        private void Tell()
        {
            var awake = Life.People.Where(person => person.Profile.Lives && !person.Sleeps && !Officials.Contains(person.Id) && person.Doing != Doing.Down)
                .OrderBy(FromPlayer).ToList();
            var near = awake.Where(person => FromPlayer(person) < TellsWithin && (Time.time - chapterSince > 25 || IsInTheOpen(person.Id))).Take(2).ToList();
            if (near.Count < 2)
            {
                // The chapter can open where nobody of the village works, as in the House of Life. Then two of them come in.
                if (!hasCalled && awake.Count(person => FromPlayer(person) < TellsWithin) < 2)
                    hasCalled = CallIn(awake);
                return;
            }
            WasTold = true;
            // They call it to each other, wherever they stand.
            var (a, b) = (near[0], near[1]);
            bool isNear = Vector3.Distance(world.Residents.BodyOf(a.Id).position, world.Residents.BodyOf(b.Id).position) < 5;
            world.Residents.Bubbles.Begin(AIData.LoadLife().Talk.Rising("soon", a, isNear ? b : a, words), a, world.Residents.BodyOf(a.Id), isNear ? b : null, isNear ? world.Residents.BodyOf(b.Id) : null);
        }

        private float FromPlayer(Person person) => Vector3.Distance(world.Residents.BodyOf(person.Id).position, world.Player.position);

        /// <summary>
        /// For a chapter that carries the player to a place. Behind the card two of the village come along, unseen, so that
        /// somebody is there to tell the first sign.
        /// </summary>
        internal void ComeAlong()
        {
            if (Life == null || WasTold)
                return;
            var awake = Life.People.Where(person => person.Profile.Lives && !person.Sleeps && !Officials.Contains(person.Id) && person.Doing != Doing.Down)
                .OrderBy(FromPlayer).ToList();
            if (awake.Count(person => FromPlayer(person) < TellsWithin) < 2)
                CallIn(awake);
        }

        /// <summary>Puts two beside the player, in the same room and where their words can be read.</summary>
        private bool CallIn(List<Person> awake)
        {
            var people = awake.Where(Life.CanCome).Take(2).ToList();
            if (people.Count < 2)
                return false;
            var player = world.Player.position;
            var spots = new List<Vector3>();
            // First only where their words do not end up under what a mind shows above its head, and then anywhere.
            for (int i = 0; i < 144 && spots.Count < people.Count; i++)
            {
                float angle = 2 * Mathf.PI * (i % 24) / 24, far = 1.8f + 0.7f * (i % 72 / 24);
                var wanted = player + far * new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                if (NavMesh.SamplePosition(wanted, out var ground, 0.4f, NavMesh.AllAreas) && Mathf.Abs(ground.position.y - player.y) < 0.4f
                    && !NavMesh.Raycast(player, ground.position, out _, NavMesh.AllAreas) && WillBeInTheOpen(ground.position)
                    && spots.All(other => Vector3.Distance(other, ground.position) > 1.3f)
                    && (i >= 72 || world.Minds.All(mind => Mathf.Abs(Across(ground.position) - Across(mind.transform.position)) > 0.17f)))
                    spots.Add(ground.position);
            }
            if (spots.Count < people.Count)
                return false;
            for (int i = 0; i < people.Count; i++)
                world.Residents.BodyOf(people[i].Id).GetComponent<VillagerBody>().Warp(spots[i]);
            return true;
        }

        /// <summary>True when a bubble above somebody is not behind a panel.</summary>
        private bool IsInTheOpen(string id) => IsInTheOpen(world.Residents.BodyOf(id).position);

        private bool IsInTheOpen(Vector3 place) => IsInFreePart(world.View.WorldToViewportPoint(place + Vector3.up * 2));

        /// <summary>The same once the view has caught up with the player, who may only just have been carried here.</summary>
        private bool WillBeInTheOpen(Vector3 place) => IsInFreePart(new Vector2(0.5f, 0.5f)
            + (Vector2)(world.View.WorldToViewportPoint(place + Vector3.up * 2) - world.View.WorldToViewportPoint(world.Player.position)));

        private float Across(Vector3 place) => world.View.WorldToViewportPoint(place).x;

        private bool IsInFreePart(Vector2 at) => !Portrait.IsOn
            ? at.x is > 0.34f and < 0.76f && at.y is > 0.2f and < 0.70f
            // Upright the panels are above and below, and with the pad open it takes the lower part.
            : at.x is > 0.15f and < 0.85f && (world.Pad.IsOpen
                ? at.y > Portrait.PadTop / Portrait.Room.y && at.y < 0.75f : at.y is > 0.25f and < 0.65f);

        private void FallSilent()
        {
            foreach (string id in Officials)
            {
                var official = Life[id];
                if (official.Sleeps)
                    continue;
                foreach (var person in Life.People.Where(person => person.Profile.Lives && person.CameOver && person.Doing == Doing.Talk && !person.IsWalking).ToList())
                {
                    var other = person.Partner;
                    if (other == null || Officials.Contains(person.Id) || Officials.Contains(other.Id) || person.Place.To(official.Place) > HearsWithin
                        || !world.Residents.Bubbles.IsTalking(person) || quietSince.TryGetValue(person.Id, out float since) && Time.time - since < QuietSeconds)
                        continue;
                    quietSince[person.Id] = Time.time;
                    FellSilent++;
                    var body = other.Profile.Lives ? world.Residents.BodyOf(other.Id) : world.Village.BodyOf(world.Village.Society.Find(other.Id));
                    world.Residents.Bubbles.Begin(AIData.LoadLife().Talk.Rising("hush", person, other, words), person, world.Residents.BodyOf(person.Id), other, body);
                }
            }
        }

        // ---------------------------------------------------------------- The strike

        /// <summary>A short look at those who have just stopped working. All five together have their own picture.</summary>
        internal IEnumerator ShowJoined(IReadOnlyList<string> joined)
        {
            var village = world.Village;
            if (joined.Count == 0 || !village.IsFraming)
                yield break;
            Moments.Add(village.Society.Joined);
            bool isFirst = village.Society.Joined == joined.Count && joined.Count == 1;
            if (!isFirst)
                for (float end = Time.time + 7; !village.Arrived && Time.time < end;)
                    yield return null;
            var middle = isFirst ? village.BodyOf(village.Society.Find(joined[0])).position : village.GatheringPoint;
            yield return world.Pad.CloseIn(middle + Vector3.up * 0.9f, isFirst ? 3.4f : 4.2f, 1.1f);
            yield return new WaitForSeconds(1.6f);
            village.Reframe();
        }

        // ---------------------------------------------------------------- The market

        private void Build()
        {
            var plain = world.Minds[0].GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterials.Last();
            Material Paint(Color colour)
            {
                var paint = new Material(plain) { color = colour, mainTexture = null };
                paints.Add(paint);
                return paint;
            }
            var straw = Paint(new Color(0.62f, 0.45f, 0.22f));
            var colours = new[] { new Color(0.86f, 0.66f, 0.36f), new Color(0.40f, 0.56f, 0.22f), new Color(0.74f, 0.36f, 0.22f), new Color(0.80f, 0.74f, 0.58f) }.Select(Paint).ToList();
            foreach (var seller in Life.People.Where(person => person.Profile.Lives && person.Profile.Sells != null))
            {
                var stall = new Vector3((float)seller.Profile.Work.X, 0, (float)seller.Profile.Work.Z);
                var place = new GameObject("Baskets of the " + seller.Id).transform;
                place.SetParent(transform, false);
                place.position = FreePlace(stall);
                var pieces = new List<GameObject>();
                Part(place, PrimitiveType.Cylinder, new Vector3(0, 0.15f, 0), new Vector3(0.78f, 0.15f, 0.78f), straw);
                for (int i = 0; i < Pieces; i++)
                {
                    float angle = 2 * Mathf.PI * i / (Pieces - 1), far = i == Pieces - 1 ? 0 : 0.21f;
                    pieces.Add(Part(place, PrimitiveType.Sphere, new Vector3(far * Mathf.Cos(angle), i == Pieces - 1 ? 0.45f : 0.34f, far * Mathf.Sin(angle)),
                        new Vector3(0.25f, 0.18f, 0.25f), colours[baskets.Count % colours.Count]));
                }
                baskets.Add((seller, pieces));
            }
        }

        /// <summary>The nearest free ground beside a seller, under the open sky, best on the side of the camera.</summary>
        private Vector3 FreePlace(Vector3 stall)
        {
            Vector3 toCamera = Vector3.ProjectOnPlane(-world.View.transform.forward, Vector3.up).normalized, best = VillagePlaces.Ground(stall);
            float least = float.MaxValue;
            for (int i = 0; i < 48; i++)
            {
                float angle = 2 * Mathf.PI * (i % 16) / 16, far = 0.85f + 0.35f * (i / 16);
                var way = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var place = VillagePlaces.Ground(stall + far * way);
                // A roof or a table is higher than the ground to walk on.
                if (!NavMesh.SamplePosition(place, out var ground, 0.5f, NavMesh.AllAreas) || ground.position.y > 0.3f || Mathf.Abs(place.y - ground.position.y) > 0.2f
                    || Physics.OverlapSphere(place + Vector3.up * 0.65f, 0.42f, Physics.AllLayers, QueryTriggerInteraction.Ignore).Any(item => !item.GetComponentInParent<NavMeshAgent>())
                    || baskets.Any(basket => Vector3.Distance(basket.pieces[0].transform.parent.position, place) < 1))
                    continue;
                float cost = far - 0.5f * Vector3.Dot(way, toCamera);
                if (cost < least)
                    (least, best) = (cost, place);
            }
            return best;
        }

        /// <summary>For the check: how high the baskets stand.</summary>
        internal float HighestBasket => baskets.Count == 0 ? 0 : baskets.Max(basket => basket.pieces[0].transform.parent.position.y);

        private static GameObject Part(Transform parent, PrimitiveType kind, Vector3 place, Vector3 size, Material paint)
        {
            var part = GameObject.CreatePrimitive(kind);
            DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = place;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = paint;
            return part;
        }

        private void OnDestroy()
        {
            foreach (var paint in paints)
                Destroy(paint);
        }
    }
}
