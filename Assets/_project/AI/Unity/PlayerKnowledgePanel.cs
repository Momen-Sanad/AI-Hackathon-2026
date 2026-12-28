using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// What one villager thinks the player knows, in blue, one bar for every word. F6 shows and hides it. It stands on
    /// the mind panel and has no raycaster either.
    /// </summary>
    internal sealed class PlayerKnowledgePanel : MonoBehaviour
    {
        private const float Row = 22;
        private float width;
        private const float HeaderHeight = 40;
        private const float Gap = 8;

        private readonly List<BeliefRow> rows = new();
        private readonly Dictionary<string, float> shown = new();
        private AIWorld world;
        private Teacher teacher;
        private Canvas canvas;
        private float scale;
        private float Unit => scale * Portrait.WorldScale(world.View);

        public bool IsVisible => canvas.gameObject.activeSelf;
        /// <summary>In metres, with the gap below it. 0 while it is hidden.</summary>
        public float VisibleHeight => IsVisible ? (((RectTransform)canvas.transform).sizeDelta.y + Gap) * Unit : 0;
        public string Title { get; private set; }

        public static PlayerKnowledgePanel Create(AIWorld world, Teacher teacher, Transform parent, float width, float scale)
        {
            var panel = new GameObject("What they think you know").AddComponent<PlayerKnowledgePanel>();
            panel.transform.SetParent(parent, false);
            panel.world = world;
            panel.teacher = teacher;
            panel.scale = scale;
            panel.Build(width);
            return panel;
        }

        /// <summary>The bar value on screen right now, for the Play mode check.</summary>
        public float Shown(string concept) => shown[concept];

        private void Build(float width)
        {
            this.width = width;
            int count = world.Concepts.Count;
            // Twenty words need lower rows.
            float RowHeight = count > 13 ? 16 : Row;
            float height = HeaderHeight + count * RowHeight + 8;
            canvas = UIKit.WorldCanvas("Player panel", transform, new Vector2(width, height), scale);
            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Background", canvas.transform)), UIKit.DeepBlue);
            UIKit.Fill(UIKit.Box("Edge", canvas.transform, 0, height - 4, width, 4), UIKit.Blue);
            Title = $"What {teacher.Villager.Profile.Name} thinks you know";
            var title = UIKit.Text(UIKit.Box("Title", canvas.transform, 14, height - HeaderHeight, width - 28,
                HeaderHeight - 6), 21, UIKit.Paper, TextAlignmentOptions.MidlineLeft);
            title.enableAutoSizing = true;
            title.fontSizeMin = 12;
            title.fontSizeMax = 21;
            title.fontStyle = FontStyles.Bold;
            title.text = Title;
            for (int i = 0; i < count; i++)
            {
                rows.Add(new BeliefRow(canvas.transform, 8 + (count - 1 - i) * RowHeight, width - 28, RowHeight - 4));
                shown[world.Concepts[i].Id] = 0;
            }
            canvas.gameObject.SetActive(false);
        }

        /// <param name="lift">Metres above the place, so it stands on the panel below.</param>
        public void Place(bool visible, Vector3 place, float lift)
        {
            canvas.gameObject.SetActive(visible);
            if (!visible)
                return;
            var knowledge = teacher.PlayerKnowledge();
            if (knowledge.Count != rows.Count)
            {
                Destroy(canvas.gameObject);
                rows.Clear();
                Build(width);
                canvas.gameObject.SetActive(true);
            }
            for (int i = 0; i < rows.Count; i++)
            {
                string word = knowledge[i].Concept;
                shown[word] = Mathf.MoveTowards(shown[word], (float)knowledge[i].Probability,
                    Time.deltaTime / world.Tuning.Presentation.BarSeconds);
                bool learned = knowledge[i].Probability >= world.Tuning.Teaching.LearnedThreshold;
                rows[i].Show(world.Concept(word).English, shown[word], learned ? UIKit.Blue : UIKit.DimBlue);
            }
            canvas.transform.localScale = Vector3.one * Unit;
            UIKit.FaceCamera(canvas, world.View, place, lift + Gap * Unit);
        }
    }
}
