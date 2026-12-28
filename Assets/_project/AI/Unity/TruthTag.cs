using TMPro;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>A small label that says how sure we are of something. The three colours are the same everywhere.</summary>
    internal static class TruthTag
    {
        public const float Width = 200, Height = 32;

        public static Color ColorOf(Truth truth) => truth switch
        {
            Truth.Attested => new Color(0.13f, 0.44f, 0.30f),
            Truth.Inferred => new Color(0.62f, 0.40f, 0.10f),
            _ => new Color(0.42f, 0.27f, 0.55f)
        };

        /// <summary>Null when the labels are switched off.</summary>
        public static RectTransform Create(Transform parent, float x, float y, Truth truth)
        {
            if (!AIWorld.Instance.Tuning.Features.TruthLabels)
                return null;
            var box = UIKit.Box("Truth " + truth, parent, x, y, Width, Height);
            UIKit.Fill(box, ColorOf(truth));
            var name = AIWorld.Instance.StoryTexts.Text("truth" + truth);
            var english = UIKit.Text(UIKit.Box("English", box, 10, 0, 100, Height), 18, UIKit.Paper, TextAlignmentOptions.MidlineLeft);
            english.text = $"<b>{name.English}</b>";
            if (!AIWorld.Instance.ArabicFont)
                return box;
            var arabic = UIKit.Text(UIKit.Box("Arabic", box, 112, 0, 78, Height), 17, UIKit.Paper, TextAlignmentOptions.MidlineRight);
            arabic.font = AIWorld.Instance.ArabicFont;
            arabic.text = ArabicText.ToVisual(name.Arabic);
            return box;
        }

        /// <summary>For a narrow screen: the words under the tag, over the whole width.</summary>
        public static RectTransform Above(Transform parent, float x, float y, float width, float height, Truth truth, StoryText text)
        {
            var box = UIKit.Box("Label", parent, x, y, width, height);
            if (!Create(box, (width - Width) / 2, height - Height, truth))
                return box;
            if (text != null)
                TwoLanguages.Create(UIKit.Box("About", box, 0, 0, width, height - Height - 2), 18, UIKit.Paper).Show(text);
            return box;
        }

        /// <summary>The tag with a few words beside it.</summary>
        public static RectTransform WithText(Transform parent, float x, float y, float width, Truth truth, StoryText text)
        {
            var box = UIKit.Box("Label", parent, x, y, width, 48);
            if (!Create(box, 0, 8, truth))
                return box;
            if (text != null)
                TwoLanguages.Create(UIKit.Box("About", box, Width + 16, 0, width - Width - 16, 48), 19, UIKit.Paper, TextAlignmentOptions.MidlineLeft).Show(text);
            return box;
        }
    }
}
