using Thoth.AI.Game;
using UnityEngine;
using UnityEngine.AI;

namespace EgyptianVillage
{
    // Presentation-only visitors use the village rig without a mind or interaction target.
    [RequireComponent(typeof(VillagerBody))]
    public sealed class AmbientVillager : MonoBehaviour
    {
        [SerializeField] private Transform player;
        [SerializeField] private Vector3 destination;
        [SerializeField] private string gesture;
        [SerializeField] private float pause = 3f;
        private VillagerBody body;
        private Vector3 home;
        private bool returning;
        private float nextMove;

        private void Start()
        {
            var world = AIWorld.Instance;
            if (!world || world.Tuning == null || !GetComponent<NavMeshAgent>().isOnNavMesh)
            {
                enabled = false;
                return;
            }
            body = GetComponent<VillagerBody>();
            body.Begin(world.Tuning.Presentation, player);
            home = transform.position;
            nextMove = Time.time + pause;
            if (!string.IsNullOrEmpty(gesture))
                body.Arms.Mime(gesture);
        }

        private void Update()
        {
            if (destination == Vector3.zero) return;
            if (body.IsWalking)
            {
                nextMove = Time.time + pause;
                return;
            }
            if (Time.time < nextMove) return;
            body.WalkTo(returning ? home : destination, 0);
            returning = !returning;
            nextMove = Time.time + pause;
        }
    }
}
