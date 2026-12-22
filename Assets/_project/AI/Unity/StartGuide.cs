using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Linq;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Guides the first genuine lesson and transmission, and exposes the existing demonstration controls.
    /// </summary>
    internal sealed class StartGuide : MonoBehaviour
    {
        private const int Pixels = 128;
        private const float FadeSeconds = 1.2f;
        private const float AboveGround = 0.12f;

        private AIWorld world;
        private VillagerMind villager;
        private Glow person;
        private Glow thing;
        private bool hasSpoken;
        private bool hasTaught;
        private bool completed;
        private string spreadProblem;
        private Sprite ring;
        private Glow selection;
        private TMP_Text objective;
        private HieroglyphRenderer hint;
        private Button share;
        private Button minds;
        private Button playerModel;
        private Canvas hud;
        private RectTransform options;
        private Canvas quest;
        private Canvas counter;
        private TMP_Text sharedWords;
        private float countAt;
        private bool canShare;
        private Transform storyPerson;
        private Transform storyThing;

        /// <summary>In the story its chapters choose where the light is. Null puts it out.</summary>
        internal void Aim(Transform who, Transform what)
        {
            storyPerson = who;
            storyThing = what;
        }

        /// <summary>True while the dictionary, a scroll or a message covers the village.</summary>
        internal bool IsReading => DictionaryController.IsAnyOpen || world.Scroll.IsOpen || world.Player
            && world.Player.TryGetComponent<EgyptianVillage.VillageInteractionUI>(out var interaction) && interaction.IsReading;

        /// <summary>For the Play mode check.</summary>
        internal string SharedLanguageText => sharedWords.text;
        private TMPro.TMP_Text shareStatus;
        private EgyptianVillage.VillageCameraControls cameraControls;
        private DayTimeHudController clock;

        internal bool ShowsVillager => person != null && person.Strength > 0;
        internal bool ShowsThing => thing != null && thing.Strength > 0;

        public static StartGuide Create(AIWorld world)
        {
            var guide = new GameObject("Start guide").AddComponent<StartGuide>();
            guide.transform.SetParent(world.transform, false);
            guide.world = world;
            return guide;
        }

        private void Start()
        {
            var style = world.Tuning.Guide;
            foreach (var mind in world.Minds)
                if (mind.Brain.Profile.Id == style.Villager)
                    villager = mind;
            if (!villager)
                return;
            ring = Ring();
            person = new Glow(transform, villager.transform, ring, style.VillagerRadius, world.LearningMaterial);
            foreach (var item in ConceptObject.All)
                if (item.ObjectId == style.Thing)
                    thing = new Glow(transform, item.transform, ring, style.ThingRadius, world.LearningMaterial);
            selection = new Glow(transform, villager.transform, ring, style.VillagerRadius, null, UIKit.Teal);
            BuildQuest();
            BuildHud();
            BuildCounter();
        }

        /// <summary>The light comes back when the lesson starts again.</summary>
        public void Restart()
        {
            hasSpoken = hasTaught = completed = false;
            spreadProblem = null;
        }

        internal void Understood(VillagerMind by, string concept)
        {
            if (by == villager && concept == "water")
                hasTaught = true;
        }

        internal void Shared(string concept)
        {
            if (hasTaught && concept == "water")
                completed = true;
        }

        private void BuildHud()
        {
            hud = UIKit.Canvas("Demo controls", transform, 30, true);
            var box = UIKit.Box("Controls", hud.transform, 14, 14, 620, 114);
            UIKit.Fill(box, UIKit.Night, true);
            objective = UIKit.Text(UIKit.Box("Objective", box, 14, 55, 592, 48), 21, UIKit.Paper,
                TextAlignmentOptions.Center);
            objective.enableAutoSizing = true;
            objective.fontSizeMin = 15;
            objective.fontSizeMax = 21;
            hint = UIKit.Box("Water glyph example", box, 16, 60, 80, 40).gameObject.AddComponent<HieroglyphRenderer>();
            hint.color = UIKit.Gold;
            hint.raycastTarget = false;
            hint.Show(AIData.LoadTemplates().First(template => template.Id == SeedGlyphs.Wave).Drawings[0], 4);
            minds = ActionButton(box, 12, 104, "Mind view", () => world.ShowMinds = !world.ShowMinds);
            playerModel = ActionButton(box, 124, 130, "Player knowledge", () => world.ShowPlayerModels = !world.ShowPlayerModels);
            share = ActionButton(box, 262, 124, "Share glyph", () => spreadProblem = hasTaught && !completed
                ? world.Spreading.Begin(villager, "water") : world.SpreadLastWord());
            ActionButton(box, 394, 100, "Restart", () => SceneManager.LoadScene(SceneManager.GetActiveScene().name));
            ActionButton(box, 502, 106, "Controls", () => options.gameObject.SetActive(!options.gameObject.activeSelf));
            cameraControls = FindFirstObjectByType<EgyptianVillage.VillageCameraControls>();
            clock = FindFirstObjectByType<DayTimeHudController>();
            options = UIKit.Box("Touch controls", box, 0, 122, 620, 256);
            UIKit.Fill(options, UIKit.Night, true);
            var first = UIKit.Box("Camera controls", options, 0, 90, 620, 56);
            var second = UIKit.Box("Demo time controls", options, 0, 44, 620, 56);
            var third = UIKit.Box("Village controls", options, 0, 144, 620, 56);
            ActionButton(first, 12, 96, "Rotate L", () => cameraControls?.RotateBy(-18));
            ActionButton(first, 116, 96, "Rotate R", () => cameraControls?.RotateBy(18));
            ActionButton(first, 220, 88, "Tilt +", () => cameraControls?.TiltBy(8));
            ActionButton(first, 316, 88, "Tilt -", () => cameraControls?.TiltBy(-8));
            ActionButton(first, 412, 94, "Zoom +", () => cameraControls?.ZoomBy(1));
            ActionButton(first, 514, 94, "Zoom -", () => cameraControls?.ZoomBy(-1));
            ActionButton(second, 12, 130, "Advance time", () => clock?.AdvanceTime(0.1f));
            ActionButton(second, 150, 130, "Next day", () => world.Village.NextDay());
            ActionButton(third, 12, 160, "Rations on time / late", () => world.Village.RationsLate = !world.Village.RationsLate);
            ActionButton(third, 180, 136, "Before the strike", () => world.Village.PrepareStrike());
            ActionButton(third, 324, 156, "House of Life / well", () => world.Experience.Switch());
            ActionButton(third, 488, 120, "AI Mind", () => world.Dashboard.Toggle());
            ActionButton(second, 288, 156, "Reset learning", () => world.ForgetEverything());
            ActionButton(second, 452, 156, "Close controls", () => options.gameObject.SetActive(false));
            ActionButton(UIKit.Box("Story controls", options, 0, 198, 620, 56), 12, 160, "Back to the title",
                () => StoryMode.Open(StoryMode.Opening.Title));
            shareStatus = UIKit.Text(UIKit.Box("Control help", options, 12, 4, 596, 33), 15, UIKit.Paper, TextAlignmentOptions.Center);
            shareStatus.text = "Tap the village to walk. Double-tap to run.";
            options.gameObject.SetActive(false);
        }

        private void BuildCounter()
        {
            counter = UIKit.Canvas("Shared language", transform, 30, false);
            var box = UIKit.Box("Shared words", counter.transform, 0, -14, 380, 44);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 1);
            UIKit.Fill(box, UIKit.Night);
            sharedWords = UIKit.Text(UIKit.Stretch(UIKit.Rect("Count", box)), 22, UIKit.Paper, TextAlignmentOptions.Center);
        }

        private void UpdateCounter()
        {
            counter.gameObject.SetActive(!IsReading && !world.Story.CoversGame);
            if (Time.time < countAt)
                return;
            countAt = Time.time + 0.25f;
            canShare = SharedLanguage.Belief(villager.Brain, "water") >= world.Tuning.Transmission.KnowThreshold;
            int shared = world.SharedWords().Count;
            sharedWords.text = CountSharedWords();
            sharedWords.color = shared > 0 ? UIKit.Gold : UIKit.Paper;
        }

        internal string CountSharedWords() => $"Shared language: {world.SharedWords().Count} of {world.Concepts.Count} words";

        private static Button ActionButton(RectTransform box, float x, float width, string label, System.Action action)
        {
            var button = UIKit.Button(UIKit.Box(label, box, x, 6, width, 46), label, UIKit.Teal);
            var caption = button.GetComponentInChildren<TMP_Text>();
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 12;
            caption.fontSizeMax = 16;
            caption.rectTransform.offsetMin = new Vector2(5, 2);
            caption.rectTransform.offsetMax = new Vector2(-5, -2);
            button.onClick.AddListener(() => { AIWorld.Instance.PlayClick(); action(); });
            return button;
        }

        private void UpdateHud()
        {
            hud.gameObject.SetActive(!IsReading && !world.Story.IsRunning && !world.Story.CoversGame);
            if (!hud.gameObject.activeSelf)
                return;
            var box = (RectTransform)objective.rectTransform.parent;
            bool speaking = world.Pad.IsOpen;
            box.anchorMin = box.anchorMax = new Vector2(speaking ? 0.5f : 0, 0);
            box.pivot = new Vector2(speaking ? 0.5f : 0, 0);
            box.anchoredPosition = new Vector2(speaking ? 85 : 14, 14);
            objective.text = world.Spreading.IsRunning ? "Watch the teacher share a glyph with a neighbour."
                : world.Village.Society.DaysLate > 0 ? "The grain rations, their wages, are late. F11 is the next day, F9 shows why they act."
                : completed ? "Water has spread! Now visit Amennakht: point at the well, then Teach me."
                : hasTaught && !canShare ? "Meryt has an idea now. Draw the same sign once more, so that she is sure."
                : hasTaught ? spreadProblem ?? "Water understood! Select Share glyph to watch it spread."
                : world.Pad.Villager == villager ? "Point at the well, draw the water wave and confirm Meryt's guess."
                : hasSpoken ? "Return to Meryt to continue the water lesson."
                : "Walk to Meryt by the glowing well and select her name.";
            objective.color = completed ? UIKit.Gold : UIKit.Paper;
            hint.gameObject.SetActive(world.Pad.Villager == villager && !hasTaught);
            objective.rectTransform.offsetMin = new Vector2(hint.gameObject.activeSelf ? 100 : 14, 55);
            minds.GetComponentInChildren<TMP_Text>().text = world.ShowMinds ? "Minds: On" : "Minds: Off";
            playerModel.GetComponentInChildren<TMP_Text>().text = world.ShowPlayerModels ? "Player mind: On" : "Player mind: Off";
            share.interactable = world.CanShareWord && !world.Spreading.IsRunning;
            if (spreadProblem != null && !world.Spreading.IsRunning)
                objective.text = spreadProblem;
        }

        internal void Ripple(Vector3 position, Color color, float radius = 0.75f)
        {
            if (ring)
                StartCoroutine(RippleAt(position, color, radius));
        }

        private IEnumerator RippleAt(Vector3 position, Color color, float radius)
        {
            var canvas = UIKit.WorldCanvas("Ground ripple", transform, Vector2.one * 2, radius);
            ((RectTransform)canvas.transform).pivot = Vector2.one * 0.5f;
            canvas.transform.SetPositionAndRotation(position + Vector3.up * 0.10f, Quaternion.Euler(90, 0, 0));
            var image = UIKit.Fill(UIKit.Stretch(UIKit.Rect("Ripple", canvas.transform)), color);
            image.sprite = ring;
            for (float elapsed = 0; elapsed < 0.65f; elapsed += Time.deltaTime)
            {
                float t = elapsed / 0.65f;
                canvas.transform.localScale = Vector3.one * radius * Mathf.Lerp(0.45f, 1.25f, t);
                image.color = new Color(color.r, color.g, color.b, (1 - t) * 0.9f);
                yield return null;
            }
            Destroy(canvas.gameObject);
        }

        private void OnDestroy()
        {
            if (ring)
            {
                Destroy(ring.texture);
                Destroy(ring);
            }
        }

        private void LateUpdate()
        {
            if (!villager)
                return;
            hasSpoken |= world.Pad.Villager == villager;
            var selected = world.Pad.Villager;
            selection.Target = selected ? selected.transform : null;
            selection.Show(selected, 0.9f);
            UpdateHud();
            UpdateCounter();
            float pulse = 0.45f + 0.2f * Mathf.Sin(2.5f * Time.time);
            if (world.Story.IsRunning || world.Story.CoversGame)
            {
                FollowStory(pulse);
                return;
            }
            person.Show(!hasSpoken && !hasTaught, pulse);
            if (quest)
            {
                quest.gameObject.SetActive(!hasTaught && !world.Pad.IsOpen && world.Village.Society.DaysLate == 0);
                if (quest.gameObject.activeSelf)
                    UIKit.FaceCamera(quest, world.View, villager.transform.position + Vector3.up * (2.65f + Mathf.Sin(Time.time * 2.5f) * 0.14f));
            }
            thing?.Show(!hasTaught, pulse);
        }

        private void FollowStory(float pulse)
        {
            if (storyPerson)
                person.Target = storyPerson;
            person.Show(storyPerson, pulse + 0.15f);
            if (storyThing && thing != null)
                thing.Target = storyThing;
            thing?.Show(storyThing, pulse + 0.15f);
            quest.gameObject.SetActive(storyPerson && !world.Pad.IsOpen && !world.Spreading.IsRunning);
            if (quest.gameObject.activeSelf)
                UIKit.FaceCamera(quest, world.View, storyPerson.position + Vector3.up * (2.65f + Mathf.Sin(Time.time * 2.5f) * 0.14f));
        }

        private void BuildQuest()
        {
            quest = UIKit.WorldCanvas("Water quest marker", transform, new Vector2(76, 76), 0.012f);
            var image = UIKit.Stretch(UIKit.Rect("Exclamation", quest.transform), 7).gameObject.AddComponent<RawImage>();
            image.texture = world.QuestIcon;
            image.color = new Color(1, 0.78f, 0.12f);
            image.raycastTarget = false;
            if (!image.texture)
            {
                image.enabled = false;
                var mark = UIKit.Text(UIKit.Stretch(UIKit.Rect("Exclamation mark", quest.transform)), 65, image.color, TextAlignmentOptions.Center);
                mark.text = "!";
                mark.fontStyle = FontStyles.Bold;
            }
        }

        /// <summary>A bright ring that fades to both sides.</summary>
        private static Sprite Ring()
        {
            var texture = new Texture2D(Pixels, Pixels, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[Pixels * Pixels];
            const float middle = (Pixels - 1) / 2f;
            for (int y = 0; y < Pixels; y++)
            for (int x = 0; x < Pixels; x++)
            {
                float away = new Vector2(x - middle, y - middle).magnitude / middle;
                float ring = Mathf.SmoothStep(0, 1, 1 - Mathf.Abs(away - 0.78f) / 0.2f);
                float inside = away < 0.78f ? 0.35f * away : 0;
                pixels[y * Pixels + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Max(ring, inside)));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return Sprite.Create(texture, new Rect(0, 0, Pixels, Pixels), Vector2.one / 2);
        }

        private sealed class Glow
        {
            public Transform Target { get; set; }
            private readonly Color tint;
            private readonly Image light;
            private readonly ParticleSystem motes;

            public float Strength { get; private set; }

            public Glow(Transform parent, Transform target, Sprite ring, float radius, Material particlesMaterial, Color? color = null)
            {
                Target = target;
                tint = color ?? UIKit.Gold;
                var canvas = UIKit.WorldCanvas($"Light around {target.name}", parent, Vector2.one * 2, radius);
                ((RectTransform)canvas.transform).pivot = Vector2.one / 2;
                canvas.transform.rotation = Quaternion.Euler(90, 0, 0);
                light = UIKit.Fill(UIKit.Stretch(UIKit.Rect("Ring", canvas.transform)), tint);
                light.sprite = ring;
                if (particlesMaterial && !color.HasValue)
                {
                    motes = KnowledgeEffects.Motes(parent, "Golden interaction motes", particlesMaterial, 10, 0.08f, 0.60f, 0.35f);
                    var shape = motes.shape;
                    shape.shapeType = ParticleSystemShapeType.Circle;
                    shape.radius = radius * 0.76f;
                    shape.radiusThickness = 0.2f;
                    shape.rotation = new Vector3(90, 0, 0);
                    var velocity = motes.velocityOverLifetime;
                    velocity.enabled = true;
                    velocity.y = 0.25f;
                    motes.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            public void Show(bool on, float pulse)
            {
                Strength = Target ? Mathf.MoveTowards(Strength, on ? 1 : 0, Time.deltaTime / FadeSeconds) : 0;
                light.enabled = Strength > 0;
                if (motes)
                {
                    if (Target)
                        motes.transform.position = Target.position + Vector3.up * AboveGround;
                    if (on && Target && !motes.isPlaying)
                        motes.Play();
                    else if ((!on || !Target) && motes.isEmitting)
                        motes.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                }
                if (!light.enabled || !Target)
                    return;
                light.color = new Color(tint.r, tint.g, tint.b, Strength * pulse);
                light.canvas.transform.position = new Vector3(Target.position.x, Target.position.y + AboveGround, Target.position.z);
            }
        }
    }
}
