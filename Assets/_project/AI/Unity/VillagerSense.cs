using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// What a villager notices on the way: the ground under and before them, the people around them, and the place they walk to.
    /// <see cref="GroundMap"/> finds the way, <see cref="WalkSense"/> chooses the next step, and <see cref="VillagerBody"/>
    /// takes it. Outside of the mapped village the NavMesh finds the way, and everything else is the same.
    /// </summary>
    internal sealed class VillagerSense
    {
        private const float ThinksEvery = 0.1f, LooksAhead = 0.9f, SeesPeople = 5, Elbow = 0.95f;
        private const float PlansAgainAfter = 1.6f, AsksTheMeshAfter = 3.5f, LostAt = 1.3f, OccupiedWithin = 0.55f;
        private const float LooksFor = 1.3f, LooksAgainAfter = 9;

        private static readonly List<VillagerSense> Everybody = new();
        private static AIWorld village;
        private static GroundMap map;

        /// <summary>The ground of the village, or null in the other scenes.</summary>
        internal static GroundMap Map
        {
            get
            {
                if (village == AIWorld.Instance)
                    return map;
                village = AIWorld.Instance;
                Everybody.RemoveAll(other => !other.body);
                return map = village && village.gameObject.scene.name == "EgyptianVillage" ? AIData.LoadGround() : null;
            }
        }

        private readonly VillagerBody body;
        private readonly NavMeshAgent agent;
        private readonly Transform player;
        private readonly NavMeshAgent playersAgent;
        private readonly WalkSense sense = new() { Habits = AIData.WalkHabits };
        private readonly List<Neighbour> neighbours = new();
        private readonly List<VillagerSense> met = new();
        private readonly Dictionary<object, float> lookedAt = new();
        private List<Spot> way = new();
        private int next;
        private float thinksAt, plannedAt, slope, height;
        private Step step;
        private object focus;
        private float focusUntil;

        /// <summary>Carries something on the head: gets out of the way less, and does not see what lies on the ground.</summary>
        internal bool Carries;
        /// <summary>People of a lower rank make more room.</summary>
        internal int Rank = 2;
        internal bool IsLying;
        /// <summary>Metres to the goal along the way.</summary>
        internal float Left { get; private set; }
        /// <summary>The direction in which the way goes on from here.</summary>
        internal Vector3 Onward { get; private set; }
        internal Vector3 Velocity;
        /// <summary>How fast the villager means to go now, in metres in a second.</summary>
        internal float Wants => (float)step.Speed;
        internal bool GivesWay => step.Waits && neighbours.Count > 0;
        private Vector3 Place => body.transform.position;
        private Vector3? GoalOf => body.Goal;

        internal VillagerSense(VillagerBody body, NavMeshAgent agent, Transform player)
        {
            (this.body, this.agent, this.player) = (body, agent, player);
            playersAgent = player ? player.GetComponent<NavMeshAgent>() : null;
            sense.Free = (_, x, z) => NavMesh.Raycast(Place, Place + Elbow * new Vector3((float)x, 0, (float)z), out var hit, agent.areaMask) ? hit.distance : Elbow;
            thinksAt = Time.time + Random.value * ThinksEvery;
            height = Place.y;
            _ = Map;
            Everybody.Add(this);
        }

        internal void Leave() => Everybody.Remove(this);

        private static Spot At(Vector3 place) => new(place.x, place.z);
        private static float Far(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        private bool IsHere => body && body.isActiveAndEnabled && !body.IsInside;
        private IEnumerable<VillagerSense> Others => Everybody.Where(other => other != this && other.IsHere);

        // ---------------------------------------------------------------- Towards

        /// <summary>
        /// Where to stand near a place. Beside somebody that is in front of them, where they can see who comes. And nobody stands
        /// where somebody stands already.
        /// </summary>
        internal Vector3 Choose(Vector3 place, float stopDistance)
        {
            var way = Vector3.ProjectOnPlane(place - Place, Vector3.up);
            var target = Place + way - way.normalized * stopDistance;
            if (Map == null || !map.Covers(At(place)))
                return target;
            var host = stopDistance > 0 ? Others.FirstOrDefault(other => Far(other.Place, place) < 0.6f) : null;
            if (host == null && !IsTaken(target, host))
                return target;
            var middle = host != null ? place : target;
            var best = target;
            float least = float.PositiveInfinity;
            foreach (float far in host != null ? new[] { stopDistance } : new[] { 0.75f, 1.1f })
                for (int i = 0; i < 12; i++)
                {
                    var side = Quaternion.Euler(0, 30 * i, 0) * Vector3.forward;
                    var spot = middle + far * side;
                    float cost = (float)map.CostAt(At(spot), !Carries);
                    if (cost > 6 || IsTaken(spot, host) || map.Open(At(Place), At(spot), 0.3) == null)
                        continue;
                    cost += 0.5f * Far(spot, Place) + (host != null ? 1.2f * (1 - Vector3.Dot(side, host.body.Facing)) : far);
                    if (cost < least)
                        (least, best) = (cost, spot);
                }
            return best;
        }

        private bool IsTaken(Vector3 spot, VillagerSense except) => player && Far(player.position, spot) < OccupiedWithin
            || Others.Any(other => other != except && Far(other.GoalOf ?? other.Place, spot) < OccupiedWithin);

        /// <summary>Finds the way. Returns where it ends, or null when there is none.</summary>
        /// <param name="byMesh">Asks the NavMesh instead of the map: for whoever does not get on with the map.</param>
        internal Vector3? Plan(Vector3 goal, bool byMesh = false)
        {
            plannedAt = Time.time;
            next = 1;
            step = default;
            thinksAt = 0;
            List<Spot> found = null;
            if (!byMesh && Map != null && map.Covers(At(Place)) && map.Covers(At(goal)))
            {
                // Whoever walks will be somewhere else by then.
                map.Crowd(Others.Where(other => !other.body.IsWalking && Far(other.Place, goal) > 0.5f).Select(other => At(other.Place))
                    .Concat(player && Far(player.position, goal) > 0.5f ? new[] { At(player.position) } : new Spot[0]));
                found = map.Way(At(Place), At(goal), !Carries);
                // The squares are a little rougher than the NavMesh.
                if (found != null && !NavMesh.Raycast(Ground(found[^1]), goal, out _, agent.areaMask))
                    found[^1] = At(goal);
            }
            if (found == null)
            {
                var path = new NavMeshPath();
                if (!agent.CalculatePath(goal, path) || path.corners.Length < 2)
                    return null;
                found = path.corners.Select(At).ToList();
            }
            way = found;
            var end = Ground(way[^1]);
            Left = Far(Place, end);
            Look();
            return end;
        }

        private Vector3 Ground(Spot spot)
        {
            var place = new Vector3((float)spot.X, Place.y, (float)spot.Z);
            return NavMesh.SamplePosition(place, out var ground, 1.5f, agent.areaMask) ? ground.position : place;
        }

        // ---------------------------------------------------------------- The next step

        private void Look()
        {
            if (way.Count < 2)
                return;
            var ahead = WalkSense.Ahead(At(Place), way, ref next, LooksAhead, out double off, out double left);
            Left = (float)left + (float)off;
            var onward = new Vector3((float)ahead.X - Place.x, 0, (float)ahead.Z - Place.z);
            if (onward.sqrMagnitude > 1e-6f)
                Onward = onward.normalized;
            isLost = off > LostAt;
        }
        private bool isLost;

        /// <summary>What to do now. The villager thinks ten times in a second, not all of them in the same frame.</summary>
        /// <param name="pace">How fast this villager likes to walk.</param>
        /// <param name="waited">Seconds since they last got on.</param>
        /// <param name="passes">True for whoever gives up on making room.</param>
        internal Step Next(float pace, float waited, bool passes)
        {
            Look();
            if (Time.time < thinksAt)
                return step;
            thinksAt = Time.time + ThinksEvery;
            if ((isLost || waited > PlansAgainAfter) && Time.time - plannedAt > PlansAgainAfter && GoalOf is { } goal)
                Plan(goal, waited > AsksTheMeshAfter);
            Meet(passes);
            var here = At(Place);
            sense.Ground = Map != null && map.Covers(here) ? spot => map.CostAt(spot, !Carries) : null;
            sense.Attention = Carries ? 0.8 : 1;
            pace *= Mathf.Clamp(1.05f - 0.9f * Mathf.Abs(slope), 0.6f, 1);
            if (sense.Ground != null)
                pace *= (float)GroundMap.PaceOn(map.At(here));
            step = sense.Decide(here, Onward.x, Onward.z, pace, Velocity.x, Velocity.z, Left, waited, neighbours);
            Notice();
            return step;
        }

        /// <summary>Uphill and downhill people walk a little slower.</summary>
        internal void Feel(float metres)
        {
            if (metres < 0.001f)
                return;
            slope = Mathf.Lerp(slope, Mathf.Clamp((Place.y - height) / metres, -0.6f, 0.6f), Mathf.Clamp01(3 * metres));
            height = Place.y;
        }

        private void Meet(bool passes)
        {
            neighbours.Clear();
            met.Clear();
            if (passes)
                return;
            foreach (var other in Everybody)
            {
                if (other == this || !other.IsHere || Far(other.Place, Place) > SeesPeople)
                    continue;
                bool stands = !other.body.IsWalking;
                bool isHost = GoalOf is { } goal && stands && Far(goal, other.Place) < 1.6f;
                double yields = Mathf.Clamp(0.5f + 0.18f * (other.Rank + (other.Carries ? 1.5f : 0) - Rank - (Carries ? 1.5f : 0)), 0.15f, 0.85f);
                Add(other, other.Place, other.Velocity, other.IsLying ? 1.15 : isHost ? 0.6 : stands ? 0.8 : 0.88, stands ? 1 : yields);
                // Nobody walks through between two who talk to each other.
                if (stands && other.body.LookAt && other.body.LookAt.TryGetComponent<VillagerBody>(out var friend) && friend != body && !friend.IsWalking
                    && friend.LookAt == other.body.transform && Far(friend.transform.position, other.Place) < 2.2f)
                    Add(other, (other.Place + friend.transform.position) / 2, Vector3.zero, 0.7, 1);
            }
            if (player && Far(player.position, Place) < SeesPeople)
                Add(null, player.position, playersAgent ? playersAgent.velocity : Vector3.zero, 0.95, 1);
        }

        private void Add(VillagerSense who, Vector3 place, Vector3 velocity, double room, double gives)
        {
            neighbours.Add(new Neighbour { Place = At(place), SpeedX = velocity.x, SpeedZ = velocity.z, Room = room, GivesWay = gives, Id = met.Count });
            met.Add(who);
        }

        // ---------------------------------------------------------------- Looking

        /// <summary>Whoever comes towards somebody is looked at for a moment, and then the eyes go back to the way.</summary>
        private void Notice()
        {
            if (Time.time < focusUntil || neighbours.Count == 0)
                return;
            int who = step.Minds;
            if (who < 0)
                for (int i = 0; i < neighbours.Count; i++)
                {
                    var off = new Vector3((float)neighbours[i].Place.X, 0, (float)neighbours[i].Place.Z) - Vector3.ProjectOnPlane(Place, Vector3.up);
                    if (off.magnitude < 2.6f && Vector3.Angle(off, body.Facing) < 75)
                        who = i;
                }
            if (who < 0 || met[who] is not { } somebody || lookedAt.TryGetValue(somebody, out float last) && Time.time - last < LooksAgainAfter)
                return;
            lookedAt[somebody] = Time.time;
            (focus, focusUntil) = (somebody, Time.time + LooksFor);
        }

        /// <summary>Who has the eyes of this villager now, or null.</summary>
        internal Transform Focus => Time.time < focusUntil && focus is VillagerSense other && other.body ? other.body.transform : null;

        /// <summary>For somebody who stands: whoever walks past closely.</summary>
        internal Transform Passer()
        {
            foreach (var other in Everybody)
                if (other != this && other.IsHere && other.body.IsWalking && Far(other.Place, Place) < 3
                    && Vector3.Angle(body.Facing, Vector3.ProjectOnPlane(other.Place - Place, Vector3.up)) < 85)
                    return other.body.transform;
            return null;
        }

        /// <summary>A place on the way, further ahead than the feet: people look into a bend before they walk into it.</summary>
        internal Vector3 Eyes()
        {
            int at = next;
            var ahead = way.Count < 2 ? At(Place + body.Facing) : WalkSense.Ahead(At(Place), way, ref at, 2.6, out _, out _);
            return new Vector3((float)ahead.X, Place.y, (float)ahead.Z);
        }

        /// <summary>True when the next step needs a look: a slope, a rug, a jar or plants.</summary>
        internal bool IsRough => Mathf.Abs(slope) > 0.12f || Map != null && map.Covers(At(Place))
            && map.At(At(Place + 0.9f * body.Facing)) is Thoth.AI.Ground.Rug or Thoth.AI.Ground.Crops or Thoth.AI.Ground.Thing;
    }
}
