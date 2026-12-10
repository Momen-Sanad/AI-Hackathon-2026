using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Thoth.AI.Game.Editor
{
    public static class AITestMenu
    {
        public const string ScenePath = "Assets/Scenes/AITest.unity";
        private const string TemplatesPath = "Assets/_project/AI/Data/Resources/ThothAI/glyph_templates.json";

        [MenuItem("Thoth AI/Rebuild AITest scene")]
        public static void BuildScene()
        {
            if (!Application.isBatchMode && (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()
                || File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Rebuild AITest",
                    "This replaces AITest.unity. Changes made to it by hand will be lost.", "Rebuild", "Cancel")))
                return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            camera.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
            camera.GetComponent<Camera>().backgroundColor = new Color(0.24f, 0.17f, 0.12f);
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            new GameObject("Recognizer Bench", typeof(RecognizerBench));

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        [MenuItem("Thoth AI/Reset glyph templates to the seeds")]
        private static void ResetTemplates()
        {
            if (!EditorUtility.DisplayDialog("Reset glyph templates",
                    "This deletes every drawing recorded with F8. It cannot be undone.", "Reset", "Cancel"))
                return;
            File.WriteAllText(TemplatesPath, GlyphTemplateFile.Write(SeedGlyphs.Create()));
            AssetDatabase.ImportAsset(TemplatesPath);
        }
    }
}
