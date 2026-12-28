using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// One per scene. Holds what everyone shares: the data files, the signs the player has used so far, the
    /// dictionary and the drawing pad. Each villager keeps their own beliefs in <see cref="VillagerMind"/>.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class AIWorld : MonoBehaviour
    {
        [Tooltip("The camera that shows the game. Uses the main camera when empty.")]
        [SerializeField] private Camera viewCamera;
        [Tooltip("Draw on the team's DictionarySketch instead of Rana's DrawPadController.")]
        [SerializeField] private bool useDictionarySketch;
        [Tooltip("Assets/_project/AI/Fonts/NotoNaskhArabic-Regular. Speech bubbles show only English without it.")]
        [SerializeField] private Font arabicFont;
        [SerializeField] private AudioClip interfaceClick;
        [SerializeField] private AudioClip interfaceHover;
        [SerializeField] private AudioClip interfaceOpen;
        [SerializeField] private AudioClip interfaceClose;
        [SerializeField] private AudioClip confirmation;
        [SerializeField] private AudioClip uncertainty;
        [SerializeField] private AudioClip discoveryJingle;
        [SerializeField] private GameObject learningBurst;
        [SerializeField] private Material learningMaterial;
        [SerializeField] private Texture2D questIcon;
        [Tooltip("Moves the things for the newer words. Their places are made for the village market.")]
        [SerializeField] private Vector3 thingsOffset;
        internal Material LearningMaterial => learningMaterial;
        internal Texture2D QuestIcon => questIcon;
        internal KnowledgeEffects Effects { get; private set; }
        internal bool CanShareWord => lastTaught && lastWord != null;
        private AudioSource presentationAudio;
        private float lastJingle = -10;
        private float lastHover = -10;

        private readonly List<VillagerMind> minds = new();
        private List<VillagerProfile> profiles;
        private readonly Dictionary<string, IReadOnlyList<IReadOnlyList<Point>>> drawings = new();
        private PlayerDictionary dictionary;
        private VillagerMind lastTaught;
        private string lastWord;
        private readonly List<Teacher> teachers = new();
        private readonly HashSet<string> met = new();

        public static AIWorld Instance { get; private set; }

        public Tuning Tuning { get; private set; }
        public IReadOnlyList<Concept> Concepts { get; private set; }
        /// <summary>The parts of the village where villagers learn different habits.</summary>
        public IReadOnlyList<Place> Places { get; private set; }
        public PDollarRecognizer Recognizer { get; private set; }
        public SpeakPad Pad { get; private set; }
        public Camera View => viewCamera;
        /// <summary>Villagers look up when the player comes near.</summary>
        internal Transform Player { get; private set; }
        public VillagerLines Lines { get; private set; }
        /// <summary>Made in memory, so no font asset in the project changes. Null when no font is set.</summary>
        internal TMP_FontAsset ArabicFont { get; private set; }
        /// <summary>The "AI view": shows what villagers are thinking.</summary>
        public bool ShowMinds { get; set; } = true;
        /// <summary>Shows what villagers think the player knows.</summary>
        public bool ShowPlayerModels { get; set; }
        public IReadOnlyList<VillagerMind> Minds => minds;
        internal WordSpreading Spreading { get; private set; }
        /// <summary>What the rest of the village says and writes.</summary>
        internal WorldTexts Texts { get; private set; }
        /// <summary>The words the player shares with the village.</summary>
        internal PlayerVocabulary Vocabulary { get; private set; }
        internal GlyphPanel Scroll { get; private set; }
        internal StartGuide Guide { get; private set; }
        internal PlaceDemo Experience { get; private set; }
        /// <summary>The days of the village, its rations and the strike.</summary>
        internal VillageLife Village { get; private set; }
        /// <summary>The game from beginning to end, with its title.</summary>
        internal StoryMode Story { get; private set; }
        internal StoryMusic Sound { get; private set; }
        /// <summary>Every choice, along the bottom of the screen.</summary>
        internal BottomBar Bar { get; private set; }
        /// <summary>How much the screen helps the player.</summary>
        internal PlayerHelp Help { get; private set; }
        internal Waypoint Waypoint { get; private set; }
        /// <summary>The big map and the page of the chapters.</summary>
        internal MapScreen Maps { get; private set; }
        internal MiniMap SmallMap { get; private set; }
        /// <summary>The people around the story. Null without the feature.</summary>
        internal VillageResidents Residents { get; private set; }
        /// <summary>Small quests that nobody has to do. Null without the feature.</summary>
        internal SideQuests Sides { get; private set; }
        internal Waypoint SideWaypoint { get; private set; }
        internal LearningScreen Learning { get; private set; }
        /// <summary>Null without the feature.</summary>
        internal PresenterPage Presenter { get; private set; }
        /// <summary>It stays when the village loads again, and a new start of the game begins with Adaptive.</summary>
        private static Difficulty chosenDifficulty = Difficulty.Adaptive;
        /// <summary>One list for every mind, so a word that is added is there for all of them.</summary>
        private List<Concept> concepts;
        internal bool HasMoreSigns { get; private set; }
        private StoryScript storyTexts;
        internal StoryScript StoryTexts => storyTexts ??= AIData.LoadStory();
        /// <summary>F9: everything the models know right now.</summary>
        internal MindDashboard Dashboard { get; private set; }
        internal VillagerMind LastTaught => lastTaught;
        internal string LastWord => lastWord;
        internal IReadOnlyList<VillagerProfile> Profiles => profiles;

        /// <summary>The player may be able to read more now.</summary>
        internal event System.Action KnowledgeChanged;

        private Coop joined;
        /// <summary>The number of the friend's last lesson that is in this village.</summary>
        private int heard;

        private void Awake()
        {
            Instance = this;
            presentationAudio = gameObject.AddComponent<AudioSource>();
            presentationAudio.playOnAwake = false;
            presentationAudio.spatialBlend = 0;
            if (!viewCamera)
                viewCamera = Camera.main;
            if (FindFirstObjectByType<EgyptianVillage.VillageInteractionUI>() is { } player)
                Player = player.transform;
            Tuning = AIData.LoadTuning();
            // Without the choice everything is as it was before there was one.
            var difficulty = Tuning.Features.Difficulty ? chosenDifficulty : Difficulty.Normal;
            Tuning.Apply(difficulty);
            Help = new PlayerHelp(Tuning.Difficulty, Tuning.SharedLanguage.Belief, difficulty);
            Concepts = concepts = AIData.LoadConcepts();
            Places = AIData.LoadPlaces();
            profiles = AIData.LoadVillagers();
            Recognizer = new PDollarRecognizer(Tuning.Recognizer, AIData.LoadTemplates());
            OwnSignIds();
            Lines = new VillagerLines(AIData.LoadLines(), Tuning.Speech.Seed);
            if (arabicFont)
                ArabicFont = TMP_FontAsset.CreateFontAsset(arabicFont);
            else
                Debug.LogWarning("AIWorld has no Arabic font, so villagers only speak in English subtitles.", this);
            // The things for the newer words. A scene that has its own keeps those.
            if (FindObjectsByType<ConceptObject>(FindObjectsSortMode.None).All(thing => thing.ObjectId != "single_jar"))
                Instantiate(AIData.LoadThings(), thingsOffset, Quaternion.identity, transform);
            // The field work is at the river, so its reeds mean "field", too. The market keeps its own garden plot: a lesson
            // about the word is answered with a click on a thing, and the river is far from everybody who teaches.
            var reeds = GameObject.Find("Nile")?.GetComponentsInChildren<Renderer>()
                .Where(item => item.name == "papyrus_reeds")
                .OrderBy(item => Mathf.Abs(item.transform.position.z - 15)).FirstOrDefault();
            if (reeds && !reeds.GetComponent<ConceptObject>())
                reeds.gameObject.AddComponent<ConceptObject>().Configure("plants", reeds.bounds.size.y, 1.1f);
            MakeSolid("Market Well", "Water Jar by the Well", "Basket of Dates", "Spice Sacks");
            CloseWater("Oasis Water and Stone Bank");
            Texts = AIData.LoadWorldTexts();
            Vocabulary = new PlayerVocabulary(Tuning.Teaching, teachers);
            dictionary = PlayerDictionary.Create(transform);
            dictionary.Changed += ReadDictionary;
            Effects = KnowledgeEffects.Create(this);
            dictionary.Discovered += Effects.Discover;
            Pad = SpeakPad.Create(this, useDictionarySketch);
            Spreading = WordSpreading.Create(this);
            Scroll = GlyphPanel.Create(this);
            Guide = StartGuide.Create(this);
            GlyphLabels.Create(this);
            Experience = PlaceDemo.Create(this);
            Village = VillageLife.Create(this);
            Dashboard = MindDashboard.Create(this);
            Learning = LearningScreen.Create(this);
            Story = StoryMode.Create(this);
            Sound = StoryMusic.Create(this);
            Bar = BottomBar.Create(this);
            Waypoint = Waypoint.Create(this);
            Maps = MapScreen.Create(this);
            if (Tuning.Features.Minimap)
                SmallMap = MiniMap.Create(this);
            HelpNotice.Create(this);
            if (Tuning.Features.DailyLife)
                Residents = VillageResidents.Create(this);
            if (Tuning.Features.SideQuests && Residents)
            {
                Sides = SideQuests.Create(this);
                SideWaypoint = Waypoint.Create(this, true);
            }
            if (Tuning.Features.Presenter)
                Presenter = PresenterPage.Create(this);
            ReadDictionary();
        }

        /// <summary>
        /// The ground to walk on in the scene goes up the side of these things, so people stood on the edge of the well. Now they
        /// walk around them. Only the running game has it: the scene stays as it is.
        /// </summary>
        private static void MakeSolid(params string[] names)
        {
            foreach (string name in names)
            {
                var thing = GameObject.Find(name) is { } found ? found.GetComponent<Renderer>() : null;
                if (!thing)
                    continue;
                var box = thing.bounds;
                var solid = new GameObject(name + " is solid").AddComponent<UnityEngine.AI.NavMeshObstacle>();
                solid.transform.position = box.center;
                // The way keeps half a metre from it, so it is a little smaller than the thing: Meryt has her place close to the well.
                if (name == "Spice Sacks")
                {
                    // A row of sacks lying across a way through the market; all the others are round. Without the half metre on
                    // every side that the way keeps anyway, so nobody has to go far around.
                    solid.size = new Vector3(box.size.x - 1, box.size.y, Mathf.Max(0.1f, box.size.z - 1));
                }
                else
                {
                    solid.shape = UnityEngine.AI.NavMeshObstacleShape.Capsule;
                    solid.radius = Mathf.Max(0.1f, Mathf.Min(box.extents.x, box.extents.z) - 0.2f);
                    solid.height = box.size.y + 2 * solid.radius;
                }
                solid.carving = true;
            }
        }

        /// <summary>
        /// The ground of the scene goes on across the water, so everybody could walk over it. This closes the water with
        /// strips that follow its round edge. The stone bank stays open.
        /// </summary>
        private static void CloseWater(string name)
        {
            const int Strips = 9;
            const float Shore = 0.35f;
            var pool = GameObject.Find(name);
            var paints = pool ? pool.GetComponent<Renderer>().sharedMaterials : System.Array.Empty<Material>();
            int part = System.Array.FindIndex(paints, paint => paint && paint.name.Contains("Water"));
            if (part < 0)
                return;
            var water = pool.GetComponent<MeshFilter>().sharedMesh.GetSubMesh(part).bounds;
            var scale = pool.transform.lossyScale;
            float wide = water.extents.x - Shore / scale.x, deep = water.extents.z - Shore / scale.z;
            for (int i = 0; i < Strips; i++)
            {
                float across = ((i + 0.5f) / Strips * 2 - 1) * wide;
                float half = deep * Mathf.Sqrt(1 - across * across / (wide * wide));
                var strip = new GameObject("Water is closed").AddComponent<UnityEngine.AI.NavMeshObstacle>();
                strip.transform.SetParent(pool.transform, false);
                strip.transform.localPosition = water.center + Vector3.right * across;
                strip.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                strip.size = new Vector3(2 * wide / Strips, 4 / scale.y, 2 * half);
                strip.carving = true;
            }
        }

        private void OnDestroy()
        {
            Join(null);
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (!ReferenceEquals(Coop.Instance, joined))
                Join(Coop.Instance);
        }

        private void Join(Coop coop)
        {
            if (!ReferenceEquals(joined, null))
            {
                joined.Received -= FromFriend;
                joined.FriendCame -= HearAnew;
            }
            joined = coop;
            if (!coop)
                return;
            coop.Received += FromFriend;
            coop.FriendCame += HearAnew;
            OwnSignIds();
            HearAnew();
        }

        private void HearAnew() => heard = 0;

        /// <summary>The two games must never invent the same ID for two different signs.</summary>
        internal void OwnSignIds()
        {
            if (Coop.IsOn)
                Recognizer.InventedPrefix = Coop.IsGuest ? "q_" : "p_";
        }

        /// <summary>
        /// A sign that the friend taught a villager. It does not change the villager's mind: that comes afterwards, with
        /// <see cref="CoopDid.ApplyMind"/>.
        /// </summary>
        /// <param name="drawing">Null for a sign that both games have already.</param>
        /// <param name="friend">Null while the friend is not shown.</param>
        internal void WordFromFriend(string villagerId, string conceptId, string signId,
            IReadOnlyList<IReadOnlyList<Point>> drawing, Transform friend)
        {
            var concept = Concept(conceptId);
            if (drawing != null)
                SignFromFriend(signId, drawing);
            var sign = drawing ?? DisplayDrawing(signId);
            var by = minds.Find(mind => mind.Brain.Profile.Id == villagerId);
            if (by)
            {
                lastTaught = by;
                lastWord = conceptId;
            }
            dictionary.Remember(concept, sign, friend);
            if (!friend || !by)
                return;
            Sound.Cue("understood");
            Effects.Transfer(friend, by.transform, sign);
        }

        private void SignFromFriend(string signId, IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            Recognizer.Adopt(signId, drawing);
            RememberDrawing(signId, drawing);
        }

        // For the story, which sends the village to the guest and takes it over there.

        /// <summary>The signs that have been used, with how each was drawn last.</summary>
        internal IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<Point>>> Signs => drawings;

        internal void TakeSigns(IEnumerable<KeyValuePair<string, IReadOnlyList<IReadOnlyList<Point>>>> signs,
            IEnumerable<string> variants)
        {
            if (signs != null)
                foreach (var sign in signs)
                    SignFromFriend(sign.Key, sign.Value);
            if (variants != null)
                Spreading.Variants = Spreading.Variants.Union(variants).ToList();
        }

        /// <summary>The pages that the game wrote. One without a drawing shows the real hieroglyph.</summary>
        internal IReadOnlyList<SavedPage> BookPages() => dictionary.Write().Where(page => page.Concept != null).ToList();

        /// <summary>A page of the friend's book. Nothing happens when this book has it already.</summary>
        /// <param name="drawing">Null for the real hieroglyph.</param>
        internal void TakePage(string conceptId, IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            var from = Coop.IsOn ? Coop.Instance.Friend : null;
            if (drawing == null)
                dictionary.RememberHieroglyph(Concept(conceptId), from);
            else
                dictionary.Remember(Concept(conceptId), drawing, from);
        }

        /// <summary>
        /// Tells the friend what an answer did to a villager. The host's game takes over the guest's lessons, the guest
        /// only hears of the host's.
        /// </summary>
        /// <param name="kind">"taught", "missed" or "read".</param>
        internal void TellFriend(string kind, VillagerMind mind, string conceptId = null, string signId = null,
            IReadOnlyList<IReadOnlyList<Point>> drawing = null)
        {
            if (!Coop.IsOn)
                return;
            var did = new CoopDid
            {
                N = CoopNumber.Next(), Kind = kind, Who = mind.Brain.Profile.Id, Concept = conceptId, Sign = signId,
                Drawing = drawing, Mind = Coop.IsGuest ? CoopDid.MindOf(mind.Teacher) : null
            };
            Coop.Instance.Send(did.Write());
        }

        private void FromFriend(JsonValue message)
        {
            string type = message["t"].AsString();
            if (type == "scene" && Coop.IsGuest && message["what"].AsString() == "spread")
            {
                string from = message["from"].AsString(), to = message["to"].AsString();
                Spreading.Show(minds.Find(mind => mind.Brain.Profile.Id == from),
                    minds.Find(mind => mind.Brain.Profile.Id == to), message["concept"].AsString());
            }
            if (type != "did" || !Coop.IsHost)
                return;
            string kind = message["kind"].AsString();
            // Quests and the journal are the story's.
            if (kind != CoopDid.Taught && kind != CoopDid.Missed && kind != CoopDid.ReadSign)
                return;
            // Read it all before anything changes, so a broken message changes nothing.
            var did = CoopDid.Parse(message);
            if (did.N <= heard)
                return;
            heard = did.N;
            // A lesson of the old story must not get into a new one that the host has not reached yet.
            if (Story.HoldsFriendBack)
                return;
            var villager = minds.Find(mind => mind.Brain.Profile.Id == did.Who);
            if (!villager)
                return;
            var friend = Coop.Instance.Friend;
            if (kind == CoopDid.Taught)
                WordFromFriend(did.Who, did.Concept, did.Sign, did.Drawing, friend);
            else if (did.Sign != null && did.Drawing != null)
                SignFromFriend(did.Sign, did.Drawing);
            if (kind == CoopDid.ReadSign)
            {
                Sound.Cue("hieroglyph_revealed");
                dictionary.RememberHieroglyph(Concept(did.Concept), villager.transform);
            }
            did.ApplyMind(villager.Teacher);
            KnowledgeChanged?.Invoke();
            // The friend's lesson counts for the story as the host's own would.
            if (kind == CoopDid.Taught)
            {
                Dashboard.Learned(villager, did.Concept);
                Guide.Understood(villager, did.Concept);
                Story.Taught(villager, did.Concept);
                Residents?.Taught(villager);
            }
            else if (kind == CoopDid.ReadSign)
                Story.Read(villager, did.Concept);
            Story.Touch();
        }

        /// <summary>From the next decision on. What villagers know already and the days that passed stay as they are.</summary>
        internal void SetDifficulty(Difficulty difficulty)
        {
            chosenDifficulty = difficulty;
            Tuning.Apply(difficulty);
            Help.Choose(difficulty);
        }

        /// <summary>
        /// Seven more words, with their things in the market. The story never has them: with more possible meanings every
        /// guess in it would be another one. What anybody learned before stays.
        /// </summary>
        internal void OpenMoreSigns()
        {
            if (HasMoreSigns || !Tuning.Features.MoreSigns)
                return;
            HasMoreSigns = true;
            var more = AIData.LoadLaterConcepts();
            concepts.AddRange(more);
            var society = Village.Society?.Agents.Select(agent => agent.Mind) ?? Enumerable.Empty<VillagerBrain>();
            foreach (var brain in minds.Select(mind => mind.Brain).Union(society))
                brain.Extend(more);
            foreach (var teacher in teachers)
                teacher.Extend(more);
            Vocabulary.Open(more);
            foreach (var sign in AIData.LoadMoreTemplates())
            foreach (var drawing in sign.Drawings)
                Recognizer.AddTemplate(sign.Id, drawing);
            var things = Instantiate(AIData.LoadMoreThings(), thingsOffset, Quaternion.identity, transform).GetComponentsInChildren<ConceptObject>();
            foreach (var spot in AIData.LoadThingSpots())
            {
                var thing = things.First(item => item.ObjectId == spot.Object).transform;
                thing.localPosition = new Vector3((float)spot.X, 0, (float)spot.Z);
                thing.localRotation = Quaternion.Euler(0, (float)spot.Turn, 0);
            }
            KnowledgeChanged?.Invoke();
        }

        private IEnumerable<GlyphTemplates> Templates() =>
            HasMoreSigns ? AIData.LoadTemplates().Concat(AIData.LoadMoreTemplates()) : AIData.LoadTemplates();

        internal VillagerBrain CreateBrain(VillagerMind mind, string villagerId)
        {
            minds.Add(mind);
            var profile = profiles.Find(item => item.Id == villagerId)
                ?? throw new AIDataException($"villagers.json has no villager \"{villagerId}\".");
            return new VillagerBrain(Tuning, profile, Concepts);
        }

        /// <summary>What this villager thinks the player knows counts for reading, too.</summary>
        internal void Add(Teacher teacher)
        {
            teachers.Add(teacher);
            teacher.Changed += _ => KnowledgeChanged?.Invoke();
        }

        internal void Remove(VillagerMind mind)
        {
            minds.Remove(mind);
            teachers.Remove(mind.Teacher);
        }

        internal void Meet(string name) => met.Add(name);
        internal bool HasMet(string name) => met.Contains(name);

        /// <summary>The player can write in the dictionary at any time, so look again before showing a message.</summary>
        internal void ReadDictionary() => dictionary.Read(words =>
        {
            Vocabulary.SetDictionary(words);
            KnowledgeChanged?.Invoke();
        });

        public Concept Concept(string id) => Concepts.First(concept => concept.Id == id);

        /// <summary>The meaning a thing in the scene stands for, or null.</summary>
        internal string MeaningOf(ConceptObject thing) =>
            Concepts.FirstOrDefault(concept => concept.Objects.Contains(thing.ObjectId))?.Id;

        /// <summary>The nearest thing for every meaning that has one. Eyes and legs are not things.</summary>
        internal IEnumerable<ConceptObject> NearestThings(Vector3 from) =>
            ConceptObject.All.Where(thing => !thing.Owner && MeaningOf(thing) != null).GroupBy(MeaningOf)
                .Select(same => same.OrderBy(thing => (thing.transform.position - from).sqrMagnitude).First());

        /// <summary>The closest thing in the scene that stands for a meaning, or null.</summary>
        public ConceptObject FindObject(string conceptId, Vector3 from)
        {
            var objects = Concept(conceptId).Objects;
            return ConceptObject.All.Where(item => objects.Contains(item.ObjectId))
                .OrderBy(item => (item.transform.position - from).sqrMagnitude).FirstOrDefault();
        }

        /// <summary>The things around the conversation: near the player or near the villager.</summary>
        public SceneContext LookAround(Vector3 player, Vector3 villager, ConceptObject pointedAt)
        {
            float radius = Tuning.Presentation.NearbyRadius;
            // A villager's own eyes and legs are always there, so they say nothing about the scene.
            return new SceneContext(ConceptObject.All.Where(item => !item.Owner).Where(item =>
                    Vector3.Distance(item.transform.position, player) <= radius
                    || Vector3.Distance(item.transform.position, villager) <= radius)
                .Select(item => item.ObjectId), pointedAt ? pointedAt.ObjectId : null,
                Place.At(Places, villager.x, villager.z)?.Id);
        }

        internal void WordUnderstood(VillagerMind by, string glyphId, string conceptId,
            IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            lastTaught = by;
            lastWord = conceptId;
            RememberDrawing(glyphId, drawing);
            Recognizer.Learn(glyphId, drawing);
            dictionary.Remember(Concept(conceptId), drawing, by.transform);
            Sound.Cue("understood");
            Guide.Understood(by, conceptId);
            Story.Taught(by, conceptId);
            Residents?.Taught(by);
            Effects.Transfer(Player, by.transform, drawing);
        }

        /// <summary>The player knew what a villager's sign means, so they get the real hieroglyph.</summary>
        internal void WordRead(VillagerMind teacher, LessonSnapshot lesson)
        {
            Sound.Cue("hieroglyph_revealed");
            Effects.Transfer(teacher.transform, Player, lesson.Sign.Drawing);
            dictionary.RememberHieroglyph(lesson.Concept, teacher.transform);
            Story.Read(teacher, lesson.Concept.Id);
        }

        internal IReadOnlyList<Teacher> Teachers => teachers;

        /// <summary>What a save has to know about the player's words, beside what the villagers know.</summary>
        internal void Write(StorySave save)
        {
            save.LastTaught = lastTaught ? lastTaught.Brain.Profile.Id : null;
            save.LastWord = lastWord;
            save.Met = met.ToList();
            save.Variants = Spreading.Variants.ToList();
            save.Drawings = drawings;
            save.Dictionary = dictionary.Write();
        }

        internal void Read(StorySave save)
        {
            lastTaught = minds.Find(mind => mind.Brain.Profile.Id == save.LastTaught);
            lastWord = save.LastWord;
            met.Clear();
            met.UnionWith(save.Met);
            Spreading.Variants = save.Variants.ToList();
            drawings.Clear();
            foreach (var sign in save.Drawings)
                drawings.Add(sign.Key, sign.Value);
            dictionary.Read(save.Dictionary, Concept);
        }

        /// <summary>A new game starts with an empty dictionary.</summary>
        internal void EmptyDictionary()
        {
            DictionaryStorage.Clear();
            ReadDictionary();
        }

        public void MarkDestination(Vector3 position)
        {
            Guide.Ripple(position, UIKit.Teal);
            ReleaseMeetingFrame();
            Village.ReleaseFrame();
        }

        internal void ReleaseMeetingFrame()
        {
            if (Spreading.IsRunning && !Pad.IsOpen)
                Pad.ReleaseMeetingFrame();
        }

        /// <summary>
        /// The villager who understood a word last walks to their neighbour and teaches it. Returns a reason when
        /// that is not possible, otherwise null.
        /// </summary>
        public string SpreadLastWord() => Spreading.Begin(lastTaught, lastWord);

        internal void PlayClick() => PlayCue(interfaceClick, 0.25f);
        internal void PlayOpen() => PlayCue(interfaceOpen, 0.2f);
        internal void PlayClose() => PlayCue(interfaceClose, 0.2f);
        internal void PlayHover()
        {
            if (Time.unscaledTime - lastHover < 0.12f)
                return;
            lastHover = Time.unscaledTime;
            PlayCue(interfaceHover, 0.12f);
        }
        internal void PlayFailure()
        {
            if (!Sound.Cue("not_understood"))
                PlayCue(uncertainty, 0.22f);
        }

        internal void PlayDiscoverySound()
        {
            // The story's own sounds tell this moment already.
            if (Sound.IsOn || Time.unscaledTime - lastJingle < 0.8f)
                return;
            PlayCue(discoveryJingle, 0.2f);
            lastJingle = Time.unscaledTime;
        }

        internal void PlayInscriptionSound() => PlayCue(confirmation, 0.12f);
        private void PlayCue(AudioClip clip, float volume)
        {
            if (clip && presentationAudio)
                presentationAudio.PlayOneShot(clip, volume);
        }

        internal void LearningEffect(Transform learner)
        {
            Guide.Ripple(learner.position, UIKit.Gold);
            if (!Sound.IsOn)
                PlayCue(confirmation, 0.28f);
            if (!learningBurst || !learningMaterial || !learningMaterial.shader.isSupported)
                return;
            var effect = Instantiate(learningBurst, learner.position + Vector3.up * 0.25f,
                Quaternion.identity, transform);
            effect.transform.localScale *= 0.35f;
            foreach (var particles in effect.GetComponentsInChildren<ParticleSystem>())
            {
                var main = particles.main;
                main.startColor = UIKit.Gold;
                main.loop = false;
                main.maxParticles = Mathf.Min(main.maxParticles, 20);
                main.startSize3D = false;
                main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
                particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = learningMaterial;
            }
            Destroy(effect, 2f);
        }

        internal void RememberDrawing(string glyphId, IReadOnlyList<IReadOnlyList<Point>> drawing) =>
            drawings[glyphId] = drawing;

        /// <summary>How the sign was drawn last.</summary>
        internal IReadOnlyList<IReadOnlyList<Point>> DrawingOf(string glyphId) => drawings[glyphId];

        internal IReadOnlyList<IReadOnlyList<Point>> DisplayDrawing(string glyphId) => drawings.TryGetValue(glyphId, out var drawing)
            ? drawing : Concepts.FirstOrDefault(concept => concept.HieroglyphId == glyphId)?.Hieroglyph
                ?? Templates().First(template => template.Id == glyphId).Drawings[0];

        /// <summary>The sign the player drew for a word, as a villager who learned it knows it best. Null when there is none.</summary>
        internal IReadOnlyList<IReadOnlyList<Point>> OwnSignFor(string conceptId)
        {
            var best = minds.SelectMany(mind => mind.Teacher.Player.OwnSigns
                    .Where(sign => mind.Teacher.Player.Beliefs(sign.Key)[0].Concept == conceptId).Select(sign =>
                    (sign.Value, belief: mind.Teacher.Player.Probability(sign.Key, conceptId))))
                .OrderByDescending(sign => sign.belief).FirstOrDefault();
            return best.Value;
        }

        /// <summary>The words that enough villagers know.</summary>
        internal IReadOnlyList<string> SharedWords() => SharedLanguage.Words(Tuning.SharedLanguage,
            Village.Society.Agents.Select(agent => agent.Mind).Union(minds.Select(mind => mind.Brain)).ToList(), Concepts.Select(concept => concept.Id));

        /// <summary>Starts the lesson again: every villager forgets, and invented signs are gone.</summary>
        public void ForgetEverything()
        {
            Pad.Close();
            Spreading.Restart();
            Effects.Clear();
            drawings.Clear();
            lastTaught = null;
            lastWord = null;
            met.Clear();
            Guide.Restart();
            Experience.Restart();
            Village.Restart();
            Dashboard.Clear();
            Recognizer = new PDollarRecognizer(Tuning.Recognizer, Templates());
            OwnSignIds();
            foreach (var mind in minds)
            {
                mind.Brain.Reset();
                mind.Teacher.Reset();
            }
        }
    }

    internal sealed partial class StoryMode
    {
        /// <summary>True while a save is being restored, or a new story is not yet where it begins: see StoryModeCoop.cs.</summary>
        internal bool HoldsFriendBack => IsReturning || isAwaited;
    }
}
