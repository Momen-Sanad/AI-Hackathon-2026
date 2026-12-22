using System.Collections;
using Thoth.AI.Game;
using UnityEngine;

namespace EgyptianVillage
{
    /// <summary>
    /// A villager who answers in hieroglyphs. Use it instead of <see cref="InteractableVillager"/>, on the same object.
    /// The menu command Thoth AI > Apply no-shared-language does that. With a place set, the villager points there.
    /// </summary>
    public sealed class GlyphSpeechVillager : GlyphInteractable
    {
        /// <summary>Metres between the middle of the name label and the bubble.</summary>
        private const float LabelRoom = 0.5f;

        [Tooltip("What the villager points at while speaking. May be empty.")]
        [SerializeField] private Transform place;

        private Coroutine speaking;

        internal GlyphBubble Bubble { get; private set; }
        internal VillagerBody Body { get; private set; }
        internal Transform Place => place;

        protected override void Awake()
        {
            base.Awake();
            if (!enabled)
                return;
            Bubble = GlyphBubble.Create(World, Text, transform, LabelPosition.y - transform.position.y + LabelRoom);
            // Without a body, the villager speaks but does not move.
            Body = GetComponentInParent<VillagerBody>();
            if (Body)
                Body.Begin(World.Tuning.Presentation, World.Player);
        }

        protected override void Show(VillageInteractionUI player)
        {
            Bubble.Show();
            if (!Body)
                return;
            if (speaking != null)
                StopCoroutine(speaking);
            speaking = StartCoroutine(Speak(player.transform));
        }

        /// <summary>The villager speaks first, to somebody who comes along.</summary>
        internal void Greet(VillageInteractionUI player)
        {
            if (enabled)
                Show(player);
        }

        private IEnumerator Speak(Transform player)
        {
            Body.Arms.Rest();
            Body.LookAt = player;
            yield return Body.Turn();
            if (place)
            {
                yield return new WaitForSeconds(World.Tuning.Presentation.GestureSeconds);
                Body.LookAt = place;
                yield return Body.Turn();
                Body.Arms.Point(place.position);
            }
            while (Bubble.IsVisible)
                yield return null;
            Body.Arms.Rest();
            Body.LookAt = null;
            speaking = null;
        }

        private void OnDestroy()
        {
            if (Bubble)
                Destroy(Bubble.gameObject);
        }
    }
}
