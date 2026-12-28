using UnityEngine;

namespace EgyptianVillage
{
    [RequireComponent(typeof(SphereCollider))]
    public abstract class IsInteractable : MonoBehaviour
    {
        [SerializeField] private string displayName;
        [SerializeField, Min(0f)] private float labelHeight = 1f;

        private VillageInteractionUI nearbyPlayer;

        public string DisplayName => displayName;
        public Vector3 LabelPosition => transform.position + Vector3.up * labelHeight;

        private void Reset() => GetComponent<SphereCollider>().isTrigger = true;

        private void OnTriggerEnter(Collider other) => Notice(other);

        // The names are cleared when the player is switched off for a moment, for example for a view of the whole village.
        // Whoever still stands here afterwards gets the name back without stepping away first.
        private void OnTriggerStay(Collider other) => Notice(other);

        private void Notice(Collider other)
        {
            if (isActiveAndEnabled && other.GetComponentInParent<VillageInteractionUI>() is { } player
                && player && player.IsProximityProbe(other))
            {
                nearbyPlayer = player;
                player.ShowLabel(this);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (nearbyPlayer && nearbyPlayer.IsProximityProbe(other))
                ClearPlayer();
        }

        private void OnDisable() => ClearPlayer();

        internal void TryInteract(VillageInteractionUI player)
        {
            if (isActiveAndEnabled && nearbyPlayer == player)
                Interact(player);
        }

        protected abstract void Interact(VillageInteractionUI player);

        private void ClearPlayer()
        {
            if (nearbyPlayer)
                nearbyPlayer.HideLabel(this);
            nearbyPlayer = null;
        }
    }
}
