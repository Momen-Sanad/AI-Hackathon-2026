using System;
using System.Collections.Generic;
using EgyptianVillage.AI;
using UnityEngine;

namespace EgyptianVillage
{
    public sealed class GlyphRecognitionModel : MonoBehaviour
    {
        [Serializable]
        private sealed class TemplateDocument
        {
            public TemplateEntry[] templates;
        }

        [Serializable]
        private sealed class TemplateEntry
        {
            public string signId;
            public StrokeEntry[] strokes;
        }

        [Serializable]
        private sealed class StrokeEntry
        {
            public PointEntry[] points;
        }

        [Serializable]
        private sealed class PointEntry
        {
            public float x;
            public float y;
        }

        [SerializeField] private TextAsset templateJson;

        private PointCloudRecognizer recognizer;

        public bool IsReady => recognizer != null && recognizer.TemplateCount > 0;

        private void Awake()
        {
            if (!templateJson)
                templateJson = Resources.Load<TextAsset>("glyphs_native");

            if (!templateJson)
            {
                Debug.LogError("Could not find glyphs_native.json in a Resources folder.", this);
                return;
            }

            try
            {
                recognizer = LoadTemplates(templateJson);
                if (!IsReady)
                    throw new FormatException("The template file contains no usable sign examples.");
            }
            catch (Exception exception)
            {
                Debug.LogError("Could not load glyph templates: " + exception.Message, this);
            }
        }

        public SignRecognition Recognize(IList<Point2D[]> strokes)
        {
            if (!IsReady)
                throw new InvalidOperationException("The glyph recognizer has not been initialized.");

            return recognizer.Recognize(strokes);
        }

        private static PointCloudRecognizer LoadTemplates(TextAsset jsonAsset)
        {
            TemplateDocument document = JsonUtility.FromJson<TemplateDocument>(jsonAsset.text);
            if (document == null || document.templates == null)
                throw new FormatException("The JSON must contain a templates array.");

            var result = new PointCloudRecognizer();

            foreach (TemplateEntry template in document.templates)
            {
                if (template == null || string.IsNullOrWhiteSpace(template.signId) ||
                    template.strokes == null)
                    continue;

                var strokes = new List<Point2D[]>();

                foreach (StrokeEntry stroke in template.strokes)
                {
                    if (stroke == null || stroke.points == null || stroke.points.Length == 0)
                        continue;

                    var points = new Point2D[stroke.points.Length];
                    for (int i = 0; i < stroke.points.Length; i++)
                    {
                        PointEntry point = stroke.points[i];
                        if (point == null)
                            throw new FormatException("A glyph template contains a null point.");
                        points[i] = new Point2D(point.x, point.y);
                    }

                    strokes.Add(points);
                }

                if (strokes.Count > 0)
                    result.AddTemplate(template.signId, strokes);
            }

            return result;
        }
    }
}