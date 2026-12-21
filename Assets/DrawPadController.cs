using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class DrawPadController : MonoBehaviour
{
    [Header("Panels & Buttons")]
    public GameObject drawPanel;
    public GameObject dictionaryPanel;
    public GameObject panelBlocker;
    public Button drawToggleButton;
    public Button clearButton;
    public Button undoButton;
    public Button closeButton;

    [Header("Drawing Area")]
    public RectTransform drawingArea;
    public Camera uiCamera;
    public Color strokeColor = new Color(0.11f, 0.10f, 0.09f, 1f);
    [Range(2f, 20f)]
    public float strokeWidth = 6f;
    public float minPointDistance = 6f;
    public int maxStrokes = 6;

    private readonly List<List<Vector2>> strokes = new List<List<Vector2>>();
    private readonly List<Image> spawnedSegments = new List<Image>();
    private List<Vector2> currentStroke;
    private bool isDrawing;

    public IReadOnlyList<IReadOnlyList<Vector2>> Strokes => strokes;

    private void Awake()
    {
        if (drawToggleButton != null)
            drawToggleButton.onClick.AddListener(OpenDrawPanel);

        if (clearButton != null)
            clearButton.onClick.AddListener(ClearDrawing);

        if (undoButton != null)
            undoButton.onClick.AddListener(UndoLastStroke);

        if (closeButton != null)
            closeButton.onClick.AddListener(CloseDrawPanel);

        if (drawPanel != null)
            drawPanel.SetActive(false);

        if (panelBlocker != null)
            panelBlocker.SetActive(false);
    }

    public void OpenDrawPanel()
    {
        if (panelBlocker != null)
            panelBlocker.SetActive(true);

        if (drawPanel != null)
            drawPanel.SetActive(true);

        if (dictionaryPanel != null)
            dictionaryPanel.SetActive(false);

        if (drawToggleButton != null)
            drawToggleButton.gameObject.SetActive(false);
    }

    public void CloseDrawPanel()
    {
        CancelCurrentStroke();

        if (drawPanel != null)
            drawPanel.SetActive(false);

        if (dictionaryPanel != null)
            dictionaryPanel.SetActive(true);

        if (drawToggleButton != null)
            drawToggleButton.gameObject.SetActive(true);

        if (panelBlocker != null)
            panelBlocker.SetActive(dictionaryPanel != null && dictionaryPanel.activeSelf);
    }

    private void Update()
    {
        if (drawPanel == null || !drawPanel.activeSelf || drawingArea == null)
            return;

        var touch = Touchscreen.current?.primaryTouch;
        var mouse = Mouse.current;
        bool useTouch = touch != null && (touch.press.isPressed || touch.press.wasReleasedThisFrame);
        if (!useTouch && mouse == null)
            return;
        Vector2 screenPos = useTouch ? touch.position.ReadValue() : mouse.position.ReadValue();
        bool pressedThisFrame = useTouch ? touch.press.wasPressedThisFrame : mouse.leftButton.wasPressedThisFrame;
        bool isHeld = useTouch ? touch.press.isPressed : mouse.leftButton.isPressed;
        bool releasedThisFrame = useTouch ? touch.press.wasReleasedThisFrame : mouse.leftButton.wasReleasedThisFrame;

        Vector2 localPoint;
        bool inside = RectTransformUtility.ScreenPointToLocalPointInRectangle(
            drawingArea, screenPos, uiCamera, out localPoint) && drawingArea.rect.Contains(localPoint);

        if (pressedThisFrame)
        {
            if (inside && strokes.Count < maxStrokes)
            {
                isDrawing = true;
                currentStroke = new List<Vector2> { localPoint };
                strokes.Add(currentStroke);
            }
        }
        else if (isHeld && isDrawing && currentStroke != null)
        {
            if (inside)
            {
                Vector2 lastPoint = currentStroke[currentStroke.Count - 1];
                if (Vector2.Distance(lastPoint, localPoint) >= minPointDistance)
                {
                    currentStroke.Add(localPoint);
                    CreateSegment(lastPoint, localPoint);
                }
            }
            else
            {
                isDrawing = false;
                currentStroke = null;
            }
        }
        else if (releasedThisFrame && isDrawing)
        {
            isDrawing = false;
            currentStroke = null;
        }
    }

    private void CreateSegment(Vector2 start, Vector2 end)
    {
        GameObject segObj = new GameObject("StrokeSegment", typeof(RectTransform), typeof(Image));
        RectTransform rt = segObj.GetComponent<RectTransform>();
        rt.SetParent(drawingArea, false);

        Image img = segObj.GetComponent<Image>();
        img.color = strokeColor;
        img.raycastTarget = false;

        Vector2 dir = end - start;
        float length = dir.magnitude;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

        rt.anchoredPosition = (start + end) * 0.5f;
        rt.sizeDelta = new Vector2(length + strokeWidth * 0.5f, strokeWidth);
        rt.localRotation = Quaternion.Euler(0f, 0f, angle);

        spawnedSegments.Add(img);
    }

    private void CancelCurrentStroke()
    {
        isDrawing = false;
        currentStroke = null;
    }

    public void ClearDrawing()
    {
        CancelCurrentStroke();
        strokes.Clear();
        for (int i = 0; i < spawnedSegments.Count; i++)
        {
            if (spawnedSegments[i] != null)
                Destroy(spawnedSegments[i].gameObject);
        }
        spawnedSegments.Clear();
    }

    public void UndoLastStroke()
    {
        CancelCurrentStroke();
        if (strokes.Count == 0) return;

        strokes.RemoveAt(strokes.Count - 1);
        RebuildAllSegments();
    }

    private void RebuildAllSegments()
    {
        for (int i = 0; i < spawnedSegments.Count; i++)
        {
            if (spawnedSegments[i] != null)
                Destroy(spawnedSegments[i].gameObject);
        }
        spawnedSegments.Clear();

        for (int s = 0; s < strokes.Count; s++)
        {
            List<Vector2> pts = strokes[s];
            for (int p = 1; p < pts.Count; p++)
            {
                CreateSegment(pts[p - 1], pts[p]);
            }
        }
    }
}