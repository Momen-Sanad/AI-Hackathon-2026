using System.Linq;
using TMPro;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// What a villager says: the Arabic line with an English subtitle. It floats on top of the mind panel, or in
    /// its place when the panel is hidden. Text only, there is no sound.
    /// </summary>
    [DefaultExecutionOrder(10)]
    internal sealed class SpeechBubble : MonoBehaviour
    {
        private const float MetresPerPixel = 0.0085f;
        private const float Width = 400;
        private const float Padding = 12;
        private const float Gap = 18;

        private AIWorld world;
        private MindOverlay overlay;
        private Canvas canvas;
        private RectTransform arabicBox;
        private RectTransform englishBox;
        private TMP_Text arabic;
        private TMP_Text english;
        private float hideAt;

        /// <summary>Metres on screen, with the gap below it.</summary>
        public Vector2 Size => (((RectTransform)canvas.transform).sizeDelta + Vector2.up * Gap) * MetresPerPixel;
        public bool IsVisible => canvas.gameObject.activeSelf;
        /// <summary>The line on screen, or the last one.</summary>
        public SpokenLine Line { get; private set; }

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

            arabicBox = UIKit.Box("Arabic", canvas.transform, Padding, 0, Width - 2 * Padding, 0);
            arabic = UIKit.Text(arabicBox, 37, UIKit.Ink, TextAlignmentOptions.Center);
            // The font leaves a lot of room for vowel marks, which are never shown.
            arabic.lineSpacing = -30;
            arabic.richText = false;
            if (world.ArabicFont)
                arabic.font = world.ArabicFont;
            englishBox = UIKit.Box("English", canvas.transform, Padding, Padding, Width - 2 * Padding, 0);
            english = UIKit.Text(englishBox, 21, UIKit.Ink, TextAlignmentOptions.Center);
            english.textWrappingMode = TextWrappingModes.Normal;
            english.richText = false;
            canvas.gameObject.SetActive(false);
        }

        public void Say(SpokenLine line)
        {
            Line = line;
            float width = Width - 2 * Padding;
            canvas.gameObject.SetActive(true);

            // Without the Arabic font every letter would be an empty box, so show the subtitle alone.
            arabic.text = !world.ArabicFont ? "" : string.Join("\n",
                ArabicText.ToVisualLines(line.Arabic, width, text => arabic.GetPreferredValues(text).x));
            english.text = line.English;
            float englishHeight = english.GetPreferredValues(line.English, width, 0).y;
            float arabicHeight = arabic.text.Length == 0 ? 0 : arabic.GetPreferredValues(arabic.text).y;
            englishBox.sizeDelta = new Vector2(width, englishHeight);
            arabicBox.anchoredPosition = new Vector2(Padding, Padding + englishHeight);
            arabicBox.sizeDelta = new Vector2(width, arabicHeight);
            ((RectTransform)canvas.transform).sizeDelta =
                new Vector2(Width, englishHeight + arabicHeight + 1.5f * Padding);
            hideAt = Time.time + world.Tuning.Speech.BubbleSeconds;
            Place();
        }

        public void Hide() => canvas.gameObject.SetActive(false);

        private void LateUpdate()
        {
            if (Time.time >= hideAt)
                Hide();
            else if (IsVisible)
                Place();
        }

        private void Place() =>
            UIKit.FaceCamera(canvas, world.View, overlay.Anchor, overlay.VisibleHeight + Gap * MetresPerPixel);

        /// <summary>For the Play mode check: letters the font could not draw.</summary>
        public string MissingLetters() => string.Concat(arabic.text.Where(letter =>
            letter != '\n' && !arabic.font.HasCharacter(letter, searchFallbacks: false, tryAddCharacter: true)));
    }
}
