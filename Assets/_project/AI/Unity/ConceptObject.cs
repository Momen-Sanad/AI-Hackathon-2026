using System.Collections.Generic;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>Marks a thing in the scene that a sign can refer to. The IDs are listed in concepts.json.</summary>
    public sealed class ConceptObject : MonoBehaviour
    {
        private static readonly List<ConceptObject> Enabled = new();

        [SerializeField] private string objectId;
        [Tooltip("Height of the marker above this object's position, in metres.")]
        [SerializeField] private float markerHeight = 1f;

        public static IReadOnlyList<ConceptObject> All => Enabled;

        public string ObjectId => objectId;
        public Vector3 Middle => transform.position + Vector3.up * (markerHeight / 2);
        public Vector3 MarkerPosition => transform.position + Vector3.up * markerHeight;

        public void Configure(string id, float height)
        {
            objectId = id;
            markerHeight = height;
        }

        private void OnEnable() => Enabled.Add(this);
        private void OnDisable() => Enabled.Remove(this);
    }
}
