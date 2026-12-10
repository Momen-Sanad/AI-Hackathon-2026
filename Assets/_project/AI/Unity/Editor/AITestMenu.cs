using System.IO;
using System.Linq;
using EgyptianVillage;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using static Thoth.AI.Game.Editor.SceneParts;

namespace Thoth.AI.Game.Editor
{
    /// <summary>Builds AITest from code: two villagers, the player from the village, and one thing for each word.</summary>
    public static class AITestMenu
    {
        public const string ScenePath = "Assets/Scenes/AITest.unity";
        private const string TemplatesPath = "Assets/_project/AI/Data/Resources/ThothAI/glyph_templates.json";
        private const string NavMeshPath = "Assets/_project/AI/Data/AITestNavMesh.asset";
        private const string Villager = "Assets/_project/Assets/3d/egyptian-character-low-poly/source/BODY_low_UVd.fbx";
        private const string Player = "Assets/Starter Assets/Runtime/ThirdPersonController/Prefabs/PlayerArmature.prefab";

        // The size and height the villagers have in the village scene.
        private const float VillagerScale = 9.462392f;
        private const float VillagerPivotHeight = 1.511705f;

        [MenuItem("Thoth AI/Rebuild AITest scene")]
        public static void BuildScene()
        {
            if (!Application.isBatchMode && (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()
                || File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Rebuild AITest",
                    "This replaces AITest.unity. Changes made to it by hand will be lost.", "Rebuild", "Cancel")))
                return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = BuildCamera();
            BuildLight();
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var village = new GameObject("Test Village").transform;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(village);
            ground.transform.localScale = new Vector3(4, 1, 4);
            ground.GetComponent<Renderer>().sharedMaterial = Load<Material>(Materials + "Desert Sand.mat");
            BuildProps(village);
            BakeNavMesh(village);

            var world = new GameObject("AI World").AddComponent<AIWorld>();
            Set(world, "viewCamera", camera);
            Set(world, "arabicFont", Load<Font>("Assets/_project/AI/Fonts/NotoNaskhArabic-Regular.ttf"));
            BuildVillager("Meryt", "meryt", new Vector3(0, 0, 0.4f));
            BuildVillager("Amennakht", "amennakht", new Vector3(3.0f, 0, -4.2f), "Library Lapis.mat");
            BuildPlayer(camera, new Vector3(-4, 0, -2.5f));
            new GameObject("Recognizer Bench", typeof(RecognizerBench));
            new GameObject("Debug Hotkeys", typeof(AIDebugHotkeys));

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadMainAssetAtPath(NavMeshPath));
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

