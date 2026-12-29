using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The big map with two pages. One shows the village and who knows the word of this chapter. The other one shows the
    /// seven chapters as a way through the village, and starts one that the player has reached.
    /// </summary>
    internal sealed class MapScreen : MonoBehaviour
    {
        private const float MapWidth = 918, Left = 40, Low = 40;
        private const float PassSeconds = 2.2f;
        private const string ReachedKey = "ThothMaat.ReachedChapter";
        private static readonly Color Done = UIKit.Gold, Locked = new(0.42f, 0.37f, 0.31f);
        /// <summary>For a presenter, until the game is closed. Ctrl + Right Arrow on the page of the chapters.</summary>
        private static bool opensAll;

        private AIWorld world;
        private Canvas canvas;
        private RectTransform page, mapSide, chapterSide, way, tabs, details, sideList, book, bookPage;
        private string sideShown, bookOpen;
        internal readonly Dictionary<string, Button> SideRows = new();
        internal MapSheet Sheet => sheet;
        private MapSheet sheet;
        private RectTransform window, controls;
        private float zoom = 1;
        private int? dragging;
        private Vector2 lastDrag;
        private TwoLanguages title;
        // Upright: the window under the map, the height of the side quests there, and how the screen was laid out last.
        private RectTransform below, frame;
        private float sideHeight;
        private bool upright;
        private readonly List<(ChapterStop stop, Button button, Image face, GameObject check)> stops = new();
        private bool isPassing, passClicked;

        /// <summary>True for the short look between two chapters.</summary>
        internal bool IsPassing => isPassing;

        internal bool IsOpen => canvas && canvas.gameObject.activeSelf;
        internal bool ShowsChapters => IsOpen && way.gameObject.activeSelf;
        internal Chapter Selected { get; private set; } = Chapter.Arrival;
        internal Button StartButton { get; private set; }
        internal Button CloseButton { get; private set; }
        internal Button BookButton { get; private set; }
        internal bool ShowsBook => IsOpen && book && book.gameObject.activeSelf;
        internal Button StopButton(Chapter chapter) => stops.First(item => item.stop.Chapter == chapter).button;

        /// <summary>The furthest chapter of any game on this computer. It is not the player's words, so it can be kept.</summary>
        internal static Chapter Reached
        {
            get => ThothHost.Store != null ? ThothHost.Reached : (Chapter)Mathf.Clamp(PlayerPrefs.GetInt(ReachedKey, (int)Chapter.Arrival), (int)Chapter.Arrival, (int)Chapter.Stone);
            set
            {
                if (value <= Reached)
                    return;
                // A browser may have more than one player. The save knows which one this is.
                if (ThothHost.Store != null)
                {
                    ThothHost.Reached = value;
                    return;
                }
                PlayerPrefs.SetInt(ReachedKey, (int)value);
                PlayerPrefs.Save();
            }
        }

        internal bool CanStart(Chapter chapter) => opensAll || world.Tuning.Features.AllChapters || chapter <= Reached;

        public static MapScreen Create(AIWorld world)
        {
            var screen = new GameObject("Maps").AddComponent<MapScreen>();
            screen.transform.SetParent(world.transform, false);
            screen.world = world;
            return screen;
        }

        private void Build()
        {
            if (canvas)
                return;
            var script = world.StoryTexts;
            canvas = UIKit.Canvas("Big map", transform, 76, true);
            var back = UIKit.Stretch(UIKit.Rect("Night", canvas.transform));
            UIKit.Fill(back, new Color(0.07f, 0.045f, 0.03f, 0.97f), true);
            Clicked(back, _ => passClicked = true);
            page = StoryUI.Middle("Page", canvas.transform, 0, 0, 1600, 900);
            title = TwoLanguages.Create(UIKit.Box("Title", page, Left, 772, 620, 104), 42, UIKit.Gold, TMPro.TextAlignmentOptions.MidlineLeft);
            tabs = UIKit.Box("Tabs", page, 0, 0, 1600, 900);
            StoryUI.Button("Map", tabs, 1000, 800, 230, 64, script.Text("map"), UIKit.TeachBlue, OpenMap, 22);
            if (world.Tuning.Features.ChapterMap)
                StoryUI.Button("Chapters", tabs, 1240, 800, 230, 64, script.Text("chapters"), UIKit.TeachBlue, OpenChapters, 22);
            if (world.Tuning.Features.SideQuests && world.Residents)
                BookButton = StoryUI.Button("Village book", tabs, 760, 800, 230, 64, AIData.LoadSideQuests().Text("book"), UIKit.TeachBlue, () => OpenBook(null), 22);
            CloseButton = UIKit.Button(UIKit.Box("Close", tabs, 1490, 800, 64, 64), "X", UIKit.Ink);
            CloseButton.onClick.AddListener(() => { world.PlayClick(); Close(); });

            var map = script.Map;
            float pixelsPerMetre = Mathf.Min(MapWidth / (float)map.Width, 730 / (float)map.Height);
            frame = UIKit.Box("Frame", page, Left - 6, Low - 6, MapWidth + 12, 742);
            UIKit.Fill(frame, UIKit.Gold);
            window = UIKit.Stretch(UIKit.Rect("Window", frame), 6);
            window.gameObject.AddComponent<RectMask2D>();
            UIKit.Fill(window, UIKit.Ink, true);
            sheet = MapSheet.Create(world, window, pixelsPerMetre, 16, true);
            sheet.Picture.raycastTarget = true;
            var input = sheet.Picture.gameObject.AddComponent<EventTrigger>();
            void Handle(EventTriggerType type, Action<PointerEventData> action)
            {
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(data => action((PointerEventData)data));
                input.triggers.Add(entry);
            }
            Handle(EventTriggerType.PointerClick, ClickMap);
            Handle(EventTriggerType.BeginDrag, e =>
            {
                if (e.button != PointerEventData.InputButton.Left || dragging.HasValue || ShowsChapters && !Portrait.IsOn)
                    return;
                dragging = e.pointerId;
                lastDrag = Local(e.pressPosition);
                e.eligibleForClick = false;
            });
            Handle(EventTriggerType.Drag, e =>
            {
                if (e.pointerId != dragging)
                    return;
                var at = Local(e.position);
                Pan(sheet.Sheet.anchoredPosition + at - lastDrag);
                lastDrag = at;
            });
            Handle(EventTriggerType.EndDrag, e => { if (e.pointerId == dragging) dragging = null; });
            Handle(EventTriggerType.Scroll, e =>
            {
                if (!ShowsChapters && e.scrollDelta.y != 0)
                    Zoom(Mathf.Sign(e.scrollDelta.y), Local(e.position));
            });
            controls = UIKit.Box("Map controls", page, Left + MapWidth - 300, Low + 12, 286, 56);
            foreach (int direction in new[] { -1, 1 })
            {
                var button = UIKit.Button(UIKit.Box("Zoom", controls, direction < 0 ? 0 : 62, 0, 56, 56), direction < 0 ? "-" : "+", UIKit.Ink);
                button.onClick.AddListener(() => Zoom(direction, window.rect.size / 2));
            }
            StoryUI.Button("Recenter", controls, 124, 0, 162, 56, script.Text("mapCenter"), UIKit.Ink, Center, 17);

            mapSide = UIKit.Box("Legend", page, 1000, Low, 560, 730);
            BuildLegend();
            chapterSide = UIKit.Box("Chapter", page, 1000, Low, 560, 730);
            BuildWay();
            sideList = UIKit.Box("Side quests", mapSide, 0, 0, 560, 312);
            book = UIKit.Box("Book", page, 0, 0, 1600, 764);
            UIKit.Fill(book, new Color(0.07f, 0.045f, 0.03f, 1), true);
            book.gameObject.SetActive(false);
            canvas.gameObject.SetActive(false);
            title.At(8, 884, 608, 72);
            tabs.At(0, 0, 624, 1040);
            if (BookButton)
                BookButton.At(8, 800, 170, 76);
            tabs.Find("Map").At(184, 800, 170, 76);
            if (tabs.Find("Chapters") is { } chapters)
                chapters.At(360, 800, 170, 76);
            CloseButton.At(536, 800, 80, 76);
            controls.Find("Zoom").At(0, 0, 76, 76);
            controls.GetChild(1).At(82, 0, 76, 76);
            controls.Find("Recenter").At(164, 0, 168, 76);
            book.At(0, 0, 624, 792);
            Portrait.Layout(page, Turned);
        }

        /// <summary>Upright, the map is on top, and the legend or the chapter is under it.</summary>
        private void Turned()
        {
            bool was = upright;
            upright = Portrait.IsOn;
            if (!upright && !was)
                return;
            Arrange();
            if (!IsOpen || ShowsBook)
                return;
            if (!ShowsChapters)
                Center();
            else if (upright)
                Focus();
            else
            {
                zoom = 1;
                sheet.Zoom(zoom);
                Pan(Vector2.zero);
            }
        }

        /// <summary>
        /// Upright the whole village is too small for the stops to stay apart, so the chosen one is shown from nearer, and
        /// the map can be dragged to the others.
        /// </summary>
        private void Focus()
        {
            zoom = 1.2f;
            sheet.Zoom(zoom);
            var stop = world.StoryTexts.Map.Stop(Selected);
            Pan(window.rect.size / 2 - sheet.At(stop.X, stop.Z) * zoom);
        }

        private void Arrange()
        {
            Portrait.Page(page);
            bool isChapter = way.gameObject.activeSelf;
            // A chapter is told in less room than the legend needs, but all of it has to be seen.
            float low = isChapter ? 360 : 232;
            Portrait.Place(frame, 0, low, 624, 792 - low);
            Portrait.Place(controls, 284, low + 12, 332, 76);
            if (!upright)
            {
                if (below)
                {
                    foreach (var side in new[] { mapSide, chapterSide })
                    {
                        Portrait.Place(side, 0, 0, 0, 0);
                        side.SetParent(page, false);
                        side.SetSiblingIndex(book.GetSiblingIndex());
                    }
                    Portrait.Place(sideList, 0, 0, 0, 0);
                    Destroy(below.parent.gameObject);
                    below = null;
                    var room = ((RectTransform)canvas.transform).rect.size;
                    page.localScale = Vector3.one * Mathf.Min(1, room.x / 1600, room.y / 900);
                }
                return;
            }
            if (!below)
            {
                below = PortraitBoxes.Window(page, 0, 8, 624, 344);
                below.parent.SetSiblingIndex(mapSide.GetSiblingIndex());
                mapSide.SetParent(below, false);
                chapterSide.SetParent(below, false);
            }
            var view = (RectTransform)below.parent;
            view.sizeDelta = new Vector2(624, low - 16);
            // The list of side quests stands under the legend and may reach below it.
            float lowest = sideList.gameObject.activeSelf ? 200 - sideHeight : 220;
            float height = isChapter ? 344 : 718 - lowest;
            below.sizeDelta = new Vector2(0, height);
            below.anchoredPosition = Vector2.zero;
            Portrait.Place(mapSide, 32, -lowest, 560, 730);
            Portrait.Place(sideList, 0, 200 - sideHeight, 560, sideHeight);
            Portrait.Place(chapterSide, 8, 0, 608, 344);
        }

        /// <summary>Upright the whole village fits the window at less than the usual size.</summary>
        private float LeastZoom => Portrait.IsOn
            ? Mathf.Min(1, window.rect.width / sheet.Sheet.sizeDelta.x, window.rect.height / sheet.Sheet.sizeDelta.y) : 1;

        private static void Clicked(RectTransform box, Action<PointerEventData> what)
        {
            var click = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            click.callback.AddListener(data => what((PointerEventData)data));
            box.gameObject.AddComponent<EventTrigger>().triggers.Add(click);
        }

        // ---------------------------------------------------------------- The village

        private TwoLanguages wordLine, clickLine;

        private void BuildLegend()
        {
            var script = world.StoryTexts;
            wordLine = TwoLanguages.Create(UIKit.Box("Word", mapSide, 0, 620, 560, 90), 28, UIKit.Gold, TMPro.TextAlignmentOptions.MidlineLeft);
            MapSheet.Legend(mapSide, 0, 550, 560, 0, UIKit.Gold, script.Text("mapNot"));
            MapSheet.Legend(mapSide, 0, 494, 560, 0.5f, UIKit.Gold, script.Text("mapIdea"));
            MapSheet.Legend(mapSide, 0, 438, 560, 1, UIKit.Gold, script.Text("mapKnows"));
            MapSheet.Legend(mapSide, 0, 382, 560, 1, new Color(0.80f, 0.16f, 0.10f), script.Text("mapStrike"));
            MapSheet.Legend(mapSide, 0, 326, 560, 1, UIKit.TeachBlue, script.Text("mapYou"));
            clickLine = TwoLanguages.Create(UIKit.Box("Click", mapSide, 0, 220, 560, 70), 20, UIKit.Paper, TMPro.TextAlignmentOptions.MidlineLeft);
        }

        /// <summary>In free play a click sets the waypoint, and a click on it takes it away.</summary>
        private Vector2 Local(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(window, screen, null, out var point);
            return point - window.rect.min;
        }

        private void Pan(Vector2 offset)
        {
            var gap = window.rect.size - sheet.Sheet.sizeDelta * zoom;
            // Allow centering at the edges while keeping at least half a viewport visible.
            var middle = window.rect.size / 2;
            sheet.Sheet.anchoredPosition = Vector2.Max(gap - middle, Vector2.Min(middle, offset));
            if (zoom <= LeastZoom)
                sheet.Sheet.anchoredPosition = gap / 2;
        }

        private void Center()
        {
            zoom = world.Player ? 3 : LeastZoom;
            sheet.Zoom(zoom);
            var focus = world.Player ? sheet.At(world.Player.position) : sheet.Sheet.sizeDelta / 2;
            Pan(window.rect.size / 2 - focus * zoom);
        }

        private void Zoom(float direction, Vector2 focus)
        {
            var point = (focus - sheet.Sheet.anchoredPosition) / zoom;
            zoom = Mathf.Clamp(zoom * Mathf.Pow(1.25f, direction), LeastZoom, 8);
            sheet.Zoom(zoom);
            Pan(focus - point * zoom);
        }

        private void ClickMap(PointerEventData click)
        {
            if (click.button != PointerEventData.InputButton.Left || click.dragging || dragging.HasValue)
                return;
            passClicked = true;
            if (!isPassing && !ShowsChapters && world.Sides && RectTransformUtility.ScreenPointToLocalPointInRectangle(sheet.Sheet, click.position, null, out var here) && sheet.SideAt(here) is { } quest)
            {
                ChooseSide(quest);
                return;
            }
            if (isPassing || ShowsChapters || world.Story.IsRunning || world.Story.CoversGame
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(sheet.Sheet, click.position, null, out var at))
                return;
            var place = sheet.PlaceAt(at);
            if (!NavMesh.SamplePosition(place, out var ground, 3, NavMesh.AllAreas))
                return;
            world.PlayClick();
            world.Waypoint.Chosen = world.Waypoint.Chosen is { } old && Vector3.Distance(old, ground.position) < 2 ? null : ground.position;
        }

        internal void Toggle()
        {
            if (IsOpen)
                Close();
            // Not over a lesson, a card or the dictionary.
            else if (world.Tuning.Features.Minimap && world.Bar.Now is BottomBar.Mode.Story or BottomBar.Mode.Free or BottomBar.Mode.Stay)
                OpenMap();
        }

        private void OpenMap()
        {
            Show(false);
            Center();
            var script = world.StoryTexts;
            title.Show(script.Text("mapTitle"));
            var word = world.Concept(world.Story.Word);
            var line = script.Text("mapWord");
            wordLine.Show(new StoryText(line.English.Replace("{word}", word.English), line.Arabic.Replace("{word}", word.Arabic)));
            clickLine.Show(world.Story.IsRunning || world.Story.IsStaying ? null : script.Text("mapClick"));
        }

        internal void Close()
        {
            if (!isPassing && IsOpen)
                canvas.gameObject.SetActive(false);
        }

        private void Show(bool chapters)
        {
            Build();
            var room = ((RectTransform)canvas.transform).rect.size;
            canvas.gameObject.SetActive(true);
            if (!Portrait.IsOn)
                page.localScale = Vector3.one * Mathf.Min(1, room.x / 1600, room.y / 900);
            tabs.gameObject.SetActive(!isPassing);
            // On the title there is no game yet, so there is nobody to show.
            tabs.Find("Map").gameObject.SetActive(world.Tuning.Features.Minimap && !world.Story.CoversGame);
            dragging = null;
            controls.gameObject.SetActive(!chapters);
            sheet.People.gameObject.SetActive(!chapters);
            mapSide.gameObject.SetActive(!chapters);
            chapterSide.gameObject.SetActive(chapters);
            way.gameObject.SetActive(chapters);
            // The window has its size before the sheet is fitted into it.
            if (Portrait.IsOn)
            {
                upright = true;
                Arrange();
            }
            if (chapters)
            {
                zoom = LeastZoom;
                sheet.Zoom(zoom);
                Pan(Vector2.zero);
            }
            book.gameObject.SetActive(false);
            if (BookButton)
                BookButton.gameObject.SetActive(world.Sides && world.Sides.IsReady && world.Sides.IsPlayed);
            sideShown = null;
            ShowSideList();
            if (Portrait.IsOn)
                Arrange();
        }

        // ---------------------------------------------------------------- The side quests

        /// <summary>The legend of the side quests. Every row is a button, as its mark on the map is.</summary>
        private void ShowSideList()
        {
            if (Coop.IsGuest && world.Sides)
            {
                ShowGuestNote();
                return;
            }
            var quests = world.Sides ? world.Sides.OnMap.ToList() : new List<SideQuestText>();
            sideList.gameObject.SetActive(quests.Count > 0);
            if (quests.Count == 0)
                return;
            var known = world.Sides.Book;
            string now = string.Join(" ", quests.Select(quest => $"{quest.Id}{known.StateOf(quest.Id)}{world.Sides.Leading == quest}"));
            if (now == sideShown)
                return;
            sideShown = now;
            Clear(sideList);
            SideRows.Clear();
            var texts = world.Sides.Script;
            // Upright a row is high enough for a finger, and the list is as long as its rows.
            sideHeight = 52 + 78 * quests.Count;
            TwoLanguages.Create(UIKit.Box("Head", sideList, 0, 258, 560, 48), 20, UIKit.Gold, TMPro.TextAlignmentOptions.MidlineLeft).At(0, sideHeight - 48, 560, 48).Show(texts.Text("sideTitle"));
            float height = Mathf.Min(51, 256f / quests.Count);
            for (int i = 0; i < quests.Count; i++)
            {
                var quest = quests[i];
                var state = known.StateOf(quest.Id);
                bool isUnknown = state == SideState.NotFound;
                var row = UIKit.Button(UIKit.Box("Row " + quest.Id, sideList, 0, 258 - height * (i + 1), 560, height - 2), "", new Color(0.22f, 0.15f, 0.10f, 0.95f));
                MapSheet.SideMark(row.transform, 5, 2, height - 6, quest, state);
                TwoLanguages.Create(UIKit.Box("Name", row.transform, 54, 0, 290, height - 2), 16, isUnknown ? UIKit.Grey : SideQuests.ColourOf(quest), TMPro.TextAlignmentOptions.MidlineLeft)
                    .Show(isUnknown ? world.Sides.HintOf(quest) : quest.Name);
                string word = world.Sides.Leading == quest ? "stateFollowed" : isUnknown ? "stateUnknown" : state == SideState.Finished ? "stateFinished" : "stateFound";
                TwoLanguages.Create(UIKit.Box("State", row.transform, 350, 0, 204, height - 2), 15, UIKit.Paper, TMPro.TextAlignmentOptions.MidlineLeft).Show(texts.Text(word));
                row.onClick.AddListener(() => ChooseSide(quest.Id));
                SideRows[quest.Id] = row;
                row.At(0, sideHeight - 52 - 78 * (i + 1), 560, 76);
                // The hover sound of a button also takes a drag, and then the window under the map would not scroll.
                var hover = row.GetComponent<EventTrigger>();
                Portrait.Layout(row, () => hover.enabled = !Portrait.IsOn);
            }
            if (upright)
                Arrange();
        }

        private void ShowGuestNote()
        {
            sideList.gameObject.SetActive(true);
            if (sideShown == "guest")
                return;
            sideShown = "guest";
            sideHeight = 312;
            Clear(sideList);
            SideRows.Clear();
            TwoLanguages.Create(UIKit.Box("Guest", sideList, 0, 186, 560, 110), 20, UIKit.Paper, TMPro.TextAlignmentOptions.MidlineLeft)
                .Show(new StoryText("Side quests are played by the friend who opened the game.", "المهمات الجانبية بيلعبها صاحبك اللي فتح اللعبة."));
        }

        private static void Clear(RectTransform box)
        {
            for (int i = box.childCount - 1; i >= 0; i--)
            {
                box.GetChild(i).gameObject.SetActive(false);
                Destroy(box.GetChild(i).gameObject);
            }
        }

        private void ChooseSide(string id)
        {
            if (world.Sides.Book.StateOf(id) == SideState.Finished)
                OpenBook(id);
            else
                world.Sides.Choose(id);
        }

        internal string BookText { get; private set; } = "";

        /// <summary>The village book: what the player found out in each side quest, with the numbers of this game.</summary>
        internal void OpenBook(string id)
        {
            Show(false);
            book.gameObject.SetActive(true);
            var texts = world.Sides.Script;
            var known = world.Sides.Book;
            title.Show(texts.Text("book"));
            bookOpen = id ?? (known.All.FirstOrDefault(quest => known.StateOf(quest.Id) == SideState.Finished) ?? known.All[0]).Id;
            Clear(book);
            for (int i = 0; i < known.All.Count; i++)
            {
                var quest = known.All[i];
                bool isDone = known.StateOf(quest.Id) == SideState.Finished;
                var button = UIKit.Button(UIKit.Box("Page " + quest.Id, book, Left, 640 - 87 * i, 420, 82), "", quest.Id == bookOpen ? UIKit.TeachBlue : new Color(0.22f, 0.15f, 0.10f, 1));
                var mark = MapSheet.SideMark(button.transform, 10, 11, 60, quest, isDone ? SideState.Finished : known.StateOf(quest.Id));
                TwoLanguages.Create(UIKit.Box("Name", button.transform, 84, 6, 328, 70), 23, isDone ? SideQuests.ColourOf(quest) : UIKit.Grey, TMPro.TextAlignmentOptions.MidlineLeft)
                    .Show(isDone || known.StateOf(quest.Id) != SideState.NotFound ? quest.Name : world.Sides.HintOf(quest));
                button.onClick.AddListener(() => { world.PlayClick(); OpenBook(quest.Id); });
                // Upright a name takes up to four lines, two in each language.
                button.At(8 + 308 * (i % 2), 686 - 104 * (i / 2), 300, 100);
                mark.At(8, 20, 60, 60);
                button.transform.Find("Name").At(72, 2, 224, 96);
            }
            var open = known.All.First(quest => quest.Id == bookOpen);
            var rows = new List<(RectTransform, float, float)>();
            bookPage = UIKit.Box("Open page", book, 500, Low, 1060, 700);
            UIKit.Fill(bookPage, UIKit.Paper);
            // Upright the pages to choose are in two columns, and the open one is under them.
            float tallPage = 766 - 104 * ((known.All.Count + 1) / 2);
            bookPage.At(8, 8, 608, tallPage);
            var lines = known.StateOf(open.Id) == SideState.Finished ? known.CardOf(open.Id) : new[] { texts.Text("bookEmpty") };
            bool isFull = known.StateOf(open.Id) == SideState.Finished;
            if (isFull)
            {
                var head = UIKit.Box("Name", bookPage, 40, 600, 980, 84);
                TwoLanguages.Create(head, 34, UIKit.Ink, TMPro.TextAlignmentOptions.MidlineLeft).Show(open.Name);
                rows.Add((head, 568, 74));
            }
            float tall = Mathf.Min(106, 460f / Mathf.Max(1, lines.Count));
            for (int i = 0; i < lines.Count; i++)
            {
                var line = UIKit.Box("Line", bookPage, 40, 590 - tall * (i + 1), 980, tall - 6);
                TwoLanguages.Create(line, 23, UIKit.Ink, TMPro.TextAlignmentOptions.MidlineLeft).Show(lines[i]);
                rows.Add((line, 568, 96));
            }
            if (isFull)
            {
                var truth = UIKit.Box("Truth", bookPage, 40, 24, 980, 92);
                TwoLanguages.Create(truth, 19, new Color(0.45f, 0.24f, 0.08f), TMPro.TextAlignmentOptions.MidlineLeft).Show(open.Truth);
                rows.Add((truth, 568, 130));
            }
            // Upright the open page scrolls: its lines do not fit under the pages to choose.
            PortraitBoxes.Stack(bookPage, new Rect(12, 8, 584, tallPage - 16), rows);
            BookText = string.Join("\n", lines.Select(line => line.English));
        }

        // ---------------------------------------------------------------- The chapters

        private void BuildWay()
        {
            var map = world.StoryTexts.Map;
            way = UIKit.Stretch(UIKit.Rect("Way", sheet.Sheet));
            for (int i = 0; i + 1 < map.Stops.Count; i++)
            {
                Vector2 from = sheet.At(map.Stops[i].X, map.Stops[i].Z), to = sheet.At(map.Stops[i + 1].X, map.Stops[i + 1].Z);
                int steps = Mathf.Max(2, Mathf.RoundToInt((to - from).magnitude / 16));
                for (int step = 1; step < steps; step++)
                {
                    var dot = UIKit.Box("Step", way, 0, 0, 7, 7);
                    dot.pivot = Vector2.one / 2;
                    // A little bent, as a path between houses is.
                    float t = (float)step / steps;
                    dot.anchoredPosition = Vector2.Lerp(from, to, t) + Vector2.Perpendicular(to - from) * (0.10f * Mathf.Sin(Mathf.PI * t));
                    UIKit.Fill(dot, UIKit.Ink).sprite = MapPicture.Disc;
                }
            }
            foreach (var stop in map.Stops)
            {
                var at = sheet.At(stop.X, stop.Z);
                var button = UIKit.Button(UIKit.Box(stop.Chapter.ToString(), way, at.x - 30, at.y - 30, 60, 60), "", UIKit.Ink);
                ((Image)button.targetGraphic).sprite = MapPicture.Disc;
                var face = UIKit.Fill(UIKit.Stretch(UIKit.Rect("Face", button.transform), 5), Done);
                face.sprite = MapPicture.Disc;
                var number = UIKit.Text(UIKit.Stretch(UIKit.Rect("Number", button.transform)), 30, UIKit.Ink, TMPro.TextAlignmentOptions.Center);
                number.text = $"<b>{(int)stop.Chapter}</b>";
                button.onClick.AddListener(() =>
                {
                    if (isPassing)
                    {
                        passClicked = true;
                        return;
                    }
                    world.PlayClick();
                    Select(stop.Chapter);
                });
                // A chapter that can be opened has a check mark, so its colour is not the only difference.
                var check = UIKit.Box("Open", button.transform, 40, -4, 26, 26);
                UIKit.Fill(check, UIKit.Ink).sprite = MapPicture.Disc;
                StoryUI.Sign(check, 5, 5, 16, Color.white, MapSheet.CheckMark, 2.6f);
                stops.Add((stop, button, face, check.gameObject));
            }
        }

        internal void OpenChapters()
        {
            Show(true);
            title.Show(world.StoryTexts.Text("chaptersTitle"));
            Select(world.Story.Now is Chapter.Title ? Reached : world.Story.Now);
        }

        private void Select(Chapter chapter)
        {
            Selected = chapter;
            var script = world.StoryTexts;
            var stop = script.Map.Stop(chapter);
            if (Portrait.IsOn)
                Focus();
            if (details)
                Destroy(details.gameObject);
            details = UIKit.Box("Details", chapterSide, 0, 0, 560, 730);
            details.At(0, 0, 608, 344);
            var number = UIKit.Text(UIKit.Box("Number", details, 0, 664, 560, 40), 24, UIKit.Grey, TMPro.TextAlignmentOptions.MidlineLeft);
            number.text = $"{script.Text("chapter").English} {(int)chapter}";
            number.rectTransform.At(0, 308, 608, 32);
            TwoLanguages.Create(UIKit.Box("Name", details, 0, 540, 560, 120), 40, UIKit.Gold, TMPro.TextAlignmentOptions.MidlineLeft).At(0, 234, 608, 74).Show(script[chapter].Title);
            TwoLanguages.Create(UIKit.Box("Place", details, 0, 470, 560, 60), 23, new Color(0.55f, 0.80f, 0.76f), TMPro.TextAlignmentOptions.MidlineLeft).At(0, 188, 608, 44).Show(stop.Place.Name);
            TwoLanguages.Create(UIKit.Box("About", details, 0, 350, 560, 110), 25, UIKit.Paper, TMPro.TextAlignmentOptions.MidlineLeft).At(0, 90, 608, 96).Show(stop.About);
            StartButton = null;
            if (isPassing)
                return;
            // Only the host's game holds the story, so a second player cannot start a chapter.
            if (Coop.IsGuest)
            {
                TwoLanguages.Create(UIKit.Box("Note", details, 0, 130, 560, 70), 19, UIKit.Amber, TMPro.TextAlignmentOptions.MidlineLeft)
                    .Show(new StoryText("Your friend chooses the chapter.", "صاحبك هو اللي بيختار الفصل."));
                details.GetChild(details.childCount - 1).At(0, 4, 608, 82);
                return;
            }
            bool open = CanStart(chapter);
            if (open)
                StartButton = StoryUI.Button("Start", details, 0, 220, 360, 88, script.Text("chapterStart"), UIKit.Teal,
                    () => StoryMode.Open(StoryMode.Opening.Story, chapter), 28).At(0, 4, 300, 82);
            // Nothing is lost on the title.
            if (!open || world.Story.IsRunning)
                TwoLanguages.Create(UIKit.Box("Note", details, 0, 130, 560, 70), 19, UIKit.Amber, TMPro.TextAlignmentOptions.MidlineLeft)
                    .At(open ? 310 : 0, 4, open ? 298 : 608, 82).Show(script.Text(open ? "chapterAgain" : "chapterLocked"));
        }

        /// <summary>Between two chapters: where the story goes now.</summary>
        internal IEnumerator Pass(Chapter chapter, Func<bool> skip)
        {
            if (IsOpen)
                Close();
            isPassing = true;
            passClicked = false;
            Show(true);
            title.Show(world.StoryTexts.Text("chaptersTitle"));
            Select(chapter);
            for (float end = Time.unscaledTime + PassSeconds; Time.unscaledTime < end && !passClicked && !skip();)
                yield return null;
            isPassing = false;
            Close();
        }

        private void Update()
        {
            if (IsOpen && !ShowsChapters && !ShowsBook)
                ShowSideList();
            // A phone has none.
            var keys = Keyboard.current;
            if (keys != null && keys.tabKey.wasPressedThisFrame && !isPassing)
                Toggle();
            else if (keys != null && keys.escapeKey.wasPressedThisFrame)
                Close();
            if (!ShowsChapters)
                return;
            if (keys != null && !isPassing && keys.ctrlKey.isPressed && keys.rightArrowKey.wasPressedThisFrame)
            {
                opensAll = true;
                Select(Selected);
            }
            var now = world.Story.Now;
            foreach (var (stop, button, face, check) in stops)
            {
                bool isNow = stop.Chapter == now, isOpen = isPassing ? stop.Chapter < now : CanStart(stop.Chapter);
                float pulse = 0.5f + 0.5f * Mathf.Sin(4 * Time.unscaledTime);
                face.color = isNow ? Color.Lerp(UIKit.Teal, new Color(0.55f, 0.95f, 0.85f), pulse) : isOpen ? Done : Locked;
                check.SetActive(isOpen && !isNow);
                button.targetGraphic.color = stop.Chapter == Selected ? Color.white : UIKit.Ink;
                // Upright the sheet is shrunk, and a stop must not shrink with it.
                button.transform.localScale = Vector3.one * ((isNow ? 1.15f + 0.08f * pulse : stop.Chapter == Selected ? 1.12f : 1) * (Portrait.IsOn ? 1.3f : 1) / zoom);
            }
        }
    }
}
