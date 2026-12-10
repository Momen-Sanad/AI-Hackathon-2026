using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The body around a <see cref="VillagerBrain"/>: turns to the player, thinks for a moment, then looks at or
    /// walks to the thing the villager believes the sign means. Without a NavMeshAgent the villager only turns.
    /// </summary>
    public sealed class VillagerMind : MonoBehaviour
    {
        [Tooltip("An ID from villagers.json.")]
        [SerializeField] private string villagerId = "meryt";
        [Tooltip("The visible model, if it is a child of this object. It bobs while walking.")]
        [SerializeField] private Transform body;
        [Tooltip("Found by the name \"Head\" when empty.")]
        [SerializeField] private Transform head;
        [Tooltip("How far above this object the mind panel floats, in metres.")]
        [SerializeField] private float overlayHeight = 2.2f;
        [Tooltip("Degrees between this object's forward axis and the way the model looks.")]
        [SerializeField] private float modelYaw;

        private AIWorld world;
        private NavMeshAgent agent;
        private ObjectMarker marker;
        private IReadOnlyList<IReadOnlyList<Point>> drawing;
        private Coroutine acting;
        private Transform lookAt;
        private Transform partner;
        private Vector3 home;
        private Quaternion homeRotation;
        private Vector3 bodyRest;
        private Vector3 headRest;
        private Quaternion headRestRotation;
        private Vector3 neck;
        private float tilt;
        private float stride;

        public VillagerBrain Brain { get; private set; }
        internal MindOverlay Overlay { get; private set; }
        internal SpeechBubble Bubble { get; private set; }

        private void Awake()
        {
            world = AIWorld.Instance;
            if (!world)
            {
                Debug.LogError("The scene needs an AIWorld object.", this);
                enabled = false;
                return;
            }
            Brain = world.CreateBrain(this, villagerId);
            Overlay = MindOverlay.Create(world, Brain, transform, overlayHeight);
            Bubble = SpeechBubble.Create(world, Overlay, Brain.Profile.Name);
            marker = ObjectMarker.Create($"{Brain.Profile.Name}'s guess", world);

            home = transform.position;
            homeRotation = transform.rotation;
            agent = GetComponent<NavMeshAgent>();
            if (agent)
            {
                agent.updateRotation = false;
                agent.speed = world.Tuning.Presentation.WalkSpeed;
            }
            if (body)
                bodyRest = body.localPosition;
            if (!head)
                head = GetComponentsInChildren<Transform>().FirstOrDefault(part => part.name == "Head");
            if (head)
            {
                headRest = head.localPosition;
                headRestRotation = head.localRotation;
                // The head's own pivot is not at the neck, so tilt around the bottom of its mesh.
                var bounds = head.GetComponentInChildren<Renderer>().bounds;
                neck = head.parent.InverseTransformPoint(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
            }
        }

        private void OnDestroy()
        {
            if (world)
                world.Remove(this);
            if (Overlay)
                Destroy(Overlay.gameObject);
            if (Bubble)
                Destroy(Bubble.gameObject);
            if (marker)
                Destroy(marker.gameObject);
        }

        /// <summary>The player opened the pad in front of this villager.</summary>
        internal void Listen(Transform player)
        {
            Stop();
            Bubble.Hide();
            lookAt = partner = player;
            Brain.Listen();
        }

        /// <summary>The player shows a sign.</summary>
        internal void Hear(string glyphId, SceneContext scene, IReadOnlyList<IReadOnlyList<Point>> strokes,
            Transform player)
        {
            Stop();
            Bubble.Hide();
            drawing = strokes;
            lookAt = partner = player;
            Brain.Hear(glyphId, scene);
            acting = StartCoroutine(Think());
        }

        internal void Answer(bool correct)
        {
            string glyph = Brain.Now.GlyphId;
            string guess = Brain.Now.Guess;
            bool wasConfident = Brain.Now.IsConfident;
            Brain.Answer(correct);
            if (Brain.Now.State == MindState.Guessing)
            {
                acting = StartCoroutine(ShowGuess());
                return;
            }
            marker.Show(null, UIKit.Gold);
            lookAt = partner;
            if (Brain.Now.State == MindState.Confused)
                Say(guess, SpeechEvent.Confused);
            if (Brain.Now.State != MindState.Understood)
                return;
            // A confident villager already said so while walking there.
            if (!wasConfident)
                Say(guess, SpeechEvent.Understood);
            world.WordUnderstood(glyph, guess, drawing);
        }

        private void Say(string conceptId, SpeechEvent moment) =>
            Bubble.Say(world.Lines.Pick(Brain.Profile.Id, conceptId, moment));

        /// <summary>The player closed the pad. The villager goes back to their place.</summary>
        internal void Leave()
        {
            Stop();
            lookAt = null;
            Brain.Leave();
            WalkTo(home, 0);
        }

        private void Stop()
        {
            if (acting != null)
                StopCoroutine(acting);
            acting = null;
            marker.Show(null, UIKit.Gold);
            if (CanWalk)
                agent.ResetPath();
        }

        private IEnumerator Think()
        {
            yield return new WaitForSeconds(world.Tuning.Presentation.ThinkSeconds);
            Brain.Decide();
            yield return ShowGuess();
        }

        private IEnumerator ShowGuess()
        {
            var style = world.Tuning.Presentation;
            bool confident = Brain.Now.IsConfident;
            Say(Brain.Now.Guess, confident ? SpeechEvent.Understood : SpeechEvent.Asking);
            var thing = world.FindObject(Brain.Now.Guess, transform.position);
            if (thing)
            {
                lookAt = thing.transform;
                marker.Show(thing, confident ? UIKit.Gold : UIKit.Paper);
                float distance = Vector3.Distance(transform.position, thing.transform.position);
                if (confident && WalkTo(thing.transform.position, style.StopDistance))
                {
                    // The limit only matters if something blocks the way.
                    float giveUp = Time.time + 2 * distance / style.WalkSpeed + 1;
                    while (Time.time < giveUp && (agent.pathPending || agent.remainingDistance > agent.stoppingDistance))
                        yield return null;
                }
                for (float waited = 0; waited < 1 && Vector3.Angle(Facing, Towards(lookAt.position)) > 5; waited += Time.deltaTime)
                    yield return null;
            }
            acting = null;
            Brain.WaitForAnswer();
        }

        private bool CanWalk => agent && agent.isActiveAndEnabled && agent.isOnNavMesh;

        private bool WalkTo(Vector3 place, float stopDistance)
        {
            if (!CanWalk || !NavMesh.SamplePosition(place, out var ground, 3, agent.areaMask))
                return false;
            agent.stoppingDistance = stopDistance;
            return agent.SetDestination(ground.position);
        }

        private Vector3 Facing => Quaternion.Euler(0, modelYaw, 0) * transform.forward;

        private Vector3 Towards(Vector3 place)
        {
            var direction = place - transform.position;
            direction.y = 0;
            return direction.sqrMagnitude > 0.0001f ? direction : Facing;
        }

        private void Update()
        {
            var style = world.Tuning.Presentation;
            bool walking = CanWalk && agent.velocity.sqrMagnitude > 0.04f;

            var goal = walking ? RotationFacing(agent.velocity)
                : lookAt ? RotationFacing(Towards(lookAt.position)) : homeRotation;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, goal,
                style.TurnDegreesPerSecond * Time.deltaTime);

            if (body)
            {
                // The model has no legs to animate, so a small hop stands in for steps.
                stride = walking ? stride + Time.deltaTime * 9 : 0;
                body.localPosition = bodyRest + Vector3.up * (Mathf.Abs(Mathf.Sin(stride)) * style.BobHeight);
            }

            bool asking = Brain.Now.State == MindState.Confused || !Brain.Now.IsConfident
                && Brain.Now.State is MindState.Guessing or MindState.AwaitingConfirm;
            TiltHead(asking ? style.HeadTiltDegrees : 0);
        }

        private Quaternion RotationFacing(Vector3 direction)
        {
            direction.y = 0;
            return Quaternion.LookRotation(direction) * Quaternion.Euler(0, -modelYaw, 0);
        }

        private void TiltHead(float degrees)
        {
            if (!head)
                return;
            tilt = Mathf.Lerp(tilt, degrees, 1 - Mathf.Exp(-8 * Time.deltaTime));
            head.localPosition = headRest;
            head.localRotation = headRestRotation;
            head.RotateAround(head.parent.TransformPoint(neck), Facing, tilt);
        }
    }
}
