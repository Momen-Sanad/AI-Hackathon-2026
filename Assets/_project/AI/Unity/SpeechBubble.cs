using System.Linq;
using TMPro;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// What a villager says. The Egyptian word and its hieroglyph come first, and the translation stands under them as
    /// in a film, in Arabic and smaller in English. It floats on top of the mind panel, or in its place when the panel
    /// is hidden. Text only, there is no sound.
    /// </summary>
    [DefaultExecutionOrder(10)]
    internal sealed class SpeechBubble : MonoBehaviour
    {
        private const float MetresPerPixel = 0.0085f;
        private const float Width = 400;
        private const float Padding = 12;
        private const float Gap = 18;
        private const float WordHeight = 78;

        private AIWorld world;
        private MindOverlay overlay;
        private Canvas canvas;
        private RectTransform wordBox;
        private HieroglyphRenderer hieroglyph;
        private TMP_Text word;
        private RectTransform arabicBox;
        private RectTransform englishBox;
        private TMP_Text arabic;
        private TMP_Text english;
        private float hideAt;
        // The village behind it stays in sight: upright a bubble takes at most this part of the width.
        private const float WidestUpright = 0.55f;
        private float Unit => !Portrait.IsOn ? MetresPerPixel : Mathf.Min(MetresPerPixel * Portrait.WorldScale(world.View),
            WidestUpright * 2 * world.View.orthographicSize * world.View.aspect / Width);
        private Concept shownAbout;

        /// <summary>Metres on screen, with the gap below it.</summary>
        public Vector2 Size => (((RectTransform)canvas.transform).sizeDelta + Vector2.up * Gap) * Unit;
        public bool IsVisible => canvas.gameObject.activeSelf;
        /// <summary>The line on screen, or the last one.</summary>
        public SpokenLine Line { get; private set; }
        /// <summary>The Egyptian word on screen, or an empty text for a line about no word.</summary>
        public string Word => wordBox.gameObject.activeSelf ? word.text : "";

        public static SpeechBubble Create(AIWorld world, MindOverlay overlay, string owner)
        {
            var bubble = new GameObject($"{owner}'s words").AddComponent<SpeechBubble>();
            bubble.transform.SetParent(world.transform, false);
            bubble.world = world;
            bubble.overlay = overlay;
            bubble.Build();
            overlay.Bubble = bubble;
            return bubble;
        }

        private void Build()
        {
            canvas = UIKit.WorldCanvas("Bubble", transform, new Vector2(Width, 100), MetresPerPixel);
            var tail = UIKit.Rect("Tail", canvas.transform);
            tail.anchorMin = tail.anchorMax = new Vector2(0.5f, 0);
            tail.sizeDelta = new Vector2(18, 18);
            tail.localRotation = Quaternion.Euler(0, 0, 45);
            UIKit.Fill(tail, UIKit.Paper);
            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Background", canvas.transform)), UIKit.Paper);

            wordBox = UIKit.Box("Egyptian", canvas.transform, Padding, 0, Width - 2 * Padding, WordHeight);
            hieroglyph = UIKit.Box("Hieroglyph", wordBox, 0, 4, WordHeight - 8, WordHeight - 8).gameObject
                .AddComponent<HieroglyphRenderer>();
            hieroglyph.color = UIKit.Ink;
            hieroglyph.raycastTarget = false;
            word = UIKit.Text(UIKit.Box("Word", wordBox, 0, 0, 100, WordHeight), 46, UIKit.Ink, TextAlignmentOptions.MidlineLeft);
            word.font = UIKit.Letters;
            word.fontStyle = FontStyles.Italic;
            word.richText = false;

            arabicBox = UIKit.Box("Arabic", canvas.transform, Padding, 0, Width - 2 * Padding, 0);
            arabic = UIKit.Text(arabicBox, 29, UIKit.Ink, TextAlignmentOptions.Center);
            // The font leaves a lot of room for vowel marks, which are never shown.
            arabic.lineSpacing = -30;
            arabic.richText = false;
            if (world.ArabicFont)
                arabic.font = world.ArabicFont;
            englishBox = UIKit.Box("English", canvas.transform, Padding, Padding, Width - 2 * Padding, 0);
            english = UIKit.Text(englishBox, 17, UIKit.Ink, TextAlignmentOptions.Center);
            english.textWrappingMode = TextWrappingModes.Normal;
            english.richText = false;
            canvas.gameObject.SetActive(false);
            Portrait.Layout(this, () =>
            {
                // The letters have another size on the other screen. The time that is left stays.
                if (!IsVisible)
                    return;
                float until = hideAt;
                Say(Line, shownAbout);
                hideAt = until;
            });
        }

        /// <param name="about">The word the line is about, or null.</param>
        public void Say(SpokenLine line, Concept about)
        {
            Line = line;
            shownAbout = about;
            float width = Width - 2 * Padding;
            canvas.gameObject.SetActive(true);
            arabic.fontSize = 29 * TextSize.Scale;
            // Upright 17 would be seven pixels of a phone.
            english.fontSize = (Portrait.IsOn ? 24 : 17) * TextSize.Scale;

            // Without the Arabic font every letter would be an empty box, so show the subtitle alone.
            arabic.text = !world.ArabicFont ? "" : string.Join("\n",
                ArabicText.ToVisualLines(line.Arabic, width, text => arabic.GetPreferredValues(text).x));
            english.text = line.English;
            float englishHeight = english.GetPreferredValues(line.English, width, 0).y;
            float arabicHeight = arabic.text.Length == 0 ? 0 : arabic.GetPreferredValues(arabic.text).y;
            englishBox.sizeDelta = new Vector2(width, englishHeight);
            arabicBox.anchoredPosition = new Vector2(Padding, Padding + englishHeight);
            arabicBox.sizeDelta = new Vector2(width, arabicHeight);
            wordBox.gameObject.SetActive(about != null);
            if (about != null)
                ShowWord(about, 1.5f * Padding + englishHeight + arabicHeight);
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(Width,
                englishHeight + arabicHeight + 1.5f * Padding + (about != null ? WordHeight : 0));
            hideAt = Time.time + world.Tuning.Speech.BubbleSeconds;
            Place();
        }

        /// <summary>The hieroglyph and the word side by side, in the middle of the bubble.</summary>
        private void ShowWord(Concept about, float y)
        {
            const float gap = 16;
            word.text = about.Egyptian;
            float wide = word.GetPreferredValues(about.Egyptian).x;
            float sign = WordHeight - 8;
            wordBox.sizeDelta = new Vector2(sign + gap + wide, WordHeight);
            wordBox.anchoredPosition = new Vector2((Width - wordBox.sizeDelta.x) / 2, y);
            word.rectTransform.anchoredPosition = new Vector2(sign + gap, 0);
            word.rectTransform.sizeDelta = new Vector2(wide, WordHeight);
            hieroglyph.Show(HieroglyphRenderer.Centred(about.Hieroglyph), 5);
        }

        public void Hide() => canvas.gameObject.SetActive(false);

        private void LateUpdate()
        {
            if (Time.time >= hideAt)
                Hide();
            else if (IsVisible)
                Place();
        }

        private void Place()
        {
            canvas.transform.localScale = Vector3.one * Unit;
            UIKit.FaceCamera(canvas, world.View, overlay.Anchor, overlay.VisibleHeight + Gap * Unit);
        }

        /// <summary>For the Play mode check: letters the font could not draw.</summary>
        public string MissingLetters() => string.Concat(arabic.text.Where(letter =>
            letter != '\n' && !arabic.font.HasCharacter(letter, searchFallbacks: false, tryAddCharacter: true)));
    }
}
