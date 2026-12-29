using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Shows the <see cref="LifeSimulation"/> in the village: people who work, shop, pray, talk, quarrel, fall and help each
    /// other. The simulation decides, and the bodies walk. They are copies of Meryt and Amennakht in other clothes, made when
    /// the game starts, so the scene stays as it is. Nobody here can be clicked, except with the button beside them, so they
    /// never catch a click of the story.
    /// </summary>
    [DefaultExecutionOrder(110)]
    internal sealed class VillageResidents : MonoBehaviour
    {
        private const float ReachPlayer = 3.4f, TalkReach = 2.3f, IconHeight = 2.35f, MetresPerPixel = 0.0085f;
        private const float NewsSeconds = 16, PassedBySeconds = 3;
        private const int NewsLines = 3;
        private static readonly Vector3 Temple = new(0, 0, 12.4f), Middle = new(1.5f, 0, 0);

        private AIWorld world;
        private LifeScript script;
        private LifeBubbles bubbles;
        // Only for the words. The simulation has numbers of its own.
        private readonly System.Random words = new();
        private DayTimeHudController clock;
        private float clockShows;
        private bool isMorning;
        private readonly List<Resident> residents = new();
        private readonly List<(StoryText text, float until, bool isAboutPlayer)> news = new();
        private Transform temple, well;
        private Canvas panel, newsCanvas;
        private RectTransform card, newsBox;
        private TwoLanguages cardName, cardRank, cardDoing, cardTrust, cardWhy, buttonText;
        private Button button;
        private Resident near;
        private float cardAt, storyAt;
        private readonly List<TwoLanguages> newsTexts = new();
        private bool newsChanged;

        internal LifeSimulation Life { get; private set; }
        internal IReadOnlyList<Person> People => residents.Select(resident => resident.Person).ToList();
        internal Button ActButton => button;
        internal LifeBubbles Bubbles => bubbles;
        internal VillageNight Night { get; private set; }
        internal bool IsCardVisible => panel && card.gameObject.activeInHierarchy;
        /// <summary>Portrait: how much of the dock the button and the card over it take.</summary>
        internal float DockHeight => !panel ? 0 : IsCardVisible ? 80 + card.sizeDelta.y + 4 : button.gameObject.activeInHierarchy ? 80 : 0;
        internal Transform BodyOf(string id) => residents.First(resident => resident.Person.Id == id).Body.transform;

        private sealed class Resident
        {
            public Person Person;
            public VillagerBody Body;
            public Transform Skeleton;
            public Vector3 SkeletonPlace;
            public bool WasSent;
            public (Doing doing, Person with, Spot goal) Order;
            public (Doing, bool, Person) Shown = ((Doing)(-1), false, null);
            public float ActAt;
            public bool Acts;
            public float Lying;
            public float PlayerBeside;
            public Canvas Icon;
            public HieroglyphRenderer Sign;
            public Image Plate;
            public Transform Turned;
            // Where they last got on, and when.
            public Vector3 GotTo;
            public float GotAt;
            public float SpeaksAt;
        }

        public static VillageResidents Create(AIWorld world)
        {
            var residents = new GameObject("Daily life").AddComponent<VillageResidents>();
            residents.transform.SetParent(world.transform, false);
            residents.world = world;
            return residents;
        }

        private void Start()
        {
            var men = world.Minds.FirstOrDefault(mind => mind.Brain.Profile.Id == "amennakht");
            var women = world.Minds.FirstOrDefault(mind => mind.Brain.Profile.Id == "meryt");
            // Other scenes have no village around them.
            if (!men || !women || !world.Player || world.Village.Society.Agents.Any(agent => !world.Village.BodyOf(agent)))
            {
                enabled = false;
                return;
            }
            script = AIData.LoadLife();
            Life = new LifeSimulation(script, world.Tuning.Society.Seed);
            if (world.Tuning.Features.LearnedLife)
            {
                // Read again for every game, because what they learn in one game stays in it.
                var learned = AIData.LoadLearnedLife();
                if (world.Tuning.Features.LiveLearning)
                    Life.GoOnLearning(learned);
                else
                    Life.Policy = learned;
            }
            Life.Happened += Hear;
            temple = new GameObject("Temple").transform;
            temple.SetParent(transform, false);
            temple.position = Temple;
            well = FindObjectsByType<ConceptObject>(FindObjectsSortMode.None).FirstOrDefault(thing => thing.name == "Market Well")?.transform;
            var nursery = new GameObject("Nursery");
            nursery.SetActive(false);
            foreach (var person in Life.People.Where(item => item.Profile.Lives))
                residents.Add(Make(person, person.Profile.IsWoman ? women.gameObject : men.gameObject, nursery.transform));
            Destroy(nursery);
            var plain = residents[0].Body.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterials.Last();
            VillagePlaces.Build(script, transform, plain);
            Night = VillageNight.Create(world, script, transform, plain);
            bubbles = LifeBubbles.Create(world, transform);
            clock = FindFirstObjectByType<DayTimeHudController>();
            if (clock)
                Life.MoveClock(clockShows = clock.NormalizedDayProgress);
            KeepPlaces();
            BuildCard();
            BuildNews();
        }

        // ---------------------------------------------------------------- People

        private Resident Make(Person person, GameObject model, Transform nursery)
        {
            // Nothing in the copy wakes up in there, so it can be undressed first.
            var copy = Instantiate(model, nursery);
            copy.name = person.Id;
            foreach (var script in copy.GetComponentsInChildren<MonoBehaviour>(true).Where(item => item is not VillagerBody).Reverse().ToList())
                DestroyImmediate(script);
            foreach (var body in copy.GetComponentsInChildren<Collider>(true))
                DestroyImmediate(body);
            var skin = copy.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var cloth = person.Profile.Cloth;
            skin.sharedMaterials = skin.sharedMaterials.Select(material =>
            {
                if (material.name is not ("Library Lapis" or "Meryt Linen"))
                    return material;
                return new Material(material) { color = new Color((float)cloth[0], (float)cloth[1], (float)cloth[2]) };
            }).ToArray();
            copy.transform.localScale *= Mathf.Lerp(0.95f, 1.04f, Mathf.Repeat(residents.Count * 0.37f, 1));
            var place = new Vector3((float)person.Profile.Work.X, 0, (float)person.Profile.Work.Z);
            if (NavMesh.SamplePosition(place, out var ground, 2, NavMesh.AllAreas))
                place = ground.position;
            copy.transform.SetPositionAndRotation(place, Quaternion.identity);
            copy.transform.SetParent(transform, true);
            copy.SetActive(true);

            var resident = new Resident { Person = person, Body = copy.GetComponent<VillagerBody>(), Skeleton = copy.transform.Find("Skeleton") };
            resident.SkeletonPlace = resident.Skeleton.localPosition;
            resident.Body.Begin(world.Tuning.Presentation, world.Player);
            // The leaders walk slowly. Nobody walks in step with somebody else.
            resident.Body.Be(person.Profile.Rank, person.Carries, (person.Profile.Rank == 3 ? 0.95f : 1) * Mathf.Lerp(0.95f, 1.05f, Mathf.Repeat(residents.Count * 0.61f, 1)));
            var ahead = Vector3.ProjectOnPlane((person.Id == "priest" ? Temple : Middle) - place, Vector3.up);
            resident.Body.StandLike(Quaternion.LookRotation(ahead));
            Load(resident, skin);

            resident.Icon = UIKit.WorldCanvas(person.Id + "'s icon", transform, new Vector2(66, 66), MetresPerPixel);
            resident.Plate = UIKit.Fill(UIKit.Stretch(UIKit.Rect("Plate", resident.Icon.transform)), UIKit.Paper);
            resident.Plate.sprite = MapPicture.Disc;
            resident.Sign = UIKit.Stretch(UIKit.Rect("Sign", resident.Icon.transform), 13).gameObject.AddComponent<HieroglyphRenderer>();
            resident.Sign.raycastTarget = false;
            resident.Icon.gameObject.SetActive(false);
            return resident;
        }

        /// <summary>What somebody carries on the head, so that a farmer can be told from a potter.</summary>
        private static void Load(Resident resident, Renderer skin)
        {
            var head = resident.Body.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
            void Part(PrimitiveType kind, Vector3 place, Vector3 size, Color colour)
            {
                var part = GameObject.CreatePrimitive(kind);
                Destroy(part.GetComponent<Collider>());
                part.name = "Load";
                part.transform.SetParent(head, false);
                part.transform.localPosition = place;
                part.transform.localScale = size;
                var renderer = part.GetComponent<Renderer>();
                renderer.sharedMaterial = new Material(skin.sharedMaterials.Last()) { color = colour, mainTexture = null };
            }
            const float top = 0.30f;
            switch (resident.Person.Profile.Carries)
            {
                case "basket":
                    Part(PrimitiveType.Cylinder, new Vector3(0, top, 0), new Vector3(0.44f, 0.07f, 0.44f), new Color(0.62f, 0.44f, 0.20f));
                    for (int i = 0; i < 4; i++)
                        Part(PrimitiveType.Sphere, new Vector3(0.1f * Mathf.Cos(i * 1.6f), top + 0.1f, 0.1f * Mathf.Sin(i * 1.6f)), Vector3.one * 0.15f,
                            i % 2 == 0 ? new Color(0.36f, 0.55f, 0.20f) : new Color(0.80f, 0.72f, 0.52f));
                    break;
                case "laundry":
                    Part(PrimitiveType.Sphere, new Vector3(0, top + 0.04f, 0), new Vector3(0.46f, 0.26f, 0.38f), new Color(0.93f, 0.91f, 0.85f));
                    break;
                case "jar":
                    Part(PrimitiveType.Sphere, new Vector3(0, top + 0.10f, 0), new Vector3(0.30f, 0.36f, 0.30f), new Color(0.66f, 0.33f, 0.20f));
                    Part(PrimitiveType.Cylinder, new Vector3(0, top + 0.29f, 0), new Vector3(0.15f, 0.04f, 0.15f), new Color(0.55f, 0.26f, 0.16f));
                    break;
                case "sack":
                    Part(PrimitiveType.Capsule, new Vector3(0, top + 0.02f, 0), new Vector3(0.24f, 0.22f, 0.24f), new Color(0.24f, 0.36f, 0.52f));
                    break;
            }
        }

        internal void Taught(VillagerMind by) => Life?.Taught(by.Brain.Profile.Id);

        // ---------------------------------------------------------------- Every frame

        private void Update()
        {
            if (Life == null || world.Story.CoversGame)
                return;
            KeepPlaces();
            KeepClock();
            var society = world.Village.Society;
            // In chapter 5 the wages are late, before the first day of the strike's calendar.
            Life.DaysLate = world.Story.Rising && world.Village.RationsLate ? Mathf.Max(1, society.DaysLate) : society.DaysLate;
            // The strike, a lesson and a meeting have the village for themselves.
            Life.IsQuiet = society.Joined > 0 || world.Pad.IsOpen || world.Spreading.IsRunning || world.Village.IsFraming
                || world.Story.IsRunning && world.Story.Now >= Chapter.WeAreHungry;
            Life.Step(Mathf.Min(Time.deltaTime, 0.1f));
            Night.Show((float)Life.DayShare);
            WelcomePlayer();
            foreach (var resident in residents)
            {
                resident.Body.IsInside = resident.Person.Sleeps;
                Send(resident);
                Act(resident);
                Watch(resident);
            }
        }

        // Where the player is now: "library", "temple" or neither.
        private string visits;

        private void WelcomePlayer()
        {
            bool IsNear(IReadOnlyList<Spot> places) => places.Any(place => place.To(At(world.Player.position)) < 6);
            string now = IsNear(script.Library) ? "library" : IsNear(script.Prayer) ? "temple" : null;
            if (now == visits)
                return;
            visits = now;
            if (now != null && script.Talk.Welcome(Life, now == "library", words) is { } lines && !bubbles.IsTalking(lines[0].Speaker))
                Speak(lines, lines[0].Speaker, null);
        }

        private void KeepPlaces()
        {
            foreach (var resident in residents)
                resident.Person.Place = At(resident.Body.transform.position);
            foreach (var agent in world.Village.Society.Agents)
                Life[agent.Id].Place = At(world.Village.BodyOf(agent).position);
        }

        /// <summary>
        /// The clock on the screen shows the hour that people live by. When a button or a new day moves it, people follow.
        /// </summary>
        private void KeepClock()
        {
            if (!clock)
                return;
            if (Mathf.Abs(clock.NormalizedDayProgress - clockShows) > 0.0005f)
                Life.MoveClock(clock.NormalizedDayProgress);
            float now = (float)Life.DayShare;
            // The night is over. In the story the days have a button, and a lesson is not interrupted.
            isMorning |= now < clockShows - 0.5f;
            if (isMorning && !world.Story.IsRunning && !world.Pad.IsOpen && !world.Spreading.IsRunning && !world.Village.IsFraming)
            {
                isMorning = false;
                world.Village.NextDay(true);
            }
            clockShows = now;
            clock.SetDayProgress(clockShows);
        }

        private static Spot At(Vector3 place) => new(place.x, place.z);

        private void Send(Resident resident)
        {
            var person = resident.Person;
            var order = (person.Doing, person.Partner, person.Goal);
            if (!person.IsWalking)
            {
                if (resident.WasSent)
                    resident.Body.Stop();
                resident.WasSent = false;
                return;
            }
            if (!resident.WasSent || !order.Equals(resident.Order))
            {
                resident.Order = order;
                resident.WasSent = true;
                GetsOn(resident);
                resident.Body.Arms.Rest();
                resident.Body.LookAt = null;
                float stop = person.Partner != null ? 1.25f : person.Doing == Doing.Pray ? 0.6f : 0.1f;
                resident.Body.WalkTo(new Vector3((float)person.Goal.X, resident.Body.transform.position.y, (float)person.Goal.Z), stop);
                return;
            }
            if (!resident.Body.IsWalking || IsBlocked(resident))
            {
                resident.WasSent = false;
                resident.Body.Stop();
                Life.Arrive(person);
            }
        }

        private static void GetsOn(Resident resident)
        {
            resident.GotTo = resident.Body.transform.position;
            resident.GotAt = Time.time;
        }

        /// <summary>
        /// True when somebody cannot get any closer. Around the well people stand in each other's way: close to the goal that
        /// is near enough. Further away the body passes through them after a moment.
        /// </summary>
        private static bool IsBlocked(Resident resident)
        {
            if (Vector3.Distance(resident.Body.transform.position, resident.GotTo) > 0.5f)
            {
                GetsOn(resident);
                return false;
            }
            float waits = Time.time - resident.GotAt;
            if (waits < 2)
                return false;
            var person = resident.Person;
            if (person.Partner != null ? person.Place.To(person.Partner.Place) < 3.2 : person.Place.To(person.Goal) < 1.3)
                return true;
            return waits > 7;
        }

        /// <summary>What the arms and the head do while standing.</summary>
        private void Act(Resident resident)
        {
            var person = resident.Person;
            var doing = person.IsWalking ? (Doing)(-1) : person.Doing;
            var arms = resident.Body.Arms;
            var shown = (person.Sleeps ? Asleep : person.Doing, person.IsWalking, person.Partner);
            if (!shown.Equals(resident.Shown))
            {
                resident.Shown = shown;
                resident.Acts = false;
                resident.SpeaksAt = Time.time + Random.Range(1.5f, 5f);
                resident.ActAt = Time.time + (doing is Doing.Quarrel or Doing.Help or Doing.Heal ? 0 : Random.Range(0.3f, 1.5f));
                arms.Rest();
                if (resident.Turned && resident.Turned.TryGetComponent<VillagerBody>(out var other) && other.LookAt == resident.Body.transform)
                    other.LookAt = null;
                resident.Turned = null;
                resident.Body.LookAt = doing switch
                {
                    Doing.Pray => temple,
                    Doing.Fetch => well,
                    Doing.Talk or Doing.Buy or Doing.Quarrel or Doing.Help or Doing.Heal or Doing.Calm => BodyOf(person.Partner),
                    _ => null
                };
                if (doing is Doing.Work or Doing.Read)
                    FaceWork(resident);
                if (doing is Doing.Talk or Doing.Buy)
                    TurnTo(resident, person.Partner);
                if (doing == Doing.Talk && person.CameOver)
                    Speak(script.Talk.Between(Life, person, person.Partner, words), person, person.Partner);
                else if (doing == Doing.Buy)
                    Speak(script.Talk.Trade(person, person.Partner, words), person, person.Partner);
                ShowIcon(resident, person.Sleeps ? Asleep : person.Doing);
            }
            // A prayer, a line of a book, or a word over the work at night.
            if (Time.time >= resident.SpeaksAt && !person.IsWalking)
            {
                resident.SpeaksAt = Time.time + Random.Range(8f, 15f);
                if (!bubbles.IsTalking(person) && Vector3.Distance(resident.Body.transform.position, world.Player.position) < LifeBubbles.Near)
                    Speak(script.Talk.Alone(Life, person, words), person, null);
            }
            if (doing is Doing.Down || person.IsWalking || Time.time < resident.ActAt)
                return;
            resident.Acts = !resident.Acts;
            string word = doing switch
            {
                Doing.Work => person.Shift.Mime,
                Doing.Fetch => "lift",
                Doing.Read => person.Profile.Reads ? "book" : "talk",
                Doing.Buy => "many",
                Doing.Pray => "pray",
                Doing.Talk => "talk",
                Doing.Quarrel => "shout",
                Doing.Help => "lift",
                Doing.Heal => "wash",
                Doing.Calm => "calm",
                _ => null
            };
            bool always = doing is Doing.Pray or Doing.Help or Doing.Heal or Doing.Calm;
            if (word != null && (resident.Acts || always))
                arms.Mime(word);
            else
                arms.Rest();
            resident.ActAt = Time.time + (always ? 60 : doing is Doing.Quarrel ? Random.Range(1f, 2f) : doing is Doing.Talk ? Random.Range(1.6f, 3.2f)
                : resident.Acts ? Random.Range(3f, 6f) : Random.Range(2f, 5f));
        }

        /// <summary>
        /// Whoever works or reads, looks at the thing beside them: the oven, the papyri, the jars. Whoever sells looks at the
        /// people instead.
        /// </summary>
        private void FaceWork(Resident resident)
        {
            var place = resident.Body.transform.position;
            Vector3? nearest = null;
            if (resident.Person.Doing == Doing.Read || !resident.Person.Shift.Sells)
                foreach (var thing in Physics.OverlapSphere(place + Vector3.up * 0.6f, 1.8f, ~0, QueryTriggerInteraction.Ignore))
                {
                    var size = thing.bounds.size;
                    if (size.y > 4 || size.x > 5 || size.z > 5 || size.y < 0.15f || thing.GetComponentInParent<Animator>())
                        continue;
                    var way = Vector3.ProjectOnPlane(thing.bounds.center - place, Vector3.up);
                    if (way.magnitude > 0.2f && (nearest == null || way.magnitude < nearest.Value.magnitude))
                        nearest = way;
                }
            var home = resident.Person.Id == "priest" ? Temple : Middle;
            resident.Body.StandLike(Quaternion.LookRotation(nearest ?? Vector3.ProjectOnPlane(home - place, Vector3.up)));
        }

        private void Speak(List<TalkLine> lines, Person a, Person b) => bubbles.Begin(lines, a, BodyOf(a), b, b == null ? null : BodyOf(b));

        /// <summary>
        /// The other one turns to whoever comes. Meryt and Amennakht don't, because their minds move them, and nobody does
        /// who has stopped working.
        /// </summary>
        private void TurnTo(Resident resident, Person partner)
        {
            var body = BodyOf(partner);
            bool isFree = residents.Any(item => item.Person == partner && !partner.IsWalking)
                || !partner.Profile.Lives && !body.GetComponent<VillagerMind>() && world.Village.Society.Joined == 0;
            if (!isFree || !body.TryGetComponent<VillagerBody>(out var other) || other.LookAt)
                return;
            other.LookAt = resident.Body.transform;
            resident.Turned = body;
        }

        internal Transform BodyOf(Person person) => person.Profile.Lives ? BodyOf(person.Id) : world.Village.BodyOf(world.Village.Society.Find(person.Id));

        private const Doing Asleep = (Doing)100;
        private static readonly Dictionary<Doing, (Point[][] sign, Color colour)> Icons = new()
        {
            [Asleep] = (new[] { Line(12, 86, 56, 86, 12, 34, 56, 34), Line(66, 52, 92, 52, 66, 16, 92, 16) }, UIKit.TeachBlue),
            [Doing.Down] = (new[] { Line(50, 96, 50, 40), Line(50, 14, 50, 10) }, new Color(0.80f, 0.16f, 0.10f)),
            [Doing.Quarrel] = (new[] { Line(62, 96, 30, 50, 66, 50, 36, 6) }, new Color(0.80f, 0.16f, 0.10f)),
            [Doing.Talk] = (new[] { Line(20, 50, 24, 50), Line(48, 50, 52, 50), Line(76, 50, 80, 50) }, UIKit.Ink),
            [Doing.Help] = (new[] { Line(50, 12, 12, 52, 14, 78, 32, 88, 50, 70, 68, 88, 86, 78, 88, 52, 50, 12) }, UIKit.Teal),
            [Doing.Heal] = (new[] { Line(50, 90, 50, 10), Line(12, 50, 88, 50) }, UIKit.Teal),
            [Doing.Calm] = (new[] { Line(50, 92, 50, 10), Line(28, 10, 72, 10), Line(14, 78, 86, 78), Line(14, 78, 4, 46, 26, 46, 14, 78), Line(86, 78, 74, 46, 96, 46, 86, 78) }, UIKit.TeachBlue)
        };

        private static Point[] Line(params double[] numbers) =>
            Enumerable.Range(0, numbers.Length / 2).Select(i => new Point(numbers[2 * i], numbers[2 * i + 1])).ToArray();

        private static void ShowIcon(Resident resident, Doing doing)
        {
            // Somebody on the way to help shows it from the start.
            bool on = Icons.TryGetValue(doing, out var icon) && (!resident.Person.IsWalking || doing is Doing.Help or Doing.Heal or Doing.Calm);
            resident.Icon.gameObject.SetActive(on);
            if (!on)
                return;
            resident.Sign.color = icon.colour;
            resident.Sign.Show(icon.sign, 5);
        }

        /// <summary>The player who stands beside somebody on the ground and does nothing is remembered for it.</summary>
        private void Watch(Resident resident)
        {
            var person = resident.Person;
            if (person.Doing == Doing.Down)
            {
                if (Vector3.Distance(world.Player.position, resident.Body.transform.position) < ReachPlayer)
                    resident.PlayerBeside += Time.deltaTime;
                return;
            }
            resident.PlayerBeside = 0;
        }

        // The Animator has posed the bones by now.
        private void LateUpdate()
        {
            if (Life == null)
                return;
            foreach (var resident in residents)
            {
                bool down = resident.Person.Doing == Doing.Down;
                resident.Body.Sense.IsLying = down;
                resident.Lying = Mathf.MoveTowards(resident.Lying, down ? 1 : 0, Time.deltaTime / (down ? 0.45f : 0.9f));
                float lying = Mathf.SmoothStep(0, 1, resident.Lying);
                // Sits down hard and leans back.
                resident.Skeleton.localRotation = Quaternion.Euler(-72 * lying, 0, 0);
                resident.Skeleton.localPosition = resident.SkeletonPlace + new Vector3(0, 0.16f, 0.5f) * lying;
                // Words say more than a picture.
                bool speaks = bubbles.HasWords(resident.Person);
                resident.Plate.enabled = resident.Sign.enabled = !speaks;
                resident.Icon.transform.localScale = Vector3.one * MetresPerPixel * Portrait.WorldScale(world.View);
                if (resident.Icon.gameObject.activeSelf)
                    UIKit.FaceCamera(resident.Icon, world.View, resident.Body.transform.position + Vector3.up * Mathf.Lerp(IconHeight, 1.3f, lying));
            }
            ShowCard();
            ShowNews();
            bubbles.Show(IsVillageInView);
        }

        /// <summary>True while nothing else needs the screen.</summary>
        private bool IsVillageInView => !world.Story.CoversGame && (world.Bar.Now is BottomBar.Mode.Free or BottomBar.Mode.Story or BottomBar.Mode.Stay) && !world.Pad.IsOpen
            && !world.Maps.IsOpen && !world.Dashboard.IsOpen && !world.Village.IsFraming;

        // ---------------------------------------------------------------- Beside the player

        private void BuildCard()
        {
            panel = UIKit.Canvas("Resident", transform, 27, true);
            card = UIKit.Box("Card", panel.transform, 0, 0, 250, 214);
            card.pivot = new Vector2(0.5f, 0);
            UIKit.Fill(card, UIKit.Night);
            cardName = TwoLanguages.Create(UIKit.Box("Name", card, 8, 168, 234, 42), 19, UIKit.Gold);
            cardRank = TwoLanguages.Create(UIKit.Box("Rank", card, 8, 130, 234, 38), 14, UIKit.Grey);
            cardDoing = TwoLanguages.Create(UIKit.Box("Doing", card, 8, 90, 234, 40), 16, UIKit.Paper);
            cardWhy = TwoLanguages.Create(UIKit.Box("Why", card, 8, 52, 234, 38), 14, UIKit.Amber);
            cardTrust = TwoLanguages.Create(UIKit.Box("Trust", card, 8, 10, 234, 40), 16, UIKit.Blue);
            var place = UIKit.Box("Act", panel.transform, 0, 0, 250, 50);
            place.pivot = new Vector2(0.5f, 1);
            button = UIKit.Button(place, "", UIKit.Teal);
            button.onClick.AddListener(Meet);
            buttonText = TwoLanguages.Create(UIKit.Box("Caption", place, 6, 3, 238, 44), 18, UIKit.Paper);
            card.gameObject.SetActive(false);
            button.gameObject.SetActive(false);
            Portrait.Layout(this, FitCard);
        }

        /// <summary>Portrait: a wide and low card in the dock, over its button.</summary>
        private void FitCard()
        {
            Portrait.Place((RectTransform)cardName.transform, 8, 88, 300, 42);
            Portrait.Place((RectTransform)cardRank.transform, 316, 90, 300, 38);
            Portrait.Place((RectTransform)cardDoing.transform, 8, 46, 300, 40);
            Portrait.Place((RectTransform)cardTrust.transform, 316, 46, 300, 40);
            Portrait.Place((RectTransform)cardWhy.transform, 8, 6, 608, 38);
            Portrait.Place(card, Portrait.Edge, 0, Portrait.PageWidth, 134);
            Portrait.Place((RectTransform)button.transform, 120, 0, 400, 76);
        }

        private void ShowCard()
        {
            bool isFree = world.Bar.Now == BottomBar.Mode.Free;
            bool on = IsVillageInView && !world.Guide.IsReading;
            var player = world.Player.position;
            // Somebody who needs help comes first. In the story there is only that, because nobody has a common language yet.
            near = !on ? null : residents.Where(item => !item.Person.Sleeps).Where(item => item.Person.Doing == Doing.Down
                        ? Vector3.Distance(item.Body.transform.position, player) < ReachPlayer
                        : isFree && !item.Person.IsWalking && Vector3.Distance(item.Body.transform.position, player) < TalkReach)
                .OrderBy(item => (item.Person.Doing == Doing.Down ? 0 : 10) + Vector3.Distance(item.Body.transform.position, player)).FirstOrDefault();
            if (card.gameObject.activeSelf != (near != null && isFree))
                card.gameObject.SetActive(near != null && isFree);
            // Somebody who is busy with somebody else has no time for a greeting.
            bool canAct = near != null && near.Person.Doing is Doing.Down or Doing.Work or Doing.Rest;
            if (button.gameObject.activeSelf != canAct)
            {
                button.gameObject.SetActive(canAct);
                cardAt = 0;
            }
            if (near == null)
                return;
            var room = ((RectTransform)panel.transform).rect.size;
            // Beside them and their words, on the side away from the player, so that all can still be seen.
            var at = Vector2.Scale(world.View.WorldToViewportPoint(near.Body.transform.position + Vector3.up * 0.9f), room);
            float side = world.View.WorldToViewportPoint(player).x * room.x > at.x ? -1 : 1;
            at = new Vector2(Mathf.Clamp(at.x + side * 275, 140, room.x - 400), Mathf.Clamp(at.y, world.Bar.Top + 70, room.y - 368));
            card.anchoredPosition = at;
            ((RectTransform)button.transform).anchoredPosition = at;
            if (Portrait.IsOn)
            {
                float y = world.Bar.Dock + (world.Story.Quests ? world.Story.Quests.TalkHeight : 0);
                ((RectTransform)button.transform).anchoredPosition = new Vector2((Portrait.Room.x - 400) / 2, y);
                card.anchoredPosition = new Vector2((Portrait.Room.x - Portrait.PageWidth) / 2, y + 80);
            }
            if (Time.unscaledTime < cardAt)
                return;
            cardAt = Time.unscaledTime + 0.3f;
            var person = near.Person;
            cardName.Show(Capital(person.Profile.Name));
            cardRank.Show(script.Ranks[person.Profile.Rank]);
            cardDoing.Show(script.Say(person));
            // Only what they chose themselves has a reason.
            bool chose = person.Why != null && person.Doing is (Doing.Work or Doing.Rest or Doing.Buy or Doing.Pray or Doing.Talk);
            // A friend's story comes first: that is what the player can follow back.
            var teller = chose ? Life.Memory?.ToldBy(person, person.Doing) : null;
            cardWhy.Show(teller != null ? script.HeardFrom(person, teller) : chose ? script.Text(person.Why) : new StoryText("", ""));
            var trust = script.Text(person.Profile.IsWoman ? "thinksHer" : "thinks");
            string percent = Mathf.RoundToInt(100 * (float)person.TrustInPlayer).ToString();
            cardTrust.Show(new StoryText(trust.English.Replace("{n}", percent), trust.Arabic.Replace("{n}", percent)));
            buttonText.Show(script.Text(person.Doing == Doing.Down ? person.Profile.IsWoman ? "helpHer" : "help" : "greet"));
        }

        private static StoryText Capital(StoryText name) => new(char.ToUpperInvariant(name.English[0]) + name.English.Substring(1), name.Arabic);

        /// <summary>The button beside somebody: help, or a greeting. What comes back depends on what they heard about the player.</summary>
        private void Meet()
        {
            if (near == null)
                return;
            world.PlayClick();
            cardAt = 0;
            if (Life.HelpByPlayer(near.Person))
            {
                world.Sound.Cue("understood");
                return;
            }
            var answer = Life.Greet(near.Person);
            if (near.Person.Doing is not (Doing.Work or Doing.Rest))
                return;
            if (answer == LifeEventKind.GreetsWarmly)
                near.Body.Arms.Mime("wave");
            else
                near.Body.Arms.Rest();
            near.ActAt = Time.time + 2.2f;
        }

        // ---------------------------------------------------------------- News

        private void BuildNews()
        {
            newsCanvas = UIKit.Canvas("Village news", transform, 24, false);
            newsBox = UIKit.Box("News", newsCanvas.transform, 14, -116, 400, 10);
            newsBox.anchorMin = newsBox.anchorMax = new Vector2(0, 1);
            newsBox.pivot = new Vector2(0, 1);
            UIKit.Fill(newsBox, UIKit.Night);
            for (int i = 0; i < NewsLines; i++)
                newsTexts.Add(TwoLanguages.Create(UIKit.Box("Line", newsBox, 10, 6 + i * 46, 380, 42), 16, UIKit.Paper, TextAlignmentOptions.MidlineLeft));
            newsCanvas.gameObject.SetActive(false);
            Portrait.Layout(this, () =>
            {
                for (int i = 0; i < NewsLines; i++)
                {
                    ((RectTransform)newsTexts[i].transform).anchoredPosition = new Vector2(10, 6 + i * (Portrait.IsOn ? 64 : 46));
                    // Upright the letters are larger: in a narrow box the English would take two lines and lie on the Arabic.
                    newsTexts[i].Widen(Portrait.IsOn ? 540 : 380);
                    newsTexts[i].Raise(Portrait.IsOn ? 60 : 42);
                }
                newsChanged = true;
            });
        }

        private void Hear(LifeEvent what)
        {
            if (what.Kind == LifeEventKind.GotUpAlone && residents.FirstOrDefault(item => item.Person.Profile == what.A) is { } one
                && one.PlayerBeside > PassedBySeconds)
                Life.PassedBy(one.Person);
            if (what.A != null)
            {
                Person a = Life[what.A.Id], b = what.B == null ? null : Life[what.B.Id];
                if (script.Talk.During(what, a, b, words) is { } lines)
                    Speak(lines, a, b);
            }
            // People tell each other something all the time. A few of these stories are enough to follow.
            if (what.Kind is LifeEventKind.ToldStory or LifeEventKind.PassedOnStory)
            {
                if (Time.unscaledTime < storyAt)
                    return;
                storyAt = Time.unscaledTime + 25;
            }
            news.Add((script.Say(what), Time.unscaledTime + NewsSeconds, what.Kind is LifeEventKind.ToldNews or LifeEventKind.YouHelped
                or LifeEventKind.GreetsWarmly or LifeEventKind.Nods or LifeEventKind.LooksAway));
            newsChanged = true;
        }

        private void ShowNews()
        {
            bool isFree = world.Bar.Now == BottomBar.Mode.Free;
            newsChanged |= news.RemoveAll(item => Time.unscaledTime > item.until) > 0;
            // The story has its own journal, so there it only shows what people say about the player.
            // Upright the half of the screen has room for two, and on a short phone for one: a second would lie on the player.
            var lines = news.Where(item => isFree || item.isAboutPlayer)
                .TakeLast(!Portrait.IsOn ? NewsLines : Portrait.Room.y < 1200 ? 1 : NewsLines - 1).ToList();
            bool on = lines.Count > 0 && IsVillageInView && !world.Village.IsRowUp;
            // Under the list of the quests. Upright the box is wide, so under the side quest on the right, too.
            float list = world.Story.Quests ? world.Story.Quests.Height : 0;
            newsBox.anchoredPosition = Portrait.IsOn
                ? new Vector2(Portrait.Edge, -Portrait.ListTop - Mathf.Max(list, world.Sides ? world.Sides.PanelHeight : 0))
                : new Vector2(14, -116 - list);
            if (newsCanvas.gameObject.activeSelf != on)
            {
                newsCanvas.gameObject.SetActive(on);
                newsChanged = true;
            }
            if (!on || !newsChanged)
                return;
            newsChanged = false;
            newsBox.sizeDelta = new Vector2(Portrait.IsOn ? 560 : 400, 12 + (Portrait.IsOn ? 64 : 46) * lines.Count);
            for (int i = 0; i < NewsLines; i++)
            {
                // The newest line is at the bottom.
                bool shows = i < lines.Count;
                newsTexts[i].gameObject.SetActive(shows);
                if (shows)
                    newsTexts[i].Show(lines[lines.Count - 1 - i].text);
            }
        }
    }
}
