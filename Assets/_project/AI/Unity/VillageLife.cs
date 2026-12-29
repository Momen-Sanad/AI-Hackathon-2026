using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EgyptianVillage;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Shows the simulation of <see cref="VillageSociety"/> in the village: a label with what everybody does and why, and
    /// the walk to the gathering point of those who stop working. It decides nothing itself.
    /// </summary>
    [DefaultExecutionOrder(100)]
    internal sealed class VillageLife : MonoBehaviour
    {
        /// <summary>Who plays whom. Meryt and Amennakht have a mind in the scene already.</summary>
        private static readonly Dictionary<string, string> People = new()
        {
            ["tomb_worker"] = "West Lane Resident",
            ["water_carrier"] = "Water Carrier",
            ["gardener"] = "Temple Attendant"
        };

        /// <summary>Beside the well, and with the places of the chapters in front of the temple.</summary>
        private static readonly Vector3 AtTheWell = new(-0.2f, 0, -2.6f), AtTheTemple = new(-0.6f, 0, 6.4f);
        private const float RingRadius = 1.8f;
        private const float CloseSize = 4.8f, AwayFromVillage = 25;
        private const float DaySeconds = 3;
        private const float TitleSeconds = 9;
        private const float MetresPerPixel = 0.0085f;

        private readonly List<Member> members = new();
        private AIWorld world;
        private Transform middle;
        private Vector3 gatheringPoint = AtTheWell;
        private DayTimeHudController clock;
        private ResourceMetersController meters;
        private RectTransform stripBox;
        private int clockDay;
        private Canvas strip;
        private TMP_Text stripText;
        private CanvasGroup title;
        private Coroutine ending;
        private bool late;
        private bool prepared;
        private bool hasEnded;
        private Vector3 framedAt;

        internal VillageSociety Society { get; private set; }
        internal string StripText => strip.gameObject.activeSelf ? stripText.text : "";
        /// <summary>How far down from the top the day's line reaches, in canvas units, or 0 while it is hidden.</summary>
        internal float StripBottom => strip.gameObject.activeSelf ? stripBox.sizeDelta.y - stripBox.anchoredPosition.y : 0;
        internal bool IsTitleVisible => title.alpha > 0.5f;
        internal bool Arrived => members.Where(member => member.Agent.OnStrike && member.Body)
            .All(member => !member.Body.IsWalking);
        internal string LabelOf(string id) => members.First(member => member.Agent.Id == id).Text.text;

        /// <summary>Free play only: the learned villagers decide. The story always belongs to our own.</summary>
        internal bool LearnedDecide
        {
            get => Society?.Learned is { Decide: true };
            set
            {
                if (Society?.Learned == null || world.Story.IsRunning)
                    return;
                Society.Learned.Decide = value;
                strip.gameObject.SetActive(true);
                Refresh();
            }
        }

        /// <summary>The hour on the clock, as a share of the day. -1 without a clock. A guest takes the host's.</summary>
        internal float Hour
        {
            get => clock ? clock.NormalizedDayProgress : -1;
            set
            {
                if (clock)
                    clock.SetDayProgress(value);
            }
        }

        /// <summary>True when the grain, the wage of the village, does not come.</summary>
        internal bool RationsLate
        {
            get => late;
            set
            {
                late = value;
                strip.gameObject.SetActive(true);
                Refresh();
            }
        }

        private sealed class Member
        {
            public Agent Agent;
            public Transform Place;
            public VillagerBody Body;
            public VillagerMind Mind;
            public Vector3 Home;
            public Canvas Label;
            public TMP_Text Text;
            public bool Gathers;
            public bool IsShort;
            /// <summary>What this villager can say with the player's signs.</summary>
            public RectTransform Sentence;
            public List<string> Said = new();
        }

        public static VillageLife Create(AIWorld world)
        {
            var life = new GameObject("Village life").AddComponent<VillageLife>();
            life.transform.SetParent(world.transform, false);
            life.world = world;
            life.BuildScreen();
            Portrait.Layout(life, life.WriteStrip);
            return life;
        }

        private void Start()
        {
            middle = new GameObject("Gathering point").transform;
            middle.SetParent(transform, false);
            gatheringPoint = world.Tuning.Features.ChapterPlaces && HasRoom(AtTheTemple) ? AtTheTemple : AtTheWell;
            middle.position = gatheringPoint;
            clock = FindFirstObjectByType<DayTimeHudController>();
            clockDay = clock ? clock.CurrentDay : 0;
            meters = FindFirstObjectByType<ResourceMetersController>();
            var speakers = FindObjectsByType<GlyphSpeechVillager>(FindObjectsSortMode.None);
            var brains = new List<VillagerBrain>();
            foreach (var profile in world.Profiles.Where(profile => profile.Society != null))
            {
                var mind = world.Minds.FirstOrDefault(item => item.Brain.Profile.Id == profile.Id);
                brains.Add(mind ? mind.Brain : new VillagerBrain(world.Tuning, profile, world.Concepts));
            }
            Society = new VillageSociety(world.Tuning, brains);
            if (world.Tuning.Features.LearnedVillagers)
                Society.Learned = new LearnedNeighbours(AIData.LoadLearned());
            foreach (var agent in Society.Agents)
            {
                var mind = world.Minds.FirstOrDefault(item => item.Brain == agent.Mind);
                var speaker = mind ? null : speakers.FirstOrDefault(item => item.DisplayName == People[agent.Id]);
                var body = mind ? mind.GetComponent<VillagerBody>() : speaker ? speaker.Body : null;
                var member = new Member { Agent = agent, Mind = mind, Body = body, Place = body ? body.transform : null };
                if (body)
                    member.Home = body.transform.position;
                BuildLabel(member);
                members.Add(member);
            }
            Society.Changed += Refresh;
            ShowMeters();
        }

        /// <summary>True when all five can stand there and walk there. Somebody may move a wall in the scene.</summary>
        private static bool HasRoom(Vector3 place)
        {
            var path = new NavMeshPath();
            for (int i = 0; i < 5; i++)
            {
                float angle = 2 * Mathf.PI * i / 5;
                var stand = place + new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * RingRadius;
                if (!NavMesh.SamplePosition(stand, out var ground, 0.6f, NavMesh.AllAreas)
                    || !NavMesh.SamplePosition(AtTheWell, out var well, 1, NavMesh.AllAreas)
                    || !NavMesh.CalculatePath(well.position, ground.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                    return false;
            }
            return true;
        }

        /// <summary>Where a villager of the simulation is in the village, or null.</summary>
        internal Transform BodyOf(Agent agent) => members.FirstOrDefault(member => member.Agent == agent)?.Place;

        /// <summary>True while a saved game comes back. Then everybody is at once where they were.</summary>
        private bool settles;

        /// <summary>Those who are on strike stand together already.</summary>
        internal void Settle(System.Action restore)
        {
            settles = true;
            restore();
            settles = false;
        }

        /// <summary>The team's two meters show the simulation. They never change it.</summary>
        private void ShowMeters()
        {
            if (!meters)
                return;
            meters.SetGrammery((float)Society.Granary * meters.MaxGrammery);
            meters.SetMaat((float)Society.Maat * meters.MaxMaat);
        }

        /// <summary>In the story, <see cref="StoryDays"/> lets the days pass. This shows the day that has come.</summary>
        internal void ShowDay()
        {
            if (clock)
                clock.SetDayAndTime(Society.Day + 1, 0.08f);
            clockDay = clock ? clock.CurrentDay : 0;
            if (world.Residents && world.Residents.Night)
                world.Residents.Night.Pass();
            strip.gameObject.SetActive(true);
            Refresh();
            FrameVillage();
        }

        /// <summary>Closer to those who stand together, until the last one has arrived.</summary>
        internal IEnumerator ShowGathering()
        {
            if (IsFraming)
                // With room for their signs above them.
                yield return world.Pad.CloseIn(gatheringPoint + (world.Story.Rising ? 1.3f : 0) * Vector3.up, CloseSize, 2);
            for (float end = Time.time + 16; !Arrived && Time.time < end;)
                yield return null;
        }

        /// <summary>One day passes, for the village and for the clock on the screen.</summary>
        /// <param name="byItself">The night has ended and nobody pressed the button, so the camera stays with the player.</param>
        internal void NextDay(bool byItself = false)
        {
            if (clock)
                clock.NextDay();
            clockDay = clock ? clock.CurrentDay : 0;
            Live(byItself);
        }

        /// <summary>
        /// A shortcut for the live demo: the village on the evening before the first villager stops working. Meryt and
        /// Amennakht get "hungry" and "many" if the player has not taught them. Everything after that is their own choice.
        /// </summary>
        internal void PrepareStrike()
        {
            world.Pad.Close();
            world.Spreading.Cancel();
            if (world.Experience.IsInLibrary)
                world.Experience.Switch();
            Restart();
            foreach (string id in new[] { "meryt", "amennakht" })
            foreach (var (word, sign) in new[] { ("hungry", SeedGlyphs.Figure), ("many", SeedGlyphs.ThreeBars) })
            {
                var agent = Society.Find(id);
                for (int lesson = 0; lesson < 3 && !Society.Knows(agent, word); lesson++)
                    agent.Mind.Lexicon.Teach(sign, word);
            }
            // A copy of the village shows on which day the first one joins. The real one stops the day before.
            var copy = Copy();
            int quiet = 0;
            while (quiet < 20 && copy.NextDay(false).Joined.Count == 0)
                quiet++;
            late = prepared = true;
            for (int day = 0; day < quiet; day++)
                Society.NextDay(false);
            if (clock)
                clock.SetDayAndTime(1 + quiet, 0.08f);
            clockDay = clock ? clock.CurrentDay : 0;
            strip.gameObject.SetActive(true);
            Refresh();
            FrameVillage();
        }

        private VillageSociety Copy()
        {
            var brains = Society.Agents.Select(agent =>
            {
                var brain = new VillagerBrain(world.Tuning, agent.Mind.Profile, world.Concepts);
                foreach (string word in new[] { "hungry", "many" })
                    if (Society.Knows(agent, word))
                        for (int lesson = 0; lesson < 3; lesson++)
                            brain.Lexicon.Teach(word == "hungry" ? SeedGlyphs.Figure : SeedGlyphs.ThreeBars, word);
                return brain;
            });
            return new VillageSociety(world.Tuning, brains.ToList());
        }

        /// <summary>After the story: the grain comes again, and the days pass until nobody has a reason to sit at the temple.</summary>
        internal void PayWages(int atLeast = 3)
        {
            late = prepared = hasEnded = false;
            for (int day = 0; day < 14 && (day < atLeast || Society.Joined > 0); day++)
                Society.NextDay(true);
            if (clock)
            {
                clock.GoOnForever();
                clock.SetDayAndTime(Society.Day + 1, 0.08f);
            }
            clockDay = clock ? clock.CurrentDay : 0;
            ReleaseFrame();
            strip.gameObject.SetActive(false);
        }

        internal void Restart()
        {
            if (Society == null)
                return;
            if (ending != null)
                StopCoroutine(ending);
            ending = null;
            title.alpha = 0;
            late = prepared = hasEnded = false;
            if (clock)
                clock.SetDayAndTime(1, 0.08f);
            clockDay = clock ? clock.CurrentDay : 0;
            if (Society.Learned != null)
                Society.Learned.Decide = false;
            Society.Reset();
            foreach (var agent in Society.Agents)
                if (world.Minds.All(mind => mind.Brain != agent.Mind))
                    agent.Mind.Reset();
            ReleaseFrame();
            strip.gameObject.SetActive(false);
        }

        private void Live(bool byItself = false)
        {
            // Whoever stays after the story lives there. The numbers belong to the demo.
            strip.gameObject.SetActive(!world.Story.IsStaying);
            Society.NextDay(!late);
            // Paid again: the next strike gets its own ending.
            hasEnded &= Society.Joined > 0;
            if (Society.IsStrike && !hasEnded && ending == null)
                ending = StartCoroutine(FollowStrike());
            else if (ending == null && !byItself && !world.Story.IsStaying)
                FrameVillage();
        }

        /// <summary>
        /// From here on the days pass by themselves, until a day on which nobody else joins. Who joins, and when, is still
        /// up to each of them.
        /// </summary>
        private IEnumerator FollowStrike()
        {
            world.Pad.Close();
            FrameVillage();
            int joined;
            do
            {
                joined = Society.Joined;
                yield return new WaitForSeconds(DaySeconds);
                if (joined == Society.Agents.Count)
                    break;
                if (clock)
                    clock.NextDay();
                clockDay = clock ? clock.CurrentDay : 0;
                Society.NextDay(!late);
            } while (Society.Joined > joined);
            yield return world.Pad.CloseIn(gatheringPoint, CloseSize, 2);
            float giveUp = Time.time + 14;
            while (!Arrived && Time.time < giveUp)
                yield return null;
            hasEnded = true;
            if (Society.IsStrike)
            {
                yield return Fade(1);
                yield return new WaitForSeconds(TitleSeconds);
                yield return Fade(0);
            }
            ReleaseFrame();
            ending = null;
        }

        /// <summary>Shows everybody who lives here, and the place where they gather. Walking lets go of the picture.</summary>
        private void FrameVillage()
        {
            if (world.Pad.IsOpen || world.Spreading.IsRunning)
                return;
            var places = members.Where(member => member.Place).Select(member => member.Home).Append(gatheringPoint).ToList();
            // Whoever is far off, as in the residential district, would lose sight of themselves.
            if (world.Player && places.All(place => Vector3.Distance(place, world.Player.position) > AwayFromVillage))
                return;
            IsFraming = true;
            framedAt = world.Player ? world.Player.position : Vector3.zero;
            // In the story the name of whoever stands beside the player would cover what the others do.
            if (world.Story.IsRunning)
                ShowNames(false);
            world.Pad.FramePlaces(places);
        }

        internal bool IsFraming { get; private set; }

        /// <summary>Portrait: those on strike stand in a row under the news of the day, where the lists of the quests are.</summary>
        internal bool IsRowUp => Portrait.IsOn && world.Story.Rising
            && members.Count(member => member.IsShort && member.Label.gameObject.activeSelf) > 1;
        /// <summary>Where the strike gathers.</summary>
        internal Vector3 GatheringPoint => gatheringPoint;

        /// <summary>After a close look: the whole village again, as on every day.</summary>
        internal void Reframe()
        {
            ReleaseFrame();
            FrameVillage();
        }

        internal void ReleaseFrame()
        {
            if (!IsFraming)
                return;
            IsFraming = false;
            if (world.Pad.IsOpen)
                return;
            ShowNames(true);
            world.Pad.ReleaseMeetingFrame();
        }

        private void ShowNames(bool on)
        {
            if (world.Player && world.Player.TryGetComponent<VillageInteractionUI>(out var player) && player.enabled != on)
                player.enabled = on;
        }

        private IEnumerator Fade(float to)
        {
            while (!Mathf.Approximately(title.alpha, to))
            {
                title.alpha = Mathf.MoveTowards(title.alpha, to, Time.deltaTime);
                yield return null;
            }
        }

        private void Refresh()
        {
            if (Society == null)
                return;
            ShowMeters();
            WriteStrip();
            stripText.color = Society.IsStrike ? UIKit.Gold : UIKit.Paper;
            foreach (var member in members)
                Follow(member);
        }

        private void WriteStrip()
        {
            if (Society == null)
                return;
            string rations = Society.DaysLate == 0 ? late ? "not here yet" : "on time"
                : late ? $"{Society.DaysLate} {(Society.DaysLate == 1 ? "day" : "days")} late" : "arrive tomorrow";
            // Upright there is room for one short line: the lists begin right under it. A phone has no F12 either.
            stripText.text = Portrait.IsOn
                ? $"Day {Society.Day + 1}  |  Rations: <b>{rations}</b>  |  On strike: <b>{Society.Joined} of {Society.Agents.Count}</b>"
                    + (LearnedDecide ? "  |  RL" : "")
                : $"Day {Society.Day + 1}   |   Grain rations (wages): <b>{rations}</b>   |   "
                    + $"On strike: <b>{Society.Joined} of {Society.Agents.Count}</b>" + (prepared ? "   |   prepared with F12" : "")
                    + (LearnedDecide ? "\n<size=80%>RL villagers, trained on 40,000 simulated games</size>" : "");
        }

        private void Write(Member member)
        {
            var agent = member.Agent;
            if (agent.Chosen is { } choice)
            {
                string what = choice.Action switch
                {
                    AgentAction.Work => "Works",
                    AgentAction.ShareFood => "Shares bread",
                    AgentAction.Borrow => "Borrows grain from " + Society.Find(choice.Target).Called,
                    AgentAction.Complain => "Complains",
                    _ => "On strike"
                };
                member.Text.text = $"<b>{agent.Name}</b>\n{what}" + (member.IsShort || member.Said.Count > 0 ? "" : $": {choice.Reason}");
                member.Text.color = agent.OnStrike ? UIKit.Gold : UIKit.Paper;
            }
            else
                member.Text.text = "";
        }

        /// <summary>
        /// The signs with which a striker knows "many" and "hungry", side by side. They come from what this villager
        /// believes, so somebody who knows only one of the words shows only that one. It is a picture of what they know and
        /// not a model of grammar.
        /// </summary>
        private void ShowSentence(Member member)
        {
            var agent = member.Agent;
            bool speaks = world.Tuning.Features.StrikeSentence && world.Story.IsRunning && agent.OnStrike;
            var words = speaks ? new[] { "many", "hungry" }.Where(word => Society.Knows(agent, word))
                .Select(word => (word, sign: world.Spreading.Transmission.SignFor(agent.Mind, word)))
                .Where(item => item.sign != null).ToList() : new List<(string word, string sign)>();
            var said = words.Select(item => item.word + ":" + item.sign).ToList();
            if (said.Count > 0 && said.SequenceEqual(member.Said) || said.Count == 0 && !member.Sentence)
                return;
            member.Said = said;
            if (member.Sentence)
                Destroy(member.Sentence.gameObject);
            member.Sentence = null;
            Resize(member);
            Write(member);
            if (words.Count == 0)
                return;
            float width = SizeOf(member).x;
            member.Sentence = UIKit.Box("Sentence", member.Label.transform, 0, SizeOf(member).y - SentenceHeight, width, SentenceHeight);
            UIKit.Fill(member.Sentence, UIKit.Paper);
            const float size = 38;
            bool isWide = words.Count > 1 && !member.IsShort;
            for (int i = 0; i < words.Count; i++)
                StoryUI.Sign(member.Sentence, width / 2 + (i - words.Count / 2f) * (size + 14) + 7, 43, size, UIKit.TeachBlue,
                    GlyphTemplateFile.FitToBox(world.DisplayDrawing(words[i].sign)), 6);
            var concept = world.Concept(words[0].word);
            var meaning = words.Count > 1 ? world.StoryTexts.Text("sentence") : new StoryText(concept.English, concept.Arabic);
            var english = UIKit.Text(UIKit.Box("English", member.Sentence, 4, 21, width - 8, 22), 16, UIKit.Ink, TextAlignmentOptions.Center);
            english.enableAutoSizing = true;
            english.fontSizeMin = 11;
            english.fontSizeMax = 16;
            english.text = isWide ? $"many + hungry = <b>{meaning.English}</b>" : $"<b>{meaning.English}</b>";
            if (!world.ArabicFont)
                return;
            var arabic = UIKit.Text(UIKit.Box("Arabic", member.Sentence, 4, 0, width - 8, 22), 15, UIKit.Ink, TextAlignmentOptions.Center);
            arabic.font = world.ArabicFont;
            arabic.text = ArabicText.ToVisual(meaning.Arabic);
        }

        private const float SentenceHeight = 84;

        /// <summary>Those who stand together need small labels.</summary>
        private static Vector2 SizeOf(Member member) => member.Said.Count > 0
            ? new Vector2(member.IsShort ? 150 : 236, 54 + SentenceHeight) : member.IsShort ? new Vector2(150, 54) : new Vector2(300, 64);

        private static void Resize(Member member)
        {
            var size = SizeOf(member);
            ((RectTransform)member.Label.transform).sizeDelta = size;
            member.Text.rectTransform.offsetMax = new Vector2(-6, member.Said.Count > 0 ? -SentenceHeight - 6 : -6);
        }

        /// <summary>True while a striker shows "We are hungry" in signs.</summary>
        internal bool ShowsSigns => members.Any(member => member.Said.Count > 0);

        /// <summary>The words above a striker, for the check.</summary>
        internal IReadOnlyList<string> SaidBy(string id) => members.First(member => member.Agent.Id == id).Said;

        private void Follow(Member member)
        {
            Write(member);
            ShowSentence(member);
            var agent = member.Agent;
            if (agent.OnStrike == member.Gathers || !member.Body)
                return;
            member.Gathers = agent.OnStrike;
            if (agent.OnStrike && !settles)
                world.Sound.CueInTurn("joins_strike");
            var goal = member.Home;
            if (agent.OnStrike)
            {
                float angle = 2 * Mathf.PI * members.IndexOf(member) / members.Count;
                goal = gatheringPoint + new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * RingRadius;
            }
            if (member.Mind)
                member.Mind.Home = goal;
            member.Body.LookAt = agent.OnStrike ? middle : null;
            if (settles)
                member.Body.Warp(goal);
            else
                member.Body.WalkTo(goal, 0);
        }

        private void LateUpdate()
        {
            // Whoever walks on wants to see where they go.
            if (IsFraming && ending == null && world.Player && Vector3.Distance(world.Player.position, framedAt) > 0.5f)
                ReleaseFrame();
            // The team's clock also has a key and a button for the next day.
            if (clock && clock.CurrentDay != clockDay)
            {
                bool forward = clock.CurrentDay > clockDay;
                clockDay = clock.CurrentDay;
                // In the story the days have their own button.
                if (forward && Society != null && !world.Story.IsRunning)
                    Live();
            }
            // The story has its goal where the strip usually is.
            bool upright = Portrait.IsOn;
            stripBox.anchoredPosition = new Vector2(0, upright ? -Portrait.StripTop
                : world.Story.IsRunning ? -134 - TextSize.UnderGoal : -102);
            // Upright it ends above the lists, and the lesson needs the whole upper part.
            stripBox.sizeDelta = upright ? new Vector2(624, 42)
                : new Vector2(world.Story.IsRunning ? 780 : 860, LearnedDecide ? 64 : 40);
            stripText.fontSizeMin = upright ? 16 : 14;
            strip.enabled = !world.Story.CoversGame && !((world.Story.IsRunning || upright) && world.Pad.IsOpen);
            foreach (var member in members)
            {
                // Those who stand together need small labels.
                bool gathered = member.Gathers && !member.Body.IsWalking;
                if (gathered != member.IsShort)
                {
                    member.IsShort = gathered;
                    // The signs are placed for the size of the label, so they are laid out again.
                    member.Said = new List<string>();
                    Resize(member);
                    Write(member);
                    ShowSentence(member);
                }
                // Above a villager who speaks or thinks, the label would be in the way.
                bool visible = member.Place && member.Text.text.Length > 0 && !world.Pad.IsOpen && strip.gameObject.activeSelf
                    && !(member.Mind && member.Mind.Bubble.IsVisible);
                member.Label.gameObject.SetActive(visible);
                // The same size on the screen from near and from far.
                if (visible)
                    member.Label.transform.localScale = Vector3.one * (2 * world.View.orthographicSize / (Portrait.IsOn ? Portrait.Room.y : 900));
                if (visible)
                    UIKit.FaceCamera(member.Label, world.View, member.Place.position + Vector3.up * 2.1f,
                        member.Mind ? member.Mind.Overlay.VisibleHeight : 0);
                if (visible)
                    KeepBelowTheStrip(member);
            }
            if (world.Story.IsRunning && world.Story.Rising)
            {
                StandInARow();
                KeepLabelsApart();
            }
        }

        /// <summary>Those who stand together hold their signs side by side, so that nobody covers a name or a face.</summary>
        private void StandInARow()
        {
            Vector3 right = world.View.transform.right, up = world.View.transform.up;
            var row = members.Where(member => member.IsShort && member.Label.gameObject.activeSelf)
                .OrderBy(member => Vector3.Dot(member.Place.position, right)).Select(member => (RectTransform)member.Label.transform).ToList();
            if (row.Count < 2)
                return;
            float step = row.Max(label => label.rect.width * label.localScale.x) * 1.05f;
            float middleOfRow = row.Average(label => Vector3.Dot(label.position, right)), height = row.Max(label => Vector3.Dot(label.position, up));
            if (Portrait.IsOn)
            {
                // Five do not fit side by side, so all become smaller, and the row stays on the screen.
                float wide = 2 * world.View.orthographicSize * world.View.aspect * 0.98f;
                float shrink = Mathf.Min(1, wide / (step * row.Count));
                // Where there is height for it, two rows keep the letters as large as they are.
                float tall = row.Max(label => label.rect.height * label.localScale.y) * 1.05f;
                float top = Vector3.Dot(world.View.transform.position, up)
                    + (2 * Mathf.Min(world.Story.RoomBelowTheGoal, UnderTheStrip) - 1) * world.View.orthographicSize;
                int lower = (row.Count + 1) / 2;
                if (shrink < 0.95f && step * (lower + 0.5f) <= wide && height + 2 * tall <= top)
                {
                    float reach = (wide - step * (row.Count - 1) / 2 - step) / 2, screen = Vector3.Dot(world.View.transform.position, right);
                    middleOfRow = Mathf.Clamp(middleOfRow, screen - reach, screen + reach);
                    // From left to right they take turns, below and above, so nobody's label goes far away.
                    for (int i = 0; i < row.Count; i++)
                        row[i].position += right * (middleOfRow + (i - (row.Count - 1) / 2f) * step / 2 - Vector3.Dot(row[i].position, right))
                            + up * (height + i % 2 * tall - Vector3.Dot(row[i].position, up));
                    return;
                }
                foreach (var label in row)
                    label.localScale *= shrink;
                step *= shrink;
                float centre = Vector3.Dot(world.View.transform.position, right), room = (wide - step * row.Count) / 2;
                middleOfRow = Mathf.Clamp(middleOfRow, centre - room, centre + room);
            }
            for (int i = 0; i < row.Count; i++)
                row[i].position += right * (middleOfRow + (i - (row.Count - 1) / 2f) * step - Vector3.Dot(row[i].position, right)) + up * (height - Vector3.Dot(row[i].position, up));
        }

        /// <summary>
        /// People who pass each other would hide each other's words. In the order of the members, a label that covers
        /// one before it goes on top of it, or under all of them when there is no more room.
        /// </summary>
        private void KeepLabelsApart()
        {
            var up = world.View.transform.up;
            float tall = 2 * world.View.orthographicSize, limit = world.Story.RoomBelowTheGoal;
            // Upright the strip stands below the goal.
            if (Portrait.IsOn && strip.enabled)
                limit = Mathf.Min(limit, UnderTheStrip);
            var placed = new List<Rect>();
            foreach (var member in members.Where(member => member.Label.gameObject.activeSelf).OrderBy(member => member.IsShort ? 0 : 1))
            {
                var label = (RectTransform)member.Label.transform;
                var box = OnScreen(label);
                if (!member.IsShort && placed.Any(other => other.Overlaps(box)))
                {
                    var near = placed.Where(other => other.xMin < box.xMax && other.xMax > box.xMin).OrderBy(other => other.yMin).ToList();
                    const float gap = 0.006f;
                    float bottom = box.yMin;
                    foreach (var other in near)
                        if (bottom < other.yMax && bottom + box.height > other.yMin)
                            bottom = other.yMax + gap;
                    if (bottom + box.height > limit)
                        bottom = near[0].yMin - gap - box.height;
                    label.position += up * ((bottom - box.yMin) * tall);
                    box.y = bottom;
                }
                placed.Add(box);
            }
        }

        private Rect OnScreen(RectTransform label)
        {
            Vector2 low = world.View.WorldToViewportPoint(label.TransformPoint(label.rect.min)), high = world.View.WorldToViewportPoint(label.TransformPoint(label.rect.max));
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        /// <summary>For the check: true when no label covers another one, also not of those who walk.</summary>
        internal bool AllLabelsAreApart
        {
            get
            {
                var boxes = members.Where(member => member.Label.gameObject.activeSelf).Select(member => OnScreen((RectTransform)member.Label.transform)).ToList();
                return boxes.All(box => boxes.Count(other => other.Overlaps(box)) == 1);
            }
        }

        /// <summary>For the check: true when no label of those who stand together covers another one.</summary>
        internal bool LabelsAreApart
        {
            get
            {
                var boxes = members.Where(member => member.IsShort && member.Label.gameObject.activeSelf).Select(member =>
                {
                    var label = (RectTransform)member.Label.transform;
                    Vector2 low = world.View.WorldToViewportPoint(label.TransformPoint(label.rect.min)), high = world.View.WorldToViewportPoint(label.TransformPoint(label.rect.max));
                    return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
                }).ToList();
                return boxes.All(box => boxes.Count(other => other.Overlaps(box)) == 1);
            }
        }

        /// <summary>The strip's lower edge, as a share of the screen's height.</summary>
        private float UnderTheStrip => 1 + (stripBox.anchoredPosition.y - stripBox.sizeDelta.y - 4) / (Portrait.IsOn ? Portrait.Room.y : 900);

        /// <summary>A tall label of somebody near the top of the screen would hide its signs behind the strip.</summary>
        private void KeepBelowTheStrip(Member member)
        {
            float limit = UnderTheStrip;
            var label = (RectTransform)member.Label.transform;
            float over = world.View.WorldToViewportPoint(label.TransformPoint(0, label.rect.yMax, 0)).y - limit;
            // Somebody who is above the strip, or outside the picture, stays there.
            if (over > 0 && world.View.WorldToViewportPoint(member.Place.position).y < limit)
                label.position -= world.View.transform.up * (over * 2 * world.View.orthographicSize);
        }

        private void BuildLabel(Member member)
        {
            member.Label = UIKit.WorldCanvas($"{member.Agent.Name}'s day", transform, new Vector2(300, 64), MetresPerPixel);
            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Background", member.Label.transform)), UIKit.Night);
            member.Text = UIKit.Text(UIKit.Stretch(UIKit.Rect("Text", member.Label.transform), 6), 21, UIKit.Paper,
                TextAlignmentOptions.Center);
            member.Text.enableAutoSizing = true;
            member.Text.fontSizeMin = 12;
            member.Text.fontSizeMax = 21;
            member.Text.text = "";
            member.Label.gameObject.SetActive(false);
        }

        private void BuildScreen()
        {
            strip = UIKit.Canvas("Village day", transform, 30, false);
            var box = stripBox = UIKit.Box("Day", strip.transform, 0, -102, 860, 40);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 1);
            UIKit.Fill(box, UIKit.Night);
            stripText = UIKit.Text(UIKit.Stretch(UIKit.Rect("Text", box), 6), 21, UIKit.Paper, TextAlignmentOptions.Center);
            stripText.enableAutoSizing = true;
            stripText.fontSizeMin = 14;
            stripText.fontSizeMax = 21;
            strip.gameObject.SetActive(false);

            var canvas = UIKit.Canvas("Closing title", transform, 60, false);
            title = canvas.gameObject.AddComponent<CanvasGroup>();
            title.blocksRaycasts = false;
            var band = UIKit.Box("Band", canvas.transform, 0, 238, 0, 106);
            band.anchorMax = Vector2.right;
            band.sizeDelta = new Vector2(0, 106);
            UIKit.Fill(band, new Color(0.05f, 0.03f, 0.02f, 0.92f));
            var text = UIKit.Text(UIKit.Stretch(UIKit.Rect("Text", band), 6), 36, UIKit.Gold, TextAlignmentOptions.Center);
            text.text = "<b>c. 1157 BCE. The first recorded strike in history.</b>\n<size=60%>The grain rations, their wages, were late.</size>";
            title.alpha = 0;
            Portrait.Layout(title, () =>
            {
                band.sizeDelta = new Vector2(0, Portrait.IsOn ? 200 : 106);
                text.textWrappingMode = Portrait.IsOn ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            });
        }

        private void OnDestroy()
        {
            if (Society != null)
                Society.Changed -= Refresh;
        }
    }
}
