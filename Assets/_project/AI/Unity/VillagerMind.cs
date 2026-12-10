using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Puts a <see cref="VillagerBrain"/> in the game: turns to the player, thinks for a moment, then looks at or walks to
    /// the thing the villager believes the sign means. <see cref="VillagerBody"/> does the moving.
    /// </summary>
    [RequireComponent(typeof(VillagerBody))]
    public sealed class VillagerMind : MonoBehaviour
    {
        [Tooltip("An ID from villagers.json.")]
        [SerializeField] private string villagerId = "meryt";
        [Tooltip("How far above this object the mind panel floats, in metres.")]
        [SerializeField] private float overlayHeight = 2.2f;
        [Tooltip("Where a villager who comes to teach this one stands. Beside this villager when empty.")]
        [SerializeField] private Transform meetingPlace;

        private AIWorld world;
        private VillagerBody body;
        private ObjectMarker marker;
        private IReadOnlyList<IReadOnlyList<Point>> drawing;
        private Coroutine acting;
        private Transform partner;
        private Vector3 home;

        public VillagerBrain Brain { get; private set; }
        internal MindOverlay Overlay { get; private set; }
        internal SpeechBubble Bubble { get; private set; }

        private void Awake()
        {
            world = AIWorld.Instance;
            if (!world)
            {
                Debug.LogError("The scene needs an AIWorld object.", this);
                enabled = false;
                return;
            }
            Brain = world.CreateBrain(this, villagerId);
            Overlay = MindOverlay.Create(world, Brain, transform, overlayHeight);
            Bubble = SpeechBubble.Create(world, Overlay, Brain.Profile.Name);
            marker = ObjectMarker.Create($"{Brain.Profile.Name}'s guess", world);

            home = transform.position;
            body = GetComponent<VillagerBody>();
            body.Begin(world.Tuning.Presentation, world.Player);
        }

        private void OnDestroy()
        {
            if (world)
                world.Remove(this);
            if (Overlay)
                Destroy(Overlay.gameObject);
            if (Bubble)
                Destroy(Bubble.gameObject);
            if (marker)
                Destroy(marker.gameObject);
        }

        /// <summary>The player opened the pad in front of this villager.</summary>
        internal void Listen(Transform player)
        {
            Stop();
            Bubble.Hide();
            body.LookAt = partner = player;
            Brain.Listen();
        }

        /// <summary>The player shows a sign.</summary>
        internal void Hear(string glyphId, SceneContext scene, IReadOnlyList<IReadOnlyList<Point>> strokes,
            Transform player)
        {
            Stop();
            Bubble.Hide();
            drawing = strokes;
            body.LookAt = partner = player;
            Brain.Hear(glyphId, scene);
            acting = StartCoroutine(Think());
        }

        internal void Answer(bool correct)
        {
            string glyph = Brain.Now.GlyphId;
            string guess = Brain.Now.Guess;
            bool wasConfident = Brain.Now.IsConfident;
            Brain.Answer(correct);
            if (Brain.Now.State == MindState.Guessing)
            {
                acting = StartCoroutine(ShowGuess());
                return;
            }
            marker.Show(null, UIKit.Gold);
            body.LookAt = partner;
            if (Brain.Now.State == MindState.Confused)
                Say(guess, SpeechEvent.Confused);
            if (Brain.Now.State != MindState.Understood)
                return;
            // A confident villager already said so while walking there.
            if (!wasConfident)
                Say(guess, SpeechEvent.Understood);
            world.WordUnderstood(this, glyph, guess, drawing);
        }

        internal void Say(string conceptId, SpeechEvent moment) =>
            Bubble.Say(world.Lines.Pick(Brain.Profile.Id, conceptId, moment));

        /// <summary>The player closed the pad. The villager goes back to their place.</summary>
        internal void Leave()
        {
            Stop();
            body.LookAt = null;
            Brain.Leave();
            body.WalkTo(home, 0);
        }

        private void Stop()
        {
            if (acting != null)
                StopCoroutine(acting);
            acting = null;
            marker.Show(null, UIKit.Gold);
            body.Stop();
        }

        /// <summary>Turns to somebody. Waiting for the result waits until the villager faces them.</summary>
        internal IEnumerator LookAt(Transform target)
        {
            body.LookAt = target;
            return body.Turn();
        }

        /// <summary>Walks up to another villager and faces them.</summary>
        internal IEnumerator Visit(VillagerMind other)
        {
            Stop();
            yield return body.Walk(other.PlaceFor(this), 0);
            body.LookAt = other.transform;
            yield return body.Turn();
        }

        /// <summary>Where a visitor stands. Without a set place, the two stand side by side on screen.</summary>
        private Vector3 PlaceFor(VillagerMind visitor)
        {
            if (meetingPlace)
                return meetingPlace.position;
            var across = world.View.transform.right;
            across.y = 0;
            across.Normalize();
            float side = Vector3.Dot(visitor.transform.position - transform.position, across) > 0 ? 1 : -1;
            return transform.position + across * (side * world.Tuning.Presentation.MeetDistance);
        }

        private IEnumerator Think()
        {
            yield return new WaitForSeconds(world.Tuning.Presentation.ThinkSeconds);
            Brain.Decide();
            yield return ShowGuess();
        }

        private IEnumerator ShowGuess()
        {
            bool confident = Brain.Now.IsConfident;
            Say(Brain.Now.Guess, confident ? SpeechEvent.Understood : SpeechEvent.Asking);
            var thing = world.FindObject(Brain.Now.Guess, transform.position);
            if (thing)
            {
                body.LookAt = thing.transform;
                marker.Show(thing, confident ? UIKit.Gold : UIKit.Paper);
                if (confident)
                    yield return body.Walk(thing.transform.position, world.Tuning.Presentation.StopDistance);
                yield return body.Turn();
            }
            acting = null;
            Brain.WaitForAnswer();
        }

        /// <summary>The way the villager looks.</summary>
        internal Vector3 Facing => body.Facing;

        private void Update() => body.IsPuzzled = Brain.Now.State == MindState.Confused || !Brain.Now.IsConfident
            && Brain.Now.State is MindState.Guessing or MindState.AwaitingConfirm;
    }
}
