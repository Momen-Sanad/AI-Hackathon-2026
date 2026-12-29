using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EgyptianVillage;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The game from its beginning to its end. It connects what is there already: the pad, the lessons, the walk from one
    /// villager to another and the village's own days. It never makes a villager know or do anything; only the
    /// presenter's shortcut, Ctrl + Right Arrow, teaches a word by itself, and then the record leaves it out.
    /// </summary>
    internal sealed partial class StoryMode : MonoBehaviour
    {
        internal enum Opening { Title, Story, FreePlay }

        /// <summary>On Normal the first one stops on day 5.</summary>
        private const int DaysBeforeTheFirst = 3;
        private const float StayGoalSeconds = 25;
        private const string Water = "water", Hungry = "hungry", Many = "many";
        private const float CardSeconds = 2.8f, TextSeconds = 7, HintSeconds = 40, SignSeconds = 4.5f;
        /// <summary>The museum, and the sign that the student touches.</summary>
        private const int FilmCards = 2;
        private const float MeetDistance = 2.4f, GreetDistance = 5.5f, HouseDistance = 5;
        /// <summary>The first villager on the way from the gate.</summary>
        private const string FirstVoice = "West Lane Resident";

        /// <summary>What the scene opens with. A new start keeps the choice, and the checks of the free game set it.</summary>
        internal static Opening Next = Opening.Title;
        /// <summary>The chapter that the next game starts with. The ones before it are prepared, as the shortcut does.</summary>
        private static Chapter nextChapter = Chapter.Title;

        private AIWorld world;
        private StoryScript script;
        private StoryProgress progress;
        private StoryDays days;
        private JournalLuck random;
        private VillagerMind meryt, amennakht;
        private Vector3 scribeHome, waterHome;
        private ConceptObject libraryWater;
        /// <summary>What else lies there during the lesson, so that the sign can be read wrong.</summary>
        private readonly List<GameObject> libraryOthers = new();
        internal bool AtGathering { get; set; }
        private CinemachineCamera titleShot;
        private Quaternion titleTurn;
        private bool hasBegun, freePlay, skip, isPassing, hasGreeted, arrivedLate, autoLesson, inCard;
        private string goalKey;
        private bool mindsAsked;
        private float goalSince, checkAt;
        private double waterBelief, hisBelief;
        private int meetings;
        private bool stuck;
        private Coroutine passing;
        private Light sun;
        private Color daylight;
        /// <summary>The colour of the day as far as the story changes it. The night comes on top of that.</summary>
        internal Color Sunlight { get; private set; }
        private float lessonOverAt;
        private PapyrusReader reader;
        private Chapter first;
        private Transform house;
        private bool wasAsked;

        internal StoryLog Log { get; private set; }
        internal StoryScreen Screen { get; private set; }
        internal StoneScreen Stone { get; private set; }
        /// <summary>Null when the scene is switched off or its local folder is missing.</summary>
        internal PapyrusScreen Papyrus { get; private set; }
        internal bool IsReadingPapyrus { get; private set; }
        internal SourceScreen Sources { get; private set; }
        /// <summary>Null when the scene is switched off.</summary>
        internal OfficialScreen Official { get; private set; }
        internal bool IsWithOfficial { get; private set; }
        /// <summary>The scribe who writes the record of this game, or null when it is switched off.</summary>
        internal ScribeDesk Scribe { get; private set; }
        /// <summary>The required quests, or null when they are switched off.</summary>
        internal StoryQuests Quests { get; private set; }
        /// <summary>The page and the look ahead between two chapters, or null when they are switched off.</summary>
        internal ChapterEndScreen Endings { get; private set; }
        /// <summary>The way from a warm village to a hungry one, or null when it is switched off.</summary>
        internal RisingVillage Rising { get; private set; }
        private ChapterEndScreen shots;
        /// <summary>The look at the village before the official asks, for the check.</summary>
        internal ChapterEndScreen Shots => shots;
        internal VillagerMind Meryt => meryt;
        internal VillagerMind Amennakht => amennakht;
        internal bool IsPassing => isPassing;
        /// <summary>The last one has decided, and everybody stands together.</summary>
        internal bool IsStrikeOver => days is { IsOver: true } && !isPassing;
        internal bool IsGoal(string key) => goalKey == key;

        /// <summary>True once the map and the cards of this chapter are over and the player has a goal.</summary>
        internal bool HasBegun(Chapter chapter) => IsRunning && !CoversGame && Now == chapter && goalKey != null;
        /// <summary>The film after the title. Null when it is switched off, and after Play again.</summary>
        internal IntroFilm Film { get; private set; }
        private bool skippedDays;
        /// <summary>How far the villagers trust the player. After the official it includes the answer.</summary>
        internal TrustModel Trust => Log == null || !world.Tuning.Features.Official ? null
            : Official && Official.Trust != null ? Official.Trust : TrustModel.From(Log, world.Village.Society.Agents.Select(agent => agent.Id));
        private int seenSources;
        internal Chapter Now => progress?.Now ?? Chapter.Title;
        /// <summary>From the first chapter to the end. The buttons and keys of the demo rest meanwhile.</summary>
        internal bool IsRunning => progress != null && !freePlay && !IsStaying && Now != Chapter.Title;
        /// <summary>The story is over, and the player stays in the village with the signs, the trust and the quests of this game.</summary>
        internal bool IsStaying { get; private set; }
        /// <summary>True while a screen covers the village.</summary>
        internal bool CoversGame => progress != null && !freePlay && (inCard || !IsStaying && Now is Chapter.Title or Chapter.Stone);
        /// <summary>How high on the screen words and labels may reach, from 0 to 1. The goal and what is known of the wages stand above it.</summary>
        internal float RoomBelowTheGoal => Portrait.IsOn
            // Upright the headings of the two lists take the whole width.
            ? 1 - (world.Pad.IsOpen ? Portrait.PadGoalTop + Portrait.PadGoalHeight : Quests && Quests.IsListVisible || world.Sides && world.Sides.IsPanelVisible
                ? Portrait.ListTop + BottomBar.ListHeading + 4 : Portrait.StripTop) / Portrait.Room.y : Now switch { Chapter.EmptyBowl when !world.Pad.IsOpen => 0.765f, Chapter.EmptyBowl or Chapter.WeAreHungry => 0.795f, _ => 0.845f };
        /// <summary>
        /// True while what villagers think would cover something the player has to click or read. AI Mind and Minds bring
        /// it back.
        /// </summary>
        internal bool HidesMinds => IsInTheWay && !mindsAsked && !world.Dashboard.IsOpen;
        private bool IsInTheWay => progress != null && !freePlay && !IsStaying && (CoversGame || AsksForThing || Quests && Quests.Destination != null || world.Village.ShowsSigns || !world.Help.ShowsMinds);
        /// <summary>The word that this chapter is about, for the maps. In free play it is the last one the player taught.</summary>
        internal string Word => !IsRunning ? world.LastWord ?? Water : Now switch
        {
            Chapter.EmptyBowl => world.Village.Society.Knows(world.Village.Society.Find("meryt"), Hungry) ? Many : Hungry,
            Chapter.WeAreHungry => Hungry,
            _ => Water
        };
        /// <summary>True while the player walks to the grand library.</summary>
        internal bool IsOnTheWay { get; private set; }
        /// <summary>Where that walk ends. Null when the papyrus is read without one.</summary>
        internal Vector3? HousePlace => house ? house.position : (Vector3?)null;
        /// <summary>True while Amennakht asks for the real hieroglyphs, after chapter 5.</summary>
        internal bool IsReadingSigns { get; private set; }
        private bool AsksForThing => Now switch
        {
            // After her first lesson the player sees for a moment how sure she is now.
            Chapter.FirstWord => goalKey == "draw" || goalKey == "again" && Time.time - goalSince > 3,
            Chapter.Scribe => goalKey == "answer",
            Chapter.EmptyBowl => goalKey is Hungry or Many or "again" or "sign",
            _ => false
        };

        /// <summary>The key and the button Minds. False when nothing hides them, so that they switch as always.</summary>
        internal bool AskForMinds()
        {
            if (!IsInTheWay || !world.ShowMinds)
                return false;
            mindsAsked = !mindsAsked;
            return true;
        }

        public static StoryMode Create(AIWorld world)
        {
            var story = new GameObject("Story").AddComponent<StoryMode>();
            story.transform.SetParent(world.transform, false);
            story.world = world;
            return story;
        }

        private void Start()
        {
            returning = ThothHost.Take();
            // A guest is in the host's village, never at a title of their own. Their save is read here, together with its mark,
            // because the host may have sent a newer one while the village loaded.
            if (Coop.IsGuest && !cannotFollow && ThothHost.Store != null && Next != Opening.FreePlay)
            {
                ThothHost.Use(ThothHost.Store);
                returning = ThothHost.Take();
            }
            if (returning != null)
                Next = Opening.Story;
            mainDone = hostDone = returning != null ? returning.Chapter - 1 : Chapter.Title;
            meryt = world.Minds.FirstOrDefault(mind => mind.Brain.Profile.Id == "meryt");
            amennakht = world.Minds.FirstOrDefault(mind => mind.Brain.Profile.Id == "amennakht");
            // Only the village has everything the story needs.
            if (Next == Opening.FreePlay || !world.Player || !meryt || !amennakht || world.Village.Society.Agents.Count < 5)
            {
                freePlay = true;
                returning = null;
                if (Next == Opening.FreePlay)
                    world.OpenMoreSigns();
                return;
            }
            // Only the host may choose a chapter. The guest is where the host is.
            first = Next == Opening.Story && !Coop.IsGuest ? nextChapter : Chapter.Title;
            nextChapter = Chapter.Title;
            scribeHome = amennakht.Home;
            waterHome = meryt.Home;
            script = AIData.LoadStory();
            var writer = new StoryWriter(script, world.Concepts);
            Log = new StoryLog();
            if (world.Tuning.Features.Quests)
                Quests = StoryQuests.Create(world, this, script);
            progress = new StoryProgress(world.Tuning.Transmission.KnowThreshold, Quests ? Quests.Book : null);
            random = new JournalLuck(world.Tuning.Society.Seed);
            sun = RenderSettings.sun ? RenderSettings.sun
                : FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(light => light.type == LightType.Directional);
            if (sun)
                Sunlight = daylight = sun.color;
            Screen = StoryScreen.Create(transform, script, writer);
            Stone = StoneScreen.Create(world, transform, script, writer);
            if (world.Tuning.Papyrus.Enabled && (reader = PapyrusReader.Open(world.Tuning.Papyrus.Sure)) != null)
                Papyrus = PapyrusScreen.Create(world, transform, script);
            if (Papyrus && world.Tuning.Features.ChapterPlaces)
                FindHouse();
            Sources = SourceScreen.Create(world, transform, script);
            if (world.Tuning.Features.Official)
            {
                Official = OfficialScreen.Create(world, transform, script);
                Official.Chooser = AskedTheHost;
            }
            if (world.Tuning.Features.Scribe)
            {
                Scribe = new ScribeDesk();
                Scribe.WarmUp();
            }
            if (world.Tuning.Features.ChapterEndings || world.Tuning.Features.RisingStory)
                shots = ChapterEndScreen.Create(world, transform, script);
            Endings = world.Tuning.Features.ChapterEndings ? shots : null;
            if (world.Tuning.Features.RisingStory)
                Rising = RisingVillage.Create(world, this);
            if (Quests)
            {
                Quests.Book.Changed += _ => Touch();
                Screen.Notes = Quests.Book.Notes;
                Quests.LeaveOut(("papyrus", Papyrus), ("realSigns", world.Tuning.Features.RealSigns), ("mind", world.Tuning.Features.LearnedVillagers),
                    ("official", Official), ("museum", Stone.HomePage > 0));
            }
            Stone.SourcesAsked += ShowSources;
            Screen.Begun += Begin;
            Screen.FreePlay += PlayFreely;
            Screen.ChaptersAsked += world.Maps.OpenChapters;
            Screen.Chosen += Record;
            Stone.Again += () =>
            {
                // Only the host's story can begin again. The guest goes back to their page.
                if (Coop.IsGuest && ThothHost.CanLeave)
                    ThothHost.Leave();
                else
                    Open(Opening.Story);
            };
            world.Village.Society.Changed += Restless;
            world.EmptyDictionary();
            Keeper = SaveKeeper.Create(world, this);
            if (Coop.IsOn)
                storyMark = returning == null ? System.Guid.NewGuid().GetHashCode() | 1 : CoopWorld.StoryOf(ThothHost.Store?.Load());
            JoinCoop();
            // A saved game needs neither the title nor the film.
            if (Next == Opening.Story)
                Begin();
            else
            {
                ShowTitle();
                Film = IntroFilm.Create(world, transform, script);
            }
            StartCoroutine(Tell());
        }

        /// <param name="from">For the story: the chapter that it starts with.</param>
        internal static void Open(Opening opening, Chapter from = Chapter.Title)
        {
            Next = opening;
            nextChapter = from;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        internal void Begin() => hasBegun = true;

        /// <summary>The button of chapter 6.</summary>
        internal void LetDayPass()
        {
            if (Now != Chapter.WeAreHungry || isPassing || days is not { IsOver: false } || Quests && !AtGathering)
                return;
            // Only the host's village lives through days.
            if (Coop.IsGuest)
                AskHost("day");
            else
                passing = StartCoroutine(PassDays());
        }

        internal void ShowSources()
        {
            Sources.Show();
            seenSources = Sources.Opened.Count;
        }

        internal void PlayFreely()
        {
            Next = Opening.FreePlay;
            freePlay = true;
            StopAllCoroutines();
            if (Film)
                Destroy(Film.gameObject);
            world.EmptyDictionary();
            world.OpenMoreSigns();
            HideTitle();
            Screen.ShowTeamPanels(true);
        }

        // What happened in the game. The other parts of it call these.
        internal void Taught(VillagerMind villager, string concept)
        {
            if (!IsRunning)
                return;
            Log.Taught(villager.Brain.Profile.Id, concept);
            if (Quests)
                Quests.Understood(villager, concept);
            Restless();
            Touch();
        }

        internal void Passed(VillagerMind from, VillagerMind to, string concept)
        {
            if (!IsRunning)
                return;
            checkAt = 0;
            if (concept == Water)
                meetings++;
            Log.Passed(from.Brain.Profile.Id, to.Brain.Profile.Id, concept);
            Touch();
        }

        internal void Read(VillagerMind teacher, string concept)
        {
            if (IsRunning)
                Log.Read(teacher.Brain.Profile.Id, concept);
        }

        /// <summary>Something happened, so the player is not stuck.</summary>
        private void Restless()
        {
            goalSince = Time.time;
            stuck = false;
            checkAt = 0;
        }

        private StoryFacts Facts()
        {
            if (Time.time >= checkAt)
            {
                checkAt = Time.time + 0.25f;
                waterBelief = SharedLanguage.Belief(meryt.Brain, Water);
                hisBelief = SharedLanguage.Belief(amennakht.Brain, Water);
            }
            var village = world.Village.Society;
            return new StoryFacts
            {
                HasBegun = hasBegun,
                ReachedMeryt = Away(meryt.transform) < MeetDistance || world.Pad.Villager == meryt || FriendIsAt(meryt),
                WaterBelief = waterBelief,
                // One lesson gives him an idea and the second one makes him sure. A sign he remembers wrongly could take longer.
                AmennakhtLearnedWater = HeardWater && (hisBelief >= world.Tuning.Transmission.KnowThreshold || meetings >= 3),
                AnsweredRight = Log.Events.Any(item => item.Kind == StoryEventKind.Read),
                MerytKnowsHungry = village.Knows(village.Find("meryt"), Hungry),
                MerytKnowsMany = village.Knows(village.Find("meryt"), Many),
                IsStrike = village.IsStrike,
                NobodyElseJoins = days is { IsOver: true },
                LastJoinerArrived = village.Joined > 0 && (world.Village.Arrived || arrivedLate)
            };
        }

        /// <summary>The same facts, after the quests have seen them.</summary>
        private StoryFacts Look()
        {
            var facts = Facts();
            if (Quests)
                Quests.Observe(facts);
            return facts;
        }

        private bool HeardWater => Log.Events.Any(item =>
            item.Kind == StoryEventKind.Passed && item.Target == "amennakht" && item.Concept == Water);

        private float Away(Transform who) =>
            Vector3.ProjectOnPlane(who.position - world.Player.position, Vector3.up).magnitude;

        private IEnumerator Tell()
        {
            bool goesOn = returning != null;
            // The guest of a new story waits for its first save, until the host is in the village and in the chosen chapter.
            isAwaited = !goesOn && Coop.IsHost;
            if (isAwaited)
                Keeper.enabled = false;
            void LetIn()
            {
                if (!isAwaited)
                    return;
                isAwaited = false;
                Keeper.enabled = true;
                SaveForFriend();
            }
            if (goesOn)
            {
                // Everybody has to stand in the village first.
                yield return null;
                if (!Return())
                    yield break;
            }
            while (!hasBegun)
                yield return null;
            if (IsStaying)
            {
                // Everything was told. The player is back in the village.
                yield return Stay(true);
                yield break;
            }
            if (!goesOn && first <= Chapter.Arrival)
                yield return world.Learning.AskBefore();
            // The title chapter lasts until the film is over, so the village and its days wait.
            if (Film)
            {
                yield return Film.Play(world.Sound);
                HideTitle();
                yield return Film.Open();
            }
            while (!goesOn && !progress.Advance(Facts()))
                yield return null;
            HideTitle();
            // Everybody has to stand in the village before chapters can be prepared.
            if (first > Chapter.Arrival)
                yield return null;
            while (Now != Chapter.Stone)
            {
                bool isPrepared = Now < first;
                // The player left between two chapters: this one is over, and only what comes after it is missing.
                bool wasOver = goesOn && IsOver(Facts());
                goesOn = false;
                if (!isPrepared && !wasOver)
                    yield return Introduce();
                var chapter = Now;
                Enter(chapter, isPrepared);
                if (!isPrepared)
                    LetIn();
                skip |= isPrepared;
                bool wasSkipped = isPrepared;
                var start = new ChapterStart(chapter, Log, Quests ? Quests.Book : null, Trust);
                StoryFacts facts;
                while (!IsOver(facts = Look()))
                {
                    if (skip)
                    {
                        skip = false;
                        wasSkipped = true;
                        SkipChapter();
                        checkAt = 0;
                        continue;
                    }
                    Follow(chapter);
                    yield return null;
                }
                mainDone = chapter;
                sendNow = true;
                if (chapter == Chapter.WeAreHungry && !skippedDays)
                    Scribe?.Write(Log, world.Village.Society);
                if (!wasOver || Screen.Asked != null)
                    yield return Linger(chapter);
                Leave(chapter);
                if (chapter == Chapter.Scribe && !skip && Papyrus)
                {
                    yield return WalkToHouse();
                    if (!skip && !HostSkipped("papyrus"))
                        yield return ReadPapyrus();
                    Finished("papyrus", skip);
                }
                if (chapter == Chapter.EmptyBowl && !skip && world.Tuning.Features.RealSigns)
                {
                    yield return ReadRealSigns();
                    Finished("realSigns", skip);
                }
                if (chapter == Chapter.WeAreHungry && Official)
                {
                    yield return MeetOfficial();
                    Finished("official", Official.IsSkipped);
                }
                // Whatever could not be played does not hold the story up.
                if (Quests && !Coop.IsGuest)
                    Quests.Book.Finish(chapter, skip);
                if (Endings && !wasSkipped && !skip)
                {
                    inCard = true;
                    Screen.ShowGoal(null, null, false, false);
                    Screen.ShowWork(false);
                    Sources.Close();
                    yield return Endings.Play(Summary(start), script.Trailers.TryGetValue(chapter + 1, out var trailer) ? trailer : null,
                        () => skip, () => world.Sound.Ahead = chapter + 1);
                }
                // What was reached stays reached, wherever the player stands now.
                if (Coop.IsGuest)
                    progress.Resume(chapter + 1);
                else
                    progress.Advance(facts);
                world.Sound.Ahead = null;
                skip = false;
            }
            LetIn();
            if (Quests)
                Quests.TakeStone();
            Screen.ShowWork(false);
            Screen.ShowGoal(null, null, false, false);
            yield return Introduce();
            yield return Stone.Play(Log, Official && !Official.IsSkipped ? Official.Chosen : null, Scribe);
            yield return Stay();
        }

        /// <summary>
        /// After the last page. Nothing of this game is forgotten. The grain has come, as it did in the end in the real village,
        /// so the days go on as in the simulation with wages that are paid.
        /// </summary>
        private IEnumerator Stay(bool isBack = false)
        {
            IsStaying = inCard = true;
            world.Sound.Instead = null;
            Sources.Close();
            // A saved village was paid already.
            world.Village.PayWages(isBack ? 0 : 3);
            world.OpenMoreSigns();
            world.Residents?.Life?.MoveClock(0.05);
            if (!isBack)
                foreach (string card in new[] { "stayCard", "stayGrain" })
                    yield return Screen.ShowCard(0, script.Text(card), TextSeconds, () => false);
            inCard = false;
            if (world.Sides && world.Sides.IsReady)
                world.Sides.Book.IsAfterStory = true;
            Screen.ShowGoal(script.Text("stayGoal"), null, false, false);
            for (float end = Time.time + StayGoalSeconds; Time.time < end;)
            {
                // The pad and the pages need the room.
                Screen.ShowGoal(world.Pad.IsOpen || world.Maps.IsOpen ? null : script.Text("stayGoal"), null, false, false);
                yield return null;
            }
            Screen.ShowGoal(null, null, false, false);
        }

        private ChapterSummary Summary(ChapterStart start) => ChapterSummary.Of(start, Log, Quests ? Quests.Book : null, Trust,
            Official && !Official.IsSkipped ? Official.Chosen : null, script, new StoryWriter(script, world.Concepts),
            Asked);

        /// <summary>Who answered about the grain. It is asked at places: the fisherman at the docks and the farmer at the field.</summary>
        private StoryText Asked(string place) => place == "docks" ? script.Text("theFisherman")
            : AIData.LoadLife().People.First(person => person.Id == (place == "field" ? "farmer" : place)).Name;

        private void Finished(string quest, bool skipped)
        {
            // The guest's quests are the host's.
            if (!Quests || Coop.IsGuest)
                return;
            if (skipped)
                Quests.Book.Skip(quest);
            else
                Quests.Book.Complete(quest);
        }

        /// <summary>True when the host went past this scene with the shortcut. The guest follows, and does not play it either.</summary>
        private bool HostSkipped(string quest) => Coop.IsGuest && Quests && Quests.Book.StateOf(quest) == QuestState.Skipped;

        /// <summary>The papyrus lies in the House of Life. Without an open way there, it is read where the player stands.</summary>
        private void FindHouse()
        {
            var place = world.Places.FirstOrDefault(item => item.Id == "grand_library");
            if (place == null || !NavMesh.SamplePosition(new Vector3((float)place.X, 0, (float)place.Z), out var ground, 3, NavMesh.AllAreas)
                || !NavMesh.SamplePosition(meryt.Home, out var start, 2, NavMesh.AllAreas))
                return;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(start.position, ground.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                return;
            house = new GameObject("Grand library").transform;
            house.SetParent(transform, false);
            house.position = ground.position;
        }

        private IEnumerator WalkToHouse()
        {
            if (!house)
                yield break;
            IsOnTheWay = true;
            Goal("house");
            var text = script[Chapter.Scribe];
            while (Away(house) > HouseDistance && !skip && !HostSkipped("papyrus"))
            {
                Aim(house, null);
                stuck |= Time.time - goalSince > HintSeconds;
                bool reading = world.Guide.IsReading;
                Screen.ShowGoal(reading ? null : text.Goals[goalKey], stuck || world.Help.ShowsHints ? text.Hints[goalKey] : null, world.Pad.IsOpen, world.Village.StripText.Length > 0);
                Screen.ShowWork(!reading && !world.Pad.IsOpen);
                Screen.ShowJournal(Log, true);
                yield return null;
            }
            Aim(null, null);
            world.Pad.Close();
            IsOnTheWay = false;
        }

        /// <summary>
        /// The scene between chapters 5 and 6. Amennakht draws the real hieroglyphs of the two words that the player has just
        /// taught to Meryt. What the player reads goes on the stone. After too many mistakes their own sign goes there instead.
        /// </summary>
        private IEnumerator ReadRealSigns()
        {
            var words = new[] { Hungry, Many }.Where(word => !StoryWriter.ReadWords(Log).Contains(word)).ToList();
            var text = script[Chapter.EmptyBowl];
            bool isAnswered = false;
            goalKey = null;
            IsReadingSigns = true;
            lessonOverAt = Time.time;
            while (words.Count > 0 && !skip && !HostSkipped("realSigns"))
            {
                bool withHim = world.Pad.Villager == amennakht;
                var lesson = amennakht.Teacher.Now;
                bool isOver = lesson.State is LessonState.Correct or LessonState.Revealed;
                bool isOurs = lesson.Concept?.Id == words[0];
                // The friend may have read this word already.
                if (Coop.IsOn && !(withHim && isOurs) && StoryWriter.ReadWords(Log).Contains(words[0]))
                {
                    words.RemoveAt(0);
                    isAnswered = false;
                    continue;
                }
                if (withHim && !isOver)
                    lessonOverAt = Time.time;
                bool hasRested = Time.time - lessonOverAt > SignSeconds;
                isAnswered |= isOver && isOurs;
                if (isAnswered && (!withHim || hasRested))
                {
                    words.RemoveAt(0);
                    isAnswered = false;
                    continue;
                }
                Aim(withHim ? null : amennakht.transform, null);
                Goal(!withHim ? "signs" : lesson.State switch
                {
                    LessonState.AwaitingAnswer => "sign",
                    LessonState.Correct => "carved",
                    LessonState.Revealed => "empty",
                    _ => "look"
                });
                // "Next word" may have brought another word in between.
                if (withHim && !isOurs && (isOver ? hasRested : lesson.State == LessonState.Idle && Time.time - goalSince > 1.2f))
                    world.Pad.TeachHieroglyph(words[0]);
                stuck |= Time.time - goalSince > HintSeconds || goalKey == "sign" && IsWrong();
                // After an answer his bubble says enough, and the hint would lie on top of it.
                bool showsHint = goalKey is not ("carved" or "empty") && (stuck || world.Help.ShowsHints);
                bool reading = world.Guide.IsReading;
                Screen.ShowGoal(reading ? null : text.Goals[goalKey], showsHint ? text.Hints[goalKey] : null, world.Pad.IsOpen, world.Village.StripText.Length > 0);
                Screen.ShowWork(!reading && !world.Pad.IsOpen);
                Screen.ShowJournal(Log, true);
                yield return null;
            }
            Aim(null, null);
            world.Pad.Close();
            IsReadingSigns = false;
        }

        /// <summary>Puts the player somewhere else while a card covers the village.</summary>
        private void MovePlayer(Vector3 place)
        {
            if (Coop.IsGuest)
                place += GuestAside;
            if (world.Player.TryGetComponent<NavMeshAgent>(out var agent) && NavMesh.SamplePosition(place, out var ground, 2, NavMesh.AllAreas))
                agent.Warp(ground.position);
        }

        /// <summary>The scene between chapters 4 and 5. The story is complete without it.</summary>
        private IEnumerator ReadPapyrus()
        {
            inCard = IsReadingPapyrus = true;
            Screen.ShowGoal(null, null, false, false);
            Screen.ShowWork(false);
            world.Sound.Cue("papyrus");
            yield return Screen.ShowCard(0, script.Text("papyrusCard"), TextSeconds, () => skip);
            if (!skip)
                yield return Papyrus.Play(reader, Log, () => skip);

            inCard = IsReadingPapyrus = false;
        }

        /// <summary>The scene between chapters 6 and 7. It comes for a presenter who skipped the strike, too.</summary>
        private IEnumerator MeetOfficial()
        {
            // A saved game may have his answer already.
            if (Official.Chosen != null && !answeredByFriend)
            {
                Lament();
                yield break;
            }
            skip = false;
            inCard = IsWithOfficial = true;
            Screen.ShowGoal(null, null, false, false);
            Screen.ShowWork(false);
            Sources.Close();
            // Whoever skipped the strike has not seen the talk that stops now.
            if (Rising && !skippedDays)
            {
                // The strongest moment: the music sinks, and for a few seconds there is only the village and the wind.
                world.Sound.Hush = 0.12f;
                yield return shots.Look(script.OfficialComes, () => skip);
                world.Sound.Hush = 1;
                world.Sound.Cue("empty_bowl");
                skip = false;
            }
            yield return Official.Play(Log);
            Lament();
            inCard = IsWithOfficial = false;
        }

        /// <summary>Every answer but the truth is heard in the music.</summary>
        private void Lament()
        {
            if (Official && Official.Chosen is { } answer && answer != Answer.Truth)
                world.Sound.Instead = StoryScore.Lament;
        }

        private IEnumerator Introduce()
        {
            var text = script[Now];
            Sources.Close();
            inCard = true;
            Screen.ShowGoal(null, null, false, false);
            Screen.ShowWork(false);
            world.Sound.Cue("chapter");
            MapScreen.Reached = Now;
            if (world.Tuning.Features.ChapterMap && Now > Chapter.Arrival && !skip)
                yield return world.Maps.Pass(Now, () => skip);
            yield return Screen.ShowCard((int)Now, text.Title, CardSeconds, () => skip);
            // The film told the first cards already.
            foreach (var card in Now == Chapter.Arrival && IntroFilm.WasShown ? text.Cards.Skip(FilmCards) : text.Cards)
                if (!skip)
                    yield return Screen.ShowCard(0, card, TextSeconds, () => skip);
            if (Quests)
                PlaceChapter(Now);
            inCard = false;
        }

        /// <summary>
        /// For the presenter page: chapter 3 is played at the homes, and Meryt sets off only when the player is near, so the
        /// player is put there.
        /// </summary>
        internal void VisitAmennakht() => MovePlayer(amennakht.Home + new Vector3(-2, 0, 2.5f));

        // Stage the same scribe during the chapter cards. The meeting itself still uses WordSpreading.
        private void PlaceChapter(Chapter chapter)
        {
            Vector3 destination = chapter switch
            {
                Chapter.WordTravels => Quests.PlaceOf("houses"),
                Chapter.Scribe => new Vector3(-32, 0, 6),
                _ => scribeHome
            };
            if (chapter is Chapter.WordTravels or Chapter.Scribe or Chapter.EmptyBowl
                && NavMesh.SamplePosition(destination, out var ground, 2, NavMesh.AllAreas))
                amennakht.MoveHome(ground.position);
            if (chapter == Chapter.WordTravels)
            {
                if (NavMesh.SamplePosition(amennakht.Home + Vector3.left * 4, out var neighbour, 2, NavMesh.AllAreas))
                    meryt.MoveHome(neighbour.position);
            }
            if (chapter == Chapter.Scribe)
            {
                // Near enough that his name shows: the goal says to click it.
                MovePlayer(amennakht.Home + Vector3.right * 1.3f);
                if (Rising)
                    Rising.ComeAlong();
                // The original lesson needs a visible water target within reach of the reader.
                // The rebuilt village hides this jar and shows its own, so a hidden one counts, too.
                var jar = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .FirstOrDefault(thing => thing.name == "Water Jar by the Well" && thing.gameObject.scene.IsValid())?.gameObject;
                if (jar)
                {
                    var copy = Instantiate(jar, new Vector3(-34, 0.55f, 6), jar.transform.rotation, transform);
                    copy.SetActive(true);
                    libraryWater = copy.GetComponent<ConceptObject>() ?? copy.AddComponent<ConceptObject>();
                    libraryWater.Configure("water_jar", 0.68f, 0.7f);
                }
                foreach (var (word, at) in new[] { ("sun", new Vector3(-34, 0.55f, 7.8f)), ("bread", new Vector3(-34, 0.55f, 4.4f)) })
                    if (world.FindObject(word, at) is { } thing)
                        libraryOthers.Add(Instantiate(thing.gameObject, at + Vector3.up * thing.transform.position.y, thing.transform.rotation, transform));
            }
            // A saved game comes through here too. Whoever has asked already is not carried away again.
            if (chapter == Chapter.EmptyBowl && !Quests.Book.HasStep("askGrain", "docks"))
                MovePlayer(Quests.PlaceOf("docks") + Vector3.left * 3);
            if (chapter == Chapter.WeAreHungry && !Quests.Book.HasStep("households", "baker"))
                MovePlayer(Quests.PlaceOf("baker") + Vector3.forward * 3);
        }

        /// <param name="quietly">True for a chapter before the one that the player chose.</param>
        private void Enter(Chapter chapter, bool quietly)
        {
            goalKey = null;
            Restless();
            switch (chapter)
            {
                case Chapter.EmptyBowl:
                    world.Village.RationsLate = true;
                    if (!quietly)
                        world.Sound.Cue("empty_bowl");
                    break;
                case Chapter.WeAreHungry:
                    world.Village.RationsLate = true;
                    days ??= new StoryDays(world.Village.Society, Log);
                    world.Village.ShowDay();
                    AskOnReturn();
                    break;
            }
        }

        /// <summary>A moment to look at what was reached before the next card comes.</summary>
        private IEnumerator Linger(Chapter chapter)
        {
            float seconds = chapter switch
            {
                Chapter.FirstWord or Chapter.EmptyBowl => 2.5f,
                Chapter.Scribe => 5,
                Chapter.WeAreHungry => 4,
                // Time to read the thanks for the sack.
                Chapter.WordTravels when Quests => 3.5f,
                _ => 0.6f
            };
            world.Bar.ShowDay(false, false);
            for (float end = Time.time + seconds; Time.time < end && !skip;)
                yield return null;
            // The scene between the two villagers ends by itself. An open question may be answered first.
            for (float end = Time.time + 20; Time.time < end && !skip && (chapter == Chapter.WordTravels && world.Spreading.IsRunning
                || chapter == Chapter.WeAreHungry && Screen.Asked != null);)
                yield return null;
        }

        private void Leave(Chapter chapter)
        {
            Aim(null, null);
            Screen.CloseAsk();
            if (chapter != Chapter.Arrival)
                world.Pad.Close();
            if (chapter == Chapter.WeAreHungry)
                world.Village.ReleaseFrame();
            if (chapter == Chapter.WordTravels && Quests)
            {
                world.Spreading.Cancel();
                meryt.MoveHome(waterHome);
            }
            if (chapter == Chapter.Scribe && libraryWater)
                Destroy(libraryWater.gameObject);
            if (chapter == Chapter.Scribe)
            {
                libraryOthers.ForEach(Destroy);
                libraryOthers.Clear();
            }
        }

        /// <summary>One moment of a chapter: what to do now, and where the light is.</summary>
        private void Follow(Chapter chapter)
        {
            bool withMeryt = world.Pad.Villager == meryt, withAmennakht = world.Pad.Villager == amennakht;
            if (chapter == Chapter.Arrival)
                Greet();
            // A quest that is next has its own goal. Everything else is as it was before there were quests.
            if (!Quests || !Quests.Lead(chapter))
            switch (chapter)
            {
                case Chapter.Arrival:
                    Aim(meryt.transform, null);
                    Goal("walk");
                    break;
                case Chapter.FirstWord:
                    Aim(withMeryt ? null : meryt.transform, ThingFor(Water));
                    Goal(!withMeryt ? "open" : Asks(meryt) ? "answer" : HasTaught(Water) ? "again" : "draw");
                    break;
                case Chapter.WordTravels:
                    Aim(amennakht.transform, null);
                    Goal(world.Pad.IsOpen ? "close" : HeardWater ? "again" : "watch");
                    // Opening the pad stops them, so she sets off again afterwards.
                    // The guest sees the walk when the host's game begins it.
                    if (!Coop.IsGuest && !world.Pad.IsOpen && !world.Spreading.IsRunning && !world.Maps.IsOpen)
                        world.Spreading.Begin(meryt, Water);
                    break;
                case Chapter.Scribe:
                    Aim(withAmennakht ? null : amennakht.transform, withAmennakht ? ThingFor(Water) : null);
                    FollowLesson(withAmennakht);
                    break;
                case Chapter.EmptyBowl:
                    var village = world.Village.Society;
                    string word = village.Knows(village.Find("meryt"), Hungry) ? Many : Hungry;
                    Aim(withMeryt ? null : meryt.transform, ThingFor(word));
                    Goal(!withMeryt ? "open" : Asks(meryt) ? "answer" : HasTaught(word) ? "again" : word);
                    break;
                case Chapter.WeAreHungry:
                    Aim(null, null);
                    Goal(Screen.Asked != null ? "question" : isPassing || days.IsOver ? "watch" : "day");
                    break;
            }
            bool reading = world.Guide.IsReading;
            if (!stuck && (Time.time - goalSince > HintSeconds || IsWrong()))
                stuck = true;
            var text = script[chapter];
            bool strip = world.Village.StripText.Length > 0;
            Screen.ShowGoal(reading ? null : text.Goals[goalKey].With(goalValues), stuck || world.Help.ShowsHints ? text.Hints[goalKey].With(goalValues) : null, world.Pad.IsOpen, strip);
            Screen.ShowWork(!reading && !world.Pad.IsOpen);
            Screen.ShowJournal(Log, chapter > Chapter.Arrival || Screen.Notes.Count > 0);
            world.Bar.ShowDay(chapter == Chapter.WeAreHungry && !days.IsOver && (!Quests || AtGathering), !isPassing);
        }

        private void FollowLesson(bool withAmennakht)
        {
            var lesson = amennakht.Teacher.Now;
            Goal(!withAmennakht ? "walk" : lesson.State switch
            {
                LessonState.Idle => autoLesson ? "teach" : "look",
                LessonState.AwaitingAnswer => "answer",
                _ => "look"
            });
            if (!withAmennakht)
                autoLesson = false;
            else if (lesson.State != LessonState.Revealed)
                lessonOverAt = Time.time;
            // After too many mistakes he told the answer. A moment later he asks the same word again.
            else if (Time.time - lessonOverAt > 5)
                world.Pad.TeachAbout(ThingFor(Water));
            // He begins by himself, with the word that came to him from the player. After that the button is there.
            if (withAmennakht && !autoLesson && lesson.State == LessonState.Idle && Time.time - goalSince > 1.2f)
            {
                autoLesson = true;
                world.Pad.TeachAbout(ThingFor(Water));
            }
        }

        private (string, StoryText)[] goalValues = Array.Empty<(string, StoryText)>();

        internal void Goal(string key, params (string, StoryText)[] values)
        {
            goalValues = values;
            if (key == goalKey)
                return;
            goalKey = key;
            mindsAsked = false;
            Restless();
        }

        private bool Asks(VillagerMind villager) => villager.Brain.Now.State == MindState.AwaitingConfirm;
        private bool HasTaught(string word) => Log.Events.Any(item => item.Kind == StoryEventKind.Taught && item.Who == "meryt" && item.Concept == word);
        private ConceptObject ThingFor(string word) => word == Water && libraryWater ? libraryWater : world.FindObject(word, meryt.Home);

        private bool IsWrong() => world.Pad.Villager is { } villager
            && (villager.Brain.Now.State == MindState.Confused || villager.Teacher.Now.Try > 1);

        /// <summary>The hint comes at once, without waiting for the player to be stuck.</summary>
        internal void Help() => stuck = true;

        /// <summary>The journal asks about the last day once more. A moment passes after each question that was closed.</summary>
        internal void AskAgain()
        {
            // The guest gets the question of the host's journal, and can open it again.
            if (Coop.IsGuest)
            {
                if (Screen.Asked == null && theirQuestion is { True: { IsConfirmed: false } } && Time.time - goalSince >= 2.5f)
                {
                    goalSince = Time.time;
                    wasAsked = false;
                    Screen.Ask(theirQuestion);
                }
                return;
            }
            if (Screen.Asked != null || openQuestion == null && Time.time - goalSince < 2.5f)
                return;
            goalSince = Time.time;
            wasAsked = false;
            // A saved game had one open.
            var question = openQuestion ?? JournalQuestion.Ask(Log, random);
            openQuestion = null;
            if (question != null)
                Screen.Ask(question);
            else
                Quests.Book.LeaveOut("journal");
        }

        internal void Aim(Transform person, ConceptObject thing) => world.Guide.Aim(person, thing ? thing.transform : null);

        /// <summary>The first voice in the village: only hieroglyphs, and nothing in them can be read.</summary>
        private void Greet()
        {
            if (hasGreeted)
                return;
            var voice = FindObjectsByType<GlyphSpeechVillager>(FindObjectsSortMode.None).FirstOrDefault(item => item.DisplayName == FirstVoice);
            if (voice && Away(voice.transform) > GreetDistance)
                return;
            hasGreeted = true;
            if (voice)
                voice.Greet(world.Player.GetComponent<VillageInteractionUI>());
        }

        /// <summary>Lets quiet days go by, and stops on a day when somebody does something new.</summary>
        private IEnumerator PassDays()
        {
            isPassing = true;
            Screen.CloseAsk();
            do
            {
                bool wasStrike = world.Village.Society.IsStrike;
                var working = world.Village.Society.Agents.Where(agent => !agent.OnStrike).Select(agent => agent.Id).ToList();
                days.NextDay();
                world.Sound.Cue("a_day_passes");
                world.Village.ShowDay();
                if (Rising && world.Village.Society.Joined < world.Village.Society.Agents.Count)
                    yield return Rising.ShowJoined(working.Where(id => world.Village.Society.Find(id).OnStrike).ToList());
                if (!days.ShouldStop)
                    yield return new WaitForSeconds(wasStrike ? 2.5f : 1.1f);
            } while (!days.ShouldStop);
            // Time to see who moves before the journal asks.
            yield return new WaitForSeconds(1.2f);
            if (days.ShouldAsk && days.Ask(random) is { } question)
            {
                wasAsked = false;
                Screen.Ask(question);
            }
            if (days.IsOver)
            {
                yield return world.Village.ShowGathering();
                arrivedLate = true;
            }
            isPassing = false;
        }

        private void Record(StoryEvent line)
        {
            Touch();
            if (line == Screen.Asked?.True)
            {
                Log.Confirm(line);
                world.Help.Success(0, !wasAsked);
                if (!world.Sound.Cue("truth_feather"))
                    world.PlayInscriptionSound();
                Restless();
                if (Coop.IsGuest)
                {
                    answeredHere = true;
                    Coop.Instance.Send(new CoopDid { N = CoopNumber.Next(), Kind = CoopDid.Journal, Line = line }.Write());
                }
            }
            else
            {
                world.PlayFailure();
                world.Help.Mistake();
                wasAsked = stuck = true;
            }
        }

        private void Update()
        {
            if (titleShot)
                titleShot.transform.position = TitlePlace();
            if (progress == null || freePlay)
                return;
            IsFinished |= Now == Chapter.Stone && Stone.Page > 0 && Stone.Page == Stone.LastPage;
            Screen.ShowTeamPanels(!CoversGame);
            TickCoop();
            // Here, so that it is right in every chapter and after loading, also where a chapter shows its own goals.
            if (IsRunning)
                world.Bar.ShowSources(Sources.Opened.Count, Sources.Count, Sources.Opened.Count <= seenSources);
            if (IsStaying)
                return;
            Darken();
            // A phone has no keyboard.
            if (Keyboard.current is not { } keys)
                return;
            // On the page of the chapters the same keys open all of them.
            if (keys.ctrlKey.isPressed && keys.rightArrowKey.wasPressedThisFrame && (!world.Maps.ShowsChapters || world.Maps.IsPassing))
                Skip();
        }

        /// <summary>How far the village is out of balance. The light and the music both follow it.</summary>
        internal float Trouble => (float)StoryScore.Trouble(Now, world.Village.Society.Maat);

        /// <summary>The light turns to evening as the village gets out of balance.</summary>
        private void Darken()
        {
            if (!sun || !IsRunning)
                return;
            var light = Color.Lerp(daylight, daylight * new Color(1, 0.74f, 0.50f), Trouble);
            if (Rising)
            {
                var (r, g, b) = Rising.Mood.Light;
                light *= new Color((float)r, (float)g, (float)b);
            }
            Sunlight = Color.Lerp(Sunlight, light, Time.deltaTime);
            if (!world.Residents || !world.Residents.Night)
                sun.color = Sunlight;
        }

        /// <summary>
        /// For the presenter's page: some days pass at once. They count as skipped, so nothing of them is carved. Everybody
        /// still decides alone.
        /// </summary>
        /// <param name="all">True: until the strike is as big as it gets. False: until the day before the first one stops.</param>
        internal void PrepareDays(bool all)
        {
            if (Coop.IsGuest)
                return;
            if (Quests)
            {
                Quests.Book.Skip("households");
                AtGathering = true;
                MovePlayer(world.Village.GatheringPoint + Vector3.back * 3);
            }
            Log.IsSkipping = true;
            for (int day = 0; day < (all ? 40 : DaysBeforeTheFirst) && !days.IsOver; day++)
                days.NextDay();
            Log.IsSkipping = false;
            world.Village.ShowDay();
            checkAt = 0;
            if (all)
                StartCoroutine(Gather());
        }

        private IEnumerator Gather()
        {
            isPassing = true;
            yield return world.Village.ShowGathering();
            arrivedLate = true;
            isPassing = false;
        }

        /// <summary>For the presenter: on to the next chapter, with everything in place that it needs.</summary>
        internal void Skip()
        {
            // Only the host can take the shortcut. The guest's own pages still turn.
            if (Coop.IsGuest)
            {
                if (Stone.Page > 0)
                    Stone.Continue();
                return;
            }
            if (world.Learning.IsAsking)
                world.Learning.Decline();
            else if (Film && Film.IsRunning)
                Film.Skip();
            else if (Now == Chapter.Title)
                Begin();
            else if (Stone.Page > 0)
                Stone.Continue();
            else if (IsWithOfficial && shots && shots.Now != ChapterEndScreen.Phase.None)
                skip = true;
            else if (IsWithOfficial)
            {
                if (Official.Chosen == null)
                    Screen.ShowSkipped();
                Official.SkipOn();
            }
            else
                skip = true;
        }

        private void SkipChapter()
        {
            int before = Log.Events.Count(item => item.IsSkipped);
            Log.IsSkipping = true;
            world.Pad.Close();
            bool hasOpen = Quests && !Quests.Book.IsMainDone(Now);
            if (Quests)
                Quests.Skip(Now);
            switch (Now)
            {
                case Chapter.Arrival:
                    MovePlayer(meryt.transform.position + Vector3.back * 1.6f);
                    break;
                case Chapter.FirstWord:
                    TeachMeryt(Water, SeedGlyphs.Wave);
                    break;
                case Chapter.WordTravels:
                    world.Spreading.Cancel();
                    bool isLearned = Facts().AmennakhtLearnedWater;
                    string sign = world.Spreading.Transmission.SignFor(meryt.Brain, Water);
                    for (int lesson = 0; lesson < 5 && SharedLanguage.Belief(amennakht.Brain, Water) < world.Tuning.Transmission.KnowThreshold; lesson++)
                        amennakht.Brain.Lexicon.Hear(sign, Water);
                    // Only the sack may be left.
                    if (!isLearned)
                        Log.Passed("meryt", "amennakht", Water);
                    break;
                case Chapter.Scribe:
                    Log.Read("amennakht", Water);
                    break;
                case Chapter.EmptyBowl:
                    TeachMeryt(Hungry, SeedGlyphs.Figure);
                    TeachMeryt(Many, SeedGlyphs.ThreeBars);
                    break;
                case Chapter.WeAreHungry:
                    // After the last day only the quests can be left, and the strike was really played.
                    skippedDays |= !days.IsOver;
                    if (passing != null)
                        StopCoroutine(passing);
                    isPassing = false;
                    Screen.CloseAsk();
                    // Still their own choices, only faster.
                    for (int day = 0; day < 40 && !days.IsOver; day++)
                        days.NextDay();
                    world.Village.ShowDay();
                    arrivedLate = true;
                    break;
            }
            Log.IsSkipping = false;
            if (Log.Events.Count(item => item.IsSkipped) > before || hasOpen)
                Screen.ShowSkipped();
            // The next card comes at once.
            skip = true;
        }

        private void TeachMeryt(string word, string glyph)
        {
            var village = world.Village.Society;
            var agent = village.Find("meryt");
            string sign = glyph;
            var template = AIData.LoadTemplates().First(item => item.Id == glyph).Drawings[0];
            for (int lesson = 0; lesson < 5 && !village.Knows(agent, word); lesson++)
            {
                world.RememberDrawing(sign, template);
                meryt.Brain.Lexicon.Teach(sign, word);
            }
            if (!HasTaught(word))
                Log.Taught("meryt", word);
        }

        // A slow look over the village behind the title.
        private void ShowTitle()
        {
            Screen.ShowTitle(true);
            var holder = new GameObject("Title camera");
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
            titleTurn = Quaternion.Euler(38, 32, 0);
            holder.transform.rotation = titleTurn;
            titleShot = holder.AddComponent<CinemachineCamera>();
            titleShot.Priority = 200;
            var lens = LensSettings.FromCamera(world.View);
            lens.OrthographicSize = 7.4f;
            titleShot.Lens = lens;
            titleShot.transform.position = TitlePlace();
            holder.SetActive(true);
        }

        private Vector3 TitlePlace()
        {
            float t = Time.unscaledTime * 0.05f;
            var middle = new Vector3(-2.5f + 3.5f * Mathf.Sin(t), 0, 1 + 1.5f * Mathf.Cos(t * 0.8f));
            return middle - titleTurn * Vector3.forward * 32;
        }

        private void HideTitle()
        {
            Screen.ShowTitle(false);
            if (titleShot)
                Destroy(titleShot.gameObject);
            titleShot = null;
        }

        private void OnDestroy()
        {
            LeaveCoop();
            reader?.Dispose();
            Scribe?.Close();
            if (progress != null && world && world.Village && world.Village.Society != null)
                world.Village.Society.Changed -= Restless;
        }
    }
}
