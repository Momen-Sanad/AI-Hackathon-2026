using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The "AI view" above a villager: the likeliest meanings as bars, what they are doing, and the real
    /// hieroglyph once a word is understood. It has no raycaster, so clicks pass through to the ground.
    /// </summary>
    internal sealed class MindOverlay : MonoBehaviour
    {
        private const float MetresPerPixel = 0.0085f;
        private const float Width = 330;
        private const float RowHeight = 40;
        private const float HeaderHeight = 48;
        private const float CardWidth = 170;
        private const float ReasonHeight = 34;

        private static readonly List<MindOverlay> All = new();

        /// <summary>Metres for each unit of the panel. More on an upright screen, which shows more of the village.</summary>
        private float Unit => MetresPerPixel * Portrait.WorldScale(world.View);

        private readonly List<BeliefRow> rows = new();
        private readonly Dictionary<string, double> from = new();
        private readonly Dictionary<string, double> shown = new();
        private AIWorld world;
        private VillagerBrain brain;
        private Teacher teacher;
        private Transform villager;
        private float height;
        private float tall;
        private Vector2 shift;
        private float side = 1;
        private Canvas canvas;
        private TMP_Text title;
        private TMP_Text reason;
        private GameObject card;
        private HieroglyphRenderer hieroglyph;
        private TMP_Text cardText;
        private float changedAt = float.NegativeInfinity;

        /// <summary>Sits on top of this panel.</summary>
        public SpeechBubble Bubble { get; set; }
        /// <summary>The middle of the panel's lower edge, in the world.</summary>
        public Vector3 Anchor => AboveHead + world.View.transform.rotation * shift;
        private Vector3 AboveHead => villager.position + Vector3.up * height;
        /// <summary>What this villager thinks the player knows.</summary>
        public PlayerKnowledgePanel Player { get; private set; }
        /// <summary>The height in metres of this panel and the blue one on top of it, or 0 while they are hidden.</summary>
        public float VisibleHeight => MindHeight + (IsTeaching ? 0 : Player.VisibleHeight);
        private float MindHeight => IsVisible ? ((RectTransform)canvas.transform).sizeDelta.y * Unit : 0;
        public bool IsVisible => canvas.gameObject.activeSelf;
        public string Title => title.text;
        /// <summary>Why the place helped a meaning, or an empty text.</summary>
        public string Reason => reason.gameObject.activeSelf ? reason.text : "";

        /// <param name="height">How far above the villager's position the panel's lower edge floats, in metres.</param>
        public static MindOverlay Create(AIWorld world, VillagerBrain brain, Teacher teacher, Transform villager,
            float height)
        {
            var overlay = new GameObject($"{brain.Profile.Name}'s mind").AddComponent<MindOverlay>();
            // Not a child of the villager: the model is scaled and turns around.
            overlay.transform.SetParent(world.transform, false);
            overlay.world = world;
            overlay.brain = brain;
            overlay.teacher = teacher;
            overlay.villager = villager;
            overlay.height = height;
            overlay.Build();
            brain.Changed += overlay.Follow;
            teacher.Changed += overlay.Follow;
            overlay.Follow(brain.Now);
            return overlay;
        }

        /// <summary>For the check: where the panel and the words on it end on the screen, from 0 to 1. 0 for somebody who is out of the picture or silent.</summary>
        internal float TopOnScreen
        {
            get
            {
                var view = world.View;
                var body = view.WorldToViewportPoint(villager.position);
                float top = Extent().top;
                return top <= 0 || body.x < 0 || body.x > 1 || body.y < 0 || body.y > 1 ? 0 : view.WorldToViewportPoint(Anchor + view.transform.up * top).y;
            }
        }

        /// <summary>The bar value on screen right now, for the Play mode check.</summary>
        public double Shown(string concept) => shown.TryGetValue(concept, out double value) ? value : 0;

        private void Build()
        {
            int count = Mathf.Min(world.Tuning.Presentation.TopBeliefs, world.Concepts.Count);
            tall = HeaderHeight + count * RowHeight + 8;
            canvas = UIKit.WorldCanvas("Panel", transform, new Vector2(Width, tall), MetresPerPixel);

            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Background", canvas.transform)), UIKit.Night);
            UIKit.Fill(FromTop(UIKit.Box("Edge", canvas.transform, 0, -4, Width, 4)), UIKit.Gold);
            title = UIKit.Text(FromTop(UIKit.Box("State", canvas.transform, 14, -HeaderHeight, Width - 28,
                HeaderHeight - 6)), 25, UIKit.Paper, TextAlignmentOptions.MidlineLeft);
            title.enableAutoSizing = true;
            title.fontSizeMin = 14;
            title.fontSizeMax = 25;

            reason = UIKit.Text(FromTop(UIKit.Box("Reason", canvas.transform, 14, -HeaderHeight - ReasonHeight + 4, Width - 28,
                ReasonHeight - 6)), 19, UIKit.Gold, TextAlignmentOptions.MidlineLeft);
            reason.font = UIKit.Letters;
            reason.enableAutoSizing = true;
            reason.fontSizeMin = 11;
            reason.fontSizeMax = 19;

            for (int i = 0; i < count; i++)
                rows.Add(new BeliefRow(canvas.transform, 8 + (count - 1 - i) * RowHeight, Width - 28, RowHeight - 8));

            var paper = UIKit.Box("Hieroglyph card", canvas.transform, Width + 8, 0, CardWidth, tall);
            UIKit.Fill(paper, UIKit.Paper);
            card = paper.gameObject;
            hieroglyph = UIKit.Box("Hieroglyph", paper, 25, 52, CardWidth - 50, tall - 62).gameObject
                .AddComponent<HieroglyphRenderer>();
            hieroglyph.color = UIKit.Ink;
            hieroglyph.raycastTarget = false;
            cardText = UIKit.Text(UIKit.Box("Word", paper, 4, 4, CardWidth - 8, 46), 20, UIKit.Ink,
                TextAlignmentOptions.Center);
            cardText.font = UIKit.Letters;
            Player = PlayerKnowledgePanel.Create(world, teacher, transform, Width, MetresPerPixel);
        }

        /// <summary>Keeps a box at the panel's top edge when the panel shrinks.</summary>
        private static RectTransform FromTop(RectTransform rect)
        {
            rect.anchorMin = rect.anchorMax = Vector2.up;
            return rect;
        }

        /// <summary>There are none before the first sign, nor while this villager teaches the player.</summary>
        private bool HasBars => brain.Now.Beliefs.Count > 0 && !IsTeaching;
        private bool IsTeaching => teacher.Now.State != LessonState.Idle;

        private void Follow(LessonSnapshot lesson) => Follow(brain.Now);

        private void Follow(MindSnapshot now)
        {
            from.Clear();
            foreach (var value in shown)
                from[value.Key] = value.Value;
            changedAt = Time.time;
            bool hasReason = HasBars && now.Place != null && now.PlaceBoost > 1.05;
            reason.gameObject.SetActive(hasReason);
            if (hasReason)
                reason.text = $"Place: {world.Places.First(place => place.Id == now.Place).English} \u2192 "
                    + $"{world.Concept(now.Beliefs[0].Concept).English} \u2191" + (world.Experience.IsPretrained(brain) ? "  (pre-trained)" : "");
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(Width,
                HasBars ? tall + (hasReason ? ReasonHeight : 0) : HeaderHeight);

            string mood = now.State switch
            {
                MindState.Listening => "listening",
                MindState.Thinking => "thinking...",
                MindState.Guessing or MindState.AwaitingConfirm => now.IsConfident ? "I know this!" : "?",
                MindState.Understood => "understood",
                MindState.Confused => "confused",
                MindState.Teaching => "teaching",
                MindState.Watching => "watching",
                MindState.Learned => "learned it",
                _ => ""
            };
            mood = teacher.Now.State switch
            {
                LessonState.Idle => mood,
                LessonState.Correct => "proud of you",
                LessonState.Revealed => "explaining",
                _ => $"teaching you  {teacher.Now.Try}/{world.Tuning.Teaching.MaxTries}"
            };
            title.text = mood.Length == 0 ? $"<b>{brain.Profile.Name}</b>" : $"<b>{brain.Profile.Name}</b>   {mood}";
            title.color = now.State is MindState.Understood or MindState.Learned || now.IsConfident ? UIKit.Gold : UIKit.Paper;

            bool showsVariant = now.State == MindState.Learned && world.Spreading.IsVariant(now.GlyphId);
            card.SetActive(showsVariant || now.State is MindState.Understood or MindState.Teaching or MindState.Learned);
            if (showsVariant)
            {
                hieroglyph.Show(
                    HieroglyphRenderer.Centred(GlyphTemplateFile.FitToBox(world.DisplayDrawing(now.GlyphId))), 7);
                cardText.text = "<b>changed sign</b>\n" + world.Concept(now.Guess).English;
            }
            else if (card.activeSelf)
            {
                var concept = world.Concept(now.Guess);
                hieroglyph.Show(concept.Hieroglyph, 7);
                cardText.text = $"<b>{concept.ArabicTransliteration}</b>\n<i>{concept.Egyptian}</i>  {concept.Gardiner}";
                if (now.State is MindState.Teaching or MindState.Learned)
                {
                    hieroglyph.Show(HieroglyphRenderer.Centred(GlyphTemplateFile.FitToBox(world.DisplayDrawing(now.GlyphId))), 7);
                    cardText.text = $"<b>{concept.English}</b>\n{now.Beliefs.First(belief => belief.Concept == now.Guess).Probability:P0}";
                }
            }
        }

        private void LateUpdate()
        {
            Animate();
            var now = brain.Now;
            // The player has to see what they can click, so the others keep their thoughts to themselves in a lesson.
            bool allowed = villager && (IsTeaching || !world.Pad.InLesson) && !world.Story.HidesMinds;
            bool visible = allowed && world.ShowMinds && (now.State != MindState.Idle || now.Beliefs.Count > 0);
            canvas.gameObject.SetActive(visible);
            canvas.transform.localScale = Vector3.one * Unit;
            shift = Vector2.Lerp(shift, KeptOnScreen(WantedShift()), 1 - Mathf.Exp(-10 * Time.deltaTime));
            if (visible)
                UIKit.FaceCamera(canvas, world.View, Anchor);
            if (IsTeaching)
                Player.Place(allowed && world.ShowPlayerModels, BelowFeet(), 0);
            else
                Player.Place(allowed && world.ShowPlayerModels, Anchor, MindHeight);
        }

        /// <summary>In a lesson the blue panel hangs under the villager, where it covers nothing the player can click.</summary>
        private Vector3 BelowFeet()
        {
            const float margin = 0.12f;
            const float gap = 0.4f;
            var view = world.View;
            Vector2 feet = view.transform.InverseTransformPoint(villager.position);
            var place = feet + Vector2.down * (gap + Player.VisibleHeight);
            if (view.orthographic)
            {
                var size = new Vector2(view.orthographicSize * view.aspect, view.orthographicSize);
                float half = Width / 2 * Unit;
                place.x = Mathf.Clamp(place.x, PadEdge(size.x) + margin + half, size.x - margin - half);
                // An upright screen has the pad at the bottom.
                place.y = Mathf.Max(place.y, margin - size.y + 2 * size.y * world.Pad.FreeAbove);
            }
            return villager.position + view.transform.rotation * (Vector3)(place - feet);
        }

        /// <summary>
        /// The pad covers the left of the screen, and the villager in the conversation must not hide behind it. For
        /// everyone else this is the edge of the screen.
        /// </summary>
        private float PadEdge(float halfWidth) => world.Pad.Villager && world.Pad.Villager.Overlay == this
            ? Mathf.Lerp(-halfWidth, halfWidth, world.Pad.FreeFrom) : -halfWidth;

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        /// <summary>Two villagers who stand together would cover each other's panels, so each moves half the way.</summary>
        private float WantedShift()
        {
            const float gap = 0.15f;
            var view = world.View.transform;
            var mine = Extent();
            float move = 0;
            foreach (var other in All)
            {
                if (other == this || !other.villager || !villager)
                    continue;
                var theirs = other.Extent();
                var between = other.AboveHead - AboveHead;
                float x = Vector3.Dot(between, view.right);
                float y = Vector3.Dot(between, view.up);
                if (mine.top <= 0 || theirs.top <= 0 || y > mine.top || -y > theirs.top)
                    continue;
                bool onTheLeft = x > 0 || x == 0 && All.IndexOf(this) < All.IndexOf(other);
                float overlap = gap + (onTheLeft ? mine.right + theirs.left - x : theirs.right + mine.left + x);
                if (overlap > 0)
                    move += onTheLeft ? -overlap / 2 : overlap / 2;
            }
            return move;
        }

        /// <summary>
        /// Moves the panel, its card and the bubble until all of it is on the screen. Without room above the villager
        /// they go beside the villager, not in front. They let go when the villager leaves the screen, so panels
        /// never stick to its edge.
        /// </summary>
        private Vector2 KeptOnScreen(float sideways)
        {
            const float margin = 0.12f;
            const float letGo = 3;
            const float bodyWidth = 0.55f;
            var view = world.View;
            if (!view.orthographic || !villager)
                return new Vector2(sideways, 0);
            var size = new Vector2(view.orthographicSize * view.aspect, view.orthographicSize);
            Vector2 body = view.transform.InverseTransformPoint(villager.position);
            Vector2 place = view.transform.InverseTransformPoint(AboveHead);
            var (left, right, top) = Extent();
            float beyondX = letGo * Mathf.Max(0, Mathf.Abs(body.x) - size.x);
            float beyondY = letGo * Mathf.Max(0, body.y - size.y);
            // The counter of the shared words is at the top of the screen, and in the story the goal under it.
            float counter = world.Story.IsRunning && world.Story.Rising ? 2 * (1 - world.Story.RoomBelowTheGoal)
                : !Portrait.IsOn ? 0.14f : world.Pad.IsOpen ? 2 * Portrait.LessonReserve / Portrait.Room.y : 2 * (1 - world.Story.RoomBelowTheGoal);
            float y = Mathf.Min(place.y, size.y * (1 - counter) - top + beyondY);
            if (world.Pad.FreeAbove > 0)
                y = Mathf.Max(y, size.y * (2 * world.Pad.FreeAbove - 1) + margin - letGo * Mathf.Max(0, -body.y - size.y));
            float edge = PadEdge(size.x);

            float x = place.x + sideways;
            // Away from a neighbour, otherwise to the side with more room.
            if (sideways != 0)
                side = Mathf.Sign(sideways);
            else if (y == place.y)
                side = body.x > (edge + size.x) / 2 ? -1 : 1;
            float beside = side < 0 ? Mathf.Min(x, body.x - bodyWidth - right) : Mathf.Max(x, body.x + bodyWidth + left);
            x = Mathf.Lerp(x, beside, (place.y - y) / 0.3f);
            x = Mathf.Clamp(x, left + margin + edge - beyondX, size.x - margin - right + beyondX);
            return new Vector2(x, y) - place;
        }

        /// <summary>How far the panel, its card and the bubble reach from the middle of the lower edge, in metres.</summary>
        private (float left, float right, float top) Extent()
        {
            bool speaks = Bubble && Bubble.IsVisible;
            float side = Mathf.Max(IsVisible || Player.IsVisible && !IsTeaching ? Width / 2 * Unit : 0, speaks ? Bubble.Size.x / 2 : 0);
            float right = IsVisible && card.activeSelf ? (Width / 2 + 8 + CardWidth) * Unit : side;
            return (side, Mathf.Max(side, right), VisibleHeight + (speaks ? Bubble.Size.y : 0));
        }

        private void Animate()
        {
            var beliefs = brain.Now.Beliefs;
            var style = world.Tuning.Presentation;
            float progress = Mathf.SmoothStep(0, 1, (Time.time - changedAt) / style.BarSeconds);
            if (beliefs.Count == 0)
                shown.Clear();
            foreach (var belief in beliefs)
            {
                from.TryGetValue(belief.Concept, out double start);
                shown[belief.Concept] = start + (belief.Probability - start) * progress;
            }

            for (int i = 0; i < rows.Count; i++)
            {
                if (i >= beliefs.Count || !HasBars)
                {
                    rows[i].Hide();
                    continue;
                }
                double value = shown[beliefs[i].Concept];
                rows[i].Show(world.Concept(beliefs[i].Concept).English, (float)value,
                    Color.Lerp(value >= style.GoldFrom ? UIKit.Gold : value >= style.AmberFrom ? UIKit.Amber : UIKit.Grey,
                        Color.white, Mathf.Sin(progress * Mathf.PI) * 0.35f));
            }
        }

        private void OnDestroy()
        {
            if (brain != null)
                brain.Changed -= Follow;
            if (teacher != null)
                teacher.Changed -= Follow;
        }
    }
}
