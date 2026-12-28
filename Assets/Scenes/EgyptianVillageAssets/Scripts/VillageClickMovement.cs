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
        private float touchedAt = float.NegativeInfinity;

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
            // A finger that slides turns the camera, so a tap only counts when the finger leaves the screen.
            bool tapped = VillageTouch.Tapped(out var tap);
            if (VillageTouch.IsTouching || tapped)
                touchedAt = Time.unscaledTime;
            var mouse = Mouse.current;
            // Browsers send a mouse click after a tap, too. It would be a second click, and the student would run.
            bool clicked = mouse != null && mouse.leftButton.wasPressedThisFrame && Time.unscaledTime - touchedAt > 0.7f;
            if (tapped || clicked)
            {
                var pointer = tapped ? tap : mouse.position.ReadValue();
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

            if (!NavMesh.SamplePosition(point, out var destination, 0.8f, agent.areaMask)
                || !agent.CalculatePath(destination.position, path)
                || path.status != NavMeshPathStatus.PathComplete)
                return;

            float now = Time.unscaledTime;
            bool sprint = now - lastClickTime <= doubleClickSeconds
                && (pointer - lastClickPosition).sqrMagnitude <= doubleClickRadius * doubleClickRadius;

            agent.speed = sprint ? sprintSpeed : walkSpeed;
            if (agent.SetPath(path))
                Thoth.AI.Game.AIWorld.Instance?.MarkDestination(destination.position);
            lastClickTime = sprint ? float.NegativeInfinity : now;
            lastClickPosition = pointer;
        }
    }
}

