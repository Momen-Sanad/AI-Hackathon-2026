using UnityEngine;

namespace EgyptianVillage
{
    public sealed class InteractableObject : IsInteractable
    {
        [SerializeField, TextArea(6, 20)] private string text;

        protected override void Interact(VillageInteractionUI player) =>
            player.ShowText(DisplayName, text, longForm: true);
    }
}
