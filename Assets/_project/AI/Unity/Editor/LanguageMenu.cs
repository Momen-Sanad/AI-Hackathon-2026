using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EgyptianVillage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Thoth.AI.Game.Editor.SceneParts;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Makes the village speak Egyptian: everybody and everything with an English text in the scene gets the tokens of
    /// world_texts.json instead, and the plaques of the library get hieroglyphs. It can run again on a newer version of
    /// the scene. English that changed there is kept in world_texts.json, so nothing the team wrote is lost.
    /// </summary>
    public static class LanguageMenu
    {
        private const string Folder = "Assets/_project/AI/Signs/";
        private const string LetteringEnd = " Lettering";
        /// <summary>Lifts the label of a villager off the face and the pointing arm, in metres.</summary>
        private const float AboveHead = 0.9f;
        private static readonly Color Lettering = new Color32(246, 218, 154, 255);

        [MenuItem("Thoth AI/Apply no-shared-language")]
        public static void Apply()
        {
            if (!Application.isBatchMode && (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()
                || !EditorUtility.DisplayDialog("Apply no-shared-language",
                    "This changes EgyptianVillage.unity. Villagers, scrolls and plaques will use hieroglyphs. Their "
                    + "English goes to world_texts.json.", "Apply", "Cancel")))
                return;

            var scene = EditorSceneManager.OpenScene(VillageMenu.ScenePath);
            var texts = AIData.LoadWorldTexts();
            var english = All<IsInteractable>().Where(item => item is InteractableVillager or InteractableObject).ToList();
            var missing = english.Where(item => texts.Find(item.DisplayName) == null).ToList();
            if (missing.Count > 0)
            {
                // Nothing has changed yet.
                string names = string.Join("\n\n", missing.Select(item => $"{item.DisplayName}: {EnglishOf(item)}"));
                const string advice = "The scene has new texts. Give each of them an entry with tokens in "
                    + "world_texts.json, then run this again.\n\n";
                if (Application.isBatchMode)
                    throw new InvalidOperationException(advice + names);
                EditorUtility.DisplayDialog("Apply no-shared-language", advice + names, "OK");
                return;
            }

            foreach (var item in english)
            {
                var text = texts.Find(item.DisplayName);
                if (EnglishOf(item) != text.MeaningEnglish)
                {
                    AIData.SaveMeaning(text.Name, EnglishOf(item));
                    Debug.LogWarning($"[Language] The English of \"{text.Name}\" changed. Check that its tokens in "
                        + "world_texts.json still fit.");
                }
                Replace(item);
            }

            var player = All<VillageInteractionUI>().First();
            var parchment = new SerializedObject(player).FindProperty("parchment").objectReferenceValue;
            foreach (var scroll in All<GlyphScroll>())
                Set(scroll, "parchment", parchment);
            foreach (var villager in All<GlyphSpeechVillager>())
            {
                string place = texts.Find(villager.DisplayName).Place;
                Set(villager, "place", place == null ? null : VillageMenu.Find(place).transform);
            }
            foreach (var sign in texts.Signs)
                Letter(sign);

            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Language] {english.Count} texts became hieroglyphs");
        }

        /// <summary>Words in the dictionary stay known, so a fresh start needs an empty one.</summary>
        [MenuItem("Thoth AI/Empty the player's dictionary")]
        public static void EmptyDictionary()
        {
            string path = PlayModeCheck.DictionaryPath;
            string backup = Path.ChangeExtension(path, ".backup.json");
            if (!File.Exists(path))
                EditorUtility.DisplayDialog("Empty the player's dictionary", "It is empty already.", "OK");
            else if (EditorUtility.DisplayDialog("Empty the player's dictionary",
                         $"The village forgets which words you know. The old dictionary is kept as\n{backup}", "Empty", "Cancel"))
            {
                File.Delete(backup);
                File.Move(path, backup);
            }
        }

        [MenuItem("Thoth AI/Empty the player's dictionary", true)]
        private static bool CanEmptyDictionary() => !Application.isPlaying;

        private static IEnumerable<T> All<T>() where T : Component =>
            SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));

        private static string EnglishOf(IsInteractable item) => new SerializedObject(item)
            .FindProperty(item is InteractableVillager ? "dialogue" : "text").stringValue;

        private static void Replace(IsInteractable old)
        {
            string name = old.DisplayName;
            float height = new SerializedObject(old).FindProperty("labelHeight").floatValue;
            var thing = old.gameObject;
            bool speaks = old is InteractableVillager;
            if (speaks)
                GiveBody(old.transform);
            UnityEngine.Object.DestroyImmediate(old);
            IsInteractable now = speaks ? thing.AddComponent<GlyphSpeechVillager>() : thing.AddComponent<GlyphScroll>();
            Set(now, "displayName", name);
            Set(now, "labelHeight", height + (speaks ? AboveHead : 0));
        }

        /// <summary>
        /// The team's villager is one solid piece. This one looks the same, stands in the same place, and has arms
        /// that can point. The object with the interaction moves over as it is.
        /// </summary>
        private static void GiveBody(Transform interaction)
        {
            var old = interaction.parent;
            if (old.GetComponent<VillagerBody>())
                return;
            var body = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(VillagerMenu.Villager), old.parent);
            body.name = old.name;
            body.transform.localScale = Vector3.one * (old.localScale.y / VillagerRig.Scale);
            // The team's model looks backwards along its own forward axis.
            body.transform.SetPositionAndRotation(new Vector3(old.position.x, Bounds(old.gameObject).min.y, old.position.z),
                Quaternion.Euler(0, old.eulerAngles.y + 180, 0));
            body.transform.SetSiblingIndex(old.GetSiblingIndex());
            interaction.SetParent(body.transform, true);
            Debug.Log($"[Language] {body.name} stands at {body.transform.position}");
            UnityEngine.Object.DestroyImmediate(old.gameObject);
        }

        // ---------------------------------------------------------------- Plaques

        /// <summary>Gives a plaque a copy of the team's material with hieroglyphs. The team's own files stay as they are.</summary>
        private static void Letter(WorldSign sign)
        {
            string name = sign.Name.Replace(LetteringEnd, "");
            var original = Load<Material>(Materials + name + ".mat");
            Directory.CreateDirectory(Folder);
            string picture = $"{Folder}{name}.png";
            File.WriteAllBytes(picture, Picture(sign.Signs, original.mainTexture.width, original.mainTexture.height));
            AssetDatabase.ImportAsset(picture);

            string path = $"{Folder}{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(original) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.CopyPropertiesFromMaterial(original);
            foreach (string texture in new[] { "_BaseMap", "_MainTex" })
                material.SetTexture(texture, Load<Texture2D>(picture));
            VillageMenu.Find(sign.Name).GetComponent<Renderer>().sharedMaterial = material;
        }

        /// <summary>The signs in the middle of a blue plaque with a gold border, like the team's.</summary>
        private static byte[] Picture(IReadOnlyList<Concept> signs, int width, int height)
        {
            var ground = (Color)new Color32(24, 56, 67, 255);
            var border = (Color)new Color32(190, 141, 70, 255);
            float size = 0.62f * height;
            float gap = 0.45f * height;
            float left = (width - signs.Count * size - (signs.Count - 1) * gap) / 2;
            var lines = new List<(Vector2 from, Vector2 to)>();
            for (int i = 0; i < signs.Count; i++)
            {
                var corner = new Vector2(left + i * (size + gap), (height - size) / 2);
                foreach (var stroke in HieroglyphRenderer.Centred(signs[i].Hieroglyph))
                {
                    var points = stroke.Select(p => corner + new Vector2((float)p.X, (float)p.Y) * size / 100).ToList();
                    for (int p = 0; p < points.Count; p++)
                        lines.Add((points[Math.Max(0, p - 1)], points[p]));
                }
            }

            float pen = 0.024f * height;
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var at = new Vector2(x + 0.5f, y + 0.5f);
                float edge = Mathf.Min(Mathf.Min(at.x, width - at.x), Mathf.Min(at.y, height - at.y));
                var color = Color.Lerp(border, ground, Mathf.Clamp01(Mathf.Abs(edge - 9.5f) - 1));
                float away = lines.Min(line => Distance(at, line.from, line.to));
                picture.SetPixel(x, y, Color.Lerp(Lettering, color, Mathf.Clamp01(away - pen + 0.5f)));
            }
            byte[] png = picture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(picture);
            return png;
        }

        private static float Distance(Vector2 point, Vector2 from, Vector2 to)
        {
            var line = to - from;
            float along = line.sqrMagnitude > 0 ? Mathf.Clamp01(Vector2.Dot(point - from, line) / line.sqrMagnitude) : 0;
            return Vector2.Distance(point, from + along * line);
        }
    }
}
