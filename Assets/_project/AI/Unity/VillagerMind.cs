using System.Collections;
using System.Collections.Generic;
using System.Linq;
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

        /// <summary>How far a villager walks to show what walking is, in metres.</summary>
        private const float StrollLength = 1.1f;

        private AIWorld world;
        private VillagerBody body;
        private ObjectMarker marker;
        private IReadOnlyList<IReadOnlyList<Point>> drawing;
        private Coroutine acting;
        private Transform partner;
        private Vector3 home;
        private bool wasRefused;
        /// <summary>True while the villager faces the friend, who talks with them.</summary>
        private bool attends;

        internal void MoveHome(Vector3 point)
        {
            Stop();
            home = point;
            body.Warp(point);
        }

        public VillagerBrain Brain { get; private set; }
        /// <summary>Where the villager stands when nobody needs them.</summary>
        internal Vector3 Home
        {
            get => home;
            set => home = value;
        }
        /// <summary>The other direction: this villager teaching the player.</summary>
        public Teacher Teacher { get; private set; }
        internal VillagerArms Arms => body.Arms;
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
            Teacher = new Teacher(world.Tuning, Brain, world.Concepts);
            world.Add(Teacher);
            Overlay = MindOverlay.Create(world, Brain, Teacher, transform, overlayHeight);
            Bubble = SpeechBubble.Create(world, Overlay, Brain.Profile.Name);
            marker = ObjectMarker.Create($"{Brain.Profile.Name}'s guess", world);

            home = transform.position;
            body = GetComponent<VillagerBody>();
            body.Begin(world.Tuning.Presentation, world.Player);
            ConceptObject.Part(this, "legs", 0, 0.9f, 0.45f);
            ConceptObject.Part(this, "eyes", 1.35f, 0.55f, 0.4f);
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
            wasRefused = false;
            body.LookAt = partner = player;
            Brain.Hear(glyphId, scene);
            acting = StartCoroutine(Think());
        }

        internal void Answer(bool correct)
        {
            string glyph = Brain.Now.GlyphId;
            string guess = Brain.Now.Guess;
            bool wasConfident = Brain.Now.IsConfident;
            wasRefused |= !correct;
            Brain.Answer(correct);
            world.Story.Touch();
            if (!correct && Brain.Now.State != MindState.Confused)
                world.PlayFailure();
            if (Brain.Now.State == MindState.Guessing)
            {
                world.TellFriend("missed", this, signId: glyph, drawing: drawing);
                acting = StartCoroutine(ShowGuess());
                return;
            }
            marker.Show(null, UIKit.Gold);
            body.LookAt = partner;
            if (Brain.Now.State == MindState.Confused)
            {
                world.Help.Mistake();
                Say(guess, SpeechEvent.Confused);
                world.Guide.Ripple(transform.position, UIKit.Red);
                world.PlayFailure();
            }
            if (Brain.Now.State != MindState.Understood)
            {
                world.TellFriend("missed", this, signId: glyph, drawing: drawing);
                return;
            }
            // A confident villager already said so while walking there.
            if (!wasConfident)
                Say(guess, SpeechEvent.Understood);
            world.WordUnderstood(this, glyph, guess, drawing);
            world.Dashboard.Learned(this);
            world.Help.Success(Teacher.Player.Probability(glyph, guess), !wasRefused);
            Teacher.SawSign(glyph, guess, drawing);
            world.TellFriend("taught", this, guess, glyph, drawing);
        }

        /// <summary>The player asks to be taught. Does nothing when this villager has no word left for them.</summary>
        /// <param name="hieroglyph">The word whose real hieroglyph they show, or null to let them choose.</param>
        internal void Teach(SceneContext scene, Transform player, string hieroglyph = null)
        {
            Stop();
            body.LookAt = partner = player;
            Brain.Listen();
            if (!(hieroglyph == null ? Teacher.Begin(scene) : Teacher.BeginHieroglyph(hieroglyph)))
                return;
            // After a lesson at the bread, for example, the next one starts beside the player again.
            body.WalkTo(home, 0);
            acting = StartCoroutine(ShowSign());
        }

        /// <summary>The player clicked something that stands for a meaning.</summary>
        internal void AnswerLesson(string conceptId)
        {
            Stop();
            var asked = Teacher.Now;
            double believed = Teacher.Player.Probability(asked.Sign.Sign, asked.Concept.Id);
            Teacher.Answer(conceptId);
            world.Story.Touch();
            var lesson = Teacher.Now;
            if (lesson.State == LessonState.Correct)
                world.Help.Success(believed, asked.Try == 1);
            else
                world.Help.Mistake();
            body.LookAt = partner;
            world.TellFriend(lesson.State == LessonState.Correct ? "read" : "missed", this,
                lesson.State == LessonState.Correct ? lesson.Concept.Id : null);
            switch (lesson.State)
            {
                case LessonState.Showing:
                    acting = StartCoroutine(ShowSign());
                    break;
                case LessonState.Correct:
                    Say(lesson.Concept.Id, SpeechEvent.PlayerCorrect);
                    world.WordRead(this, lesson);
                    break;
                case LessonState.Revealed:
                    Say(lesson.Concept.Id, SpeechEvent.ShowAnswer);
                    acting = StartCoroutine(PointAt(world.FindObject(lesson.Concept.Id, transform.position)));
                    break;
            }
        }

        /// <summary>Back to the player drawing signs.</summary>
        internal void EndLesson()
        {
            Stop();
            Bubble.Hide();
            Teacher.Leave();
            body.LookAt = partner;
            Brain.Listen();
            body.WalkTo(home, 0);
        }

        /// <summary>One try: says something, and helps in the way the villager chose.</summary>
        private IEnumerator ShowSign()
        {
            var lesson = Teacher.Now;
            var style = world.Tuning.Presentation;
            Say(lesson.Concept.Id, lesson.Try == 1 ? SpeechEvent.TeachPlayer : SpeechEvent.PlayerWrong);
            var thing = world.FindObject(lesson.Concept.Id, transform.position);
            bool isAction = lesson.Concept.IsGesture;
            if (lesson.Strategy is null or TeachingStrategy.Redraw)
                world.Sound.Cue("reed_pen");
            switch (lesson.Strategy)
            {
                // The drawing itself happens on the player's pad.
                case null:
                    yield return new WaitForSeconds(style.SignSeconds);
                    break;
                case TeachingStrategy.Redraw:
                    yield return new WaitForSeconds(style.RedrawSeconds);
                    break;
                case TeachingStrategy.Point when thing && !isAction:
                    yield return PointAt(thing);
                    break;
                case TeachingStrategy.Bring when thing && !isAction:
                    body.LookAt = thing.transform;
                    yield return body.Walk(thing.transform.position, style.StopDistance);
                    yield return body.Turn();
                    Arms.Point(thing);
                    break;
                default:
                    yield return ActOut(lesson.Concept);
                    break;
            }
            acting = null;
            Teacher.WaitForAnswer();
        }

        /// <summary>Shows a word with the whole body. For "walk" the villager really walks a few steps and back.</summary>
        private IEnumerator ActOut(Concept concept)
        {
            yield return body.Turn();
            Arms.Mime(concept.Id);
            if (concept.Objects.Contains("legs"))
            {
                var from = transform.position;
                var side = Vector3.ProjectOnPlane(world.View.transform.right, Vector3.up).normalized;
                var company = body.LookAt;
                body.LookAt = null;
                yield return body.Walk(from - side * StrollLength, 0);
                yield return body.Walk(from, 0);
                body.LookAt = company;
            }
            yield return new WaitForSeconds(world.Tuning.Presentation.GestureSeconds);
        }

        private IEnumerator PointAt(ConceptObject thing)
        {
            if (!thing)
                yield break;
            if (thing.Owner)
            {
                yield return ActOut(world.Concept(world.MeaningOf(thing)));
                yield break;
            }
            body.LookAt = thing.transform;
            yield return body.Turn();
            Arms.Point(thing);
            marker.Show(thing, UIKit.Gold);
            yield return new WaitForSeconds(world.Tuning.Presentation.GestureSeconds);
        }

        internal void Say(string conceptId, SpeechEvent moment) =>
            Bubble.Say(world.Lines.Pick(Brain.Profile.Id, conceptId, moment),
                conceptId == null || moment == SpeechEvent.Confused ? null : world.Concept(conceptId));

        /// <summary>The player closed the pad. The villager goes back to their place.</summary>
        internal void Leave()
        {
            Stop();
            body.LookAt = null;
            Teacher.Leave();
            Brain.Leave();
            body.WalkTo(home, 0);
        }

        private void Stop()
        {
            if (acting != null)
                StopCoroutine(acting);
            acting = null;
            marker.Show(null, UIKit.Gold);
            body.Arms.Rest();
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
            if (meetingPlace && Vector3.Distance(meetingPlace.position, transform.position) < 5)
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
            if (thing && thing.Owner)
            {
                yield return ActOut(world.Concept(Brain.Now.Guess));
            }
            else if (thing)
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

        /// <summary>Turns to the friend, who talks with this villager.</summary>
        internal void Attend(Transform friend)
        {
            attends = true;
            Bubble.Hide();
            body.LookAt = friend;
            StartCoroutine(body.Turn());
        }

        private void WatchFriend()
        {
            var friend = Coop.IsOn && Coop.Instance.FriendTalksTo == Brain.Profile.Id ? Coop.Instance.Friend : null;
            bool isBusyHere = world.Pad.Villager == this
                || world.Spreading.IsRunning && (world.Spreading.Teacher == this || world.Spreading.Learner == this);
            if (friend && !isBusyHere)
            {
                if (!attends)
                    Attend(friend);
            }
            else if (attends)
            {
                attends = false;
                if (!isBusyHere)
                    body.LookAt = null;
            }
        }

        /// <summary>The way the villager looks.</summary>
        internal Vector3 Facing => body.Facing;

        private void Update()
        {
            if (Coop.IsOn || attends)
                WatchFriend();
            body.IsPuzzled = Brain.Now.State == MindState.Confused || !Brain.Now.IsConfident
                && Brain.Now.State is MindState.Guessing or MindState.AwaitingConfirm;
        }
    }
}
