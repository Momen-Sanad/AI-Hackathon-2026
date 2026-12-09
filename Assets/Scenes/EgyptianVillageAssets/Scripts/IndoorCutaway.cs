using UnityEngine;

namespace EgyptianVillage
{
    public sealed class IndoorCutaway : MonoBehaviour
    {
        [SerializeField] private MeshRenderer shell;
        [Tooltip("A copy of the building mesh split into two submeshes: the permanent base, then the fading shell.")]
        [SerializeField] private Mesh cutawayMesh;
        [Tooltip("The occupied room in the shell mesh's local coordinates.")]
        [SerializeField] private Bounds interior;
        [SerializeField] private Transform[] attachedToShell = System.Array.Empty<Transform>();
        [SerializeField] private Renderer[] alwaysVisible = System.Array.Empty<Renderer>();
        [Tooltip("Interior props which should clear completely when they block the player.")]
        [SerializeField] private Renderer[] hideWhenObstructing = System.Array.Empty<Renderer>();

        public MeshRenderer Shell => shell;
        public Mesh CutawayMesh => cutawayMesh;
        public Transform[] AttachedToShell => attachedToShell;
        public Renderer[] AlwaysVisible => alwaysVisible;
        public Renderer[] HideWhenObstructing => hideWhenObstructing;

        public bool Contains(Vector3 position) => interior.Contains(shell.transform.InverseTransformPoint(position));
    }
}
