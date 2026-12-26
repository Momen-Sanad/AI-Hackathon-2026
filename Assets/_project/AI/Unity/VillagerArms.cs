using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Points at things and acts out words with a villager's arms. The Animator poses the bones first, and then this
    /// moves the hands to where they should be. No animation clips are needed, so it fits every humanoid.
    /// </summary>
    internal sealed class VillagerArms
    {
        private const float BlendSeconds = 0.35f;

        private readonly Transform body;
        private readonly Transform head;
        private readonly Arm left;
        private readonly Arm right;
        private Vector3? target;
        private Vector3? leftPlace, rightPlace;
        private string word;
        private float startedAt;

        public VillagerArms(Animator animator)
        {
            body = animator.transform;
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            left = new Arm(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            right = new Arm(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
        }

        /// <summary>How far the head bows for what the arms do, in degrees. Up is negative.</summary>
        public float Nod { get; private set; }
        public bool IsBusy => target.HasValue || word != null || leftPlace.HasValue || rightPlace.HasValue;
        /// <summary>Which way the pointing arm goes.</summary>
        public Vector3 PointingWay => (right.Hand - right.Shoulder).normalized;

        /// <summary>Holds the right arm out to a thing.</summary>
        public void Point(ConceptObject thing) => Point(thing.Middle);

        public void Point(Vector3 place)
        {
            Rest();
            target = place;
        }

        /// <summary>Holds each hand at a place in the world. A hand without a place hangs down.</summary>
        public void Hold(Vector3? leftHand, Vector3? rightHand)
        {
            Rest();
            (leftPlace, rightPlace) = (leftHand, rightHand);
        }

        /// <summary>Acts out a word, again and again.</summary>
        public void Mime(string conceptId)
        {
            Rest();
            word = conceptId;
            startedAt = Time.time;
        }

        public void Rest()
        {
            target = leftPlace = rightPlace = null;
            word = null;
            Nod = 0;
        }

        /// <summary>Call this every frame after the Animator.</summary>
        public void Apply()
        {
            Vector3? leftHand = leftPlace, rightHand = rightPlace;
            var leftElbow = (-body.up - 0.6f * body.right).normalized;
            var rightElbow = (-body.up + 0.6f * body.right).normalized;
            if (target is { } place)
                rightHand = right.Shoulder + (place - right.Shoulder).normalized * right.Length;
            else if (word != null)
                Act(Time.time - startedAt, ref leftHand, ref rightHand, ref leftElbow, ref rightElbow);
            left.Reach(leftHand, leftElbow, body);
            right.Reach(rightHand, rightElbow, body);
        }

        private void Act(float time, ref Vector3? leftHand, ref Vector3? rightHand, ref Vector3 leftElbow,
            ref Vector3 rightElbow)
        {
            // Everything is measured in arm lengths, from the middle of the shoulders or from the head.
            float arm = right.Length;
            var chest = (left.Shoulder + right.Shoulder) / 2;
            Vector3 At(Vector3 from, float side, float up, float forward) =>
                from + arm * (side * body.right + up * body.up + forward * body.forward);

            switch (word)
            {
                case "water":
                    // Scoops water with one hand and drinks it.
                    float lifted = Hold(time, 2.4f);
                    rightHand = Vector3.Lerp(At(chest, 0.2f, -0.75f, 0.65f), At(head.position, 0.04f, -0.14f, 0.3f), lifted);
                    Nod = Mathf.Lerp(14, -16, lifted);
                    break;
                case "bread":
                    // Holds a loaf in both hands and takes bites.
                    float bite = Swing(time, 0.9f);
                    var loaf = Vector3.Lerp(At(chest, 0, -0.1f, 0.6f), At(head.position, 0, -0.16f, 0.32f), bite);
                    leftHand = At(loaf, -0.16f, 0, 0);
                    rightHand = At(loaf, 0.16f, 0, 0);
                    Nod = 8 * bite;
                    break;
                case "sun":
                    // Both hands draw a big circle, from the top down the sides.
                    float angle = Mathf.Lerp(0.12f, 2.7f, Swing(time, 2.8f));
                    var middle = At(chest, 0, 0.45f, 0.3f);
                    leftHand = At(middle, -0.62f * Mathf.Sin(angle), 0.62f * Mathf.Cos(angle), 0);
                    rightHand = At(middle, 0.62f * Mathf.Sin(angle), 0.62f * Mathf.Cos(angle), 0);
                    leftElbow = (-body.right - 0.3f * body.up).normalized;
                    rightElbow = (body.right - 0.3f * body.up).normalized;
                    Nod = -14;
                    break;
                case "hungry":
                    // Looks down and rubs the belly.
                    float round = time * 2 * Mathf.PI / 1.3f;
                    rightHand = At(chest, 0.04f + 0.14f * Mathf.Cos(round), -0.72f + 0.12f * Mathf.Sin(round), 0.36f);
                    Nod = 20;
                    break;
                case "many":
                    // The hands move apart, as if there were more and more.
                    float apart = Swing(time, 1.6f);
                    leftHand = At(chest, Mathf.Lerp(-0.12f, -0.85f, apart), 0.05f, 0.6f);
                    rightHand = At(chest, Mathf.Lerp(0.12f, 0.85f, apart), 0.05f, 0.6f);
                    break;
                case "house":
                    // Both hands draw a roof, from the top down.
                    float slope = Swing(time, 2f);
                    leftHand = At(head.position, Mathf.Lerp(-0.06f, -0.6f, slope), Mathf.Lerp(0.55f, 0.05f, slope), 0.25f);
                    rightHand = At(head.position, Mathf.Lerp(0.06f, 0.6f, slope), Mathf.Lerp(0.55f, 0.05f, slope), 0.25f);
                    Nod = -10;
                    break;
                case "door":
                    // Pushes a door open with one hand.
                    float push = Swing(time, 2f);
                    rightHand = At(chest, Mathf.Lerp(-0.1f, 0.6f, push), 0.05f, Mathf.Lerp(0.55f, 0.8f, push));
                    break;
                case "jar":
                    // Both hands feel their way down the sides of one tall pot.
                    float down = Swing(time, 2.2f);
                    float belly = Mathf.Lerp(0.14f, 0.34f, Mathf.Sin(Mathf.PI * down));
                    leftHand = At(chest, -belly, Mathf.Lerp(0.15f, -0.65f, down), 0.55f);
                    rightHand = At(chest, belly, Mathf.Lerp(0.15f, -0.65f, down), 0.55f);
                    break;
                case "road":
                    // Two flat hands show both sides of a path that goes on ahead.
                    float ahead = Mathf.Lerp(0.4f, 0.95f, Swing(time, 1.8f));
                    leftHand = At(chest, -0.18f, -0.25f, ahead);
                    rightHand = At(chest, 0.18f, -0.25f, ahead);
                    break;
                case "field":
                    // Sows with one hand, from side to side, while the other holds the seed.
                    leftHand = At(chest, -0.25f, -0.55f, 0.35f);
                    rightHand = At(chest, Mathf.Lerp(-0.25f, 0.8f, Swing(time, 1.6f)), -0.45f, 0.65f);
                    Nod = 10;
                    break;
                case "book":
                    // Writes on the open palm of the other hand.
                    leftHand = At(chest, -0.05f, -0.35f, 0.55f);
                    rightHand = At(chest, 0.02f + 0.16f * Swing(time, 0.7f), -0.27f, 0.52f);
                    Nod = 14;
                    break;
                case "pray":
                    // Both hands are raised, palms to the god, and the head bows now and then.
                    float bow = Hold(time, 4f);
                    leftHand = At(head.position, -0.34f, Mathf.Lerp(0.02f, -0.18f, bow), 0.5f);
                    rightHand = At(head.position, 0.34f, Mathf.Lerp(0.02f, -0.18f, bow), 0.5f);
                    Nod = Mathf.Lerp(0, 24, bow);
                    break;
                case "wash":
                    // Rubs cloth between two hands.
                    float rub = 0.12f * Mathf.Sin(2 * Mathf.PI * time / 0.7f);
                    leftHand = At(chest, -0.10f, -0.62f, 0.55f + rub);
                    rightHand = At(chest, 0.10f, -0.62f, 0.55f - rub);
                    Nod = 20;
                    break;
                case "lift":
                    // Reaches down with both hands and pulls up.
                    float pull = Swing(time, 1.6f);
                    leftHand = At(chest, -0.2f, Mathf.Lerp(-0.9f, -0.45f, pull), 0.6f);
                    rightHand = At(chest, 0.2f, Mathf.Lerp(-0.9f, -0.45f, pull), 0.6f);
                    Nod = 22;
                    break;
                case "shout":
                    // One arm goes up and down in front of the other one's face.
                    float shake = Swing(time, 0.55f);
                    rightHand = At(chest, 0.18f, Mathf.Lerp(0.05f, 0.42f, shake), 0.72f);
                    leftHand = At(chest, -0.5f, -0.55f, 0.15f);
                    break;
                case "talk":
                    // The hands move while speaking, a little differently every time.
                    float word1 = Mathf.PerlinNoise(0.9f * time, 0.3f), word2 = Mathf.PerlinNoise(0.8f * time, 7.7f);
                    leftHand = At(chest, -0.32f - 0.2f * word1, -0.55f + 0.3f * word1, 0.45f);
                    rightHand = At(chest, 0.32f + 0.2f * word2, -0.55f + 0.35f * word2, 0.5f);
                    Nod = 5 * word2;
                    break;
                case "wave":
                    rightHand = At(head.position, 0.5f + 0.12f * Mathf.Sin(2 * Mathf.PI * time / 0.6f), 0.35f, 0.15f);
                    break;
                case "walk":
                    // The arms swing with the steps.
                    float step = Mathf.Sin(2 * Mathf.PI * time / 1.1f);
                    leftHand = At(chest, -0.28f, -0.8f, 0.1f + 0.35f * step);
                    rightHand = At(chest, 0.28f, -0.8f, 0.1f - 0.35f * step);
                    break;
                case "see":
                    // Points at the eyes and then away, at what they see.
                    float away = Hold(time, 2f);
                    rightHand = Vector3.Lerp(At(head.position, 0.1f, 0.1f, 0.24f), At(head.position, 0.25f, 0.05f, 0.85f), away);
                    break;
                default:
                    // A word without a gesture of its own: open hands.
                    leftHand = At(chest, -0.55f, -0.35f, 0.5f);
                    rightHand = At(chest, 0.55f, -0.35f, 0.5f);
                    break;
            }
        }

        /// <summary>From 0 to 1 and back, gently.</summary>
        private static float Swing(float time, float seconds) => 0.5f - 0.5f * Mathf.Cos(2 * Mathf.PI * time / seconds);

        /// <summary>From 0 to 1 and back, with a moment of rest at both ends.</summary>
        private static float Hold(float time, float seconds) => Mathf.SmoothStep(0, 1, 2 * Swing(time, seconds) - 0.5f);

        private sealed class Arm
        {
            private readonly Transform upper;
            private readonly Transform lower;
            private readonly Transform hand;
            private readonly float upperLength;
            private readonly float lowerLength;
            private float strength;
            private Vector3 last;

            public Vector3 Shoulder => upper.position;
            public Vector3 Hand => hand.position;
            public float Length => upperLength + lowerLength;

            public Arm(Animator animator, HumanBodyBones shoulder, HumanBodyBones elbow, HumanBodyBones wrist)
            {
                upper = animator.GetBoneTransform(shoulder);
                lower = animator.GetBoneTransform(elbow);
                hand = animator.GetBoneTransform(wrist);
                upperLength = Vector3.Distance(upper.position, lower.position);
                lowerLength = Vector3.Distance(lower.position, hand.position);
            }

            /// <summary>Two-bone inverse kinematics. Without a place the arm goes back to what the Animator wants.</summary>
            public void Reach(Vector3? place, Vector3 elbowWay, Transform body)
            {
                strength = Mathf.MoveTowards(strength, place.HasValue ? 1 : 0, Time.deltaTime / BlendSeconds);
                if (strength == 0)
                    return;
                // Kept relative to the body, so an arm on its way down turns with the villager.
                if (place.HasValue)
                    last = body.InverseTransformPoint(place.Value);
                var shoulder = upper.position;
                var way = body.TransformPoint(last) - shoulder;
                float reach = Mathf.Clamp(way.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.01f, 0.995f * Length);
                way.Normalize();
                float along = (upperLength * upperLength - lowerLength * lowerLength + reach * reach) / (2 * reach);
                float aside = Mathf.Sqrt(Mathf.Max(0, upperLength * upperLength - along * along));
                var elbow = shoulder + way * along + Vector3.ProjectOnPlane(elbowWay, way).normalized * aside;

                float blend = Mathf.SmoothStep(0, 1, strength);
                Aim(upper, lower.position, elbow, blend);
                Aim(lower, hand.position, shoulder + way * reach, blend);
            }

            private static void Aim(Transform bone, Vector3 end, Vector3 goal, float blend) =>
                bone.rotation = Quaternion.Slerp(Quaternion.identity,
                    Quaternion.FromToRotation(end - bone.position, goal - bone.position), blend) * bone.rotation;
        }
    }
}