        private static Camera BuildCamera()
        {
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(CinemachineBrain))
                { tag = "MainCamera" }.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.80f, 0.70f, 0.52f);
            return camera;
        }

        private static void BuildLight()
        {
            var sun = new GameObject("Late Afternoon Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1, 0.93f, 0.80f);
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48, -35, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.50f, 0.45f);
        }

        /// <summary>The well is beside Meryt and the bread beside Amennakht. The player has to point at the rest.</summary>
        private static void BuildProps(Transform parent)
        {
            var well = Thing("Well", parent, new Vector3(2.2f, 0, 0.3f));
            Model("LowPolyDesertOasisPack_v1.0/FBX/stone_well", well, Vector3.zero, 0.92f);
            Shape(PrimitiveType.Cylinder, well, new Vector3(0, 0.82f, 0), new Vector3(1.05f, 0.02f, 1.05f),
                Load<Material>(Materials + "Oasis Water.mat"));
            Mark(well, "well");

            Bread(parent, new Vector3(4.5f, 0, -5.3f));
            SunShrine(parent, new Vector3(5.6f, 0, 3.2f));
            EmptyBowl(parent, new Vector3(-1.5f, 0, -4.0f));
            RowOfJars(parent, new Vector3(6.1f, 0, 0.6f), 1);
        }

        private static void BakeNavMesh(Transform village)
        {
            // Low things count as steps, and the walkable area would slope up to them. Walk around them instead.
            foreach (Transform thing in village.Cast<Transform>().Where(child => child.name != "Ground"))
            {
                var modifier = thing.gameObject.AddComponent<NavMeshModifier>();
                modifier.overrideArea = true;
                modifier.area = NavMesh.GetAreaFromName("Not Walkable");
            }
            var surface = village.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.BuildNavMesh();
            AssetDatabase.DeleteAsset(NavMeshPath);
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
        }

        private static void BuildVillager(string name, string id, Vector3 position, string skirt = null)
        {
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0, 180, 0));
            var model = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Villager), root.transform);
            model.transform.localPosition = Vector3.up * VillagerPivotHeight;
            model.transform.localScale = Vector3.one * VillagerScale;
            // The model looks backwards along its own forward axis.
            model.transform.localRotation = Quaternion.Euler(0, 180, 0);
            var head = model.GetComponentsInChildren<Transform>().First(part => part.name == "Head");
            Debug.Log($"[AITest] villager bounds {Bounds(model)}, parts " + string.Join(", ", model
                .GetComponentsInChildren<Renderer>().Select(part => $"{part.name} {part.bounds} {part.sharedMaterial}")));
            head.GetComponentInChildren<Renderer>().sharedMaterial = Load<Material>(Materials + "Villager Face.mat");
            // Another colour of cloth tells the villagers apart.
            if (skirt != null)
                foreach (var cloth in model.GetComponentsInChildren<Renderer>().Where(part => part.name is "Skirt" or "pCube1"))
                    cloth.sharedMaterial = Load<Material>(Materials + skirt);

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.35f;
            agent.height = 1.8f;
            agent.acceleration = 12;

            var mind = root.AddComponent<VillagerMind>();
            Set(mind, "villagerId", id);
            Set(mind, "body", model.transform);
            Set(mind, "head", head);

            // The name label sits below the feet, so it covers neither the villager nor the mind panel.
            var interaction = new GameObject("Interaction");
            interaction.transform.SetParent(root.transform, false);
            interaction.transform.localPosition = Vector3.down * 0.5f;
            interaction.AddComponent<SphereCollider>().isTrigger = true;
            interaction.GetComponent<SphereCollider>().radius = 1.7f;
            var teachable = interaction.AddComponent<TeachableVillager>();
            Set(teachable, "displayName", name);
            Set(teachable, "labelHeight", 0f);
        }

        private static void BuildPlayer(Camera camera, Vector3 position)
        {
            var player = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Player));
            player.name = "Player";
            player.transform.position = position;

            // The village replaces the prefab's keyboard controls with click-to-walk. The old controller has to go
            // completely: even when disabled it answers the footstep events and fails.
            UnityEngine.Object.DestroyImmediate(player.GetComponent<StarterAssets.ThirdPersonController>());
            foreach (var script in player.GetComponents<MonoBehaviour>().Where(script =>
                         script is PlayerInput || script.GetType().Namespace == "StarterAssets"
                         || script.GetType().Name == "BasicRigidBodyPush"))
                script.enabled = false;
            player.GetComponent<CharacterController>().enabled = false;

            var agent = player.AddComponent<NavMeshAgent>();
            agent.radius = 0.34f;
            agent.height = 1.8f;
            agent.speed = 3.1f;
            agent.acceleration = 22;
            agent.angularSpeed = 720;
            agent.stoppingDistance = 0.14f;
            Set(player.AddComponent<VillageClickMovement>(), "viewCamera", camera);
            Set(player.AddComponent<VillageInteractionUI>(), "viewCamera", camera);

            var follow = new GameObject("Close Isometric Follow", typeof(CinemachineCamera), typeof(CinemachineFollow));
            var lens = follow.GetComponent<CinemachineCamera>();
            lens.Target.TrackingTarget = player.transform.Find("PlayerCameraRoot");
            lens.Lens.ModeOverride = LensSettings.OverrideModes.Orthographic;
            lens.Lens.NearClipPlane = 0.08f;
            lens.Lens.FarClipPlane = 95;
            var controls = follow.AddComponent<VillageCameraControls>();
            Set(controls, "gameCamera", camera);
            Set(controls, "yaw", 0f);
            Set(controls, "pitch", 40f);
            Set(controls, "zoom", 5f);
        }
    }
}
