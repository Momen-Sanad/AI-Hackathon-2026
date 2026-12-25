using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The end of the intro film: the hand on the sign, the dark, the same hall, and what the player's answer to the official
    /// left on the stone. Every picture follows from the time alone, so it can jump to its end at any moment.
    /// </summary>
    internal sealed class MuseumFilm : MonoBehaviour
    {
        internal enum Part { None, Return, Find }

        private const float ReturnSeconds = 15.5f, StoneSeconds = 5, FindSeconds = 15;
        /// <summary>When the feather begins to shine, and when the hall can be seen.</summary>
        private const float Shine = 2.3f, Hall = 7.2f, Watch = 11.6f;
        private static readonly Vector3 BeforeStone = new(0.12f, 0, -0.98f), Aside = new(0.62f, 0, -1.02f), Near = new(0.44f, 0, -0.74f);

        private MuseumHall hall;
        private Actor student, woman, man, child, guide;
        private Answer? ending;
        private Part part;
        private float time;
        private bool hasShone;
        private Action shine;

        public Texture Picture => hall.Picture;
        public Part Now => part;
        public float Seconds => time;
        public float Length => part == Part.Return ? ReturnSeconds : FindSeconds;
        public bool IsOver => time >= Length;
        /// <summary>0 before the gold, 1 when the picture is nothing but gold.</summary>
        public float Gold { get; private set; }
        /// <summary>1 when the picture is black.</summary>
        public float Dark { get; private set; }
        /// <summary>How many people came to the stone.</summary>
        public int Visitors => new[] { woman, man, child, guide }.Count(actor => actor.IsHere);

        /// <summary>Null when the player's figure is not in the scene. Then the story shows pictures of the film.</summary>
        /// <param name="shine">Called when the feather begins to shine.</param>
        public static MuseumFilm Create(AIWorld world, Transform parent, IReadOnlyList<IReadOnlyList<IReadOnlyList<Point>>> signs, Answer? ending, Action shine)
        {
            var skin = world.Player ? world.Player.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(part => part.name.StartsWith("Researcher")) : null;
            var figure = skin ? skin.GetComponentInParent<Animator>(true) : null;
            var moves = world.Player ? world.Player.GetComponentsInChildren<Animator>(true).Select(animator => animator.runtimeAnimatorController).FirstOrDefault(found => found) : null;
            var visitor = Resources.Load<GameObject>("ThothAI/museum_visitor");
            if (!figure || !moves || !visitor || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                return null;
            var film = new GameObject("End of the film").AddComponent<MuseumFilm>();
            film.transform.SetParent(parent, false);
            film.ending = ending;
            film.shine = shine;
            film.hall = MuseumHall.Create(world, skin.sharedMaterials[0], signs);
            film.hall.transform.SetParent(film.transform, true);
            film.student = new Actor(film.hall, Instantiate(FigureOf(skin), film.hall.transform), moves, null, 1, 0);
            film.student.WearWatch(skin.sharedMaterials[0]);
            Actor Visitor(float size, float rhythm, Color shirt, Color trousers, Color hair, Color cheek) =>
                new(film.hall, Instantiate(visitor, film.hall.transform), moves, Clothes(skin.sharedMaterials[0], shirt, trousers, hair, cheek), size, rhythm);
            film.woman = Visitor(0.94f, 0.3f, new Color(0.13f, 0.42f, 0.42f), new Color(0.12f, 0.14f, 0.22f), new Color(0.10f, 0.06f, 0.05f), new Color(0.72f, 0.48f, 0.33f));
            film.woman.WearScarf(skin.sharedMaterials[0], new Color(0.62f, 0.30f, 0.42f));
            film.man = Visitor(1, 0.7f, new Color(0.55f, 0.22f, 0.14f), new Color(0.22f, 0.23f, 0.26f), new Color(0.30f, 0.29f, 0.28f), new Color(0.62f, 0.40f, 0.27f));
            film.child = Visitor(0.66f, 0.1f, new Color(0.85f, 0.62f, 0.16f), new Color(0.15f, 0.26f, 0.44f), new Color(0.09f, 0.05f, 0.04f), new Color(0.70f, 0.46f, 0.31f));
            film.child.BeAChild();
            film.guide = Visitor(1.02f, 0.5f, new Color(0.13f, 0.17f, 0.30f), new Color(0.32f, 0.29f, 0.25f), new Color(0.05f, 0.04f, 0.04f), new Color(0.55f, 0.35f, 0.23f));
            return film;
        }

        /// <summary>The object with the bones and the skin, and not the whole player with the controls.</summary>
        private static GameObject FigureOf(SkinnedMeshRenderer skin)
        {
            var top = skin.transform;
            while (top.parent && !(skin.bones.Length > 0 && skin.bones[0].IsChildOf(top)))
                top = top.parent;
            return top.gameObject;
        }

        /// <summary>The figure takes its colours from a small picture with 8 by 8 fields.</summary>
        private static Material Clothes(Material cloth, Color shirt, Color trousers, Color hair, Color skin)
        {
            var fields = Enumerable.Repeat(trousers, 64).ToArray();
            (fields[0], fields[1], fields[2], fields[3]) = (skin, 0.86f * skin, new Color(0.52f, 0.29f, 0.25f), hair);
            (fields[4], fields[5], fields[6], fields[7]) = (new Color(0.90f, 0.87f, 0.82f), new Color(0.27f, 0.17f, 0.10f), new Color(0.06f, 0.04f, 0.03f), shirt);
            (fields[8], fields[10], fields[11], fields[12]) = (0.8f * shirt, new Color(0.16f, 0.10f, 0.07f), new Color(0.16f, 0.10f, 0.07f), new Color(0.20f, 0.13f, 0.09f));
            var picture = new Texture2D(8, 8, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            picture.SetPixels(fields.Select(field => new Color(field.r, field.g, field.b, 1)).ToArray());
            picture.Apply(false);
            return new Material(cloth) { mainTexture = picture };
        }

        public void Play(Part next)
        {
            hall.Open();
            (part, time) = (next, 0);
            Show();
        }

        /// <summary>Everybody stands where the scene leaves them.</summary>
        public void Finish()
        {
            time = Mathf.Max(time, Length);
            Show();
        }

        private void Update()
        {
            if (part == Part.None)
                return;
            // Loading the hall can take a moment, and the film should not jump over it.
            time += Mathf.Min(Time.deltaTime, 0.1f);
            Show();
        }

        // The village has set its light by now, and the Animators have posed the bones.
        private void LateUpdate()
        {
            if (part == Part.None)
                return;
            Shoot();
            foreach (var actor in new[] { student, woman, man, child, guide })
                actor.Pose();
        }

        private float Share(float from, float to) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, time));
        private float Even(float from, float to) => Mathf.InverseLerp(from, to, time);

        // ---------------------------------------------------------------- what they do

        private void Show()
        {
            foreach (var actor in new[] { woman, man, child, guide })
                actor.IsHere = false;
            student.IsHere = true;
            if (part == Part.Return)
                Return();
            else
                Find();
        }

        private void Return()
        {
            if (time >= Shine && !hasShone)
            {
                hasShone = true;
                shine?.Invoke();
            }
            bool isDark = time >= Hall - 0.8f;
            Gold = isDark ? 0 : Share(Shine + 0.9f, Shine + 2.1f);
            Dark = isDark ? 1 - Share(Hall, Hall + 1.8f) : Share(Shine + 2.3f, Shine + 3.3f);
            if (time < Hall - 0.8f)
            {
                student.Stand(Near, -16);
                // The wrist stops before the stone, and the fingers reach it.
                student.Hold(null, time > 0.7f ? hall.FirstSign + new Vector3(-0.09f, -0.05f, -0.13f) : null);
                student.Gaze(hall.FirstSign);
                return;
            }
            student.Stand(BeforeStone, 0);
            bool looks = time > Watch + 0.5f;
            student.Hold(looks && time < Watch + 3.6f ? student.Before(-0.05f, 1.24f, 0.30f) : null, null);
            student.Gaze(looks && time < Watch + 3.4f ? student.Before(-0.05f, 1.22f, 0.32f) : hall.At(0, 1.65f, 0));
            student.Feel(0, time > Watch + 2.2f ? 1 : 0);
        }

        private void Find()
        {
            Gold = 0;
            Dark = 1 - Share(0, 0.7f);
            student.Feel(0, 0);
            student.Hold(null, null);
            student.Stand(Aside, -16);
            student.Gaze(hall.At(-0.1f, Mathf.Lerp(1.72f, 1.25f, Share(1.5f, 3.5f)), 0));
            float at = time - StoneSeconds;
            if (at < 0)
                return;
            switch (ending)
            {
                case Answer.Names: Names(at); break;
                case Answer.Truth: Truth(); break;
                case Answer.Lie: Lie(at); break;
                case Answer.Silence: Silence(at); break;
            }
        }

        /// <summary>Visitors say the names aloud, one after the other. The student cannot look at them.</summary>
        private void Names(float at)
        {
            woman.Walk(new Vector3(-2.3f, 0, -3.6f), new Vector3(-0.98f, 0, -1.22f), Even(StoneSeconds - 1.2f, StoneSeconds + 1.3f), 40);
            man.Walk(new Vector3(-2.7f, 0, -4.4f), new Vector3(-1.28f, 0, -1.95f), Even(StoneSeconds - 1.2f, StoneSeconds + 1.7f), 32);
            // The hand goes from one sign to the next.
            var line = hall.At(Mathf.Lerp(-0.30f, 0.22f, Even(StoneSeconds + 1.6f, StoneSeconds + 4.6f)), 1.24f, 0);
            woman.Point(at is > 1.3f and < 8.4f ? line : null);
            woman.Gaze(line);
            man.Gaze(at < 7.4f ? line : hall.At(1.35f, 1.6f, -1.7f));
            student.Walk(new Vector3(0.95f, 0, -1.10f), new Vector3(1.0f, 0, -1.62f), Even(StoneSeconds + 5.6f, StoneSeconds + 7.0f), -30, true);
            student.Gaze(at < 6.4f ? line : hall.At(0.7f, 0.2f, -0.9f));
            student.Feel(at > 3 ? 1 : 0, 0);
        }

        /// <summary>People come and stand still. Nobody knows the names, and the student lays a hand on the signs.</summary>
        private void Truth()
        {
            student.Walk(Aside, new Vector3(0.50f, 0, -0.76f), Even(StoneSeconds, StoneSeconds + 0.7f), -18);
            student.Hold(null, time > StoneSeconds + 0.6f && time < StoneSeconds + 5.6f ? hall.At(0.27f, 1.20f, -0.17f) : null);
            student.Gaze(hall.At(0, 1.22f, 0));
            student.Feel(0, time > StoneSeconds + 1.8f ? 1 : 0);
            woman.Walk(new Vector3(-2.6f, 0, -4.6f), new Vector3(-0.98f, 0, -1.50f), Even(StoneSeconds + 3.4f, StoneSeconds + 7.0f), 26);
            child.Walk(new Vector3(-2.1f, 0, -4.9f), new Vector3(-0.50f, 0, -1.52f), Even(StoneSeconds + 3.4f, StoneSeconds + 7.2f), 14);
            man.Walk(new Vector3(2.4f, 0, -5.2f), new Vector3(1.10f, 0, -1.95f), Even(StoneSeconds + 3.8f, StoneSeconds + 7.8f), -22);
            foreach (var actor in new[] { woman, child, man })
                actor.Gaze(hall.At(0, 1.35f, 0));
        }

        /// <summary>The player told the official that nobody stopped work. The papyrus in the next case says that they did.</summary>
        private void Lie(float at)
        {
            man.Stand(new Vector3(2.62f, 0, -0.36f), 190);
            woman.Stand(new Vector3(3.42f, 0, -1.30f), -84);
            var stone = hall.At(0, 1.35f, 0);
            woman.Gaze(at is > 3.0f and < 7.5f ? stone : hall.Papyrus);
            man.Gaze(at is > 3.6f and < 7.5f ? stone : hall.Papyrus);
            man.Point(at is > 1.0f and < 2.9f ? hall.Papyrus : null);
            if (at is > 3.3f and < 7.2f)
                woman.Point(stone);
            else
                woman.Point(null);
            student.Stand(new Vector3(0.66f, 0, -1.12f), Mathf.Lerp(-10, 48, Share(StoneSeconds + 5.0f, StoneSeconds + 6.2f)));
            student.Gaze(at < 5 ? hall.At(0, 1.3f, 0) : at < 7.6f ? hall.Papyrus : hall.At(1.1f, 0.2f, -0.5f));
            student.Feel(at > 5 ? 1 : 0, 0);
        }

        /// <summary>A child asks why the stone is empty there. The guide doesn't know, and they go on.</summary>
        private void Silence(float at)
        {
            student.Stand(new Vector3(0.86f, 0, -1.25f), -20);
            var empty = hall.At(-0.05f, 1.10f, 0);
            bool leaves = at > 5.0f;
            float go = Even(StoneSeconds + 5.0f, StoneSeconds + 9.2f);
            Vector3 childs = new(-0.42f, 0, -1.00f), guides = new(-1.05f, 0, -0.95f);
            if (leaves)
            {
                child.Walk(childs, new Vector3(-3.0f, 0, -7.2f), go, 200);
                guide.Walk(guides, new Vector3(-3.5f, 0, -7.6f), go, 200);
            }
            else
            {
                child.Stand(childs, 14);
                guide.Stand(guides, 42);
            }
            child.Point(at is > 0.5f and < 2.7f ? empty : null);
            child.Gaze(at < 1.9f ? empty : leaves ? null : guide.Face);
            if (at is > 2.4f and < 4.6f)
                guide.Mime("no idea");
            else
                guide.Point(null);
            guide.Gaze(at < 1.6f ? empty : leaves ? null : child.Face);
            if (at is > 2.6f and < 4.4f)
                guide.Shake(16 * Mathf.Sin(5.2f * (at - 2.6f)));
            student.Gaze(at < 6.4f ? empty : hall.At(0.45f, 0.25f, -0.5f));
            student.Feel(at > 1 ? 1 : 0, 0);
        }

        // ---------------------------------------------------------------- the camera and the light

        private void Shoot()
        {
            void Move(Vector3 from, Vector3 to, Vector3 look, Vector3 lookTo, float angle, float begin, float end, float sharp = 0)
            {
                // It never stands quite still, also when the scene is over and waits for a click.
                float share = Share(begin, end);
                var sway = 0.012f * new Vector3(Mathf.Sin(0.43f * time), Mathf.Sin(0.31f * time + 1), 0);
                hall.Look(Vector3.Lerp(from, to, share) + sway, Vector3.Lerp(look, lookTo, share), angle, sharp);
            }
            if (part == Part.Return)
            {
                if (time < Hall - 0.8f)
                {
                    // The same place of the camera as when the sign was touched in the beginning.
                    Move(new Vector3(-0.27f, 1.84f, -1.85f), new Vector3(-0.22f, 1.82f, -1.62f), new Vector3(0.13f, 1.80f, 0), new Vector3(0.13f, 1.81f, 0), 22, 0, Hall - 1);
                    float glow = Share(Shine, Shine + 0.7f);
                    // The stone goes darker, so that the two signs are the only light on it.
                    hall.Light(0.6f, 0.95f - 0.72f * glow, 0, 1.4f * glow);
                }
                else if (time < Watch)
                {
                    // The film came nearer to the stone. This goes back the same way.
                    Move(new Vector3(0.30f, 1.65f, -4.2f), new Vector3(0.55f, 1.85f, -8.6f), new Vector3(0.05f, 1.30f, 0), new Vector3(0, 1.40f, 0), 38, Hall, Watch + 1.2f);
                    hall.Light(1, 1, 0.12f, 0.35f * (1 - Share(Hall, Hall + 3)));
                }
                else
                {
                    Move(new Vector3(1.62f, 1.52f, -0.72f), new Vector3(1.40f, 1.50f, -0.70f), new Vector3(0.10f, 1.46f, -0.66f), new Vector3(0.10f, 1.44f, -0.68f), 36, Watch, ReturnSeconds + 1, 1.35f);
                    hall.Light(1, 1, 0.12f, 0);
                }
                return;
            }
            float at = time - StoneSeconds;
            if (at < 0)
            {
                Move(new Vector3(-0.62f, 1.62f, -2.35f), new Vector3(-0.42f, 1.55f, -1.92f), new Vector3(0.06f, 1.50f, 0), new Vector3(0.04f, 1.42f, 0), 36, 0, StoneSeconds + 0.5f);
                hall.Light(0.8f, 1, 0.12f, 0);
                return;
            }
            const float half = 5;
            float middle = StoneSeconds + half, end = FindSeconds + 1;
            Vector3 beside = new(-1.25f, 1.60f, 0.02f), besideTo = new(-1.12f, 1.58f, -0.12f);
            switch (ending)
            {
                case Answer.Names when at < half:
                    Move(new Vector3(0.30f, 1.66f, -3.7f), new Vector3(0.15f, 1.56f, -2.95f), new Vector3(-0.05f, 1.35f, 0), new Vector3(-0.05f, 1.27f, 0), 33, StoneSeconds, middle + 0.5f);
                    hall.Light(1, 1, 0.12f, 0);
                    break;
                case Answer.Names:
                    Move(beside, besideTo, new Vector3(0.70f, 1.42f, -1.62f), new Vector3(0.78f, 1.38f, -1.62f), 38, middle, end);
                    hall.Light(1, 1, 0.12f, 0);
                    break;
                case Answer.Truth when at < half - 0.4f:
                    Move(new Vector3(-1.15f, 1.60f, -1.95f), new Vector3(-0.98f, 1.55f, -1.72f), new Vector3(0.16f, 1.42f, -0.2f), new Vector3(0.16f, 1.38f, -0.2f), 35, StoneSeconds, middle);
                    hall.Light(1, 1.05f, 0.12f, 0.30f * Share(StoneSeconds + 1.2f, StoneSeconds + 2.6f));
                    break;
                case Answer.Truth:
                    Move(new Vector3(-0.15f, 1.72f, -4.6f), new Vector3(0, 2.25f, -7.0f), new Vector3(0, 1.25f, -0.4f), new Vector3(0, 1.20f, -0.4f), 36, middle - 0.4f, end);
                    hall.Light(1.25f, 1.15f, 0.12f, 0.30f);
                    break;
                case Answer.Lie when at < half - 0.6f:
                    Move(new Vector3(1.85f, 1.88f, -2.75f), new Vector3(1.98f, 1.80f, -2.50f), new Vector3(2.62f, 1.10f, -0.95f), new Vector3(2.62f, 1.12f, -0.95f), 39, StoneSeconds, middle);
                    hall.Light(1.3f, 0.7f, 0.7f, 0);
                    break;
                case Answer.Lie:
                    Move(beside, besideTo, new Vector3(1.05f, 1.36f, -1.25f), new Vector3(1.12f, 1.34f, -1.25f), 38, middle - 0.6f, end, 2.2f);
                    hall.Light(1.1f, 0.85f, 0.8f, 0);
                    break;
                case Answer.Silence when at < half:
                    Move(new Vector3(0.62f, 1.50f, -3.35f), new Vector3(0.48f, 1.46f, -2.95f), new Vector3(-0.35f, 1.20f, -0.3f), new Vector3(-0.32f, 1.20f, -0.3f), 34, StoneSeconds, middle);
                    hall.Light(1, 1, 0.12f, 0);
                    break;
                case Answer.Silence:
                    Move(new Vector3(0.3f, 1.62f, -4.0f), new Vector3(0.45f, 1.95f, -7.6f), new Vector3(0.15f, 1.25f, 0), new Vector3(0.1f, 1.30f, 0), 38, middle, end);
                    hall.Light(1 - 0.72f * Share(middle + 0.8f, end - 1), 1 - 0.45f * Share(middle + 1.5f, end), 0.05f, 0);
                    break;
                default:
                    Move(new Vector3(-0.42f, 1.60f, -3.2f), new Vector3(0.3f, 1.85f, -7.0f), new Vector3(0.05f, 1.40f, 0), new Vector3(0, 1.35f, 0), 37, StoneSeconds, end);
                    hall.Light(1, 1, 0.12f, 0);
                    break;
            }
        }

        /// <summary>One figure in the hall. It walks from place to place, points, looks at things and shows how it feels.</summary>
        private sealed class Actor
        {
            private static readonly int Speed = Animator.StringToHash("Speed"), MotionSpeed = Animator.StringToHash("MotionSpeed"), Grounded = Animator.StringToHash("Grounded");
            private const float WalkingPace = 1.5f, TurnsPerSecond = 210, LooksPerSecond = 130;

            private readonly MuseumHall hall;
            private readonly Transform body, head;
            private readonly Animator animator;
            private readonly VillagerArms arms;
            private readonly SkinnedMeshRenderer face;
            private readonly int concern, smile, blink;
            private readonly float size, rhythm;
            private readonly List<(Transform bone, Quaternion straight)> fingers = new();
            private float opens;
            private bool wantsOpen;
            private Vector3 place, last;
            private float turn, pace, headTurn, headNod, shake, sad, glad, wantsSad, wantsGlad;
            private Vector3? gaze;
            private string mime;
            private bool isNew = true;

            public Actor(MuseumHall hall, GameObject figure, RuntimeAnimatorController moves, Material clothes, float size, float rhythm)
            {
                this.hall = hall;
                (this.size, this.rhythm) = (size, rhythm);
                body = figure.transform;
                figure.SetActive(true);
                body.localScale = Vector3.one * size;
                animator = figure.GetComponentInChildren<Animator>(true);
                animator.enabled = true;
                animator.runtimeAnimatorController = moves;
                animator.applyRootMotion = false;
                // Nobody listens to the footsteps of these clips here.
                animator.fireEvents = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.SetBool(Grounded, true);
                arms = new VillagerArms(animator);
                // The model stands with open hands. The clips close them, and a finger that points or touches is straight.
                for (var bone = HumanBodyBones.RightThumbProximal; bone <= HumanBodyBones.RightLittleDistal; bone++)
                    if (animator.GetBoneTransform(bone) is { } finger && finger)
                        fingers.Add((finger, finger.localRotation));
                head = animator.GetBoneTransform(HumanBodyBones.Head);
                face = figure.GetComponentInChildren<SkinnedMeshRenderer>(true);
                face.enabled = true;
                face.updateWhenOffscreen = true;
                if (clothes)
                    face.sharedMaterials = Enumerable.Repeat(clothes, face.sharedMaterials.Length).ToArray();
                int Shape(string name)
                {
                    for (int i = 0; i < face.sharedMesh.blendShapeCount; i++)
                        if (face.sharedMesh.GetBlendShapeName(i).EndsWith(name, StringComparison.Ordinal))
                            return i;
                    return -1;
                }
                (concern, smile, blink) = (Shape("Concern"), Shape("Smile"), Shape("Blink"));
            }

            public bool IsHere
            {
                get => body.gameObject.activeSelf;
                set
                {
                    if (value == body.gameObject.activeSelf)
                        return;
                    body.gameObject.SetActive(value);
                    if (value)
                        animator.SetBool(Grounded, true);
                    isNew |= value;
                }
            }

            public Vector3 Face => head.position + 0.05f * Vector3.up;

            /// <summary>A place in front of the figure, in metres to its right, up and forward.</summary>
            public Vector3 Before(float right, float up, float forward) => body.position + size * (body.right * right + Vector3.up * up + body.forward * forward);

            public void Stand(Vector3 at, float facing)
            {
                IsHere = true;
                (place, turn) = (at, facing);
            }

            /// <param name="facing">Where they look when they have arrived, in degrees. 0 is to the stone.</param>
            public void Walk(Vector3 from, Vector3 to, float share, float facing, bool backwards = false)
            {
                var way = to - from;
                bool walks = share is > 0 and < 0.96f && !backwards;
                Stand(Vector3.Lerp(from, to, share), walks ? Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg : facing);
            }

            public void Point(Vector3? at)
            {
                mime = null;
                wantsOpen = at.HasValue;
                if (at is { } there)
                    arms.Point(there);
                else
                    arms.Rest();
            }

            public void Hold(Vector3? leftHand, Vector3? rightHand)
            {
                mime = null;
                wantsOpen = rightHand.HasValue;
                arms.Hold(leftHand, rightHand);
            }

            public void Mime(string word)
            {
                if (mime != word)
                    arms.Mime(word);
                mime = word;
            }

            public void Gaze(Vector3? at) => gaze = at;
            public void Shake(float degrees) => shake = degrees;
            public void Feel(float concerned, float pleased) => (wantsSad, wantsGlad) = (concerned, pleased);

            /// <summary>Call this every frame after the Animator.</summary>
            public void Pose()
            {
                if (!IsHere)
                    return;
                float step = Mathf.Max(Time.deltaTime, 0.0001f);
                // Between two pictures of the film somebody may stand somewhere else.
                bool jumps = isNew || Vector3.Distance(place, last) > 0.35f;
                pace = jumps ? 0 : Mathf.Lerp(pace, Vector3.Distance(place, last) / step, 1 - Mathf.Exp(-9 * step));
                last = place;
                isNew = false;
                body.position = hall.transform.position + place;
                body.rotation = jumps ? Quaternion.Euler(0, turn, 0) : Quaternion.RotateTowards(body.rotation, Quaternion.Euler(0, turn, 0), TurnsPerSecond * step);
                float walks = Mathf.Clamp01(pace / 0.7f);
                animator.SetFloat(Speed, 2 * walks);
                animator.SetFloat(MotionSpeed, Mathf.Lerp(0.85f + 0.3f * rhythm, pace / (WalkingPace * size), walks));
                arms.Apply();
                opens = Mathf.MoveTowards(opens, wantsOpen ? 1 : 0, step / 0.35f);
                foreach (var (bone, straight) in fingers)
                    bone.localRotation = Quaternion.Slerp(bone.localRotation, straight, 0.9f * opens);

                float wantTurn = 0, wantNod = 0;
                if (gaze is { } there)
                {
                    var way = Quaternion.Inverse(body.rotation) * (there - head.position);
                    wantTurn = Mathf.Clamp(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, -68, 68);
                    wantNod = Mathf.Clamp(-Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg, -30, 38);
                }
                headTurn = jumps ? wantTurn : Mathf.MoveTowards(headTurn, wantTurn, LooksPerSecond * step * Mathf.Clamp01(0.15f + Mathf.Abs(wantTurn - headTurn) / 25));
                headNod = jumps ? wantNod : Mathf.MoveTowards(headNod, wantNod, LooksPerSecond * step * Mathf.Clamp01(0.15f + Mathf.Abs(wantNod - headNod) / 25));
                head.rotation = Quaternion.AngleAxis(headTurn + shake, body.up) * Quaternion.AngleAxis(headNod, body.right) * head.rotation;
                shake = 0;

                sad = Mathf.MoveTowards(sad, wantsSad, step / 0.8f);
                glad = Mathf.MoveTowards(glad, wantsGlad, step / 0.8f);
                float eyes = Mathf.Repeat(Time.time + 7 * rhythm, 3.4f + rhythm);
                void Set(int shape, float share)
                {
                    if (shape >= 0)
                        face.SetBlendShapeWeight(shape, 100 * share);
                }
                Set(concern, sad);
                Set(smile, 0.7f * glad);
                Set(blink, eyes < 0.16f ? Mathf.Sin(Mathf.PI * eyes / 0.16f) : 0);
            }

            // ------------------------------------------------------------ small things to wear

            private static void Part(PrimitiveType kind, Transform bone, Vector3 at, Quaternion turn, Vector3 size, Material paint)
            {
                var part = GameObject.CreatePrimitive(kind);
                Destroy(part.GetComponent<Collider>());
                part.transform.SetPositionAndRotation(at, turn);
                part.transform.localScale = size;
                part.transform.SetParent(bone, true);
                part.GetComponent<Renderer>().sharedMaterial = paint;
            }

            public void WearWatch(Material cloth)
            {
                Material Paint(Color color) => new(cloth) { color = color, mainTexture = null };
                Transform lower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm), hand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                var along = (hand.position - lower.position).normalized;
                var at = Vector3.Lerp(lower.position, hand.position, 0.90f);
                Part(PrimitiveType.Cylinder, lower, at, Quaternion.FromToRotation(Vector3.up, along), new Vector3(0.074f, 0.011f, 0.074f), Paint(new Color(0.07f, 0.06f, 0.06f)));
                // In the pose of the model the back of the hand is up.
                Part(PrimitiveType.Cylinder, lower, at + 0.036f * Vector3.up, Quaternion.identity, new Vector3(0.042f, 0.004f, 0.042f), Paint(new Color(0.80f, 0.60f, 0.24f)));
                Part(PrimitiveType.Cylinder, lower, at + 0.040f * Vector3.up, Quaternion.identity, new Vector3(0.034f, 0.003f, 0.034f), Paint(new Color(0.93f, 0.91f, 0.84f)));
            }

            public void WearScarf(Material cloth, Color color)
            {
                var paint = new Material(cloth) { color = color, mainTexture = null };
                Part(PrimitiveType.Sphere, head, head.position + size * new Vector3(0, 0.115f, -0.030f), Quaternion.Euler(-16, 0, 0), size * new Vector3(0.232f, 0.275f, 0.225f), paint);
                Part(PrimitiveType.Sphere, animator.GetBoneTransform(HumanBodyBones.Neck), head.position + size * new Vector3(0, -0.045f, -0.012f), Quaternion.identity, size * new Vector3(0.185f, 0.20f, 0.185f), paint);
                Part(PrimitiveType.Sphere, animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest), head.position + size * new Vector3(0, -0.13f, -0.008f), Quaternion.identity, size * new Vector3(0.33f, 0.13f, 0.24f), paint);
            }

            /// <summary>A child is not a small grown-up: the head is larger.</summary>
            public void BeAChild() => head.localScale = 1.28f * Vector3.one;
        }
    }
}
