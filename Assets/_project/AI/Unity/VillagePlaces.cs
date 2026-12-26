using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The things that the daily life needs and the scene does not have: a field for the farmer, and what people can trip
    /// over. It is made when the game starts, so the scene stays as it is, and nobody has to walk around any of it.
    /// </summary>
    internal static class VillagePlaces
    {
        private const float RowGap = 0.75f, PlantGap = 0.36f;

        /// <param name="plain">Any material of the village without a picture. The things here are painted copies of it.</param>
        public static void Build(LifeScript script, Transform parent, Material plain)
        {
            Material Paint(float r, float g, float b) => new(plain) { color = new Color(r, g, b), mainTexture = null };
            Material soil = Paint(0.24f, 0.15f, 0.09f), green = Paint(0.33f, 0.52f, 0.17f), gold = Paint(0.80f, 0.62f, 0.22f), water = Paint(0.16f, 0.42f, 0.55f),
                stone = Paint(0.50f, 0.42f, 0.34f), clay = Paint(0.66f, 0.33f, 0.20f), straw = Paint(0.66f, 0.50f, 0.26f);
            var (from, to) = script.Field;
            var field = new GameObject("Field").transform;
            field.SetParent(parent, false);
            field.position = Ground(new Vector3((float)(from.X + to.X) / 2, 0, (float)(from.Z + to.Z) / 2));
            float wide = (float)(to.X - from.X), deep = (float)(to.Z - from.Z);
            // One mesh for each colour, so that the whole field costs next to nothing to draw.
            Mesh box = Shape(PrimitiveType.Cube), ball = Shape(PrimitiveType.Sphere), pipe = Shape(PrimitiveType.Cylinder);
            var beds = new List<CombineInstance>();
            var plants = new[] { new List<CombineInstance>(), new List<CombineInstance>() };
            var random = new System.Random(7);
            // The ground there is not flat, so every piece lies at the height of the ground under it.
            float Height(float x, float z) => Ground(field.position + new Vector3(x, 0, z)).y - field.position.y;
            void Lay(List<CombineInstance> parts, float z, float y, float high, float broad)
            {
                const float piece = 0.3f;
                for (float x = -wide / 2; x < wide / 2; x += piece)
                {
                    Vector3 a = new(x, Height(x, z) + y, z), b = new(x + piece, Height(x + piece, z) + y, z);
                    parts.Add(Part(box, (a + b) / 2, Quaternion.FromToRotation(Vector3.right, b - a), new Vector3(Vector3.Distance(a, b) + 0.01f, high, broad)));
                }
            }
            int rows = Mathf.FloorToInt((deep - 0.8f) / RowGap);
            for (int row = 0; row < rows; row++)
            {
                float z = -deep / 2 + 0.4f + (row + 0.5f) * RowGap;
                Lay(beds, z, 0.03f, 0.14f, 0.42f);
                for (float x = -wide / 2 + 0.2f; x < wide / 2; x += PlantGap)
                    for (int blade = 0; blade < 3; blade++)
                    {
                        float high = 0.34f + 0.22f * (float)random.NextDouble();
                        var lean = Quaternion.Euler(16 * (float)random.NextDouble() - 8, 360 * (float)random.NextDouble(), 10 + 14 * (float)random.NextDouble());
                        plants[row / 2 % 2].Add(Part(box, new Vector3(x, Height(x, z) + 0.1f + high / 2, z) + lean * new Vector3(0.03f, 0, 0), lean, new Vector3(0.035f, high, 0.035f)));
                    }
            }
            Join("Soil", field, beds, soil);
            Join("Young wheat", field, plants[0], green);
            Join("Ripe wheat", field, plants[1], gold);
            var channel = new List<CombineInstance>();
            Lay(channel, deep / 2 + 0.05f, 0.05f, 0.12f, 0.4f);
            Join("Water channel", field, channel, water);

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
