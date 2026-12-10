using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Thoth.AI.Game.Editor.PlayModeCheck;

namespace Thoth.AI.Game.Editor
{
    /// <summary>Measures how a villager walks, frame by frame, so a check can tell a walk from a glide.</summary>
    internal sealed class MotionWatch
    {
        private static readonly HumanBodyBones[] Soles =
            { HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightFoot, HumanBodyBones.RightToes };

        private readonly string name;
        private readonly Transform villager;
        private readonly Transform[] soles;
        private readonly List<float> speeds = new();
        private readonly List<float> slides = new();
        private Vector3 lastPlace;
        private Vector3[] lastSoles;
        private int lastFrame;
        private float turnedFirst = -1;
        private float sideways;

        public MotionWatch(VillagerMind mind)
        {
            name = mind.Brain.Profile.Name;
            villager = mind.transform;
            var animator = mind.GetComponent<Animator>();
            Require(animator.isHuman && animator.runtimeAnimatorController.name == "StarterAssetsThirdPerson",
                $"{name} is a humanoid with the player's Animator controller");
            soles = Soles.Select(animator.GetBoneTransform).ToArray();
        }

        /// <summary>Call this every frame.</summary>
        public void Look()
        {
            if (Time.frameCount == lastFrame || Time.deltaTime <= 0)
                return;
            var now = soles.Select(sole => Flat(sole.position)).ToArray();
            var place = Flat(villager.position);
            if (lastSoles != null && Time.frameCount == lastFrame + 1)
            {
                var step = place - lastPlace;
                float speed = step.magnitude / Time.deltaTime;
                speeds.Add(speed);
                if (speed > 0.15f)
                {
                    float off = Vector3.Angle(villager.forward, step);
                    if (turnedFirst < 0)
                        turnedFirst = off;
                    sideways = Mathf.Max(sideways, off);
                }
                // In a walk one sole always rests on the ground.
                if (speed > 1)
                    slides.Add(now.Zip(lastSoles, (a, b) => (a - b).magnitude).Min() / Time.deltaTime);
            }
            lastSoles = now;
            lastPlace = place;
            lastFrame = Time.frameCount;
        }

        public void RequireWalk()
        {
            float top = speeds.OrderBy(speed => speed).ElementAt((int)(0.95f * speeds.Count));
            Require(top is >= 1.2f and <= 1.4f, $"{name} walks at {top:0.00} m/s");
            int start = speeds.FindIndex(speed => speed > 0.1f);
            int full = speeds.FindIndex(speed => speed > 0.9f * top);
            Require(full - start > 10, $"and needs {full - start} frames to reach that speed");
            Require(turnedFirst < 20 && sideways < 45,
                $"turns before setting off ({turnedFirst:0} degrees left) and faces the way ({sideways:0} degrees off at most)");
            float slide = slides.Average();
            Require(slide < 0.25f * top, $"the resting foot slides at {slide:0.00} m/s, so the steps fit the speed");
        }

        private static Vector3 Flat(Vector3 place) => Vector3.ProjectOnPlane(place, Vector3.up);
    }
}
