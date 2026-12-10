using Thoth.AI.Game;
using UnityEngine;

namespace EgyptianVillage
{
    /// <summary>
    /// A villager the player can teach. Use it instead of <see cref="InteractableVillager"/>, on the same
    /// "Interaction" child: having both would show two name labels on top of each other.
    /// </summary>
    public sealed class TeachableVillager : IsInteractable
    {
        private VillagerMind mind;

        private void Awake() => mind = GetComponentInParent<VillagerMind>();

        protected override void Interact(VillageInteractionUI player)
        {
            if (mind)
                AIWorld.Instance.Pad.Open(mind, player);
            else
                Debug.LogError($"{name} needs a VillagerMind on a parent object.", this);
        }
    }
}
