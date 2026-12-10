using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Thoth.AI.Game.Editor
{
    /// <summary>What the scene builders share: simple models, the things a sign can mean, and Inspector fields.</summary>
    internal static class SceneParts
    {
        public const string Materials = "Assets/Scenes/EgyptianVillageAssets/Materials/";
        private const string Props = "Assets/_project/Assets/3d/";

        public static Transform Bread(Transform parent, Vector3 position)
        {
            var bakery = Thing("Bread", parent, position);
            var table = Model("LowPolyDesertBazaarPack_v1.0/FBX/low_table", bakery, Vector3.zero, 1);
            float top = Bounds(table).max.y;
            var crust = Paint("Crust", new Color(0.76f, 0.47f, 0.20f));
            for (int i = 0; i < 3; i++)
                Shape(PrimitiveType.Sphere, bakery, new Vector3(-0.3f + 0.3f * i, top + 0.06f, 0.08f * (i % 2)),
                    new Vector3(0.32f, 0.22f, 0.28f), crust);
            Mark(bakery, "bread");
            return bakery;
        }

        public static Transform SunShrine(Transform parent, Vector3 position)
        {
            var shrine = Thing("Sun shrine", parent, position);
            Shape(PrimitiveType.Cube, shrine, new Vector3(0, 0.5f, 0), new Vector3(0.5f, 1, 0.5f),
                Load<Material>(Materials + "Limestone.mat"));
            var gold = Paint("Sun gold", new Color(1, 0.72f, 0.15f));
            gold.EnableKeyword("_EMISSION");
            gold.SetColor("_EmissionColor", new Color(0.9f, 0.5f, 0.08f));
            Shape(PrimitiveType.Sphere, shrine, new Vector3(0, 1.45f, 0), Vector3.one * 0.85f, gold);
            Mark(shrine, "sun");
            return shrine;
        }

        public static Transform EmptyBowl(Transform parent, Vector3 position)
        {
            var bowl = Thing("Empty bowl", parent, position);
            Shape(PrimitiveType.Cylinder, bowl, new Vector3(0, 0.12f, 0), new Vector3(0.85f, 0.12f, 0.85f),
                Paint("Clay", new Color(0.66f, 0.36f, 0.22f)));
            Shape(PrimitiveType.Cylinder, bowl, new Vector3(0, 0.205f, 0), new Vector3(0.68f, 0.04f, 0.68f),
                Paint("Clay shadow", new Color(0.25f, 0.13f, 0.08f)));
            Mark(bowl, "empty_bowl");
            return bowl;
        }

        public static Transform RowOfJars(Transform parent, Vector3 position, float scale)
        {
            var jars = Thing("Row of jars", parent, position);
            for (int i = 0; i < 4; i++)
                Model("LowPolyDesertOasisPack_v1.0/FBX/clay_jar", jars, new Vector3((-0.9f + 0.6f * i) * scale, 0, 0), scale);
            Mark(jars, "jar_row");
            return jars;
        }

        public static Transform Thing(string name, Transform parent, Vector3 position)
        {
            var thing = new GameObject(name).transform;
            thing.SetParent(parent);
            thing.position = position;
            return thing;
        }

        public static void Mark(Transform thing, string id) =>
            thing.gameObject.AddComponent<ConceptObject>().Configure(id, Bounds(thing.gameObject).max.y);

        public static GameObject Model(string name, Transform parent, Vector3 position, float scale)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Props + name + ".fbx"), parent);
            model.transform.localPosition = position;
            model.transform.localScale *= scale;
            Debug.Log($"[AITest] {name} is {Bounds(model).size} m");
            return model;
        }

        public static void Shape(PrimitiveType type, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            var shape = GameObject.CreatePrimitive(type).transform;
            shape.SetParent(parent, false);
            shape.localPosition = position;
            shape.localScale = size;
            shape.GetComponent<Renderer>().sharedMaterial = material;
        }

        /// <summary>A plain material that is stored inside the scene.</summary>
        public static Material Paint(string name, Color color) =>
            new(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = color };

        public static Bounds Bounds(GameObject thing)
        {
            var parts = thing.GetComponentsInChildren<Renderer>();
            var bounds = parts[0].bounds;
            foreach (var part in parts)
                bounds.Encapsulate(part.bounds);
            return bounds;
        }

        public static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset ? asset : throw new FileNotFoundException(path);
        }

        /// <summary>Sets a private Inspector field.</summary>
        public static void Set(Component component, string field, object value)
        {
            var data = new SerializedObject(component);
            var property = data.FindProperty(field)
                ?? throw new ArgumentException($"{component.GetType().Name} has no field \"{field}\".");
            switch (value)
            {
                case null: property.objectReferenceValue = null; break;
                case UnityEngine.Object reference: property.objectReferenceValue = reference; break;
                case string text: property.stringValue = text; break;
                case float number: property.floatValue = number; break;
                default: throw new ArgumentException($"Unsupported value for \"{field}\".");
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
