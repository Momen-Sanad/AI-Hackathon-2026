using System;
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
    private static readonly Color32 Transparent = new(0, 0, 0, 0);
    private static readonly Color32 Ink = new(45, 28, 20, 255);

    private readonly Color32[] pixels = new Color32[Width * Height];
    private RectTransform rect;
    private Texture2D texture;
    private Texture2D backgroundTexture;
    private int pointer = NoPointer;
    private Vector2Int previous;
    private bool hasPrevious;
    private bool dirty;

    public event Action Changed;
    public bool HasInk { get; private set; }
    public bool Locked { get; set; }

    public void SetBackgroundSprite(Sprite sprite)
    {
        backgroundTexture = sprite != null ? sprite.texture : null;
    }

    private void Awake()
    {
        var image = GetComponent<RawImage>();
        image.color = Color.white;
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
        Array.Fill(pixels, Transparent);
        HasInk = false;
        pointer = NoPointer;
        dirty = true;
        Upload();
        Changed?.Invoke();
    }

    public string EncodeDrawing()
    {
        Upload();

        if (backgroundTexture != null && backgroundTexture.isReadable)
        {
            var merged = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            var bgColors = new Color32[Width * Height];
            for (int y = 0; y < Height; y++)
            {
                float v = (float)y / Mathf.Max(1, Height - 1);
                for (int x = 0; x < Width; x++)
                {
                    float u = (float)x / Mathf.Max(1, Width - 1);
                    Color32 baseCol = backgroundTexture.GetPixelBilinear(u, v);
                    Color32 inkCol = pixels[y * Width + x];
                    float a = inkCol.a / 255f;
                    bgColors[y * Width + x] = Color32.Lerp(baseCol, inkCol, a);
                }
            }
            merged.SetPixels32(bgColors);
            merged.Apply(false);
            byte[] png = merged.EncodeToPNG();
            Destroy(merged);
            return Convert.ToBase64String(png);
        }

        return Convert.ToBase64String(texture.EncodeToPNG());
    }

    public void OnInitializePotentialDrag(PointerEventData data) => data.useDragThreshold = false;

    public void OnPointerDown(PointerEventData data)
    {
        if (Locked || pointer != NoPointer || data.button != PointerEventData.InputButton.Left)
            return;

        pointer = data.pointerId;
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
        if (data.pointerId == pointer)
            pointer = NoPointer;
    }

    private void Paint(PointerEventData data)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, data.position, data.pressEventCamera,
                out var position) || !rect.rect.Contains(position))
        {
            hasPrevious = false;
            return;
        }

        var area = rect.rect;
        Vector2Int point = new(
            Mathf.FloorToInt((position.x - area.xMin) / area.width * Width),
            Mathf.FloorToInt((position.y - area.yMin) / area.height * Height));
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

    private void OnDisable() => pointer = NoPointer;
    private void OnDestroy() => Destroy(texture);
}
