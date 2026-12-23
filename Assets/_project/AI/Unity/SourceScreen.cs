using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>The four real objects behind the story. A card stays closed until the story reaches it.</summary>
    internal sealed class SourceScreen : MonoBehaviour
    {
        private StoryScript script;
        private AIWorld world;
        private Canvas canvas;
        private RectTransform page;

        public bool IsOpen => canvas.gameObject.activeSelf;
        public Button CloseButton { get; private set; }
        public int Count => script.Sources.Count;
        public IReadOnlyList<SourceCard> Opened => script.Sources.Where(card =>
            SourceCard.IsOpen(card.Id, world.Story.Now, world.Village.Society.Day, world.Village.Society.IsStrike)).ToList();

        public static SourceScreen Create(AIWorld world, Transform parent, StoryScript script)
        {
            var screen = new GameObject("Source cards").AddComponent<SourceScreen>();
            screen.transform.SetParent(parent, false);
            screen.world = world;
            screen.script = script;
            // Above the stone, because the last card opens at the ending.
            screen.canvas = UIKit.Canvas("Sources", screen.transform, 74, true);
            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Night", screen.canvas.transform)), new Color(0.07f, 0.045f, 0.03f), true);
            screen.canvas.gameObject.SetActive(false);
            return screen;
        }

        public void Show()
        {
            if (page)
                Destroy(page.gameObject);
            page = StoryUI.Middle("Page", canvas.transform, 0, 0, 1600, 900);
            TwoLanguages.Create(UIKit.Box("Title", page, 400, 785, 800, 96), 40, UIKit.Gold).Show(script.Text("sourcesTitle"));
            var opened = Opened;
            for (int i = 0; i < Count; i++)
            {
                var card = script.Sources[i];
                bool isOpen = opened.Contains(card);
                var box = UIKit.Box("Source " + card.Id, page, 90 + 720 * (i % 2), 450 - 325 * (i / 2), 700, 310);
                UIKit.Fill(box, isOpen ? new Color(0.27f, 0.19f, 0.14f) : new Color(0.16f, 0.11f, 0.08f));
                if (!isOpen)
                {
                    TwoLanguages.Create(UIKit.Box("Closed", box, 30, 110, 640, 80), 24, UIKit.Grey).Show(script.Text("sourceClosed"));
                    continue;
                }
                TwoLanguages.Create(UIKit.Box("Name", box, 24, 222, world.Tuning.Features.TruthLabels ? 440 : 652, 76), 29, UIKit.Gold, TMPro.TextAlignmentOptions.MidlineLeft).Show(card.Name);
                TruthTag.Create(box, 476, 258, card.Truth);
                TwoLanguages.Create(UIKit.Box("Place", box, 24, 158, 652, 58), 20, UIKit.Amber, TMPro.TextAlignmentOptions.MidlineLeft).Show(card.Place);
                TwoLanguages.Create(UIKit.Box("Text", box, 24, 14, 652, 138), 23, UIKit.Paper, TMPro.TextAlignmentOptions.MidlineLeft).Show(card.Text);
            }
            CloseButton = StoryUI.Button("Close sources", page, 690, 30, 220, 74, script.Text("close"), UIKit.Teal, Close, 24);
            canvas.gameObject.SetActive(true);
        }

        public void Close() => canvas.gameObject.SetActive(false);
    }
}
