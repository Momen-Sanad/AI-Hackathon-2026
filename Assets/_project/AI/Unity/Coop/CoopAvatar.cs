using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The other student. A copy of the player's figure with nothing but its looks and its walk: no clicks, no paths and nothing
    /// to bump into. It follows the places the friend sends, a moment behind, so that the steps are smooth.
    /// </summary>
    internal sealed class CoopAvatar : MonoBehaviour
    {
        private const float Behind = 0.15f, Jump = 6, Pause = 0.5f;
        private static readonly Color Tint = new(0.55f, 0.80f, 1.00f);
        private static readonly string[] Skin = { "skin", "hair", "eye", "face", "head" };
        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int MotionSpeed = Animator.StringToHash("MotionSpeed");
        private static readonly int Grounded = Animator.StringToHash("Grounded");

        private readonly List<(float time, Vector3 place, float yaw)> steps = new();
        private AIWorld world;
        private Coop coop;
        private GameObject body;
        private Animator animator;
        private Canvas nameTag;
        private TMP_Text letters;
        private string written;

        internal bool IsShown => body.activeSelf;

        internal static CoopAvatar Create(AIWorld world, Coop coop)
        {
            var avatar = new GameObject("Friend").AddComponent<CoopAvatar>();
            avatar.transform.SetParent(world.transform, false);
            avatar.world = world;
            avatar.coop = coop;
            avatar.body = Copy(world.Player, avatar.transform);
            avatar.animator = avatar.body.GetComponentInChildren<Animator>(true);
            avatar.Dress();
            avatar.Label();
            avatar.Hide();
            return avatar;
        }

        /// <summary>The copy is made under something switched off, so that none of the player's own code ever wakes up in it.</summary>
        private static GameObject Copy(Transform player, Transform parent)
        {
            var closed = new GameObject("Friend in the making");
            closed.SetActive(false);
            var copy = Instantiate(player.gameObject, closed.transform);
            copy.name = "Friend's figure";
            // What the game made on the player: the probe that notices things, the names and pages on screen, a sack on the shoulders.
            foreach (var child in copy.GetComponentsInChildren<Transform>(true)
                .Where(child => child && child != copy.transform && (child.name is "Interaction Probe" or "Village Interaction" or "Grain sack"
                    || child.GetComponent<Canvas>() || child.GetComponent<Camera>() || child.GetComponent<AudioListener>())).ToList())
                if (child)
                    DestroyImmediate(child.gameObject);
            // Code first: it asks for the parts that go after it.
            Strip(copy, part => part is MonoBehaviour);
            Strip(copy, part => part is NavMeshAgent or NavMeshObstacle or Collider or Rigidbody or AudioSource or AudioListener or Camera);
            foreach (var part in copy.GetComponentsInChildren<Transform>(true))
                part.gameObject.tag = "Untagged";
            if (copy.GetComponentInChildren<Animator>(true) is { } walk && walk)
            {
                walk.fireEvents = false;
                walk.applyRootMotion = false;
            }
            copy.transform.SetParent(parent, false);
            copy.transform.localPosition = Vector3.zero;
            copy.transform.localRotation = Quaternion.identity;
            copy.transform.localScale = player.lossyScale;
            copy.SetActive(true);
            Destroy(closed);
            return copy;
        }

        private static void Strip(GameObject copy, Func<Component, bool> unwanted)
        {
            bool removed = true;
            while (removed)
            {
                removed = false;
                foreach (var part in copy.GetComponentsInChildren<Component>(true).Reverse().ToList())
                    // One that another still asks for goes in a later round.
                    if (part && unwanted(part) && !IsAskedFor(part))
                    {
                        DestroyImmediate(part);
                        removed = true;
                    }
            }
        }

        private static bool IsAskedFor(Component part)
        {
            var kind = part.GetType();
            return part.GetComponents<Component>().Any(other => other && other != part && other.GetType()
                .GetCustomAttributes(typeof(RequireComponent), true).Cast<RequireComponent>()
                .SelectMany(need => new[] { need.m_Type0, need.m_Type1, need.m_Type2 })
                .Any(needed => needed != null && needed.IsAssignableFrom(kind)));
        }

        /// <summary>Another colour for the clothes, so that nobody takes the friend for themselves.</summary>
        private void Dress()
        {
            var block = new MaterialPropertyBlock();
            foreach (var part in body.GetComponentsInChildren<Renderer>(true))
            {
                var paints = part.sharedMaterials;
                for (int i = 0; i < paints.Length; i++)
                {
                    var paint = paints[i];
                    if (!paint || Skin.Any(word => paint.name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0))
                        continue;
                    part.GetPropertyBlock(block, i);
                    foreach (string property in new[] { "_BaseColor", "_Color" })
                        if (paint.HasProperty(property))
                            block.SetColor(property, paint.GetColor(property) * Tint);
                    part.SetPropertyBlock(block, i);
                }
            }
        }

        private void Label()
        {
            nameTag = UIKit.WorldCanvas("Friend's name", transform, new Vector2(260, 50), 0.008f);
            nameTag.sortingOrder = 5;
            var box = UIKit.Box("Name", nameTag.transform, 0, 0, 260, 50);
            UIKit.Fill(box, UIKit.Night);
            letters = UIKit.Text(UIKit.Stretch(UIKit.Rect("Letters", box)), 30, UIKit.Blue, TextAlignmentOptions.Center);
        }

        /// <summary>A new place from the friend.</summary>
        internal void Move(Vector3 place, float yaw)
        {
            float now = Time.unscaledTime;
            // Somebody who was moved by the story does not walk across the village.
            if (steps.Count > 0 && (place - steps[^1].place).magnitude > Jump)
                steps.Clear();
            // After standing still the walk begins now, and not when the last place came.
            else if (steps.Count > 0 && now - steps[^1].time > Pause)
                steps[^1] = (now - 0.1f, steps[^1].place, steps[^1].yaw);
            steps.Add((now, place, yaw));
            while (steps.Count > 20)
                steps.RemoveAt(0);
            if (body.activeSelf)
                return;
            transform.SetPositionAndRotation(place, Quaternion.Euler(0, yaw, 0));
            body.SetActive(true);
            nameTag.gameObject.SetActive(true);
            if (animator)
            {
                animator.SetBool(Grounded, true);
                animator.SetFloat(MotionSpeed, 1);
            }
        }

        internal void Hide()
        {
            steps.Clear();
            body.SetActive(false);
            nameTag.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!IsShown || steps.Count == 0)
                return;
            float then = Time.unscaledTime - Behind;
            while (steps.Count > 2 && steps[1].time <= then)
                steps.RemoveAt(0);
            var from = steps[0];
            var to = steps.Count > 1 ? steps[1] : from;
            float share = Mathf.Clamp01(Mathf.InverseLerp(from.time, to.time, then));
            if (steps.Count == 1)
                share = 1;
            var place = Vector3.Lerp(from.place, to.place, share);
            float speed = Time.unscaledDeltaTime > 0 ? Vector3.ProjectOnPlane(place - transform.position, Vector3.up).magnitude / Time.unscaledDeltaTime : 0;
            transform.SetPositionAndRotation(place, Quaternion.Slerp(Quaternion.Euler(0, from.yaw, 0), Quaternion.Euler(0, to.yaw, 0), share));
            if (animator)
                animator.SetFloat(Speed, Mathf.Min(speed, 6.2f), 0.13f, Time.unscaledDeltaTime);
        }

        private void LateUpdate()
        {
            if (!IsShown || !world.View)
                return;
            string name = coop.FriendName ?? "";
            if (coop.FriendIsAway || coop.FriendIsBusy)
                name += " …";
            if (name != written)
            {
                written = name;
                bool isArabic = name.Any(letter => letter >= '؀' && letter <= 'ۿ') && world.ArabicFont;
                letters.font = isArabic ? world.ArabicFont : UIKit.Letters;
                letters.text = isArabic ? ArabicText.ToVisual(name) : name;
            }
            nameTag.transform.localScale = Vector3.one * (0.008f * Portrait.WorldScale(world.View));
            UIKit.FaceCamera(nameTag, world.View, transform.position + Vector3.up * 2.1f);
        }
    }
}
