using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Looks at the village scene and writes down what the ground is made of, for <see cref="GroundMap"/>. The walls and the
    /// water come from the NavMesh. The scene itself is not changed.
    /// </summary>
    internal static class GroundMapMenu
    {
        private const string Path = "Assets/_project/AI/Data/Resources/ThothAI/ground.txt";
        private const float Left = -46, Bottom = -52, Size = 0.25f;
        private const int Wide = 588, Deep = 344;
        // Things lower than this lie flat.
        private const float Flat = 0.12f, Broad = 5;

        [MenuItem("Thoth AI/Map the ground of the village")]
        public static void Run()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            EditorSceneManager.OpenScene(VillageMenu.ScenePath);
            var ground = new Ground[Wide * Deep];
            var hall = GameObject.Find("Great Library Hall").GetComponent<Renderer>().bounds;
            for (int i = 0; i < ground.Length; i++)
                ground[i] = CanStand(Middle(i), out float height) ? height > 0.35f && hall.Contains(Middle(i) + Vector3.up) ? Ground.Floor : Ground.Sand : Ground.Blocked;
            var models = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(filter => filter.sharedMesh
                && filter.TryGetComponent<Renderer>(out var renderer) && renderer.enabled && !filter.GetComponentInParent<Animator>()).ToList();
            // The NavMesh goes across the lake. People don't.
            foreach (var model in models)
                for (int part = 0; part < Mathf.Min(model.sharedMesh.subMeshCount, model.GetComponent<Renderer>().sharedMaterials.Length); part++)
                    if (model.GetComponent<Renderer>().sharedMaterials[part] is { name: "Oasis Water" })
                        foreach (int square in Under(model, part))
                            ground[square] = Ground.Blocked;
            foreach (var model in models)
                if (Lane(model.name) is { } lane)
                    foreach (int square in Under(model))
                        Lay(ground, square, lane);
            int things = 0;
            foreach (var model in models.Where(model => Lane(model.name) == null))
            {
                var box = model.GetComponent<Renderer>().bounds;
                // Of a palm only the trunk is in the way, and that is a hole in the NavMesh already.
                bool isTree = box.size.y > 2.2f && Mathf.Min(box.size.x, box.size.z) > 0.9f;
                if (isTree || box.min.y > 1 || box.size.x > Broad || box.size.z > Broad)
                    continue;
                bool isRug = box.size.y < Flat || model.sharedMesh.name is "Weaver Cloth" or "Woven Mat";
                if (!isRug && box.min.y > 0.5f)
                    continue;
                things++;
                foreach (int square in Footprint(model, isRug ? 0 : 0.2f))
                    if (isRug)
                        Lay(ground, square, Ground.Rug);
                    else if (ground[square] != Ground.Blocked)
                        ground[square] = Ground.Thing;
            }
            var map = new GroundMap(Left, Bottom, Size, Wide, Deep, (x, z) => ground[z * Wide + x]);
            File.WriteAllText(Path, map.Write());
            AssetDatabase.ImportAsset(Path);
            Debug.Log($"The ground of the village: {things} things, " + string.Join(", ", ground.GroupBy(kind => kind).Select(group => $"{group.Key} {group.Count() * Size * Size:0} m²")));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        private static Vector3 Middle(int square) => new(Left + (square % Wide + 0.5f) * Size, 0, Bottom + (square / Wide + 0.5f) * Size);

        private static bool CanStand(Vector3 place, out float y)
        {
            // Inside the library the floor is higher.
            foreach (float height in new[] { 0.1f, 0.6f, 1.1f })
                if (NavMesh.SamplePosition(place + Vector3.up * height, out var hit, 0.6f, NavMesh.AllAreas)
                    && Vector2.Distance(new Vector2(hit.position.x, hit.position.z), new Vector2(place.x, place.z)) < 0.06f)
                {
                    y = hit.position.y;
                    return true;
                }
            y = 0;
            return false;
        }

        private static Ground? Lane(string name) => name switch
        {
            "Temple Courtyard" or "Walkable Stone Entrance" or "Library Reading Room Floor" => Ground.Floor,
            "Caravan Road" or "Lane to the Wells" or "North Footpath" or "Path to the Great Library" or "Market Square Surface" => Ground.Lane,
            "Oasis Shore" or "Oasis Water and Stone Bank" => Ground.Shore,
            _ => null
        };

        /// <summary>Stone is better than a lane, and a lane is better than the shore.</summary>
        private static void Lay(Ground[] ground, int square, Ground kind)
        {
            bool isWorse = kind == Ground.Shore && ground[square] is Ground.Lane or Ground.Floor || kind == Ground.Lane && ground[square] == Ground.Floor;
            if (ground[square] is not (Ground.Blocked or Ground.Thing) && !isWorse)
                ground[square] = kind;
        }

        private static IEnumerable<int> Squares(Bounds box)
        {
            for (int z = Mathf.Max(0, Mathf.FloorToInt((box.min.z - Bottom) / Size) - 1); z < Deep && Bottom + z * Size <= box.max.z + Size; z++)
                for (int x = Mathf.Max(0, Mathf.FloorToInt((box.min.x - Left) / Size) - 1); x < Wide && Left + x * Size <= box.max.x + Size; x++)
                    yield return z * Wide + x;
        }

        /// <summary>The squares under the triangles of a lane.</summary>
        private static IEnumerable<int> Under(MeshFilter model, int part = -1)
        {
            var mesh = model.sharedMesh;
            var corners = mesh.vertices.Select(corner => model.transform.TransformPoint(corner)).Select(corner => new Vector2(corner.x, corner.z)).ToArray();
            var triangles = part < 0 ? mesh.triangles : mesh.GetTriangles(part);
            foreach (int square in Squares(model.GetComponent<Renderer>().bounds))
            {
                var place = new Vector2(Middle(square).x, Middle(square).z);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    float Side(int a, int b)
                    {
                        Vector2 one = corners[triangles[i + a]], two = corners[triangles[i + b]];
                        return (two.x - one.x) * (place.y - one.y) - (two.y - one.y) * (place.x - one.x);
                    }
                    float ab = Side(0, 1), bc = Side(1, 2), ca = Side(2, 0);
                    if (!(ab >= 0 && bc >= 0 && ca >= 0) && !(ab <= 0 && bc <= 0 && ca <= 0))
                        continue;
                    yield return square;
                    break;
                }
            }
        }

        /// <summary>The squares under a turned box around the model.</summary>
        private static IEnumerable<int> Footprint(MeshFilter model, float around)
        {
            var box = model.sharedMesh.bounds;
            var world = model.GetComponent<Renderer>().bounds;
            var size = Vector3.Scale(box.size, model.transform.lossyScale) / 2;
            foreach (int square in Squares(world))
            {
                var place = Middle(square);
                place.y = world.center.y;
                var off = Quaternion.Inverse(model.transform.rotation) * (place - model.transform.TransformPoint(box.center));
                bool upright = Mathf.Abs(model.transform.up.y) > 0.9f;
                if (upright ? Mathf.Abs(off.x) <= Mathf.Abs(size.x) + around && Mathf.Abs(off.z) <= Mathf.Abs(size.z) + around
                    : world.SqrDistance(place) <= around * around)
                    yield return square;
            }
        }
    }
}
