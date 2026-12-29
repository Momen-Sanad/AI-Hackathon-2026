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
        private const string Prefab = Folder + "MarketThings.prefab";
        private const string Models = "Assets/_project/Assets/3d/DeirElMedina/Prefabs/";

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
            Mark(Place("Garden plot", "Garden Plot", root, new Vector3(-5.25f, 0, -3.95f), 0), "plants", 1.1f, 1.1f, new Vector3(2.3f, 1.4f, 0.85f));
            // A papyrus roll on a low table, half open.
            Mark(Place("Papyrus scroll", "Scroll Table", root, new Vector3(-3.65f, 0, 1.65f), 180), "scroll", 0.73f, 0.9f, new Vector3(1, 0.6f, 1));
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, Prefab);
            Object.DestroyImmediate(root.gameObject);
            AssetDatabase.SaveAssets();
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
    }
}
