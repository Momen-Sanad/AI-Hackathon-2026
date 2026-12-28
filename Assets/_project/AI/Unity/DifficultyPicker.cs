using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>The four difficulties side by side, with one line about the one that is chosen. On the title and on the bar.</summary>
    internal sealed class DifficultyPicker : MonoBehaviour
    {
        private const float Gap = 6;

        private AIWorld world;
        private TwoLanguages about;
        private readonly List<(Difficulty level, Button button, TwoLanguages caption, GameObject line)> choices = new();
        private Difficulty? shown;

        /// <summary>The order of <see cref="Difficulty"/>.</summary>
        internal IReadOnlyList<Button> Buttons => choices.Select(choice => choice.button).ToList();

        public static DifficultyPicker Create(AIWorld world, RectTransform box, float size, Action chosen = null)
        {
            var picker = box.gameObject.AddComponent<DifficultyPicker>();
            picker.world = world;
            const float line = 44;
            float width = (box.sizeDelta.x - 3 * Gap) / 4;
            foreach (Difficulty level in Enum.GetValues(typeof(Difficulty)))
            {
                var button = StoryUI.Button(level.ToString(), box, (int)level * (width + Gap), line + 4, width, box.sizeDelta.y - line - 4,
                    world.StoryTexts.Text(level.ToString().ToLowerInvariant()), Color.white, () =>
                    {
                        world.SetDifficulty(level);
                        chosen?.Invoke();
                    }, size);
                // The chosen one also has a line under its name, for whoever does not see the colour.
                var chosenLine = UIKit.Box("Chosen", button.transform, 8, 2, width - 16, 4);
                UIKit.Fill(chosenLine, UIKit.Ink);
                picker.choices.Add((level, button, button.GetComponentInChildren<TwoLanguages>(), chosenLine.gameObject));
            }
            picker.about = TwoLanguages.Create(UIKit.Box("About", box, 0, 0, box.sizeDelta.x, line), 16, UIKit.Paper);
            picker.LateUpdate();
            return picker;
        }

        /// <summary>Portrait: buttons that a thumb can hit, in a box that is 124 high. Otherwise as they were made.</summary>
        internal void Arrange()
        {
            float width = (((RectTransform)transform).sizeDelta.x - 3 * Gap) / 4;
            for (int i = 0; i < choices.Count; i++)
                Portrait.Place((RectTransform)choices[i].button.transform, i * (width + Gap), 48, width, 76);
        }

        private void LateUpdate()
        {
            if (shown == world.Help.Difficulty)
                return;
            shown = world.Help.Difficulty;
            foreach (var (level, button, caption, line) in choices)
            {
                line.SetActive(level == shown);
                button.targetGraphic.color = level == shown ? UIKit.Gold : UIKit.Ink;
                caption.Tint(level == shown ? UIKit.Ink : UIKit.Paper);
            }
            about.Show(world.StoryTexts.Text(shown.ToString().ToLowerInvariant() + "About"));
        }
    }

    /// <summary>Says it when Adaptive gives more or less help, so that nobody wonders where something went.</summary>
    internal sealed class HelpNotice : MonoBehaviour
    {
        private const float Seconds = 4;

        private AIWorld world;
        private Canvas canvas;
        private RectTransform box;
        private TwoLanguages text;
        private float until;

        internal bool IsVisible => canvas.gameObject.activeSelf;

        public static HelpNotice Create(AIWorld world)
        {
            var notice = new GameObject("Help notice").AddComponent<HelpNotice>();
            notice.transform.SetParent(world.transform, false);
            notice.world = world;
            notice.canvas = UIKit.Canvas("Notice", notice.transform, 36, false);
            var box = notice.box = StoryUI.FromTop("Box", notice.canvas.transform, 194, 380, 54);
            UIKit.Fill(box, UIKit.Teal);
            notice.text = TwoLanguages.Create(UIKit.Box("Text", box, 10, 2, 360, 50), 19, UIKit.Paper);
            notice.canvas.gameObject.SetActive(false);
            world.Help.Changed += notice.Show;
            return notice;
        }

        private void Show(int by)
        {
            text.Show(world.StoryTexts.Text(by > 0 ? "moreHelp" : "lessHelp"));
            until = Time.unscaledTime + Seconds;
        }

        private void LateUpdate()
        {
            bool on = Time.unscaledTime < until && !world.Story.CoversGame && !world.Guide.IsReading;
            box.anchoredPosition = new Vector2(0, Portrait.IsOn ? -Portrait.StripTop : -194);
            if (canvas.gameObject.activeSelf != on)
                canvas.gameObject.SetActive(on);
        }
    }
}
