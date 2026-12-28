using TMPro;
using Thoth.AI;
using Thoth.AI.Game;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class MainMenuController : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler
{
    private const float LastRemovalEnd = 0.72f;
    private const float RemovalDuration = 0.28f;
    private const float RevealDuration = 1f - LastRemovalEnd;
    private const float RevealStagger = 0.035f;

    [SerializeField] private Button playButton;
    [SerializeField] private Image buttonBase, buttonBackground, fadeOverlay;
    [SerializeField] private CanvasGroup buttonGlow;
    [SerializeField] private MainMenuParticles buttonParticles;
    [SerializeField] private Sprite normalSprite, pressedSprite;
    [SerializeField] private TMP_Text hieroglyphText, arabicText, arabicTitle;
    [SerializeField] private RectTransform safeArea;
    [Tooltip("The stone with the logo and the title. It stands on the lower edge and shrinks on a very wide screen.")]
    [SerializeField] private RectTransform stela;
    [SerializeField] private string gameplayScene = "EgyptianVillage";
    [SerializeField, Min(0.3f)] private float translationDuration = 1.5f;
    [Tooltip("Temporary visual placeholder; linguistically unverified.")]
    [SerializeField] private string hieroglyphLabel = "𓋴𓃀𓄿";

    private float progress, highlightProgress, pressProgress, fadeProgress;
    private float lastLabelProgress = float.NaN;
    private bool hovered, pressed, loading, loadIssued, touchOnly, hasHieroglyphs;
    private Rect lastSafeArea;
    private Vector2Int lastScreen;

    private void Awake()
    {
        arabicText.text = ArabicText.ToVisual("ابدأ");
        arabicTitle.text = ArabicText.ToVisual("تحوت وماعت");
        hieroglyphText.text = hieroglyphLabel;
        hasHieroglyphs = hieroglyphText.font.HasCharacters(hieroglyphLabel, out uint[] _, true, false);
        touchOnly = Mouse.current == null && Touchscreen.current != null;
        progress = touchOnly ? translationDuration : 0;
        SetAlpha(hieroglyphText, 1f);
        SetAlpha(arabicText, 1f);
        hieroglyphText.OnPreRenderText += FadeHieroglyphs;
        arabicText.OnPreRenderText += FadeArabic;
        hieroglyphText.ForceMeshUpdate();
        arabicText.ForceMeshUpdate();
        playButton.onClick.AddListener(Play);
        var canvas = safeArea.GetComponentInParent<Canvas>();
        if (canvas && canvas.rootCanvas.TryGetComponent(out CanvasScaler scaler))
            Portrait.Watch(scaler);
        ApplyVisuals();
        UpdateSafeArea();
    }

    private void Update()
    {
        UpdateSafeArea();
        float dt = Time.unscaledDeltaTime;
        progress = Mathf.MoveTowards(progress, touchOnly || hovered ? translationDuration : 0f, dt);
        highlightProgress = Mathf.MoveTowards(highlightProgress, hovered && !touchOnly ? 1f : 0f, dt / 0.15f);
        pressProgress = Mathf.MoveTowards(pressProgress, pressed ? 1f : 0f, dt / 0.08f);
        ApplyVisuals();
        if (!loading || loadIssued) return;
        fadeProgress = Mathf.MoveTowards(fadeProgress, 1f, dt / 0.6f);
        SetAlpha(fadeOverlay, fadeProgress);
        if (fadeProgress >= 1f)
        {
            loadIssued = true;
            SceneManager.LoadScene(gameplayScene);
        }
    }

    private void ApplyVisuals()
    {
        if (progress != lastLabelProgress)
        {
            lastLabelProgress = progress;
            FadeHieroglyphs(hieroglyphText.textInfo);
            FadeArabic(arabicText.textInfo);
            hieroglyphText.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
            arabicText.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
        }
        buttonBase.sprite = pressed ? pressedSprite : normalSprite;
        float highlight = pressed || touchOnly ? 0f : Ease(highlightProgress);
        SetAlpha(buttonBackground, highlight);
        // Upright the whole stone is small, and the button must still be large enough for a thumb.
        playButton.transform.localScale = Vector3.one * (Mathf.Lerp(1f, 0.97f, Ease(pressProgress)) * (Portrait.IsOn ? 1.2f : 1f));
        if (buttonGlow)
        {
            buttonGlow.alpha = Mathf.Lerp(0.45f, 1f, highlight) * Mathf.Lerp(1f, 0.65f, pressProgress);
            buttonGlow.transform.localScale = playButton.transform.localScale;
        }
        if (buttonParticles)
            buttonParticles.SetHovered(hovered && !touchOnly && !loading);
    }

    private void FadeHieroglyphs(TMP_TextInfo info)
    {
        float time = progress / translationDuration;
        int visibleCount = CountVisible(info);
        int rank = 0;
        for (int i = info.characterCount - 1; i >= 0; i--)
        {
            TMP_CharacterInfo character = info.characterInfo[i];
            if (!character.isVisible) continue;
            float start = RemovalStart(rank++, visibleCount);
            float alpha = hasHieroglyphs ? 1f - Ease((time - start) / RemovalDuration) : 0f;
            SetCharacterAlpha(info, character, alpha);
        }
    }

    private void FadeArabic(TMP_TextInfo info)
    {
        float time = progress / translationDuration;
        TMP_TextInfo outgoing = hieroglyphText.textInfo;
        int outgoingCount = CountVisible(outgoing);
        float previousStart = -RevealStagger;

        // Arabic is already in visual left-to-right order. Each letter can appear once the
        // outgoing glyphs occupying its horizontal bounds have finished fading.
        for (int i = info.characterCount - 1; i >= 0; i--)
        {
            TMP_CharacterInfo character = info.characterInfo[i];
            if (!character.isVisible) continue;
            float start = Mathf.Min(LastRemovalEnd, previousStart + RevealStagger);
            int rank = 0;
            for (int j = outgoing.characterCount - 1; j >= 0; j--)
            {
                TMP_CharacterInfo glyph = outgoing.characterInfo[j];
                if (!glyph.isVisible) continue;
                float removalEnd = RemovalStart(rank++, outgoingCount) + RemovalDuration;
                if (glyph.bottomLeft.x < character.topRight.x && glyph.topRight.x > character.bottomLeft.x)
                    start = Mathf.Max(start, removalEnd);
            }
            previousStart = start;
            float alpha = hasHieroglyphs ? Ease((time - start) / RevealDuration) : 1f;
            SetCharacterAlpha(info, character, alpha);
        }
    }

    private static int CountVisible(TMP_TextInfo info)
    {
        int count = 0;
        for (int i = 0; i < info.characterCount; i++)
            if (info.characterInfo[i].isVisible) count++;
        return count;
    }

    private static float RemovalStart(int rank, int count) =>
        rank * (LastRemovalEnd - RemovalDuration) / Mathf.Max(1, count - 1);

    private static void SetCharacterAlpha(TMP_TextInfo info, TMP_CharacterInfo character, float alpha)
    {
        Color32[] colors = info.meshInfo[character.materialReferenceIndex].colors32;
        for (int vertex = character.vertexIndex; vertex < character.vertexIndex + 4; vertex++)
            colors[vertex].a = (byte)Mathf.RoundToInt(alpha * 255f);
    }

    private void OnDestroy()
    {
        hieroglyphText.OnPreRenderText -= FadeHieroglyphs;
        arabicText.OnPreRenderText -= FadeArabic;
    }

    private static float Ease(float value) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(value));

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        Color color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }

    private void UpdateSafeArea()
    {
        Rect area = Screen.safeArea;
        var size = new Vector2Int(Screen.width, Screen.height);
        if (size.x == 0 || size.y == 0 || (area == lastSafeArea && size == lastScreen)) return;
        lastSafeArea = area;
        lastScreen = size;
        safeArea.anchorMin = new Vector2(area.xMin / size.x, area.yMin / size.y);
        safeArea.anchorMax = new Vector2(area.xMax / size.x, area.yMax / size.y);
        safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
    }

    // After the canvas has taken over a new window size, which is later than UpdateSafeArea.
    private void LateUpdate()
    {
        if (!stela)
            return;
        float fit = Mathf.Min(1, safeArea.rect.height / stela.rect.height);
        if (Portrait.IsOn)
            fit = Mathf.Min(fit, safeArea.rect.width / stela.rect.width);
        stela.localScale = Vector3.one * fit;
    }

    private static bool IsTouch(PointerEventData eventData) =>
        eventData is UnityEngine.InputSystem.UI.ExtendedPointerEventData extended &&
        extended.pointerType == UnityEngine.InputSystem.UI.UIPointerType.Touch;

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (loading || IsTouch(eventData)) return;
        touchOnly = false;
        hovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!IsTouch(eventData)) hovered = false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (loading || eventData.button != PointerEventData.InputButton.Left) return;
        pressed = true;
        if (IsTouch(eventData) && Mouse.current == null) touchOnly = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) pressed = false;
    }

    private void Play()
    {
        if (loading) return;
        loading = true;
        pressed = false;
        playButton.interactable = false;
        fadeOverlay.raycastTarget = true;
    }
}
