using Thoth.AI;
using Thoth.AI.Game;
using UnityEngine;

namespace EgyptianVillage
{
    /// <summary>
    /// Somebody or something that uses hieroglyphs instead of English. What it says is in world_texts.json, under its
    /// display name. <see cref="GlyphLabels"/> draws its label, so that name is never shown.
    /// </summary>
    public abstract class GlyphInteractable : IsInteractable
    {
        internal AIWorld World { get; private set; }
        internal WorldText Text { get; private set; }

        protected virtual void Awake()
        {
            World = AIWorld.Instance;
            Text = World ? World.Texts.Find(DisplayName) : null;
            if (Text != null)
                return;
            Debug.LogError(World ? $"world_texts.json has no \"{DisplayName}\"." : "The scene needs an AIWorld object.", this);
            enabled = false;
        }

        protected sealed override void Interact(VillageInteractionUI player)
        {
            World.Meet(DisplayName);
            World.ReadDictionary();
            Show(player);
        }

        protected abstract void Show(VillageInteractionUI player);
    }
}
