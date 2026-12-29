using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Moves a villager. <see cref="VillagerSense"/> decides where the next step goes, the NavMeshAgent keeps them on the ground,
    /// and the speed drives the player's own Animator controller. The villager turns before walking off, speeds up and slows
    /// down, and stops before facing somebody. The head follows whoever is near, and on the way it looks where the feet will go.
    /// </summary>
    [RequireComponent(typeof(Animator), typeof(NavMeshAgent))]
    public sealed class VillagerBody : MonoBehaviour
    {
        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int MotionSpeed = Animator.StringToHash("MotionSpeed");
        private static readonly int Grounded = Animator.StringToHash("Grounded");

        // The controller's blend between its Idle (Speed 0) and Walk_N (Speed 2) clips, measured on the clips.
        private const float WalkBlend = 2;
        private const float IdleSeconds = 4.933f;
        private const float WalkSeconds = 0.967f;
        /// <summary>How far two steps of Walk_N carry a human of scale 1, measured on the resting sole.</summary>
        private const float StrideLength = 2;

        private const float ArrivedWithin = 0.06f;
        private const float EyeHeight = 1.5f;

        // The player's agent has Unity's default, 50. Agents ignore those with a higher number when they avoid others.
        private const int StandingPriority = 50;
        private const int WalkingPriority = 60;

        private Animator animator;
        private NavMeshAgent agent;
        private float standingOffset;
        private float checkGroundAt;
        private Transform neck;
        private Transform head;
        private Transform spine;
        private Transform apron;
        private Transform leftLeg;
        private Transform rightLeg;
        private PresentationTuning style;
        private Transform player;
        private Quaternion homeRotation;
        private Transform lookAt;
        private Vector3? goal;
        private float speed;
        private float turnSpeed;
        private bool turning;
        private bool facesPlayer;
        private float facedAt;
        private float blend;
        private Vector3 gaze;
        private Vector3 gazeSpeed;
        private Vector2 glance;
        private float nextGlance;
        private float rhythm;
        private float pace = 1;
        private Vector3 heading;
        private Vector3 lastPlace;
        private float moved;

        /// <summary>For pointing and acting out words.</summary>
        internal VillagerArms Arms { get; private set; }

        /// <summary>A villager who is not sure tilts their head.</summary>
        internal bool IsPuzzled { get; set; }
        internal bool IsWalking => goal.HasValue;
        internal Vector3? Goal => goal;
        internal VillagerSense Sense { get; private set; }
        internal Vector3 Facing => transform.forward;

        /// <summary>What the villager turns to when standing. Null means back to how they stood at first.</summary>
        internal Transform LookAt
        {
            get => lookAt;
            set
            {
                turning |= lookAt != value;
                lookAt = value;
            }
        }

        internal void Begin(PresentationTuning presentation, Transform person)
        {
            style = presentation;
            player = person;
            homeRotation = transform.rotation;
            animator = GetComponent<Animator>();
            agent = GetComponent<NavMeshAgent>();
            standingOffset = agent.baseOffset;
            checkGroundAt = 0;
            CorrectGround();
            agent.updateRotation = false;
            agent.autoBraking = false;
            // The agent only holds the villager on the ground. Its velocity is set below, and it must not brake by itself.
            agent.acceleration = 0.01f;
            agent.speed = 2;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            Sense?.Leave();
            Sense = new VillagerSense(this, agent, person);
            lastPlace = transform.position;
            heading = Facing;

            neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            FindCloth();
            Arms = new VillagerArms(animator);

            animator.applyRootMotion = false;
            // The walk clips ask for footstep sounds. Villagers make none.
            animator.fireEvents = false;
            animator.SetBool(Grounded, true);
            animator.SetFloat(MotionSpeed, 1);
            // Nobody breathes in step with their neighbour.
            rhythm = Random.value * 100;
            animator.Play(0, 0, Random.value);
            nextGlance = Time.time + Random.Range(2f, 6f);
        }

        /// <summary>What makes this one walk differently from the others.</summary>
        internal void Be(int rank, bool carries, float usualPace) => (Sense.Rank, Sense.Carries, pace) = (rank, carries, usualPace);

        private void OnDestroy() => Sense?.Leave();

        internal void FindCloth()
        {
            animator = GetComponent<Animator>();
            leftLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            rightLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            apron = leftLeg.parent.Find("Apron");
        }

        /// <summary>Two people who block each other's way for too long may pass through each other. The walls stay walls.</summary>
        private bool slips;
        internal bool PassesThrough => slips;
        private float width;
        // Where somebody was when they last got on, and since when they do not.
        private Vector3 gotTo;
        private float gotAt;
        private const float WaitsFor = 6, SettlesAfter = 4, SettlesWithin = 0.9f;

        /// <summary>
        /// Somebody who is in the way is walked around. When that does not work for long, they pass through each other, and
        /// when somebody else stands right at the goal, close to it is near enough. Otherwise a strike could wait for ever.
        /// </summary>
        private void GetPast(float left)
        {
            // Whoever passes through somebody goes on until they are past them.
            if (!goal.HasValue || Vector3.Distance(transform.position, gotTo) > (slips ? 1.4f : 0.4f))
            {
                gotTo = transform.position;
                gotAt = Time.time;
                slips = false;
                return;
            }
            float waits = Time.time - gotAt;
            if (waits > WaitsFor && !slips)
                slips = true;
            if (waits < SettlesAfter || left > SettlesWithin)
                return;
            goal = null;
            turning = true;
        }

        private Renderer[] parts;

        /// <summary>Behind the door of their house: nobody sees them, and they are in nobody's way.</summary>
        internal bool IsInside
        {
            get => parts != null;
            set
            {
                if (value == IsInside)
                    return;
                if (value)
                {
                    Stop();
                    goal = null;
                    parts = System.Array.FindAll(GetComponentsInChildren<Renderer>(), part => part.enabled);
                }
                foreach (var part in parts)
                    if (part)
                        part.enabled = !value;
                if (!value)
                    parts = null;
                agent.enabled = !value;
            }
        }

        /// <summary>For somebody with a place of their own: this is how they stand when they look at nobody.</summary>
        internal void StandLike(Quaternion rotation) => homeRotation = rotation;

        /// <summary>Puts the villager somewhere else at once.</summary>
        internal void Warp(Vector3 place)
        {
            goal = null;
            speed = 0;
            agent.Warp(place);
            lastPlace = transform.position;
        }

        /// <summary>Starts walking until the place is a given distance away.</summary>
        internal void WalkTo(Vector3 place, float stopDistance)
        {
            var way = FlatWay(place);
            if (!agent.isOnNavMesh || way.magnitude <= Mathf.Max(stopDistance, ArrivedWithin))
                return;
            if (NavMesh.SamplePosition(Sense.Choose(place, stopDistance), out var ground, 2, agent.areaMask))
                GoTo(ground.position);
        }

        private void GoTo(Vector3 place)
        {
            goal = Sense.Plan(place);
            gotTo = transform.position;
            gotAt = Time.time;
        }

        /// <summary>Comes to a halt within a step or so.</summary>
        internal void Stop()
        {
            if (!goal.HasValue)
                return;
            goal = null;
            float braking = speed * speed / (2 * style.WalkAcceleration);
            if (braking > ArrivedWithin && !NavMesh.Raycast(transform.position, transform.position + heading * braking, out var end, agent.areaMask))
                GoTo(end.position);
        }

        internal IEnumerator Walk(Vector3 place, float stopDistance)
        {
            WalkTo(place, stopDistance);
            // The limit only matters if something blocks the way.
            float giveUp = Time.time + 2 * FlatWay(place).magnitude / style.WalkSpeed + 4;
            while (IsWalking && Time.time < giveUp)
                yield return null;
            Stop();
        }

        /// <summary>Waits until the villager faces what they look at.</summary>
        internal IEnumerator Turn()
        {
            float giveUp = Time.time + 2.5f;
            while (lookAt && Time.time < giveUp && (IsWalking || Vector3.Angle(Facing, FlatWay(lookAt.position)) > 5))
                yield return null;
        }

        private Vector3 FlatWay(Vector3 place)
        {
            var way = place - transform.position;
            way.y = 0;
            return way;
        }

        private void Update()
        {
            if (style == null)
                return;
            if (!agent.enabled || IsInside)
                return;
            if (Time.time >= checkGroundAt)
                CorrectGround();
            if (!agent.isOnNavMesh)
                return;
            var way = Steer();
            Face(way);
            Animate();
        }

        /// <summary>Recover a buried body without losing its destination or moving a hidden resident.</summary>
        private void CorrectGround()
        {
            checkGroundAt = Time.time + 0.25f;
            if (!agent.enabled || IsInside || agent.isOnNavMesh && agent.isOnOffMeshLink)
                return;

            var position = transform.position;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (!NavMesh.SamplePosition(position, out var surface, 2.5f, filter))
                return;

            // Check the floor near the walkable surface. Ignore overhead canopies and interaction triggers.
            float height = surface.position.y;
            if (Physics.Raycast(surface.position + Vector3.up * 0.5f, Vector3.down, out var floor, 1f, 1,
                QueryTriggerInteraction.Ignore) && floor.normal.y > 0.65f && !floor.collider.GetComponentInParent<NavMeshAgent>())
                height = Mathf.Max(height, floor.point.y + 0.01f);

            float offset = Mathf.Max(standingOffset, height - surface.position.y);
            if (Mathf.Abs(agent.baseOffset - offset) > 0.015f)
                agent.baseOffset = offset;
            if (agent.isOnNavMesh && position.y >= height - 0.04f)
                return;

            if (agent.Warp(surface.position) && goal is { } destination)
                GoTo(destination);
        }

        /// <summary>Sets the agent's velocity. Returns the direction to walk in, or zero when standing.</summary>
        private Vector3 Steer()
        {
            float wanted = 0;
            var way = Vector3.zero;
            if (goal is { } place)
            {
                if (FlatWay(place).magnitude < ArrivedWithin)
                {
                    goal = null;
                    turning = true;
                }
                else
                {
                    var step = Sense.Next(pace * style.WalkSpeed, Time.time - gotAt, slips);
                    var next = new Vector3((float)step.SpeedX, 0, (float)step.SpeedZ);
                    // Whoever lets somebody go first, keeps their eyes on the way.
                    way = next.sqrMagnitude > 0.0025f ? next : Sense.Onward;
                    float off = Vector3.Angle(Facing, way);
                    // Turn on the spot first. On the way, slow down for a bend.
                    if (speed > 0.05f || off < 15)
                        wanted = next.magnitude * Mathf.InverseLerp(70, 15, off);
                    wanted = Mathf.Min(wanted, Mathf.Max(0.25f, Mathf.Sqrt(2 * style.WalkAcceleration * Mathf.Max(Sense.Left, FlatWay(place).magnitude))));
                }
            }
            GetPast(goal is { } there ? FlatWay(there).magnitude : 0);
            // To stop for somebody is quicker than to set off.
            speed = Mathf.MoveTowards(speed, wanted, (wanted < speed ? 1.6f : 1) * style.WalkAcceleration * Time.deltaTime);
            if (way != Vector3.zero)
                heading = speed < 0.05f ? way.normalized : Vector3.RotateTowards(heading, way.normalized, 3.6f * Time.deltaTime, 0);
            Sense.Velocity = heading * speed;
            if (agent.enabled && agent.isOnNavMesh)
                agent.velocity = Sense.Velocity;
            // What the feet have to keep up with is how far the villager really got.
            float metres = FlatWay(lastPlace).magnitude;
            lastPlace = transform.position;
            if (metres < 0.5f && Time.deltaTime > 0)
            {
                Sense.Feel(metres);
                moved = Mathf.Lerp(moved, metres / Time.deltaTime, Mathf.Clamp01(20 * Time.deltaTime));
            }
            // A walking villager gives way. Otherwise they can push the player against a corner, who gets stuck there.
            agent.avoidancePriority = goal.HasValue ? WalkingPriority : StandingPriority;
            // Without this, somebody who stands in a narrow place, like Meryt between the well and her jar, closes it for everybody.
            if (width <= 0)
                width = agent.radius;
            agent.radius = slips ? 0.05f : goal.HasValue ? width : 0.3f * width;
            return way;
        }

        private void Face(Vector3 way)
        {
            var company = lookAt ? lookAt : Visitor();
            var rotation = way != Vector3.zero ? Quaternion.LookRotation(way)
                : IsWalking || speed > 0.1f ? transform.rotation
                : company && FlatWay(company.position).sqrMagnitude > 0.01f
                    ? Quaternion.LookRotation(FlatWay(company.position))
                : homeRotation;
            float off = Quaternion.Angle(transform.rotation, rotation);
            // Somebody who steps aside a little is followed with the head first, and with the body after a moment.
            facedAt = off < 8 ? Time.time : facedAt;
            turning = way != Vector3.zero || off > 30 || Time.time - facedAt > 0.6f || turning && off > 1;
            float yaw = Mathf.SmoothDampAngle(transform.eulerAngles.y,
                turning ? rotation.eulerAngles.y : transform.eulerAngles.y, ref turnSpeed, 0.15f, style.TurnDegreesPerSecond);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
        }

        private bool IsPlayerNear => player && FlatWay(player.position).magnitude < style.NoticeRadius;

        /// <summary>The player, if they are near and the villager cannot see them by turning the head alone.</summary>
        private Transform Visitor()
        {
            facesPlayer = IsPlayerNear
                && (facesPlayer || Vector3.Angle(Facing, FlatWay(player.position)) > style.HeadTurnDegrees + 10);
            return facesPlayer ? player : null;
        }

        /// <summary>Plays the steps at the pace the villager really moves, so the feet do not slide.</summary>
        private void Animate()
        {
            float stride = StrideLength * animator.humanScale;
            float pace = moved;
            float turn = Mathf.Abs(turnSpeed);

            // Slow walking takes shorter steps. Turning on the spot takes very short ones.
            float steps = pace > 0.05f ? Mathf.Sqrt(pace * WalkSeconds / stride) : 0;
            steps = Mathf.Clamp01(Mathf.Max(steps, 0.35f * Mathf.Clamp01((turn - 15) / 90)));
            blend = Mathf.MoveTowards(blend, steps, 4 * Time.deltaTime);

            float perSecond = Mathf.Max(pace / (stride * Mathf.Max(blend, 0.2f)), Mathf.Clamp01(turn / 120));
            float walking = perSecond * Mathf.Lerp(IdleSeconds, WalkSeconds, blend);
            float breathing = Mathf.Lerp(0.8f, 1.2f, Mathf.PerlinNoise(rhythm, 0.15f * Time.time));
            animator.SetFloat(Speed, WalkBlend * blend);
            animator.SetFloat(MotionSpeed, Mathf.Lerp(breathing, walking, blend / 0.15f));
        }

        // The Animator has posed the bones by now. These changes last for one frame.
        private void LateUpdate()
        {
            if (style == null || IsInside)
                return;
            Sway();
            TurnHead();
            Arms.Apply();
            Drape();
        }

        /// <summary>Shifts the upper body slowly, so a standing villager is never quite still.</summary>
        private void Sway()
        {
            float standing = 1 - blend;
            float Drift(float row) => standing * (2 * Mathf.PerlinNoise(rhythm + row, 0.25f * Time.time) - 1);
            spine.rotation = Quaternion.AngleAxis(5 * Drift(10), Vector3.up)
                * Quaternion.AngleAxis(2.5f * Drift(20), transform.forward)
                * Quaternion.AngleAxis(2 * Drift(30), transform.right) * spine.rotation;
        }

        private void TurnHead()
        {
            var wanted = Gaze() + Arms.Nod * Vector2.up;
            gaze.x = Mathf.SmoothDampAngle(gaze.x, wanted.x, ref gazeSpeed.x, 0.22f);
            gaze.y = Mathf.SmoothDampAngle(gaze.y, wanted.y, ref gazeSpeed.y, 0.22f);
            gaze.z = Mathf.SmoothDampAngle(gaze.z, IsPuzzled ? style.HeadTiltDegrees : 0, ref gazeSpeed.z, 0.22f);

            neck.rotation = Quaternion.AngleAxis(0.4f * gaze.x, Vector3.up) * neck.rotation;
            var ahead = Quaternion.AngleAxis(gaze.x, Vector3.up);
            head.rotation = Quaternion.AngleAxis(gaze.z, ahead * transform.forward)
                * Quaternion.AngleAxis(gaze.y, ahead * transform.right)
                * Quaternion.AngleAxis(0.6f * gaze.x, Vector3.up) * head.rotation;
        }

        /// <summary>Degrees to the right and down: at the one they talk to, else at the player, else about.</summary>
        private Vector2 Gaze()
        {
            if (lookAt)
            {
                if (GazeAt(lookAt.TryGetComponent<ConceptObject>(out var thing) ? thing.Middle
                        : lookAt.position + Vector3.up * EyeHeight) is { } there)
                    return there;
            }
            else if (IsPlayerNear && GazeAt(player.position + Vector3.up * EyeHeight) is { } somebody)
                return somebody;

            if (blend > 0.2f)
            {
                if (Sense.Focus && GazeAt(Sense.Focus.position + Vector3.up * EyeHeight) is { } comer)
                    return comer;
                var ahead = IsWalking && GazeAt(Sense.Eyes() + Vector3.up * EyeHeight) is { } bend ? 0.8f * bend.x : 0;
                return new Vector2(Mathf.Clamp(ahead, -45, 45), Sense.IsRough ? 20 : 3);
            }
            if (Sense.Passer() is { } passer && GazeAt(passer.position + Vector3.up * EyeHeight) is { } past)
                return 0.8f * past;
            if (Time.time > nextGlance)
            {
                glance = glance == Vector2.zero ? new Vector2(Random.Range(-40f, 40f), Random.Range(-4f, 10f)) : Vector2.zero;
                nextGlance = Time.time + (glance == Vector2.zero ? Random.Range(3f, 8f) : Random.Range(1f, 2.5f));
            }
            return glance;
        }

        /// <summary>Null when the place is behind the villager's back.</summary>
        private Vector2? GazeAt(Vector3 place)
        {
            var way = place - head.position;
            float yaw = Vector3.SignedAngle(Facing, Vector3.ProjectOnPlane(way, Vector3.up), Vector3.up);
            if (Mathf.Abs(yaw) > 110)
                return null;
            float pitch = -Mathf.Asin(way.normalized.y) * Mathf.Rad2Deg;
            return new Vector2(Mathf.Clamp(yaw, -style.HeadTurnDegrees, style.HeadTurnDegrees), Mathf.Clamp(pitch, -20, 30));
        }

        /// <summary>The front panel of the kilt rests on the thigh that is further forward.</summary>
        internal void Drape()
        {
            if (!apron)
                return;
            float Lift(Transform leg)
            {
                var thigh = apron.parent.InverseTransformPoint(leg.GetChild(0).position)
                    - apron.parent.InverseTransformPoint(leg.position);
                return Mathf.Atan2(thigh.z, -thigh.y) * Mathf.Rad2Deg;
            }
            apron.localRotation = Quaternion.Euler(-Mathf.Max(0, Lift(leftLeg), Lift(rightLeg)), 0, 0);
        }
    }
}
