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
        private const float VisitWithin = 4, LiftWithin = 1.7f, StoreWithin = 2.6f, AskWithin = 3.2f, AnswerSeconds = 7, FarAway = 24;
        private static readonly Color Jute = new(0.72f, 0.55f, 0.32f), Clay = new(0.70f, 0.47f, 0.30f), Mouth = new(0.16f, 0.09f, 0.06f);
        /// <summary>West of the well, beside the houses. The first one that people can walk to is used.</summary>
        private static readonly Vector3[] StorePlaces = { new(-9.6f, 0, -1.9f), new(-8.4f, 0, -1.4f), new(-5.2f, 0, -1.6f), new(-0.5f, 0, -4.6f) };
        /// <summary>The market, and what counts as another place. The names are texts of story.json.</summary>
        private static readonly (string id, string name, Vector3 at)[] Sights =
        {
            ("market", "questPlaceMarket", new(7, 0, 2.5f)), ("temple", "questPlaceTemple", new(0, 0, 9.4f)),
            ("water", "questPlaceWater", new(-6.5f, 0, 1)), ("houses", "questPlaceHouses", new(-8.5f, 0, -3.2f))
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
        private RectTransform box, askBox, answerBox;
        private readonly List<(RectTransform box, HieroglyphRenderer mark, Image field, TwoLanguages text)> rows = new();
        private readonly List<Image> pieces = new();
        private TwoLanguages piecesText, answerName, answerText;
        private string shown;
        private PersonProfile near, target;
        private float askSide = 1, answerSide = 1;
        private Transform answers;
        private float answersUntil, padSeen;

        internal QuestBook Book { get; private set; }
        /// <summary>How much of the left side the list takes below the panel of the day. 0 while it is hidden.</summary>
        internal float Height => list && list.gameObject.activeSelf ? box.sizeDelta.y + 8 : 0;
        internal bool IsListVisible => list.gameObject.activeSelf;
        internal RectTransform ListBox => box;
        internal Button AskButton { get; private set; }
        internal string AnswerShown => talk.gameObject.activeSelf && answerBox.gameObject.activeSelf ? answerText.English : "";
        internal PersonProfile Owner => owner;
        internal bool Carries => carries;
        internal Vector3 StorePlace => store.position;
        internal Vector3? SackPlace => sack && !carries ? sack.position : (Vector3?)null;
        internal Vector3 PlaceOf(string id) => places[id].position;
        /// <summary>Who the arrow points at while the player asks about the grain.</summary>
        internal Transform AskTarget => target == null ? null : BodyOf(target);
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
                    foreach (var (id, name, _) in Sights)
                        if (Away(places[id].position) < VisitWithin && Book.Step(id == "market" ? "market" : "place", id))
                        {
                            Note(script.Text("questSaw").With(("place", script.Text(name))));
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
                        Note(script.Text("questMind"));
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
            if (stone.Page > 1 || stone.Page == 1 && stone.IsCarved)
                Book.Complete("carving");
            if (stone.HomePage > 0 && (stone.Page > stone.HomePage + 1 || stone.Page == stone.HomePage + 1 && stone.IsCarved))
                Book.Complete("museum");
        }

        // ---------------------------------------------------------------- What comes next

        /// <summary>Sets the goal and the light when a quest is next that the chapter did not have before. False: the chapter goes on as always.</summary>
        internal bool Lead(Chapter chapter)
        {
            string next = Book.Next(chapter)?.Id;
            Destination = null;
            switch (chapter)
            {
                case Chapter.Arrival when next is "market" or "place":
                    // Meryt waits until the player has seen the village.
                    ClosePad();
                    LeadTo(next == "market" ? places["market"] : NearestSight(), next);
                    return true;
                case Chapter.FirstWord when next == "askWater":
                    var meryt = story.Meryt;
                    bool withMeryt = world.Pad.Villager == meryt;
                    story.Aim(withMeryt ? null : meryt.transform, null);
                    story.Goal(!withMeryt ? "open" : meryt.Brain.Now.State == MindState.AwaitingConfirm ? "answer" : "ask");
                    return true;
                case Chapter.WordTravels when next == "carryGrain":
                    return LeadSack();
                case Chapter.EmptyBowl when Book.StateOf("askGrain") == QuestState.Open:
                    bool isTaught = Book.StateOf("teachHungry") != QuestState.Open && Book.StateOf("teachMany") != QuestState.Open;
                    if (world.Pad.IsOpen && !isTaught)
                    {
                        padSeen = Time.time;
                        return false;
                    }
                    // A moment to see how sure Meryt is now, before her pad closes.
                    if (!world.Pad.IsOpen)
                        padSeen = Time.time;
                    if (Time.time - padSeen > 2.5f)
                        ClosePad();
                    ChooseWhomToAsk();
                    LeadTo(AskTarget, "grain");
                    return true;
                case Chapter.WeAreHungry:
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

        private Transform NearestSight() => Sights.Where(sight => sight.id != "market").Select(sight => places[sight.id])
            .OrderBy(place => Away(place.position)).First();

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
            if (owner == null && !ChooseOwner())
            {
                Book.LeaveOut("carryGrain");
                story.Goal("watch");
                return true;
            }
            ClosePad();
            var name = ("who", owner.Name);
            if (!carries)
            {
                LeadTo(sack, "sack", name);
                if (Away(sack.position) < LiftWithin)
                    Lift();
                return true;
            }
            LeadTo(store, "store", name);
            if (Away(store.position) < StoreWithin)
                PutDown();
            return true;
        }

        /// <summary>
        /// Whoever would most like to leave their job now, by what they learned themselves. When everybody near is busy or
        /// asleep, the sack of one of them stands ready all the same.
        /// </summary>
        private bool ChooseOwner()
        {
            var life = world.Residents ? world.Residents.Life : null;
            if (life == null)
                return false;
            bool IsNear(Person person) => Vector3.Distance(world.Residents.BodyOf(person.Id).position, store.position) < FarAway;
            bool IsFree(Person person) => IsNear(person) && !person.Sleeps && person.Doing is not (Doing.Down or Doing.Quarrel or Doing.Help or Doing.Heal);
            Person who = null;
            string wants = "";
            if (life.Policy is LearnedLife learned && (learned.NeedsAHand(life, IsFree) ?? learned.NeedsAHand(life, IsNear) ?? learned.NeedsAHand(life, _ => true)) is { } hand)
                (who, wants) = (hand.person, hand.wants.ToString());
            // Without the learned people the one who is most tired by our own rules.
            who ??= life.People.Where(person => person.Profile.Lives).OrderByDescending(person => IsFree(person) ? 1 + person.Tired : person.Tired).FirstOrDefault();
            if (who == null)
                return false;
            owner = who.Profile;
            sack = Sack(transform);
            sack.name = "Grain sack";
            sack.position = BesideOwner(world.Residents.BodyOf(who.Id).position);
            Note(script.Text("questHand" + wants + (owner.IsWoman ? "Her" : "")).With(("who", Capital(owner.Name))));
            return true;
        }

        /// <summary>A place on the ground that the player can reach, a few steps from the store at least.</summary>
        private Vector3 BesideOwner(Vector3 body)
        {
            var path = new NavMeshPath();
            for (int i = 0; i < 8; i++)
                foreach (var middle in new[] { body, places["market"].position })
                {
                    var spot = middle + Quaternion.Euler(0, 45 * i, 0) * Vector3.back * 1.3f;
                    if (Vector3.Distance(spot, store.position) > 5 && Vector3.Distance(spot, store.position) < FarAway && NavMesh.SamplePosition(spot, out var ground, 0.5f, NavMesh.AllAreas)
                        && NavMesh.SamplePosition(world.Player.position, out var from, 2, NavMesh.AllAreas)
                        && NavMesh.CalculatePath(from.position, ground.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                        return VillagePlaces.Ground(ground.position);
                }
            return places["market"].position;
        }

        private void Lift()
        {
            carries = true;
            var player = world.Player;
            // Across the shoulders.
            sack.SetPositionAndRotation(player.position + Vector3.up * 1.42f - player.forward * 0.20f, player.rotation * Quaternion.Euler(0, 0, 90));
            sack.SetParent(player, true);
            Book.Step("carryGrain", "lift");
            Note(script.Text("questSack"));
            world.PlayOpen();
        }

        private void PutDown()
        {
            carries = false;
            sack.SetParent(transform, true);
            sack.SetPositionAndRotation(VillagePlaces.Ground(store.position + new Vector3(-0.2f, 0, 0.95f)), Quaternion.Euler(0, 20, 0));
            sack = null;
            world.Residents.Life.CarriedByPlayer(world.Residents.Life[owner.Id]);
            // Food is a thank you here. The player has no hunger and no health.
            Note(script.Text(owner.IsWoman ? "questThanksHer" : "questThanks").With(("who", Capital(owner.Name)), ("gift", owner.Sells ?? script.Text("questGift"))));
            world.Sound.Cue("understood");
            Book.Step("carryGrain", "store");
        }

        private static StoryText Capital(StoryText name) => new(char.ToUpperInvariant(name.English[0]) + name.English.Substring(1), name.Arabic);

        // ---------------------------------------------------------------- Questions about the grain

        private Transform BodyOf(PersonProfile person) => person.Lives ? world.Residents ? world.Residents.BodyOf(person.Id) : null
            : world.Village.Society.Agents.FirstOrDefault(agent => agent.Id == person.Id) is { } agent ? world.Village.BodyOf(agent) : null;

        /// <summary>
        /// Everybody who can be asked now. The three of the story without a pad always stand in their places, so there is
        /// somebody left when the others sleep.
        /// </summary>
        private IEnumerable<PersonProfile> WhoCanAnswer() => people.People.Where(person => person.Id is not ("meryt" or "amennakht")
            && !Book.HasStep("askGrain", person.Id) && BodyOf(person)
            && (!person.Lives || world.Residents.Life[person.Id] is { Sleeps: false } one && one.Doing is not (Doing.Down or Doing.Quarrel)));

        private void ChooseWhomToAsk()
        {
            var all = WhoCanAnswer().ToList();
            var nearest = all.OrderBy(person => Away(BodyOf(person).position)).FirstOrDefault();
            // The arrow doesn't jump between two people who are about as far away.
            if (target == null || !all.Contains(target) || nearest != null && Away(BodyOf(nearest).position) < Away(BodyOf(target).position) - 4)
                target = nearest;
        }

        private void Ask()
        {
            if (near == null || !Book.Step("askGrain", near.Id))
                return;
            answers = BodyOf(near);
            answerSide = askSide;
            answersUntil = Time.time + AnswerSeconds;
            answerName.Show(Capital(near.Name));
            answerText.Show(script.Text(AnswerOf(near)));
            Note(script.Text("questAsked").With(("who", near.Name)));
            world.Sound.Cue("understood");
            near = target = null;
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
            bool isInView = story.IsRunning && !story.CoversGame && world.Bar.Now == BottomBar.Mode.Story && !world.Maps.IsOpen && !world.Dashboard.IsOpen
                && !world.Guide.IsReading;
            if (list.gameObject.activeSelf != isInView)
                list.gameObject.SetActive(isInView);
            if (isInView)
                ShowList();
            ShowTalk(isInView && story.Now == Chapter.EmptyBowl && !world.Village.IsFraming);
            world.Bar["mind"].IsGold = isInView && story.IsGoal("mind");
        }

        private void ShowTalk(bool on)
        {
            bool helps = world.Residents && world.Residents.ActButton && world.Residents.ActButton.gameObject.activeInHierarchy;
            var before = near;
            near = null;
            if (on && !helps && Book.StateOf("askGrain") == QuestState.Open)
            {
                // The button stays with one person until they are really gone. It must not jump away under the player's click.
                var all = WhoCanAnswer().ToList();
                near = before != null && all.Contains(before) && Away(BodyOf(before).position) < AskWithin + 1.5f ? before
                    : all.Where(person => Away(BodyOf(person).position) < AskWithin).OrderBy(person => Away(BodyOf(person).position)).FirstOrDefault();
            }
            if (near != null && near != before)
                askSide = SideOf(BodyOf(near));
            bool said = on && answers && Time.time < answersUntil;
            talk.gameObject.SetActive(near != null || said);
            askBox.gameObject.SetActive(near != null);
            answerBox.gameObject.SetActive(said);
            if (near != null)
                Place(askBox, BodyOf(near), askSide, 0);
            if (said)
                Place(answerBox, answers, answerSide, near != null ? 118 : 0);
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
            item.anchoredPosition = new Vector2(Mathf.Clamp(at.x + side * (half + 90), Left + Width + 20 + half, room.x - 330 - half),
                Mathf.Clamp(at.y + up, world.Bar.Top + 160, room.y - 340));
        }

        // ---------------------------------------------------------------- The list

        private void ShowList()
        {
            var quests = Book.Of(story.Now);
            string now = $"{story.Now} {Book.Pieces} " + string.Join(" ", quests.Select(quest => $"{quest.Id}{Book.StateOf(quest.Id)}{Book.StepsOf(quest.Id)}{Book.IsReady(quest.Id)}"));
            if (now == shown)
                return;
            shown = now;
            int count = Mathf.Min(quests.Count, MaxRows);
            float height = HeadHeight + count * RowHeight + PiecesHeight + 8;
            box.sizeDelta = new Vector2(Width, height);
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                row.box.gameObject.SetActive(i < count);
                if (i >= count)
                    continue;
                row.box.anchoredPosition = new Vector2(0, PiecesHeight + 6 + (count - 1 - i) * RowHeight);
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
            list = UIKit.Canvas("Quests", transform, 23, false);
            box = UIKit.Box("List", list.transform, Left, -FromTop, Width, 100);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0, 1);
            UIKit.Fill(box, UIKit.Night);
            var head = UIKit.Box("Head", box, 0, 0, Width, HeadHeight);
            head.anchorMin = head.anchorMax = head.pivot = new Vector2(0, 1);
            var title = script.Text("questTitle");
            var english = UIKit.Text(UIKit.Box("Title", head, 12, 0, 120, HeadHeight), 20, UIKit.Gold, TextAlignmentOptions.MidlineLeft);
            english.text = title.English;
            english.fontStyle = FontStyles.Bold;
            if (world.ArabicFont)
            {
                var arabic = UIKit.Text(UIKit.Box("Arabic title", head, 100, 0, 160, HeadHeight), 18, UIKit.Gold, TextAlignmentOptions.MidlineLeft);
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
            list.gameObject.SetActive(false);
        }

        private void BuildTalk()
        {
            talk = UIKit.Canvas("Questions", transform, 28, true);
            askBox = UIKit.Box("Ask", talk.transform, 0, 0, 250, 54);
            askBox.pivot = Vector2.one / 2;
            AskButton = UIKit.Button(askBox, "", UIKit.Teal);
            AskButton.onClick.AddListener(() => { world.PlayClick(); Ask(); });
            TwoLanguages.Create(UIKit.Box("Caption", askBox, 6, 3, 238, 48), 19, UIKit.Paper).Show(script.Text("questAskGrain"));
            answerBox = UIKit.Box("Answer", talk.transform, 0, 0, 380, 116);
            answerBox.pivot = Vector2.one / 2;
            UIKit.Fill(answerBox, UIKit.Night);
            answerName = TwoLanguages.Create(UIKit.Box("Name", answerBox, 10, 72, 360, 40), 17, UIKit.Gold);
            answerText = TwoLanguages.Create(UIKit.Box("Text", answerBox, 10, 6, 360, 66), 20, UIKit.Paper);
            talk.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- Things in the village

        private void FindPlaces()
        {
            plain = world.Minds[0].GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterials.Last();
            foreach (var (id, _, at) in Sights)
            {
                var place = new GameObject("Quest: " + id).transform;
                place.SetParent(transform, false);
                place.position = NavMesh.SamplePosition(at, out var ground, 3, NavMesh.AllAreas) ? ground.position : at;
                places[id] = place;
            }
            store = new GameObject("Grain store").transform;
            store.SetParent(transform, false);
            store.position = VillagePlaces.Ground(StorePlaces.FirstOrDefault(HasRoom) is var room && room != default ? room : places["market"].position);
            // Two clay bins with a small door, and some sacks. Nothing here has a collider, so nobody gets stuck.
            foreach (var (x, z, size) in new[] { (-0.75f, -0.35f, 1f), (0.65f, -0.45f, 0.82f) })
            {
                Part(store, PrimitiveType.Cylinder, new Vector3(x, 0.55f * size, z), new Vector3(1.25f, 0.55f, 1.25f) * size, Clay);
                Part(store, PrimitiveType.Sphere, new Vector3(x, 1.08f * size, z), new Vector3(1.25f, 1.1f, 1.25f) * size, Clay);
                Part(store, PrimitiveType.Cube, new Vector3(x, 0.34f * size, z + 0.60f * size), new Vector3(0.34f, 0.40f, 0.08f) * size, Mouth);
            }
            foreach (var at in new[] { new Vector3(-0.05f, 0, 0.35f), new Vector3(1.35f, 0, 0.25f) })
                Sack(store).localPosition = at;
        }

        /// <summary>True when people can stand around it and walk there from the well.</summary>
        private bool HasRoom(Vector3 place)
        {
            var path = new NavMeshPath();
            return NavMesh.SamplePosition(place, out var middle, 0.6f, NavMesh.AllAreas) && NavMesh.SamplePosition(story.Meryt.Home, out var well, 2, NavMesh.AllAreas)
                && NavMesh.CalculatePath(well.position, middle.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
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
