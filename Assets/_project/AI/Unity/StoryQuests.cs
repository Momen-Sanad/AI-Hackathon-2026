using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The required quests in the village: where to go, the sack to carry, whom to ask, and the small list with its check
    /// marks. <see cref="QuestBook"/> knows what is done, and <see cref="StoryMode"/> asks <see cref="Lead"/> for the next
    /// goal. It only reads the simulation of the five and never changes it.
    /// </summary>
    [DefaultExecutionOrder(120)]
    internal sealed class StoryQuests : MonoBehaviour
    {
        internal const float Left = 14, Width = 380;
        private const float FromTop = 116, RowHeight = 40, HeadHeight = 34, PiecesHeight = 34;
        private const int MaxRows = 5;
        private const float VisitWithin = 4, LiftWithin = 1.7f, StoreWithin = 2.6f, AskWithin = 3.2f, AnswerSeconds = 7;
        private static readonly Color Jute = new(0.72f, 0.55f, 0.32f);
        private static readonly (string id, Vector3 at)[] Sights =
        {
            ("market", new(7, 0, 0.35f)), ("houses", new(49, 0, -20)),
            ("field", new(79, 0, 3)), ("docks", new(98, 0, 35)),
            ("baker", new(44, 0, -21)), ("potter", new(56, 0, -20))
        };

        private AIWorld world;
        private StoryMode story;
        private StoryScript script;
        private LifeScript people;
        private readonly Dictionary<string, Transform> places = new();
        private Transform store, sack;
        private Material plain;
        private PersonProfile owner;
        private bool carries;

        private Canvas list, talk;
        private RectTransform box, askBox, answerBox, head;
        private TMP_Text titleEnglish, titleArabic, openMark;
        private Button openButton;
        // Upright the list is only its heading until it is tapped.
        private bool isOpen;
        private readonly List<(RectTransform box, HieroglyphRenderer mark, Image field, TwoLanguages text)> rows = new();
        private readonly List<Image> pieces = new();
        private TwoLanguages piecesText, answerName, answerText;
        private string shown;
        private string stop;
        private TwoLanguages askText;
        private float askSide = 1, answerSide = 1;
        private Transform answers;
        private float answersUntil;

        internal QuestBook Book { get; private set; }
        /// <summary>How much of the left side the list takes below the panel of the day. 0 while it is hidden.</summary>
        internal float Height => list && list.gameObject.activeSelf ? box.sizeDelta.y + 8 : 0;
        internal bool IsListVisible => list.gameObject.activeSelf;
        /// <summary>Portrait: how much of the dock the question and the answer take.</summary>
        internal float TalkHeight => !talk || !talk.gameObject.activeSelf ? 0
            : (askBox.gameObject.activeSelf ? askBox.sizeDelta.y + 4 : 0) + (answerBox.gameObject.activeSelf ? answerBox.sizeDelta.y + 4 : 0);
        internal RectTransform ListBox => box;
        internal Button AskButton { get; private set; }
        internal string AnswerShown => talk.gameObject.activeSelf && answerBox.gameObject.activeSelf ? answerText.English : "";
        /// <summary>Whose sack it is. A saved game that is past the sack has not chosen anybody, and it is always the farmer.</summary>
        internal PersonProfile Owner => owner ?? world.Residents.Life["farmer"].Profile;
        internal bool Carries => carries;
        internal Vector3 StorePlace => store.position;
        internal Vector3? SackPlace => sack && !carries ? sack.position : (Vector3?)null;
        internal Vector3 PlaceOf(string id) => places[id].position;
        /// <summary>Who the arrow points at while the player asks about the grain.</summary>
        internal Transform AskTarget => stop == null ? null : places[stop];
        internal string Pieces => piecesText.English;
        /// <summary>Where the quest that is next wants the player to walk. Null when it is not about a place.</summary>
        internal Vector3? Destination { get; private set; }

        public static StoryQuests Create(AIWorld world, StoryMode story, StoryScript script)
        {
            var quests = new GameObject("Story quests").AddComponent<StoryQuests>();
            quests.transform.SetParent(story.transform, false);
            quests.world = world;
            quests.story = story;
            quests.script = script;
            quests.Book = new QuestBook(script.Quests);
            quests.people = AIData.LoadLife();
            quests.FindPlaces();
            quests.BuildList();
            quests.BuildTalk();
            return quests;
        }

        /// <summary>What this game does not have, nobody waits for.</summary>
        internal void LeaveOut(params (string quest, bool exists)[] parts)
        {
            foreach (var (quest, _) in parts.Where(part => !part.exists))
                Book.LeaveOut(quest);
        }

        private void Note(StoryText text) => Book.Note(text, story.Log.Events.Count);

        // ---------------------------------------------------------------- What happened

        /// <summary>Looks at what is true now. Nothing else finishes a quest that has a condition in <see cref="StoryFacts"/>.</summary>
        internal void Observe(in StoryFacts facts)
        {
            switch (story.Now)
            {
                case Chapter.Arrival:
                    if (!world.Maps.IsOpen && Away(places["market"].position) < VisitWithin && Book.Complete("market"))
                    {
                        Tell("market");
                        NoteMarket();
                        world.Sound.Cue("understood");
                    }
                    if (facts.ReachedMeryt)
                        Book.Complete("meryt");
                    break;
                case Chapter.FirstWord:
                    if (facts.WaterBelief >= world.Tuning.Transmission.KnowThreshold)
                        Book.Complete("teachWater");
                    break;
                case Chapter.WordTravels:
                    if (facts.AmennakhtLearnedWater)
                        Book.Complete("passWater");
                    break;
                case Chapter.Scribe:
                    if (facts.AnsweredRight)
                        Book.Complete("lesson");
                    break;
                case Chapter.EmptyBowl:
                    if (facts.MerytKnowsHungry)
                        Book.Complete("teachHungry");
                    if (facts.MerytKnowsMany)
                        Book.Complete("teachMany");
                    break;
                case Chapter.WeAreHungry:
                    if (facts.IsStrike && facts.NobodyElseJoins && facts.LastJoinerArrived)
                        Book.Complete("days");
                    // Before the first day there is nothing to compare.
                    if (world.Dashboard.IsOpen && world.Village.Society.Day > 0 && Book.Complete("mind"))
                    {
                        Tell("mind");
                        Note(script.Text("questMind"));
                    }
                    if (story.Log.Events.Any(item => item.IsConfirmed && !item.IsSkipped))
                        Book.Complete("journal");
                    break;
            }
        }

        /// <summary>The player drew the sign for water again after Meryt knew it: that is a question, and she answers it.</summary>
        internal void Understood(VillagerMind by, string concept)
        {
            if (story.Now != Chapter.FirstWord || concept != "water" || by.Brain.Profile.Id != "meryt" || !Book.Complete("askWater"))
                return;
            Tell("askWater");
            Note(script.Text("questWater"));
        }

        /// <summary>The shortcut: what is open was not done, and nobody carries anything any more.</summary>
        internal void Skip(Chapter chapter)
        {
            Book.Skip(chapter);
            if (sack)
                Destroy(sack.gameObject);
            carries = false;
        }

        /// <summary>The smooth stone that Amennakht brings is the seventh piece.</summary>
        internal void TakeStone()
        {
            Book.GivePiece(Chapter.Stone);
            if (Book.Pieces == QuestBook.AllPieces)
                Book.Complete("pieces");
            else
                Book.Skip("pieces");
        }

        private void WatchStone()
        {
            var stone = story.Stone;
            if ((stone.Page > 1 || stone.Page == 1 && stone.IsCarved) && Book.Complete("carving"))
                Tell("carving");
            if (stone.HomePage > 0 && (stone.Page > stone.HomePage + 1 || stone.Page == stone.HomePage + 1 && stone.IsCarved)
                && Book.Complete("museum"))
                Tell("museum");
        }

        // ---------------------------------------------------------------- A game of two

        /// <summary>The guest's step goes to the host, whose list counts.</summary>
        private static void Tell(string quest, string step = null)
        {
            if (Coop.IsGuest)
                Coop.Instance.Send(new CoopDid { N = CoopNumber.Next(), Kind = CoopDid.Quest, QuestId = quest, Step = step }.Write());
        }

        /// <summary>A step that the guest did. False when it changed nothing here.</summary>
        internal bool FromFriend(string quest, string step)
        {
            // The sack has to be there, so that the friend can be seen with it.
            if (quest == "carryGrain" && owner == null && !ChooseOwner())
                return false;
            // The guest's "lift" may have been lost on the way, and the sack is in the store all the same.
            if (quest == "carryGrain" && step == "store")
                Book.Accept(quest, "lift");
            if (!Book.Accept(quest, step))
                return false;
            switch (quest)
            {
                case "market":
                    NoteMarket();
                    break;
                case "askWater":
                    Note(script.Text("questWater"));
                    break;
                case "mind":
                    Note(script.Text("questMind"));
                    break;
                case "place":
                case "askGrain":
                case "households":
                    if (places.ContainsKey(step))
                        NoteHeard(quest, step);
                    break;
                case "carryGrain" when step == "lift":
                    Note(script.Text("questSack"));
                    break;
                case "carryGrain" when step == "store":
                    if (sack)
                        SetDown();
                    carries = false;
                    Thank();
                    break;
            }
            return true;
        }

        /// <summary>The one sack: whoever lifted it carries it, and when it is in the store it is gone from the other places.</summary>
        private void ShareSack()
        {
            if (!sack)
                return;
            if (Book.StateOf("carryGrain") != QuestState.Open)
            {
                Destroy(sack.gameObject);
                sack = null;
                carries = false;
            }
            else if (!carries && Book.HasStep("carryGrain", "lift") && Coop.Instance.Friend is { } friend)
                sack.SetPositionAndRotation(friend.position + Vector3.up * 1.42f - friend.forward * 0.20f, friend.rotation * Quaternion.Euler(0, 0, 90));
        }

        // ---------------------------------------------------------------- What comes next

        /// <summary>Sets the goal and the light when a quest is next that the chapter did not have before. False: the chapter goes on as always.</summary>
        internal bool Lead(Chapter chapter)
        {
            string next = Book.Next(chapter)?.Id;
            Destination = null;
            stop = null;
            switch (chapter)
            {
                case Chapter.Arrival when next is "market" or "place":
                    // Meryt waits until the player has seen the village.
                    ClosePad();
                    if (next == "place")
                        stop = "houses";
                    LeadTo(places[stop ?? "market"], next);
                    return true;
                case Chapter.FirstWord when next == "askWater":
                    var meryt = story.Meryt;
                    bool withMeryt = world.Pad.Villager == meryt;
                    story.Aim(withMeryt ? null : meryt.transform, null);
                    story.Goal(!withMeryt ? "open" : meryt.Brain.Now.State == MindState.AwaitingConfirm ? "answer" : "ask");
                    return true;
                // A friend who stands there is enough for Meryt to set off.
                case Chapter.WordTravels when next == "passWater" && Away(story.Amennakht.transform.position) >= 9 && !world.Spreading.IsRunning
                    && !(Coop.IsHost && Coop.Instance.Friend is { } there && Vector3.Distance(there.position, story.Amennakht.transform.position) < 9):
                    ClosePad();
                    LeadTo(story.Amennakht.transform, "watch");
                    return true;
                case Chapter.WordTravels when next == "carryGrain":
                    return LeadSack();
                case Chapter.EmptyBowl when Book.StateOf("askGrain") == QuestState.Open:
                    ClosePad();
                    stop = Book.HasStep("askGrain", "docks") ? "field" : "docks";
                    LeadTo(AskTarget, "grain");
                    return true;
                case Chapter.WeAreHungry when next == "households":
                    ClosePad();
                    stop = Book.HasStep("households", "baker") ? "potter" : "baker";
                    LeadTo(AskTarget, "households");
                    return true;
                case Chapter.WeAreHungry:
                    if (!story.AtGathering)
                    {
                        story.AtGathering = Away(places["gathering"].position) < 5;
                        if (!story.AtGathering)
                        {
                            LeadTo(places["gathering"], "gather");
                            return true;
                        }
                    }
                    return LeadStrike();
                default:
                    return false;
            }
        }

        private void LeadTo(Transform place, string goal, params (string, StoryText)[] values)
        {
            Destination = place ? place.position : (Vector3?)null;
            story.Aim(place, null);
            story.Goal(goal, values);
        }

        private void ClosePad()
        {
            if (!world.Pad.IsOpen)
                return;
            world.Pad.Close();
            story.Help();
        }

        private bool LeadStrike()
        {
            if (story.Screen.Asked != null || story.IsPassing)
                return false;
            bool open = Book.StateOf("mind") == QuestState.Open && world.Village.Society.Day > 0;
            if (story.IsStrikeOver && Book.StateOf("journal") == QuestState.Open)
            {
                // Every question was closed. The journal asks again until one line is written.
                story.Goal("question");
                story.AskAgain();
                return true;
            }
            if (!open)
                return false;
            story.Aim(null, null);
            story.Goal("mind");
            return true;
        }

        private float Away(Vector3 place) => Vector3.ProjectOnPlane(place - world.Player.position, Vector3.up).magnitude;

        // ---------------------------------------------------------------- The sack

        private bool LeadSack()
        {
            if (world.Spreading.IsRunning)
            {
                // Meryt still says goodbye.
                story.Aim(story.Amennakht.transform, null);
                story.Goal("watch");
                return true;
            }
            // The sack can be gone while the quest is still open: the host did not hear that it was brought home.
            if ((owner == null || !sack) && !ChooseOwner())
            {
                Book.LeaveOut("carryGrain");
                story.Goal("watch");
                return true;
            }
            ClosePad();
            var name = ("who", owner.Name);
            if (!carries && Coop.IsOn && Coop.Instance.FriendIsHere && Book.HasStep("carryGrain", "lift"))
            {
                // The friend carries it. Either of the two can bring it home.
                LeadTo(store, "store", name);
                if (!world.Maps.IsOpen && Away(store.position) < StoreWithin)
                    PutDown();
                return true;
            }
            if (!carries)
            {
                LeadTo(sack, "sack", name);
                if (!world.Maps.IsOpen && Away(sack.position) < LiftWithin)
                    Lift();
                return true;
            }
            LeadTo(store, "store", name);
            if (!world.Maps.IsOpen && Away(store.position) < StoreWithin)
                PutDown();
            return true;
        }

        private bool ChooseOwner()
        {
            if (!world.Residents || world.Residents.Life == null)
                return false;
            owner = world.Residents.Life["farmer"].Profile;
            sack = Sack(transform);
            sack.name = "Grain sack";
            sack.position = VillagePlaces.Ground(places["field"].position + Vector3.right);
            // After a saved game the sack waits in the field again, and the journal has this line already.
            if (!Book.HasStep("carryGrain", "lift"))
                Note(script[Chapter.WordTravels].Goals["sack"].With(("who", owner.Name)));
            return true;
        }

        private void Lift()
        {
            carries = true;
            var player = world.Player;
            // Across the shoulders.
            sack.SetPositionAndRotation(player.position + Vector3.up * 1.42f - player.forward * 0.20f, player.rotation * Quaternion.Euler(0, 0, 90));
            sack.SetParent(player, true);
            if (Book.Step("carryGrain", "lift"))
            {
                Tell("carryGrain", "lift");
                Note(script.Text("questSack"));
            }
            world.PlayOpen();
        }

        private void PutDown()
        {
            carries = false;
            SetDown();
            Thank();
            // The host's list may have lost the lifting.
            if (Book.Step("carryGrain", "lift"))
                Tell("carryGrain", "lift");
            if (Book.Step("carryGrain", "store"))
                Tell("carryGrain", "store");
        }

        private void SetDown()
        {
            sack.SetParent(transform, true);
            sack.SetPositionAndRotation(VillagePlaces.Ground(store.position + new Vector3(-0.2f, 0, -0.95f)), Quaternion.Euler(0, 20, 0));
            sack = null;
        }

        private void Thank()
        {
            world.Residents.Life.CarriedByPlayer(world.Residents.Life[owner.Id]);
            // Food is a thank you here. The player has no hunger and no health.
            Note(script.Text(owner.IsWoman ? "questThanksHer" : "questThanks").With(("who", Capital(owner.Name)), ("gift", owner.Sells ?? script.Text("questGift"))));
            world.Sound.Cue("understood");
        }

        private void NoteMarket() => Note(script.Text("questSaw").With(("place", script.Text("questPlaceMarket"))));

        private static StoryText Capital(StoryText name) => new(char.ToUpperInvariant(name.English[0]) + name.English.Substring(1), name.Arabic);

        // ---------------------------------------------------------------- Questions about the grain

        private void Ask()
        {
            if (stop == null || Away(AskTarget.position) > AskWithin || world.Maps.IsOpen)
                return;
            string quest = story.Now == Chapter.Arrival ? "place" : story.Now == Chapter.EmptyBowl ? "askGrain" : "households";
            if (!Book.Step(quest, stop))
                return;
            Tell(quest, stop);
            answers = AskTarget;
            answerSide = askSide;
            answersUntil = Time.time + AnswerSeconds;
            var (name, line) = NoteHeard(quest, stop);
            answerName.Show(name);
            answerText.Show(line);
            world.Sound.Cue("understood");
            stop = null;
        }

        /// <summary>Who answered at this place and what they said, written into the journal.</summary>
        private (StoryText name, StoryText line) NoteHeard(string quest, string place)
        {
            string speaker = place == "field" ? "farmer" : place == "houses" ? "healer" : place;
            var person = people.People.FirstOrDefault(item => item.Id == speaker);
            var name = person == null ? script.Text("fisherman") : Capital(person.Name);
            var line = place switch
            {
                "houses" => script.Text("questWelcome"),
                "docks" => script.Text("questDock"),
                "field" => script.Text("questField"),
                _ => script.Text(AnswerOf(person))
            };
            if (quest == "askGrain")
                Note(script.Text("questAsked").With(("who", name)));
            Note(line);
            return (name, line);
        }

        /// <summary>What they say is what the simulation knows about them now: the grain they have left, or their hunger.</summary>
        internal string AnswerOf(PersonProfile person)
        {
            string Hungry() => person.IsWoman ? "questGrainHungryHer" : "questGrainHungry";
            if (!person.Lives)
                return world.Village.Society.Find(person.Id).Hunger > 0.4 ? Hungry() : "questGrainWaits";
            var now = world.Residents.Life[person.Id];
            return now.Purse == 0 ? "questGrainNone" : now.Hunger > 0.6 ? Hungry() : now.Purse <= 2 ? "questGrainLittle" : "questGrainEnough";
        }

        // ---------------------------------------------------------------- Every frame

        private void LateUpdate()
        {
            if (story.Now == Chapter.Stone)
                WatchStone();
            if (Coop.IsOn)
                ShareSack();
            bool isInView = story.IsRunning && !story.CoversGame && world.Bar.Now == BottomBar.Mode.Story && !world.Maps.IsOpen && !world.Dashboard.IsOpen
                && !world.Guide.IsReading && !(Portrait.IsOn && world.Pad.IsOpen) && !world.Village.IsRowUp;
            if (list.gameObject.activeSelf != isInView)
                list.gameObject.SetActive(isInView);
            if (isInView)
                ShowList();
            ShowTalk(isInView && !world.Village.IsFraming && !world.Pad.IsOpen);
            world.Bar["mind"].IsGold = isInView && story.IsGoal("mind");
        }

        private void ShowTalk(bool on)
        {
            bool near = on && AskTarget && Away(AskTarget.position) < AskWithin;
            if (near)
            {
                askSide = SideOf(AskTarget);
                askText.Show(script.Text(story.Now == Chapter.EmptyBowl ? "questAskGrain" : "questTalk"));
            }
            bool said = on && answers && Time.time < answersUntil;
            talk.gameObject.SetActive(near || said);
            askBox.gameObject.SetActive(near);
            answerBox.gameObject.SetActive(said);
            if (Portrait.IsOn)
            {
                float y = world.Bar.Dock;
                if (near)
                {
                    askBox.anchoredPosition = new Vector2((Portrait.Room.x - askBox.sizeDelta.x) / 2, y);
                    y += askBox.sizeDelta.y + 4;
                }
                if (said)
                    answerBox.anchoredPosition = new Vector2((Portrait.Room.x - answerBox.sizeDelta.x) / 2, y);
                return;
            }
            if (near)
                Place(askBox, AskTarget, askSide, 0);
            if (said)
                Place(answerBox, answers, answerSide, near ? 118 : 0);
        }

        /// <summary>Portrait: the question and the answer stand in the dock, wide enough for a thumb.</summary>
        private void FitTalk()
        {
            Portrait.Place((RectTransform)answerName.transform, 12, 86, 600, 40);
            Portrait.Place((RectTransform)answerText.transform, 12, 8, 600, 74);
            Portrait.Place(answerBox, Portrait.Edge, 0, Portrait.PageWidth, 132);
            Portrait.Place(askBox, 120, 0, 400, 76);
        }

        /// <summary>The side of somebody that is away from the player: 1 is right.</summary>
        private float SideOf(Transform who) =>
            world.View.WorldToViewportPoint(world.Player.position).x > world.View.WorldToViewportPoint(who.position).x ? -1 : 1;

        /// <summary>Beside somebody. The side stays the same while they walk.</summary>
        private void Place(RectTransform item, Transform who, float side, float up)
        {
            var room = ((RectTransform)talk.transform).rect.size;
            var at = Vector2.Scale(world.View.WorldToViewportPoint(who.position + Vector3.up * 0.9f), room);
            float half = item.sizeDelta.x / 2;
            // Left of the meters, and of a side quest's card.
            float right = Mathf.Max(330, world.Sides ? world.Sides.RoomAtRight + 10 : 0);
            item.anchoredPosition = new Vector2(Mathf.Clamp(at.x + side * (half + 90), Left + Width + 20 + half, room.x - right - half),
                Mathf.Clamp(at.y + up, world.Bar.Top + 160, room.y - 340));
        }

        // ---------------------------------------------------------------- The list

        private void ShowList()
        {
            var quests = Book.Of(story.Now);
            bool up = Portrait.IsOn, shows = !up || isOpen;
            string now = $"{story.Now} {Book.Pieces} {up} {isOpen} " + string.Join(" ", quests.Select(quest => $"{quest.Id}{Book.StateOf(quest.Id)}{Book.StepsOf(quest.Id)}{Book.IsReady(quest.Id)}"));
            if (now == shown)
                return;
            shown = now;
            int count = Mathf.Min(quests.Count, MaxRows);
            float wide = up ? 308 : Width, high = up ? 60 : RowHeight, headHigh = up ? 76 : HeadHeight;
            box.sizeDelta = new Vector2(wide, shows ? headHigh + count * high + PiecesHeight + 8 : headHigh);
            box.anchoredPosition = up ? new Vector2(Portrait.Edge, -Portrait.ListTop) : new Vector2(Left, -FromTop);
            head.sizeDelta = new Vector2(wide, headHigh);
            titleEnglish.rectTransform.anchoredPosition = new Vector2(12, up ? 21 : 0);
            if (titleArabic)
            {
                titleArabic.rectTransform.anchoredPosition = up ? new Vector2(130, 21) : new Vector2(100, 0);
                titleArabic.rectTransform.sizeDelta = new Vector2(up ? 140 : 160, HeadHeight);
            }
            openButton.gameObject.SetActive(up);
            openMark.gameObject.SetActive(up);
            openMark.text = isOpen ? "-" : "+";
            piecesText.gameObject.SetActive(shows);
            piecesText.Widen(up ? 150 : 190);
            for (int i = 0; i < pieces.Count; i++)
            {
                pieces[i].gameObject.SetActive(shows);
                pieces[i].rectTransform.anchoredPosition = new Vector2(up ? 160 + 20 * i : 212 + 22 * i, 11);
            }
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                row.box.gameObject.SetActive(shows && i < count);
                if (i >= count)
                    continue;
                row.box.anchoredPosition = new Vector2(0, PiecesHeight + 6 + (count - 1 - i) * high);
                row.box.sizeDelta = new Vector2(wide, high);
                row.field.rectTransform.anchoredPosition = new Vector2(12, up ? 19 : 9);
                row.mark.rectTransform.anchoredPosition = new Vector2(13, up ? 20 : 10);
                row.text.Widen(wide - 54);
                row.text.Raise(high - 2);
                var quest = quests[i];
                var state = Book.StateOf(quest.Id);
                bool done = state == QuestState.Done, skipped = state == QuestState.Skipped;
                string steps = quest.Steps > 1 && !skipped ? $"  {Book.StepsOf(quest.Id)}/{quest.Steps}" : "";
                var text = skipped ? new StoryText($"{quest.Line.English} ({script.Text("skipped").English})", $"{quest.Line.Arabic} ({script.Text("skipped").Arabic})")
                    : new StoryText(quest.Line.English + steps, quest.Line.Arabic);
                row.text.Show(text, done || skipped ? UIKit.Grey : Book.IsReady(quest.Id) ? UIKit.Paper : new Color(0.75f, 0.68f, 0.56f));
                row.field.color = done ? UIKit.Teal : new Color(1, 1, 1, 0.14f);
                row.mark.gameObject.SetActive(done || skipped);
                row.mark.color = done ? UIKit.Paper : UIKit.Amber;
                if (done || skipped)
                    row.mark.Show(done ? new[] { new[] { new Point(14, 52), new Point(40, 22), new Point(88, 82) } } : new[] { new[] { new Point(18, 50), new Point(82, 50) } }, 3.4f);
            }
            var pieceText = script.Text("questPieces");
            string number = Book.Pieces.ToString();
            piecesText.Show(pieceText.With(("n", new StoryText(number, number))));
            for (int i = 0; i < pieces.Count; i++)
                pieces[i].color = Book.HasPiece((Chapter)(i + 1)) ? UIKit.Gold : new Color(1, 1, 1, 0.16f);
        }

        private void BuildList()
        {
            // Only the heading catches a tap, and only upright.
            list = UIKit.Canvas("Quests", transform, 23, true);
            box = UIKit.Box("List", list.transform, Left, -FromTop, Width, 100);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0, 1);
            UIKit.Fill(box, UIKit.Night);
            head = UIKit.Box("Head", box, 0, 0, Width, HeadHeight);
            head.anchorMin = head.anchorMax = head.pivot = new Vector2(0, 1);
            var title = script.Text("questTitle");
            var english = titleEnglish = UIKit.Text(UIKit.Box("Title", head, 12, 0, 120, HeadHeight), 20, UIKit.Gold, TextAlignmentOptions.MidlineLeft);
            english.text = title.English;
            english.fontStyle = FontStyles.Bold;
            if (world.ArabicFont)
            {
                var arabic = titleArabic = UIKit.Text(UIKit.Box("Arabic title", head, 100, 0, 160, HeadHeight), 18, UIKit.Gold, TextAlignmentOptions.MidlineLeft);
                arabic.font = world.ArabicFont;
                arabic.text = ArabicText.ToVisual(title.Arabic);
            }
            for (int i = 0; i < MaxRows; i++)
            {
                var row = UIKit.Box("Quest", box, 0, 0, Width, RowHeight);
                var field = UIKit.Fill(UIKit.Box("Field", row, 12, 9, 22, 22), Color.white);
                var mark = UIKit.Box("Mark", row, 13, 10, 20, 20).gameObject.AddComponent<HieroglyphRenderer>();
                mark.raycastTarget = false;
                rows.Add((row, mark, field, TwoLanguages.Create(UIKit.Box("Text", row, 44, 1, Width - 54, RowHeight - 2), 17, UIKit.Paper, TextAlignmentOptions.MidlineLeft)));
            }
            piecesText = TwoLanguages.Create(UIKit.Box("Pieces", box, 12, 2, 190, PiecesHeight), 15, UIKit.Gold, TextAlignmentOptions.MidlineLeft);
            for (int i = 0; i < QuestBook.AllPieces; i++)
            {
                var piece = UIKit.Box("Piece", box, 212 + 22 * i, 11, 14, 14);
                piece.localRotation = Quaternion.Euler(0, 0, 9 * (i % 3) - 9);
                pieces.Add(UIKit.Fill(piece, Color.white));
            }
            openMark = UIKit.Text(UIKit.Box("Open mark", head, 270, 21, 30, HeadHeight), 24, UIKit.Gold, TextAlignmentOptions.Center);
            openButton = UIKit.Button(UIKit.Box("Open", head, 0, 0, 308, 76), "", Color.clear);
            openButton.onClick.AddListener(() => { world.PlayClick(); isOpen = !isOpen; });
            openButton.gameObject.SetActive(false);
            openMark.gameObject.SetActive(false);
            list.gameObject.SetActive(false);
            // Also while the list is hidden, so that nothing of the other shape stays.
            Portrait.Layout(this, () =>
            {
                if (shown != null)
                    ShowList();
            });
        }

        private void BuildTalk()
        {
            talk = UIKit.Canvas("Questions", transform, 28, true);
            askBox = UIKit.Box("Ask", talk.transform, 0, 0, 250, 54);
            askBox.pivot = Vector2.one / 2;
            AskButton = UIKit.Button(askBox, "", UIKit.Teal);
            AskButton.onClick.AddListener(() => { world.PlayClick(); Ask(); });
            askText = TwoLanguages.Create(UIKit.Box("Caption", askBox, 6, 3, 238, 48), 19, UIKit.Paper);
            answerBox = UIKit.Box("Answer", talk.transform, 0, 0, 380, 116);
            answerBox.pivot = Vector2.one / 2;
            UIKit.Fill(answerBox, UIKit.Night);
            answerName = TwoLanguages.Create(UIKit.Box("Name", answerBox, 10, 72, 360, 40), 17, UIKit.Gold);
            answerText = TwoLanguages.Create(UIKit.Box("Text", answerBox, 10, 6, 360, 66), 20, UIKit.Paper);
            talk.gameObject.SetActive(false);
            Portrait.Layout(this, FitTalk);
        }

        // ---------------------------------------------------------------- Things in the village

        private void FindPlaces()
        {
            plain = world.Minds[0].GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterials.Last();
            foreach (var (id, at) in Sights)
            {
                var place = new GameObject("Quest: " + id).transform;
                place.SetParent(transform, false);
                place.position = NavMesh.SamplePosition(at, out var ground, 3, NavMesh.AllAreas) ? ground.position : at;
                places[id] = place;
            }
            store = new GameObject("Granary entrance").transform;
            store.SetParent(transform, false);
            places["gathering"] = new GameObject("Village gathering").transform;
            places["gathering"].SetParent(transform, false);
            places["gathering"].position = world.Village.GatheringPoint;
            var entrance = new Vector3(43, 0, -28);
            store.position = NavMesh.SamplePosition(entrance, out var groundAtStore, 2, NavMesh.AllAreas)
                ? groundAtStore.position : entrance;
        }

        private Transform Sack(Transform parent)
        {
            var whole = new GameObject("Sack").transform;
            whole.SetParent(parent, false);
            Part(whole, PrimitiveType.Sphere, new Vector3(0, 0.27f, 0), new Vector3(0.50f, 0.58f, 0.42f), Jute);
            Part(whole, PrimitiveType.Sphere, new Vector3(0, 0.10f, 0), new Vector3(0.52f, 0.22f, 0.44f), Jute);
            Part(whole, PrimitiveType.Cylinder, new Vector3(0, 0.57f, 0), new Vector3(0.12f, 0.05f, 0.12f), new Color(0.45f, 0.30f, 0.16f));
            Part(whole, PrimitiveType.Sphere, new Vector3(0, 0.65f, 0), new Vector3(0.20f, 0.12f, 0.18f), Jute);
            return whole;
        }

        private readonly Dictionary<Color, Material> paints = new();

        private void Part(Transform parent, PrimitiveType kind, Vector3 place, Vector3 size, Color colour)
        {
            if (!paints.TryGetValue(colour, out var paint))
                paints[colour] = paint = new Material(plain) { color = colour, mainTexture = null };
            var part = GameObject.CreatePrimitive(kind);
            DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = place;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = paint;
        }

        private void OnDestroy()
        {
            foreach (var paint in paints.Values)
                Destroy(paint);
        }
    }
}
