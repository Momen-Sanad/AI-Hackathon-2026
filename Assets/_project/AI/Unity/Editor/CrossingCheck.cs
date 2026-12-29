using System.Collections;
using System.Linq;
using EgyptianVillage;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using static Thoth.AI.Game.Editor.PlayModeCheck;
using Object = UnityEngine.Object;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Every plank over a channel, walked with clicks: onto it, off at the far side, and back in one click, three times.
    /// Unity -batchmode -executeMethod Thoth.AI.Game.Editor.CrossingCheck.Run
    /// </summary>
    internal static class CrossingCheck
    {
        public static void Run() => Begin("crossings", VillageMenu.ScenePath);

        public static IEnumerator Check()
        {
            yield return Wait(2.5f);
            var world = AIWorld.Instance;
            var player = world.Player.GetComponent<VillageInteractionUI>();
            var agent = player.GetComponent<NavMeshAgent>();
            var planks = Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).Where(box => box.name == "Channel crossing")
                .OrderBy(box => box.transform.position.x).ThenBy(box => box.transform.position.z).ToList();
            Require(planks.Count > 0, $"{planks.Count} planks over the channels");
            int number = 0;
            float longest = 0;
            foreach (var plank in planks)
            {
                number++;
                var middle = plank.transform.position;
                // The plank lies across its channel, which may run either way: the side with ground at both ends is the way over.
                bool isOver = NavMesh.SamplePosition(middle, out var over, 1, NavMesh.AllAreas);
                NavMeshHit west = default, east = default;
                string way = null;
                foreach (var (axis, name) in new[] { (Vector3.right, "along x"), (Vector3.forward, "along z") })
                {
                    if (way == null && NavMesh.SamplePosition(middle - axis * 2.5f, out var one, 1, NavMesh.AllAreas)
                        && NavMesh.SamplePosition(middle + axis * 2.5f, out var other, 1, NavMesh.AllAreas))
                        (west, east, way) = (one, other, name);
                }
                Require(way != null && isOver, $"plank {number} at {middle}: ground on both sides {way ?? "nowhere"}, and on it {isOver}");
                var path = new NavMeshPath();
                Require(NavMesh.CalculatePath(west.position, east.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete,
                    $"plank {number}: there is a way across");
                float length = path.corners.Skip(1).Select((corner, i) => Vector3.Distance(path.corners[i], corner)).Sum();
                Require(length < 7, $"plank {number}: the way goes over it, {length:0.0} m");
                agent.Warp(west.position);
                yield return Wait(2);
                for (int round = 0; round < 3; round++)
                {
                    foreach (var (place, what) in new[] { (over.position, "onto"), (east.position, "off"), (west.position, "back") })
                    {
                        float start = Time.time;
                        yield return WalkTo(world, player, place);
                        // WalkTo rests for a second after the walk.
                        float took = Time.time - start - 1;
                        longest = Mathf.Max(longest, took);
                        Log($"   plank {number}, round {round + 1}, {what}: {took:0.0} s");
                        Require(took < 6, $"plank {number}, round {round + 1}, {what}: no wait, {took:0.0} s");
                    }
                }
                yield return Capture("plank" + number);
            }
            Log($"ok: {number} planks, the longest walk took {longest:0.0} s");
        }
    }
}
