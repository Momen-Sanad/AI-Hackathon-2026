using UnityEngine;
using UnityEngine.UI;

/// <summary>A soft gold halo around the limestone button, drawn with a small UI mesh.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class MainMenuGlow : MaskableGraphic
{
    private const int SegmentsPerCorner = 8;
    private const int VerticesPerRing = 4 * (SegmentsPerCorner + 1);
    private static readonly float[] RingOffsets = { -2f, 3f, 10f, 24f };
    private static readonly float[] RingOpacity = { 0.95f, 0.8f, 0.32f, 0f };

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = rectTransform.rect;
        Vector2 halfSize = rect.size * 0.5f - Vector2.one * 30f;
        float radius = Mathf.Min(39f, halfSize.y);
        Vector2 cornerOffset = halfSize - Vector2.one * radius;

        for (int ring = 0; ring < RingOffsets.Length; ring++)
        {
            Color tint = color;
            tint.a *= RingOpacity[ring];
            for (int corner = 0; corner < 4; corner++)
            {
                float middle = (corner + 0.5f) * Mathf.PI * 0.5f;
                Vector2 center = rect.center + new Vector2(
                    Mathf.Sign(Mathf.Cos(middle)) * cornerOffset.x,
                    Mathf.Sign(Mathf.Sin(middle)) * cornerOffset.y);
                for (int segment = 0; segment <= SegmentsPerCorner; segment++)
                {
                    float angle = (corner + segment / (float)SegmentsPerCorner) * Mathf.PI * 0.5f;
                    Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    mesh.AddVert(center + direction * (radius + RingOffsets[ring]), tint, Vector2.zero);
                }
            }
        }

        for (int ring = 0; ring < RingOffsets.Length - 1; ring++)
        {
            for (int i = 0; i < VerticesPerRing; i++)
            {
                int inner = ring * VerticesPerRing + i;
                int next = ring * VerticesPerRing + (i + 1) % VerticesPerRing;
                mesh.AddTriangle(inner, next, inner + VerticesPerRing);
                mesh.AddTriangle(next, next + VerticesPerRing, inner + VerticesPerRing);
            }
        }
    }
}
