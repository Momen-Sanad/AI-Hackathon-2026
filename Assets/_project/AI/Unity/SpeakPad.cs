using System;
using System.Collections.Generic;
using System.Linq;
using EgyptianVillage;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Where the player draws a sign for a villager and answers their guess. An invisible sheet behind it catches
    /// every click, so the village's own "is the pointer over UI" check stops walking and camera moves. Clicking
    /// something through that sheet points at it. The same pad shows the villager's sign when they teach the player,
    /// and then a click on something is the player's answer.
    /// </summary>
    public sealed class SpeakPad : MonoBehaviour
    {
        private const float PanelWidth = 520;
        private const float PanelHeight = 700;
        private const float Margin = 30;
        private const float PaperHeight = 400;
        private const int SortingOrder = 20;

        private AIWorld world;
        private Canvas canvas;
        private RectTransform panel;
        private CanvasGroup panelFade;
        private Tween panelTween;
        private readonly Vector3[] corners = new Vector3[4];
        private DrawPadController pad;
        private IStrokeSource source;
        private ObjectMarker pointer;
        private SignCard card;
        private LessonCamera lessonCamera;
        private TMP_Text heading;
        private TMP_Text status;
        private Button speak;
        private Button clear;
        private Button teach;
        private Button yes;
        private Button no;
        private Button close;
        private RectTransform paperEdge;
        private VillagerMind villager;
        private VillageInteractionUI player;

        public bool IsOpen => villager;
        /// <summary>The villager the player talks to, or null.</summary>
        internal VillagerMind Villager => villager;
        /// <summary>True while the villager teaches the player.</summary>
        internal bool InLesson => villager && villager.Teacher.Now.State != LessonState.Idle;
        public IStrokeSource Source => source;
        public string Status => status.text;
        internal Canvas Canvas => canvas;
        internal ConceptObject PointedAt => pointer.Target;
        internal RectTransform Paper { get; private set; }
        internal SignCard Card => card;
        internal Button SpeakButton => speak;
        internal Button TeachButton => teach;
        internal Button YesButton => yes;
        internal Button NoButton => no;

        internal static SpeakPad Create(AIWorld world, bool useDictionarySketch)
        {
            var speakPad = new GameObject("Speak Pad").AddComponent<SpeakPad>();
            speakPad.transform.SetParent(world.transform, false);
            speakPad.world = world;
            speakPad.Build(useDictionarySketch);
            return speakPad;
        }

        public void Open(VillagerMind mind, VillageInteractionUI from)
        {
            // One player for each villager.
            if (IsTaken(mind))
            {
                SayTaken(mind);
                return;
            }
            if (villager)
                Close();
            DictionaryController.CloseOpen();
            world.Scroll.Close();
            world.Spreading.Cancel();
            world.Village.ReleaseFrame();
            villager = mind;
            player = from;
            if (Coop.IsOn)
                Coop.Instance.Talk(mind.Brain.Profile.Id, true);
            villager.Brain.Changed += Follow;
            villager.Teacher.Changed += Follow;
            if (player.TryGetComponent<NavMeshAgent>(out var agent) && agent.isOnNavMesh)
                agent.ResetPath();
            // Hides the name labels, which would cover the villager. They come back when it is enabled again.
            player.enabled = false;

            SetVisible(true);
            panelTween?.Kill();
            panelFade.alpha = 0;
            panelTween = DOTween.To(() => panelFade.alpha, value => panelFade.alpha = value, 1, 0.2f)
                .SetUpdate(true).SetLink(gameObject);
            world.PlayOpen();
            source.Clear();
            heading.text = $"Speak to {mind.Brain.Profile.Name}";
            // They still show the last lesson when the pad was closed in the middle of it.
            Caption(speak, "Speak");
            Caption(teach, "Teach me");
            lessonCamera.Frame(world.View, mind.transform.position, FreeFrom + 0.03f);
            mind.Listen(player.transform);
        }

        public void Close()
        {
            if (!villager)
                return;
            var mind = villager;
            world.PlayClose();
            villager = null;
            mind.Brain.Changed -= Follow;
            mind.Teacher.Changed -= Follow;
            mind.Leave();
            if (Coop.IsOn)
                Coop.Instance.Talk(mind.Brain.Profile.Id, false);
            pointer.Show(null, UIKit.Teal);
            card.Hide();
            lessonCamera.Release();
            source.Clear();
            panelTween?.Kill();
            panelFade.alpha = 1;
            SetVisible(false);
            if (player)
                player.enabled = true;
        }

        /// <summary>Shows the drawing to the villager. An unknown drawing becomes a new sign.</summary>
        public void Speak()
        {
            if (!villager || !speak.interactable || InLesson)
                return;
            // The pad reuses its lists, so keep a copy.
            Speak(source.Strokes.Select(stroke => (IReadOnlyList<Point>)stroke.ToList()).ToList());
        }

        /// <summary>For the build's check of itself, which has no mouse: points at a thing and shows a drawing.</summary>
        internal void Speak(ConceptObject thing, IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            pointer.Show(thing, UIKit.Teal);
            Speak(drawing);
        }

        private void Speak(IReadOnlyList<IReadOnlyList<Point>> drawing)
        {
            world.OwnSignIds();
            var sign = world.Recognizer.Identify(drawing);
            if (sign.Level == RecognitionLevel.NoInk)
                return;
            world.Dashboard.Saw(drawing, sign);
            villager.Hear(sign.GlyphId, LookAround(), drawing, player.transform);
            status.text = sign.Level == RecognitionLevel.NewGlyph ? "New sign. Investigating its meaning..."
                : sign.Level == RecognitionLevel.Unsure ? "Similar sign. Checking its meaning..."
                : "Drawing recognized. Interpreting its meaning...";
        }

        /// <summary>Asks the villager for a lesson. Something the player points at comes first.</summary>
        public void Teach()
        {
            if (!villager || !teach.interactable)
                return;
            var scene = LookAround();
            source.Clear();
            pointer.Show(null, UIKit.Teal);
            villager.Teach(scene, player.transform);
        }

        /// <summary>The villager begins a lesson about this thing without being asked.</summary>
        internal void TeachAbout(ConceptObject thing)
        {
            if (!villager || !teach.interactable)
                return;
            pointer.Show(thing, UIKit.Teal);
            Teach();
        }

        /// <summary>The villager shows the real hieroglyph of this word without being asked. Does nothing while they are busy.</summary>
        internal void TeachHieroglyph(string word)
        {
            if (!villager || (InLesson ? villager.Teacher.Now.State is not (LessonState.Correct or LessonState.Revealed) : source.Locked))
                return;
            source.Clear();
            pointer.Show(null, UIKit.Teal);
            villager.Teach(LookAround(), player.transform, word);
        }

        private SceneContext LookAround() =>
            world.LookAround(player.transform.position, villager.transform.position, pointer.Target);

        private void SpeakOrDraw()
        {
            if (InLesson)
                villager.EndLesson();
            else
                Speak();
        }

        internal void FrameMeeting(Vector3 teacher, Vector3 learner) => lessonCamera.FrameMeeting(world.View, teacher, learner);
        internal void FramePlaces(IEnumerable<Vector3> places)
        {
            lessonCamera.Top = world.Story.IsRunning ? 0.74f : 0.86f;
            lessonCamera.FramePeople(world.View, places);
            lessonCamera.Top = 0.86f;
        }
        internal System.Collections.IEnumerator CloseIn(Vector3 place, float size, float seconds) => lessonCamera.CloseIn(place, size, seconds);
        internal void ReleaseMeetingFrame() => lessonCamera.Release();

        private void OnDestroy() => panelTween?.Kill();

        private static bool IsTaken(VillagerMind mind) =>
            Coop.IsOn && (Coop.Instance.FriendTalksTo == mind.Brain.Profile.Id
                || Coop.IsGuest && Coop.Instance.JustTalkedWith(mind.Brain.Profile.Id));

        private static void SayTaken(VillagerMind mind)
        {
            string name = mind.Brain.Profile.Name;
            Coop.Instance.Say(CoopHud.Line("{name} is talking with {villager}", "{name} بيتكلم مع {villager}", Coop.Instance.FriendName)
                .With(("villager", new StoryText(name, name))));
        }

        private void Update()
        {
            // Both opened the pad at the same moment: the host stays.
            if (villager && Coop.IsGuest && IsTaken(villager))
            {
                SayTaken(villager);
                Close();
            }
            if (!villager || Keyboard.current is not { } keys)
                return;
            if (keys.escapeKey.wasPressedThisFrame)
                Close();
            else if (keys.enterKey.wasPressedThisFrame)
                Speak();
        }

        private void Answer(bool correct)
        {
            if (villager && villager.Brain.Now.State == MindState.AwaitingConfirm)
                villager.Answer(correct);
        }

        /// <summary>Shows one moment of the villager's lesson for the player.</summary>
        private void Follow(LessonSnapshot now)
        {
            Caption(speak, InLesson ? "Draw" : "Speak");
            Caption(teach, now.State is LessonState.Correct or LessonState.Revealed ? "Next word" : "Teach me");
            if (!InLesson)
            {
                card.Hide();
                Follow(villager.Brain.Now);
                return;
            }

            string who = villager.Brain.Profile.Name;
            string word = $"<b>{now.Concept.English}</b>";
            var style = world.Tuning.Presentation;
            bool isOwnSign = now.Sign.Sign != now.Concept.HieroglyphId;
            switch (now.State)
            {
                case LessonState.Showing:
                    if (now.Try == 1)
                        lessonCamera.Frame(world.View, villager.transform.position, FreeFrom + 0.03f);
                    bool again = now.Strategy == TeachingStrategy.Redraw;
                    if (now.Try == 1 || again)
                        card.Show(now.Sign.Drawing, again ? style.RedrawSize : style.SignSize,
                            again ? style.RedrawSeconds : style.SignSeconds, isOwnSign ? "your own sign" : "");
                    status.text = now.Strategy switch
                    {
                        null => isOwnSign ? $"{who} uses your own sign..." : $"{who} draws a sign for you...",
                        TeachingStrategy.Redraw => $"Not that one. {who} draws it again,\nbigger and slower...",
                        TeachingStrategy.Point => $"Not that one. {who} points at it...",
                        TeachingStrategy.Mime => $"Not that one. {who} acts it out...",
                        _ => $"Not that one. {who} goes there..."
                    };
                    break;
                case LessonState.AwaitingAnswer:
                    pointer.Show(null, UIKit.Teal);
                    status.text = now.Strategy switch
                    {
                        null => "What does this sign mean?",
                        TeachingStrategy.Redraw => "Look at the sign again.",
                        TeachingStrategy.Point => $"{who} points at it.",
                        TeachingStrategy.Mime => $"{who} acts it out.",
                        _ => $"{who} went there."
                    } + $"\nClick the thing it means. Try {now.Try} of {world.Tuning.Teaching.MaxTries}.";
                    break;
                case LessonState.Correct or LessonState.Revealed:
                    // Even after a lesson with the player's own sign, this is the one to remember.
                    card.ShowWord(now.Concept, world.OwnSignFor(now.Concept.Id), style.SignSize);
                    bool isForStone = world.Story.IsReadingSigns;
                    status.text = now.State == LessonState.Correct
                        ? $"Right, it means {word}!\nThe hieroglyph is in your dictionary."
                        : $"It means {word}.\n" + (isForStone ? "Your own sign goes on your stone instead." : $"{who} will ask you again another time.");
                    break;
            }
            source.Locked = true;
            yes.interactable = no.interactable = false;
            RefreshButtons();
        }

        /// <summary>Where the pad ends, as a share of the screen's height, on an upright screen. Else and while closed 0.</summary>
        internal float FreeAbove => villager && Portrait.IsOn ? Portrait.PadTop / Portrait.Room.y : 0;

        /// <summary>Where the pad ends, as a share of the screen's width. 0 while it is closed and on an upright screen.</summary>
        internal float FreeFrom
        {
            get
            {
                if (!villager || Portrait.IsOn)
                    return 0;
                panel.GetWorldCorners(corners);
                return corners[2].x / canvas.pixelRect.width;
            }
        }

        private static void Caption(Button button, string text) => button.GetComponentInChildren<TMP_Text>().text = text;

        private void Follow(MindSnapshot now)
        {
            // She goes on listening while she teaches.
            if (InLesson)
                return;
            string who = villager.Brain.Profile.Name;
            string guess = now.Guess == null ? "" : $"<b>{world.Concept(now.Guess).English}</b>";
            status.text = now.State switch
            {
                MindState.Listening => "Draw a sign, then press Speak.\nClick something around you to point at it.",
                MindState.Thinking => $"{who} is thinking...",
                MindState.Guessing or MindState.AwaitingConfirm => now.IsConfident
                    ? $"{who} knows this one: {guess}.\nIs that right?"
                    : $"{who} asks: {guess}?\nIs that what you mean?",
                MindState.Understood => $"{who} understood: {guess}.\nIt is in your dictionary. Draw another sign.",
                MindState.Confused => $"{who} is confused.\nPoint at something and draw the sign again.",
                _ => ""
            };

            bool drawing = now.State is MindState.Listening or MindState.Understood or MindState.Confused;
            if (now.State is MindState.Understood or MindState.Confused)
            {
                source.Clear();
                pointer.Show(null, UIKit.Teal);
            }
            source.Locked = !drawing;
            yes.interactable = no.interactable = now.State == MindState.AwaitingConfirm;
            RefreshButtons();
        }

        private void RefreshButtons()
        {
            bool hasInk = !source.Locked && source.Strokes.Count > 0;
            speak.interactable = hasInk || InLesson;
            clear.interactable = hasInk;
            if (!villager)
                return;
            bool hasLesson = villager.Teacher.HasLesson;
            teach.gameObject.SetActive(hasLesson || InLesson);
            teach.interactable = hasLesson && (InLesson
                ? villager.Teacher.Now.State is LessonState.Correct or LessonState.Revealed : !source.Locked);
        }

        private void PointAt(Vector2 screen)
        {
            if (!villager)
                return;
            if (InLesson)
            {
                if (villager.Teacher.Now.State != LessonState.AwaitingAnswer || ThingAt(screen) is not { } answer
                    || world.MeaningOf(answer) is not { } meaning)
                    return;
                pointer.Show(answer, meaning == villager.Teacher.Now.Concept.Id ? UIKit.Teal : UIKit.Red);
                villager.AnswerLesson(meaning);
                return;
            }
            if (source.Locked)
                return;
            var thing = ThingAt(screen);
            pointer.Show(thing == pointer.Target ? null : thing, UIKit.Teal);
        }

        /// <summary>The thing the player clicked, or null.</summary>
        private ConceptObject ThingAt(Vector2 screen)
        {
            var ray = world.View.ScreenPointToRay(screen);
            // A finger needs 32 of the pixels of a phone that is 390 wide, however small the thing is on it.
            float least = Portrait.IsOn
                ? Portrait.ShortSide * 32 / 390 * 2 * world.View.orthographicSize / world.View.pixelHeight : 0;
            // Measured in the thing's own size, so a small door wins over the big house it belongs to.
            return ConceptObject.All.Where(item => !item.Owner || item.Owner == villager)
                .Select(item => (item, gap: Vector3.Cross(ray.direction, item.Middle - ray.origin).magnitude
                    / Mathf.Max(item.ClickRadius, least)))
                .Where(found => found.gap <= 1)
                .OrderBy(found => found.gap).Select(found => found.item).FirstOrDefault();
        }

        private void SetVisible(bool visible)
        {
            if (!pad)
                canvas.gameObject.SetActive(visible);
            else if (visible)
                pad.OpenDrawPanel();
            else
                pad.CloseDrawPanel();
        }

        private void Build(bool useDictionarySketch)
        {
            pointer = ObjectMarker.Create("What the player points at", world);
            lessonCamera = LessonCamera.Create(transform);
            canvas = UIKit.Canvas("Speak Pad UI", transform, SortingOrder, clickable: true);
            var sheet = UIKit.Stretch(UIKit.Rect("Click catcher", canvas.transform));
            UIKit.Fill(sheet, Color.clear, blocksClicks: true);
            sheet.gameObject.AddComponent<ClickCatcher>().Clicked += PointAt;

            panel = UIKit.Box("Panel", canvas.transform, 40, 0, PanelWidth, PanelHeight);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0, 0.5f);
            // A little below the middle, so it does not touch Rana's day panel.
            panel.anchoredPosition += Vector2.down * 14;
            if (Application.isMobilePlatform)
            {
                // The bar is taller there, so the pad stands on it.
                panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.zero;
                panel.anchoredPosition = new Vector2(40, BottomBar.Height + 4);
            }
            UIKit.Fill(panel, UIKit.Paper, blocksClicks: true);
            panelFade = panel.gameObject.AddComponent<CanvasGroup>();

            float width = PanelWidth - 2 * Margin;
            heading = UIKit.Text(UIKit.Box("Heading", panel, Margin, 634, width - 60, 50), 32, UIKit.Ink,
                TextAlignmentOptions.MidlineLeft);
            heading.fontStyle = FontStyles.Bold;
            close = Button(panel, "X", PanelWidth - Margin - 44, 638, 44, 44, UIKit.Ink, Close);

            var edge = paperEdge = UIKit.Box("Paper edge", panel, Margin, 224, width, PaperHeight);
            UIKit.Fill(edge, UIKit.Ink, blocksClicks: true);
            Paper = UIKit.Stretch(UIKit.Rect("Drawing paper", edge), 3);

            status = UIKit.Text(UIKit.Box("Status", panel, Margin, 148, width, 70), 22, UIKit.Ink,
                TextAlignmentOptions.MidlineLeft);
            speak = Button(panel, "Speak", Margin, 88, 165, 52, UIKit.Teal, SpeakOrDraw);
            clear = Button(panel, "Clear", Margin + 175, 88, 110, 52, UIKit.Grey, () => source.Clear());
            teach = Button(panel, "Teach me", Margin + 295, 88, 165, 52, UIKit.TeachBlue, Teach);
            yes = Button(panel, "", Margin, 24, 225, 52, UIKit.Teal, () => Answer(true));
            no = Button(panel, "", Margin + 235, 24, 225, 52, UIKit.Red, () => Answer(false));
            // The project's font has no tick or cross, so they are drawn.
            Mark(yes, new[] { new Point(15, 50), new Point(40, 22), new Point(88, 80) });
            Mark(no, new[] { new Point(20, 20), new Point(80, 80) }, new[] { new Point(20, 80), new Point(80, 20) });

            if (useDictionarySketch)
            {
                Paper.gameObject.AddComponent<RawImage>();
                Paper.gameObject.AddComponent<DictionarySketch>();
                source = Paper.gameObject.AddComponent<StrokeRecorder>();
                canvas.gameObject.SetActive(false);
            }
            else
            {
                UIKit.Fill(Paper, Color.white);
                // Rana's pad also inks outside the paper. The mask hides that.
                Paper.gameObject.AddComponent<RectMask2D>();
                var holder = new GameObject("Draw Pad");
                holder.SetActive(false);
                holder.transform.SetParent(transform, false);
                pad = holder.AddComponent<DrawPadController>();
                pad.drawPanel = canvas.gameObject;
                pad.drawingArea = Paper;
                // Every click on screen uses up a stroke in her pad, so allow more than the usual six.
                pad.maxStrokes = 20;
                source = holder.AddComponent<DrawPadStrokeSource>();
                holder.SetActive(true);
            }
            card = SignCard.Create(edge);
            source.Changed += RefreshButtons;
            // After the card is built, so that it is remembered as it is on a wide screen.
            Portrait.Layout(this, Arrange);
            lessonCamera.Watch();
        }

        /// <summary>An upright phone has the pad at the bottom: the paper at the left, the buttons at the right.</summary>
        private void Arrange()
        {
            const float edge = Portrait.Edge, tall = 76, step = tall + 8, column = 384, wide = 232, half = (wide - 8) / 2;
            var paperWas = paperEdge.sizeDelta;
            Portrait.Place(panel, (Portrait.Room.x - Portrait.PadWidth) / 2, Portrait.RowHeight + 4,
                Portrait.PadWidth, Portrait.PadHeight);
            Portrait.Place(heading.rectTransform, edge, 408, Portrait.PadWidth - 3 * edge - tall, tall);
            Place(close, Portrait.PadWidth - edge - tall, 408, tall);
            Portrait.Place(paperEdge, edge, 78, 368, 328);
            Portrait.Place(status.rectTransform, edge, 4, Portrait.PadWidth - 2 * edge, 72);
            Place(speak, column, 78 + 3 * step, wide);
            Place(clear, column, 78 + 2 * step, wide);
            Place(teach, column, 78 + step, wide);
            Place(yes, column, 78, half);
            Place(no, column + half + 8, 78, half);
            // The bar was as high as an upright one when the game began upright.
            if (!Portrait.IsOn && Application.isMobilePlatform)
                panel.anchoredPosition = new Vector2(40, BottomBar.Height + 4);
            card.Arrange(paperEdge.sizeDelta - Vector2.one * 6);
            // The strokes are kept in the paper's own units.
            if (paperEdge.sizeDelta != paperWas)
                source.Clear();

            static void Place(Button button, float x, float y, float width) =>
                Portrait.Place((RectTransform)button.transform, x, y, width, tall);
        }

        private static Button Button(Transform parent, string caption, float x, float y, float width, float height,
            Color color, Action clicked)
        {
            var button = UIKit.Button(UIKit.Box(caption.Length == 0 ? "Answer" : caption, parent, x, y, width, height),
                caption, color);
            button.onClick.AddListener(() => { AIWorld.Instance.PlayClick(); clicked(); });
            return button;
        }

        private static void Mark(Button button, params Point[][] lines)
        {
            var mark = UIKit.Stretch(UIKit.Rect("Mark", button.transform), 8).gameObject
                .AddComponent<HieroglyphRenderer>();
            mark.color = UIKit.Paper;
            mark.raycastTarget = false;
            mark.Show(lines, 6);
        }

        private sealed class ClickCatcher : MonoBehaviour, IPointerClickHandler
        {
            public event Action<Vector2> Clicked;

            public void OnPointerClick(PointerEventData data)
            {
                if (data.button == PointerEventData.InputButton.Left)
                    Clicked?.Invoke(data.position);
            }
        }
    }
}
