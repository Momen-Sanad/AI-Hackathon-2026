using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using EgyptianVillage;
using static Thoth.AI.Game.Editor.SceneParts;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Makes the prefabs of Meryt and Amennakht, and of the other villagers, from the team's Egyptian model.
    /// </summary>
    public static class VillagerMenu
    {
        private const string Folder = "Assets/_project/AI/Villagers/";
        // The player's own controller, unchanged.
        private const string Controller = "Assets/Starter Assets/Runtime/ThirdPersonController/Character/Animations/"
            + "StarterAssetsThirdPerson.controller";

        public const string Meryt = Folder + "Meryt.prefab";
        public const string Amennakht = Folder + "Amennakht.prefab";
        /// <summary>Looks exactly like the team's model. It can point, but it has no mind of its own.</summary>
        public const string Villager = Folder + "Villager.prefab";

        [MenuItem("Thoth AI/Rebuild the villagers")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog("Rebuild the villagers",
                    "This makes the prefabs of Meryt, Amennakht and the other villagers again. Changes made to them by hand will be lost.",
                    "Rebuild", "Cancel"))
                return;

            var linen = Cloth("Meryt Linen", new Color(0.93f, 0.90f, 0.82f));
            // The hem is open, so the inside of the dress can be seen.
            linen.SetFloat("_Cull", 0);
            linen.doubleSidedGI = true;
            var face = Saved(new Material(Load<Material>(Materials + "Villager Face.mat")), "Meryt Face");
            face.mainTexture = Load<Texture2D>(Folder + "Meryt Face.png");

            BuildVillager("Meryt", "meryt", new VillagerRig.Look
            {
                Size = new Vector3(0.92f, 1, 0.95f), Dress = linen, Face = face,
                Wig = Cloth("Meryt Wig", new Color(0.07f, 0.05f, 0.05f))
            }, Meryt);
            BuildVillager("Amennakht", "amennakht", new VillagerRig.Look
            {
                Size = Vector3.one * 1.047f, Kilt = Load<Material>(Materials + "Library Lapis.mat")
            }, Amennakht);
            BuildPlainVillager();
        }

        public static void BuildPlainVillager()
        {
            var villager = BuildBody("Villager", new VillagerRig.Look());
            PrefabUtility.SaveAsPrefabAsset(villager, Villager);
            Object.DestroyImmediate(villager);
            AssetDatabase.SaveAssets();
        }

        private static Material Cloth(string name, Color color)
        {
            var cloth = Saved(Paint(name, color), name);
            cloth.SetFloat("_Smoothness", 0.1f);
            return cloth;
        }

        private static Material Saved(Material material, string name)
        {
            AssetDatabase.CreateAsset(material, $"{Folder}{name}.mat");
            return material;
        }

        private static GameObject BuildBody(string name, VillagerRig.Look look)
        {
            var villager = VillagerRig.Build(name, look, Folder);
            villager.GetComponent<Animator>().runtimeAnimatorController = Load<RuntimeAnimatorController>(Controller);

            var agent = villager.AddComponent<NavMeshAgent>();
            agent.radius = 0.35f;
            agent.height = 1.8f;

            villager.AddComponent<VillagerBody>();
            return villager;
        }

        private static void BuildVillager(string name, string id, VillagerRig.Look look, string prefab)
        {
            var villager = BuildBody(name, look);
            Set(villager.AddComponent<VillagerMind>(), "villagerId", id);

            // The name label sits below the feet, so it covers neither the villager nor the mind panel.
            var interaction = new GameObject("Interaction");
            interaction.transform.SetParent(villager.transform, false);
            interaction.transform.localPosition = Vector3.down * 0.5f;
            var reach = interaction.AddComponent<SphereCollider>();
            reach.isTrigger = true;
            reach.radius = 1.9f;
            var teachable = interaction.AddComponent<TeachableVillager>();
            Set(teachable, "displayName", name);
            Set(teachable, "labelHeight", 0f);

            PrefabUtility.SaveAsPrefabAsset(villager, prefab);
            Object.DestroyImmediate(villager);
        }
    }
}
