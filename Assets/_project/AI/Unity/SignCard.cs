using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using DG.Tweening;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>The papyrus on which a villager draws a sign for the player, stroke by stroke.</summary>
    internal sealed class SignCard : MonoBehaviour
    {
        private const float CaptionHeight = 56;
        /// <summary>Room for the ancient word, the Arabic one and the sign's number.</summary>
        private const float WordHeight = 112;
        private const float LineThickness = 13;
        /// <summary>A dot has no length, but it takes a moment to draw too.</summary>
        private const double DotLength = 15;

        private HieroglyphRenderer ink;
        private GameObject pair;
        private HieroglyphRenderer own;
        private HieroglyphRenderer real;
        private TMP_Text caption;
        private GameObject word;
        private RectTransform aloneTag;
        private RectTransform words;
        private RectTransform divider;
        private readonly RectTransform[] labels = new RectTransform[2], signs = new RectTransform[2], tags = new RectTransform[2];
        private TMP_Text ancient;
        private TMP_Text arabic;
        private TMP_Text number;
        private RectTransform paper;
        private IReadOnlyList<IReadOnlyList<Point>> drawing;
        private float startedAt;
        private float seconds;
        private CanvasGroup appearance;
        private Tween reveal;

        public bool IsVisible => gameObject.activeSelf;
        public string Caption => word.activeSelf ? $"{ancient.text} {number.text}" : caption.text;
        /// <summary>True while the player's sign stands beside the Egyptian one.</summary>
        public bool IsPair => IsVisible && pair.activeSelf;
        /// <summary>The sign's size, as a share of the card.</summary>
        public float Size { get; private set; }

        public static SignCard Create(RectTransform parent)
        {
            var rect = UIKit.Stretch(UIKit.Rect("Sign card", parent), 3);
            UIKit.Fill(rect, UIKit.Paper, blocksClicks: true);
            var card = rect.gameObject.AddComponent<SignCard>();
            var paper = UIKit.Stretch(UIKit.Rect("Sign", rect));
            card.paper = paper;
            paper.offsetMin = new Vector2(0, CaptionHeight);
            card.appearance = rect.gameObject.AddComponent<CanvasGroup>();
            card.ink = paper.gameObject.AddComponent<HieroglyphRenderer>();
            card.ink.color = UIKit.Ink;
            card.ink.raycastTarget = false;
            card.caption = UIKit.Text(UIKit.Box("Word", rect, 0, 8, parent.sizeDelta.x - 6, CaptionHeight), 26,
                UIKit.Ink, TextAlignmentOptions.Center);
            card.caption.font = UIKit.Letters;
            float wide = parent.sizeDelta.x - 6;
            var words = card.words = UIKit.Box("Words", rect, 0, 4, wide, WordHeight);
            card.word = words.gameObject;
            card.ancient = UIKit.Text(UIKit.Box("Egyptian word", words, 0, 58, wide, 50), 42, UIKit.Ink, TextAlignmentOptions.Center);
            card.ancient.font = UIKit.Letters;
            card.arabic = UIKit.Text(UIKit.Box("Arabic word", words, 0, 24, wide, 36), 25, UIKit.TeachBlue, TextAlignmentOptions.Center);
            card.number = UIKit.Text(UIKit.Box("Sign number", words, 0, 2, wide, 22), 16, UIKit.Ink, TextAlignmentOptions.Center);
            card.aloneTag = TruthTag.Create(words, wide - TruthTag.Width - 6, 6, Truth.Attested);
            card.BuildPair(rect, parent.sizeDelta - Vector2.one * 6);
            card.Hide();
            return card;
        }

        private void BuildPair(RectTransform rect, Vector2 size)
        {
            var box = UIKit.Stretch(UIKit.Rect("Pair", rect));
            pair = box.gameObject;
            float half = size.x / 2;
            float under = AIWorld.Instance.Tuning.Features.TruthLabels ? TruthTag.Height + 6 : 0;
            HieroglyphRenderer Side(int side, StoryText label, float x, Color color, Truth truth)
            {
                labels[side] = UIKit.Box(label.English, box, x, size.y - 62, half, 50);
                TwoLanguages.Create(labels[side], 20, color).Show(label);
                signs[side] = UIKit.Box("Sign", box, x + 24, WordHeight + 8 + under, half - 48, size.y - 62 - WordHeight - 12 - under);
                var sign = signs[side].gameObject.AddComponent<HieroglyphRenderer>();
                sign.color = color;
                sign.raycastTarget = false;
                tags[side] = TruthTag.Create(box, x + (half - TruthTag.Width) / 2, WordHeight + 6, truth);
                return sign;
            }
            own = Side(0, PlayerDictionary.OwnTitle, 0, UIKit.TeachBlue, Truth.Imagined);
            real = Side(1, PlayerDictionary.RealTitle, half, UIKit.Ink, Truth.Attested);
            divider = UIKit.Box("Line", box, half - 1, WordHeight + 8, 2, size.y - WordHeight - 34);
            UIKit.Fill(divider, UIKit.Gold);
        }

        /// <summary>Lays the card out again for a paper of another size. A screen that is not upright gets it as it was built.</summary>
        public void Arrange(Vector2 size)
        {
            float wide = size.x, half = size.x / 2;
            Portrait.Place(caption.rectTransform, 0, 8, wide, CaptionHeight);
            Portrait.Place(words, 0, 4, wide, WordHeight);
            Portrait.Place(ancient.rectTransform, 0, 58, wide, 50);
            Portrait.Place(arabic.rectTransform, 0, 24, wide, 36);
            Portrait.Place(number.rectTransform, 0, 2, wide, 22);
            // Each half of an upright paper is narrower than a truth label.
            float under = 0;
            for (int side = 0; side < 2; side++)
            {
                if (!tags[side])
                    continue;
                float scale = Portrait.IsOn ? Mathf.Min(1, (half - 4) / tags[side].rect.width) : 1;
                var tag = tags[side].rect.size;
                Portrait.Place(tags[side], side * half + (half - tag.x * scale) / 2, WordHeight + 6, tag.x, tag.y);
                tags[side].localScale = Vector3.one * scale;
                under = tag.y * scale + 6;
            }
            for (int side = 0; side < 2; side++)
            {
                Portrait.Place(labels[side], side * half, size.y - 62, half, 50);
                Portrait.Place(signs[side], side * half + 24, WordHeight + 8 + under, half - 48,
                    size.y - 62 - WordHeight - 12 - under);
            }
            Portrait.Place(divider, half - 1, WordHeight + 8, 2, size.y - WordHeight - 34);
            if (!aloneTag)
                return;
            // Upright it would cover the words, so it goes to the top, above the sign.
            float small = Portrait.IsOn ? 0.75f : 1;
            var label = aloneTag.rect.size;
            Portrait.Place(aloneTag, wide - label.x * small - 4, size.y - label.y * small - 8, label.x, label.y);
            aloneTag.localScale = Vector3.one * small;
        }

        /// <summary>The sign the player invented beside the real hieroglyph for the same word.</summary>
        /// <param name="ownSign">Null when the player never drew one. Then the Egyptian sign stands alone.</param>
        public void ShowWord(Concept concept, IReadOnlyList<IReadOnlyList<Point>> ownSign, float size)
        {
            Show(concept.Hieroglyph, size, 0, "");
            word.SetActive(true);
            paper.offsetMin = new Vector2(0, WordHeight);
            ancient.text = $"<b>{concept.Egyptian}</b>";
            number.text = concept.Gardiner;
            var font = AIWorld.Instance.ArabicFont;
            if (font)
                arabic.font = font;
            arabic.text = font ? ArabicText.ToVisual(concept.Arabic) : concept.ArabicTransliteration;
            if (aloneTag)
                aloneTag.gameObject.SetActive(ownSign == null);
            if (ownSign == null)
                return;
            ink.enabled = false;
            pair.SetActive(true);
            own.Show(HieroglyphRenderer.Centred(ownSign), 8);
            real.Show(HieroglyphRenderer.Centred(concept.Hieroglyph), 8);
        }

        /// <param name="sign">Strokes in a 100 by 100 box.</param>
        /// <param name="size">The share of the card the sign fills.</param>
        /// <param name="drawSeconds">How long it takes to draw. 0 shows it at once.</param>
        public void Show(IReadOnlyList<IReadOnlyList<Point>> sign, float size, float drawSeconds, string text)
        {
            gameObject.SetActive(true);
            pair.SetActive(false);
            word.SetActive(false);
            paper.offsetMin = new Vector2(0, CaptionHeight);
            ink.enabled = true;
            reveal?.Kill();
            appearance.alpha = drawSeconds <= 0 ? 0.35f : 1;
            if (drawSeconds <= 0)
                reveal = DOTween.To(() => appearance.alpha, value => appearance.alpha = value, 1, 0.22f)
                    .SetUpdate(true).SetLink(gameObject);
            drawing = HieroglyphRenderer.Centred(sign);
            Size = size;
            seconds = drawSeconds;
            startedAt = Time.time;
            caption.text = text;
            ink.rectTransform.localScale = Vector3.one * (0.92f * size);
            Update();
        }

        public void Hide()
        {
            reveal?.Kill();
            gameObject.SetActive(false);
        }

        private void OnDestroy() => reveal?.Kill();

        private void Update()
        {
            if (drawing == null)
                return;
            float done = seconds <= 0 ? 1 : Mathf.Clamp01((Time.time - startedAt) / seconds);
            ink.Show(done >= 1 ? drawing : Beginning(done), LineThickness);
            if (done >= 1)
                drawing = null;
        }

        /// <summary>The first part of the sign, as the pen would draw it.</summary>
        private List<IReadOnlyList<Point>> Beginning(double part)
        {
            static double Gap(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

            double left = part * drawing.Sum(stroke => DotLength + stroke.Zip(stroke.Skip(1), Gap).Sum());
            var begun = new List<IReadOnlyList<Point>>();
            foreach (var stroke in drawing)
            {
                if (left <= 0)
                    break;
                left -= DotLength;
                var line = new List<Point> { stroke[0] };
                for (int i = 1; i < stroke.Count && left > 0; i++)
                {
                    Point from = stroke[i - 1], to = stroke[i];
                    double gap = Gap(from, to);
                    double share = gap <= left ? 1 : left / gap;
                    line.Add(new Point(from.X + share * (to.X - from.X), from.Y + share * (to.Y - from.Y)));
                    left -= gap;
                }
                begun.Add(line);
            }
            return begun;
        }
    }
}
