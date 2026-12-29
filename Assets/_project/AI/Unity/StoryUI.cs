using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>A text in English with smaller Arabic under it, in one box.</summary>
    internal sealed class TwoLanguages : MonoBehaviour
    {
        private TMP_Text english;
        private TMP_Text arabic;
        private float width, size, share, tall;
        // Upright, while the two have heights of their own. And whether they still have to be measured.
        private bool isSplit, mustSplit;
        // Whether the letters were last set for a phone held upright.
        private bool isUpright;

        public string English => english.text;

        /// <summary>The size of the normal letters. Upright, 11 units would be a few pixels, so it is 18 at least.</summary>
        private float Size => Portrait.IsOn ? Mathf.Max(18, size) : size;

        /// <summary>The width and the height that the two lines fill now.</summary>
        internal Vector2 Extent => new(width, tall);

        /// <param name="share">The part of the height that the English gets.</param>
        public static TwoLanguages Create(RectTransform box, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center, float share = 0.56f)
        {
            var text = box.gameObject.AddComponent<TwoLanguages>();
            var tall = box.sizeDelta;
            (text.width, text.tall) = (tall.x, tall.y);
            (text.size, text.share) = (size, share);
            text.english = Part(box, tall.y * (1 - share), tall.y * share, size, color, align);
            // The Arabic font has tall lines, so its box reaches a little further than it looks.
            float room = tall.y * (1 - share);
            text.arabic = Part(box, -0.14f * room, room * 1.28f, size * 0.9f, color, align);
            text.arabic.textWrappingMode = TextWrappingModes.NoWrap;
            if (AIWorld.Instance.ArabicFont)
                text.arabic.font = AIWorld.Instance.ArabicFont;
            text.Rescale();
            Portrait.Layout(text, () =>
            {
                if (text.isUpright != Portrait.IsOn)
                    text.Rescale();
            });
            TextSize.Changed += text.Rescale;
            return text;
        }

        private static TMP_Text Part(RectTransform box, float y, float height, float size, Color color, TextAlignmentOptions align)
        {
            var part = UIKit.Text(UIKit.Box("Line", box, 0, y, box.sizeDelta.x, height), size, color, align);
            part.textWrappingMode = TextWrappingModes.Normal;
            part.enableAutoSizing = true;
            part.fontSizeMax = size;
            part.fontSizeMin = Mathf.Max(11, size * 0.55f);
            return part;
        }

        private void OnDestroy() => TextSize.Changed -= Rescale;

        /// <summary>Large letters grow up to the edge of the box. They are never smaller than the normal ones.</summary>
        private void Rescale()
        {
            isUpright = Portrait.IsOn;
            // The lines are counted at the full size, so both begin there and shrink only if they must.
            english.fontSize = english.fontSizeMax = Size * TextSize.Scale;
            arabic.fontSize = arabic.fontSizeMax = 0.9f * Size * TextSize.Scale;
            english.fontSizeMin = isUpright ? Mathf.Min(english.fontSizeMax, 16) : Mathf.Max(11, size * 0.55f);
            arabic.fontSizeMin = isUpright ? Mathf.Min(arabic.fontSizeMax, 16) : Mathf.Max(11, size * 0.9f * 0.55f);
            if (last != null)
                Show(last);
        }

        /// <summary>The letters on the screen right now, for the check.</summary>
        internal float Shown => english.fontSize;

        /// <summary>Another height for the same box.</summary>
        public void Raise(float height)
        {
            tall = height;
            Halves();
            ((RectTransform)transform).sizeDelta = new Vector2(width, tall);
            Split();
        }

        private void LateUpdate()
        {
            if (mustSplit)
                Split();
        }

        /// <summary>The two boxes as the share says.</summary>
        private void Halves()
        {
            float room = tall * (1 - share);
            english.rectTransform.anchoredPosition = new Vector2(0, room);
            english.rectTransform.sizeDelta = new Vector2(width, tall * share);
            arabic.rectTransform.anchoredPosition = new Vector2(0, -0.14f * room);
            arabic.rectTransform.sizeDelta = new Vector2(width, room * 1.28f);
            isSplit = false;
        }

        /// <summary>
        /// Upright a long text takes many lines, and the two would run into each other. Then each gets its part of the height by
        /// what it needs, and both shrink if together they need more than there is.
        /// </summary>
        private void Split()
        {
            if (isSplit)
                Halves();
            mustSplit = false;
            if (!Portrait.IsOn || string.IsNullOrEmpty(english.text) || string.IsNullOrEmpty(arabic.text))
                return;
            // A text that was never shown has no font yet and cannot be measured.
            if (!english.isActiveAndEnabled || !arabic.isActiveAndEnabled)
            {
                mustSplit = true;
                return;
            }
            float first = english.GetPreferredValues(english.text, width, 0).y, second = arabic.GetPreferredValues(arabic.text).y;
            // A caption of one line in each language stays as it is.
            bool isLong = arabic.text.Contains('\n') || first > 1.6f * english.GetPreferredValues("A").y;
            if (!isLong || first <= tall * share && second <= tall * (1 - share) * 1.28f && first + second <= tall)
                return;
            float upper = first + second <= tall ? first + (tall - first - second) / 2 : tall * first / (first + second);
            english.rectTransform.anchoredPosition = new Vector2(0, tall - upper);
            english.rectTransform.sizeDelta = new Vector2(width, upper);
            arabic.rectTransform.anchoredPosition = Vector2.zero;
            arabic.rectTransform.sizeDelta = new Vector2(width, tall - upper);
            isSplit = true;
        }

        public void Tint(Color color) => english.color = arabic.color = color;

        /// <summary>Another width for the same text.</summary>
        public void Widen(float wide)
        {
            if (Mathf.Abs(wide - width) < 0.5f)
                return;
            width = wide;
            foreach (var part in new[] { english, arabic })
                part.rectTransform.sizeDelta = new Vector2(wide, part.rectTransform.sizeDelta.y);
            Show(last);
        }

        private StoryText last;

        public void Show(StoryText text, Color? color = null)
        {
            last = text;
            english.text = text?.English ?? "";
            // Without the Arabic font every letter would be an empty box.
            arabic.text = text == null || !AIWorld.Instance.ArabicFont ? "" : Shape(text.Arabic);
            if (color is { } tint)
                english.color = arabic.color = tint;
            Split();
        }

        private string Shape(string text)
        {
            // The width counts at the full normal size, also for large letters: they keep their lines and grow into the room that is
            // left. When there are too many lines, all of them shrink together.
            // TextMesh Pro measures at the largest size when it may shrink letters, not at the size they have now.
            float Wide(string line) => arabic.GetPreferredValues(line).x * 0.9f * Size / Mathf.Max(1, arabic.enableAutoSizing ? arabic.fontSizeMax : arabic.fontSize);
            return string.Join("\n", text.Split('\n').SelectMany(line => ArabicText.ToVisualLines(line, width, visual => Wide(visual))));
        }
    }

    /// <summary>Small pieces that the story's screens share.</summary>
    internal static class StoryUI
    {
        /// <summary>The feather of Ma'at, in the same 100 by 100 box as the hieroglyphs.</summary>
        public static readonly IReadOnlyList<IReadOnlyList<Point>> Feather = new[]
        {
            new[] { new Point(44, 2), new Point(46, 30), new Point(50, 62), new Point(60, 88), new Point(72, 95), new Point(76, 86), new Point(70, 60), new Point(60, 30), new Point(48, 14) },
            new[] { new Point(48, 30), new Point(62, 36) }, new[] { new Point(50, 46), new Point(66, 52) },
            new[] { new Point(52, 62), new Point(71, 68) }, new[] { new Point(56, 76), new Point(74, 81) }
        };

        /// <summary>
        /// What was carved on the top of the stone before the story began: Thoth and Ma'at with their signs under a winged sun,
        /// and a man who raises his hands to them. Our own drawing, in the manner of the round-topped stelae in museums. The film
        /// of the beginning shows the same one.
        /// </summary>
        /// <param name="part">Which part of the drawing, from its lower left corner.</param>
        /// <returns>The ibis of Thoth and the feather of Ma'at, and the light around the two. Only these shine.</returns>
        public static (RawImage signs, RawImage glow) Relief(Transform parent, float x, float y, float width, float height, Rect part, Color color)
        {
            RawImage Layer(string file, Color paint)
            {
                var image = UIKit.Box(file, parent, x, y, width, height).gameObject.AddComponent<RawImage>();
                image.texture = AIData.LoadPicture(file);
                image.enabled = image.texture;
                image.uvRect = part;
                image.color = paint;
                image.raycastTarget = false;
                return image;
            }
            Layer("stone_shade", Color.white);
            Layer("stone_lines", color);
            var glow = Layer("stone_glow", Color.clear);
            return (Layer("stone_signs", color), glow);
        }

        public static HieroglyphRenderer Sign(Transform parent, float x, float y, float size, Color color,
            IReadOnlyList<IReadOnlyList<Point>> strokes, float thickness)
        {
            var sign = UIKit.Box("Sign", parent, x, y, size, size).gameObject.AddComponent<HieroglyphRenderer>();
            sign.color = color;
            sign.raycastTarget = false;
            sign.Show(HieroglyphRenderer.Centred(strokes), thickness);
            return sign;
        }

        /// <summary>Changes between normal and large letters, and says which it is now.</summary>
        public static Button SizeButton(Transform parent, float x, float y, float width, float height, StoryScript script)
        {
            Button button = null;
            void Say() => button.GetComponentInChildren<TwoLanguages>().Show(script.Text(TextSize.IsLarge ? "textLarge" : "textNormal"));
            button = Button("Text size", parent, x, y, width, height, script.Text("textNormal"), UIKit.Ink, () =>
            {
                TextSize.IsLarge = !TextSize.IsLarge;
                Say();
            }, 20);
            Say();
            return button;
        }

        public static Button Button(string name, Transform parent, float x, float y, float width, float height, StoryText caption,
            Color color, Action clicked, float size = 22)
        {
            var button = UIKit.Button(UIKit.Box(name, parent, x, y, width, height), "", color);
            TwoLanguages.Create(UIKit.Box("Caption", button.transform, 8, 3, width - 16, height - 6), size, UIKit.Paper).Show(caption);
            button.onClick.AddListener(() => { AIWorld.Instance.PlayClick(); clicked(); });
            return button;
        }

        /// <summary>A box measured from the middle of the screen's upper edge.</summary>
        public static RectTransform FromTop(string name, Transform parent, float y, float width, float height)
        {
            var box = UIKit.Box(name, parent, 0, -y, width, height);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 1);
            return box;
        }

        public static RectTransform Middle(string name, Transform parent, float x, float y, float width, float height)
        {
            var box = UIKit.Box(name, parent, x, y, width, height);
            box.anchorMin = box.anchorMax = box.pivot = Vector2.one / 2;
            return box;
        }

        /// <summary>Our own simple stone with a round top. It is not a copy of a real one.</summary>
        public static Texture2D Stone(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width * height];
            float arch = height * 0.10f;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float across = Mathf.Abs(2f * x / width - 1);
                float top = height - arch + arch * Mathf.Sqrt(Mathf.Max(0, 1 - across * across));
                float edge = Mathf.Min(Mathf.Min(x, width - 1 - x), Mathf.Min(y, top - y)) + 5 * Mathf.PerlinNoise(x * 0.05f, y * 0.05f);
                float grain = 0.10f * (Mathf.PerlinNoise(x * 0.012f, y * 0.02f) - 0.5f) + 0.07f * (Mathf.PerlinNoise(x * 0.35f, y * 0.35f) - 0.5f);
                // Lighter along the upper left, darker below: a slab with worked edges.
                float rim = edge < 12 ? (x + height - y < (width + height) / 2 ? 0.10f : -0.14f) * (1 - edge / 12) : 0;
                var color = new Color(0.72f + grain + rim, 0.64f + grain + rim, 0.50f + grain + rim, Mathf.Clamp01(edge - 2));
                pixels[y * width + x] = color;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return texture;
        }
    }
}
