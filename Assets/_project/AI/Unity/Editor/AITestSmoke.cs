using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Plays AITest by itself and draws with fake pointer events. EditMode tests cannot see Assembly-CSharp, so
    /// this covers the Unity side. Run it in batch mode, without -nographics and without -quit:
    /// -executeMethod Thoth.AI.Game.Editor.AITestSmoke.Run. Results go to Logs/aitest-smoke.txt and .png.
    /// </summary>
    [InitializeOnLoad]
    public static class AITestSmoke
    {
        private const string Running = "ThothAI.Smoke";
        private const string Report = "Logs/aitest-smoke.txt";
        private static int frames;

        static AITestSmoke()
        {
            // Entering Play mode reloads scripts, so the run continues from here.
            if (SessionState.GetBool(Running, false))
                EditorApplication.update += Step;
        }

        public static void Run()
        {
            Directory.CreateDirectory("Logs");
            File.WriteAllText(Report, "");
            EditorSceneManager.OpenScene(AITestMenu.ScenePath);
            SessionState.SetBool(Running, true);
            EditorApplication.EnterPlaymode();
        }

        private static void Step()
        {
            if (!EditorApplication.isPlaying || ++frames < 10)
                return;

            EditorApplication.update -= Step;
            SessionState.SetBool(Running, false);
            bool passed = false;
            try
            {
                Check();
                passed = true;
                Log("PASSED");
            }
            catch (Exception exception)
            {
                Log("FAILED " + exception);
            }
            if (Application.isBatchMode)
                EditorApplication.Exit(passed ? 0 : 1);
            else
                EditorApplication.ExitPlaymode();
        }

        private static void Check()
        {
            var bench = UnityEngine.Object.FindFirstObjectByType<RecognizerBench>();
            Require(bench, "the bench is in the scene");

            Draw(bench, t => new Vector2(0.2f + 0.6f * t, 0.5f + 0.1f * Mathf.Sin(t * Mathf.PI * 6)));
            Require(bench.Source.Strokes.Count == 1, "one stroke was recorded");
            Require(bench.Verdict.Contains(SeedGlyphs.Wave), "the wave was recognised: " + bench.Verdict);
            Capture(bench);

            // Leaving the paper lifts the pen.
            bench.Source.Clear();
            Require(bench.Source.Strokes.Count == 0, "clearing the sketch clears the strokes");
            Draw(bench, t => new Vector2(0.2f + 0.3f * t, 0.5f + 0.9f * Mathf.Sin(t * Mathf.PI)));
            Require(bench.Source.Strokes.Count == 2, "leaving the paper splits the stroke");

            // An invented sign is learned from one example.
            bench.Source.Clear();
            DrawPlus(bench);
            bench.Speak();
            Require(bench.Verdict.StartsWith("New sign"), "a plus is new: " + bench.Verdict);
            Require(bench.Source.Strokes.Count == 0, "speaking clears the paper");
            DrawPlus(bench);
            bench.Speak();
            Require(bench.Verdict.StartsWith("Confident: p_001"), "the plus is known now: " + bench.Verdict);
        }

        private static void DrawPlus(RecognizerBench bench)
        {
            Draw(bench, t => new Vector2(0.5f, 0.2f + 0.6f * t));
            Draw(bench, t => new Vector2(0.2f + 0.6f * t, 0.5f));
        }

        private static void Draw(RecognizerBench bench, Func<float, Vector2> path)
        {
            const int steps = 60;
            var corners = new Vector3[4];
            ((RectTransform)bench.DrawingPaper.transform).GetWorldCorners(corners);
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            for (int i = 0; i <= steps; i++)
            {
                var at = path((float)i / steps);
                pointer.position = new Vector2(Mathf.LerpUnclamped(corners[0].x, corners[2].x, at.x),
                    Mathf.LerpUnclamped(corners[0].y, corners[2].y, at.y));
                if (i == 0)
                    ExecuteEvents.Execute(bench.DrawingPaper, pointer, ExecuteEvents.pointerDownHandler);
                else
                    ExecuteEvents.Execute(bench.DrawingPaper, pointer, ExecuteEvents.dragHandler);
            }
            ExecuteEvents.Execute(bench.DrawingPaper, pointer, ExecuteEvents.pointerUpHandler);
        }

        private static void Capture(RecognizerBench bench)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            var camera = Camera.main;
            var target = new RenderTexture(1600, 900, 24);
            camera.targetTexture = target;
            bench.Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            bench.Canvas.worldCamera = camera;
            bench.DrawingPaper.SendMessage("LateUpdate");
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            File.WriteAllBytes("Logs/aitest-smoke.png", image.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            bench.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.ForceUpdateCanvases();
        }

        private static void Require(bool condition, string what)
        {
            if (!condition)
                throw new InvalidOperationException("Expected: " + what);
            Log("ok: " + what);
        }

        private static void Log(string line)
        {
            Debug.Log("[AITest] " + line);
            File.AppendAllText(Report, line + "\n");
        }
    }
}
