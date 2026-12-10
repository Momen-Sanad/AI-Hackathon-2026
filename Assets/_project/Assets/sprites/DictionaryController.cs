using System;
using EgyptianVillage;
using EgyptianVillage.AI;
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
    [SerializeField] private GlyphRecognitionModel recognitionModel;

    private static DictionaryController openDictionary;
    private DictionaryPanelView view;
    private DictionaryStorage storage;
    private RectTransform panelRect;
    private RectTransform parentRect;
    private Vector2 originalPosition;
    private Vector3 originalScale;
    private bool loaded;
    private bool loading;
    private bool savingDrawing;
    private bool drawingTab;

    public bool IsOpen => dictionaryPanel && dictionaryPanel.activeInHierarchy;
    public static bool IsAnyOpen => openDictionary && openDictionary.IsOpen;

    public static bool IsPointerOverUI() =>
        EventSystem.current && EventSystem.current.IsPointerOverGameObject();

    private void Awake()
    {
        EnsureRecognitionModel();

        if (dictionaryPanel)
        {
            panelRect = (RectTransform)dictionaryPanel.transform;
            parentRect = (RectTransform)panelRect.parent;
            originalPosition = panelRect.anchoredPosition;
            originalScale = panelRect.localScale;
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

        if (openDictionary && openDictionary != this)
            openDictionary.CloseDictionary();
        dictionaryPanel.SetActive(true);
        openDictionary = this;
        if (view == null)
        {
            var database = new GameObject($"VillageDictionaryStorage-{Guid.NewGuid():N}");
            database.transform.SetParent(transform, false);
            storage = database.AddComponent<DictionaryStorage>();
            view = new DictionaryPanelView(panelRect, ShowTab);
            view.SaveDrawing.onClick.AddListener(SaveDrawing);
            view.DiscardDrawing.onClick.AddListener(DiscardDrawing);
            view.RecognizeDrawing.onClick.AddListener(RecognizeDrawing);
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
        // The tabs extend beyond the right edge of the original panel image.
        float scale = Mathf.Clamp01(Mathf.Min((parentRect.rect.width - 24) / (panelRect.rect.width + 42),
            (parentRect.rect.height - 24) / panelRect.rect.height));
        panelRect.localScale = originalScale * scale;
        panelRect.anchoredPosition = originalPosition - new Vector2(21 * scale, 0);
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

    private void RecognizeDrawing()
    {
        if (savingDrawing || !view.Sketch.HasInk)
            return;

        if (!recognitionModel || !recognitionModel.IsReady)
        {
            view.SetDrawingStatus("Glyph templates are unavailable. Check glyphs_native.json.");
            return;
        }

        try
        {
            SignRecognition result = recognitionModel.Recognize(view.Sketch.GetStrokes());
            string percent = (result.Similarity * 100.0).ToString("F0");

            switch (result.Status)
            {
                case SignMatchStatus.Match:
                    view.SetDrawingStatus("Recognized: " + result.SignId + " (" + percent + "%)");
                    break;
                case SignMatchStatus.PossibleMatch:
                    view.SetDrawingStatus("Possibly " + result.SignId + " (" + percent + "%)");
                    break;
                default:
                    view.SetDrawingStatus("New sign (" + percent + "% match)");
                    break;
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
            view.SetDrawingStatus("Recognition failed. Check the glyph templates.");
        }
    }

    private void EnsureRecognitionModel()
    {
        if (recognitionModel)
            return;

        recognitionModel = FindObjectOfType<GlyphRecognitionModel>();
        if (recognitionModel)
            return;

        var modelObject = new GameObject("Glyph Recognition Model");
        recognitionModel = modelObject.AddComponent<GlyphRecognitionModel>();
    }

    private void UpdateDrawingButtons()
    {
        view.SaveDrawing.interactable = loaded && !savingDrawing && view.Sketch.HasInk;
        view.DiscardDrawing.interactable = !savingDrawing && view.Sketch.HasInk;
        view.RecognizeDrawing.interactable = !savingDrawing && view.Sketch.HasInk && recognitionModel;
    }

    private void AddEntry(DictionaryDrawing entry)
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
        view.AddEntry(entry, SaveTranslation);
    }

    private void OnDestroy()
    {
        if (openDictionary == this)
            openDictionary = null;
        view?.Dispose();
        if (toggleButton)
            toggleButton.onClick.RemoveListener(ToggleDictionary);
        if (view != null)
            view.RecognizeDrawing.onClick.RemoveListener(RecognizeDrawing);
    }
}
