using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The side quests in the village. The player finds one by walking near its place, a short line invites them, and they can
    /// say no. <see cref="SideQuestBook"/> knows the quests and what happens in them. This shows them: one panel at the right
    /// for the one that is followed, a pointer of its own and a mark on both maps. The main goal stays where it is.
    /// </summary>
    [DefaultExecutionOrder(125)]
    internal sealed class SideQuests : MonoBehaviour
    {
        /// <summary>Between the small map and the box with the granary.</summary>
        private const float MostHigh = 286;
        private static float Width => TextSize.IsLarge ? 420 : 344;
        private const float FromTop = 376, Pad = 12, LookSeconds = 0.1f;
        private const float FindWithin = 4.5f, GoneFrom = 12, StaysSeconds = 0.8f, SaidSeconds = 12, FinishedSeconds = 9, QuietSeconds = 15;

        private AIWorld world;
        private SideQuestScript script;
        private SideWorld side;
        private DayTimeHudController clock;
        private readonly Dictionary<(int, int), Spot> grounded = new();
        private readonly HashSet<string> declined = new();
        private Canvas canvas;
        private RectTransform box;
        private string shown, nearId;
        // Upright the panel is only its heading until it is tapped.
        private bool isOpen;
        private float nearSince, quietUntil, lookAt, saidUntil, finishedUntil;
        private int saidCount;
        private SideRun saidBy;
        private SideQuestText finished;
        private NavMeshPath path;

        internal SideQuestBook Book { get; private set; }
        internal SideQuestScript Script => script;
        internal bool IsReady => Book != null;
        /// <summary>The quest that asks the player to come along now, or null.</summary>
        internal SideQuestText Invited { get; private set; }
        /// <summary>A place on the map that the player wants to see, before they know what is there.</summary>
        internal SideQuestText Tracked { get; private set; }
        internal bool IsPanelVisible => canvas && canvas.gameObject.activeSelf;
        /// <summary>The panel's height, or 0 while it is hidden.</summary>
        internal float PanelHeight => IsPanelVisible ? box.sizeDelta.y : 0;
        internal RectTransform Panel => box;
        /// <summary>How much of the right side the panel takes, or 0.</summary>
        internal float RoomAtRight => IsPanelVisible ? Width + FromRight : 0;
        /// <summary>In a browser the page has its own button at the middle of the right edge, over where the card would end.</summary>
        private static float FromRight => Application.platform == RuntimePlatform.WebGLPlayer ? 130 : 14;
        internal readonly List<Button> Choices = new();
        internal Button YesButton { get; private set; }
        internal Button NoButton { get; private set; }
        internal Button LeaveButton { get; private set; }
        internal string Line { get; private set; } = "";
        internal string SaidLine { get; private set; } = "";
        // A second player has no side quests: they would be lost when the host's village loads again.
        internal bool IsPlayed => !Coop.IsGuest && (world.Story.IsStaying || world.Story.IsRunning && world.Story.Now < Chapter.Stone);

        public static SideQuests Create(AIWorld world)
        {
            var quests = new GameObject("Side quests").AddComponent<SideQuests>();
            quests.transform.SetParent(world.transform, false);
            quests.world = world;
            return quests;
        }

        private void Prepare()
        {
            path = new NavMeshPath();
            script = AIData.LoadSideQuests();
            clock = FindFirstObjectByType<DayTimeHudController>();
            var life = world.Residents.Life;
            side = new SideWorld
            {
                Life = life, People = AIData.LoadLife(), Script = script, Spots = AIData.LoadQuestSpots(), Society = world.Village.Society, Chapter = () => world.Story.Now, Ground = Ground,
                ScribePlace = () => new Spot(world.Story.Amennakht.transform.position.x, world.Story.Amennakht.transform.position.z),
                Baskets = () => world.Story.Rising ? (world.Story.Rising.PiecesShown, 7 * world.Story.Rising.BasketCount) : (0, 0),
                MoveClock = share => { if (clock) clock.SetDayProgress((float)share); else life.MoveClock(share); }
            };
            var book = new SideQuestBook(side);
            foreach (var quest in book.All.ToList())
                if (!CanReach(side.At(quest.Spot)))
                {
                    Debug.LogWarning($"Nobody can walk to \"{quest.Spot}\", so there is no side quest \"{quest.Id}\".");
                    book.LeaveOut(quest.Id);
                }
            // Before the events, so that nothing sounds or moves the clock again.
            book.Load(pending);
            book.IsAfterStory = world.Story.IsStaying;
            book.Changed += Changed;
            book.Changed += _ => world.Story.Touch();
            Build();
            Book = book;
        }

        /// <summary>A saved game that waits until the people of the village are there.</summary>
        private IReadOnlyList<SavedSide> pending = System.Array.Empty<SavedSide>();

        internal IReadOnlyList<SavedSide> Saved() => IsReady ? Book.Save() : pending;

        internal void Restore(IReadOnlyList<SavedSide> saved)
        {
            pending = saved;
            if (!IsReady)
                return;
            Book.Load(saved);
            Book.IsAfterStory = world.Story.IsStaying;
        }

        // ---------------------------------------------------------------- Places

        /// <summary>The nearest ground that people can walk to. The points in places.json don't have to be exact.</summary>
        private Spot Ground(Spot spot)
        {
            var key = (Mathf.RoundToInt((float)spot.X * 10), Mathf.RoundToInt((float)spot.Z * 10));
            if (!grounded.TryGetValue(key, out var found))
            {
                found = NavMesh.SamplePosition(new Vector3((float)spot.X, world.Player.position.y, (float)spot.Z), out var ground, 3, NavMesh.AllAreas) ? new Spot(ground.position.x, ground.position.z) : spot;
                grounded[key] = found;
            }
            return found;
        }

        private Vector3 At(Spot spot)
        {
            var place = new Vector3((float)spot.X, world.Player.position.y, (float)spot.Z);
            return NavMesh.SamplePosition(place, out var ground, 1.5f, NavMesh.AllAreas) ? ground.position : place;
        }

        internal bool CanReach(Spot spot) => NavMesh.SamplePosition(new Vector3((float)spot.X, world.Player.position.y, (float)spot.Z), out var to, 1, NavMesh.AllAreas)
            && NavMesh.SamplePosition(world.Player.position, out var from, 2, NavMesh.AllAreas) && NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path)
            && path.status == NavMeshPathStatus.PathComplete;

        internal Vector3 PlaceOf(string id) => Book.Followed?.Id == id && Target is { } target ? target : At(Book.PlaceOf(id));

        /// <summary>Where the pointer of the side quest leads. Null when there is nothing to walk to.</summary>
        internal Vector3? Target => !IsReady || !IsPlayed ? null : Tracked != null ? At(Book.PlaceOf(Tracked.Id)) : Book.Run?.Goal is not { } goal ? null
            : goal.Person != null ? world.Residents.BodyOf(goal.Person).position : goal.Place is { } place ? At(place) : (Vector3?)null;
        /// <summary>The quest that the pointer belongs to.</summary>
        internal SideQuestText Leading => Tracked ?? Book?.Followed;
        internal static Color ColourOf(SideQuestText quest) => new((float)quest.Colour[0], (float)quest.Colour[1], (float)quest.Colour[2]);

        /// <summary>What the map says about one that was not found yet: only where to look.</summary>
        internal StoryText HintOf(SideQuestText quest) => script.Text("unknown").With(("place", side.NameOf(quest.Spot)));

        /// <summary>What both maps show in this chapter.</summary>
        internal IEnumerable<SideQuestText> OnMap => !IsReady || !IsPlayed ? Enumerable.Empty<SideQuestText>() : Book.All.Where(quest => Book.IsOnMap(quest.Id));

        /// <summary>A click on the map. What is not found yet gets the pointer, and the invitation waits there.</summary>
        internal void Choose(string id)
        {
            var quest = Book.All.First(item => item.Id == id);
            if (Book.StateOf(id) == SideState.Finished || !Book.IsOpen(quest))
                return;
            world.PlayClick();
            declined.Remove(id);
            Invited = null;
            if (Book.StateOf(id) == SideState.NotFound)
            {
                Tracked = Tracked == quest ? null : quest;
                return;
            }
            Tracked = null;
            if (Book.Followed == quest)
                Book.Leave();
            else
                Follow(quest);
        }

        /// <summary>For the presenter: this one is open at once, and the player stands near its place.</summary>
        internal void Begin(string id)
        {
            var quest = Book.All.First(item => item.Id == id);
            var place = At(side.At(quest.Spot));
            if (world.Player.TryGetComponent<NavMeshAgent>(out var agent) && NavMesh.SamplePosition(place + 3 * (world.Player.position - place).normalized, out var ground, 2, NavMesh.AllAreas))
                agent.Warp(ground.position);
            Book.Discover(id);
            Follow(quest);
        }

        // ---------------------------------------------------------------- Every frame

        /// <summary>True while nothing of the story needs the screen.</summary>
        private bool IsInView => IsPlayed && !world.Story.CoversGame && world.Bar.Now is BottomBar.Mode.Story or BottomBar.Mode.Stay && !world.Pad.IsOpen && !world.Maps.IsOpen && !world.Dashboard.IsOpen
            && !world.Village.IsFraming && !world.Village.IsRowUp && !world.Guide.IsReading && !world.Spreading.IsRunning;

        private void Update()
        {
            if (!IsReady)
            {
                if (!world.Residents || world.Residents.Life == null || world.Village.Society == null || !world.Player)
                    return;
                Prepare();
            }
            bool on = IsInView;
            if (Time.time >= lookAt && on)
            {
                float seconds = Mathf.Min(0.5f, Time.time - lookAt + LookSeconds);
                lookAt = Time.time + LookSeconds;
                Book.Go(new Spot(world.Player.position.x, world.Player.position.z), seconds);
                Search();
                Listen();
            }
            if (!on && Invited != null && !IsPlayed)
                Invited = null;
            Show(on);
        }

        private float Away(Vector3 place) => Vector3.ProjectOnPlane(place - world.Player.position, Vector3.up).magnitude;

        /// <summary>Is the player near a place where something begins?</summary>
        private void Search()
        {
            if (Tracked != null && !Book.IsOpen(Tracked))
                Tracked = null;
            if (Invited != null && (!Book.IsOpen(Invited) || Away(At(side.At(Invited.Spot))) > GoneFrom))
                Invited = null;
            string found = null;
            // What the player looks for comes first, then whatever is nearest.
            foreach (var quest in Book.All.OrderBy(item => item == Tracked ? -1 : Away(At(side.At(item.Spot)))))
            {
                if (!Book.IsOpen(quest) || Book.StateOf(quest.Id) is SideState.Finished or SideState.Active)
                    continue;
                float away = Away(At(side.At(quest.Spot)));
                if (away > GoneFrom)
                    declined.Remove(quest.Id);
                if (found == null && away < FindWithin && !declined.Contains(quest.Id) && quest != Invited)
                    found = quest.Id;
            }
            if (found != nearId)
                (nearId, nearSince) = (found, Time.time);
            if (found == null || Time.time - nearSince < StaysSeconds)
                return;
            var one = Book.All.First(quest => quest.Id == found);
            if (Book.StateOf(found) == SideState.NotFound)
            {
                Book.Discover(found);
                world.Sound.Cue("hieroglyph_revealed");
            }
            bool wanted = Tracked == one;
            if (wanted)
                Tracked = null;
            // Whoever follows one already is not asked. The map shows the new one all the same.
            // After a no, the next one waits a little, too.
            if (wanted || Invited == null && Book.Followed == null && finished == null && Time.time > quietUntil)
                Invited = one;
        }

        private void Listen()
        {
            if (Book.Run is not { } run)
                return;
            if (run != saidBy)
                (saidBy, saidCount) = (run, run.SaidCount);
            if (run.SaidCount == saidCount)
                return;
            saidCount = run.SaidCount;
            saidUntil = Time.time + SaidSeconds;
        }

        private void Follow(SideQuestText quest)
        {
            Invited = null;
            Tracked = null;
            finished = null;
            Book.Follow(quest.Id);
        }

        private void Changed(SideQuestText quest)
        {
            if (Book == null || Book.StateOf(quest.Id) != SideState.Finished)
                return;
            finished = quest;
            finishedUntil = Time.time + FinishedSeconds;
            world.Sound.Cue("truth_feather");
            // Her day is over, and nobody should have to wait through the night.
            if (quest.Id == "baker")
                side.MoveClock(0.03);
        }

        // ---------------------------------------------------------------- The panel

        /// <summary>After this long in one step comes one hint.</summary>
        private const float StuckSeconds = 40;
        private string stepNow;
        private float stepSince;
        private bool stuck;
        internal string Hint { get; private set; } = "";

        private void Build()
        {
            canvas = UIKit.Canvas("Side quest", transform, 25, true);
            box = UIKit.Box("Panel", canvas.transform, -FromRight, -FromTop, Width, 100);
            box.anchorMin = box.anchorMax = box.pivot = Vector2.one;
            UIKit.Fill(box, UIKit.Night);
            canvas.gameObject.SetActive(false);
        }

        private void Show(bool on)
        {
            if (finished != null && Time.time > finishedUntil)
                finished = null;
            var run = Book.Run;
            var quest = Invited ?? (run != null ? Book.Followed : finished);
            on &= quest != null;
            if (canvas.gameObject.activeSelf != on)
                canvas.gameObject.SetActive(on);
            if (!on)
                return;
            var goal = Invited != null || run == null ? null : run.Goal;
            bool isNear = goal != null && (goal.Within <= 0 || goal.Person != null && Away(world.Residents.BodyOf(goal.Person).position) < goal.Within + 0.4f
                || goal.Place is { } at && Away(At(at)) <= goal.Within);
            bool says = Invited == null && run != null && run == saidBy && Time.time < saidUntil && run.SaidCount > 0;
            stuck = run != null && !isNear && Time.time - stepSince > StuckSeconds;
            if (run != null && $"{quest.Id} {run.Step}" is { } step && step != stepNow)
                (stepNow, stepSince, stuck) = (step, Time.time, false);
            string now = $"{Portrait.IsOn} {isOpen} {TextSize.IsLarge} {stuck} {quest.Id} {Invited != null} {run == null} {run?.Step} {goal?.Line.English} {goal?.Question?.English} {isNear} {(says ? run.SaidCount : 0)} {goal?.Choices.Count}";
            if (now == shown)
                return;
            shown = now;
            Write(quest, run, goal, isNear, says);
        }

        private void Write(SideQuestText quest, SideRun run, SideGoal goal, bool isNear, bool says)
        {
            for (int i = box.childCount - 1; i >= 0; i--)
            {
                box.GetChild(i).gameObject.SetActive(false);
                Destroy(box.GetChild(i).gameObject);
            }
            Choices.Clear();
            YesButton = NoButton = LeaveButton = null;
            Line = SaidLine = Hint = "";
            bool up = Portrait.IsOn;
            float wide = up ? 308 : Width, inside = wide - 2 * Pad, y = 0;
            box.anchoredPosition = up ? new Vector2(-Portrait.Edge, -Portrait.ListTop)
                : new Vector2(Application.platform == RuntimePlatform.WebGLPlayer ? -180 : -14, -FromTop);
            var colour = ColourOf(quest);
            // From top to bottom. Every part knows its height.
            RectTransform Part(string name, float height)
            {
                var part = UIKit.Box(name, box, Pad, 0, inside, height);
                part.anchorMin = part.anchorMax = new Vector2(0, 1);
                part.pivot = new Vector2(0, 1);
                part.anchoredPosition = new Vector2(Pad, -y);
                y += height;
                return part;
            }
            void Choice(StoryText text, Color back, System.Action act, List<Button> to, float height)
            {
                if (up)
                    height = 80;
                var row = Part("Choice", height);
                var button = StoryUI.Button("Button", row, 0, 2, inside, height - 4, text, back, act, 17);
                to?.Add(button);
            }
            y = up ? 0 : 6;
            float headHigh = up ? 76 : 44;
            var head = Part("Head", headHigh);
            MapSheet.SideMark(head, 0, up ? 20 : 4, 36, quest, Book.StateOf(quest.Id), true);
            bool hasLeave = run != null && Invited == null;
            string step = hasLeave ? $"  {Mathf.Min(run.Step + 1, quest.Steps.Count)}/{quest.Steps.Count}" : "";
            if (up)
                step += isOpen ? "  -" : "  +";
            float leaveRoom = !hasLeave ? 0 : up ? 80 : 40;
            TwoLanguages.Create(UIKit.Box("Name", head, 46, 0, inside - 46 - leaveRoom, headHigh), 19, colour, TextAlignmentOptions.MidlineLeft)
                .Show(new StoryText(quest.Name.English + step, quest.Name.Arabic));
            if (up)
            {
                var open = UIKit.Button(UIKit.Box("Open", head, 0, 0, inside - leaveRoom, headHigh), "", Color.clear);
                open.onClick.AddListener(() => { world.PlayClick(); isOpen = !isOpen; });
                if (hasLeave)
                    Leave();
                if (!isOpen)
                {
                    box.sizeDelta = new Vector2(wide, y);
                    return;
                }
            }
            void Leave()
            {
                LeaveButton = UIKit.Button(UIKit.Box("Leave", head, inside - (up ? 76 : 34), up ? 0 : 6, up ? 76 : 34, up ? 76 : 32), "X", UIKit.Ink);
                LeaveButton.onClick.AddListener(() => { world.PlayClick(); declined.Add(quest.Id); Book.Leave(); });
            }
            if (Invited != null)
            {
                TwoLanguages.Create(Part("Invitation", up ? 130 : 104), 18, UIKit.Paper, TextAlignmentOptions.MidlineLeft).Show(quest.Invite);
                Line = quest.Invite.English;
                var row = Part("Answers", up ? 82 : 52);
                YesButton = StoryUI.Button("Yes", row, 0, 3, inside / 2 - 4, up ? 76 : 46, script.Text("inviteYes"), UIKit.Teal, () => Follow(quest), 17);
                NoButton = StoryUI.Button("No", row, inside / 2 + 4, 3, inside / 2 - 4, up ? 76 : 46, script.Text("inviteNo"), UIKit.Ink, () => { declined.Add(quest.Id); Invited = null; quietUntil = Time.time + QuietSeconds; }, 17);
            }
            else if (run == null)
            {
                Line = script.Text("finished").English;
                TwoLanguages.Create(Part("Finished", up ? 76 : 60), 17, UIKit.Paper, TextAlignmentOptions.MidlineLeft).Show(script.Text("finished"));
                Choice(script.Text("openBook"), UIKit.TeachBlue, () => { finished = null; world.Maps.OpenBook(quest.Id); }, Choices, 46);
            }
            else
            {
                if (!up)
                    Leave();
                var choices = goal != null && isNear ? goal.Choices : System.Array.Empty<StoryText>();
                // The words get the room that the goal and the buttons leave.
                bool hasMany = choices.Count > 3, showsGoal = goal != null && (!says || choices.Count < 3 || goal.Hieroglyph != null);
                float high = hasMany ? 36 : 42, tall = up ? 64 : hasMany ? 44 : 48;
                if (goal?.Hieroglyph != null && isNear)
                {
                    var sign = Part("Recognition", 52);
                    StoryUI.Sign(sign, (inside - 50) / 2, 2, 48, UIKit.Gold, world.Concept(goal.Hieroglyph).Hieroglyph, 3);
                    says = false;
                }
                if (says)
                {
                    SaidLine = run.Said.text.English;
                    bool hasName = run.Said.who != null && !hasMany;
                    if (hasName)
                        TwoLanguages.Create(Part("Speaker", up ? 36 : 28), 14, colour, TextAlignmentOptions.MidlineLeft).Show(Capital(run.Said.who.Profile.Name));
                    int letters = run.Said.text.English.Length;
                    float room = MostHigh - 8 - y - (showsGoal ? tall : 0) - high * choices.Count;
                    float words = up ? letters < 40 ? 56 : letters < 90 ? 110 : 160 : Mathf.Min(room, letters < 40 ? 40 : letters < 90 ? 84 : 122);
                    TwoLanguages.Create(Part("Words", words), 17, UIKit.Paper, TextAlignmentOptions.MidlineLeft, 0.5f).Show(run.Said.text);
                }
                Line = goal?.Line.English ?? "";
                // Upright the panel is narrow: a longer text takes two or three lines in each language.
                float Tall(StoryText text) => !up || text.English.Length <= 32 ? tall : text.English.Length <= 70 ? 104 : 140;
                if (showsGoal)
                {
                    var asked = choices.Count > 1 && goal.Question != null ? goal.Question : goal.Line;
                    TwoLanguages.Create(Part("Goal", Tall(asked)), 17, UIKit.Gold, TextAlignmentOptions.MidlineLeft).Show(asked);
                }
                if (stuck && showsGoal && (up || y + tall < MostHigh))
                {
                    Hint = script.Text("stuck").English;
                    TwoLanguages.Create(Part("Hint", Tall(script.Text("stuck"))), 16, UIKit.Paper, TextAlignmentOptions.MidlineLeft).Show(script.Text("stuck"));
                }
                for (int i = 0; i < choices.Count; i++)
                {
                    int number = i;
                    Choice(choices[i], UIKit.Teal, () => { Book.Choose(number); lookAt = 0; }, Choices, high);
                }
            }
            box.sizeDelta = new Vector2(wide, y + 8);
        }

        private static StoryText Capital(StoryText name) => new(char.ToUpperInvariant(name.English[0]) + name.English.Substring(1), name.Arabic);
    }
}
