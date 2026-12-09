using UnityEngine;

namespace EgyptianVillage
{
    public sealed class InteractableVillager : IsInteractable
    {
        [SerializeField, TextArea(2, 8)] private string dialogue;

        protected override void Interact(VillageInteractionUI player) =>
            player.ShowText(DisplayName, dialogue, longForm: false);
    }
}
