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
        [Tooltip("How far from its middle a click still counts, in metres. 0 uses the value from tuning.json.")]
        [SerializeField] private float clickRadius;

        public static IReadOnlyList<ConceptObject> All => Enabled;

        public string ObjectId => objectId;
        public float ClickRadius => clickRadius > 0 ? clickRadius : AIWorld.Instance.Tuning.Presentation.PointRadius;
        /// <summary>Whose eyes or legs these are, or null for a thing.</summary>
        internal VillagerMind Owner { get; private set; }
        public Vector3 Middle => transform.position + Vector3.up * (markerHeight / 2);
        public Vector3 MarkerPosition => transform.position + Vector3.up * markerHeight;

        public void Configure(string id, float height, float radius = 0)
        {
            objectId = id;
            markerHeight = height;
            clickRadius = radius;
        }

        /// <summary>A part of a villager that can be clicked, for words such as "walk" and "see".</summary>
        internal static ConceptObject Part(VillagerMind owner, string id, float from, float height, float radius)
        {
            var part = new GameObject($"{owner.Brain.Profile.Name}'s {id}").AddComponent<ConceptObject>();
            part.transform.SetParent(owner.transform, false);
            part.transform.localPosition = Vector3.up * from;
            part.Configure(id, height, radius);
            part.Owner = owner;
            return part;
        }

        private void OnEnable() => Enabled.Add(this);
        private void OnDisable() => Enabled.Remove(this);
    }
}
