using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Every choice that has a key, as a button in one row along the bottom of the screen. A button calls the same method
    /// as its key. The bar rests on the title, the film, the cards, the papyrus and the stone.
    /// </summary>
    [DefaultExecutionOrder(200)]
    internal sealed class BottomBar : MonoBehaviour
    {
        internal enum Mode { Hidden, Story, Official, Pad, Free, Stay }

        /// <summary>
        /// In the units of the canvas, which is 900 high. That is 72 pixels on a screen of 1080. On a phone it is higher, for a thumb.
        /// </summary>
        internal static float Height => Portrait.IsOn ? Portrait.RowHeight : WideHeight;
        /// <summary>The height outside of portrait. What is built once is built with it, so that portrait can be undone.</summary>
        internal static float WideHeight => Application.isMobilePlatform ? 80 : 60;
        private const float Gap = 4;
        private static readonly Color Back = new(0.07f, 0.045f, 0.03f, 0.86f);
        private static readonly Color Rest = new(0.22f, 0.15f, 0.10f, 0.95f);

        /// <summary>One button.</summary>
        internal sealed class Choice
        {
            public string Id;
            public Button Button;
            public float Width;
            public Func<bool> IsActive, IsReady;
            public TwoLanguages Caption;
            public HieroglyphRenderer Icon;
            public TMP_Text Key;
            /// <summary>A light line on top of a button that is on. The colour alone would not tell everybody.</summary>
            public GameObject OnLine;
            public StoryText Tip;
            public Color Colour = UIKit.Teal;
            public bool IsGold;
        }

        private AIWorld world;
        private Canvas canvas;
        private RectTransform row, second, tip, ask, levels;
        private TwoLanguages tipText, askText;
        private readonly List<Choice> items = new();
        private Mode mode = Mode.Hidden;
        private bool hasMore, hasAsked;
        private string shown = "";
        private Action agreed;
        private EgyptianVillage.VillageCameraControls cameraControls;
        private DayTimeHudController clock;
        private (RectTransform box, Vector2 home) meters;
        private Vector3 metersScale;
        private (RectTransform box, Vector2 position, Vector3 scale) day, book;
        private bool isUpright;
        private int rows = 1, moreRows;
        // The buttons as they were before the phone was turned upright.
        private readonly List<(Choice item, Vector2 position, Vector2 size, Vector2 captionSize, float captionWidth)> wide = new();
        private static readonly Color KeyColour = new(0.80f, 0.72f, 0.60f, 1);

        internal Mode Now => mode;
        internal bool IsVisible => canvas.gameObject.activeSelf;
        /// <summary>The upper edge of the bar, for everything that stands above it.</summary>
        internal float Top => !IsVisible ? 0 : Portrait.IsOn ? rows * Height + (rows - 1) * 2 : hasMore && mode == Mode.Free ? 2 * Height + 2 : Height;
        /// <summary>
        /// Portrait: the lowest free place over the bar, from the bottom. The journal or its question is right over the bar,
        /// the meters over that, and then what is said or asked in the village.
        /// </summary>
        internal float Dock => MetersFloor + (ShowsMeters && meters.box ? meters.box.sizeDelta.y * MetersSmall + 4 : 0);
        // There is no story screen after "Play freely" from the title.
        private float MetersFloor => Top + 8 + (world.Story.Screen ? world.Story.Screen.DockHeight : 0);
        private const float MetersSmall = 0.8f;
        /// <summary>Portrait: the upper edge of everything that stands in the dock now, from the bottom.</summary>
        internal float DockEnd => Dock + (world.Guide ? world.Guide.StepHeight : 0) + (world.Story.Quests ? world.Story.Quests.TalkHeight : 0)
            + (world.Residents ? world.Residents.DockHeight : 0);
        /// <summary>Portrait: how far down from the top the quests on the left and the side quest on the right reach.</summary>
        internal float ListsEnd => Portrait.ListTop + Mathf.Max(ListHeading, world.Story.Quests ? world.Story.Quests.Height : 0,
            world.Sides ? world.Sides.PanelHeight : 0);
        /// <summary>Portrait: the height of a closed list.</summary>
        internal const float ListHeading = 76;
        /// <summary>
        /// Portrait: how high the player's shoulders are on the screen, from 0 to 1. The camera follows them. The bar and the lists leave a free part whose
        /// middle is not the middle of the screen. What opens for a moment does not count, or the picture would jump.
        /// </summary>
        internal float PlayerHeight
        {
            get
            {
                if (!Portrait.IsOn || !IsVisible)
                    return 0.5f;
                float tall = Portrait.Room.y, low = Top - moreRows * (Height + 2) + 8;
                if (mode is Mode.Free or Mode.Stay && meters.box)
                    low += meters.box.sizeDelta.y * MetersSmall + 4;
                if (mode == Mode.Free)
                    low += StartGuide.StepRoom;
                // The shoulders are this much higher than the middle of the body, which goes to the middle of the free part.
                const float shoulders = 0.025f;
                return Mathf.Clamp((low + tall - Portrait.ListTop - ListHeading) / 2 / tall + shoulders, 0.35f, 0.6f);
            }
        }
        /// <summary>Portrait has no room for the meters all the time. In the story they come with the journal.</summary>
        internal bool ShowsMeters => !world.Pad.IsOpen && !(world.Story.Screen && world.Story.Screen.Asked != null) && mode switch
        {
            Mode.Story => world.Story.Screen.IsJournalVisible,
            Mode.Free or Mode.Stay => !(world.Residents && world.Residents.IsCardVisible),
            _ => false
        };
        internal Button YesButton { get; private set; }
        internal Button NoButton { get; private set; }
        internal Button SizeButton { get; private set; }
        internal bool IsAsking => ask.gameObject.activeSelf;
        internal bool IsTipVisible => tip.gameObject.activeSelf;
        internal IEnumerable<Choice> Shown => items.Where(item => item.Button.gameObject.activeInHierarchy);
        internal Choice this[string id] => items.First(item => item.Id == id);

        public static BottomBar Create(AIWorld world)
        {
            var bar = new GameObject("Bottom bar").AddComponent<BottomBar>();
            bar.transform.SetParent(world.transform, false);
            bar.world = world;
            bar.Build();
            return bar;
        }

        private void Build()
        {
            // Above the official, and below the title, the stone, the sources and the page of the AI.
            canvas = UIKit.Canvas("Bar", transform, 67, true);
            row = Row("Row", 0);
            second = Row("More", WideHeight + 2);
            Add("journal", null, 150, Book, () => world.Story.Screen.ToggleJournal(), () => world.Story.Screen.IsJournalOpen);
            Add("sources", null, 176, Papyrus, () => world.Story.ShowSources());
            Add("mind", "F9", 150, Head, () => Commands.Mind(world), () => world.Dashboard.IsOpen);
            Add("day", null, 330, Sun, () => world.Story.LetDayPass()).IsGold = true;
            Add("map", "Tab", 130, Map, () => world.Maps.Toggle());
            Add("difficulty", null, 160, Balance, ToggleLevels, () => levels.gameObject.activeSelf);
            Add("sound", "M", 140, Speaker, () => Commands.Sound(world), () => !world.Sound.IsMuted);
            Add("menu", null, 130, Lines, () =>
            {
                // On the website the page has the menu, and nothing is lost.
                if (ThothHost.CanLeave)
                    Ask("menu", "barLeaveAsk", ThothHost.Leave);
                else
                    Ask("menu", "barMenuAsk", () => StoryMode.Open(StoryMode.Opening.Title));
            });
            Add("next", "Ctrl >", 160, Forward, NextChapter);

            Add("share", "F5", 0, Share, () => Commands.Share(world), null, () => world.CanShareWord && !world.Spreading.IsRunning);
            Add("nextDay", "F11", 0, Sun, () => Commands.NextDay(world));
            Add("late", "L", 0, Bowl, () => Commands.LateWages(world), () => world.Village.RationsLate);
            Add("strike", "F12", 0, Hand, () => Commands.Strike(world));
            Add("place", "F10", 0, House, () => Commands.PlaceDemo(world), () => world.Experience.IsInLibrary);
            Add("learned", null, 0, Brain, () => world.Village.LearnedDecide = !world.Village.LearnedDecide, () => world.Village.LearnedDecide);
            Add("restart", null, 0, Round, () => SceneManager.LoadScene(SceneManager.GetActiveScene().name));
            Add("more", null, 0, Dots, () => hasMore = !hasMore, () => hasMore);

            Add("minds", "F1", 0, Head, () => Commands.Minds(world), () => world.ShowMinds, null, second);
            Add("forget", "F2", 0, Cross, () => Ask("forget", "barForgetAsk", world.ForgetEverything), null, null, second);
            Add("print", "F3", 0, Papyrus, () => Commands.Print(world), null, null, second);
            Add("curve", "F4", 0, Curve, Commands.Curve, null, () => !Commands.IsExporting, second);
            Add("player", "F6", 0, Person, () => Commands.PlayerModel(world), () => world.ShowPlayerModels, null, second);
            Add("time", "T", 0, Sun, () => clock?.AdvanceTime(0.1f), null, () => clock, second);
            Add("left", null, 0, Round, () => cameraControls?.RotateBy(-18), null, () => cameraControls, second);
            Add("right", null, 0, Round.Select(Mirrored).ToArray(), () => cameraControls?.RotateBy(18), null, () => cameraControls, second);
            Add("nearer", null, 0, Plus, () => cameraControls?.ZoomBy(1), null, () => cameraControls, second);
            Add("farther", null, 0, Minus, () => cameraControls?.ZoomBy(-1), null, () => cameraControls, second);
            Add("up", null, 0, Up, () => cameraControls?.TiltBy(8), null, () => cameraControls, second);
            Add("down", null, 0, Down, () => cameraControls?.TiltBy(-8), null, () => cameraControls, second);

            tip = UIKit.Box("Tip", canvas.transform, 0, 0, 560, 58);
            UIKit.Fill(tip, new Color(0.05f, 0.03f, 0.02f, 0.96f));
            tipText = TwoLanguages.Create(UIKit.Box("Text", tip, 12, 3, 536, 52), 19, UIKit.Paper);
            tip.gameObject.SetActive(false);

            ask = UIKit.Box("Ask", canvas.transform, 0, 0, 430, 128);
            UIKit.Fill(ask, new Color(0.05f, 0.03f, 0.02f, 0.97f), true);
            askText = TwoLanguages.Create(UIKit.Box("Text", ask, 12, 64, 406, 58), 22, UIKit.Gold);
            YesButton = StoryUI.Button("Yes", ask, 12, 8, 198, 50, world.StoryTexts.Text("yes"), UIKit.Teal, () => Answer(true), 19);
            NoButton = StoryUI.Button("No", ask, 220, 8, 198, 50, world.StoryTexts.Text("no"), UIKit.Ink, () => Answer(false), 19);
            ask.gameObject.SetActive(false);

            bool hasSizes = world.Tuning.Features.TextSize;
            levels = UIKit.Box("Levels", canvas.transform, 0, 0, 600, hasSizes ? 178 : 122);
            UIKit.Fill(levels, new Color(0.05f, 0.03f, 0.02f, 0.97f), true);
            Levels = DifficultyPicker.Create(world, UIKit.Box("Choice", levels, 10, 8, 580, 106), 20, () => levels.gameObject.SetActive(false));
            if (hasSizes)
                SizeButton = StoryUI.SizeButton(levels, 10, 122, 580, 48, world.StoryTexts);
            levels.gameObject.SetActive(false);
            canvas.gameObject.SetActive(false);
            Portrait.Layout(this, FitPopups);
        }

        /// <summary>Portrait: the question and the difficulties with buttons that a thumb can hit.</summary>
        private void FitPopups()
        {
            // The words first: what has a place of its own keeps it.
            Portrait.Place((RectTransform)askText.transform, 12, 88, 600, 58);
            Portrait.Place((RectTransform)YesButton.transform, 12, 8, 297, 76);
            Portrait.Place((RectTransform)NoButton.transform, 315, 8, 297, 76);
            Portrait.Place(ask, 0, 0, Portrait.PageWidth, 150);
            Portrait.Place((RectTransform)Levels.transform, 10, 8, 580, 124);
            Levels.Arrange();
            if (SizeButton)
                Portrait.Place((RectTransform)SizeButton.transform, 10, 140, 580, 76);
            Portrait.Place(levels, 0, 0, 600, SizeButton ? 224 : 140);
        }

        private void Start()
        {
            cameraControls = FindFirstObjectByType<EgyptianVillage.VillageCameraControls>();
            clock = FindFirstObjectByType<DayTimeHudController>();
            // The team's granary and Ma'at meters stand where the bar is now.
            if (GameObject.Find("ResourcesPanel") is { } panel && panel.transform is RectTransform place)
            {
                meters = (place, place.anchoredPosition);
                metersScale = place.localScale;
                var scene = place.GetComponentInParent<Canvas>(true).rootCanvas;
                if (scene.TryGetComponent<CanvasScaler>(out var scaler))
                    Portrait.Watch(scaler);
                if (scene.transform.Find("DayTimePanel") is RectTransform panelOfDay)
                    day = (panelOfDay, panelOfDay.anchoredPosition, panelOfDay.localScale);
            }
            if (FindFirstObjectByType<DictionaryController>(FindObjectsInactive.Include) is { } dictionary && dictionary.IconRect)
                book = (dictionary.IconRect, dictionary.IconRect.anchoredPosition, dictionary.IconRect.localScale);
            bool wasUpright = false;
            Portrait.Layout(this, () =>
            {
                // Only on a turn: the dictionary's picture also grows by itself when a word is new.
                if (Portrait.IsOn || wasUpright)
                    PlaceTeam();
                wasUpright = Portrait.IsOn;
            });
        }

        /// <summary>Portrait: the day small in the upper left corner and the dictionary small in the right one.</summary>
        private void PlaceTeam()
        {
            bool up = Portrait.IsOn;
            if (meters.box)
                meters.box.localScale = up ? Vector3.one * MetersSmall : metersScale;
            if (day.box)
            {
                day.box.anchoredPosition = up ? new Vector2(Portrait.Edge, -Portrait.Edge) : day.position;
                day.box.localScale = up ? day.scale * 0.8f : day.scale;
            }
            if (book.box)
            {
                book.box.anchoredPosition = up ? new Vector2(-70, -70) : book.position;
                book.box.localScale = up ? book.scale * 0.75f : book.scale;
            }
        }

        private RectTransform Row(string name, float y)
        {
            var box = UIKit.Box(name, canvas.transform, 0, y, 0, WideHeight);
            box.anchorMax = Vector2.right;
            box.sizeDelta = new Vector2(0, WideHeight);
            // Catches the clicks between the buttons, so the player never walks.
            UIKit.Fill(box, Back, true);
            return box;
        }

        private Choice Add(string id, string key, float width, IReadOnlyList<IReadOnlyList<Point>> icon, Action clicked,
            Func<bool> isActive = null, Func<bool> isReady = null, RectTransform parent = null)
        {
            string name = "bar" + char.ToUpperInvariant(id[0]) + id.Substring(1);
            var item = new Choice { Id = id, Width = width, IsActive = isActive, IsReady = isReady, Tip = world.StoryTexts.Text(id == "menu" && ThothHost.CanLeave ? "barLeaveTip" : name + "Tip") };
            var box = UIKit.Box(id, parent ? parent : row, 0, 4, width > 0 ? width : 100, WideHeight - 8);
            item.Button = UIKit.Button(box, "", Rest);
            item.Button.onClick.AddListener(() =>
            {
                tip.gameObject.SetActive(false);
                world.PlayClick();
                clicked();
            });
            item.Icon = StoryUI.Sign(box, 6, WideHeight / 2 - 19, 28, UIKit.Gold, icon, 2.6f);
            float text = box.sizeDelta.x - 42;
            item.Caption = TwoLanguages.Create(UIKit.Box("Caption", box, 38, 2, text, WideHeight - 12), 17, UIKit.Paper, TextAlignmentOptions.MidlineLeft);
            item.Caption.Show(world.StoryTexts.Text(name));
            // Nobody has these keys on a phone.
            if (key != null && !Application.isMobilePlatform)
            {
                item.Key = UIKit.Text(UIKit.Box("Key", box, 0, 1, box.sizeDelta.x - 6, 15), 12, KeyColour, TextAlignmentOptions.MidlineRight);
                item.Key.text = key;
            }
            var line = UIKit.Box("On", box, 4, WideHeight - 12, box.sizeDelta.x - 8, 3);
            line.anchorMax = new Vector2(1, 0);
            line.sizeDelta = new Vector2(-8, 3);
            UIKit.Fill(line, UIKit.Paper);
            line.gameObject.SetActive(false);
            item.OnLine = line.gameObject;
            var hover = box.GetComponent<EventTrigger>();
            void When(EventTriggerType kind, Action what)
            {
                var entry = new EventTrigger.Entry { eventID = kind };
                entry.callback.AddListener(_ => what());
                hover.triggers.Add(entry);
            }
            When(EventTriggerType.PointerEnter, () => ShowTip(item));
            When(EventTriggerType.PointerExit, () => tip.gameObject.SetActive(false));
            items.Add(item);
            return item;
        }

        private void ShowTip(Choice item)
        {
            // Nothing hovers on a phone, and there is no room for the line.
            if (IsAsking || levels.gameObject.activeSelf || Portrait.IsOn)
                return;
            tipText.Show(item.Tip);
            PlaceAbove(tip, item);
            tip.gameObject.SetActive(true);
        }

        private void PlaceAbove(RectTransform box, Choice item)
        {
            var button = (RectTransform)item.Button.transform;
            float width = ((RectTransform)canvas.transform).rect.width;
            box.anchoredPosition = new Vector2(Mathf.Clamp(button.anchoredPosition.x + button.sizeDelta.x / 2 - box.sizeDelta.x / 2, 6, width - box.sizeDelta.x - 6), Clear);
            // Beside the pad there is room in the bar itself, and none above it.
            if (mode == Mode.Pad && !Portrait.IsOn)
                box.anchoredPosition = new Vector2(330, 1);
        }

        /// <summary>Above the bar and above the line or the question that stands on it.</summary>
        private float Clear => Top + (Portrait.IsOn ? 6 : mode == Mode.Free ? 64 : mode == Mode.Story && world.Story.Screen.Asked != null ? 144 : 6);

        /// <summary>The four difficulties, for the checks.</summary>
        internal DifficultyPicker Levels { get; private set; }

        private void ToggleLevels()
        {
            ask.gameObject.SetActive(false);
            PlaceAbove(levels, this["difficulty"]);
            levels.gameObject.SetActive(!levels.gameObject.activeSelf);
        }

        /// <summary>For what cannot be taken back.</summary>
        private void Ask(string id, string question, Action yes)
        {
            agreed = yes;
            levels.gameObject.SetActive(false);
            askText.Show(world.StoryTexts.Text(question));
            PlaceAbove(ask, this[id]);
            ask.gameObject.SetActive(true);
        }

        private void Answer(bool yes)
        {
            ask.gameObject.SetActive(false);
            if (yes)
                agreed?.Invoke();
        }

        /// <summary>Asks the first time only: a presenter who goes on through the chapters means it.</summary>
        private void NextChapter()
        {
            if (hasAsked)
            {
                world.Story.Skip();
                return;
            }
            Ask("next", "barNextAsk", () =>
            {
                hasAsked = true;
                world.Story.Skip();
            });
        }

        internal bool IsDayVisible { get; private set; }

        /// <summary>The day has its button only in the chapter of the strike.</summary>
        internal void ShowDay(bool on, bool ready)
        {
            IsDayVisible = on;
            this["day"].Button.interactable = ready;
        }

        /// <summary>The button turns gold when a new card has opened.</summary>
        internal void ShowSources(int opened, int all, bool isSeen)
        {
            var item = this["sources"];
            var text = world.StoryTexts.Text("barSources");
            string english = $"{text.English} {opened}/{all}";
            if (item.Caption.English != english)
                item.Caption.Show(new StoryText(english, text.Arabic));
            item.IsGold = !isSeen;
        }

        private Mode Wanted()
        {
            var story = world.Story;
            if (world.Guide.IsReading || story.IsReadingPapyrus)
                return Mode.Hidden;
            if (story.IsWithOfficial)
                return Mode.Official;
            if (story.CoversGame)
                return Mode.Hidden;
            return world.Pad.IsOpen ? Mode.Pad : story.IsRunning ? Mode.Story : story.IsStaying ? Mode.Stay : Mode.Free;
        }

        private void LateUpdate()
        {
            bool turned = Portrait.IsOn != isUpright;
            if (turned)
                Turn();
            // Without a story screen there is nobody else to hide the team's panels.
            if (!world.Story.Screen && (isUpright || turned))
            {
                bool open = !(isUpright && world.Pad.IsOpen);
                Show(day.box, open);
                Show(book.box, open);
                Show(meters.box, open && (!isUpright || ShowsMeters));
            }
            if (meters.box)
                meters.box.anchoredPosition = isUpright ? new Vector2(-Portrait.Edge, MetersFloor)
                    : meters.home + Vector2.up * (hasMore && mode == Mode.Free ? 46 + Height : Height - 16);
            var wanted = Wanted();
            if (wanted != mode)
            {
                mode = wanted;
                ask.gameObject.SetActive(false);
                tip.gameObject.SetActive(false);
                levels.gameObject.SetActive(false);
            }
            if (IsVisible != (mode != Mode.Hidden))
                canvas.gameObject.SetActive(mode != Mode.Hidden);
            if (mode == Mode.Hidden)
                return;
            Arrange();
            foreach (var item in Shown)
            {
                bool active = item.IsActive?.Invoke() == true;
                if (item.IsReady != null)
                    item.Button.interactable = item.IsReady();
                if (item.OnLine.activeSelf != active)
                    item.OnLine.SetActive(active);
                var back = item.IsGold ? UIKit.Gold : active ? UIKit.Teal : Rest;
                if (item.Button.targetGraphic.color == back)
                    continue;
                item.Button.targetGraphic.color = back;
                item.Icon.color = item.IsGold ? UIKit.Ink : UIKit.Gold;
                item.Caption.Tint(item.IsGold ? UIKit.Ink : UIKit.Paper);
                if (item.Key)
                    item.Key.color = active ? UIKit.Paper : KeyColour;
            }
        }

        private static void Show(RectTransform panel, bool on)
        {
            if (panel && panel.gameObject.activeSelf != on)
                panel.gameObject.SetActive(on);
        }

        /// <summary>The phone was turned. Upright the signs stand over their words, otherwise beside them.</summary>
        private void Turn()
        {
            isUpright = Portrait.IsOn;
            ask.gameObject.SetActive(false);
            tip.gameObject.SetActive(false);
            levels.gameObject.SetActive(false);
            if (isUpright)
            {
                wide.Clear();
                foreach (var item in items)
                {
                    var button = (RectTransform)item.Button.transform;
                    wide.Add((item, button.anchoredPosition, button.sizeDelta, ((RectTransform)item.Caption.transform).sizeDelta, item.Caption.Extent.x));
                }
            }
            float high = Height;
            foreach (var item in items)
            {
                var caption = (RectTransform)item.Caption.transform;
                var before = wide.First(entry => entry.item == item);
                if (!isUpright)
                {
                    var button = (RectTransform)item.Button.transform;
                    button.anchoredPosition = before.position;
                    button.sizeDelta = before.size;
                    item.Caption.Widen(before.captionWidth);
                    item.Icon.rectTransform.anchoredPosition = new Vector2(6, high / 2 - 19);
                }
                item.Caption.Raise(isUpright ? 44 : high - 12);
                if (!isUpright)
                    caption.sizeDelta = before.captionSize;
                caption.anchoredPosition = new Vector2(isUpright ? 4 : 38, 2);
                foreach (var text in caption.GetComponentsInChildren<TMP_Text>(true))
                    text.alignment = isUpright ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
                if (item.Key)
                    item.Key.gameObject.SetActive(!isUpright);
                ((RectTransform)item.OnLine.transform).anchoredPosition = new Vector2(4, high - 12);
            }
            if (!isUpright)
            {
                row.anchoredPosition = Vector2.zero;
                second.anchoredPosition = new Vector2(0, high + 2);
                row.sizeDelta = second.sizeDelta = new Vector2(0, high);
            }
            shown = "";
        }

        /// <summary>Portrait: rows of four at most, and the day in a row of its own.</summary>
        private void Stack(float width)
        {
            var first = new List<string[]>();
            var more = new List<string[]>();
            switch (mode)
            {
                case Mode.Story:
                    if (IsDayVisible)
                        first.Add(new[] { "day" });
                    first.AddRange(Fours("journal", "sources", "mind", "map", "difficulty", "sound", "menu", "next"));
                    break;
                case Mode.Stay:
                    first.AddRange(Fours("mind", "map", "difficulty", "sound", "menu"));
                    break;
                case Mode.Official:
                    first.AddRange(Fours("sound", "menu", "next"));
                    break;
                case Mode.Pad:
                    first.AddRange(Fours("sound", "mind"));
                    break;
                case Mode.Free:
                    first.AddRange(Fours("share", "mind", "map", "nextDay", "late", "strike", "place", "learned", "sound", "restart", "menu", "more"));
                    // Fingers turn and zoom the village, so the camera needs no buttons.
                    if (hasMore)
                        more.AddRange(Fours("difficulty", "minds", "forget", "print", "curve", "player", "time"));
                    break;
            }
            rows = Mathf.Max(1, first.Count + more.Count);
            moreRows = more.Count;
            LayLines(row, 0, width, first);
            if (more.Count > 0)
                LayLines(second, first.Count * (Height + 2), width, more);
        }

        private IEnumerable<string[]> Fours(params string[] ids)
        {
            ids = ids.Where(Has).ToArray();
            int count = (ids.Length + 3) / 4;
            for (int i = 0; i < count; i++)
                yield return ids.Skip(i * ids.Length / count).Take((i + 1) * ids.Length / count - i * ids.Length / count).ToArray();
        }

        private void LayLines(RectTransform panel, float y, float width, List<string[]> lines)
        {
            panel.anchoredPosition = new Vector2(0, y);
            panel.sizeDelta = new Vector2(0, lines.Count * (Height + 2) - 2);
            for (int i = 0; i < lines.Count; i++)
            {
                float each = (width - 12 - Gap * (lines[i].Length - 1)) / lines[i].Length;
                for (int k = 0; k < lines[i].Length; k++)
                    Place(this[lines[i][k]], 6 + k * (each + Gap), each, (lines.Count - 1 - i) * (Height + 2));
            }
        }

        /// <summary>Puts the buttons of this mode in their places when something has changed.</summary>
        private void Arrange()
        {
            float width = ((RectTransform)canvas.transform).rect.width;
            string now = $"{mode} {IsDayVisible} {hasMore} {width:0} {(isUpright ? Portrait.Room : Vector2.zero)}";
            if (now == shown)
                return;
            shown = now;
            foreach (var item in items)
                item.Button.gameObject.SetActive(false);
            second.gameObject.SetActive(mode == Mode.Free && hasMore);
            // The story has it in its only row, and free play in the second one.
            this["difficulty"].Button.transform.SetParent(mode == Mode.Free ? second : row, false);
            if (isUpright)
            {
                Stack(width);
                return;
            }
            switch (mode)
            {
                case Mode.Story:
                    string[] left = { "journal", "sources", "mind", "map" }, right = { "difficulty", "sound", "menu", "next" };
                    // A narrow screen has no room for all of them beside the day. The map keeps its key and its picture.
                    if (IsDayVisible && width - 12 - Wide(left) - Wide(right) < 250)
                        (left, right) = (left.Take(3).ToArray(), right.Skip(1).ToArray());
                    Put(6, left);
                    Put(width - 6 - Wide(right), right);
                    if (IsDayVisible)
                    {
                        float from = 6 + Wide(left) + Gap, room = width - 6 - Wide(right) - Gap - from;
                        float wide = Mathf.Min(this["day"].Width, room);
                        Place(this["day"], from + (room - wide) / 2, wide);
                    }
                    break;
                case Mode.Stay:
                    Put(6, "mind", "map");
                    Put(width - 6 - Wide(new[] { "difficulty", "sound", "menu" }), "difficulty", "sound", "menu");
                    break;
                case Mode.Official:
                    Put(width - 6 - 140 - 130 - 160 - 2 * Gap, "sound", "menu", "next");
                    break;
                case Mode.Pad:
                    Put(6, "sound", "mind");
                    break;
                case Mode.Free:
                    Fill(width, "share", "mind", "map", "nextDay", "late", "strike", "place", "learned", "sound", "restart", "menu", "more");
                    if (hasMore)
                        Fill(width, "difficulty", "minds", "forget", "print", "curve", "player", "time", "left", "right", "nearer", "farther", "up", "down");
                    break;
            }
        }

        private bool Has(string id) => id switch
        {
            "learned" => world.Tuning.Features.LearnedVillagers,
            "map" => world.Tuning.Features.Minimap,
            "difficulty" => world.Tuning.Features.Difficulty,
            // Only the host skips. A button that does nothing for the guest would look broken.
            "next" => !Coop.IsGuest,
            _ => true
        };

        private float Wide(string[] ids) => ids.Where(Has).Sum(id => this[id].Width + Gap) - Gap;

        private void Put(float x, params string[] ids)
        {
            foreach (string id in ids.Where(Has))
            {
                Place(this[id], x, this[id].Width);
                x += this[id].Width + Gap;
            }
        }

        private void Fill(float width, params string[] ids)
        {
            ids = ids.Where(Has).ToArray();
            // A short word leaves its room to the long ones.
            static float Share(string id) => id is "map" or "menu" or "sound" or "more" or "mind" or "print" or "curve" or "time" or "up" or "down" ? 0.8f : 1;
            float each = (width - 12 - Gap * (ids.Length - 1)) / ids.Sum(Share), x = 6;
            foreach (string id in ids)
            {
                Place(this[id], x, each * Share(id));
                x += each * Share(id) + Gap;
            }
        }

        private void Place(Choice item, float x, float width, float y = 0)
        {
            var box = (RectTransform)item.Button.transform;
            box.anchoredPosition = new Vector2(x, y + 4);
            box.sizeDelta = new Vector2(width, Height - 8);
            item.Caption.Widen(width - (isUpright ? 8 : 42));
            if (isUpright)
                item.Icon.rectTransform.anchoredPosition = new Vector2(width / 2 - 14, 44);
            if (item.Key)
                item.Key.rectTransform.sizeDelta = new Vector2(width - 6, 15);
            item.Button.gameObject.SetActive(true);
        }

        // ---------------------------------------------------------------- Icons, in a 100 by 100 box

        private static Point[] Path(params double[] at) => Enumerable.Range(0, at.Length / 2).Select(i => new Point(at[2 * i], at[2 * i + 1])).ToArray();
        private static Point[] Circle(double x, double y, double radius, double from = 0, double to = 360) => Enumerable.Range(0, 17)
            .Select(i => (from + (to - from) * i / 16) * Math.PI / 180).Select(angle => new Point(x + radius * Math.Cos(angle), y + radius * Math.Sin(angle))).ToArray();
        private static Point[] Mirrored(Point[] stroke) => stroke.Select(point => new Point(100 - point.X, point.Y)).ToArray();

        private static readonly Point[][] Book = { Path(50, 18, 50, 80), Path(50, 18, 12, 26, 12, 86, 50, 80, 88, 86, 88, 26, 50, 18) };
        private static readonly Point[][] Papyrus = { Path(24, 10, 24, 90, 60, 90, 78, 72, 78, 10, 24, 10), Path(36, 60, 66, 60), Path(36, 44, 66, 44), Path(36, 28, 66, 28) };
        private static readonly Point[][] Head = { Circle(50, 56, 34, -50, 230), Path(28, 30, 28, 8), Path(72, 30, 72, 8), Circle(38, 60, 3), Circle(62, 60, 3), Path(38, 42, 62, 42) };
        private static readonly Point[][] Sun = { Circle(50, 50, 20), Path(50, 82, 50, 96), Path(50, 18, 50, 4), Path(82, 50, 96, 50), Path(18, 50, 4, 50), Path(73, 73, 83, 83), Path(27, 27, 17, 17), Path(73, 27, 83, 17), Path(27, 73, 17, 83) };
        private static readonly Point[][] Speaker = { Path(10, 36, 10, 64, 28, 64, 52, 86, 52, 14, 28, 36, 10, 36), Circle(54, 50, 18, -50, 50), Circle(54, 50, 36, -50, 50) };
        private static readonly Point[][] Lines = { Path(14, 76, 86, 76), Path(14, 50, 86, 50), Path(14, 24, 86, 24) };
        private static readonly Point[][] Forward = { Path(16, 16, 16, 84, 60, 50, 16, 16), Path(78, 14, 78, 86) };
        private static readonly Point[][] Map = { Path(10, 78, 36, 88, 64, 78, 90, 88, 90, 22, 64, 12, 36, 22, 10, 12, 10, 78), Path(36, 88, 36, 22), Path(64, 78, 64, 12) };
        private static readonly Point[][] Balance = { Path(50, 92, 50, 10), Path(28, 10, 72, 10), Path(16, 78, 84, 78), Path(16, 78, 4, 44, 28, 44, 16, 78), Path(84, 78, 72, 44, 96, 44, 84, 78) };
        private static readonly Point[][] Share = { Circle(24, 50, 13), Circle(76, 80, 13), Circle(76, 20, 13), Path(36, 57, 64, 73), Path(36, 43, 64, 27) };
        private static readonly Point[][] Bowl = { Path(10, 54, 90, 54), Circle(50, 54, 38, 180, 360), Path(34, 14, 66, 14) };
        private static readonly Point[][] Hand = { Path(28, 10, 28, 50, 28, 74), Path(28, 50, 42, 50, 42, 88), Path(42, 50, 56, 50, 56, 90), Path(56, 50, 70, 50, 70, 80), Path(70, 50, 84, 60, 78, 10, 28, 10) };
        private static readonly Point[][] House = { Path(10, 50, 50, 88, 90, 50), Path(22, 60, 22, 10, 78, 10, 78, 60), Path(42, 10, 42, 38, 58, 38, 58, 10) };
        private static readonly Point[][] Brain = { Circle(50, 82, 11), Circle(18, 18, 11), Circle(82, 18, 11), Path(45, 72, 23, 28), Path(55, 72, 77, 28), Path(29, 18, 71, 18) };
        private static readonly Point[][] Round = { Circle(50, 48, 34, 60, 360), Path(50, 98, 67, 77, 44, 66) };
        private static readonly Point[][] Dots = { Circle(18, 50, 5), Circle(50, 50, 5), Circle(82, 50, 5) };
        private static readonly Point[][] Cross = { Path(20, 20, 80, 80), Path(20, 80, 80, 20) };
        private static readonly Point[][] Curve = { Path(12, 90, 12, 10, 92, 10), Path(20, 20, 38, 30, 54, 62, 70, 76, 90, 82) };
        private static readonly Point[][] Person = { Circle(50, 72, 18), Path(16, 8, 20, 32, 38, 44, 62, 44, 80, 32, 84, 8) };
        private static readonly Point[][] Plus = { Circle(42, 58, 30), Path(64, 36, 92, 8), Path(42, 44, 42, 72), Path(28, 58, 56, 58) };
        private static readonly Point[][] Minus = { Circle(42, 58, 30), Path(64, 36, 92, 8), Path(28, 58, 56, 58) };
        private static readonly Point[][] Up = { Path(50, 10, 50, 88), Path(24, 60, 50, 88, 76, 60) };
        private static readonly Point[][] Down = { Path(50, 90, 50, 12), Path(24, 40, 50, 12, 76, 40) };
    }
}
