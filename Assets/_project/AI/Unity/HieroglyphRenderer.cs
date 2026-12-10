using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>Draws stroke data as lines on a canvas, so no hieroglyph font is needed.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HieroglyphRenderer : MaskableGraphic
    {
        private const int CapSides = 8;

        private IReadOnlyList<IReadOnlyList<Point>> strokes = Array.Empty<IReadOnlyList<Point>>();
        private float thickness = 5;

        /// <param name="drawing">Strokes in a 100 by 100 box.</param>
        /// <param name="lineThickness">Line width in canvas pixels.</param>
        public void Show(IReadOnlyList<IReadOnlyList<Point>> drawing, float lineThickness)
        {
            strokes = drawing;
            thickness = lineThickness;
            SetVerticesDirty();
        }

        /// <summary>A drawing moved to the middle of its 100 by 100 box. A wide, flat one lies at the bottom otherwise.</summary>
        public static IReadOnlyList<IReadOnlyList<Point>> Centred(IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            var all = drawing.SelectMany(stroke => stroke).ToList();
            double x = 50 - (all.Min(point => point.X) + all.Max(point => point.X)) / 2;
            double y = 50 - (all.Min(point => point.Y) + all.Max(point => point.Y)) / 2;
            return drawing.Select(stroke => (IReadOnlyList<Point>)stroke
                .Select(point => new Point(point.X + x, point.Y + y)).ToList()).ToList();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var area = rectTransform.rect;
            float scale = Mathf.Min(area.width, area.height) / 100;
            foreach (var stroke in strokes)
            {
                var points = stroke.Select(point => area.center
                    + new Vector2((float)point.X - 50, (float)point.Y - 50) * scale).ToList();
                for (int i = 0; i < points.Count; i++)
                {
                    AddCap(mesh, points[i]);
                    if (i > 0)
                        AddLine(mesh, points[i - 1], points[i]);
                }
            }
        }

        private void AddLine(VertexHelper mesh, Vector2 from, Vector2 to)
        {
            var side = Vector2.Perpendicular((to - from).normalized) * (thickness / 2);
            int first = mesh.currentVertCount;
            AddVertex(mesh, from - side);
            AddVertex(mesh, from + side);
            AddVertex(mesh, to + side);
            AddVertex(mesh, to - side);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }

        /// <summary>A small disc at every point rounds the corners and makes single dots visible.</summary>
        private void AddCap(VertexHelper mesh, Vector2 centre)
        {
            int first = mesh.currentVertCount;
            AddVertex(mesh, centre);
            for (int i = 0; i < CapSides; i++)
            {
                float angle = 2 * Mathf.PI * i / CapSides;
                AddVertex(mesh, centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (thickness / 2));
                mesh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % CapSides);
            }
        }

        private void AddVertex(VertexHelper mesh, Vector2 position) => mesh.AddVert(position, color, Vector2.zero);
    }
}
