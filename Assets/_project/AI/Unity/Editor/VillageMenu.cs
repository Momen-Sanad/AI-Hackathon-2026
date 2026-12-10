using System;
using System.Linq;
using EgyptianVillage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using static Thoth.AI.Game.Editor.SceneParts;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Adds the AI to the village scene. It only adds things and changes the two villagers, so it can run again on a
    /// newer version of the scene. Everything it adds is in one object, "Thoth AI", except the mark on the well.
    /// </summary>
    public static class VillageMenu
    {
        public const string ScenePath = "Assets/Scenes/EgyptianVillage.unity";
        private const string Root = "Thoth AI";

        [MenuItem("Thoth AI/Add the AI to the village")]
        public static void AddToVillage()
        {
            if (!Application.isBatchMode && (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()
                || !EditorUtility.DisplayDialog("Add the AI to the village",
                    "This changes EgyptianVillage.unity. The object \"Thoth AI\" is made again, and changes to it by "
                    + "hand will be lost.", "Add", "Cancel")))
                return;

            var scene = EditorSceneManager.OpenScene(ScenePath);
            if (GameObject.Find(Root) is { } old)
                UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject(Root).transform;

            var world = new GameObject("AI World").AddComponent<AIWorld>();
            world.transform.SetParent(root);
            Set(world, "viewCamera", Find("Player Camera").GetComponent<Camera>());
            Set(world, "arabicFont", Load<Font>("Assets/_project/AI/Fonts/NotoNaskhArabic-Regular.ttf"));
            new GameObject("Debug Hotkeys", typeof(AIDebugHotkeys)).transform.SetParent(root);

            AddProps(Thing("Things to talk about", root, Vector3.zero));

            SetUpVillager("Customer at the Well", "Meryt", "meryt");
            var amennakht = SetUpVillager("Spice Seller", "Amennakht", "amennakht");
            // The lantern west of the stall is in the way of somebody who stands right beside the spice seller.
            Set(amennakht, "meetingPlace", Thing("Beside the spice seller", root, new Vector3(2.75f, 0, 0.75f)));

            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>
        /// All of them are in view when the player stands by the well, and more than 4 m from Meryt, so that only the
        /// well is near enough to change what she guesses first.
        /// </summary>
        private static void AddProps(Transform parent)
        {
            var well = Find("Market Well");
            if (!well.TryGetComponent<ConceptObject>(out var mark))
                mark = well.AddComponent<ConceptObject>();
            mark.Configure("well", 2.2f);

            Obstacle(Bread(parent, new Vector3(5.6f, 0, 1.1f)));
            Obstacle(EmptyBowl(parent, new Vector3(0.5f, 0, 1.4f)));
            Obstacle(RowOfJars(parent, new Vector3(1.1f, 0, 3.2f), 0.75f));
            Obstacle(SunShrine(parent, new Vector3(-0.8f, 0, 2.4f)));
        }

        /// <summary>Villagers and the player walk around it. The team's baked NavMesh stays as it is.</summary>
        private static void Obstacle(Transform thing)
        {
            var bounds = Bounds(thing.gameObject);
            var obstacle = thing.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = bounds.center - thing.position;
            obstacle.size = bounds.size;
            obstacle.carving = true;
        }

        private static VillagerMind SetUpVillager(string sceneName, string shownName, string id)
        {
            var villager = Find(sceneName);
            if (villager.TryGetComponent<VillagerMind>(out var mind))
                return mind;

            // The model is scaled up more than nine times, and the agent's size with it. Its pivot is at the neck.
            float scale = villager.transform.lossyScale.y;
            var agent = villager.AddComponent<NavMeshAgent>();
            agent.radius = 0.35f / scale;
            agent.height = 1.8f / scale;
            agent.baseOffset = villager.transform.position.y / scale;
            agent.acceleration = 12;

            mind = villager.AddComponent<VillagerMind>();
            Set(mind, "villagerId", id);
            Set(mind, "overlayHeight", 0.7f);
            Set(mind, "modelYaw", 180f);

            var label = villager.GetComponentInChildren<InteractableVillager>();
            var interaction = label.gameObject;
            float labelHeight = new SerializedObject(label).FindProperty("labelHeight").floatValue;
            UnityEngine.Object.DestroyImmediate(label);
            var teachable = interaction.AddComponent<TeachableVillager>();
            Set(teachable, "displayName", shownName);
            Set(teachable, "labelHeight", labelHeight);
            return mind;
        }

        private static GameObject Find(string name) =>
            SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(root =>
                root.GetComponentsInChildren<Transform>(true)).FirstOrDefault(item => item.name == name)?.gameObject
            ?? throw new InvalidOperationException($"The village has no \"{name}\".");
    }
}
