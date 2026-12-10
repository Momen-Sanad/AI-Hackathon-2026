using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// AITest only, opened with F7: draw on the left and see the recognizer's live scores on the right. It also records new
    /// templates into glyph_templates.json (Editor only). It builds its own UI, like the team's other panels.
    /// </summary>
    public sealed class RecognizerBench : MonoBehaviour
    {
        private const int Rows = 5;
        private static readonly Color Ink = new(0.22f, 0.12f, 0.07f);
        private static readonly Color Paper = new(0.95f, 0.87f, 0.68f);
        private static readonly Color Grey = new(0.55f, 0.52f, 0.47f);
        private static readonly Color Amber = new(0.86f, 0.56f, 0.16f);
        private static readonly Color Gold = new(0.93f, 0.73f, 0.20f);

        private readonly List<(TMP_Text label, Image bar)> rows = new();
        private Tuning tuning;
        private List<GlyphTemplates> templates;
        private PDollarRecognizer recognizer;
        private StrokeRecorder recorder;
        private TMP_Text verdict;
        private TMP_Text recording;
        private int chosen;

        public Canvas Canvas { get; private set; }

        public bool IsOpen
        {
            get => Canvas.gameObject.activeSelf;
            set => Canvas.gameObject.SetActive(value);
        }

        public IStrokeSource Source => recorder;
        public GameObject DrawingPaper => recorder.gameObject;
        public string Verdict => verdict.text;

        private void Awake()
        {
            tuning = AIData.LoadTuning();
            templates = AIData.LoadTemplates();
            recognizer = new PDollarRecognizer(tuning.Recognizer, templates);
            BuildUI();
            recorder.Changed += ShowScores;
            ShowScores();
            IsOpen = false;
        }

        private void OnDestroy()
        {
            if (recorder)
                recorder.Changed -= ShowScores;
        }

        private void Update()
        {
            if (Keyboard.current is not { } keys)
                return;
            if (keys.f7Key.wasPressedThisFrame)
                IsOpen = !IsOpen;
            if (!IsOpen)
                return;
            if (keys.enterKey.wasPressedThisFrame)
                Speak();
            else if (keys.backspaceKey.wasPressedThisFrame)
                recorder.Clear();
            else if (keys.tabKey.wasPressedThisFrame)
                ChooseNext();
            else if (keys.f8Key.wasPressedThisFrame)
                RecordTemplate();
        }

        /// <summary>Scores while drawing never teach anything. Speaking does: an unknown drawing becomes a sign.</summary>
        public void Speak()
        {
            var result = recognizer.Identify(recorder.Strokes);
            recorder.Clear();
            ShowRows(result.Ranked);
            verdict.text = result.Level switch
            {
                RecognitionLevel.NoInk => "Draw something first.",
                RecognitionLevel.NewGlyph => $"New sign! Remembered as {result.GlyphId}.",
                _ => $"{result.Level}: {result.GlyphId} ({Percent(result.BestScore)})"
            };
        }

        private void ShowScores()
        {
            var ranked = recognizer.Recognize(recorder.Strokes);
            ShowRows(ranked);
            if (ranked.Count == 0)
                verdict.text = "Draw a sign.";
            else if (ranked[0].Score < tuning.Recognizer.NewGlyphThreshold)
                verdict.text = "Not a known sign. Press Enter to invent it.";
            else
                verdict.text = $"Looks like {ranked[0].GlyphId}. Press Enter to say it.";
            ShowChoice("");
        }

        private void ShowRows(IReadOnlyList<GlyphScore> ranked)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                bool used = i < ranked.Count;
                float score = used ? (float)ranked[i].Score : 0;
                rows[i].label.text = used ? $"{ranked[i].GlyphId}   {Percent(score)}" : "";
                rows[i].bar.rectTransform.anchorMax = new Vector2(score, 1);
                rows[i].bar.color = score >= tuning.Recognizer.ConfidentThreshold ? Gold
                    : score >= tuning.Recognizer.NewGlyphThreshold ? Amber : Grey;
            }
        }

        private void ChooseNext()
        {
            chosen = (chosen + 1) % templates.Count;
            ShowChoice("");
        }

        private void ShowChoice(string message) =>
            recording.text = $"Tab: choose sign   F8: save drawing as <b>{templates[chosen].Id}</b> " +
                $"({templates[chosen].Drawings.Count} saved)   Backspace: clear\n{message}";

        private void RecordTemplate()
        {
#if UNITY_EDITOR
            var drawing = recorder.Strokes.Select(stroke => (IReadOnlyList<Point>)stroke.ToList()).ToList();
            if (!recognizer.AddTemplate(templates[chosen].Id, drawing))
            {
                ShowChoice("Draw something first.");
                return;
            }
            templates[chosen].Drawings.Add(GlyphTemplateFile.FitToBox(drawing));
            AIData.SaveTemplates(templates);
            recorder.Clear();
            ShowChoice("Saved in glyph_templates.json.");
#else
            ShowChoice("Templates can only be recorded in the Editor.");
#endif
        }

        private static string Percent(double score) => score.ToString("0.00", CultureInfo.InvariantCulture);

        private void BuildUI()
        {
            Canvas = new GameObject("Recognizer Bench UI").AddComponent<Canvas>();
            Canvas.transform.SetParent(transform, false);
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 30;
            var scaler = Canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.5f;
            Canvas.gameObject.AddComponent<GraphicRaycaster>();

            // Covers the village and catches its clicks.
            Rect("Background", Canvas.transform, Vector2.zero, Vector2.one).gameObject.AddComponent<Image>().color =
                new Color(0.24f, 0.17f, 0.12f);
            var sheet = Rect("Drawing paper", Canvas.transform, new Vector2(0.04f, 0.16f), new Vector2(0.48f, 0.90f));
            sheet.gameObject.AddComponent<RawImage>();
            sheet.gameObject.AddComponent<DictionarySketch>();
            recorder = sheet.gameObject.AddComponent<StrokeRecorder>();

            var panel = Rect("Scores", Canvas.transform, new Vector2(0.52f, 0.16f), new Vector2(0.96f, 0.90f));
            panel.gameObject.AddComponent<Image>().color = Paper;
            verdict = Text("Verdict", panel, new Vector2(0.05f, 0.82f), new Vector2(0.95f, 0.97f), 30);
            verdict.fontStyle = FontStyles.Bold;
            for (int i = 0; i < Rows; i++)
            {
                float top = 0.78f - i * 0.15f;
                var label = Text("Sign", panel, new Vector2(0.05f, top - 0.065f), new Vector2(0.95f, top), 24);
                var track = Rect("Track", panel, new Vector2(0.05f, top - 0.115f), new Vector2(0.95f, top - 0.07f));
                track.gameObject.AddComponent<Image>().color = new Color(Ink.r, Ink.g, Ink.b, 0.15f);
                rows.Add((label, Rect("Bar", track, Vector2.zero, Vector2.up).gameObject.AddComponent<Image>()));
            }
            recording = Text("Recording", Canvas.transform, new Vector2(0.04f, 0.03f), new Vector2(0.96f, 0.13f), 22);
            recording.color = Paper;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static TMP_Text Text(string name, Transform parent, Vector2 min, Vector2 max, float size)
        {
            var text = Rect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.color = Ink;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.raycastTarget = false;
            return text;
        }
    }
}
