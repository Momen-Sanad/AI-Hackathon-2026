using UnityEngine;

namespace EgyptianVillage
{
    /// <summary>
    /// A text to read, as columns of hieroglyphs. Use it instead of <see cref="InteractableObject"/>, on the same object.
    /// The menu command Thoth AI > Apply no-shared-language does that.
    /// </summary>
    public sealed class GlyphScroll : GlyphInteractable
    {
        [Tooltip("The paper behind the signs. Plain when empty.")]
        [SerializeField] private Texture2D parchment;

        protected override void Show(VillageInteractionUI player) => World.Scroll.Open(Text, parchment, player);
    }
}
