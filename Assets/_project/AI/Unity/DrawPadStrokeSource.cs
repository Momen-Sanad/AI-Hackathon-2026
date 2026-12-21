using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Reads the strokes of Rana's <see cref="DrawPadController"/>. The pad stores every click on screen, even on
    /// its own buttons, so ink outside the paper is dropped here. It also shows no mark for a single dot, so this
    /// draws one: the sun sign needs it.
    /// </summary>
    [RequireComponent(typeof(DrawPadController))]
    public sealed class DrawPadStrokeSource : MonoBehaviour, IStrokeSource
    {
        private static readonly Point[][] DotMark = { new[] { new Point(50, 50) } };

        private readonly List<GameObject> dots = new();
        private DrawPadController pad;
        private (int strokes, int points) seen;

        public event Action Changed;

        public IReadOnlyList<IReadOnlyList<Point>> Strokes
        {
            get
            {
                var paper = pad.drawingArea.rect;
                return StrokeClip.Inside(pad.Strokes.Select(stroke => (IReadOnlyList<Point>)stroke
                        .Select(point => new Point(point.x, point.y)).ToList()).ToList(),
                    paper.xMin, paper.yMin, paper.xMax, paper.yMax);
            }
        }

        public bool Locked
        {
            get => !pad.enabled;
            set => pad.enabled = !value;
        }

        private void Awake() => pad = GetComponent<DrawPadController>();

        public void Clear()
        {
            pad.ClearDrawing();
            Refresh();
        }

        // The pad raises no events. It changes during Update, and a stroke is finished when the button is up.
        private void LateUpdate()
        {
            if (Mouse.current?.leftButton.isPressed != true && Touchscreen.current?.primaryTouch.press.isPressed != true)
                Refresh();
        }

        private void Refresh()
        {
            var now = (pad.Strokes.Count, pad.Strokes.Sum(stroke => stroke.Count));
            if (now == seen)
                return;
            seen = now;

            foreach (var dot in dots)
                Destroy(dot);
            dots.Clear();
            foreach (var stroke in Strokes.Where(stroke => stroke.Count == 1))
                DrawDot(stroke[0]);
            Changed?.Invoke();
        }

        private void DrawDot(Point at)
        {
            var rect = UIKit.Rect("Dot", pad.drawingArea);
            rect.sizeDelta = Vector2.one * pad.strokeWidth * 2;
            rect.localPosition = new Vector3((float)at.X, (float)at.Y);
            var mark = rect.gameObject.AddComponent<HieroglyphRenderer>();
            mark.color = pad.strokeColor;
            mark.raycastTarget = false;
            mark.Show(DotMark, pad.strokeWidth * 1.6f);
            dots.Add(rect.gameObject);
        }
    }
}
