using System;
using System.Collections.Generic;
using System.Linq;
using EgyptianVillage;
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
    /// something through that sheet points at it.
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
        private DrawPadController pad;
        private IStrokeSource source;
        private ObjectMarker pointer;
        private TMP_Text heading;
        private TMP_Text status;
        private Button speak;
        private Button clear;
        private Button yes;
        private Button no;
        private VillagerMind villager;
        private VillageInteractionUI player;

        public bool IsOpen => villager;
        public IStrokeSource Source => source;
        public string Status => status.text;
        internal Canvas Canvas => canvas;
        internal RectTransform Paper { get; private set; }
        internal Button SpeakButton => speak;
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
            if (villager)
                Close();
            world.Spreading.Cancel();
            villager = mind;
            player = from;
            villager.Brain.Changed += Follow;
            if (player.TryGetComponent<NavMeshAgent>(out var agent) && agent.isOnNavMesh)
                agent.ResetPath();
            // Hides the name labels, which would cover the villager. They come back when it is enabled again.
            player.enabled = false;

            SetVisible(true);
            source.Clear();
            heading.text = $"Speak to {mind.Brain.Profile.Name}";
            mind.Listen(player.transform);
        }

        public void Close()
        {
            if (!villager)
                return;
            var mind = villager;
            villager = null;
            mind.Brain.Changed -= Follow;
            mind.Leave();
            pointer.Show(null, UIKit.Teal);
            source.Clear();
            SetVisible(false);
            if (player)
                player.enabled = true;
        }

        /// <summary>Shows the drawing to the villager. An unknown drawing becomes a new sign.</summary>
        public void Speak()
        {
            if (!villager || !speak.interactable)
                return;
            // The pad reuses its lists, so keep a copy.
            var drawing = source.Strokes.Select(stroke => (IReadOnlyList<Point>)stroke.ToList()).ToList();
            var sign = world.Recognizer.Identify(drawing);
            if (sign.Level == RecognitionLevel.NoInk)
                return;
            var scene = world.LookAround(player.transform.position, villager.transform.position, pointer.Target);
            villager.Hear(sign.GlyphId, scene, drawing, player.transform);
        }

        private void Update()
        {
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

        private void Follow(MindSnapshot now)
        {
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

        private void RefreshButtons() =>
            speak.interactable = clear.interactable = !source.Locked && source.Strokes.Count > 0;

        private void PointAt(Vector2 screen)
        {
            if (!villager || source.Locked)
                return;
            var ray = world.View.ScreenPointToRay(screen);
            var thing = ConceptObject.All
                .Select(item => (item, gap: Vector3.Cross(ray.direction, item.Middle - ray.origin).magnitude))
                .Where(found => found.gap <= world.Tuning.Presentation.PointRadius)
                .OrderBy(found => found.gap).Select(found => found.item).FirstOrDefault();
            pointer.Show(thing == pointer.Target ? null : thing, UIKit.Teal);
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
            canvas = UIKit.Canvas("Speak Pad UI", transform, SortingOrder, clickable: true);
            var sheet = UIKit.Stretch(UIKit.Rect("Click catcher", canvas.transform));
            UIKit.Fill(sheet, Color.clear, blocksClicks: true);
            sheet.gameObject.AddComponent<ClickCatcher>().Clicked += PointAt;

            var panel = UIKit.Box("Panel", canvas.transform, 40, 0, PanelWidth, PanelHeight);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0, 0.5f);
            // A little below the middle, so it does not touch Rana's day panel.
            panel.anchoredPosition += Vector2.down * 14;
            UIKit.Fill(panel, UIKit.Paper, blocksClicks: true);

            float width = PanelWidth - 2 * Margin;
            heading = UIKit.Text(UIKit.Box("Heading", panel, Margin, 634, width - 60, 50), 32, UIKit.Ink,
                TextAlignmentOptions.MidlineLeft);
            heading.fontStyle = FontStyles.Bold;
            Button(panel, "X", PanelWidth - Margin - 44, 638, 44, 44, UIKit.Ink, Close);

            var edge = UIKit.Box("Paper edge", panel, Margin, 224, width, PaperHeight);
            UIKit.Fill(edge, UIKit.Ink, blocksClicks: true);
            Paper = UIKit.Stretch(UIKit.Rect("Drawing paper", edge), 3);

            status = UIKit.Text(UIKit.Box("Status", panel, Margin, 148, width, 70), 22, UIKit.Ink,
                TextAlignmentOptions.MidlineLeft);
            speak = Button(panel, "Speak", Margin, 88, 300, 52, UIKit.Teal, Speak);
            clear = Button(panel, "Clear", Margin + 310, 88, 150, 52, UIKit.Grey, () => source.Clear());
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
            source.Changed += RefreshButtons;
        }

        private static Button Button(Transform parent, string caption, float x, float y, float width, float height,
            Color color, Action clicked)
        {
            var button = UIKit.Button(UIKit.Box(caption.Length == 0 ? "Answer" : caption, parent, x, y, width, height),
                caption, color);
            button.onClick.AddListener(() => clicked());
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
