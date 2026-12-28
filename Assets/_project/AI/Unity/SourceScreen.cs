using System.Collections.Generic;
using System.Linq;
using TMPro;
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
            PortraitBoxes.Page(page);
            TwoLanguages.Create(UIKit.Box("Title", page, 400, 785, 800, 96), 40, UIKit.Gold).At(8, 880, 608, 76).Show(script.Text("sourcesTitle"));
            var opened = Opened;
            var rows = new List<(RectTransform, float, float)>();
            for (int i = 0; i < Count; i++)
            {
                var card = script.Sources[i];
                bool isOpen = opened.Contains(card);
                var box = UIKit.Box("Source " + card.Id, page, 90 + 720 * (i % 2), 450 - 325 * (i / 2), 700, 310);
                UIKit.Fill(box, isOpen ? new Color(0.27f, 0.19f, 0.14f) : new Color(0.16f, 0.11f, 0.08f));
                rows.Add((box, 608, 340));
                if (!isOpen)
                {
                    TwoLanguages.Create(UIKit.Box("Closed", box, 30, 110, 640, 80), 24, UIKit.Grey).At(16, 130, 576, 80).Show(script.Text("sourceClosed"));
                    continue;
                }
                TwoLanguages.Create(UIKit.Box("Name", box, 24, 222, world.Tuning.Features.TruthLabels ? 440 : 652, 76), 29, UIKit.Gold, TMPro.TextAlignmentOptions.MidlineLeft).At(16, 264, 576, 70).Show(card.Name);
                if (TruthTag.Create(box, 476, 258, card.Truth) is { } tag)
                    tag.Move(16, 226);
                TwoLanguages.Create(UIKit.Box("Place", box, 24, 158, 652, 58), 20, UIKit.Amber, TMPro.TextAlignmentOptions.MidlineLeft).At(16, 158, 576, 62).Show(card.Place);
                TwoLanguages.Create(UIKit.Box("Text", box, 24, 14, 652, 138), 23, UIKit.Paper, TMPro.TextAlignmentOptions.MidlineLeft).At(16, 10, 576, 142).Show(card.Text);
            }
            PortraitBoxes.Stack(page, new Rect(0, 100, 624, 772), rows);
            CloseButton = StoryUI.Button("Close sources", page, 690, 30, 220, 74, script.Text("close"), UIKit.Teal, Close, 24).At(200, 8, 224, 76);
            canvas.gameObject.SetActive(true);
        }

        public void Close() => canvas.gameObject.SetActive(false);
    }

    /// <summary>
    /// For the pages that fill the screen: where their boxes stand on a phone held upright. Elsewhere nothing changes. The
    /// page is 624 by 1040 there. The website's own button may cover its top, so titles and buttons stay below 960.
    /// </summary>
    internal static class PortraitBoxes
    {
        public static void Page(Component page) =>
            Portrait.Layout(page, () => Portrait.Page((RectTransform)page.transform));

        /// <summary>Upright: this box from its parent's lower left corner. Call it when its texts are there.</summary>
        public static T At<T>(this T item, float x, float y, float width, float height) where T : Component
        {
            var box = (RectTransform)item.transform;
            Portrait.Layout(box, () => Portrait.Place(box, x, y, width, height));
            return item;
        }

        /// <summary>Upright: another position, and another scale. Anchors, pivot and size stay.</summary>
        public static T Move<T>(this T item, float x, float y, float scale = 1) where T : Component
        {
            var box = (RectTransform)item.transform;
            var (home, size) = (box.anchoredPosition, box.localScale);
            Portrait.Layout(box, () => (box.anchoredPosition, box.localScale) =
                Portrait.IsOn ? (new Vector2(x, y), size * scale) : (home, size));
            return item;
        }

        /// <summary>For what stands on the bar, which is higher when upright: the height is read again on the other screen.</summary>
        public static T AboveBar<T>(this T item, float y) where T : Component
        {
            var box = (RectTransform)item.transform;
            Portrait.Layout(box, () =>
            {
                if (!Portrait.IsOn)
                    box.anchoredPosition = new Vector2(box.anchoredPosition.x, BottomBar.Height + y);
            });
            return item;
        }

        /// <summary>Upright: letters that wrap and shrink, between these two sizes.</summary>
        public static TMP_Text Letters(this TMP_Text text, float size, float least)
        {
            var was = (text.fontSize, text.enableAutoSizing, text.fontSizeMin, text.fontSizeMax, text.textWrappingMode);
            bool isSet = false;
            Portrait.Layout(text, () =>
            {
                if (Portrait.IsOn)
                {
                    text.textWrappingMode = TextWrappingModes.Normal;
                    text.fontSizeMin = least;
                    text.fontSizeMax = size;
                    text.enableAutoSizing = true;
                }
                else if (isSet)
                    (text.enableAutoSizing, text.fontSizeMin, text.fontSizeMax, text.fontSize, text.textWrappingMode) =
                        (was.enableAutoSizing, was.fontSizeMin, was.fontSizeMax, was.fontSize, was.textWrappingMode);
                isSet = Portrait.IsOn;
            });
            return text;
        }

        /// <summary>
        /// For lines of a fixed width that do not fit upright: there these are hidden, and the same words stand in a box of
        /// their own that wraps them. Arabic is split again for its width, so it must not be wrapped by the text itself.
        /// </summary>
        public static void Wrapped(Transform parent, float width, float height, float size, Color colour, StoryText text,
            IReadOnlyList<GameObject> wide)
        {
            GameObject narrow = null;
            Portrait.Layout(parent, () =>
            {
                if (Portrait.IsOn && !narrow)
                {
                    narrow = UIKit.Box("Wrapped", parent, 0, 0, width, height).gameObject;
                    TwoLanguages.Create(UIKit.Box("Text", narrow.transform, 0, 0, width, height), size, colour).Show(text);
                }
                foreach (var item in wide)
                    item.SetActive(!Portrait.IsOn);
                if (narrow)
                    narrow.SetActive(Portrait.IsOn);
            });
        }

        /// <summary>A window that scrolls up and down. Returns its content, whose height the caller sets.</summary>
        public static RectTransform Window(Transform parent, float x, float y, float width, float height)
        {
            var view = UIKit.Box("Scroll", parent, x, y, width, height);
            UIKit.Fill(view, Color.clear, true);
            view.gameObject.AddComponent<RectMask2D>();
            var content = UIKit.Rect("Content", view);
            content.anchorMin = content.pivot = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.anchoredPosition = content.sizeDelta = Vector2.zero;
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30;
            // A thin line at the right says that there is more. It goes away when everything fits.
            var line = UIKit.Rect("Scrollbar", view);
            line.anchorMin = line.pivot = new Vector2(1, 0);
            line.anchorMax = Vector2.one;
            line.anchoredPosition = Vector2.zero;
            line.sizeDelta = new Vector2(6, 0);
            UIKit.Fill(line, UIKit.Night);
            var handle = UIKit.Stretch(UIKit.Rect("Handle", line));
            UIKit.Fill(handle, UIKit.Gold);
            var bar = line.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.transition = Selectable.Transition.None;
            bar.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return content;
        }

        /// <summary>Upright, these boxes of the page stand under each other in a window that scrolls.</summary>
        public static void Stack(Transform page, Rect window, IReadOnlyList<(RectTransform box, float width, float height)> rows, float gap = 8)
        {
            if (rows.Count == 0)
                return;
            RectTransform content = null;
            var homes = rows.Select(row => (row.box, place: row.box.GetSiblingIndex())).OrderBy(home => home.place).ToList();
            Portrait.Layout(page, () =>
            {
                if (Portrait.IsOn)
                {
                    if (!content)
                    {
                        content = Window(page, window.x, window.y, window.width, window.height);
                        content.parent.SetSiblingIndex(homes[0].place);
                        foreach (var row in rows)
                            row.box.SetParent(content, false);
                    }
                    float top = rows.Sum(row => row.height + gap);
                    content.sizeDelta = new Vector2(0, top);
                    foreach (var (box, width, height) in rows)
                    {
                        top -= height + gap;
                        Portrait.Place(box, (window.width - width) / 2, top + gap, width, height);
                    }
                }
                else if (content)
                {
                    foreach (var row in rows)
                    {
                        Portrait.Place(row.box, 0, 0, 0, 0);
                        row.box.SetParent(page, false);
                    }
                    // It is only gone at the end of the frame, so it must not be counted among the places.
                    content.parent.SetAsLastSibling();
                    foreach (var (box, place) in homes)
                        box.SetSiblingIndex(place);
                    Object.Destroy(content.parent.gameObject);
                    content = null;
                }
            });
        }
    }
}
