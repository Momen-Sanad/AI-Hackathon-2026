using System.Collections.Generic;
using TMPro;
using DG.Tweening;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>One sign of a message. A sign the player knows is gold, with the Arabic word under it.</summary>
    internal static class GlyphCell
    {
        private static readonly Color Highlight = new(1.00f, 0.74f, 0.16f, 0.75f);

        /// <summary>The space the word needs under a sign, as a share of the sign's size.</summary>
        public const float WordShare = 0.55f;

        /// <param name="x">The left edge, in pixels from the parent's lower left corner.</param>
        /// <param name="y">The lower edge of the word under the sign.</param>
        public static void Add(Transform parent, float x, float y, float size, ReadSign sign, TMP_FontAsset arabicFont, bool reveal = false)
        {
            float word = WordShare * size;
            var cell = UIKit.Box(sign.IsKnown ? "Known sign" : "Unknown sign", parent, x, y, size, size + word);
            UnityEngine.UI.Image highlight = null;
            if (sign.IsKnown)
                highlight = UIKit.Fill(UIKit.Stretch(UIKit.Rect("Highlight", cell), -0.06f * size), Highlight);
            var ink = Draw(cell, 0.1f * size, word + 0.1f * size, 0.8f * size, sign.Concept.Hieroglyph);
            if (!sign.IsKnown)
                return;
            var text = UIKit.Text(UIKit.Box("Translation", cell, -0.1f * size, 0, 1.2f * size, size + word), 0.46f * size,
                UIKit.Ink, TextAlignmentOptions.Center);
            text.richText = false;
            text.font = arabicFont ? arabicFont : UIKit.Letters;
            text.text = arabicFont ? ArabicText.ToVisual(sign.Translation) : sign.Concept.ArabicTransliteration;
            if (!reveal)
            {
                ink.color = Color.clear;
                return;
            }
            text.alpha = 0;
            var gold = new Color(0.95f, 0.62f, 0.08f);
            var glow = new Color(1f, 0.88f, 0.38f, 0.95f);
            DOTween.Sequence().Append(DOTween.To(() => ink.color, value => ink.color = value, gold, 0.15f))
                .Join(DOTween.To(() => highlight.color, value => highlight.color = value, glow, 0.15f))
                .Append(DOTween.To(() => ink.color, value => ink.color = value, new Color(gold.r, gold.g, gold.b, 0), 0.28f))
                .Append(DOTween.To(() => text.alpha, value => text.alpha = value, 1, 0.30f))
                .Join(DOTween.To(() => highlight.color, value => highlight.color = value, Highlight, 0.30f))
                .SetUpdate(true).SetLink(cell.gameObject);
        }

        public static HieroglyphRenderer Draw(Transform parent, float x, float y, float size,
            IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            var ink = UIKit.Box("Hieroglyph", parent, x, y, size, size).gameObject.AddComponent<HieroglyphRenderer>();
            ink.color = UIKit.Ink;
            ink.raycastTarget = false;
            ink.Show(HieroglyphRenderer.Centred(drawing), 0.065f * size);
            return ink;
        }

        public static void Clear(Transform parent)
        {
            foreach (Transform child in parent)
            {
                // Destroy waits until the end of the frame.
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
            }
        }
    }
}
