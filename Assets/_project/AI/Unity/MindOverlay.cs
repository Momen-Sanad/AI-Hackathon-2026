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

        private readonly List<(GameObject row, TMP_Text name, Image bar, TMP_Text percent)> rows = new();
        private readonly Dictionary<string, double> from = new();
        private readonly Dictionary<string, double> shown = new();
        private AIWorld world;
        private VillagerBrain brain;
        private Transform villager;
        private float height;
        private float tall;
        private Canvas canvas;
        private TMP_Text title;
        private GameObject card;
        private HieroglyphRenderer hieroglyph;
        private TMP_Text cardText;
        private float changedAt = float.NegativeInfinity;

        /// <summary>The middle of the panel's lower edge, in the world.</summary>
        public Vector3 Anchor => villager.position + Vector3.up * height;
        /// <summary>The panel's height in metres, or 0 while it is hidden.</summary>
        public float VisibleHeight => IsVisible ? ((RectTransform)canvas.transform).sizeDelta.y * MetresPerPixel : 0;
        public bool IsVisible => canvas.gameObject.activeSelf;
        public string Title => title.text;

        /// <param name="height">How far above the villager's position the panel's lower edge floats, in metres.</param>
        public static MindOverlay Create(AIWorld world, VillagerBrain brain, Transform villager, float height)
        {
            var overlay = new GameObject($"{brain.Profile.Name}'s mind").AddComponent<MindOverlay>();
            // Not a child of the villager: the model is scaled and turns around.
            overlay.transform.SetParent(world.transform, false);
            overlay.world = world;
            overlay.brain = brain;
            overlay.villager = villager;
            overlay.height = height;
            overlay.Build();
            brain.Changed += overlay.Follow;
            overlay.Follow(brain.Now);
            return overlay;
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

            for (int i = 0; i < count; i++)
            {
                var row = UIKit.Box("Belief", canvas.transform, 14, 8 + (count - 1 - i) * RowHeight, Width - 28, RowHeight - 8);
                var name = UIKit.Text(UIKit.Box("Meaning", row, 0, 0, 92, RowHeight - 8), 24, UIKit.Paper,
                    TextAlignmentOptions.MidlineLeft);
                var track = UIKit.Box("Track", row, 96, 6, 138, RowHeight - 20);
                UIKit.Fill(track, new Color(0, 0, 0, 0.45f));
                var bar = UIKit.Fill(UIKit.Stretch(UIKit.Rect("Bar", track)), UIKit.Grey);
                var percent = UIKit.Text(UIKit.Box("Percent", row, 240, 0, 62, RowHeight - 8), 24, UIKit.Paper,
                    TextAlignmentOptions.MidlineRight);
                rows.Add((row.gameObject, name, bar, percent));
            }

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
        }

        /// <summary>Keeps a box at the panel's top edge when the panel shrinks.</summary>
        private static RectTransform FromTop(RectTransform rect)
        {
            rect.anchorMin = rect.anchorMax = Vector2.up;
            return rect;
        }

        private void Follow(MindSnapshot now)
        {
            from.Clear();
            foreach (var value in shown)
                from[value.Key] = value.Value;
            changedAt = Time.time;
            // Before the first sign there are no bars to show.
            ((RectTransform)canvas.transform).sizeDelta =
                new Vector2(Width, now.Beliefs.Count == 0 ? HeaderHeight : tall);

            string mood = now.State switch
            {
                MindState.Listening => "listening",
                MindState.Thinking => "thinking...",
                MindState.Guessing or MindState.AwaitingConfirm => now.IsConfident ? "I know this!" : "?",
                MindState.Understood => "understood",
                MindState.Confused => "confused",
                _ => ""
            };
            title.text = mood.Length == 0 ? $"<b>{brain.Profile.Name}</b>" : $"<b>{brain.Profile.Name}</b>   {mood}";
            title.color = now.State == MindState.Understood || now.IsConfident ? UIKit.Gold : UIKit.Paper;

            card.SetActive(now.State == MindState.Understood);
            if (now.State == MindState.Understood)
            {
                var concept = world.Concept(now.Guess);
                hieroglyph.Show(concept.Hieroglyph, 7);
                cardText.text = $"<b>{concept.ArabicTransliteration}</b>\n<i>{concept.Egyptian}</i>  {concept.Gardiner}";
            }
        }

        private void LateUpdate()
        {
            Animate();
            var now = brain.Now;
            bool visible = villager && world.ShowMinds && (now.State != MindState.Idle || now.Beliefs.Count > 0);
            canvas.gameObject.SetActive(visible);
            if (visible)
                UIKit.FaceCamera(canvas, world.View, Anchor);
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
                bool used = i < beliefs.Count;
                rows[i].row.SetActive(used);
                if (!used)
                    continue;
                double value = shown[beliefs[i].Concept];
                rows[i].name.text = world.Concept(beliefs[i].Concept).English;
                rows[i].percent.text = $"{Mathf.RoundToInt((float)value * 100)}%";
                rows[i].bar.rectTransform.anchorMax = new Vector2((float)value, 1);
                rows[i].bar.color = value >= style.GoldFrom ? UIKit.Gold
                    : value >= style.AmberFrom ? UIKit.Amber : UIKit.Grey;
            }
        }

        private void OnDestroy()
        {
            if (brain != null)
                brain.Changed -= Follow;
        }
    }
}
