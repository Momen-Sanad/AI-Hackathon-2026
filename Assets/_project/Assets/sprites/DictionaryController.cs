using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class DictionaryController : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject dictionaryPanel;
    [SerializeField] private Button toggleButton;

    [Header("Custom UI Sprites")]
    [SerializeField] private Sprite drawCustomBackgroundSprite;
    [SerializeField] private Sprite drawPaperSprite;
    [SerializeField] private Sprite dictionaryTabSprite;
    [SerializeField] private Sprite drawTabSprite;
    [SerializeField] private Sprite saveButtonSprite;
    [SerializeField] private Sprite discardButtonSprite;

    private static DictionaryController openDictionary;
    private DictionaryPanelView view;
    private DictionaryStorage storage;
    private RectTransform panelRect;
    private RectTransform parentRect;
    private Vector2 originalPosition;
    private Vector3 originalScale;
    private Vector2 originalSize;
    // Whether the panel is laid out for a phone held upright.
    private bool upright;
    private bool loaded;
    private bool loading;
    private bool savingDrawing;
    private bool drawingTab;
    private Tween panelFade;
    private Tween discoveryFlash;
    private Tween discoveryPulse;
    private Vector3 discoveryBaseScale;
    internal RectTransform IconRect => toggleButton ? (RectTransform)toggleButton.transform : null;
    private Color discoveryBaseColor;

    public bool IsOpen => dictionaryPanel && dictionaryPanel.activeInHierarchy;
    public static bool IsAnyOpen => openDictionary && openDictionary.IsOpen;
    public static void CloseOpen()
    {
        if (openDictionary)
            openDictionary.CloseDictionary();
    }

    public static bool IsPointerOverUI() =>
        EventSystem.current && EventSystem.current.IsPointerOverGameObject();

    private void Awake()
    {
        if (dictionaryPanel)
        {
            panelRect = (RectTransform)dictionaryPanel.transform;
            parentRect = (RectTransform)panelRect.parent;
            originalPosition = panelRect.anchoredPosition;
            originalScale = panelRect.localScale;
            originalSize = panelRect.sizeDelta;
            var canvas = panelRect.GetComponentInParent<Canvas>(true);
            if (canvas && canvas.rootCanvas.TryGetComponent(out CanvasScaler scaler))
                Thoth.AI.Game.Portrait.Watch(scaler);
            dictionaryPanel.SetActive(false);
        }

        if (toggleButton)
            toggleButton.onClick.AddListener(ToggleDictionary);
    }

    public void ToggleDictionary()
    {
        if (IsOpen)
            CloseDictionary();
        else
            OpenDictionary();
    }

    public void OpenDictionary()
    {
        if (!dictionaryPanel || IsOpen)
            return;

        Thoth.AI.Game.AIWorld.Instance?.Pad.Close();
        Thoth.AI.Game.AIWorld.Instance?.Scroll.Close();
        Thoth.AI.Game.AIWorld.Instance?.PlayOpen();
        if (openDictionary && openDictionary != this)
            openDictionary.CloseDictionary();
        dictionaryPanel.SetActive(true);
        openDictionary = this;
        var group = dictionaryPanel.GetComponent<CanvasGroup>();
        if (!group)
            group = dictionaryPanel.AddComponent<CanvasGroup>();
        panelFade?.Kill();
        group.alpha = 0;
        panelFade = DOTween.To(() => group.alpha, value => group.alpha = value, 1, 0.2f)
            .SetUpdate(true).SetLink(dictionaryPanel);
        if (view == null)
        {
            var database = new GameObject($"VillageDictionaryStorage-{Guid.NewGuid():N}");
            database.transform.SetParent(transform, false);
            storage = database.AddComponent<DictionaryStorage>();

            var customSprites = new DictionaryPanelView.CustomSprites
            {
                drawBackground = drawCustomBackgroundSprite,
                drawPaper = drawPaperSprite,
                dictionaryTab = dictionaryTabSprite,
                drawTab = drawTabSprite,
                saveButton = saveButtonSprite,
                discardButton = discardButtonSprite
            };

            view = new DictionaryPanelView(panelRect, ShowTab, customSprites);
            view.SaveDrawing.onClick.AddListener(SaveDrawing);
            view.DiscardDrawing.onClick.AddListener(DiscardDrawing);
            view.Sketch.Changed += UpdateDrawingButtons;
        }
        FitPanel();
        ShowTab(false);
        LoadDictionary();
    }

    public void CloseDictionary()
    {
        if (!IsOpen)
            return;

        var system = EventSystem.current;
        if (system && system.currentSelectedGameObject
            && system.currentSelectedGameObject.transform.IsChildOf(panelRect))
            system.SetSelectedGameObject(null);
        panelFade?.Kill();
        Thoth.AI.Game.AIWorld.Instance?.PlayClose();
        dictionaryPanel.SetActive(false);
        if (openDictionary == this)
            openDictionary = null;
    }

    private void Update()
    {
        if (!IsOpen)
            return;
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            CloseDictionary();
        else
            FitPanel();
    }

    private void FitPanel()
    {
        if (upright != Thoth.AI.Game.Portrait.IsOn && view != null)
        {
            upright = !upright;
            view.Stand(upright);
            if (!upright)
                panelRect.sizeDelta = originalSize;
        }
        if (upright)
        {
            FitUpright();
            return;
        }
        float scale = Mathf.Clamp01(Mathf.Min((parentRect.rect.width - 24) / (panelRect.rect.width + 42),
            (parentRect.rect.height - 24) / panelRect.rect.height));
        panelRect.localScale = originalScale * scale;
        panelRect.anchoredPosition = originalPosition - new Vector2(21 * scale, 0);
    }

    /// <summary>A tall panel between the day, the book's own picture and the bar, with its tab above it.</summary>
    private void FitUpright()
    {
        const float width = 600, tab = 96;
        var world = Thoth.AI.Game.AIWorld.Instance;
        float bar = world && world.Bar ? world.Bar.Top : 0;
        var room = parentRect.rect.size;
        // The picture that closes the dictionary stays free above the panel.
        float low = bar + 8, high = room.y - Thoth.AI.Game.Portrait.TeamBand - tab;
        float scale = Mathf.Min(1, (room.x - 24) / width);
        float height = Mathf.Clamp((high - low) / scale, 1, 900);
        panelRect.sizeDelta = new Vector2(width, height);
        panelRect.localScale = originalScale * scale;
        panelRect.anchoredPosition = new Vector2(originalPosition.x, (low + high - room.y) / 2);
    }

    private void ShowTab(bool draw)
    {
        drawingTab = draw;
        view.ShowTab(draw);
        UpdateDrawingButtons();
    }

    private void LoadDictionary()
    {
        if (loaded || loading)
            return;

        loading = true;
        view.SetDictionaryStatus("Loading drawings…");
        storage.Load((entries, error) =>
        {
            if (!this)
                return;
            loading = false;
            loaded = string.IsNullOrEmpty(error);
            view.SetDictionaryStatus(error);
            view.SetDrawingStatus(loaded ? "" : "Reopen the dictionary to retry loading.");
            if (loaded && entries != null)
            {
                entries.Sort((a, b) => a.createdAt.CompareTo(b.createdAt));
                foreach (var entry in entries)
                    AddEntry(entry);
                if (IsOpen && !drawingTab)
                    view.ScrollToNewest();
            }
            UpdateDrawingButtons();
        });
    }

    private void SaveDrawing()
    {
        if (!loaded || savingDrawing || !view.Sketch.HasInk)
            return;

        var entry = new DictionaryDrawing
        {
            id = Guid.NewGuid().ToString("N"),
            createdAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            png = view.Sketch.EncodeDrawing(),
            translation = ""
        };
        savingDrawing = true;
        view.Sketch.Locked = true;
        view.SetDrawingStatus("Saving…");
        UpdateDrawingButtons();
        storage.Add(entry, error =>
        {
            if (!this)
                return;
            savingDrawing = false;
            view.Sketch.Locked = false;
            view.SetDrawingStatus(error);
            if (string.IsNullOrEmpty(error))
            {
                view.Sketch.Clear();
                AddEntry(entry);
                if (IsOpen)
                {
                    ShowTab(false);
                    view.ScrollToNewest();
                }
            }
            UpdateDrawingButtons();
        });
    }

    private void DiscardDrawing()
    {
        if (savingDrawing)
            return;
        view.Sketch.Clear();
        if (loaded)
            view.SetDrawingStatus("");
    }

    private void UpdateDrawingButtons()
    {
        view.SaveDrawing.interactable = loaded && !savingDrawing && view.Sketch.HasInk;
        view.DiscardDrawing.interactable = !savingDrawing && view.Sketch.HasInk;
    }

    private void AddEntry(DictionaryDrawing entry, bool newlyDiscovered = false)
    {
        bool writing = false;
        void SaveTranslation(TMP_InputField field, TMP_Text status)
        {
            if (writing || entry.translation == field.text)
                return;

            string text = field.text;
            writing = true;
            status.text = "Saving…";
            storage.SetTranslation(entry.id, text, error =>
            {
                if (!this || !field)
                    return;
                writing = false;
                if (string.IsNullOrEmpty(error))
                {
                    entry.translation = text;
                    status.text = "Saved";
                    if (!field.isFocused && field.text != text)
                        SaveTranslation(field, status);
                }
                else
                    status.text = "Couldn’t save. Select the field and try again.";
            });
        }
        view.AddEntry(entry, SaveTranslation, newlyDiscovered);
    }

    internal void AddExternal(DictionaryDrawing entry)
    {
        if (loaded) AddEntry(entry, newlyDiscovered: true);
    }

    internal void PulseDiscovery()
    {
        if (!toggleButton || !toggleButton.targetGraphic)
            return;
        var graphic = toggleButton.targetGraphic;
        if (discoveryPulse != null && discoveryPulse.IsActive())
        {
            discoveryPulse.Kill();
            toggleButton.transform.localScale = discoveryBaseScale;
        }
        else
            discoveryBaseScale = toggleButton.transform.localScale;
        discoveryPulse = DOTween.Sequence().Append(toggleButton.transform.DOScale(discoveryBaseScale * 1.14f, 0.16f))
            .Append(toggleButton.transform.DOScale(discoveryBaseScale, 0.25f)).SetUpdate(true).SetLink(toggleButton.gameObject);
        if (discoveryFlash != null && discoveryFlash.IsActive())
            discoveryFlash.Kill();
        else
            discoveryBaseColor = graphic.color;
        graphic.color = new Color(1, 0.78f, 0.3f);
        discoveryFlash = DOTween.To(() => graphic.color, value => graphic.color = value, discoveryBaseColor, 0.8f)
            .SetUpdate(true).SetLink(toggleButton.gameObject);
    }

    private void OnDestroy()
    {
        panelFade?.Kill();
        discoveryFlash?.Kill();
        discoveryPulse?.Kill();
        if (openDictionary == this)
            openDictionary = null;
        view?.Dispose();
        if (toggleButton)
            toggleButton.onClick.RemoveListener(ToggleDictionary);
    }
}
