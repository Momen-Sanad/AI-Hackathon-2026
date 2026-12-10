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

        /// <summary>The player may be able to read more now.</summary>
        internal event System.Action KnowledgeChanged;

        private void Awake()
        {
            Instance = this;
            if (!viewCamera)
                viewCamera = Camera.main;
            if (FindFirstObjectByType<EgyptianVillage.VillageInteractionUI>() is { } player)
                Player = player.transform;
            Tuning = AIData.LoadTuning();
            Concepts = AIData.LoadConcepts();
            profiles = AIData.LoadVillagers();
            Recognizer = new PDollarRecognizer(Tuning.Recognizer, AIData.LoadTemplates());
            Lines = new VillagerLines(AIData.LoadLines(), Tuning.Speech.Seed);
            if (arabicFont)
                ArabicFont = TMP_FontAsset.CreateFontAsset(arabicFont);
            else
                Debug.LogWarning("AIWorld has no Arabic font, so villagers only speak in English subtitles.", this);
            Texts = AIData.LoadWorldTexts();
            Vocabulary = new PlayerVocabulary(Tuning.Teaching, teachers);
            dictionary = PlayerDictionary.Create(transform);
            dictionary.Changed += ReadDictionary;
            Pad = SpeakPad.Create(this, useDictionarySketch);
            Spreading = WordSpreading.Create(this);
            Scroll = GlyphPanel.Create(this);
            Guide = StartGuide.Create(this);
            GlyphLabels.Create(this);
            ReadDictionary();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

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
            return new SceneContext(ConceptObject.All.Where(item =>
                    Vector3.Distance(item.transform.position, player) <= radius
                    || Vector3.Distance(item.transform.position, villager) <= radius)
                .Select(item => item.ObjectId), pointedAt ? pointedAt.ObjectId : null);
        }

        internal void WordUnderstood(VillagerMind by, string glyphId, string conceptId,
            IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            lastTaught = by;
            lastWord = conceptId;
            RememberDrawing(glyphId, drawing);
            Recognizer.Learn(glyphId, drawing);
            dictionary.Remember(Concept(conceptId), drawing);
        }

        /// <summary>The player knew what a villager's sign means, so they get the real hieroglyph.</summary>
        internal void WordRead(string conceptId) => dictionary.RememberHieroglyph(Concept(conceptId));

        /// <summary>
        /// The villager who understood a word last walks to their neighbour and teaches it. Returns a reason when
        /// that is not possible, otherwise null.
        /// </summary>
        public string SpreadLastWord() => Spreading.Begin(lastTaught, lastWord);

        internal void RememberDrawing(string glyphId, IReadOnlyList<IReadOnlyList<Point>> drawing) =>
            drawings[glyphId] = drawing;

        /// <summary>How the sign was drawn last.</summary>
        internal IReadOnlyList<IReadOnlyList<Point>> DrawingOf(string glyphId) => drawings[glyphId];

        /// <summary>Starts the lesson again: every villager forgets, and invented signs are gone.</summary>
        public void ForgetEverything()
        {
            Pad.Close();
            Spreading.Restart();
            drawings.Clear();
            lastTaught = null;
            lastWord = null;
            met.Clear();
            Guide.Restart();
            Recognizer = new PDollarRecognizer(Tuning.Recognizer, AIData.LoadTemplates());
            foreach (var mind in minds)
            {
                mind.Brain.Reset();
                mind.Teacher.Reset();
            }
        }
    }
}
