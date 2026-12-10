using System;
using System;
using System.Collections.Generic;
using EgyptianVillage.AI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(RawImage))]
internal sealed class DictionarySketch : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler,
    IInitializePotentialDragHandler
{
    private const int Width = 768;
    private const int Height = 320;
    private const int Radius = 3;
    private const int NoPointer = int.MinValue;
    private static readonly Color32 White = new(255, 255, 255, 255);
    private static readonly Color32 Ink = new(45, 28, 20, 255);

    private readonly Color32[] pixels = new Color32[Width * Height];
    private readonly List<Point2D[]> completedStrokes = new();
    private RectTransform rect;
    private Texture2D texture;
    private List<Point2D> activeStroke;
    private int pointer = NoPointer;
    private Vector2Int previous;
    private bool hasPrevious;
    private bool dirty;

    public event Action Changed;
    public bool HasInk { get; private set; }
    public bool Locked { get; set; }

    private void Awake()
    {
        var image = GetComponent<RawImage>();
        rect = image.rectTransform;
        texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
        {
            name = "Dictionary drawing draft",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        image.texture = texture;
        Clear();
    }

    public void Clear()
    {
        Array.Fill(pixels, White);
        completedStrokes.Clear();
        activeStroke = null;
        HasInk = false;
        pointer = NoPointer;
        hasPrevious = false;
        dirty = true;
        Upload();
        Changed?.Invoke();
    }

    public string EncodeDrawing()
    {
        Upload();
        return Convert.ToBase64String(texture.EncodeToPNG());
    }

    /// <summary>
    /// Returns the current drawing as normalized strokes in the 0-to-1 range.
    /// </summary>
    public Point2D[][] GetStrokes()
    {
        var result = new List<Point2D[]>(completedStrokes.Count + 1);

        foreach (Point2D[] stroke in completedStrokes)
        {
            var copy = new Point2D[stroke.Length];
            Array.Copy(stroke, copy, stroke.Length);
            result.Add(copy);
        }

        if (activeStroke != null && activeStroke.Count > 0)
            result.Add(activeStroke.ToArray());

        return result.ToArray();
    }

    public void OnInitializePotentialDrag(PointerEventData data) => data.useDragThreshold = false;

    public void OnPointerDown(PointerEventData data)
    {
        if (Locked || pointer != NoPointer || data.button != PointerEventData.InputButton.Left)
            return;

        pointer = data.pointerId;
        activeStroke = new List<Point2D>();
        hasPrevious = false;
        Paint(data);
    }

    public void OnDrag(PointerEventData data)
    {
        if (!Locked && data.pointerId == pointer)
            Paint(data);
    }

    public void OnPointerUp(PointerEventData data)
    {
        if (data.pointerId != pointer)
            return;

        FinishStroke();
        pointer = NoPointer;
    }

    private void Paint(PointerEventData data)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rect, data.position, data.pressEventCamera, out var position) ||
            !rect.rect.Contains(position))
        {
            hasPrevious = false;
            return;
        }

        var area = rect.rect;
        Vector2Int point = new(
            Mathf.Clamp(
                Mathf.FloorToInt((position.x - area.xMin) / area.width * Width),
                0,
                Width - 1),
            Mathf.Clamp(
                Mathf.FloorToInt((position.y - area.yMin) / area.height * Height),
                0,
                Height - 1));

        activeStroke?.Add(new Point2D(
            (double)point.x / (Width - 1),
            (double)point.y / (Height - 1)));

        if (hasPrevious)
        {
            var delta = point - previous;
            int steps = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y));
            for (int i = 1; i < steps; i++)
                Stamp(Vector2Int.RoundToInt(Vector2.Lerp(previous, point, (float)i / steps)));
        }

        Stamp(point);
        previous = point;
        hasPrevious = true;
        dirty = true;

        if (!HasInk)
        {
            HasInk = true;
            Changed?.Invoke();
        }
    }

    private void FinishStroke()
    {
        if (activeStroke != null && activeStroke.Count > 0)
            completedStrokes.Add(activeStroke.ToArray());

        activeStroke = null;
        hasPrevious = false;
    }

    private void Stamp(Vector2Int point)
    {
        for (int y = Mathf.Max(0, point.y - Radius); y <= Mathf.Min(Height - 1, point.y + Radius); y++)
        for (int x = Mathf.Max(0, point.x - Radius); x <= Mathf.Min(Width - 1, point.x + Radius); x++)
        {
            int dx = x - point.x;
            int dy = y - point.y;
            if (dx * dx + dy * dy <= Radius * Radius)
                pixels[y * Width + x] = Ink;
        }
    }

    private void LateUpdate() => Upload();

    private void Upload()
    {
        if (!dirty)
            return;

        texture.SetPixels32(pixels);
        texture.Apply(false);
        dirty = false;
    }

    private void OnDisable()
    {
        FinishStroke();
        pointer = NoPointer;
    }

    private void OnDestroy() => Destroy(texture);
}
