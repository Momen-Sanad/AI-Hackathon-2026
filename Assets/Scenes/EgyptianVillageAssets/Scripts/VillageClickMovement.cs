using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace EgyptianVillage
{
    [RequireComponent(typeof(NavMeshAgent), typeof(Animator))]
    public sealed class VillageClickMovement : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private LayerMask world = 1;
        [SerializeField] private float walkSpeed = 3.1f;
        [SerializeField] private float sprintSpeed = 6.2f;
        [SerializeField] private float doubleClickSeconds = 0.32f;
        [SerializeField] private float doubleClickRadius = 30f;

        [SerializeField] private AudioClip[] footstepClips = System.Array.Empty<AudioClip>();
        [SerializeField, Range(0, 1)] private float footstepVolume = 0.5f;

        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int MotionSpeed = Animator.StringToHash("MotionSpeed");
        private static readonly int Grounded = Animator.StringToHash("Grounded");

        private NavMeshAgent agent;
        private Animator animator;
        private NavMeshPath path;
        private IsometricOcclusion occlusion;
        private float lastClickTime = float.NegativeInfinity;
        private Vector2 lastClickPosition;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            animator = GetComponent<Animator>();
            path = new NavMeshPath();
            occlusion = viewCamera.GetComponent<IsometricOcclusion>();
            animator.SetBool(Grounded, true);
            animator.SetFloat(MotionSpeed, 1f);
        }

        private void Update()
        {
            var touch = Touchscreen.current?.primaryTouch;
            var mouse = Mouse.current;
            bool touchPressed = touch != null && touch.press.wasPressedThisFrame;
            bool touchActive = touch != null && (touch.press.isPressed || touch.press.wasReleasedThisFrame);
            if (touchPressed || !touchActive && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                var pointer = touchPressed ? touch.position.ReadValue() : mouse.position.ReadValue();
                if (DictionaryController.IsAnyOpen || VillageInteractionUI.PointerOverUI(pointer))
                    lastClickTime = float.NegativeInfinity;
                else
                    MoveToPointer(pointer);
            }

            animator.SetFloat(Speed, agent.velocity.magnitude, 0.13f, Time.deltaTime);
        }

        private void OnFootstep(AnimationEvent step)
        {
            if (step.animatorClipInfo.weight <= 0.5f || footstepClips.Length == 0)
                return;

            var clip = footstepClips[Random.Range(0, footstepClips.Length)];
            AudioSource.PlayClipAtPoint(clip, transform.position, footstepVolume);
        }

        private void MoveToPointer(Vector2 pointer)
        {
            if (!agent.isOnNavMesh || !viewCamera.pixelRect.Contains(pointer))
                return;

            var ray = viewCamera.ScreenPointToRay(pointer);
            if (!Physics.Raycast(ray, out var hit, viewCamera.farClipPlane, world, QueryTriggerInteraction.Ignore))
                return;

            if (TryGetComponent<VillageInteractionUI>(out var interaction) && interaction.TryInteractAt(hit))
            {
                lastClickTime = float.NegativeInfinity;
                return;
            }

            var point = hit.point;
            if (occlusion != null && occlusion.IsFaded(hit.collider))
            {
                var floor = new Plane(Vector3.up, transform.position);
                if (!floor.Raycast(ray, out float distance))
                    return;

                point = ray.GetPoint(distance);
            }

            if (!FindWay(point, out var destination) && !FindWayBehind(ray, hit.distance, out destination))
                return;

            float now = Time.unscaledTime;
            bool sprint = now - lastClickTime <= doubleClickSeconds
                && (pointer - lastClickPosition).sqrMagnitude <= doubleClickRadius * doubleClickRadius;

            agent.speed = sprint ? sprintSpeed : walkSpeed;
            if (agent.SetPath(path))
                Thoth.AI.Game.AIWorld.Instance?.MarkDestination(destination);
            lastClickTime = sprint ? float.NegativeInfinity : now;
            lastClickPosition = pointer;
        }

        /// <summary>Ground near this point that the player can walk to. The way there is in <see cref="path"/>.</summary>
        private bool FindWay(Vector3 point, out Vector3 destination)
        {
            bool isGround = NavMesh.SamplePosition(point, out var ground, 0.8f, agent.areaMask);
            destination = ground.position;
            return isGround && agent.CalculatePath(destination, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        /// <summary>A tall thing like the well can stand in front of the ground that the player means.</summary>
        private bool FindWayBehind(Ray ray, float from, out Vector3 destination)
        {
            var behind = Physics.RaycastAll(ray, viewCamera.farClipPlane, world, QueryTriggerInteraction.Ignore);
            System.Array.Sort(behind, (one, other) => one.distance.CompareTo(other.distance));
            foreach (var hit in behind)
                if (hit.distance > from + 0.01f && FindWay(hit.point, out destination))
                    return true;
            destination = default;
            return false;
        }
    }
}

