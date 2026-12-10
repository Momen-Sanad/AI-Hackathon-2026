using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static Thoth.AI.Game.Editor.SceneParts;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Gives the team's Egyptian character, which has no bones, a humanoid skeleton and skin weights, so that it can use
    /// the player's animations. The joints below were measured on the model. Bends are soft because the weights are
    /// spread over neighbouring points afterwards.
    /// </summary>
    internal static class VillagerRig
    {
        private const string Source = "Assets/_project/Assets/3d/egyptian-character-low-poly/source/BODY_low_UVd.fbx";
        /// <summary>The scale of the source model at which a villager is 1.65 m tall.</summary>
        public const float Scale = 9.462392f;

        /// <summary>How a villager is dressed. Null keeps the model's own material.</summary>
        internal sealed class Look
        {
            /// <summary>Compared with the size of the model in the village, about 1.65 m.</summary>
            public Vector3 Size = Vector3.one;
            public Material Kilt;
            /// <summary>The headcloth and the beard go, and a wig of this material takes their place.</summary>
            public Material Wig;
            public Material Face;
            /// <summary>A long dress in place of the kilt.</summary>
            public Material Dress;
        }

        private readonly struct Bone
        {
            public readonly string Name, Parent;
            /// <summary>In metres, on the model as it stands, with the feet on the ground and the face to +Z.</summary>
            public readonly Vector3 Joint;
            /// <summary>Where the bone ends, and the way it points when the arms are spread for calibration.</summary>
            public readonly Vector3? End, Spread;

            public Bone(string name, string parent, Vector3 joint, Vector3? end = null, Vector3? spread = null)
            {
                Name = name;
                Parent = parent;
                Joint = joint;
                End = end;
                Spread = spread;
            }
        }

        private const string Apron = "Apron";

        private static readonly Bone[] Bones = Middle().Concat(Side("Right", 1)).Concat(Side("Left", -1)).ToArray();
        private static readonly string[] BoneNames = Bones.Select(bone => bone.Name).ToArray();

        private static IEnumerable<Bone> Middle()
        {
            yield return new Bone("Hips", null, new Vector3(0, 0.88f, 0.01f));
            yield return new Bone("Spine", "Hips", new Vector3(0, 0.97f, 0.02f));
            yield return new Bone("Chest", "Spine", new Vector3(0, 1.09f, 0.015f));
            yield return new Bone("UpperChest", "Chest", new Vector3(0, 1.20f, 0.01f));
            // Not part of a human: VillagerBody lays the front panel of the kilt over the thighs with it.
            yield return new Bone(Apron, "Hips", new Vector3(0, 0.83f, 0.015f));
            yield return new Bone("Neck", "UpperChest", new Vector3(0, 1.335f, 0));
            yield return new Bone("Head", "Neck", new Vector3(0, 1.42f, 0.01f));
        }

        private static IEnumerable<Bone> Side(string side, float x)
        {
            Vector3 At(float right, float up, float forward) => new(x * right, up, forward);
            var elbow = At(0.25f, 1.04f, 0.025f);
            var wrist = At(0.287f, 0.835f, 0.12f);
            var knee = At(0.13f, 0.48f, -0.015f);
            var ankle = At(0.17f, 0.09f, -0.07f);
            var ball = At(0.21f, 0.025f, 0.067f);
            yield return new Bone(side + "_Shoulder", "UpperChest", At(0.03f, 1.29f, 0));
            yield return new Bone(side + "_UpperArm", side + "_Shoulder", At(0.195f, 1.27f, -0.005f), elbow, At(1, 0, 0));
            yield return new Bone(side + "_LowerArm", side + "_UpperArm", elbow, wrist, At(1, 0, 0));
            yield return new Bone(side + "_Hand", side + "_LowerArm", wrist, At(0.25f, 0.65f, 0.167f), At(1, 0, 0));
            yield return new Bone(side + "_UpperLeg", "Hips", At(0.09f, 0.83f, 0.015f), knee, Vector3.down);
            yield return new Bone(side + "_LowerLeg", side + "_UpperLeg", knee, ankle, Vector3.down);
            yield return new Bone(side + "_Foot", side + "_LowerLeg", ankle, ball, new Vector3(0, -0.065f, 0.1427f));
            yield return new Bone(side + "_Toes", side + "_Foot", ball);
        }

        /// <summary>One villager: a root on the ground with an Animator, the skeleton and the skinned mesh.</summary>
        public static GameObject Build(string name, Look look, string folder)
        {
            var root = new GameObject(name);
            var skeleton = new GameObject("Skeleton").transform;
            skeleton.SetParent(root.transform, false);
            var joints = new Dictionary<string, Transform>();
            var standing = new Dictionary<string, Quaternion>();
            foreach (var bone in Bones)
            {
                var joint = new GameObject(bone.Name).transform;
                var parent = bone.Parent == null ? skeleton : joints[bone.Parent];
                joint.SetParent(parent, false);
                // Spread out, every joint has the same axes as the villager.
                var offset = bone.Parent == null ? bone.Joint
                    : Quaternion.Inverse(standing[bone.Parent]) * (bone.Joint - JointOf(bone.Parent));
                joint.localPosition = Vector3.Scale(offset, look.Size);
                standing[bone.Name] = bone.End == null ? bone.Parent == null ? Quaternion.identity : standing[bone.Parent]
                    : Quaternion.FromToRotation(bone.Spread.Value, bone.End.Value - bone.Joint);
                joints[bone.Name] = joint;
            }
            // Straight legs are a little longer than the model's, so stand taller to keep the feet on the ground.
            joints["Hips"].localPosition += Vector3.up
                * (JointOf("Left_Foot").y * look.Size.y - joints["Left_Foot"].position.y);

            var avatar = MakeAvatar(root, joints);
            avatar.name = name + " Avatar";

            // The mesh is bound in the pose the model was made in.
            foreach (var bone in Bones)
                joints[bone.Name].SetPositionAndRotation(Vector3.Scale(bone.Joint, look.Size), standing[bone.Name]);
            var skin = new GameObject("Body").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(root.transform, false);
            var mesh = MakeMesh(look, out var materials);
            mesh.name = name + " Mesh";
            mesh.bindposes = Bones.Select(bone => joints[bone.Name].worldToLocalMatrix).ToArray();
            skin.sharedMesh = mesh;
            skin.sharedMaterials = materials;
            skin.bones = Bones.Select(bone => joints[bone.Name]).ToArray();
            skin.rootBone = joints["Hips"];
            skin.quality = SkinQuality.Bone4;
            // Wide enough for any pose, so the villager does not vanish at the edge of the screen.
            skin.localBounds = new Bounds(Vector3.zero, new Vector3(1.6f, 2.2f, 1.6f));

            AssetDatabase.CreateAsset(mesh, $"{folder}{mesh.name}.asset");
            AssetDatabase.CreateAsset(avatar, $"{folder}{avatar.name}.asset");
            var animator = root.AddComponent<Animator>();
            animator.avatar = avatar;
            return root;
        }

        private static Vector3 JointOf(string bone) => Bones.First(item => item.Name == bone).Joint;

        private static Avatar MakeAvatar(GameObject root, Dictionary<string, Transform> joints)
        {
            var limit = new HumanLimit { useDefaultValues = true };
            var avatar = AvatarBuilder.BuildHumanAvatar(root, new HumanDescription
            {
                human = BoneNames.Where(bone => bone != Apron).Select(bone => new HumanBone
                    { boneName = bone, humanName = bone.Replace("_", ""), limit = limit }).ToArray(),
                skeleton = root.GetComponentsInChildren<Transform>().Select(joint => new SkeletonBone
                {
                    name = joint.name, position = joint.localPosition, rotation = joint.localRotation,
                    scale = joint.localScale
                }).ToArray(),
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                armStretch = 0.05f, legStretch = 0.05f
            });
            if (!avatar.isValid || !avatar.isHuman)
                throw new InvalidOperationException($"Unity does not accept the skeleton of {root.name} as a human.");
            return avatar;
        }

        // ---------------------------------------------------------------- Mesh

        /// <summary>The points of one part of the model, with the weight of every bone on each.</summary>
        private sealed class Part
        {
            public string Name;
            public Vector3[] Points, Normals;
            public Vector2[] UVs;
            public int[] Triangles;
            public Material Material;
            public float[][] Weights;
        }

        private static Mesh MakeMesh(Look look, out Material[] materials)
        {
            var parts = ReadModel();
            foreach (var part in parts)
                part.Weights = part.Points.Select(point => WeightsOf(part.Name, point)).ToArray();
            var body = parts.First(part => part.Name == "Body");
            Soften(body, 5);

            // The kilt moves exactly like the skin under it, so nothing shows through.
            foreach (var cloth in parts.Where(part => part.Name is "Skirt" or "Hip_Guards"))
                cloth.Weights = cloth.Points.Select(point => body.Weights[Enumerable.Range(0, body.Points.Length)
                    .OrderBy(i => (body.Points[i] - point).sqrMagnitude).First()]).ToArray();

            TuckUnder(body, parts.First(part => part.Name == "Skirt"));

            if (look.Dress)
            {
                parts.RemoveAll(part => part.Name is "Skirt" or "Hip_Guards" or "pCube1");
                parts.Add(MakeDress(body, look.Dress));
                // The belt goes over the dress.
                var belt = parts.First(part => part.Name == "Belt");
                belt.Points = belt.Points.Select(point => 
                    new Vector3(1.12f * point.x, point.y, 0.033f + 1.2f * (point.z - 0.033f))).ToArray();
                // Legs that cannot be seen cannot poke through the cloth either.
                body.Triangles = Keep(body, point => point.y < DressHem || point.y > DressTop - 0.01f || IsArm(point));
            }
            foreach (var cloth in parts.Where(part => look.Kilt && part.Name is "Skirt" or "pCube1"))
                cloth.Material = look.Kilt;
            var head = parts.First(part => part.Name == "Head");
            if (look.Face)
                head.Material = look.Face;
            if (look.Wig)
                parts.Add(MakeWig(head, look.Wig));

            var points = parts.SelectMany(part => part.Points.Select(point => Vector3.Scale(point, look.Size))).ToArray();
            var mesh = new Mesh
            {
                vertices = points,
                normals = parts.SelectMany(part => part.Normals).ToArray(),
                uv = parts.SelectMany(part => part.UVs).ToArray(),
                boneWeights = parts.SelectMany(part => part.Weights.Select(Strongest)).ToArray()
            };
            var groups = new Dictionary<Material, List<int>>();
            int first = 0;
            foreach (var part in parts)
            {
                if (!groups.TryGetValue(part.Material, out var list))
                    groups[part.Material] = list = new List<int>();
                list.AddRange(part.Triangles.Select(index => index + first));
                first += part.Points.Length;
            }
            materials = groups.Keys.ToArray();
            mesh.subMeshCount = materials.Length;
            for (int i = 0; i < materials.Length; i++)
                mesh.SetTriangles(groups[materials[i]], i);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            mesh.Optimize();
            return mesh;
        }

        private static List<Part> ReadModel()
        {
            var model = Load<GameObject>(Source);
            // The model looks backwards and its pivot is at the neck.
            var upright = Quaternion.Euler(0, 180, 0);
            var parts = model.GetComponentsInChildren<MeshFilter>().Select(filter => new Part
            {
                Name = filter.name,
                Points = filter.sharedMesh.vertices.Select(point => upright
                    * (Scale * model.transform.InverseTransformPoint(filter.transform.TransformPoint(point)))).ToArray(),
                Normals = filter.sharedMesh.normals.Select(normal => upright
                    * model.transform.InverseTransformDirection(filter.transform.TransformDirection(normal))).ToArray(),
                UVs = filter.sharedMesh.uv,
                Triangles = filter.sharedMesh.triangles,
                Material = filter.name == "Head" ? Load<Material>(Materials + "Villager Face.mat")
                    : filter.GetComponent<Renderer>().sharedMaterial
            }).ToList();
            float ground = parts.Min(part => part.Points.Min(point => point.y));
            foreach (var part in parts)
                for (int i = 0; i < part.Points.Length; i++)
                    part.Points[i].y -= ground;
            return parts;
        }

        /// <summary>The model's skin touches the kilt in places. Pull it in a little there.</summary>
        private static void TuckUnder(Part body, Part cloth)
        {
            for (int i = 0; i < body.Points.Length; i++)
                if (body.Points[i].y is > 0.5f and < 0.95f && !IsArm(body.Points[i])
                    && cloth.Points.Min(point => (point - body.Points[i]).sqrMagnitude) < 0.02f * 0.02f)
                    body.Points[i] -= 0.008f * body.Normals[i];
        }

        private static int[] Keep(Part part, Func<Vector3, bool> visible) =>
            Enumerable.Range(0, part.Triangles.Length / 3)
                .Select(i => part.Triangles.Skip(3 * i).Take(3).ToArray())
                .Where(corners => corners.Any(corner => visible(part.Points[corner])))
                .SelectMany(corners => corners).ToArray();

        /// <summary>
        /// Turns the headcloth, a separate piece of the head that comes down to the chest, into a wig. Its gold band
        /// stays gold. The beard is another separate piece and is left out.
        /// </summary>
        private static Part MakeWig(Part head, Material hair)
        {
            var piece = Pieces(head);
            int cloth = piece[Enumerable.Range(0, head.Points.Length).OrderBy(i => head.Points[i].y).First()];
            // The face is by far the largest piece, and the beard comes next.
            int beard = piece.GroupBy(number => number).OrderByDescending(group => group.Count())
                .Select(group => group.Key).Where(number => number != cloth).ElementAt(1);

            var kept = new List<int>();
            var wig = new List<int>();
            for (int i = 0; i < head.Triangles.Length; i += 3)
            {
                int corner = head.Triangles[i];
                var uv = head.UVs[corner];
                bool isBand = uv.x < 0.08f && uv.y > 0.56f;
                if (piece[corner] != beard)
                    (piece[corner] == cloth && !isBand ? wig : kept).AddRange(head.Triangles.Skip(i).Take(3));
            }
            head.Triangles = kept.ToArray();
            return new Part
            {
                Name = "Wig", Points = head.Points, Normals = head.Normals, UVs = head.UVs, Weights = head.Weights,
                Material = hair, Triangles = wig.ToArray()
            };
        }

        /// <summary>A number for each point. Points that triangles connect have the same number.</summary>
        private static int[] Pieces(Part part)
        {
            var (same, neighbours) = Connections(part);
            var piece = Enumerable.Repeat(-1, neighbours.Count).ToArray();
            for (int start = 0; start < piece.Length; start++)
            {
                if (piece[start] >= 0)
                    continue;
                var open = new Stack<int>(new[] { start });
                while (open.Count > 0)
                {
                    int point = open.Pop();
                    if (piece[point] >= 0)
                        continue;
                    piece[point] = start;
                    foreach (int next in neighbours[point])
                        open.Push(next);
                }
            }
            return same.Select(point => piece[point]).ToArray();
        }

        /// <summary>The model has several points in one place where its texture is cut. They count as one here.</summary>
        private static (int[] Same, List<HashSet<int>> Neighbours) Connections(Part part)
        {
            var places = new Dictionary<Vector3Int, int>();
            var same = part.Points.Select(point =>
            {
                var place = Vector3Int.RoundToInt(point * 20000);
                if (!places.TryGetValue(place, out int index))
                    places[place] = index = places.Count;
                return index;
            }).ToArray();
            var neighbours = places.Select(_ => new HashSet<int>()).ToList();
            for (int i = 0; i < part.Triangles.Length; i++)
            {
                int a = same[part.Triangles[i]];
                int b = same[part.Triangles[i % 3 == 2 ? i - 2 : i + 1]];
                if (a == b)
                    continue;
                neighbours[a].Add(b);
                neighbours[b].Add(a);
            }
            return (same, neighbours);
        }

        // ---------------------------------------------------------------- Weights

        private static float[] WeightsOf(string part, Vector3 at)
        {
            string side = at.x > 0 ? "Right_" : "Left_";
            float across = Mathf.Abs(at.x);
            switch (part)
            {
                case "Gauntlets": return One(side + "LowerArm");
                case "Collar": return One("UpperChest");
                case "Belt": return One("Hips");
                case "Mouth_Inner": return One("Head");
                // The cloth hangs from the head, and its ends rest on the chest.
                case "Head" when at.y < 1.33f || across > 0.095f || at.z < -0.1f:
                    return Mix("UpperChest", "Head", Ramp(at.y, 1.22f, 1.42f));
                case "Head": return Mix("Neck", "Head", Ramp(at.y, 1.35f, 1.43f));
                case "pCube1": return Mix(Apron, "Hips", Ramp(at.y, 0.76f, 0.90f));
            }

            if (IsHand(at))
                return Mix(side + "Hand", side + "LowerArm", Ramp(at.y, 0.80f, 0.84f));
            if (IsArm(at))
            {
                var elbow = JointOf("Right_LowerArm");
                var along = (JointOf("Right_Hand") - JointOf("Right_UpperArm")).normalized;
                return One(side + (Vector3.Dot(new Vector3(across, at.y, at.z) - elbow, along) > 0 ? "LowerArm" : "UpperArm"));
            }
            // The fold between belly and leg runs up and outwards.
            if (at.y < 0.74f + 0.7f * across)
                return One(side + (at.y > 0.48f ? "UpperLeg" : at.y > 0.10f ? "LowerLeg"
                    : at.z < 0.067f ? "Foot" : "Toes"));
            if (at.y > 1.22f && across > 0.10f)
                return One(side + "Shoulder");
            return TorsoWeights(at.y);
        }

        private static bool IsHand(Vector3 at) => at.y < 0.85f && Mathf.Abs(at.x) > 0.205f && at.y > 0.3f
            && (at.z > 0.085f || Mathf.Abs(at.x) > 0.23f);

        private static bool IsArm(Vector3 at) => IsHand(at)
            || at.y > 0.85f && Mathf.Abs(at.x) > Mathf.Lerp(0.160f, 0.178f, (at.y - 1.05f) / 0.2f);

        private static float[] TorsoWeights(float height)
        {
            (string Bone, float Height)[] chain =
                { ("Hips", 0.90f), ("Spine", 1.02f), ("Chest", 1.14f), ("UpperChest", 1.25f), ("Neck", 1.37f) };
            int above = Array.FindIndex(chain, item => item.Height > height);
            return above == 0 ? One("Hips") : above < 0 ? One("Neck")
                : Mix(chain[above - 1].Bone, chain[above].Bone, Ramp(height, chain[above - 1].Height, chain[above].Height));
        }

        /// <summary>Below the belt the dress follows the nearer leg, and both legs in the middle.</summary>
        private static float[] ClothWeights(Vector3 at)
        {
            var weights = new float[Bones.Length];
            float legs = Ramp(at.y, 0.90f, 0.70f);
            float right = Mathf.InverseLerp(-0.08f, 0.08f, at.x);
            float shins = Ramp(at.y, 0.54f, 0.42f);
            weights[IndexOf("Hips")] = 1 - legs;
            weights[IndexOf("Right_UpperLeg")] = legs * right * (1 - shins);
            weights[IndexOf("Left_UpperLeg")] = legs * (1 - right) * (1 - shins);
            weights[IndexOf("Right_LowerLeg")] = legs * right * shins;
            weights[IndexOf("Left_LowerLeg")] = legs * (1 - right) * shins;
            return weights;
        }

        /// <summary>Mixes the weights of each point with its neighbours'.</summary>
        private static void Soften(Part part, int times)
        {
            var (same, neighbours) = Connections(part);
            var weights = new float[neighbours.Count][];
            for (int i = 0; i < same.Length; i++)
                weights[same[i]] = part.Weights[i];
            for (int round = 0; round < times; round++)
                weights = weights.Select((own, i) => neighbours[i].Count == 0 ? own : own.Select((weight, bone) =>
                    0.4f * weight + 0.6f * neighbours[i].Average(next => weights[next][bone])).ToArray()).ToArray();
            part.Weights = same.Select(i => weights[i]).ToArray();
        }

        private static int IndexOf(string bone) => Array.IndexOf(BoneNames, bone);

        private static float[] One(string bone) => Mix(bone, bone, 1);

        private static float[] Mix(string from, string to, float amount)
        {
            var weights = new float[Bones.Length];
            weights[IndexOf(from)] = 1 - amount;
            weights[IndexOf(to)] += amount;
            return weights;
        }

        private static float Ramp(float value, float from, float to) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, value));

        /// <summary>Unity uses up to four bones for a point.</summary>
        private static BoneWeight Strongest(float[] weights)
        {
            var best = weights.Select((weight, bone) => (weight, bone)).OrderByDescending(item => item.weight).Take(4).ToArray();
            float sum = best.Sum(item => item.weight);
            return new BoneWeight
            {
                boneIndex0 = best[0].bone, weight0 = best[0].weight / sum,
                boneIndex1 = best[1].bone, weight1 = best[1].weight / sum,
                boneIndex2 = best[2].bone, weight2 = best[2].weight / sum,
                boneIndex3 = best[3].bone, weight3 = best[3].weight / sum
            };
        }

        // ---------------------------------------------------------------- Dress

        private const float DressTop = 1.28f;
        private const float DressHem = 0.24f;

        /// <summary>A straight linen dress: rings around the body, from under the collar to the shins.</summary>
        private static Part MakeDress(Part body, Material linen)
        {
            const int rings = 36;
            const int around = 40;
            var figure = body.Points.Where(point => !IsArm(point)).ToArray();
            var shape = new Vector2[rings][];
            for (int ring = 0; ring < rings; ring++)
            {
                float height = Mathf.Lerp(DressTop, DressHem, ring / (rings - 1f));
                // Tucked in under the collar, and wider at the bottom to leave room for a step.
                float slack = height > 1.2f ? Mathf.Lerp(0.014f, 0, (height - 1.2f) / 0.08f)
                    : Mathf.Lerp(0.035f, 0.014f, (height - DressHem) / 0.4f);
                var slice = figure.Where(point => Mathf.Abs(point.y - height) < 0.035f)
                    .Select(point => new Vector2(Mathf.Abs(point.x), point.z)).ToArray();
                // As far out as the body reaches in each direction. This also spans the gap between the legs.
                shape[ring] = Enumerable.Range(0, around).Select(i =>
                {
                    var way = Direction(i, around);
                    float reach = slice.Max(point => Mathf.Abs(way.x) * point.x + way.y * point.y) + slack;
                    return new Vector2(reach, 0);
                }).ToArray();
            }

            var part = new Part { Name = "Dress", Material = linen };
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            var weights = new List<float[]>();
            for (int ring = 0; ring < rings; ring++)
            {
                float height = Mathf.Lerp(DressTop, DressHem, ring / (rings - 1f));
                for (int i = 0; i <= around; i++)
                {
                    var at = Corner(shape, ring, i % around);
                    var point = new Vector3(at.x, height, at.y);
                    points.Add(point);
                    uvs.Add(new Vector2(i / (float)around, ring / (float)rings));
                    weights.Add(height > 0.90f ? TorsoWeights(height) : ClothWeights(point));
                }
            }
            var triangles = new List<int>();
            for (int ring = 0; ring < rings - 1; ring++)
                for (int i = 0; i < around; i++)
                {
                    int a = ring * (around + 1) + i, b = a + 1, c = a + around + 1, d = c + 1;
                    triangles.AddRange(new[] { a, c, b, b, c, d });
                }
            part.Points = points.ToArray();
            part.UVs = uvs.ToArray();
            part.Weights = weights.ToArray();
            part.Triangles = triangles.ToArray();
            part.Normals = new Vector3[points.Count];
            for (int ring = 0; ring < rings; ring++)
                for (int i = 0; i <= around; i++)
                {
                    int Index(int r, int n) => Mathf.Clamp(r, 0, rings - 1) * (around + 1) + n % around;
                    var down = part.Points[Index(ring + 1, i)] - part.Points[Index(ring - 1, i)];
                    var along = part.Points[Index(ring, i + 1)] - part.Points[Index(ring, i + around - 1)];
                    part.Normals[ring * (around + 1) + i] = Vector3.Cross(down, along).normalized;
                }
            return part;
        }

        private static Vector2 Direction(int i, int around)
        {
            float angle = 2 * Mathf.PI * i / around;
            return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        }

        /// <summary>
        /// Where the cloth is in one direction: the point that the reach in this and the next direction have in common,
        /// averaged with the rings above and below so there are no creases.
        /// </summary>
        private static Vector2 Corner(Vector2[][] shape, int ring, int i)
        {
            int around = shape[0].Length;
            float Reach(int n)
            {
                float sum = 0;
                int count = 0;
                for (int r = Mathf.Max(0, ring - 2); r <= Mathf.Min(shape.Length - 1, ring + 2); r++, count++)
                    sum += shape[r][(n + around) % around].x;
                return sum / count;
            }
            var way = Direction(i, around);
            var side = new Vector2(way.y, -way.x);
            float step = 2 * Mathf.PI / around;
            return way * Reach(i) + side * ((Reach(i + 1) - Reach(i - 1)) / (2 * Mathf.Sin(step)));
        }
    }
}
