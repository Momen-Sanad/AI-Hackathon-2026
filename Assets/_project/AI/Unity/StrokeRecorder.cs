using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Remembers the strokes drawn on the team's <see cref="DictionarySketch"/>, which only keeps pixels. Put it
    /// on the same GameObject: Unity sends pointer events to both, and this follows the same rules.
    /// Points use the paper's own units, not texture pixels: the 768 by 320 texture is stretched over a nearly
    /// square sheet, so texture coordinates would squash every sign.
    /// </summary>
    [RequireComponent(typeof(DictionarySketch))]
    public sealed class StrokeRecorder : MonoBehaviour, IStrokeSource, IPointerDownHandler, IDragHandler,
        IPointerUpHandler
    {
        private const int NoPointer = int.MinValue;

        private readonly List<IReadOnlyList<Point>> strokes = new();
        private DictionarySketch sketch;
        private RectTransform paper;
        private List<Point> current;
        private double minPointDistance;
        private int pointer = NoPointer;

        public IReadOnlyList<IReadOnlyList<Point>> Strokes => strokes;
        public event Action Changed;

        public bool Locked
        {
            get => sketch.Locked;
            set => sketch.Locked = value;
        }

        private void Awake()
        {
            sketch = GetComponent<DictionarySketch>();
            paper = (RectTransform)transform;
            minPointDistance = AIData.LoadTuning().Recorder.MinPointDistance;
            sketch.Changed += FollowSketch;
        }

        public void Clear() => sketch.Clear();

        public void OnPointerDown(PointerEventData data)
        {
            if (sketch.Locked || pointer != NoPointer || data.button != PointerEventData.InputButton.Left)
                return;
            pointer = data.pointerId;
            current = null;
            AddPoint(data);
        }

        public void OnDrag(PointerEventData data)
        {
            if (!sketch.Locked && data.pointerId == pointer)
                AddPoint(data);
        }

        public void OnPointerUp(PointerEventData data)
        {
            if (data.pointerId != pointer)
                return;
            EndStroke();
            Changed?.Invoke();
        }

        private void AddPoint(PointerEventData data)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(paper, data.position, data.pressEventCamera,
                    out var position) || !paper.rect.Contains(position))
            {
                // The sketch lifts the pen when the pointer leaves the paper.
                current = null;
                return;
            }

            var point = new Point(position.x - paper.rect.xMin, position.y - paper.rect.yMin);
            if (current == null)
                strokes.Add(current = new List<Point>());
            else if (current[current.Count - 1].DistanceTo(point)
                     < minPointDistance * Mathf.Max(paper.rect.width, paper.rect.height))
                return;
            current.Add(point);
        }

        private void EndStroke()
        {
            pointer = NoPointer;
            current = null;
        }

        private void FollowSketch()
        {
            if (sketch.HasInk)
                return;
            EndStroke();
            strokes.Clear();
            Changed?.Invoke();
        }

        private void OnDisable() => EndStroke();

        private void OnDestroy()
        {
            if (sketch)
                sketch.Changed -= FollowSketch;
        }
    }
}
