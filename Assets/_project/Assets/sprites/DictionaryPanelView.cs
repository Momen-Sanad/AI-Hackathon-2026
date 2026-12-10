using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class DictionaryPanelView : IDisposable
{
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

    public DictionarySketch Sketch { get; }
    public Button SaveDrawing { get; }
    public Button DiscardDrawing { get; }
    public Button RecognizeDrawing { get; }

    public DictionaryPanelView(RectTransform panel, Action<bool> showTab)
    {
        var original = new List<RectTransform>();
        foreach (Transform child in panel)
            if (child is RectTransform rect)
                original.Add(rect);

        // The outer margin and the title are part of the existing parchment image.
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
            var item = entry.GetComponent<LayoutElement>();
            if (!item)
                item = entry.gameObject.AddComponent<LayoutElement>();
            item.preferredHeight = Mathf.Max(height, 96);
        }

        drawPage = Rect("Draw page", panel);
        Place(drawPage, new Vector2(0.11f, 0.15f), new Vector2(0.89f, 0.75f));
        var paper = Rect("Drawing paper", drawPage);
        Stretch(paper, new Vector2(0, 56), Vector2.zero);
        Fill(paper, Gold);
        var surface = Rect("Drawing canvas", paper);
        Stretch(surface, new Vector2(2, 2), new Vector2(-2, -2));
        surface.gameObject.AddComponent<RawImage>();
        Sketch = surface.gameObject.AddComponent<DictionarySketch>();

        var footer = Rect("Drawing actions", drawPage);
        Place(footer, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 44));
        SaveDrawing = Button("Save", footer, Teal);
        Place((RectTransform)SaveDrawing.transform, Vector2.right, Vector2.right,
            new Vector2(-108, 0), new Vector2(0, 44));
        RecognizeDrawing = Button("Recognize", footer, Gold);
        Place((RectTransform)RecognizeDrawing.transform, Vector2.right, Vector2.right,
            new Vector2(-220, 0), new Vector2(-112, 44));
        DiscardDrawing = Button("Discard", footer, Ink);
        Place((RectTransform)DiscardDrawing.transform, Vector2.right, Vector2.right,
            new Vector2(-332, 0), new Vector2(-224, 44));
        drawStatus = Text("Drawing status", footer, 19, TextAlignmentOptions.MidlineLeft);
        Stretch(drawStatus.rectTransform, Vector2.zero, new Vector2(-340, 0));

        dictionaryTab = AddTab("Dictionary", panel, new Vector2(0.92f, 0.70f), () => showTab(false));
        drawTab = AddTab("Draw", panel, new Vector2(0.92f, 0.61f), () => showTab(true));
        ShowTab(false);
    }

    public void ShowTab(bool drawing)
    {
        listPage.gameObject.SetActive(!drawing);
        drawPage.gameObject.SetActive(drawing);
        dictionaryTab.image.color = drawing ? Ink : Teal;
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

    public void AddEntry(DictionaryDrawing entry, Action<TMP_InputField, TMP_Text> editTranslation)
    {
        var row = Rect("Drawing entry", rows);
        row.SetSiblingIndex(1);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 106;
        Fill(row, new Color(0.55f, 0.34f, 0.14f, 0.13f)).raycastTarget = false;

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
    }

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

    private static Button AddTab(string title, Transform parent, Vector2 anchor, Action click)
    {
        var button = Button(title, parent, Ink);
        Place((RectTransform)button.transform, anchor, anchor, new Vector2(0, -23), new Vector2(120, 23));
        button.onClick.AddListener(() => click());
        return button;
    }

    private static Button Button(string name, Transform parent, Color background)
    {
        var rect = Rect(name, parent);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = Fill(rect, background);
        var label = Text("Label", rect, 21, TextAlignmentOptions.Center);
        label.color = Paper;
        label.text = name;
        label.fontStyle = FontStyles.Bold;
        Stretch(label.rectTransform, new Vector2(4, 0), new Vector2(-4, 0));
        return button;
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
