using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EgyptianVillage;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using static Thoth.AI.Game.Editor.PlayModeCheck;
using Object = UnityEngine.Object;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Plays the whole story with a virtual mouse, from the title to the last line. "story" plays it well, then clicks
    /// Play again and goes through it with the presenter's shortcut. "storywrong" makes every mistake a player can make.
    /// </summary>
    internal static class StoryCheck
    {
        private static readonly Vector3 BesideMeryt = new(1.0f, 0, -2.8f);
        private static readonly Vector3 BesideAmennakht = new(4.9f, 0, 0.6f);

        public static void Run() => Begin("story", VillageMenu.ScenePath);

        private static AIWorld World => AIWorld.Instance;
        private static StoryMode Story => World.Story;
        private static VillagerMind Mind(string id) => World.Minds.First(mind => mind.Brain.Profile.Id == id);
        private static VillageInteractionUI Player => Object.FindFirstObjectByType<VillageInteractionUI>();

        private static StoryQuests Quests => Story.Quests;
        private static RisingVillage Rising => Story.Rising;
        private static int fullMarket;
        private static bool IsDone(string quest) => Quests.Book.StateOf(quest) == QuestState.Done;

        private static float silent, silentNow, openest;

        /// <summary>Listens in every frame: both layers must never be silent together.</summary>
        internal static void Listen()
        {
            if (!World || !World.Sound || Time.timeSinceLevelLoad < 3)
                return;
            bool isSilent = World.Sound.Power < 0.9f;
            if (isSilent && silentNow == 0)
                Log($"   silent: {World.Sound.State}");
            silentNow = isSilent ? silentNow + Time.unscaledDeltaTime : 0;
            silent = Mathf.Max(silent, silentNow);
            if (World.Sound.Loop == "6_we_are_hungry")
                openest = Mathf.Max(openest, World.Sound.Cutoff);
        }

        public static IEnumerator Check()
        {
            float start = Time.time;
            yield return Title();
            yield return PassFilm("clicks");
            yield return Arrival();
            yield return Ends(Chapter.Arrival, "watch");
            yield return FirstWord(false);
            yield return Ends(Chapter.FirstWord, "watch");
            yield return WordTravels();
            yield return Ends(Chapter.WordTravels, "watch");
            yield return Scribe(false);
            yield return Ends(Chapter.Scribe, "watch");
            yield return EmptyBowl(true);
            yield return RealSigns(false);
            yield return Ends(Chapter.EmptyBowl, "watch");
            yield return Hungry(false);
            yield return Official(Answer.Truth);
            yield return Ends(Chapter.WeAreHungry, "watch");
            yield return Stone("water", "hungry", "many");
            Log($"ok: from the title to the last line in {Time.time - start:0} seconds of play");
            string days = string.Join(" ", World.Village.Society.Agents.Where(agent => agent.OnStrike).Select(agent => agent.JoinedOn + 1).OrderBy(day => day));
            Log($"ok: on {World.Help.Difficulty} they joined the strike on day {days}");
            int By(int day) => World.Village.Society.Agents.Count(agent => agent.OnStrike && agent.JoinedOn + 1 <= day);
            Require(World.Help.Difficulty is Difficulty.Easy or Difficulty.Hard || By(4) == 0 && By(5) == 1 && By(6) == 3 && By(7) < 5 && By(8) == 5, "one on day 5, three by day 6 and all five by day 8");
            if (Level() is { } level)
            {
                Require(World.Help.Difficulty == level, "the story was played on " + level);
                yield break;
            }

            var before = World;
            yield return Click(Centre(Story.Stone.AgainButton));
            yield return Until(() => World && World != before && Story.Now == Chapter.Arrival, 20, "Play again starts the story again");
            Require(World.Village.Society.Day == 0 && World.Minds.All(mind => mind.Brain.Lexicon.KnownGlyphs.Count == 0)
                && Story.Log.Events.Count == 0, "and nobody remembers the last game");
            yield return SkipThrough();
        }

        public static IEnumerator CheckMistakes()
        {
            yield return Title();
            yield return PassFilm("escape");
            yield return Arrival();
            yield return Ends(Chapter.Arrival, "skip");
            yield return FirstWord(true);
            yield return Ends(Chapter.FirstWord, "leave");
            yield return WordTravels();
            yield return Ends(Chapter.WordTravels, "shortcut");
            yield return Scribe(true);
            yield return Ends(Chapter.Scribe, "skip");
            yield return EmptyBowl(false);
            yield return RealSigns(true);
            yield return Ends(Chapter.EmptyBowl, "leave");
            yield return Hungry(true);
            yield return Official(Answer.Names);
            yield return Ends(Chapter.WeAreHungry, "skip");
            yield return Stone("water", "many");
        }

        /// <summary>Goes to the strike with the shortcut, plays it, stays silent and goes on to the last line. It takes a minute.</summary>
        public static IEnumerator CheckEnding()
        {
            yield return Wait(1);
            yield return Click(Centre(Story.Screen.BeginButton));
            yield return PassFilm("shortcut");
            yield return Until(() => Story.Now == Chapter.Arrival && Story.Screen.IsCardVisible
                && (!World.Tuning.Features.TruthLabels || Story.Screen.Labels.Count == 2), 30, "a card, with two labels when they are on");
            yield return Wait(0.6f);
            yield return Capture("1-labels");
            foreach (var chapter in new[] { Chapter.FirstWord, Chapter.WordTravels, Chapter.Scribe, Chapter.EmptyBowl, Chapter.WeAreHungry })
            {
                yield return Wait(0.3f);
                yield return PressCtrl(Key.RightArrow);
                yield return Until(() => Story.Now == chapter, 6, $"Ctrl + Right goes to {chapter}");
            }
            yield return Hungry(false, true);
            yield return Official(Answer.Silence);
            yield return Ends(Chapter.WeAreHungry, "fail");
            yield return Until(() => Story.Stone.Page == 1 && Story.Stone.IsCarved, 60, "the stone is carved");
            Require(Story.Stone.Record.All(line => line.Day == 0), "after silence the strike is missing on the stone");
            Require(World.Sound.Loop == StoryScore.Lament, "the lament goes on: " + World.Sound.Loop);
            yield return Capture("7-stone");
            yield return Click(Centre(Story.Stone.NextButton));
            for (int page = Story.Stone.HomePage; page > 0 && page < Story.Stone.HomePage + 2; page++)
            {
                yield return Until(() => Story.Stone.Page == page && Story.Stone.IsCarved, 30, "the way home");
                Require(Story.Stone.Film && Story.Stone.Film.IsOver, "the end of the film was played");
                yield return Capture("7-home" + page);
                yield return Click(Centre(Story.Stone.NextButton));
            }
            if (Story.Stone.ScribePage > 0)
            {
                yield return Until(() => Story.Stone.Page == Story.Stone.ScribePage && Story.Stone.IsCarved, 30, "the scribe's page");
                CheckScribe();
                yield return Capture("7-scribe");
                yield return Click(Centre(Story.Stone.NextButton));
            }
            yield return Until(() => Story.Stone.Page == Story.Stone.MirrorPage && Story.Stone.IsCarved, 15, "the mirror");
            yield return Capture("7-mirror");
            Require(Story.Stone.Mirror[0].IsSkipped && Story.Stone.Mirror.Skip(1).All(row => !row.IsSkipped), "only the first line was skipped");
            Require(World.Sound.Loop == "7_the_stone", "from the mirror on the music is the same after every ending: " + World.Sound.Loop);
            Require(silent < 0.2f && World.Sound.Restarts == 0, $"the music never stopped, at most {silent:0.00} s");
        }

        /// <summary>
        /// The end of a chapter. "watch" sees all of it, "skip" leaves on the page, "leave" in the trailer, "shortcut" with
        /// the presenter's key, and "fail" has a trailer that cannot be shown. Afterwards everything is where it was.
        /// </summary>
        private static IEnumerator Ends(Chapter chapter, string way)
        {
            var ends = Story.Endings;
            if (!ends)
                yield break;
            int number = (int)chapter;
            yield return Until(() => ends.Now == ChapterEndScreen.Phase.Summary, 40, $"the end of chapter {number}");
            // A lesson may just be over. Its camera still moves back behind the page.
            var brain = World.View.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            yield return null;
            yield return Until(() => !brain.IsBlending, 5, "the camera rests");
            var clock = Object.FindFirstObjectByType<DayTimeHudController>();
            var agent = Player.GetComponent<UnityEngine.AI.NavMeshAgent>();
            var before = (place: Player.transform.position, time: clock.NormalizedDayProgress, day: World.Village.Society.Day, life: World.Residents ? World.Residents.Life.Time : 0,
                events: Story.Log.Events.Count, size: World.View.orthographicSize);
            Require(Story.CoversGame && Story.Now == chapter && ends.Shown.Chapter == chapter, "the village rests, and the page is about this chapter");
            string page = string.Join(" | ", ends.GetComponentsInChildren<TMP_Text>().Select(text => text.text));
            Require(page.Contains($"Chapter {number} finished") && !page.Contains("{"), "it says that the chapter is finished");
            Require(ends.Shown.Lines.Count is >= 1 and <= 3 && ends.Shown.Lines.All(line => page.Contains(line.English)), "and what happened: " + string.Join(" / ", ends.Shown.Lines.Select(line => line.English)));
            Require(ends.Shown.Signs.SequenceEqual(chapter == Chapter.FirstWord ? new[] { "water" } : chapter == Chapter.EmptyBowl ? new[] { "hungry", "many" } : new string[0]), "the signs taught in it");
            if (Quests)
                Require(ends.Shown.HasPiece, "a new memory piece");
            if (chapter == Chapter.WeAreHungry && Story.Official)
                Require(ends.Shown.Choice != null, "the answer to the official: " + ends.Shown.Choice?.English);
            yield return Wait(0.4f);
            yield return Capture($"{number}-end-{way}");
            ChapterEndScreen.FailsOnPurpose = way == "fail";
            if (way == "shortcut")
                yield return PressCtrl(Key.RightArrow);
            else
                yield return Click(Centre(way == "skip" ? ends.SkipButton : ends.ContinueButton));
            if (way is "watch" or "leave")
            {
                yield return Until(() => ends.Now == ChapterEndScreen.Phase.Trailer, 3, "a look ahead begins");
                var shots = AIData.LoadStory().Trailers[chapter + 1].Shots;
                for (int i = 0; i < (way == "watch" ? shots.Count : 1); i++)
                {
                    yield return Until(() => ends.ShotsShown == i + 1, 8, $"picture {i + 1}: {shots[i].Line.English}");
                    yield return Wait(1.6f);
                    Require(ends.Caption == shots[i].Line.English, "with its line");
                    if (way == "watch")
                        yield return Capture($"{number}-next{i + 1}");
                }
                Require(World.Sound.Loop == (World.Sound.Instead ?? StoryScore.LoopFor(chapter + 1, true)) || World.Sound.Loop == StoryScore.LoopFor(chapter + 1, false), "with the music of the next chapter: " + World.Sound.Loop);
                if (way == "leave")
                    yield return Click(Centre(ends.SkipButton));
            }
            yield return Until(() => ends.Now == ChapterEndScreen.Phase.None, 8, "it is over");
            if (way == "watch")
                Require(ends.TrailerSeconds is > 9.5f and < 16, $"the look ahead took {ends.TrailerSeconds:0.0} s");
            if (way == "fail")
                Require(ends.Problem != null && ends.ShotsShown == 0, "a trailer that fails is left out: " + ends.Problem);
            ChapterEndScreen.FailsOnPurpose = false;
            Require(Vector3.Distance(before.place, Player.transform.position) < 0.05f && !agent.isStopped, "the player stands where they stood");
            Require(Mathf.Abs(clock.NormalizedDayProgress - before.time) < 0.004f && World.Village.Society.Day == before.day, "no time went by");
            Require((World.Residents ? World.Residents.Life.Time : 0) - before.life < 0.1 && Story.Log.Events.Count == before.events, "and nobody did anything");
            Require(Mathf.Abs(World.View.orthographicSize - before.size) < 0.3f, $"the camera is back, {before.size:0.0} and {World.View.orthographicSize:0.0}");
            Require(Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(item => item.isRootCanvas && item.name is "Quests" or "Story goal" or "Bar").All(item => item.enabled), "every panel can be seen again");
            yield return Until(() => Story.Now == chapter + 1, 5, "the next chapter comes");
        }

        /// <summary>Starts from every chapter, each time on another difficulty, and plays it to its end.</summary>
        public static IEnumerator CheckStarts()
        {
            foreach (var (chapter, level) in new[] { (Chapter.FirstWord, Difficulty.Easy), (Chapter.WordTravels, Difficulty.Hard), (Chapter.Scribe, Difficulty.Adaptive),
                (Chapter.EmptyBowl, Difficulty.Normal), (Chapter.WeAreHungry, Difficulty.Easy), (Chapter.Stone, Difficulty.Hard) })
            {
                Log($"== from {chapter} on {level}");
                var before = World;
                World.SetDifficulty(level);
                StoryMode.Open(StoryMode.Opening.Story, chapter);
                // Whoever starts at the stone meets the official first: his question belongs to its story.
                bool official = chapter == Chapter.Stone && Story.Official;
                yield return Until(() => World && World != before && Story.Screen && (official ? Story.IsWithOfficial : Story.Now == chapter), 25, "the story starts there");
                Require(World.Help.Difficulty == level, "on this difficulty");
                Require(!Story.Endings || Story.Endings.Shown == null, "without an ending for what was not played");
                Require(!Quests || Quests.Book.Pieces == (Story.Now == Chapter.Stone ? 1 : 0), "and without its memory pieces");
                switch (chapter)
                {
                    case Chapter.FirstWord: yield return FirstWord(false); break;
                    case Chapter.WordTravels: yield return WordTravels(); break;
                    case Chapter.Scribe: yield return Scribe(false); break;
                    case Chapter.EmptyBowl:
                        yield return EmptyBowl(true);
                        yield return RealSigns(false);
                        break;
                    case Chapter.WeAreHungry:
                        yield return Hungry(false);
                        yield return Official(Answer.Lie);
                        break;
                    default:
                        yield return Official(Answer.Truth);
                        yield return Until(() => Story.Stone.Page == 1 && Story.Stone.IsCarved, 60, "the stone is carved");
                        Require(!Quests || Quests.Book.Pieces == 1 && Quests.Book.HasPiece(Chapter.Stone), "with the piece of the stone and no other");
                        Require(!Story.Endings || Story.Endings.Shown == null, "and still without an ending for what was not played");
                        break;
                }
                if (chapter != Chapter.Stone)
                    yield return Ends(chapter, chapter == Chapter.Scribe ? "watch" : "leave");
            }
            World.SetDifficulty(Difficulty.Adaptive);
        }

        /// <summary>The film: played to its end, skipped in each way, switched off, missing and broken.</summary>
        public static IEnumerator CheckFilm()
        {
            foreach (var (trial, way) in new[] { (IntroFilm.Trial.None, "watch"), (IntroFilm.Trial.None, "escape"), (IntroFilm.Trial.Off, ""),
                (IntroFilm.Trial.Missing, ""), (IntroFilm.Trial.Broken, "") })
            {
                Log($"== film: {trial} {way}");
                var before = World;
                IntroFilm.Forget();
                IntroFilm.Try = trial;
                StoryMode.Open(StoryMode.Opening.Title);
                yield return Until(() => World && World != before && Story.Screen && Story.Screen.IsTitleVisible, 20, "the title");
                yield return Wait(1.5f);
                float begun = Time.realtimeSinceStartup;
                yield return Click(Centre(Story.Screen.BeginButton));
                if (way != "")
                    yield return PassFilm(way);
                bool isTold = way == "";
                yield return Until(() => Story.Now == Chapter.Arrival && Story.Screen.IsCardVisible, 12, "the first chapter begins");
                Log($"   the chapter came {Time.realtimeSinceStartup - begun:0.0} s after the click; {Story.Film?.End}, {Story.Film?.Problem}");
                Require(!Story.Film || !Story.Film.IsRunning, "the film is over");
                Require(IntroFilm.WasShown != isTold, isTold ? "the cards tell the beginning" : "the film told the beginning");
                string first = isTold ? "You were" : "You woke up";
                yield return Until(() => !Story.Screen.Card.StartsWith("The arrival"), 6, "the title card goes by itself");
                Require(Story.Screen.Card.StartsWith(first), "the next card: " + Story.Screen.Card);
                yield return Until(() => World.Sound.Calm >= 1, 3, "the village can be heard again");
                Require(World.Sound.Loop == "1_arrival", "the music of the chapter");
                // Without the film there are five cards, of 7 s each.
                yield return Until(() => !Story.CoversGame, 45, "the village");
                // With the quests the player looks around the village before meeting Meryt.
                Require(Story.Screen.Goal.StartsWith(Story.Quests ? "First, visit the market" : "Walk to"), "the goal: " + Story.Screen.Goal);
            }
            IntroFilm.Try = IntroFilm.Trial.None;
        }

        /// <summary>Goes through the film. Nothing of the village may happen meanwhile.</summary>
        internal static IEnumerator PassFilm(string way)
        {
            var film = Story.Film;
            Require(film, "there is a film");
            yield return Until(() => film.IsPlaying && film.Position > 0.5 || film.Problem != null, 8, "the film plays");
            Require(film.Problem == null, "without a problem " + film.Problem);
            Require(film.CoversAll && Story.Now == Chapter.Title && World.Sound.Calm < 0.05f && !Story.IsRunning, "it covers everything, and the village and its music rest");
            var at = Player.transform.position;
            if (way == "watch")
            {
                var heard = new float[1024];
                float loudest = 0;
                double lag = 0;
                double from = film.Position;
                float since = Time.realtimeSinceStartup;
                int picture = 0;
                double[] moments = { 5, 14, 31, 45, 53, 56.5 };
                yield return Click(At(1000, 450));
                yield return Wait(0.2f);
                Require(film.IsHintVisible, "the first click asks for a second one");
                yield return Capture("film-hint");
                yield return Until(() => !film.IsHintVisible, 4, "the hint goes");
                while (film.End == IntroFilm.Ending.None)
                {
                    film.Sound.GetOutputData(heard, 0);
                    loudest = Mathf.Max(loudest, heard.Max(value => Mathf.Abs(value)));
                    if (film.IsPlaying && film.Position > from)
                        lag = Math.Max(lag, Math.Abs(Time.realtimeSinceStartup - since - (film.Position - from)));
                    if (picture < moments.Length && film.Position >= moments[picture])
                        yield return Capture($"film-{moments[picture++]:0}");
                    yield return null;
                }
                Log($"   {film.Length:0.0} s, at most {lag:0.00} s away from the clock, loudest {loudest:0.00}");
                Require(film.End == IntroFilm.Ending.Watched && picture == moments.Length, "it played to its end");
                Require(loudest > 0.02f, "with sound");
            }
            else if (way == "clicks")
                for (int i = 0; i < 2; i++)
                {
                    yield return Click(At(1000, 450));
                    Require(film.End == (i == 0 ? IntroFilm.Ending.None : IntroFilm.Ending.Skipped), $"click {i + 1}: {film.End}");
                }
            else
            {
                yield return way == "escape" ? Press(Key.Escape) : PressCtrl(Key.RightArrow);
                Require(film.End == IntroFilm.Ending.Skipped, way + " skips the film");
            }
            Require(Vector3.Distance(at, Player.transform.position) < 0.1f && World.Village.Society.Day == 0 && Story.Now == Chapter.Title, "nothing happened in the village");
        }

        private static IEnumerator Title()
        {
            yield return Wait(2);
            Require(Story.Screen.IsTitleVisible && Story.Now == Chapter.Title, "the game opens with its title");
            Require(!World.Bar.IsVisible, "the bar is hidden");
            yield return Capture("0-title");
            var at = Player.transform.position;
            yield return Click(At(1200, 400));
            yield return Wait(0.5f);
            Require(Vector3.Distance(at, Player.transform.position) < 0.1f, "a click beside the buttons does not move the player");
            if (Level() is { } level)
            {
                yield return Click(Centre(Story.Screen.Levels.Buttons[(int)level]));
                Require(World.Help.Difficulty == level, level + " is chosen on the title");
                // One of the three is played with large letters.
                if (level == Difficulty.Easy)
                {
                    yield return Click(Centre(Story.Screen.SizeButton));
                    Require(TextSize.IsLarge, "large letters are chosen on the title");
                    yield return Capture("0-large");
                }
            }
            yield return Click(Centre(Story.Screen.BeginButton));
        }

        /// <summary>The difficulty that belongs to the name of the check, for "storyeasy", "storynormal" and "storyhard".</summary>
        private static Difficulty? Level() => Enum.TryParse(Name.Substring("story".Length), true, out Difficulty level) ? level : null;

        /// <summary>Skips the page about the chapter before, for a check that does not look at it.</summary>
        internal static IEnumerator PassEnding(Chapter next)
        {
            var ends = Story.Endings;
            if (!ends)
                yield break;
            yield return Until(() => ends.Now != ChapterEndScreen.Phase.None || Story.Now == next, 40, $"on the way to {next}");
            // It goes dark first, and then has its buttons.
            for (int i = 0; i < 20 && ends.Now != ChapterEndScreen.Phase.None; i++)
            {
                yield return Wait(1.2f);
                if (ends.Now is ChapterEndScreen.Phase.Summary or ChapterEndScreen.Phase.Trailer && ends.SkipButton)
                    yield return Click(Centre(ends.SkipButton));
            }
            yield return Until(() => ends.Now == ChapterEndScreen.Phase.None, 30, "the page is gone");
        }

        /// <summary>Waits for the chapter, clicks its cards away and lets the camera settle.</summary>
        internal static IEnumerator Opens(Chapter chapter, string picture = null)
        {
            yield return PassEnding(chapter);
            yield return Until(() => Story.Now == chapter && Story.Screen.IsCardVisible, 40, $"the card of {chapter}");
            Require(World.Sound.Loop == StoryScore.LoopFor(chapter, false), $"the music of {chapter}: {World.Sound.Loop}");
            Require(World.Sound.Drift < 0.15f, $"it goes on at the place of the last one, {World.Sound.Drift:0.000} s apart, at {World.Sound.Position:0.0} s");
            yield return Wait(0.6f);
            Log($"   card: {Story.Screen.Card}");
            Require(!World.Tuning.Features.TruthLabels || Story.Screen.Labels.Count > 0 || !Story.Screen.Card.Contains("BCE") && !Story.Screen.Card.Contains("wages"), "a card about history has its label");
            if (picture != null)
                yield return Capture(picture);
            if (chapter == Chapter.FirstWord)
                yield return Turned("turn-card");
            for (int i = 0; i < 5 && Story.CoversGame && Story.Now != Chapter.Stone; i++)
            {
                yield return Click(At(800, 200));
                yield return Wait(0.5f);
            }
            yield return Wait(1);
        }

        /// <summary>A quest may have led far away. The last piece of the way is one click, as it always was.</summary>
        private static IEnumerator Beside(Vector3 place)
        {
            if (Quests && Vector3.Distance(Player.transform.position, place) > 6)
                yield return Travel(World, Player, place, () => Vector3.Distance(Player.transform.position, place) < 3);
            yield return WalkTo(World, Player, place);
        }

        internal static IEnumerator Arrival()
        {
            yield return Until(() => Story.Now == Chapter.Arrival && Story.Screen.IsCardVisible, 5, "the first chapter begins");
            yield return Wait(0.6f);
            yield return Capture("1-chapter");
            string first = IntroFilm.WasShown ? "You woke up" : "You were";
            yield return Until(() => Story.Screen.Card.StartsWith(first), 6, $"the title card goes by itself, then: {first}");
            yield return Wait(0.8f);
            yield return Capture("1-card");
            yield return Opens(Chapter.Arrival);
            Require(Story.Screen.Goal.StartsWith(Quests ? "First, visit" : "Walk to"), "the goal: " + Story.Screen.Goal);
            Require(World.Vocabulary != null && World.Guide.ShowsVillager, "a light shows where to go");
            yield return WalkTo(World, Player, new Vector3(-0.3f, 0, -13));
            yield return WalkTo(World, Player, new Vector3(0, 0, -6.4f));
            var voice = Object.FindObjectsByType<GlyphSpeechVillager>(FindObjectsSortMode.None).First(item => item.DisplayName == "West Lane Resident");
            Require(voice.Bubble.IsVisible && voice.Bubble.Reading.Lines[0].All(sign => !sign.IsKnown),
                "a villager speaks, and the player cannot read one sign");
            yield return Capture("1-hieroglyphs");
            if (Quests)
            {
                yield return Sights();
                yield return Travel(World, Player, BesideMeryt, () => Story.Now != Chapter.Arrival || IsDone("meryt"));
            }
            else
                yield return WalkTo(World, Player, BesideMeryt);
        }

        /// <summary>The market and one more place. Meryt waits until then.</summary>
        internal static IEnumerator Sights()
        {
            fullMarket = Rising ? Rising.PiecesShown : 0;
            if (Rising && World.Residents)
                Require(Rising.BasketCount >= 4 && fullMarket == 7 * Rising.BasketCount && Rising.HighestBasket < 0.3f, $"{Rising.BasketCount} full baskets on the ground of the market, at most {Rising.HighestBasket:0.00} m high");
            Require(Quests.IsListVisible && Quests.Pieces.StartsWith("Memory pieces: 0"), "the list of the quests: " + Quests.Pieces);
            RequireApart();
            yield return Travel(World, Player, Quests.PlaceOf("market"), () => IsDone("market"));
            Require(IsDone("market") && Story.Now == Chapter.Arrival, "the market was visited");
            yield return Wait(0.3f);
            Require(Story.Screen.Goal.StartsWith("Speak to the healer"), "the goal: " + Story.Screen.Goal);
            yield return Capture("1-market");
            yield return Travel(World, Player, Quests.PlaceOf("houses"), () => Quests.AskButton.isActiveAndEnabled);
            // The button floats beside somebody: it is clicked when the player and the view stand still, not while both move.
            yield return Wait(0.8f);
            if (!Quests.AskButton.isActiveAndEnabled)
                yield return Travel(World, Player, Quests.PlaceOf("houses"), () => Quests.AskButton.isActiveAndEnabled);
            Require(Quests.AskButton.isActiveAndEnabled, "a button beside the healer");
            yield return Click(Centre(Quests.AskButton));
            Require(IsDone("place"), "the healer gave directions");
            yield return Wait(0.3f);
            Require(Story.Screen.Goal.StartsWith("Walk to"), "now Meryt: " + Story.Screen.Goal);
            yield return Capture("1-houses");
        }

        /// <summary>The list covers no other panel.</summary>
        private static void RequireApart()
        {
            Rect Of(RectTransform box)
            {
                var corners = new Vector3[4];
                box.GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }
            var list = Of(Quests.ListBox);
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(canvas => canvas.isRootCanvas
                && canvas.renderMode != RenderMode.WorldSpace && canvas.transform != Quests.ListBox.parent))
                foreach (var image in canvas.GetComponentsInChildren<UnityEngine.UI.Image>().Where(image => image.color.a > 0.3f && image.enabled))
                {
                    var other = Of(image.rectTransform);
                    // The names of the villagers walk about, and a dark sheet covers everything.
                    if (other.width < Screen.width * 0.9f && !canvas.GetComponentInParent<VillageInteractionUI>() && list.Overlaps(other))
                        throw new InvalidOperationException($"The list of the quests covers {canvas.name}/{image.name}.");
                }
            Log("ok: the list covers no other panel");
        }

        internal static IEnumerator FirstWord(bool mistakes)
        {
            yield return Opens(Chapter.FirstWord);
            Require(Story.Screen.Goal.StartsWith("Click Meryt"), "the goal: " + Story.Screen.Goal);
            if (mistakes)
            {
                yield return Until(() => Story.Screen.Hint.Length > 0, 45, "a hint after 40 seconds: ");
                yield return Capture("2-hint");
            }
            var meryt = Mind("meryt");
            yield return OpenPad(World, Player, "Meryt");
            yield return Wait(1.2f);
            Require(Story.Screen.Goal.Contains("water"), "the goal: " + Story.Screen.Goal);
            yield return Capture("2-pad");
            yield return Turned("turn-lesson");
            // Turning the phone clears the strokes, so this is a drawing of its own.
            yield return Draw(Wave);
            yield return Turned("turn-drawing");
            if (mistakes)
            {
                // Nothing pointed at, and every guess refused.
                for (int guess = 0; guess < 3 && meryt.Brain.Now.State != MindState.Confused; guess++)
                {
                    if (guess == 0)
                    {
                        yield return Draw(Wave);
                        yield return Click(Centre(World.Pad.SpeakButton));
                    }
                    yield return Until(() => meryt.Brain.Now.State == MindState.AwaitingConfirm, 12, "a guess");
                    yield return Click(Centre(World.Pad.NoButton));
                    yield return Wait(0.3f);
                }
                Require(meryt.Brain.Now.State == MindState.Confused, "Meryt is confused");
                yield return Wait(0.5f);
                Require(Story.Screen.Hint.Length > 0, "the story helps: " + Story.Screen.Hint);
                Require(Story.Now == Chapter.FirstWord && !Story.Log.Events.Any(), "and nothing was recorded");
            }
            for (int lesson = 0; lesson < 6 && Story.Now == Chapter.FirstWord && Belief("water") < 0.6; lesson++)
                yield return Teach(meryt, "water", new Func<float, Vector2>[] { Wave }, lesson == 0 ? "2-guess" : null);
            Require(Belief("water") >= 0.6, $"Meryt knows water: {Belief("water"):P0}");
            yield return Capture("2-learned");
            if (Quests)
                yield return AskForWater(mistakes);
        }

        /// <summary>The sign is used now, and not taught: nothing is pointed at.</summary>
        private static IEnumerator AskForWater(bool mistakes)
        {
            var meryt = Mind("meryt");
            yield return Until(() => Story.Screen.Goal.StartsWith("Use your sign"), 5, "the goal: ask for water");
            Require(Story.Now == Chapter.FirstWord && IsDone("teachWater"), "the chapter waits for the question");
            for (int time = 0; time < 5 && !IsDone("askWater"); time++)
            {
                bool wrong = mistakes && time == 0;
                foreach (var stroke in wrong ? ThreeBars : new Func<float, Vector2>[] { Wave })
                    yield return Draw(stroke);
                yield return Click(Centre(World.Pad.SpeakButton));
                yield return Until(() => meryt.Brain.Now.State is MindState.AwaitingConfirm or MindState.Confused, 12, "she answers");
                yield return Wait(0.3f);
                yield return Capture(wrong ? "2-ask-wrong" : "2-ask");
                for (int guess = 0; guess < 4 && meryt.Brain.Now.State == MindState.AwaitingConfirm; guess++)
                {
                    bool right = !wrong && meryt.Brain.Now.Guess == "water";
                    yield return Click(Centre(right ? World.Pad.YesButton : World.Pad.NoButton));
                    yield return Wait(0.8f);
                    if (right)
                        break;
                    yield return Until(() => meryt.Brain.Now.State != MindState.Thinking, 12, "she thinks again");
                }
                if (wrong)
                    Require(!IsDone("askWater"), "a wrong sign gets no water");
            }
            Require(IsDone("askWater") && Quests.Book.Notes.Any(note => note.Text.English.Contains("gave you water")), "she gives water, and the journal says so");
            yield return Capture("2-water");
        }

        private static double Belief(string word) => SharedLanguage.Belief(Mind("meryt").Brain, word);

        internal static IEnumerator Teach(VillagerMind villager, string word, Func<float, Vector2>[] sign, string picture)
        {
            yield return Click(World.View.WorldToScreenPoint(World.FindObject(word, villager.transform.position).Middle));
            foreach (var stroke in sign)
                yield return Draw(stroke);
            yield return Click(Centre(World.Pad.SpeakButton));
            yield return Until(() => villager.Brain.Now.State == MindState.AwaitingConfirm, 12, "a guess");
            yield return Wait(0.3f);
            if (picture != null)
                yield return Capture(picture);
            Require(Story.Screen.Goal.StartsWith("Did she"), "the goal: " + Story.Screen.Goal);
            yield return Click(Centre(villager.Brain.Now.Guess == word ? World.Pad.YesButton : World.Pad.NoButton));
            yield return Wait(0.8f);
        }

        /// <summary>Words behind the goal cannot be read.</summary>
        private static void BelowTheGoal()
        {
            if (Rising)
                foreach (var mind in World.Minds)
                    Require(mind.Overlay.TopOnScreen < Story.RoomBelowTheGoal + 0.02f, $"what {mind.Brain.Profile.Name} says and thinks is below the goal: up to {mind.Overlay.TopOnScreen:0.00}");
        }

        private static IEnumerator WordTravels()
        {
            yield return Opens(Chapter.WordTravels);
            if (Quests)
                yield return Travel(World, Player, Quests.PlaceOf("houses"), () => World.Spreading.IsRunning);
            yield return Until(() => World.Spreading.IsRunning, 5, "Meryt sets off by herself");
            Require(Story.Screen.Goal.StartsWith("Watch"), "the goal: " + Story.Screen.Goal);
            yield return Until(() => Mind("meryt").Brain.Now.State == MindState.Teaching, 25, "she teaches Amennakht");
            yield return Wait(0.8f);
            yield return Capture("3-teaching");
            BelowTheGoal();
            yield return Until(() => Story.Log.Events.Any(item => item.Kind == StoryEventKind.Passed), 15, "he has learned the sign");
            yield return Wait(0.6f);
            yield return Capture("3-learned");
            BelowTheGoal();
            if (Quests)
                yield return CarryGrain();
            yield return Until(() => Story.Now != Chapter.WordTravels || Story.Endings && Story.Endings.Now != ChapterEndScreen.Phase.None, 40, "she shows him once more, until he is sure");
            Require(World.Guide.CountSharedWords().Contains("1 of 13"), "water is the first shared word");
        }

        /// <summary>The sack of somebody who would rather leave the job, by their own learned weights.</summary>
        internal static IEnumerator CarryGrain()
        {
            yield return Until(() => Quests.SackPlace != null || !World.Residents, 60, "a sack stands ready");
            if (Quests.SackPlace is not { } place)
                yield break;
            yield return Wait(0.5f);
            Require(IsDone("passWater") && Story.Screen.Goal.Contains(Quests.Owner.Name.English), $"the goal: {Story.Screen.Goal}");
            Log("   " + Quests.Book.Notes.Last().Text.English);
            var before = World.Village.Society.Agents.Select(agent => agent.Hunger).ToList();
            yield return Capture("3-sack");
            yield return Travel(World, Player, place, () => Quests.Carries);
            Require(Quests.Carries && Quests.Book.StepsOf("carryGrain") == 1, "the player carries it");
            yield return Wait(0.5f);
            Require(Story.Screen.Goal.StartsWith("Carry the sack"), "the goal: " + Story.Screen.Goal);
            yield return Capture("3-carry");
            yield return Travel(World, Player, Quests.StorePlace, () => !Quests.Carries);
            Require(IsDone("carryGrain") && !Quests.Carries, "and puts it into the store");
            Log("   " + Quests.Book.Notes.Last().Text.English);
            Require(World.Village.Society.Agents.Select(agent => agent.Hunger).SequenceEqual(before) && World.Village.Society.Day == 0, "the five of the story are as before");
            yield return Capture("3-store");
        }

        /// <summary>Two people, and both answer with what the simulation knows about them.</summary>
        internal static IEnumerator AskAboutGrain()
        {
            for (int i = 0; i < 2; i++)
            {
                yield return Until(() => Story.Screen.Goal.StartsWith("Ask at the docks") && Quests.AskTarget, 10, "the goal: ask about the grain");
                // Whoever the arrow points at may walk on meanwhile.
                for (int time = 0; time < 6 && !Quests.AskButton.isActiveAndEnabled; time++)
                {
                    var who = Quests.AskTarget;
                    var from = who.position;
                    yield return Travel(World, Player, from, () => Quests.AskButton.isActiveAndEnabled || !who || Vector3.Distance(who.position, from) > 3
                        || Vector3.Distance(Player.transform.position, from) < 1);
                    yield return Wait(0.3f);
                }
                Require(Quests.AskButton.isActiveAndEnabled, "a button beside somebody");
                yield return Capture("5-ask" + (i + 1));
                yield return Click(Centre(Quests.AskButton));
                yield return Wait(0.3f);
                Require(Quests.Book.StepsOf("askGrain") == i + 1 && Quests.AnswerShown.Length > 0, "the answer: " + Quests.AnswerShown);
                yield return Capture("5-answer" + (i + 1));
            }
            Require(IsDone("askGrain"), "two different people were asked");
        }

        /// <summary>The page of AI Mind with our villagers and the RL villagers side by side.</summary>
        internal static IEnumerator Compare()
        {
            yield return Until(() => Story.Screen.Goal.StartsWith("Open AI Mind"), 20, "the goal: open AI Mind");
            yield return Capture("6-goal-mind");
            yield return Click(Centre(World.Bar["mind"].Button));
            yield return Wait(0.5f);
            Require(World.Dashboard.IsOpen && IsDone("mind"), "AI Mind is open, and that counts");
            Require(World.Dashboard.GetComponentsInChildren<TMP_Text>().Count(text => text.text.StartsWith("Our villager:")) == 5
                && World.Dashboard.GetComponentsInChildren<TMP_Text>().Count(text => text.text.StartsWith("RL villager ")) == 5, "both are shown for all five");
            yield return Capture("6-mind");
            yield return Press(Key.F9);
            Require(!World.Dashboard.IsOpen, "F9 closes it");
        }

        internal static IEnumerator Scribe(bool mistakes)
        {
            yield return Opens(Chapter.Scribe);
            if (Rising && World.Residents)
            {
                yield return Until(() => Rising.WasTold || World.Residents.Life.IsNight, 60, "somebody says that the grain should be here");
                yield return Wait(0.6f);
                yield return Capture("4-first-sign");
            }
            // For this chapter the scribe sits where the quests put him, in the House of Life.
            yield return Beside(Quests ? Mind("amennakht").transform.position + Vector3.right * 1.3f : BesideAmennakht);
            yield return OpenPad(World, Player, "Amennakht");
            var amennakht = Mind("amennakht");
            // The last click of the way may have opened the pad. Then he may have finished drawing and waits for the answer.
            float opened = Time.time;
            yield return Until(() => amennakht.Teacher.Now.State is LessonState.Showing or LessonState.AwaitingAnswer || Time.time - opened > 5, 8, "a moment for his lesson");
            Require(amennakht.Teacher.Now.State is LessonState.Showing or LessonState.AwaitingAnswer && amennakht.Teacher.Now.Try == 1, $"his lesson begins by itself: {amennakht.Teacher.Now.State}");
            Require(amennakht.Teacher.Now.Concept.Id == "water", "with the player's word");
            yield return PlayerLessonCheck.Ready(amennakht);
            yield return Capture("4-question");
            for (int wrong = 0; mistakes && wrong < 4; wrong++)
            {
                yield return PlayerLessonCheck.Answer(World, amennakht, "sun");
                yield return Wait(0.4f);
                Require(Story.Now == Chapter.Scribe && !Story.Log.Events.Any(item => item.Kind == StoryEventKind.Read), "a wrong answer does not count");
                if (amennakht.Teacher.Now.State == LessonState.Revealed)
                    break;
                yield return Until(() => amennakht.Teacher.Now.State == LessonState.AwaitingAnswer, 20, "another try");
            }
            if (mistakes)
            {
                Require(Story.Screen.Hint.Length > 0, "the story helps: " + Story.Screen.Hint);
                yield return Until(() => amennakht.Teacher.Now.State == LessonState.AwaitingAnswer, 25, "after the answer he asks again by himself");
                yield return Wait(1.2f);
            }
            yield return PlayerLessonCheck.Answer(World, amennakht, "water");
            Require(amennakht.Teacher.Now.State == LessonState.Correct, "the player reads the sign");
            // Who starts from this chapter has never drawn it, and then nothing may look as if they had.
            bool drew = Story.Log.Events.Any(item => item.Kind == StoryEventKind.Taught && item.Concept == "water" && !item.IsSkipped);
            Require(World.OwnSignFor("water") != null == drew && World.Pad.Card.IsPair == drew,
                drew ? "the real hieroglyph stands beside the player's sign" : "no sign of the player, who never drew one");
            yield return Wait(1.2f);
            yield return Capture("4-pair");
            if (Story.Papyrus)
                yield return Papyrus(mistakes);
            else
                Log("the papyrus scene is left out");
        }

        /// <summary>The network reads, and what it is not sure of is read by the player.</summary>
        private static IEnumerator Papyrus(bool mistakes)
        {
            var screen = Story.Papyrus;
            if (Story.HousePlace is { } house)
            {
                yield return Until(() => Story.IsOnTheWay, 15, "the way to the House of Life");
                yield return Wait(1);
                Require(Story.Screen.Goal.StartsWith("Read the papyrus at the grand library") && (World.Help.ShowsWaypoint ? World.Waypoint.IsMarkVisible && World.Waypoint.IsAtEdge : !World.Waypoint.IsMarkVisible),
                    World.Help.ShowsWaypoint ? "an arrow at the edge shows where it is" : "on Hard there is no arrow, only the goal and the map");
                yield return Capture("4-way");
                Player.GetComponent<UnityEngine.AI.NavMeshAgent>().SetDestination(house);
                yield return Until(() => !Story.IsOnTheWay, 90, "the player gets there");
            }
            yield return Until(() => Story.IsReadingPapyrus && Story.Screen.IsCardVisible, 20, "the card of the House of Life");
            yield return Wait(0.6f);
            yield return Capture("4b-card");
            yield return Click(At(1500, 860));
            var signs = World.Tuning.Papyrus.Signs;
            int asked = 0;
            for (int i = 0; i < signs.Count; i++)
            {
                yield return Until(() => screen.Session?.Sign?.Id == signs[i] && (screen.Choices.Count > 0 || screen.NextButton.gameObject.activeSelf), 10,
                    $"the network read {signs[i]}");
                var session = screen.Session;
                Log($"{screen.Bars}; \"{screen.Message}\"");
                Require(session.Reading.Top.Zip(session.Sign.Expected, (now, then) => now.gardiner == then.gardiner
                    && System.Math.Abs(now.probability - then.probability) < 0.006).All(same => same), "the same three answers as in signs.json");
                if (screen.Choices.Count > 0)
                {
                    asked++;
                    Require(session.Reading.Top[0].probability < 0.9 && screen.Choices.Count > 1, "it is not sure, and the player can choose");
                    yield return Capture($"4b-ask{asked}");
                    if (mistakes)
                    {
                        yield return Click(Centre(screen.Choices.First(choice => choice.word != session.Sign.Concept).button));
                        yield return Wait(0.3f);
                        Require(!session.IsRead, "a wrong word is not taken: " + screen.Message);
                    }
                    yield return Click(Centre(screen.Choices.First(choice => choice.word == session.Sign.Concept).button));
                    yield return Until(() => session.IsRead && screen.NextButton.gameObject.activeSelf, 3, "the player reads it");
                    Log(screen.Message);
                }
                else
                    Require(session.Reading.IsSure && session.IsMachineRight, "it is sure, and right");
                yield return Wait(0.3f);
                yield return Capture($"4b-sign{i + 1}");
                yield return Click(Centre(screen.NextButton));
            }
            yield return Until(() => screen.NextButton.gameObject.activeSelf && screen.Session.IsRead && screen.Message.StartsWith("The machine read"), 5, "the end of the papyrus");
            Require(screen.Session.ByMachine + screen.Session.ByPlayer == signs.Count && screen.Session.ByPlayer == asked && asked > 0, screen.Message);
            yield return Wait(0.3f);
            yield return Capture("4b-end");
            yield return Click(Centre(screen.NextButton));
        }

        /// <param name="asksFirst">Whether the two are asked before Meryt learns her words or after that.</param>
        private static IEnumerator EmptyBowl(bool asksFirst)
        {
            yield return Opens(Chapter.EmptyBowl);
            Require(World.Village.RationsLate, "the grain, the wages, is late");
            if (Rising && World.Residents)
            {
                Require(World.Residents.Life.DaysLate >= 1 && World.Residents.Life.TradeSeconds < 6 && World.Residents.Life.Worry > 0, "the nine feel it, too");
                Require(Rising.PiecesShown > 0 && Rising.PiecesShown <= Rising.BasketCount * 3, $"{Rising.PiecesShown} pieces are left in the baskets");
            }
            yield return Capture("5-late");
            if (Quests)
                yield return AskAboutGrain();
            yield return Beside(BesideMeryt);
            yield return OpenPad(World, Player, "Meryt");
            yield return Wait(1.2f);
            var meryt = Mind("meryt");
            var village = World.Village.Society;
            // A person with a round head, as the hint says.
            var figure = new Func<float, Vector2>[]
            {
                t => new Vector2(0.5f + 0.13f * Mathf.Cos(t * 2 * Mathf.PI), 0.78f + 0.13f * Mathf.Sin(t * 2 * Mathf.PI)),
                t => new Vector2(0.5f, 0.64f - 0.4f * t), t => new Vector2(0.3f + 0.4f * t, 0.5f)
            };
            foreach (var (word, sign) in new[] { ("hungry", figure), ("many", ThreeBars) })
            {
                yield return Until(() => Story.Screen.Goal.Contains(word), 10, "the goal for " + word);
                yield return Wait(0.3f);
                Require(World.Minds.All(mind => !mind.Overlay.IsVisible), "no percentages cover the thing to click for " + word);
                for (int lesson = 0; lesson < 5 && !village.Knows(village.Find("meryt"), word); lesson++)
                    yield return Teach(meryt, word, sign, lesson == 0 ? "5-" + word : null);
                Require(village.Knows(village.Find("meryt"), word), $"Meryt knows {word}");
            }

        }

        /// <summary>Amennakht asks for the real hieroglyphs of the two words. With mistakes the first one is never read.</summary>
        internal static IEnumerator RealSigns(bool mistakes)
        {
            if (!World.Tuning.Features.RealSigns)
            {
                Log("the real hieroglyphs of chapter 5 are left out");
                yield break;
            }
            yield return Until(() => Story.IsReadingSigns, 15, "the lesson about the real hieroglyphs");
            yield return Wait(0.5f);
            Require(Story.Screen.Goal.StartsWith("Go to Amennakht"), "the goal: " + Story.Screen.Goal);
            yield return Capture("5b-way");
            var amennakht = Mind("amennakht");
            if (World.Pad.IsOpen)
                World.Pad.Close();
            yield return Beside(BesideAmennakht);
            yield return OpenPad(World, Player, "Amennakht");
            foreach (string word in new[] { "hungry", "many" })
            {
                yield return Until(() => amennakht.Teacher.Now.State == LessonState.Showing && amennakht.Teacher.Now.Concept.Id == word, 12, $"he draws {word} by himself");
                Require(amennakht.Teacher.Now.Sign.Sign == World.Concept(word).HieroglyphId, "and it is the real hieroglyph, not the player's sign");
                yield return PlayerLessonCheck.Ready(amennakht);
                Require(Story.Screen.Goal.StartsWith("What does this"), "the goal: " + Story.Screen.Goal);
                Require(World.Minds.All(mind => !mind.Overlay.IsVisible), "no percentages cover the things to click");
                yield return Capture("5b-" + word);
                bool misses = mistakes && word == "hungry";
                for (int wrong = 0; misses && wrong < World.Tuning.Teaching.MaxTries; wrong++)
                {
                    yield return PlayerLessonCheck.Answer(World, amennakht, "sun");
                    yield return Wait(0.4f);
                    if (amennakht.Teacher.Now.State == LessonState.Revealed)
                        break;
                    yield return Until(() => amennakht.Teacher.Now.State == LessonState.AwaitingAnswer, 20, "another try");
                }
                if (!misses)
                    yield return PlayerLessonCheck.Answer(World, amennakht, word);
                yield return Wait(0.5f);
                Require(amennakht.Teacher.Now.State == (misses ? LessonState.Revealed : LessonState.Correct), $"{word}: {amennakht.Teacher.Now.State}");
                Require(StoryWriter.ReadWords(Story.Log).Contains(word) != misses, "only a right answer is recorded");
                Require(Story.Screen.Goal.Contains(misses ? "Your own sign" : "This hieroglyph goes on your stone"), "the goal: " + Story.Screen.Goal);
                yield return Capture("5b-" + word + (misses ? "-missed" : "-read"));
            }
            yield return Until(() => !Story.IsReadingSigns, 12, "the lesson is over");
            Require(!World.Pad.IsOpen, "and the pad closes");
        }

        /// <param name="closes">Every question of the journal is closed without an answer.</param>
        /// <summary>Two households, and then the temple, where the days can pass.</summary>
        internal static IEnumerator Gather()
        {
            int asked = Quests.Book.StepsOf("households");
            foreach (var door in new[] { "baker", "potter" })
            {
                yield return Travel(World, Player, Quests.PlaceOf(door), () => Quests.AskButton.isActiveAndEnabled);
                yield return Wait(0.8f);
                if (!Quests.AskButton.isActiveAndEnabled)
                    yield return Travel(World, Player, Quests.PlaceOf(door), () => Quests.AskButton.isActiveAndEnabled);
                Require(Quests.AskButton.isActiveAndEnabled, $"a button at the door of the {door}");
                yield return Click(Centre(Quests.AskButton));
                yield return Wait(0.3f);
                Require(Quests.Book.StepsOf("households") > asked++, $"the {door} answered");
            }
            yield return Travel(World, Player, World.Village.GatheringPoint, () => Story.Screen.DayButton.isActiveAndEnabled);
        }

        private static IEnumerator Hungry(bool mistakes, bool closes = false)
        {
            yield return Opens(Chapter.WeAreHungry);
            var screen = Story.Screen;
            var village = World.Village.Society;
            Require(village.Day == 0 && village.Joined == 0, "nobody has stopped working");
            foreach (var label in new[] { "strikePapyrus", "absences", "naunakhte" })
                Require(Story.Sources.Opened.All(card => card.Id != label), $"the source {label} is still closed");
            if (screen.SourcesButton)
            {
                yield return Click(Centre(screen.SourcesButton));
                yield return Wait(0.4f);
                Require(Story.Sources.IsOpen && Story.Sources.Opened.Count == 1, "the journal opens the sources, and one is there");
                yield return Capture("6-sources");
                yield return Click(Centre(Story.Sources.CloseButton));
            }
            Require(World.Sound.Cutoff < 19000, $"the music is duller: {World.Sound.Cutoff:0} Hz");
            yield return Capture("6-first");
            if (Rising)
                Require(World.Village.AllLabelsAreApart, "no label covers another one");
            if (Quests)
                yield return Gather();
            int clicks = 0, questions = 0;
            var suns = new HashSet<string>();
            bool Over() => Story.Now != Chapter.WeAreHungry || Story.IsWithOfficial;
            while (!Over() && clicks < 12)
            {
                yield return Until(() => screen.DayButton.isActiveAndEnabled && screen.DayButton.interactable
                    || Over() || screen.Asked != null || Quests && Quests.Book.StateOf("days") == QuestState.Done, 40, "the day is over");
                if (screen.Asked is { } asked)
                {
                    questions++;
                    Log($"   {asked.Villager}: " + string.Join(" / ", asked.Choices.Select(line => (line == asked.True ? "* " : "") + line.Action)));
                    int right = asked.Choices.ToList().IndexOf(asked.True);
                    if (questions == 1)
                        yield return Capture("6-question");
                    if (mistakes && questions == 1)
                    {
                        yield return Click(Centre(screen.Choices[(right + 1) % 3]));
                        yield return Wait(0.3f);
                        Require(screen.Result.StartsWith("Amennakht shakes"), screen.Result);
                        Require(!Story.Log.Events.Any(item => item.IsConfirmed), "a false line is not recorded");
                        yield return Capture("6-wrong");
                    }
                    if (mistakes && questions == 2 || closes && Quests)
                        yield return Click(Centre(screen.CloseQuestion));
                    else
                    {
                        yield return Click(Centre(screen.Choices[right]));
                        yield return Wait(0.3f);
                        Require(asked.True.IsConfirmed && screen.Result.StartsWith("True"), "the true line is recorded");
                        if (questions == 1)
                            yield return Capture("6-true");
                    }
                    yield return Until(() => screen.Asked == null, 5, "the journal closes");
                }
                if (Over() || !screen.DayButton.isActiveAndEnabled || !screen.DayButton.interactable)
                {
                    yield return Wait(0.3f);
                    if (village.Joined == 5)
                        break;
                    continue;
                }
                // With mistakes the player lets all the days pass first.
                if (Quests && !mistakes && village.Day > 0 && !IsDone("mind"))
                {
                    yield return Compare();
                    continue;
                }
                clicks++;
                if (Rising)
                    suns.Add(Rising.Mood.Light.ToString());
                yield return Click(Centre(screen.DayButton));
                yield return Wait(0.5f);
                Log($"   click {clicks}: " + World.Village.StripText);
                if (clicks == 1)
                    yield return Press(Key.F11);
                yield return Capture("6-click" + clicks);
                if (Rising)
                    Require(World.Village.AllLabelsAreApart, "no label covers another one");
            }
            Require(village.IsStrike && village.Joined == 5, $"all five are on strike after {clicks} clicks and {questions} questions, on day {village.Day + 1}");
            Require(clicks <= 6, "at most six clicks");
            if (Rising)
            {
                Require(suns.Count == clicks, $"{suns.Count} different kinds of light");
                Require(Rising.Moments.Count > 0 && Rising.Moments[0] == village.Agents.Count(agent => agent.JoinedOn == village.Agents.Min(other => other.JoinedOn)),
                    "a short look at whoever stopped working: " + string.Join(", ", Rising.Moments));
            }
            Require(World.Sound.Loops.Contains("6_we_are_hungry"), "with the strike the music changed");
            Require(openest > 21000, $"and opened again: {openest:0} Hz");
            foreach (var agent in village.Agents)
            {
                var said = World.Village.SaidBy(agent.Id);
                Log($"   {agent.Name} says: {string.Join(" + ", said)}");
                Require(!World.Tuning.Features.StrikeSentence || new[] { "many", "hungry" }.Count(word => village.Knows(agent, word)) == said.Count, "exactly the words they know");
            }
            if (Quests && closes)
            {
                yield return Until(() => Quests.Book.StateOf("days") == QuestState.Done, 60, "the last day is over");
                for (int time = 0; time < 2; time++)
                {
                    yield return Until(() => screen.Asked != null, 20, "the journal asks again until one line is written");
                    Require(!IsDone("journal") && !Story.IsWithOfficial, "the official waits");
                    yield return Wait(0.3f);
                    yield return Click(Centre(time == 0 ? screen.CloseQuestion : screen.Choices[screen.Asked.Choices.ToList().IndexOf(screen.Asked.True)]));
                    yield return Until(() => screen.Asked == null, 6, "the journal closes");
                }
            }
            if (Quests && !IsDone("mind"))
            {
                yield return Until(() => Quests.Book.StateOf("days") == QuestState.Done && screen.Asked == null, 60, "the last day is over");
                Require(!Story.IsWithOfficial, "the official waits for the comparison");
                yield return Compare();
            }
            // Before they have all arrived the official may come.
            yield return Capture("6-all");
            yield return Until(() => World.Village.Arrived, 20, "the last one arrives");
            yield return Wait(0.5f);
            yield return Capture("6-strike");
            if (Rising)
                Require(World.Village.LabelsAreApart, "every striker's sign and name can be read");
        }

        /// <summary>True when a good part of a picture isn't its plain background.</summary>
        private static bool IsSomebody(RenderTexture picture)
        {
            var before = RenderTexture.active;
            RenderTexture.active = picture;
            var copy = new Texture2D(picture.width, picture.height, TextureFormat.RGB24, false);
            copy.ReadPixels(new Rect(0, 0, picture.width, picture.height), 0, 0);
            RenderTexture.active = before;
            var pixels = copy.GetPixels32();
            Object.Destroy(copy);
            var corner = pixels[pixels.Length - 1];
            double share = pixels.Count(pixel => Math.Abs(pixel.r - corner.r) + Math.Abs(pixel.g - corner.g) + Math.Abs(pixel.b - corner.b) > 24) / (double)pixels.Length;
            Log($"   {share:P0} of the picture is the official");
            return share > 0.15;
        }

        internal static IEnumerator Official(Answer answer)
        {
            if (!Story.Official)
            {
                Log("the scene with the official is left out");
                yield break;
            }
            if (Rising && Story.Log.Events.Any(item => item.Kind == StoryEventKind.Joined && !item.IsSkipped))
            {
                yield return Until(() => Story.Shots.Now == ChapterEndScreen.Phase.Trailer, 40, "the village looks at the gate");
                for (int i = 0; i < 3 && answer == Answer.Truth; i++)
                {
                    yield return Until(() => Story.Shots.ShotsShown == i + 1, 8, $"picture {i + 1}: {Story.Shots.Caption}");
                    yield return Wait(1.4f);
                    yield return Capture("6a-gate" + (i + 1));
                }
                // The presenter's key goes past it, and gives no answer for the player.
                if (answer == Answer.Silence)
                    yield return PressCtrl(Key.RightArrow);
                else if (answer != Answer.Truth)
                    yield return Click(Centre(Story.Shots.SkipButton));
                Require(Story.Official.Chosen == null, "and nobody has answered yet");
            }
            yield return Until(() => Story.IsWithOfficial && Story.Official.Choices.Count == 4, 40, "an official asks");
            var official = Story.Official;
            yield return Turned("turn-official-" + answer);
            yield return Wait(0.8f);
            string id = answer == Answer.Truth ? "" : "-" + answer;
            yield return Capture("6b-official" + id);
            Require(IsSomebody(official.Picture), "the official can be seen in his picture");
            var before = official.Trust.Villagers.ToDictionary(who => who, official.Trust.Trust);
            Log("   trust: " + string.Join(", ", before.Select(item => $"{item.Key} {item.Value:P0}")));
            Require(Math.Abs(before["meryt"] - (2.0 + Story.Log.Events.Count(item => item.Who == "meryt" && !item.IsSkipped && (item.Kind == StoryEventKind.Taught || item.IsConfirmed)))
                / (4 + Story.Log.Events.Count(item => item.Who == "meryt" && !item.IsSkipped && (item.Kind == StoryEventKind.Taught || item.IsConfirmed)))) < 1e-9, "every true word to Meryt counts, and what was skipped does not");
            yield return Click(Centre(official.Choices[(int)answer]));
            yield return Until(() => official.NextButton && official.NextButton.isActiveAndEnabled, 5, "the villagers have heard it");
            // After silence and a kind lie, somebody who trusted the player little may stay where they were.
            Require(official.Chosen == answer && before.All(item => answer == Answer.Truth ? official.Trust.Trust(item.Key) > item.Value : official.Trust.Trust(item.Key) <= item.Value + 1e-9),
                $"{answer} changes how far they trust the player");
            string page = string.Join(" ", official.GetComponentsInChildren<TMP_Text>().Select(text => text.text));
            Require(page.Contains("What it gives") && page.Contains("What it costs"), "every answer gives something and costs something");
            Log("   trust: " + string.Join(", ", before.Keys.Select(who => $"{who} {official.Trust.Trust(who):P0}")));
            yield return Capture("6b-trust" + id);
            yield return Click(Centre(official.NextButton));
            yield return Until(() => official.IsEnding, 3, "the ending");
            yield return Wait(0.5f);
            yield return Capture("6b-ending" + id);
            yield return Click(Centre(official.NextButton));
            yield return Wait(0.5f);
            Require(answer == Answer.Truth == (World.Sound.Instead == null), $"the music after {answer}: {World.Sound.Loop}");
        }

        /// <summary>Every line on the scribe's page is true, and says who wrote it.</summary>
        private static void CheckScribe()
        {
            var stone = Story.Stone;
            var written = stone.Written;
            Log($"   scribe: {written.Accepted} lines by the model, {written.Lines.Count(line => line.RejectedEnglish != null)} refused, {written.Seconds:0.0} s, {written.Problem ?? "no problem"}");
            var request = StoryScribe.Ask(Story.Log, World.Village.Society.Agents.ToDictionary(agent => agent.Id, agent => agent.Name));
            var maat = new MaatVerifier(request);
            Require(written.Lines.Count is >= 1 and <= ScribeRecord.MaxLines, $"{written.Lines.Count} lines by the scribe");
            string shown = string.Join(" ", stone.GetComponentsInChildren<TMP_Text>().Select(text => text.text));
            foreach (var line in written.Lines)
            {
                Log($"   {line.EnglishBy}: {line.English}" + (line.Rejected == null ? "" : $"   refused: {line.RejectedEnglish} ({line.Rejected})"));
                Require(maat.CheckEnglish(line.English, line.Events).Passed && maat.CheckArabic(line.Arabic, line.Events).Passed, "Ma'at lets both languages pass");
                Require(shown.Contains(line.English), "the line is on the page");
            }
            foreach (var item in Story.Log.Events.Where(item => item.Day > 0 && item.Kind != StoryEventKind.Passed))
                if (request.DaysLate(item.Day) != item.DaysLate)
                    throw new InvalidOperationException($"The scribe counts {request.DaysLate(item.Day)} late days on day {item.Day} and the village {item.DaysLate}.");
            Require(shown.Contains("Imagined record of a simulated game") == World.Tuning.Features.TruthLabels, "it is labelled as imagined when the labels are on");
            Require(written.Accepted > 0 || shown.Contains("The template wrote every line") == written.Lines.All(line => line.RejectedEnglish == null), "it says who wrote");
        }

        /// <param name="read">The words whose real hieroglyph has to be carved.</param>
        private static IEnumerator Stone(params string[] read)
        {
            yield return Until(() => Story.Now == Chapter.Stone && Story.Stone.Page == 1, 60, "the stone");
            var stone = Story.Stone;
            yield return Wait(1.5f);
            yield return Capture("7-carving");
            yield return Until(() => stone.IsCarved, 30, "it is carved");
            var writer = new StoryWriter(AIData.LoadStory(), World.Concepts);
            string carved = string.Join(" ", stone.GetComponentsInChildren<TMP_Text>().Select(text => text.text));
            foreach (var line in stone.Record)
            {
                bool isNameless = Story.Official && Story.Official.Chosen == Answer.Truth;
                Log("   " + (isNameless ? writer.Nameless(line) : writer.Entry(line)).English);
                Require(carved.Contains((isNameless ? writer.Nameless(line) : writer.Entry(line)).English), "the line is on the stone, with names only when the player gave them");
                Require(Story.Log.Events.Contains(line) && !line.IsSkipped, "that happened in this game");
            }
            Require(stone.Record.Count is > 3 and <= 6, $"{stone.Record.Count} lines on the stone");
            if (Quests)
                Require(Quests.Book.Pieces == QuestBook.AllPieces && carved.Contains("Memory pieces: 7 of 7"), "all seven memory pieces");
            Require(stone.Words.SequenceEqual(new[] { "water", "hungry", "many" }), "three words");
            if (World.Tuning.Features.RealSigns)
            {
                Require(stone.RealSigns.SequenceEqual(read), $"the hieroglyphs of {string.Join(", ", read)}: {string.Join(", ", stone.RealSigns)}");
                Require(stone.OwnSigns == 3 - read.Length, $"{stone.OwnSigns} of the player's own signs, only where the real one was not read");
                bool hasNote = stone.GetComponentsInChildren<TMP_Text>().Any(text => text.text.StartsWith("In blue: your own sign"));
                Require(hasNote == read.Length < 3, "a note about the player's own sign only when there is one");
            }
            else
                Require(stone.RealSigns.Count == 3 && stone.OwnSigns == 3, "each with its hieroglyph and the player's sign");
            yield return Capture("7-stone");
            Require(stone.LastPage == 4 + (stone.HomePage > 0 ? 2 : 0) + (stone.MirrorPage > 0 ? 1 : 0) + (stone.ScribePage > 0 ? 1 : 0) + (stone.JourneyPage > 0 ? 1 : 0), $"{stone.LastPage} pages");
            for (int page = 2; page <= stone.LastPage; page++)
            {
                yield return Click(Centre(stone.NextButton));
                yield return Until(() => stone.Page == page && stone.IsCarved, 30, $"page {page}");
                if (stone.HomePage > 0 && (page == stone.HomePage || page == stone.HomePage + 1))
                    Require(stone.Film && stone.Film.IsOver, "the end of the film was played");
                else if (page == stone.HomePage + 2)
                    Require(!stone.Film && World.View.cullingMask != 0, "the museum is gone again");
                if (page == stone.ScribePage)
                    CheckScribe();
                if (page == stone.JourneyPage)
                {
                    string journey = string.Join(" ", stone.GetComponentsInChildren<TMP_Text>().Select(text => text.text));
                    Require(journey.Contains("Your journey") && !journey.Contains("{"), "the whole journey on one page");
                    if (Quests)
                    {
                        int whole = Quests.Book.All.Count(quest => Quests.Book.StateOf(quest.Id) != QuestState.LeftOut);
                        Require(journey.Contains($"Quests done: {whole} of {whole}"), "with every quest");
                    }
                }
                if (page == stone.MirrorPage)
                {
                    foreach (var row in stone.Mirror)
                        Log($"   {row.Yours.English} | {row.Real?.English} ({row.Truth})");
                    Require(stone.Mirror.Count == 5 && stone.Mirror.All(row => !row.IsSkipped), "five lines, and nothing was skipped");
                    Require(stone.Mirror[1].Yours.English.Contains($"day {Story.Log.Events.First(item => item.Kind == StoryEventKind.Joined).Day}."),
                        "the day on which the first villager stopped");
                }
                if (stone.HomePage > 0 && page == stone.HomePage + 1)
                    Require(stone.Found == 3, $"{stone.Found} signs are on the stone in the museum");
                if (stone.HomePage > 0 && page == stone.HomePage + 1 && World.Tuning.Features.RealSigns)
                    Require(stone.GetComponentsInChildren<TMP_Text>().Any(text => text.text.Contains("Nobody can read every sign")) == read.Length < 3, "a sign that nobody can read only when the player did not learn the real one");
                yield return Capture("7-page" + page);
            }
            if (Quests)
                Require(Quests.Book.All.All(quest => Quests.Book.StateOf(quest.Id) is QuestState.Done or QuestState.LeftOut),
                    "every quest is done: " + string.Join(", ", Quests.Book.All.Select(quest => $"{quest.Id} {Quests.Book.StateOf(quest.Id)}")));
            string all = string.Join(" ", stone.GetComponentsInChildren<TMP_Text>().Select(text => text.text));
            Require(World.Tuning.Features.TruthLabels || !Resources.FindObjectsOfTypeAll<RectTransform>().Any(part => part.gameObject.scene.IsValid() && part.name.StartsWith("Truth ")), "no label is left anywhere");
            Require(all.Contains("Shared language: 3 of 13 words"), "the last page counts the shared words");
            if (stone.SourcesButton)
            {
                yield return Click(Centre(stone.SourcesButton));
                yield return Wait(0.4f);
                Require(Story.Sources.IsOpen && Story.Sources.Opened.Count == 4, "all four sources are open at the end");
                yield return Capture("7-sources");
                yield return Click(Centre(Story.Sources.CloseButton));
                Require(!Story.Sources.IsOpen, "and close again");
            }
            var heard = World.Sound.Played;
            string[] cues = { "chapter", "understood", "word_travels", "reed_pen", "hieroglyph_revealed", "empty_bowl", "a_day_passes", "joins_strike", "truth_feather", "stone_carving" };
            string lost = string.Join(", ", cues.Where(cue => !heard.Contains(cue)));
            Require(lost == "", $"every effect was played {lost}: " + string.Join(", ", heard.GroupBy(cue => cue).Select(same => $"{same.Key} {same.Count()}")));
            Require(heard.Count(cue => cue == "joins_strike") == 5, "one for each villager who joined");
            Log($"   loops: {string.Join(", ", World.Sound.Loops)}; started again {World.Sound.Restarts} times");
            Require(silent < 0.2f, $"the music never stopped, at most {silent:0.00} s");
            yield return Press(Key.M);
            Require(World.Sound.IsMuted && AudioListener.volume == 0, "M switches the sound off");
            yield return Capture("7-muted");
            yield return Press(Key.M);
            Require(!World.Sound.IsMuted && AudioListener.volume == 1, "and on again");
        }

        private static IEnumerator SkipThrough()
        {
            var expected = new[] { Chapter.FirstWord, Chapter.WordTravels, Chapter.Scribe, Chapter.EmptyBowl, Chapter.WeAreHungry, Chapter.Stone };
            foreach (var chapter in expected)
            {
                yield return Wait(0.5f);
                if (chapter == Chapter.Stone && Story.Official)
                {
                    yield return PressCtrl(Key.RightArrow);
                    yield return Until(() => Story.IsWithOfficial, 6, "the official comes after a skipped strike, too");
                    yield return Wait(0.3f);
                    Require(!Story.Shots || Story.Shots.Now == ChapterEndScreen.Phase.None, "without a look at a strike that nobody saw");
                    yield return PressCtrl(Key.RightArrow);
                    yield return Until(() => Story.Official.Chosen != null, 3, "the shortcut tells the truth");
                    Require(Story.Official.IsSkipped && Story.Official.Chosen == Answer.Truth && Story.Screen.IsSkippedVisible, "and says \"skipped\"");
                    yield return Wait(1.6f);
                    yield return PressCtrl(Key.RightArrow);
                    yield return Until(() => Story.Official.IsEnding, 3, "the ending");
                }
                yield return PressCtrl(Key.RightArrow);
                yield return Until(() => Story.Now == chapter, 6, $"Ctrl + Right goes to {chapter}");
                if (chapter == Chapter.WordTravels)
                {
                    Require(Belief("water") >= 0.6 && Story.Screen.IsSkippedVisible, "Meryt knows water, and the screen says \"skipped\"");
                    yield return Capture("8-skipped");
                }
            }
            Require(World.Village.Society.IsStrike && World.Village.Society.Joined == 5, "the villagers chose the strike themselves");
            Require(!Story.Endings || Story.Endings.Shown == null, "a skipped chapter has no ending that says what happened");
            yield return Until(() => Story.Stone.Page == 1, 25, "the stone, after two cards");
            Require(Story.Stone.ScribePage == 0, "the scribe wasn't asked, because the strike was skipped");
            yield return Wait(0.5f);
            Require(Story.Stone.Record.Count == 0 && Story.Stone.Words.Count == 0, "what was skipped is not on the stone");
            if (Quests)
                Require(Quests.Book.Pieces == 1 && Quests.Book.All.Where(quest => quest.Chapter != Chapter.Stone).All(quest => Quests.Book.StateOf(quest.Id) is QuestState.Skipped or QuestState.LeftOut),
                    "no quest counts as done, and only the stone is a memory piece");
            yield return Capture("8-stone");
            // One press finishes a page and the next one turns it.
            for (int press = 0; press < 20 && !(Story.Stone.Page == Story.Stone.LastPage && Story.Stone.IsCarved); press++)
            {
                yield return PressCtrl(Key.RightArrow);
                yield return Wait(0.2f);
            }
            Require(Story.Stone.MirrorPage == 0 || Story.Stone.Mirror.Count(row => row.IsSkipped) == 4, "the mirror says what was skipped");
            Require(Story.Stone.Page == Story.Stone.LastPage && Story.Stone.IsCarved, "the shortcut goes through the ending, too");
        }
    }

    /// <summary>Only the end of the story: Unity -batchmode -executeMethod Thoth.AI.Game.Editor.StoryEnding.Run</summary>
    internal static class StoryEnding
    {
        public static void Run() => Begin("storyend", VillageMenu.ScenePath);
    }

    /// <summary>The story from every chapter, on every difficulty: Unity -batchmode -executeMethod Thoth.AI.Game.Editor.StoryStarts.Run</summary>
    internal static class StoryStarts
    {
        public static void Run() => Begin("storyfrom", VillageMenu.ScenePath);
    }

    /// <summary>The intro film and everything that can go wrong with it: Unity -batchmode -executeMethod Thoth.AI.Game.Editor.StoryFilm.Run</summary>
    internal static class StoryFilm
    {
        public static void Run() => Begin("storyfilm", VillageMenu.ScenePath);
    }

    /// <summary>The story again, with every mistake: Unity -batchmode -executeMethod Thoth.AI.Game.Editor.StoryMistakes.Run</summary>
    internal static class StoryMistakes
    {
        public static void Run() => Begin("storywrong", VillageMenu.ScenePath);
    }

    /// <summary>The whole story on one difficulty: Unity -batchmode -executeMethod Thoth.AI.Game.Editor.StoryEasy.Run</summary>
    internal static class StoryEasy
    {
        public static void Run() => Begin("storyeasy", VillageMenu.ScenePath);
    }

    internal static class StoryNormal
    {
        public static void Run() => Begin("storynormal", VillageMenu.ScenePath);
    }

    internal static class StoryHard
    {
        public static void Run() => Begin("storyhard", VillageMenu.ScenePath);
    }
}
