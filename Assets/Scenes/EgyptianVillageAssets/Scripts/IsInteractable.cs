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

        private void OnTriggerEnter(Collider other)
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
