using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace Thoth.AI.Game
{
    /// <summary>Small objects used by the daily life simulation.</summary>
    internal static class VillagePlaces
    {
        /// <param name="plain">Any material of the village without a picture. The things here are painted copies of it.</param>
        public static void Build(LifeScript script, Transform parent, Material plain)
        {
            VillagerSense.Map?.Add(script);
            CloseLake(parent);
            VillagerSense.Map?.Block(IsCarved());
            Material Paint(float r, float g, float b) => new(plain) { color = new Color(r, g, b), mainTexture = null };
            Material                stone = Paint(0.50f, 0.42f, 0.34f), clay = Paint(0.66f, 0.33f, 0.20f), straw = Paint(0.66f, 0.50f, 0.26f);
            Mesh box = Shape(PrimitiveType.Cube), ball = Shape(PrimitiveType.Sphere), pipe = Shape(PrimitiveType.Cylinder);
            var random = new System.Random(7);
            foreach (var thing in script.Things)
            {
                var place = new GameObject(thing.Name.English).transform;
                place.SetParent(parent, false);
                place.SetPositionAndRotation(Ground(new Vector3((float)thing.Place.X, 0, (float)thing.Place.Z)), Quaternion.Euler(0, 360 * (float)random.NextDouble(), 0));
                CombineInstance[] parts = thing.Kind switch
                {
                    "jar" => new[]
                    {
                        Part(ball, new Vector3(0, 0.12f, 0), Quaternion.Euler(0, 0, 70), new Vector3(0.34f, 0.44f, 0.34f)),
                        Part(box, new Vector3(0.34f, 0.03f, 0.10f), Quaternion.Euler(8, 30, 5), new Vector3(0.16f, 0.03f, 0.12f)),
                        Part(box, new Vector3(0.28f, 0.03f, -0.16f), Quaternion.Euler(-6, 70, 9), new Vector3(0.13f, 0.03f, 0.10f))
                    },
                    "rope" => Enumerable.Range(0, 9).Select(i => Part(pipe, new Vector3(-0.44f + 0.11f * i, 0.03f, 0.10f * Mathf.Sin(1.3f * i)),
                        Quaternion.Euler(90, 60 + 50 * Mathf.Cos(1.3f * i), 0), new Vector3(0.05f, 0.08f, 0.05f))).ToArray(),
                    "basket" => new[]
                    {
                        Part(pipe, new Vector3(0, 0.12f, 0), Quaternion.Euler(0, 0, 62), new Vector3(0.40f, 0.12f, 0.40f)),
                        Part(ball, new Vector3(0.30f, 0.06f, 0.06f), Quaternion.identity, Vector3.one * 0.12f),
                        Part(ball, new Vector3(0.36f, 0.05f, -0.12f), Quaternion.identity, Vector3.one * 0.10f)
                    },
                    _ => new[]
                    {
                        Part(box, new Vector3(0, 0.08f, 0), Quaternion.Euler(12, 20, 38), new Vector3(0.26f, 0.20f, 0.24f)),
                        Part(box, new Vector3(0.20f, 0.04f, 0.10f), Quaternion.Euler(30, 60, 10), new Vector3(0.14f, 0.11f, 0.12f))
                    }
                };
                Join(thing.Kind, place, parts, thing.Kind switch { "jar" => clay, "rope" or "basket" => straw, _ => stone });
            }
        }

        /// <summary>The NavMesh of the scene goes across the lake. Holes of its shape keep everybody on the bank, the player too.</summary>
        private static void CloseLake(Transform parent)
        {
            foreach (var (wide, deep) in new[] { (8.3f, 3.4f), (6.8f, 4.9f), (4.8f, 6.1f) })
            {
                var hole = new GameObject("Lake").AddComponent<NavMeshObstacle>();
                hole.transform.SetParent(parent, false);
                hole.transform.position = new Vector3(-11.9f, 0.4f, 2.55f);
                hole.shape = NavMeshObstacleShape.Box;
                hole.size = new Vector3(wide, 2, deep);
                hole.carving = true;
            }
        }

        /// <summary>The storehouse, the lake and the other things that cut a hole into the NavMesh when the game starts. The map has to know them, too.</summary>
        private static System.Func<Spot, bool> IsCarved()
        {
            float around = NavMesh.GetSettingsByIndex(0).agentRadius;
            var boxes = Object.FindObjectsByType<NavMeshObstacle>(FindObjectsSortMode.None).Where(hole => hole.carving && hole.shape == NavMeshObstacleShape.Box)
                .Select(hole => (hole, at: hole.transform.TransformPoint(hole.center), turn: Quaternion.Inverse(hole.transform.rotation),
                    size: Vector3.Scale(hole.size, hole.transform.lossyScale) / 2)).ToArray();
            return place => boxes.Any(box =>
            {
                var off = box.turn * new Vector3((float)place.X - box.at.x, 0, (float)place.Z - box.at.z);
                return Mathf.Abs(off.x) < box.size.x + around && Mathf.Abs(off.z) < box.size.z + around;
            });
        }

        /// <summary>What the eye sees there. The mesh for walking is a little higher or lower than that.</summary>
        internal static Vector3 Ground(Vector3 place) => Physics.Raycast(new Vector3(place.x, 6, place.z), Vector3.down, out var hit, 12)
            ? new Vector3(place.x, hit.point.y, place.z) : NavMesh.SamplePosition(place, out var ground, 3, NavMesh.AllAreas)
            ? new Vector3(place.x, ground.position.y, place.z) : place;

        private static Mesh Shape(PrimitiveType kind)
        {
            var model = GameObject.CreatePrimitive(kind);
            var mesh = model.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(model);
            return mesh;
        }

        private static CombineInstance Part(Mesh shape, Vector3 place, Quaternion turn, Vector3 size) =>
            new() { mesh = shape, transform = Matrix4x4.TRS(place, turn, size) };

        private static void Join(string name, Transform parent, IEnumerable<CombineInstance> parts, Material paint)
        {
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray());
            var model = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            model.transform.SetParent(parent, false);
            model.GetComponent<MeshFilter>().sharedMesh = mesh;
            model.GetComponent<MeshRenderer>().sharedMaterial = paint;
        }
    }
}
