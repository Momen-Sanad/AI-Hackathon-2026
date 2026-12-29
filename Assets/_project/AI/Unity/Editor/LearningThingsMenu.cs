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
        private const string Models = "Assets/_project/Assets/3d/DeirElMedina/Prefabs/";
        private const string Prefab = Folder + "MarketThings.prefab";
        private const string Bazaar = "LowPolyDesertBazaarPack_v1.0/FBX/";
        private const string Oasis = "LowPolyDesertOasisPack_v1.0/FBX/";
        private const string Egypt = "LowPolyEgyptPack_v1.0/FBX/";

        [MenuItem("Thoth AI/Rebuild the things for the newer words")]
        public static void Build()
        {
            var root = new GameObject("Things for the newer words").transform;
            // A small storehouse with a red door. Clicking the door means the door, the rest means the house.
            var house = Place("Storehouse", "Storehouse", root, new Vector3(-4.6f, 0, 4.4f), 180);
            Mark(house, "house", 2.44f, 1.3f, new Vector3(1.7f, 1.62f, 1.6f));
            Mark(Place("Storehouse door", "Storehouse Door", root, new Vector3(-4.6f, 0, 3.6f), 180), "door", 1.4f, 0.6f);
            // One tall jar, alone and far from the row of jars that means "many".
            Mark(Place("Tall jar", "Tall Jar", root, new Vector3(-3.1f, 0, 4.65f), 0), "single_jar", 1.3f, 0.8f, new Vector3(0.84f, 1, 0.8f));
            // A piece of the road between two rows of stones and a few plants, like the hieroglyph.
            Mark(Place("Caravan road mark", "Road Mark", root, new Vector3(-3.35f, 0, 8.15f), 90), "path", 0.3f, 1.2f);
            Mark(Place("Garden plot", "Garden Plot", root, new Vector3(-1.8f, 0, -2.2f), 0), "plants", 1.1f, 1.1f, new Vector3(2.3f, 1.4f, 0.85f));
            // A papyrus roll on a low table, half open.
            Mark(Place("Papyrus scroll", "Scroll Table", root, new Vector3(-3.65f, 0, 1.65f), 180), "scroll", 0.73f, 0.9f, new Vector3(1, 0.6f, 1));
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, Prefab);
            Object.DestroyImmediate(root.gameObject);
            AssetDatabase.SaveAssets();
        }

        private const string MorePrefab = Folder + "MoreThings.prefab";

        /// <summary>
        /// The things for the words that come after the story. They stand in the middle here: places.json says where each
        /// one goes, so another village needs only other numbers.
        /// </summary>
        [MenuItem("Thoth AI/Rebuild the things for the words after the story")]
        public static void BuildMore()
        {
            var root = new GameObject("Things for the words after the story").transform;
            Tree(root);
            StoneBlock(root);
            Fire(root);
            Channel(root);
            Night(root);
            Load(root);
            Village(root);
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, MorePrefab);
            Object.DestroyImmediate(root.gameObject);
            AssetDatabase.SaveAssets();
        }

        private static readonly Color Limestone = new(0.86f, 0.77f, 0.60f), Mud = new(0.62f, 0.44f, 0.28f);

        private static void Ready(Transform thing, string id, float radius)
        {
            var bounds = Bounds(thing.gameObject);
            thing.gameObject.AddComponent<ConceptObject>().Configure(id, bounds.max.y, radius);
            Obstacle(thing, bounds);
            NoColliders(thing);
        }

        private static Transform Part(PrimitiveType type, Transform parent, Vector3 position, Vector3 size, Vector3 turn, Material material)
        {
            Shape(type, parent, position, size, material);
            var part = parent.GetChild(parent.childCount - 1);
            part.localRotation = Quaternion.Euler(turn);
            return part;
        }

        /// <summary>A young sycamore with a round crown in a ring of mud bricks. The palms of the village look quite different.</summary>
        private static void Tree(Transform parent)
        {
            var tree = Thing("Young sycamore", parent, Vector3.zero);
            var bark = Colour("Thing Bark", new Color(0.40f, 0.27f, 0.16f));
            var leaf = Colour("Thing Leaf", new Color(0.24f, 0.45f, 0.18f));
            var brick = Colour("Thing Mud", Mud);
            Shape(PrimitiveType.Cylinder, tree, new Vector3(0, 0.45f, 0), new Vector3(0.16f, 0.45f, 0.16f), bark);
            Shape(PrimitiveType.Sphere, tree, new Vector3(0, 1.28f, 0), new Vector3(1.05f, 0.90f, 1.05f), leaf);
            Shape(PrimitiveType.Sphere, tree, new Vector3(0.24f, 1.55f, 0.08f), Vector3.one * 0.58f, leaf);
            Shape(PrimitiveType.Sphere, tree, new Vector3(-0.26f, 1.48f, -0.06f), Vector3.one * 0.54f, leaf);
            for (int i = 0; i < 8; i++)
            {
                float angle = Mathf.PI * i / 4;
                Part(PrimitiveType.Cube, tree, new Vector3(0.38f * Mathf.Cos(angle), 0.07f, 0.38f * Mathf.Sin(angle)),
                    new Vector3(0.12f, 0.14f, 0.24f), new Vector3(0, -45 * i, 0), brick);
            }
            Ready(tree, "young_tree", 0.75f);
        }

        /// <summary>A block of limestone from the quarry, with a chisel and a mallet on it.</summary>
        private static void StoneBlock(Transform parent)
        {
            var block = Thing("Limestone block", parent, Vector3.zero);
            var stone = Colour("Thing Limestone", Limestone);
            var wood = Colour("Thing Wood", new Color(0.36f, 0.21f, 0.11f));
            var bronze = Colour("Thing Bronze", new Color(0.80f, 0.58f, 0.22f));
            Shape(PrimitiveType.Cube, block, new Vector3(0, 0.31f, 0), new Vector3(1.05f, 0.62f, 0.66f), stone);
            Part(PrimitiveType.Cube, block, new Vector3(0.62f, 0.09f, 0.30f), new Vector3(0.24f, 0.18f, 0.20f), new Vector3(0, 25, 0), stone);
            Part(PrimitiveType.Cylinder, block, new Vector3(-0.20f, 0.65f, 0), new Vector3(0.05f, 0.16f, 0.05f), new Vector3(90, 30, 0), bronze);
            Part(PrimitiveType.Cylinder, block, new Vector3(0.20f, 0.69f, 0.02f), new Vector3(0.15f, 0.11f, 0.15f), new Vector3(90, -20, 0), wood);
            Ready(block, "stone_block", 0.75f);
        }

        /// <summary>A bowl on a foot with a flame, like the hieroglyph.</summary>
        private static void Fire(Transform parent)
        {
            var fire = Thing("Fire bowl", parent, Vector3.zero);
            var clay = Colour("Thing Clay", new Color(0.62f, 0.33f, 0.20f));
            Shape(PrimitiveType.Cylinder, fire, new Vector3(0, 0.03f, 0), new Vector3(0.46f, 0.03f, 0.46f), clay);
            Shape(PrimitiveType.Cylinder, fire, new Vector3(0, 0.28f, 0), new Vector3(0.14f, 0.25f, 0.14f), clay);
            Shape(PrimitiveType.Cylinder, fire, new Vector3(0, 0.57f, 0), new Vector3(0.66f, 0.07f, 0.66f), clay);
            var outer = Glow("Thing Flame", new Color(0.96f, 0.36f, 0.06f), 1.1f);
            var inner = Glow("Thing Flame Heart", new Color(1, 0.78f, 0.22f), 1.4f);
            Shape(PrimitiveType.Sphere, fire, new Vector3(0, 0.84f, 0), new Vector3(0.40f, 0.52f, 0.40f), outer);
            Shape(PrimitiveType.Sphere, fire, new Vector3(0.05f, 1.10f, 0), new Vector3(0.20f, 0.44f, 0.20f), outer);
            Shape(PrimitiveType.Sphere, fire, new Vector3(-0.12f, 0.98f, 0.08f), new Vector3(0.16f, 0.36f, 0.16f), outer);
            Shape(PrimitiveType.Sphere, fire, new Vector3(0, 0.78f, -0.12f), new Vector3(0.24f, 0.34f, 0.24f), inner);
            Ready(fire, "brazier", 0.7f);
        }

        /// <summary>A short piece of canal: water between two banks of mud, with reeds.</summary>
        private static void Channel(Transform parent)
        {
            var canal = Thing("Small canal", parent, Vector3.zero);
            var mud = Colour("Thing Mud", Mud);
            var water = Colour("Thing Water", new Color(0.16f, 0.50f, 0.66f));
            var foam = Colour("Thing Water Light", new Color(0.55f, 0.80f, 0.88f));
            Shape(PrimitiveType.Cube, canal, new Vector3(0, 0.05f, 0), new Vector3(2.3f, 0.08f, 0.46f), water);
            foreach (float side in new[] { -0.32f, 0.32f })
                Shape(PrimitiveType.Cube, canal, new Vector3(0, 0.09f, side), new Vector3(2.3f, 0.18f, 0.18f), mud);
            for (int i = 0; i < 5; i++)
                Shape(PrimitiveType.Cube, canal, new Vector3(-0.88f + 0.44f * i, 0.095f, i % 2 == 0 ? 0.07f : -0.07f), new Vector3(0.26f, 0.01f, 0.04f), foam);
            foreach (float end in new[] { -0.95f, 0.95f })
                Model(Egypt + "papyrus_reeds", canal, new Vector3(end, 0.14f, 0.34f), 0.32f);
            Ready(canal, "channel", 0.95f);
        }

        /// <summary>A slab painted like the ceilings of the tombs that the villagers made: yellow stars on dark blue.</summary>
        private static void Night(Transform parent)
        {
            var night = Thing("Painted night sky", parent, Vector3.zero);
            var stone = Colour("Thing Limestone", Limestone);
            var blue = Colour("Thing Night Blue", new Color(0.06f, 0.10f, 0.30f));
            var star = Glow("Thing Star", new Color(1, 0.82f, 0.30f), 0.5f);
            Shape(PrimitiveType.Cube, night, new Vector3(0, 0.12f, 0.06f), new Vector3(1.25f, 0.24f, 0.42f), stone);
            // It leans back, so that the paintings can be seen from above.
            var slab = new GameObject("Slab").transform;
            slab.SetParent(night, false);
            slab.localPosition = new Vector3(0, 0.24f, 0.02f);
            slab.localRotation = Quaternion.Euler(24, 0, 0);
            Shape(PrimitiveType.Cube, slab, new Vector3(0, 0.55f, 0.05f), new Vector3(1.30f, 1.10f, 0.08f), stone);
            Shape(PrimitiveType.Cube, slab, new Vector3(0, 0.55f, 0), new Vector3(1.18f, 0.98f, 0.04f), blue);
            for (int row = 0; row < 3; row++)
            for (int i = 0; i < 4; i++)
            {
                var middle = new Vector3(-0.42f + 0.28f * i + (row % 2 == 0 ? 0 : -0.06f), 0.24f + 0.31f * row, -0.025f);
                // Five thin arms, as the painters drew them.
                for (int arm = 0; arm < 5; arm++)
                {
                    float angle = 90 + 72 * arm;
                    var ray = new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad), 0);
                    Part(PrimitiveType.Cube, slab, middle + 0.045f * ray, new Vector3(0.10f, 0.028f, 0.012f), new Vector3(0, 0, angle), star);
                }
            }
            Ready(night, "night_panel", 0.8f);
        }

        /// <summary>A pole on two forked posts with a full basket on each side, as the carriers used it.</summary>
        private static void Load(Transform parent)
        {
            var load = Thing("Carrying pole", parent, Vector3.zero);
            var wood = Colour("Thing Wood", new Color(0.36f, 0.21f, 0.11f));
            var rope = Colour("Thing Rope", new Color(0.78f, 0.66f, 0.42f));
            var grain = Colour("Thing Grain", new Color(0.88f, 0.70f, 0.28f));
            Part(PrimitiveType.Cylinder, load, new Vector3(0, 1.05f, 0), new Vector3(0.07f, 0.95f, 0.07f), new Vector3(0, 0, 90), wood);
            foreach (float side in new[] { -0.28f, 0.28f })
                Shape(PrimitiveType.Cylinder, load, new Vector3(side, 0.52f, 0), new Vector3(0.07f, 0.52f, 0.07f), wood);
            foreach (float side in new[] { -0.74f, 0.74f })
            {
                foreach (float lean in new[] { -14f, 14f })
                    Part(PrimitiveType.Cylinder, load, new Vector3(side + lean / 180, 0.80f, 0), new Vector3(0.025f, 0.26f, 0.025f), new Vector3(0, 0, lean), rope);
                Shape(PrimitiveType.Cylinder, load, new Vector3(side, 0.42f, 0), new Vector3(0.46f, 0.16f, 0.46f), rope);
                Shape(PrimitiveType.Sphere, load, new Vector3(side, 0.58f, 0), new Vector3(0.40f, 0.20f, 0.40f), grain);
            }
            Ready(load, "carrying_pole", 0.85f);
        }

        /// <summary>A small clay model of the village: a round wall, two streets that cross and houses between them.</summary>
        private static void Village(Transform parent)
        {
            var village = Thing("Clay model of the village", parent, Vector3.zero);
            var stone = Colour("Thing Limestone", Limestone);
            var sand = Colour("Thing Path", new Color(0.93f, 0.80f, 0.58f));
            var mud = Colour("Thing Mud", Mud);
            Shape(PrimitiveType.Cylinder, village, new Vector3(0, 0.22f, 0), new Vector3(1.10f, 0.22f, 1.10f), stone);
            Shape(PrimitiveType.Cylinder, village, new Vector3(0, 0.45f, 0), new Vector3(1.26f, 0.015f, 1.26f), sand);
            for (int i = 0; i < 20; i++)
            {
                float angle = 2 * Mathf.PI * i / 20;
                Part(PrimitiveType.Cube, village, new Vector3(0.60f * Mathf.Cos(angle), 0.52f, 0.60f * Mathf.Sin(angle)),
                    new Vector3(0.05f, 0.13f, 0.20f), new Vector3(0, -18 * i, 0), mud);
            }
            foreach (float x in new[] { -1f, 1f })
            foreach (float z in new[] { -1f, 1f })
            {
                Shape(PrimitiveType.Cube, village, new Vector3(0.30f * x, 0.56f, 0.15f * z), new Vector3(0.24f, 0.20f, 0.17f), stone);
                Shape(PrimitiveType.Cube, village, new Vector3(0.17f * x, 0.53f, 0.36f * z), new Vector3(0.20f, 0.14f, 0.17f), mud);
            }
            Ready(village, "village_model", 0.75f);
        }

        private static Material Glow(string name, Color color, float strength)
        {
            var material = Colour(name, color);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * strength);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>The models have no colliders here. The player clicks the ground to walk, so the things must not catch those clicks.</summary>
        private static GameObject Place(string name, string model, Transform parent, Vector3 position, float turn)
        {
            var thing = Thing(name, parent, position).gameObject;
            var part = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Models + model + ".prefab"), thing.transform);
            part.transform.localRotation = Quaternion.Euler(0, turn, 0);
            return thing;
        }

        /// <param name="room">Nobody walks through this. The player walks over whatever has none.</param>
        private static void Mark(GameObject thing, string id, float markerHeight, float clickRadius, Vector3 room = default)
        {
            thing.AddComponent<ConceptObject>().Configure(id, markerHeight, clickRadius);
            if (room == default)
                return;
            var obstacle = thing.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = new Vector3(0, room.y / 2, 0);
            obstacle.size = room;
            obstacle.carving = true;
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
