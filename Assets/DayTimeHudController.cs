using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class DayTimeHudController : MonoBehaviour
{
    [Header("Day & Time State")]
    [SerializeField] private int currentDay = 1;
    [SerializeField] private int totalDays = 10;
    [Range(0f, 1f)]
    [SerializeField] private float normalizedDayProgress = 0.08f;

    [Header("Optional Panel Sprite")]
    [SerializeField] private Sprite panelBackgroundSprite;

    [Header("Layout & Position (Top-Left)")]
    [SerializeField] private Vector2 panelSize = new(480f, 175f);
    [SerializeField] private Vector2 topLeftOffset = new(24f, -24f);
    [SerializeField] private Vector2 safeMargin = new(44f, 34f);

    [Header("Testing Shortcuts (Play Mode)")]
    [SerializeField] private bool enableDebugKeys = true;
    [SerializeField] private float debugTimeStep = 0.1f;

    private static readonly Color InkColor = new(0.22f, 0.12f, 0.07f, 1f);
    private static readonly Color PapyrusColor = new(0.90f, 0.81f, 0.62f, 0.95f);
    private static readonly Color GoldColor = new(0.68f, 0.44f, 0.20f, 1f);
    private static readonly Color TealColor = new(0.12f, 0.32f, 0.30f, 1f);
    private static readonly Color TrackColor = new(0.22f, 0.12f, 0.07f, 0.25f);

    private TMP_Text dayText;
    private TMP_Text periodText;
    private Image meterFillImage;

    public int CurrentDay => currentDay;
    public int TotalDays => totalDays;
    public float NormalizedDayProgress => normalizedDayProgress;

    private void Awake()
    {
        BuildHud();
        RefreshUI();
    }

    private void OnValidate()
    {
        totalDays = Mathf.Max(1, totalDays);
        currentDay = Mathf.Clamp(currentDay, 1, totalDays);
        normalizedDayProgress = Mathf.Clamp01(normalizedDayProgress);
        if (dayText != null)
            RefreshUI();
    }

    private void Update()
    {
        if (!enableDebugKeys || Keyboard.current == null)
            return;

        if (Keyboard.current.tKey.wasPressedThisFrame)
            AdvanceTime(debugTimeStep);
        if (Keyboard.current.nKey.wasPressedThisFrame)
            NextDay();
    }

    /// <summary>After the story the days go on without an end, and the label only counts them.</summary>
    public void GoOnForever()
    {
        hasNoEnd = true;
        RefreshUI();
    }

    private bool hasNoEnd;

    public void SetDayAndTime(int day, float progress)
    {
        currentDay = hasNoEnd ? Mathf.Max(1, day) : Mathf.Clamp(day, 1, Mathf.Max(1, totalDays));
        normalizedDayProgress = Mathf.Clamp01(progress);
        RefreshUI();
    }

    public void SetDayProgress(float progress)
    {
        normalizedDayProgress = Mathf.Clamp01(progress);
        RefreshUI();
    }

    public void AdvanceTime(float delta)
    {
        float next = normalizedDayProgress + delta;
        if (next >= 1f)
        {
            normalizedDayProgress = next - Mathf.Floor(next);
            if (hasNoEnd || currentDay < totalDays)
                currentDay++;
            else
                normalizedDayProgress = 1f;
        }
        else
        {
            normalizedDayProgress = Mathf.Clamp01(next);
        }
        RefreshUI();
    }

    public void NextDay()
    {
        if (hasNoEnd || currentDay < totalDays)
            currentDay++;
        normalizedDayProgress = 0.08f;
        RefreshUI();
    }

    private void RefreshUI()
    {
        if (dayText)
            dayText.text = hasNoEnd ? $"Day {currentDay}" : $"Day {currentDay} / {totalDays}";

        if (periodText)
            periodText.text = GetDayPeriod(normalizedDayProgress);

        if (meterFillImage)
            meterFillImage.fillAmount = normalizedDayProgress;
    }

    private static string GetDayPeriod(float progress)
    {
        if (progress < 0.25f)
            return "Morning";
        if (progress < 0.60f)
            return "Day";
        if (progress < 0.82f)
            return "Afternoon";
        return "Night";
    }

    private void BuildHud()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (!canvas)
            canvas = FindFirstObjectByType<Canvas>();
        if (!canvas)
            return;

        RectTransform root = CreateRect("DayTimePanel", canvas.transform);
        root.anchorMin = new Vector2(0f, 1f);
        root.anchorMax = new Vector2(0f, 1f);
        root.pivot = new Vector2(0f, 1f);
        root.sizeDelta = panelSize;
        root.anchoredPosition = topLeftOffset;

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

        // Inner safe area with generous margin away from the ornate border
        RectTransform safeArea = CreateRect("SafeArea", root);
        safeArea.anchorMin = Vector2.zero;
        safeArea.anchorMax = Vector2.one;
        safeArea.offsetMin = new Vector2(safeMargin.x, safeMargin.y);
        safeArea.offsetMax = new Vector2(-safeMargin.x, -safeMargin.y);

        dayText = CreateText("DayText", safeArea, 24f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        dayText.rectTransform.anchorMin = new Vector2(0f, 0.45f);
        dayText.rectTransform.anchorMax = new Vector2(0.58f, 1f);
        dayText.rectTransform.offsetMin = Vector2.zero;
        dayText.rectTransform.offsetMax = Vector2.zero;

        periodText = CreateText("PeriodText", safeArea, 22f, FontStyles.Normal, TextAlignmentOptions.MidlineRight);
        periodText.color = TealColor;
        periodText.rectTransform.anchorMin = new Vector2(0.52f, 0.45f);
        periodText.rectTransform.anchorMax = new Vector2(1f, 1f);
        periodText.rectTransform.offsetMin = Vector2.zero;
        periodText.rectTransform.offsetMax = Vector2.zero;

        RectTransform trackRect = CreateRect("TimeMeterTrack", safeArea);
        trackRect.anchorMin = new Vector2(0f, 0f);
        trackRect.anchorMax = new Vector2(1f, 0.34f);
        trackRect.offsetMin = Vector2.zero;
        trackRect.offsetMax = Vector2.zero;

        Image trackBg = trackRect.gameObject.AddComponent<Image>();
        trackBg.raycastTarget = false;
        trackBg.color = TrackColor;

        RectTransform fillRect = CreateRect("TimeMeterFill", trackRect);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(3f, 3f);
        fillRect.offsetMax = new Vector2(-3f, -3f);

        meterFillImage = fillRect.gameObject.AddComponent<Image>();
        meterFillImage.raycastTarget = false;
        meterFillImage.sprite = GetWhiteSprite();
        meterFillImage.color = GoldColor;
        meterFillImage.type = Image.Type.Filled;
        meterFillImage.fillMethod = Image.FillMethod.Horizontal;
        meterFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        meterFillImage.fillAmount = normalizedDayProgress;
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