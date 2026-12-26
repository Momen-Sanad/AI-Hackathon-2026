using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using static Thoth.AI.Game.Editor.SceneParts;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Makes the prefab with the things for the words house, door, jar, road, field and book. AIWorld puts it in the
    /// scene when the game starts, so no scene file has to change. The positions are for the village market.
    /// </summary>
    public static class LearningThingsMenu
    {
        private const string Folder = "Assets/_project/AI/Data/Resources/ThothAI/";
        private const string Paints = "Assets/_project/AI/Villagers/";
        private const string Prefab = Folder + "MarketThings.prefab";
        private const string Bazaar = "LowPolyDesertBazaarPack_v1.0/FBX/";
        private const string Oasis = "LowPolyDesertOasisPack_v1.0/FBX/";
        private const string Egypt = "LowPolyEgyptPack_v1.0/FBX/";

        [MenuItem("Thoth AI/Rebuild the things for the newer words")]
        public static void Build()
        {
            var root = new GameObject("Things for the newer words").transform;
            House(root, new Vector3(-4.6f, 0, 4.4f));
            Jar(root, new Vector3(-3.1f, 0, 4.65f));
            Road(root, new Vector3(-3.35f, 0, 8.15f));
            Field(root, new Vector3(-5.25f, 0, -3.95f));
            Book(root, new Vector3(-3.65f, 0, 1.65f));
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, Prefab);
            Object.DestroyImmediate(root.gameObject);
            AssetDatabase.SaveAssets();
        }

        /// <summary>A small storehouse with a wooden door. Clicking the door means the door, the rest means the house.</summary>
        private static void House(Transform parent, Vector3 position)
        {
            var house = Thing("Storehouse", parent, position);
            var walls = Model(Egypt + "mudbrick_house", house, Vector3.zero, 0.5f);
            walls.transform.rotation = Quaternion.identity;
            var bounds = Bounds(walls);
            house.gameObject.AddComponent<ConceptObject>().Configure("house", bounds.size.y * 1.5f, 1.3f);
            Obstacle(house, bounds);

            var door = Thing("Storehouse door", parent, new Vector3(bounds.center.x, 0, bounds.min.z));
            var frame = Colour("Thing Limestone", new Color(0.86f, 0.77f, 0.60f));
            var wood = Colour("Thing Wood", new Color(0.36f, 0.21f, 0.11f));
            var bronze = Colour("Thing Bronze", new Color(0.80f, 0.58f, 0.22f));
            Shape(PrimitiveType.Cube, door, new Vector3(0, 0.62f, 0), new Vector3(0.92f, 1.24f, 0.10f), frame);
            for (int i = 0; i < 3; i++)
                Shape(PrimitiveType.Cube, door, new Vector3(-0.23f + 0.23f * i, 0.55f, -0.07f), new Vector3(0.21f, 1.05f, 0.08f), wood);
            Shape(PrimitiveType.Cube, door, new Vector3(0, 0.78f, -0.12f), new Vector3(0.66f, 0.07f, 0.03f), bronze);
            Shape(PrimitiveType.Sphere, door, new Vector3(0.24f, 0.52f, -0.13f), Vector3.one * 0.09f, bronze);
            door.gameObject.AddComponent<ConceptObject>().Configure("door", 1.2f, 0.6f);
            NoColliders(house);
            NoColliders(door);
        }

        /// <summary>One tall jar, alone and far from the row of jars that means "many".</summary>
        private static void Jar(Transform parent, Vector3 position)
        {
            var jar = Thing("Tall jar", parent, position);
            var clay = Model(Oasis + "clay_jar", jar, Vector3.zero, 1);
            clay.transform.localScale = Vector3.Scale(clay.transform.localScale, new Vector3(1.05f, 1.05f, 1.05f));
            var bounds = Bounds(clay);
            float top = bounds.max.y;
            Shape(PrimitiveType.Cylinder, jar, new Vector3(0, top + 0.09f, 0), new Vector3(0.24f, 0.11f, 0.24f),
                Colour("Thing Clay", new Color(0.62f, 0.33f, 0.20f)));
            Shape(PrimitiveType.Cylinder, jar, new Vector3(0, top + 0.21f, 0), new Vector3(0.36f, 0.025f, 0.36f),
                Colour("Thing Clay", new Color(0.62f, 0.33f, 0.20f)));
            jar.gameObject.AddComponent<ConceptObject>().Configure("single_jar", top + 0.3f, 0.8f);
            Obstacle(jar, bounds);
            NoColliders(jar);
        }

        /// <summary>The caravan road, marked with two rows of stones and a few shrubs, like the hieroglyph.</summary>
        private static void Road(Transform parent, Vector3 position)
        {
            var road = Thing("Caravan road mark", parent, position);
            road.transform.localRotation = Quaternion.Euler(0, 90, 0);
            var stone = Colour("Thing Limestone", new Color(0.86f, 0.77f, 0.60f));
            var paving = Colour("Thing Path", new Color(0.93f, 0.80f, 0.58f));
            Shape(PrimitiveType.Cube, road, new Vector3(0, 0.005f, 0), new Vector3(2.6f, 0.03f, 0.75f), paving);
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 6; i++)
                Shape(PrimitiveType.Cube, road, new Vector3(-1.1f + 0.44f * i, 0.05f, 0.42f * side),
                    new Vector3(0.36f, 0.09f, 0.10f), stone);
            for (int i = 0; i < 3; i++)
                Model(Oasis + "dry_bush", road, new Vector3(-0.9f + 0.9f * i, 0, i % 2 == 0 ? -0.62f : 0.62f), 0.32f);
            road.gameObject.AddComponent<ConceptObject>().Configure("path", 0.3f, 1.2f);
            NoColliders(road);
        }

        /// <summary>A strip of dark soil with a row of plants.</summary>
        private static void Field(Transform parent, Vector3 position)
        {
            var field = Thing("Garden plot", parent, position);
            Shape(PrimitiveType.Cube, field, new Vector3(0, 0.04f, 0), new Vector3(2.3f, 0.10f, 0.85f),
                Colour("Thing Soil", new Color(0.30f, 0.19f, 0.12f)));
            for (int i = 0; i < 5; i++)
                Model(Egypt + "papyrus_reeds", field, new Vector3(-0.9f + 0.45f * i, 0.08f, 0), 0.5f);
            var bounds = Bounds(field.gameObject);
            field.gameObject.AddComponent<ConceptObject>().Configure("plants", bounds.max.y, 1.1f);
            Obstacle(field, bounds);
            NoColliders(field);
        }

        /// <summary>A papyrus scroll on a low table, half unrolled.</summary>
        private static void Book(Transform parent, Vector3 position)
        {
            var book = Thing("Papyrus scroll", parent, position);
            var table = Model(Bazaar + "low_table", book, Vector3.zero, 1);
            float top = Bounds(table).max.y;
            var paper = Colour("Thing Papyrus", new Color(0.96f, 0.88f, 0.66f));
            var ink = Colour("Thing Ink", new Color(0.16f, 0.10f, 0.08f));
            var cord = Colour("Thing Cord", new Color(0.72f, 0.20f, 0.14f));
            Shape(PrimitiveType.Cube, book, new Vector3(0, top + 0.015f, 0), new Vector3(0.62f, 0.02f, 0.42f), paper);
            for (int i = 0; i < 4; i++)
                Shape(PrimitiveType.Cube, book, new Vector3(-0.18f + 0.12f * i, top + 0.03f, 0), new Vector3(0.035f, 0.01f, 0.30f), ink);
            foreach (float side in new[] { -0.36f, 0.36f })
            {
                Roll(book, new Vector3(side, top + 0.09f, 0), 0.17f, 0.25f, paper);
                Roll(book, new Vector3(side, top + 0.09f, 0), 0.185f, 0.025f, cord);
            }
            var bounds = Bounds(book.gameObject);
            book.gameObject.AddComponent<ConceptObject>().Configure("scroll", bounds.max.y * 1.2f, 0.9f);
            Obstacle(book, bounds);
            NoColliders(book);
        }

        private static void Roll(Transform parent, Vector3 position, float width, float halfLength, Material material)
        {
            Shape(PrimitiveType.Cylinder, parent, position, new Vector3(width, halfLength, width), material);
            parent.GetChild(parent.childCount - 1).localRotation = Quaternion.Euler(90, 0, 0);
        }

        /// <summary>The player clicks the ground to walk, so the things must not catch those clicks.</summary>
        private static void NoColliders(Transform thing)
        {
            foreach (var part in thing.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(part);
        }

        private static void Obstacle(Transform thing, Bounds bounds)
        {
            var obstacle = thing.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = bounds.center - thing.position;
            obstacle.size = bounds.size;
            obstacle.carving = true;
        }

        /// <summary>A prefab can only use materials that are files.</summary>
        private static Material Colour(string name, Color color)
        {
            string path = $"{Paints}{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material)
                return material;
            material = Paint(name, color);
            material.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
