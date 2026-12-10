using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>One line of a mind panel: a meaning, its bar and its percentage.</summary>
    internal sealed class BeliefRow
    {
        private readonly GameObject row;
        private readonly TMP_Text name;
        private readonly Image bar;
        private readonly TMP_Text percent;

        public BeliefRow(Transform parent, float y, float width, float height)
        {
            var box = UIKit.Box("Belief", parent, 14, y, width, height);
            row = box.gameObject;
            float letters = Mathf.Min(24, 0.75f * height);
            name = UIKit.Text(UIKit.Box("Meaning", box, 0, 0, 92, height), letters, UIKit.Paper,
                TextAlignmentOptions.MidlineLeft);
            var track = UIKit.Box("Track", box, 96, 0.19f * height, width - 164, 0.62f * height);
            UIKit.Fill(track, new Color(0, 0, 0, 0.45f));
            bar = UIKit.Fill(UIKit.Stretch(UIKit.Rect("Bar", track)), UIKit.Grey);
            percent = UIKit.Text(UIKit.Box("Percent", box, width - 62, 0, 62, height), letters, UIKit.Paper,
                TextAlignmentOptions.MidlineRight);
        }

        public void Show(string meaning, float value, Color color)
        {
            row.SetActive(true);
            name.text = meaning;
            percent.text = $"{Mathf.RoundToInt(value * 100)}%";
            bar.rectTransform.anchorMax = new Vector2(value, 1);
            bar.color = color;
        }

        public void Hide() => row.SetActive(false);
    }
}
