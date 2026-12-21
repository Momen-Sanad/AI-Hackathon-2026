using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ResourceMetersController : MonoBehaviour
{
    [Header("Grammery (Food / Rations)")]
    [SerializeField] private float grammery = 80f;
    [SerializeField] private float maxGrammery = 100f;

    [Header("Maat (Balance / Harmony)")]
    [SerializeField] private float maat = 80f;
    [SerializeField] private float maxMaat = 100f;

    [Header("Optional Sprites")]
    [SerializeField] private Sprite panelBackgroundSprite;
    [SerializeField] private Sprite grammeryIconSprite;
    [SerializeField] private Sprite maatIconSprite;

    [Header("Layout & Position (Bottom-Right)")]
    [SerializeField] private Vector2 panelSize = new(340f, 156f);
    [SerializeField] private Vector2 bottomRightOffset = new(-24f, 24f);
    [SerializeField] [Min(0.2f)] private float panelScale = 1.35f;
    [SerializeField] private Vector2 safeMargin = new(48f, 34f);
    [SerializeField] private bool showNumericValues = true;

    private static readonly Color InkColor = new(0.22f, 0.12f, 0.07f, 1f);
    private static readonly Color PapyrusColor = new(0.90f, 0.81f, 0.62f, 0.95f);
    private static readonly Color GrammeryColor = new(0.75f, 0.45f, 0.16f, 1f);
    private static readonly Color MaatColor = new(0.12f, 0.44f, 0.42f, 1f);
    private static readonly Color TrackColor = new(0.22f, 0.12f, 0.07f, 0.25f);

    private RectTransform rootRect;
    private Image grammeryFillImage;
    private TMP_Text grammeryValueText;
    private Image maatFillImage;
    private TMP_Text maatValueText;

    public float Grammery => grammery;
    public float MaxGrammery => maxGrammery;
    public float Maat => maat;
    public float MaxMaat => maxMaat;

    private void Awake()
    {
        BuildPanel();
        RefreshUI();
    }

    private void OnValidate()
    {
        maxGrammery = Mathf.Max(1f, maxGrammery);
        maxMaat = Mathf.Max(1f, maxMaat);
        panelScale = Mathf.Max(0.2f, panelScale);
        grammery = Mathf.Clamp(grammery, 0f, maxGrammery);
        maat = Mathf.Clamp(maat, 0f, maxMaat);

        if (rootRect != null)
        {
            rootRect.sizeDelta = panelSize;
            rootRect.anchoredPosition = bottomRightOffset;
            rootRect.localScale = Vector3.one * panelScale;
        }

        if (grammeryFillImage != null || maatFillImage != null)
            RefreshUI();
    }

    public void SetGrammery(float value)
    {
        grammery = Mathf.Clamp(value, 0f, maxGrammery);
        RefreshUI();
    }

    public void ModifyGrammery(float delta)
    {
        SetGrammery(grammery + delta);
    }

    public void SetMaat(float value)
    {
        maat = Mathf.Clamp(value, 0f, maxMaat);
        RefreshUI();
    }

    public void ModifyMaat(float delta)
    {
        SetMaat(maat + delta);
    }

    private void RefreshUI()
    {
        if (grammeryFillImage)
            grammeryFillImage.fillAmount = Mathf.Clamp01(grammery / maxGrammery);

        if (grammeryValueText)
        {
            grammeryValueText.gameObject.SetActive(showNumericValues);
            grammeryValueText.text = $"{Mathf.RoundToInt(grammery)}/{Mathf.RoundToInt(maxGrammery)}";
        }

        if (maatFillImage)
            maatFillImage.fillAmount = Mathf.Clamp01(maat / maxMaat);

        if (maatValueText)
        {
            maatValueText.gameObject.SetActive(showNumericValues);
            maatValueText.text = $"{Mathf.RoundToInt(maat)}/{Mathf.RoundToInt(maxMaat)}";
        }
    }

    private void BuildPanel()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (!canvas)
            canvas = FindFirstObjectByType<Canvas>();
        if (!canvas)
            return;

        RectTransform root = CreateRect("ResourcesPanel", canvas.transform);
        rootRect = root;
        root.anchorMin = new Vector2(1f, 0f);
        root.anchorMax = new Vector2(1f, 0f);
        root.pivot = new Vector2(1f, 0f);
        root.sizeDelta = panelSize;
        root.anchoredPosition = bottomRightOffset;
        root.localScale = Vector3.one * panelScale;

        Image panelBg = root.gameObject.AddComponent<Image>();
        panelBg.raycastTarget = false;
        if (panelBackgroundSprite != null)
        {
            panelBg.sprite = panelBackgroundSprite;
            panelBg.color = Color.white;
            panelBg.type = Image.Type.Simple;
        }
        else
        {
            panelBg.color = PapyrusColor;
        }

        RectTransform safeArea = CreateRect("SafeArea", root);
        safeArea.anchorMin = Vector2.zero;
        safeArea.anchorMax = Vector2.one;
        safeArea.offsetMin = new Vector2(safeMargin.x, safeMargin.y);
        safeArea.offsetMax = new Vector2(-safeMargin.x, -safeMargin.y);

        VerticalLayoutGroup vLayout = safeArea.gameObject.AddComponent<VerticalLayoutGroup>();
        vLayout.padding = new RectOffset(0, 0, 0, 0);
        vLayout.spacing = 8f;
        vLayout.childControlWidth = true;
        vLayout.childControlHeight = true;
        vLayout.childForceExpandWidth = true;
        vLayout.childForceExpandHeight = true;

        CreateMeterRow(
            safeArea,
            "Granary (preview)",
            grammeryIconSprite,
            GrammeryColor,
            out grammeryFillImage,
            out grammeryValueText);

        CreateMeterRow(
            safeArea,
            "Ma'at (preview)",
            maatIconSprite,
            MaatColor,
            out maatFillImage,
            out maatValueText);
    }

    private void CreateMeterRow(
        Transform parent,
        string label,
        Sprite iconSprite,
        Color defaultFillColor,
        out Image fillImage,
        out TMP_Text valueText)
    {
        RectTransform row = CreateRect($"{label}Row", parent);

        float textLeftOffset = 0f;
        if (iconSprite != null)
        {
            RectTransform iconRect = CreateRect($"{label}Icon", row);
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.sizeDelta = new Vector2(38f, 38f);
            iconRect.anchoredPosition = new Vector2(0f, 0f);

            Image iconImg = iconRect.gameObject.AddComponent<Image>();
            iconImg.sprite = iconSprite;
            iconImg.color = Color.white;
            iconImg.raycastTarget = false;

            textLeftOffset = 44f;
        }

        TMP_Text nameText = CreateText($"{label}Label", row, 20f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        nameText.text = label;
        nameText.textWrappingMode = TextWrappingModes.NoWrap;
        nameText.enableAutoSizing = true;
        nameText.fontSizeMin = 13f;
        nameText.fontSizeMax = 20f;
        nameText.rectTransform.anchorMin = new Vector2(0f, 0.48f);
        nameText.rectTransform.anchorMax = new Vector2(0.74f, 1f);
        nameText.rectTransform.offsetMin = new Vector2(textLeftOffset, 0f);
        nameText.rectTransform.offsetMax = new Vector2(-4f, 0f);

        valueText = CreateText($"{label}Value", row, 18f, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        valueText.textWrappingMode = TextWrappingModes.NoWrap;
        valueText.enableAutoSizing = true;
        valueText.fontSizeMin = 13f;
        valueText.fontSizeMax = 18f;
        valueText.rectTransform.anchorMin = new Vector2(0.70f, 0.48f);
        valueText.rectTransform.anchorMax = new Vector2(1f, 1f);
        valueText.rectTransform.offsetMin = Vector2.zero;
        valueText.rectTransform.offsetMax = Vector2.zero;

        RectTransform trackRect = CreateRect($"{label}Track", row);
        trackRect.anchorMin = new Vector2(0f, 0f);
        trackRect.anchorMax = new Vector2(1f, 0.40f);
        trackRect.offsetMin = new Vector2(textLeftOffset, 2f);
        trackRect.offsetMax = Vector2.zero;

        Image trackBg = trackRect.gameObject.AddComponent<Image>();
        trackBg.raycastTarget = false;
        trackBg.color = TrackColor;

        RectTransform fillRect = CreateRect($"{label}Fill", trackRect);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(2f, 2f);
        fillRect.offsetMax = new Vector2(-2f, -2f);

        fillImage = fillRect.gameObject.AddComponent<Image>();
        fillImage.raycastTarget = false;
        fillImage.sprite = GetWhiteSprite();
        fillImage.color = defaultFillColor;
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static TMP_Text CreateText(string name, Transform parent, float fontSize, FontStyles style, TextAlignmentOptions alignment)
    {
        var rect = CreateRect(name, parent);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.alignment = alignment;
        text.color = InkColor;
        text.raycastTarget = false;
        return text;
    }

    private static Sprite cachedWhiteSprite;
    private static Sprite GetWhiteSprite()
    {
        if (cachedWhiteSprite == null)
        {
            Texture2D tex = Texture2D.whiteTexture;
            cachedWhiteSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }
        return cachedWhiteSprite;
    }
}