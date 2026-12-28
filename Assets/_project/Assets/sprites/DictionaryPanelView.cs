using System;
using DG.Tweening;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class DictionaryPanelView : IDisposable
{
    public struct CustomSprites
    {
        public Sprite drawBackground;
        public Sprite drawPaper;
        public Sprite dictionaryTab;
        public Sprite drawTab;
        public Sprite saveButton;
        public Sprite discardButton;
    }

    private static readonly Color Ink = new(0.22f, 0.12f, 0.07f);
    private static readonly Color Paper = new(1f, 0.96f, 0.85f);
    private static readonly Color Gold = new(0.68f, 0.44f, 0.20f);
    private static readonly Color Teal = new(0.12f, 0.32f, 0.30f);

    private readonly RectTransform listPage;
    private readonly RectTransform drawPage;
    private readonly RectTransform rows;
    private readonly ScrollRect list;
    private readonly Button dictionaryTab;
    private readonly Button drawTab;
    private readonly TMP_Text listStatus;
    private readonly TMP_Text drawStatus;
    private readonly List<Texture2D> previews = new();
    private readonly List<(DictionaryDrawing entry, GameObject title)> titles = new();

    // What the scene itself put into the list stands at fixed distances from the middle of its row.
    private readonly List<(RectTransform part, Vector2 home)> scenery = new();

    public DictionarySketch Sketch { get; }
    public Button SaveDrawing { get; }
    public Button DiscardDrawing { get; }

    public DictionaryPanelView(RectTransform panel, Action<bool> showTab, CustomSprites sprites = default)
    {
        var original = new List<RectTransform>();
        foreach (Transform child in panel)
            if (child is RectTransform rect)
                original.Add(rect);

        // Dictionary entries list
        listPage = Rect("Dictionary entries", panel);
        Place(listPage, new Vector2(0.11f, 0.15f), new Vector2(0.89f, 0.75f));
        list = listPage.gameObject.AddComponent<ScrollRect>();
        list.horizontal = false;
        list.movementType = ScrollRect.MovementType.Clamped;
        list.scrollSensitivity = 12;
        var viewport = Rect("Viewport", listPage);
        Stretch(viewport, Vector2.zero, new Vector2(-16, 0));
        Fill(viewport, Color.clear);
        viewport.gameObject.AddComponent<RectMask2D>();
        list.viewport = viewport;
        rows = Rect("Entries", viewport);
        Place(rows, new Vector2(0, 1), Vector2.one);
        rows.pivot = new Vector2(0.5f, 1);
        var layout = rows.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 8;
        layout.childForceExpandHeight = false;
        rows.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        list.content = rows;
        AddScrollbar();

        listStatus = Text("Dictionary status", rows, 20, TextAlignmentOptions.MidlineLeft);
        listStatus.gameObject.AddComponent<LayoutElement>().preferredHeight = 42;
        listStatus.gameObject.SetActive(false);
        foreach (var entry in original)
        {
            float height = entry.rect.height;
            entry.SetParent(rows, false);
            foreach (Transform part in entry)
                if (part is RectTransform placed)
                    scenery.Add((placed, placed.anchoredPosition));
            var item = entry.GetComponent<LayoutElement>();
            if (!item)
                item = entry.gameObject.AddComponent<LayoutElement>();
            item.preferredHeight = Mathf.Max(height, 96);
        }

        // Draw page
        drawPage = Rect("Draw page", panel);
        Stretch(drawPage, Vector2.zero, Vector2.zero);

        // 1. DrawCustomBackground: 850x850 at center (0, 0, 0)
        var customBg = Rect("DrawCustomBackground", drawPage);
        SetCenteredSize(customBg, new Vector2(850f, 850f), new Vector2(0f, 0f));
        customBg.localPosition = new Vector3(customBg.localPosition.x, customBg.localPosition.y, 0f);
        var bgImage = customBg.gameObject.AddComponent<Image>();
        bgImage.raycastTarget = false;
        if (sprites.drawBackground != null)
        {
            bgImage.sprite = sprites.drawBackground;
            bgImage.color = Color.white;
            bgImage.type = Image.Type.Simple;
        }
        else
        {
            bgImage.color = Color.clear;
        }

        // 2. Drawing paper inside customBg (850x850) with papyrus texture underneath
        var paper = Rect("Drawing paper", customBg);
        Stretch(paper, new Vector2(115.1131f, 120f), new Vector2(-120.0118f, -120f));
        var paperBg = Fill(paper, sprites.drawPaper != null ? Color.white : Gold);
        paperBg.raycastTarget = false;
        if (sprites.drawPaper != null)
        {
            paperBg.sprite = sprites.drawPaper;
            paperBg.type = Image.Type.Simple;
        }

        var surface = Rect("Drawing canvas", paper);
        Stretch(surface, new Vector2(2, 2), new Vector2(-2, -2));
        var raw = surface.gameObject.AddComponent<RawImage>();
        raw.color = Color.white;
        Sketch = surface.gameObject.AddComponent<DictionarySketch>();
        Sketch.SetBackgroundSprite(sprites.drawPaper);

        // 3. Save & Discard buttons inside the panel (right bottom area)
        var footer = Rect("Drawing actions", drawPage);
        Stretch(footer, Vector2.zero, Vector2.zero);

        SaveDrawing = IconButton("Save", footer, sprites.saveButton, Teal);
        SetBottomRightSize((RectTransform)SaveDrawing.transform, new Vector2(150f, 150f), new Vector2(-200f, 24f));

        DiscardDrawing = IconButton("Discard", footer, sprites.discardButton, Ink);
        SetBottomRightSize((RectTransform)DiscardDrawing.transform, new Vector2(150f, 150f), new Vector2(-300f, 24f));

        drawStatus = Text("Drawing status", footer, 19, TextAlignmentOptions.MidlineLeft);
        Place(drawStatus.rectTransform, new Vector2(0f, 0f), new Vector2(0.5f, 0f), new Vector2(12f, 8f), new Vector2(0f, 44f));

        // 4. Dictionary & Draw tab buttons (200x200, icon only)
        dictionaryTab = IconButton("Dictionary", panel, sprites.dictionaryTab, Teal);
        SetAnchoredSize((RectTransform)dictionaryTab.transform, new Vector2(0.92f, 0.70f), new Vector2(200f, 200f), new Vector2(80f, -54f));
        dictionaryTab.onClick.AddListener(() => showTab(false));

        drawTab = IconButton("Draw", panel, sprites.drawTab, Ink);
        SetAnchoredSize((RectTransform)drawTab.transform, new Vector2(0.92f, 0.61f), new Vector2(200f, 200f), new Vector2(80f, -194.4f));
        drawTab.onClick.AddListener(() => showTab(true));
        // The player draws on the pad beside a villager, so the page for drawing here has no button.
        drawTab.gameObject.SetActive(false);

        ShowTab(false);
    }

    /// <summary>Upright, the tabs stand above the panel; otherwise at its right side.</summary>
    public void Stand(bool upright)
    {
        // Half of what the list is narrower by when upright: 780 units before and 452 then.
        foreach (var (part, home) in scenery)
            part.anchoredPosition = upright ? home + Vector2.right * 164 : home;
        var first = (RectTransform)dictionaryTab.transform;
        var second = (RectTransform)drawTab.transform;
        if (upright)
        {
            SetAnchoredSize(first, new Vector2(0.5f, 1), new Vector2(110, 110), new Vector2(0, 44));
            SetAnchoredSize(second, new Vector2(0.5f, 1), new Vector2(110, 110), new Vector2(120, 44));
        }
        else
        {
            SetAnchoredSize(first, new Vector2(0.92f, 0.70f), new Vector2(200f, 200f), new Vector2(80f, -54f));
            SetAnchoredSize(second, new Vector2(0.92f, 0.61f), new Vector2(200f, 200f), new Vector2(80f, -194.4f));
        }
    }

    public void ShowTab(bool drawing)
    {
        listPage.gameObject.SetActive(!drawing);
        drawPage.gameObject.SetActive(drawing);

        if (dictionaryTab.image.sprite == null)
            dictionaryTab.image.color = drawing ? Ink : Teal;
        if (drawTab.image.sprite == null)
            drawTab.image.color = drawing ? Teal : Ink;
    }

    public void SetDictionaryStatus(string message)
    {
        listStatus.text = message;
        listStatus.gameObject.SetActive(!string.IsNullOrEmpty(message));
    }

    public void SetDrawingStatus(string message) => drawStatus.text = message;

    public void ScrollToNewest()
    {
        Canvas.ForceUpdateCanvases();
        list.StopMovement();
        list.verticalNormalizedPosition = 1;
    }

    public void AddEntry(DictionaryDrawing entry, Action<TMP_InputField, TMP_Text> editTranslation, bool newlyDiscovered = false)
    {
        var row = Rect("Drawing entry", rows);
        row.SetSiblingIndex(1);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 106;
        var rowBackground = Fill(row, new Color(0.55f, 0.34f, 0.14f, 0.13f));
        rowBackground.raycastTarget = false;
        if (newlyDiscovered)
        {
            var baseColor = rowBackground.color;
            rowBackground.color = new Color(0.83f, 0.65f, 0.3f, 0.85f);
            DOTween.To(() => rowBackground.color, value => rowBackground.color = value, baseColor, 0.9f)
                .SetUpdate(true).SetLink(row.gameObject);
        }

        var frame = Rect("Drawing preview", row);
        Place(frame, Vector2.zero, Vector2.up, new Vector2(6, 6), new Vector2(231, -6));
        var picture = frame.gameObject.AddComponent<RawImage>();
        picture.color = Color.white;
        picture.raycastTarget = false;
        var preview = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (TryLoadImage(preview, entry.png))
        {
            picture.texture = preview;
            previews.Add(preview);
        }
        else
            UnityEngine.Object.Destroy(preview);

        var box = Rect("Translation", row);
        Stretch(box, new Vector2(247, 28), new Vector2(-6, -6));
        var background = Fill(box, Paper);
        var field = box.gameObject.AddComponent<TMP_InputField>();
        field.targetGraphic = background;
        field.lineType = TMP_InputField.LineType.MultiLineSubmit;
        field.characterLimit = 800;
        field.selectionColor = new Color(0.34f, 0.58f, 0.52f, 0.52f);
        var textArea = Rect("Text viewport", box);
        Stretch(textArea, new Vector2(11, 7), new Vector2(-11, -7));
        textArea.gameObject.AddComponent<RectMask2D>();
        field.textViewport = textArea;
        var translation = Text("Text", textArea, 22, TextAlignmentOptions.TopLeft);
        Stretch(translation.rectTransform, Vector2.zero, Vector2.zero);
        translation.textWrappingMode = TextWrappingModes.Normal;
        field.textComponent = translation;
        field.richText = false;
        var hint = Text("Placeholder", textArea, 22, TextAlignmentOptions.TopLeft);
        Stretch(hint.rectTransform, Vector2.zero, Vector2.zero);
        hint.text = "Write a translation";
        hint.alpha = 0.6f;
        field.placeholder = hint;
        field.SetTextWithoutNotify(entry.translation ?? "");

        var status = Text("Translation status", row, 16, TextAlignmentOptions.MidlineLeft);
        Place(status.rectTransform, Vector2.zero, Vector2.right, new Vector2(247, 3), new Vector2(-6, 25));
        field.onEndEdit.AddListener(_ => editTranslation(field, status));
        AddTitle(entry, row);
    }

    /// <summary>A word that has two pictures says which one is the player's and which one is Egyptian.</summary>
    private void AddTitle(DictionaryDrawing entry, RectTransform row)
    {
        bool isReal = IsReal(entry);
        var words = isReal ? Thoth.AI.Game.PlayerDictionary.RealTitle : Thoth.AI.Game.PlayerDictionary.OwnTitle;
        var title = Rect("Whose sign", row);
        Place(title, Vector2.zero, Vector2.right, new Vector2(247, 3), new Vector2(-6, 27));
        var english = Text("English", title, 16, TextAlignmentOptions.MidlineRight);
        Place(english.rectTransform, Vector2.zero, new Vector2(0.62f, 1));
        english.text = words.English;
        english.color = isReal ? Ink : Teal;
        var font = Thoth.AI.Game.AIWorld.Instance ? Thoth.AI.Game.AIWorld.Instance.ArabicFont : null;
        if (font)
        {
            var arabic = Text("Arabic", title, 16, TextAlignmentOptions.MidlineRight);
            Place(arabic.rectTransform, new Vector2(0.62f, 0), Vector2.one);
            arabic.font = font;
            arabic.color = english.color;
            arabic.text = Thoth.AI.ArabicText.ToVisual(words.Arabic);
        }
        titles.Add((entry, title.gameObject));
        foreach (var item in titles)
            item.title.SetActive(titles.Exists(other => IsReal(other.entry) != IsReal(item.entry)
                && !string.IsNullOrEmpty(item.entry.translation) && other.entry.translation == item.entry.translation));
    }

    private static bool IsReal(DictionaryDrawing entry) => entry.id.StartsWith(Thoth.AI.Game.PlayerDictionary.RealSign);

    public void Dispose()
    {
        foreach (var preview in previews)
            UnityEngine.Object.Destroy(preview);
    }

    private void AddScrollbar()
    {
        var track = Rect("Scrollbar", listPage);
        Place(track, Vector2.right, Vector2.one, new Vector2(-12, 0), Vector2.zero);
        Fill(track, new Color(0.55f, 0.34f, 0.14f, 0.18f));
        var area = Rect("Sliding area", track);
        Stretch(area, new Vector2(1, 2), new Vector2(-1, -2));
        var thumb = Rect("Handle", area);
        Stretch(thumb, Vector2.zero, Vector2.zero);
        var scrollbar = track.gameObject.AddComponent<Scrollbar>();
        scrollbar.handleRect = thumb;
        scrollbar.targetGraphic = Fill(thumb, Gold);
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        list.verticalScrollbar = scrollbar;
        list.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }

    private static bool TryLoadImage(Texture2D texture, string png)
    {
        if (string.IsNullOrEmpty(png))
            return false;
        try
        {
            return texture.LoadImage(Convert.FromBase64String(png), markNonReadable: true);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static Button IconButton(string name, Transform parent, Sprite sprite, Color fallbackColor)
    {
        var rect = Rect(name, parent);
        var button = rect.gameObject.AddComponent<Button>();
        var image = rect.gameObject.AddComponent<Image>();
        if (sprite != null)
        {
            image.sprite = sprite;
            image.color = Color.white;
            image.type = Image.Type.Simple;
        }
        else
        {
            image.color = fallbackColor;
        }
        button.targetGraphic = image;
        return button;
    }

    private static void SetCenteredSize(RectTransform rect, Vector2 size, Vector2 anchoredPos)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = anchoredPos;
    }

    private static void SetBottomRightSize(RectTransform rect, Vector2 size, Vector2 anchoredPos)
    {
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.sizeDelta = size;
        rect.anchoredPosition = anchoredPos;
    }

    private static void SetAnchoredSize(RectTransform rect, Vector2 anchor, Vector2 size, Vector2 anchoredPos)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = anchoredPos;
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Place(RectTransform rect, Vector2 min, Vector2 max,
        Vector2 offsetMin = default, Vector2 offsetMax = default)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max) =>
        Place(rect, Vector2.zero, Vector2.one, min, max);

    private static Image Fill(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private static TextMeshProUGUI Text(string name, Transform parent, float size, TextAlignmentOptions align)
    {
        var text = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        text.color = Ink;
        text.fontSize = size;
        text.alignment = align;
        text.richText = false;
        text.raycastTarget = false;
        return text;
    }
}
