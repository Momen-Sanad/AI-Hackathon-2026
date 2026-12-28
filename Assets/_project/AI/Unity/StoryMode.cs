using System;
using System.Collections;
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
        /// <summary>The film after the title. Null when it is switched off, and after Play again.</summary>
        internal IntroFilm Film { get; private set; }
        private bool skippedDays;
        /// <summary>How far the villagers trust the player. After the official it includes the answer.</summary>
        internal TrustModel Trust => Log == null || !world.Tuning.Features.Official ? null
            : Official && Official.Trust != null ? Official.Trust : TrustModel.From(Log, world.Village.Society.Agents.Select(agent => agent.Id));
        private int seenSources;
        internal Chapter Now => progress?.Now ?? Chapter.Title;
        /// <summary>From the first chapter to the end. The buttons and keys of the demo rest meanwhile.</summary>
        internal bool IsRunning => progress != null && !freePlay && Now != Chapter.Title;
        /// <summary>True while a screen covers the village.</summary>
        internal bool CoversGame => progress != null && !freePlay && (Now == Chapter.Title || Now == Chapter.Stone || inCard);
        /// <summary>
        /// True while what villagers think would cover something the player has to click or read. AI Mind and Minds bring
        /// it back.
        /// </summary>
        internal bool HidesMinds => IsInTheWay && !mindsAsked && !world.Dashboard.IsOpen;
        private bool IsInTheWay => progress != null && !freePlay && (CoversGame || AsksForThing || world.Village.ShowsSigns || !world.Help.ShowsMinds);
        /// <summary>The word that this chapter is about, for the maps. In free play it is the last one the player taught.</summary>
        internal string Word => !IsRunning ? world.LastWord ?? Water : Now switch
        {
            Chapter.EmptyBowl => world.Village.Society.Knows(world.Village.Society.Find("meryt"), Hungry) ? Many : Hungry,
            Chapter.WeAreHungry => Hungry,
            _ => Water
        };
        /// <summary>True while the player walks to the House of Life.</summary>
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
            if (returning != null)
                Next = Opening.Story;
            meryt = world.Minds.FirstOrDefault(mind => mind.Brain.Profile.Id == "meryt");
            amennakht = world.Minds.FirstOrDefault(mind => mind.Brain.Profile.Id == "amennakht");
            // Only the village has everything the story needs.
            if (Next == Opening.FreePlay || !world.Player || !meryt || !amennakht || world.Village.Society.Agents.Count < 5)
            {
                freePlay = true;
                returning = null;
                return;
            }
            first = Next == Opening.Story ? nextChapter : Chapter.Title;
            nextChapter = Chapter.Title;
            script = AIData.LoadStory();
            var writer = new StoryWriter(script, world.Concepts);
            progress = new StoryProgress(world.Tuning.Transmission.KnowThreshold);
            Log = new StoryLog();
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
                Official = OfficialScreen.Create(world, transform, script);
            if (world.Tuning.Features.Scribe)
            {
                Scribe = new ScribeDesk();
                Scribe.WarmUp();
            }
            Stone.SourcesAsked += ShowSources;
            Screen.Begun += Begin;
            Screen.FreePlay += PlayFreely;
            Screen.ChaptersAsked += world.Maps.OpenChapters;
            Screen.Chosen += Record;
            Stone.Again += () => Open(Opening.Story);
            world.Village.Society.Changed += Restless;
            world.EmptyDictionary();
            Keeper = SaveKeeper.Create(world, this);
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
            if (Now == Chapter.WeAreHungry && !isPassing && days is { IsOver: false })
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
            HideTitle();
            Screen.ShowTeamPanels(true);
        }

        // What happened in the game. The other parts of it call these.
        internal void Taught(VillagerMind villager, string concept)
        {
            if (!IsRunning)
                return;
            Log.Taught(villager.Brain.Profile.Id, concept);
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
                ReachedMeryt = Away(meryt.transform) < MeetDistance || world.Pad.Villager == meryt,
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

        private bool HeardWater => Log.Events.Any(item =>
            item.Kind == StoryEventKind.Passed && item.Target == "amennakht" && item.Concept == Water);

        private float Away(Transform who) =>
            Vector3.ProjectOnPlane(who.position - world.Player.position, Vector3.up).magnitude;

        private IEnumerator Tell()
        {
            bool goesOn = returning != null;
            if (goesOn)
            {
                // Everybody has to stand in the village first.
                yield return null;
                if (!Return())
                    yield break;
            }
            while (!hasBegun)
                yield return null;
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
                bool wasOver = goesOn && progress.IsDone(Facts());
                goesOn = false;
                if (!isPrepared && !wasOver)
                    yield return Introduce();
                var chapter = Now;
                Enter(chapter, isPrepared);
                skip |= isPrepared;
                while (!progress.IsDone(Facts()))
                {
                    if (skip)
                    {
                        skip = false;
                        SkipChapter();
                        checkAt = 0;
                        continue;
                    }
                    Follow(chapter);
                    yield return null;
                }
                if (chapter == Chapter.WeAreHungry && !skippedDays)
                    Scribe?.Write(Log, world.Village.Society);
                if (!wasOver || Screen.Asked != null)
                    yield return Linger(chapter);
                Leave(chapter);
                if (chapter == Chapter.Scribe && !skip && Papyrus)
                {
                    yield return WalkToHouse();
                    if (!skip)
                        yield return ReadPapyrus();
                }
                if (chapter == Chapter.EmptyBowl && !skip && world.Tuning.Features.RealSigns)
                    yield return ReadRealSigns();
                if (chapter == Chapter.WeAreHungry && Official)
                    yield return MeetOfficial();
                progress.Advance(Facts());
                skip = false;
            }
            Screen.ShowWork(false);
            Screen.ShowGoal(null, null, false, false);
            yield return Introduce();
            yield return Stone.Play(Log, Official && !Official.IsSkipped ? Official.Chosen : null, Scribe);
        }

        /// <summary>The papyrus lies in the House of Life. Without an open way there, it is read where the player stands.</summary>
        private void FindHouse()
        {
            var place = world.Places.FirstOrDefault(item => item.Id == "house_of_life");
            if (place == null || !NavMesh.SamplePosition(new Vector3((float)place.X, 0, (float)place.Z), out var ground, 3, NavMesh.AllAreas)
                || !NavMesh.SamplePosition(meryt.Home, out var start, 2, NavMesh.AllAreas))
                return;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(start.position, ground.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                return;
            house = new GameObject("House of Life").transform;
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
            while (Away(house) > HouseDistance && !skip)
            {
                Aim(house, null);
                stuck |= Time.time - goalSince > HintSeconds;
                bool reading = world.Guide.IsReading;
                Screen.ShowGoal(reading ? null : text.Goals[goalKey], stuck || world.Help.ShowsHints ? text.Hints[goalKey] : null, world.Pad.IsOpen, false);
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
            while (words.Count > 0 && !skip)
            {
                bool withHim = world.Pad.Villager == amennakht;
                var lesson = amennakht.Teacher.Now;
                bool isOver = lesson.State is LessonState.Correct or LessonState.Revealed;
                bool isOurs = lesson.Concept?.Id == words[0];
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
                Screen.ShowGoal(reading ? null : text.Goals[goalKey], showsHint ? text.Hints[goalKey] : null, world.Pad.IsOpen, false);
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
            // Chapter 5 is at the well again, and nobody has to walk the whole way back.
            if (house)
                MovePlayer(meryt.Home + Vector3.back * 4);
            inCard = IsReadingPapyrus = false;
        }

        /// <summary>The scene between chapters 6 and 7. It comes for a presenter who skipped the strike, too.</summary>
        private IEnumerator MeetOfficial()
        {
            // A saved game may have his answer already.
            if (Official.Chosen != null)
            {
                Lament();
                yield break;
            }
            skip = false;
            inCard = IsWithOfficial = true;
            Screen.ShowGoal(null, null, false, false);
            Screen.ShowWork(false);
            Sources.Close();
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
            inCard = false;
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
                    AskAgain();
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
        }

        /// <summary>One moment of a chapter: what to do now, and where the light is.</summary>
        private void Follow(Chapter chapter)
        {
            bool withMeryt = world.Pad.Villager == meryt, withAmennakht = world.Pad.Villager == amennakht;
            switch (chapter)
            {
                case Chapter.Arrival:
                    Greet();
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
                    if (!world.Pad.IsOpen && !world.Spreading.IsRunning)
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
            Screen.ShowGoal(reading ? null : text.Goals[goalKey], stuck || world.Help.ShowsHints ? text.Hints[goalKey] : null, world.Pad.IsOpen, strip);
            Screen.ShowWork(!reading && !world.Pad.IsOpen);
            Screen.ShowJournal(Log, chapter > Chapter.Arrival);
            world.Bar.ShowSources(Sources.Opened.Count, Sources.Count, Sources.Opened.Count <= seenSources);
            world.Bar.ShowDay(chapter == Chapter.WeAreHungry && !days.IsOver, !isPassing);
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

        private void Goal(string key)
        {
            if (key == goalKey)
                return;
            goalKey = key;
            mindsAsked = false;
            Restless();
        }

        private bool Asks(VillagerMind villager) => villager.Brain.Now.State == MindState.AwaitingConfirm;
        private bool HasTaught(string word) => Log.Events.Any(item => item.Kind == StoryEventKind.Taught && item.Who == "meryt" && item.Concept == word);
        private ConceptObject ThingFor(string word) => world.FindObject(word, meryt.Home);

        private bool IsWrong() => world.Pad.Villager is { } villager
            && (villager.Brain.Now.State == MindState.Confused || villager.Teacher.Now.Try > 1);

        private void Aim(Transform person, ConceptObject thing) => world.Guide.Aim(person, thing ? thing.transform : null);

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
                days.NextDay();
                world.Sound.Cue("a_day_passes");
                world.Village.ShowDay();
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
            Sunlight = Color.Lerp(Sunlight, Color.Lerp(daylight, daylight * new Color(1, 0.74f, 0.50f), Trouble), Time.deltaTime);
            if (!world.Residents || !world.Residents.Night)
                sun.color = Sunlight;
        }

        /// <summary>For the presenter: on to the next chapter, with everything in place that it needs.</summary>
        internal void Skip()
        {
            if (Film && Film.IsRunning)
                Film.Skip();
            else if (Now == Chapter.Title)
                Begin();
            else if (Stone.Page > 0)
                Stone.Continue();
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
                    string sign = world.Spreading.Transmission.SignFor(meryt.Brain, Water);
                    for (int lesson = 0; lesson < 5 && SharedLanguage.Belief(amennakht.Brain, Water) < world.Tuning.Transmission.KnowThreshold; lesson++)
                        amennakht.Brain.Lexicon.Hear(sign, Water);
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
                    skippedDays = true;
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
            if (Log.Events.Count(item => item.IsSkipped) > before)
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
            reader?.Dispose();
            Scribe?.Close();
            if (progress != null && world && world.Village && world.Village.Society != null)
                world.Village.Society.Changed -= Restless;
        }
    }
}
