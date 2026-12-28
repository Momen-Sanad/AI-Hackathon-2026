using System.Linq;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>A villager's words as a row of hieroglyphs above the head. Text only, there is no sound.</summary>
    internal sealed class GlyphBubble : MonoBehaviour
    {
        private const float MetresPerPixel = 0.0085f;
        private const float SignSize = 64;
        private const float Gap = 14;
        private const float Padding = 16;
        private const float FooterHeight = 32;
        /// <summary>The bubble closes when the player is further away than this, in metres.</summary>
        private const float EarShot = 7;

        private AIWorld world;
        private WorldText text;
        private Transform speaker;
        private float height;
        private Canvas canvas;
        private RectTransform signs;
        private TMP_Text footer;
        private float hideAt;
        private readonly HashSet<int> revealedSigns = new();

        public bool IsVisible => canvas.gameObject.activeSelf;
        /// <summary>What the player could read when the bubble was drawn last.</summary>
        public Reading Reading { get; private set; }

        /// <param name="height">How far above the speaker the bubble floats, in metres.</param>
        public static GlyphBubble Create(AIWorld world, WorldText text, Transform speaker, float height)
        {
            var bubble = new GameObject($"{text.Name}'s signs").AddComponent<GlyphBubble>();
            bubble.transform.SetParent(world.transform, false);
            bubble.world = world;
            bubble.text = text;
            bubble.speaker = speaker;
            bubble.height = height;
            bubble.Build();
            world.KnowledgeChanged += bubble.Redraw;
            return bubble;
        }

        private void Build()
        {
            canvas = UIKit.WorldCanvas("Bubble", transform, new Vector2(100, 100), MetresPerPixel);
            var tail = UIKit.Rect("Tail", canvas.transform);
            tail.anchorMin = tail.anchorMax = new Vector2(0.5f, 0);
            tail.sizeDelta = new Vector2(18, 18);
            tail.localRotation = Quaternion.Euler(0, 0, 45);
            UIKit.Fill(tail, UIKit.Paper);
            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Background", canvas.transform)), UIKit.Paper);
            signs = UIKit.Stretch(UIKit.Rect("Signs", canvas.transform));
            var box = UIKit.Rect("Understood", canvas.transform);
            box.anchorMin = Vector2.zero;
            box.anchorMax = Vector2.right;
            box.offsetMin = new Vector2(0, 5);
            box.offsetMax = new Vector2(0, FooterHeight);
            footer = UIKit.Text(box, 19, UIKit.Ink, TextAlignmentOptions.Center);
            canvas.gameObject.SetActive(false);
        }

        public void Show()
        {
            canvas.gameObject.SetActive(true);
            hideAt = Time.time + world.Tuning.Speech.GlyphSeconds;
            Redraw();
            Place();
        }

        public void Hide() => canvas.gameObject.SetActive(false);

        private void Redraw()
        {
            if (!IsVisible)
                return;
            Reading = world.Vocabulary.Read(text);
            GlyphCell.Clear(signs);
            var row = Reading.Lines[0];
            // Without a word to show, the signs need no room under them.
            float word = row.Any(sign => sign.IsKnown) ? GlyphCell.WordShare * SignSize : 0;
            float lower = FooterHeight + 6 + word - GlyphCell.WordShare * SignSize;
            bool newlyReadable = false;
            for (int i = 0; i < row.Count; i++)
            {
                bool reveal = row[i].IsKnown && revealedSigns.Add(i);
                if (!row[i].IsKnown) revealedSigns.Remove(i);
                newlyReadable |= reveal;
                GlyphCell.Add(signs, Padding + i * (SignSize + Gap), lower, SignSize, row[i], world.ArabicFont, reveal);
            }
            if (newlyReadable) world.PlayInscriptionSound();
            footer.text = Reading.Summary;
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(
                2 * Padding + row.Count * (SignSize + Gap) - Gap, FooterHeight + 6 + word + SignSize + Padding / 2);
        }

        private void LateUpdate()
        {
            // The pad needs the screen, and the things beside it have to stay clickable.
            if (!speaker || Time.time >= hideAt || world.Pad.IsOpen || HasLeft())
                Hide();
            else if (IsVisible)
                Place();
        }

        private bool HasLeft() => world.Player && Vector3.Distance(world.Player.position, speaker.position) > EarShot;

        /// <summary>Above the head, or as close to it as the screen allows.</summary>
        private void Place()
        {
            const float margin = 0.15f;
            var view = world.View;
            var place = speaker.position + Vector3.up * height;
            float unit = MetresPerPixel * Portrait.WorldScale(view);
            // A long row of signs is not wider than an upright screen.
            if (Portrait.IsOn)
                unit = Mathf.Min(unit, 2 * (view.orthographicSize * view.aspect - margin) / ((RectTransform)canvas.transform).sizeDelta.x);
            canvas.transform.localScale = Vector3.one * unit;
            if (view.orthographic)
            {
                var size = ((RectTransform)canvas.transform).sizeDelta * unit;
                var half = new Vector2(view.orthographicSize * view.aspect, view.orthographicSize);
                Vector2 at = view.transform.InverseTransformPoint(place);
                float side = half.x - margin - size.x / 2;
                var kept = new Vector2(Mathf.Clamp(at.x, -side, side),
                    Mathf.Clamp(at.y, margin - half.y, half.y - margin - size.y));
                place += view.transform.rotation * (Vector3)(kept - at);
            }
            UIKit.FaceCamera(canvas, view, place);
        }

        private void OnDestroy()
        {
            if (world)
                world.KnowledgeChanged -= Redraw;
        }
    }
}
