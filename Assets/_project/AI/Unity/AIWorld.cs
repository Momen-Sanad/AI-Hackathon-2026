using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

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
        private PlayerDictionary dictionary;

        public static AIWorld Instance { get; private set; }

        public Tuning Tuning { get; private set; }
        public IReadOnlyList<Concept> Concepts { get; private set; }
        public PDollarRecognizer Recognizer { get; private set; }
        public SpeakPad Pad { get; private set; }
        public Camera View => viewCamera;
        public VillagerLines Lines { get; private set; }
        /// <summary>Made in memory, so no font asset in the project changes. Null when no font is set.</summary>
        internal TMP_FontAsset ArabicFont { get; private set; }
        /// <summary>The "AI view": shows what villagers are thinking. F1 switches it.</summary>
        public bool ShowMinds { get; private set; } = true;

        private void Awake()
        {
            Instance = this;
            if (!viewCamera)
                viewCamera = Camera.main;
            Tuning = AIData.LoadTuning();
            Concepts = AIData.LoadConcepts();
            profiles = AIData.LoadVillagers();
            Recognizer = new PDollarRecognizer(Tuning.Recognizer, AIData.LoadTemplates());
            Lines = new VillagerLines(AIData.LoadLines(), Tuning.Speech.Seed);
            if (arabicFont)
                ArabicFont = TMP_FontAsset.CreateFontAsset(arabicFont);
            else
                Debug.LogWarning("AIWorld has no Arabic font, so villagers only speak in English subtitles.", this);
            dictionary = PlayerDictionary.Create(transform);
            Pad = SpeakPad.Create(this, useDictionarySketch);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (Keyboard.current is not { } keys)
                return;
            if (keys.f1Key.wasPressedThisFrame)
                ShowMinds = !ShowMinds;
            if (keys.f2Key.wasPressedThisFrame)
                ForgetEverything();
        }

        internal VillagerBrain CreateBrain(VillagerMind mind, string villagerId)
        {
            minds.Add(mind);
            var profile = profiles.Find(item => item.Id == villagerId)
                ?? throw new AIDataException($"villagers.json has no villager \"{villagerId}\".");
            return new VillagerBrain(Tuning, profile, Concepts);
        }

        internal void Remove(VillagerMind mind) => minds.Remove(mind);

        public Concept Concept(string id) => Concepts.First(concept => concept.Id == id);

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

        internal void WordUnderstood(string glyphId, string conceptId, IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            Recognizer.Learn(glyphId, drawing);
            dictionary.Remember(Concept(conceptId), drawing);
        }

        /// <summary>Starts the lesson again: every villager forgets, and invented signs are gone.</summary>
        public void ForgetEverything()
        {
            Pad.Close();
            Recognizer = new PDollarRecognizer(Tuning.Recognizer, AIData.LoadTemplates());
            foreach (var mind in minds)
                mind.Brain.Reset();
        }
    }
}
