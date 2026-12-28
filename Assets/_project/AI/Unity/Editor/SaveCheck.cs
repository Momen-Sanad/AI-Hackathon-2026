using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using EgyptianVillage;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Thoth.AI.Game.Editor.PlayModeCheck;
using Object = UnityEngine.Object;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// Plays the story and closes it again and again, in the middle of a chapter, between two chapters, with an open question, in front of the
    /// official and at the end. Each time it goes through the start screen, as on the website, and has to come back exactly as it was.
    /// Unity -batchmode -executeMethod Thoth.AI.Game.Editor.SaveCheck.Run
    /// </summary>
    internal static class SaveCheck
    {
        private const string Menu = "MainMenu";

        public static void Run() => Begin("save", "Assets/Scenes/MainMenu.unity");

        /// <summary>The page around the game, as far as the game can see it.</summary>
        private sealed class Page : ISaveStore
        {
            public string State, Summary;
            public int Saves;
            public bool IsReady, HasLeft;
            public float LastAt = -10, Closest = 100;

            public Page(string state = "") => State = state;
            public string Load() => State;
            public void Ready() => IsReady = true;
            public bool CanLeave => true;
            public void Leave() => HasLeft = true;

            public void Save(string state, string summary)
            {
                State = state;
                Summary = summary;
                Saves++;
                LastAt = Time.unscaledTime;
            }
        }

        private static Page page;
        private static AIWorld World => AIWorld.Instance;
        private static StoryMode Story => World.Story;
        private static VillagerMind Mind(string id) => World.Minds.First(mind => mind.Brain.Profile.Id == id);
        private static VillageInteractionUI Player => Object.FindFirstObjectByType<VillageInteractionUI>();
        /// <summary>The same game may stand a step beside its old place.</summary>
        private static string Text(string state) => Regex.Replace(state, "\"place\":\\[[^\\]]*\\]", "\"place\"");
        private static JsonValue Summary => JsonValue.Parse(page.Summary, "summary");

        public static IEnumerator Check()
        {
            IntroFilm.Try = IntroFilm.Trial.Off;
            yield return Files();

            Log("== a new player");
            ThothHost.Use(page = new Page());
            yield return Until(() => page.IsReady, 10, "the page hears that the game is ready");
            Require(SceneManager.GetActiveScene().name == Menu, "a new story begins at the start screen");
            var play = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(item => item.name == "PlayButton");
            yield return Click(Centre(play));
            yield return Until(() => World && Story.Screen && Story.Screen.IsTitleVisible, 30, "the title");
            yield return Wait(2.5f);
            Require(page.Saves == 0, "nothing is saved on the title");
            Require(MapScreen.Reached == Chapter.Arrival, "a new player has reached only the first chapter");
            yield return Click(Centre(Story.Screen.BeginButton));
            yield return Until(() => page.Saves > 0, 5, "the story is saved as soon as it begins");
            Require(Summary["chapter"].AsInt() == 1 && Summary["chapterId"].AsString() == "Arrival" && Summary["words"].AsInt() == 0, page.Summary);
            yield return Arrive();
            yield return StoryCheck.FirstWord(false);
            yield return StoryCheck.Opens(Chapter.WordTravels);
            // The quests want the player near the scribe before Meryt sets off.
            if (Story.Quests)
                yield return Travel(World, Player, Story.Quests.PlaceOf("houses"), () => World.Spreading.IsRunning);
            yield return Until(() => Story.Log.Events.Any(item => item.Kind == StoryEventKind.Passed), 40, "Amennakht has seen the sign once");

            Log("== closed in chapter 3, with the button Menu");
            yield return Until(() => World.Bar.Shown.Any(item => item.Id == "menu"), 5, "the bar");
            yield return Click(Centre(World.Bar["menu"].Button));
            yield return Capture("3-menu");
            yield return Click(Centre(World.Bar.YesButton));
            Require(page.HasLeft && ThothHost.CanLeave, "the page is asked to go back to the saves");
            yield return Reopen(Chapter.WordTravels, "3");
            Require(World.LastWord == "water" && World.LastTaught == Mind("meryt"), "the last word");
            yield return StoryCheck.Opens(Chapter.WordTravels);
            yield return Until(() => World.Spreading.IsRunning, 5, "Meryt sets off by herself");
            Require(Story.Screen.Goal.Contains("once more"), "the goal remembers that he has seen it: " + Story.Screen.Goal);
            if (Story.Quests)
                yield return StoryCheck.CarryGrain();
            yield return Until(() => Story.Now != Chapter.WordTravels || Story.Endings && Story.Endings.Now != ChapterEndScreen.Phase.None, 60, "she shows him once more, until he is sure");
            yield return StoryCheck.Scribe(false);

            Log("== closed in chapter 5, after the first of two words");
            yield return StoryCheck.Opens(Chapter.EmptyBowl);
            if (Story.Quests)
            {
                yield return StoryCheck.AskAboutGrain();
                yield return Travel(World, Player, new Vector3(1.0f, 0, -2.8f), () => Vector3.Distance(Player.transform.position, new Vector3(1.0f, 0, -2.8f)) < 3);
            }
            yield return WalkTo(World, Player, new Vector3(1.0f, 0, -2.8f));
            yield return OpenPad(World, Player, "Meryt");
            yield return Wait(1.2f);
            var village = World.Village.Society;
            for (int lesson = 0; lesson < 5 && !village.Knows(village.Find("meryt"), "hungry"); lesson++)
                yield return StoryCheck.Teach(Mind("meryt"), "hungry", Figure, null);
            var book = Object.FindFirstObjectByType<DictionaryController>(FindObjectsInactive.Include);
            var storage = World.GetComponentInChildren<DictionaryStorage>();
            // A page that the player drew, and their own words under a page of the game.
            string own = Convert.ToBase64String(new Texture2D(8, 8).EncodeToPNG());
            storage.Add(new DictionaryDrawing { id = "own", createdAt = 5, png = own, translation = "" }, _ => { });
            storage.SetTranslation("own", "a cat? قطة", _ => { });
            yield return Reopen(Chapter.EmptyBowl, "5");
            var entries = DictionaryStorage.Now;
            Log("   dictionary: " + string.Join(", ", entries.Select(entry => $"{entry.translation} ({entry.png.Length})")));
            Require(entries.Count == 4 && entries.All(entry => entry.png.Length > 60), "two signs of the player, one hieroglyph and one page of their own");
            Require(entries.First(entry => entry.id == "own") is { translation: "a cat? قطة" } cat && cat.png == own, "that page is unchanged");
            Require(World.Vocabulary.Knows(World.Concept("water")), "and the player can still read water");
            yield return Skim();
            book = Object.FindFirstObjectByType<DictionaryController>(FindObjectsInactive.Include);
            book.OpenDictionary();
            yield return Wait(0.6f);
            yield return Capture("5-dictionary");
            book.CloseDictionary();
            yield return Wait(0.5f);
            village = World.Village.Society;
            Require(village.Knows(village.Find("meryt"), "hungry") && !village.Knows(village.Find("meryt"), "many"), "she knows hungry, and not yet many");
            yield return OpenPad(World, Player, "Meryt");
            yield return Until(() => Story.Screen.Goal.Contains("many"), 10, "the goal is the second word");
            for (int lesson = 0; lesson < 5 && !village.Knows(village.Find("meryt"), "many"); lesson++)
                yield return StoryCheck.Teach(Mind("meryt"), "many", ThreeBars, null);

            Log("== closed between two chapters");
            yield return Until(() => Story.IsReadingSigns, 15, "the lesson about the real hieroglyphs");
            yield return Reopen(Chapter.EmptyBowl, "5b", false);
            yield return StoryCheck.RealSigns(false);

            Log("== closed in the strike, with an open question");
            yield return StoryCheck.Opens(Chapter.WeAreHungry);
            if (Story.Quests)
                yield return StoryCheck.Gather();
            yield return Days(() => Story.Screen.Asked != null);
            string asked = Question();
            int day = World.Village.Society.Day;
            yield return Reopen(Chapter.WeAreHungry, "6");
            Require(World.Village.Society.Day == day && World.Village.RationsLate, $"it is day {day + 1} again, and the wages are late");
            yield return Skim();
            yield return Until(() => Story.Screen.Asked != null, 5, "the question is open again");
            Require(Question() == asked, "and it is the same one: " + asked);
            yield return Capture("6-question");
            yield return Days(() => World.Village.Society.Joined > 0 && Story.Screen.Asked == null);

            Log("== closed when some have stopped working");
            int joined = World.Village.Society.Joined;
            yield return Reopen(Chapter.WeAreHungry, "6-strike");
            yield return Skim();
            Require(World.Village.Society.Joined == joined && World.Village.Arrived, $"{joined} are on strike and stand together already");
            Require(!World.Sound.Played.Contains("joins_strike"), "and nobody joins a second time");
            yield return Capture("6-strike");
            yield return Days(() => Story.IsWithOfficial);

            Log("== closed in front of the official");
            yield return Until(() => Story.Official.Choices.Count == 4, 40, "an official asks");
            yield return Reopen(Chapter.WeAreHungry, "6b", false);
            Require(World.Village.Society.IsStrike, "it is a strike");
            yield return StoryCheck.Official(Answer.Names);
            yield return StoryCheck.PassEnding(Chapter.Stone);
            yield return Until(() => Story.Now == Chapter.Stone, 10, "the stone");
            var trust = Story.Trust;

            Log("== closed at the stone");
            yield return Reopen(Chapter.Stone, "7");
            Require(Story.Official.Chosen == Answer.Names && trust.Villagers.All(id => Math.Abs(Story.Trust.Trust(id) - trust.Trust(id)) < 1e-12), "the villagers trust the player as before");
            Require(!Summary["finished"].AsBool(), "the story is not finished yet");
            yield return Until(() => Story.Stone.Page == 1 && Story.Stone.IsCarved, 60, "the stone is carved");
            Require(World.Sound.Loop == StoryScore.Lament, "the lament is heard: " + World.Sound.Loop);
            string record = Record();
            Log("   " + record);
            Require(Story.Stone.Words.SequenceEqual(new[] { "water", "hungry", "many" }) && Story.Stone.RealSigns.Count == 3, "all words are on it");
            yield return Capture("7-stone");
            for (int next = 2; next <= Story.Stone.LastPage; next++)
            {
                yield return Click(Centre(Story.Stone.NextButton));
                yield return Until(() => Story.Stone.Page == next && Story.Stone.IsCarved, 30, $"page {next}");
                if (next == Story.Stone.ScribePage)
                    Require(Story.Stone.Written != null && Story.Stone.Written.Lines.Count > 0, "the scribe has written about the strike");
            }
            yield return Until(() => Summary["finished"].AsBool(), 5, "the story is finished");
            Require(Summary["words"].AsInt() == 3 && Summary["chapter"].AsInt() == 7, page.Summary);

            Log("== a finished story shows its stone again");
            yield return Reopen(Chapter.Stone, "8");
            yield return Until(() => Story.Stone.Page == 1 && Story.Stone.IsCarved, 60, "the stone is carved");
            Require(Record() == record && Story.IsFinished, "it is the same stone, and the story stays finished");

            Log("== closed while staying in the village");
            for (int next = 2; next <= Story.Stone.LastPage; next++)
            {
                yield return Click(Centre(Story.Stone.NextButton));
                yield return Until(() => Story.Stone.Page == next && Story.Stone.IsCarved, 30, $"page {next}");
            }
            yield return Click(Centre(Story.Stone.StayButton));
            yield return Until(() => Story.IsStaying, 10, "the player stays");
            yield return Skim();
            yield return Wait(3);
            int pieces = Story.Quests ? Story.Quests.Book.Pieces : 0;
            string kept = page.State;
            Require(StorySave.Parse(kept).IsStaying, "staying is saved");
            yield return Leave();
            ThothHost.Use(page = new Page(kept));
            yield return Until(() => World && !Story.IsReturning && Story.IsStaying && !Story.CoversGame, 40, "the player is in the village again, without the stone and the cards");
            Require(World.HasMoreSigns == World.Tuning.Features.MoreSigns && (!Story.Quests || Story.Quests.Book.Pieces == pieces), "with the later words and the memory pieces");
            yield return Wait(3);
            yield return Capture("reopened-stay");

            string good = page.State;
            Log("== saves that cannot be used");
            foreach (var (name, bad) in new[] { ("cut off", good.Substring(0, good.Length / 2)), ("another version", good.Replace("\"version\":1", "\"version\":7")), ("no save", "<html>") })
            {
                yield return Leave();
                ThothHost.Use(page = new Page(bad));
                yield return Until(() => page.IsReady, 10, name + ": the game is ready");
                Require(SceneManager.GetActiveScene().name == Menu && page.Saves == 0, "at the start screen, and the old save is untouched");
            }
            yield return Leave();
            // It can be read, but one of the villagers is missing in it.
            ThothHost.Use(page = new Page(Regex.Replace(good, "(\"teachers\":\\{.*)\"amennakht\":", "$1\"nobody\":")));
            yield return Until(() => World && Story.Screen && Story.Screen.IsTitleVisible && page.IsReady, 40, "half a save leads to the title of a new story");
            Require(World.Minds.All(mind => mind.Brain.Lexicon.KnownGlyphs.Count == 0) && DictionaryStorage.Now.Count == 0 && page.Saves == 0, "and nothing of it is left");

            Log("== free play");
            yield return Wait(1);
            yield return Click(Centre(Story.Screen.FreeButton));
            yield return Wait(1);
            yield return Press(Key.F11);
            yield return Wait(3);
            Require(World.Village.Society.Day == 1 && page.Saves == 0, "a day has passed, and free play is not saved");
            ThothHost.Use(null);
            Require(ThothHost.Store == null && !ThothHost.CanLeave, "without a page the game is as before");
        }

        /// <summary>Waits until the game was saved by itself, closes it, and opens it through the start screen.</summary>
        /// <param name="hasCard">False when the chapter itself was over already.</param>
        private static IEnumerator Reopen(Chapter chapter, string picture, bool hasCard = true)
        {
            yield return Wait(2.6f);
            int saves = page.Saves;
            Require(Text(Story.Save().state) == Text(page.State), $"everything was saved by itself, {saves} times until now, {page.State.Length} characters");
            Require(Summary["chapterId"].AsString() == chapter.ToString(), page.Summary);
            GameObject.Find("ThothHost").SendMessage("SaveNow");
            Require(page.Saves == saves + 1, "the page can ask for a save");
            string before = page.State;
            Log($"   gzip would send {Packed(before)} bytes");
            Require(before.Length < 200000, "a save is small");
            yield return Leave();
            ThothHost.Use(page = new Page(before));
            yield return Until(() => World && !Story.IsReturning && Story.Now == chapter, 40, $"the story goes on in {chapter}");
            string after = Text(Story.Save().state);
            if (after != Text(before))
            {
                File.WriteAllText("Logs/save-before.json", Text(before));
                File.WriteAllText("Logs/save-after.json", after);
            }
            Require(after == Text(before), "everybody believes, and everything is, exactly what it was");
            Require(!Story.Film && !Story.Screen.IsTitleVisible, "without the title and the film");
            yield return Until(() => page.IsReady, 5, "the page hears that the game is ready");
            if (hasCard)
                yield return Until(() => Story.Screen.IsCardVisible, 10, "the card of the chapter");
            else
                Require(!Story.Screen.IsCardVisible, "the chapter is over, so its card does not come again");
            yield return Wait(0.8f);
            yield return Capture("reopened-" + picture);
        }

        private static IEnumerator Leave()
        {
            SceneManager.LoadScene(Menu);
            yield return Until(() => SceneManager.GetActiveScene().name == Menu && !World, 20, "the game is closed");
            yield return null;
        }

        private static int Packed(string text)
        {
            using var memory = new MemoryStream();
            using (var gzip = new System.IO.Compression.GZipStream(memory, System.IO.Compression.CompressionLevel.Optimal))
                gzip.Write(System.Text.Encoding.UTF8.GetBytes(text));
            return memory.ToArray().Length;
        }

        /// <summary>Clicks the cards away.</summary>
        private static IEnumerator Skim()
        {
            yield return Until(() => Story.Screen.IsCardVisible || !Story.CoversGame, 10, "a card");
            for (int i = 0; i < 12 && Story.CoversGame; i++)
            {
                yield return Click(new Vector2(800, 200));
                yield return Wait(0.4f);
            }
            Require(!Story.CoversGame, "the village");
            yield return Wait(0.8f);
        }

        private static IEnumerator Arrive()
        {
            yield return Skim();
            yield return WalkTo(World, Player, new Vector3(-0.3f, 0, -13));
            yield return WalkTo(World, Player, new Vector3(0, 0, -6.4f));
            if (Story.Quests)
            {
                yield return StoryCheck.Sights();
                yield return Travel(World, Player, new Vector3(1.0f, 0, -2.8f), () => Story.Now != Chapter.Arrival || Story.Quests.Book.StateOf("meryt") == QuestState.Done);
            }
            else
                yield return WalkTo(World, Player, new Vector3(1.0f, 0, -2.8f));
        }

        private static string Question() => Story.Screen.Asked is { } asked
            ? string.Join(" / ", asked.Choices.Select(line => (line == asked.True ? "* " : "") + $"{line.Who} {line.Action} {line.Target}")) : "none";

        private static string Record()
        {
            var writer = new StoryWriter(AIData.LoadStory(), World.Concepts);
            return string.Join(" | ", Story.Stone.Record.Select(line => writer.Entry(line).English));
        }

        /// <summary>Lets the days pass and answers every question rightly, until something is the case.</summary>
        private static IEnumerator Days(Func<bool> until)
        {
            var screen = Story.Screen;
            for (int click = 0; click < 24 && !until(); click++)
            {
                yield return Until(() => until() || screen.Asked != null || screen.DayButton.isActiveAndEnabled && screen.DayButton.interactable
                    || Story.IsWithOfficial, 60, "the day is over");
                yield return Wait(0.4f);
                if (until())
                    break;
                // The quests want the two pages of AI Mind compared once.
                if (Story.Quests && World.Village.Society.Day > 0 && screen.Asked == null && Story.Quests.Book.StateOf("mind") == QuestState.Open)
                {
                    yield return StoryCheck.Compare();
                    continue;
                }
                if (screen.Asked is { } asked)
                {
                    yield return Click(Centre(screen.Choices[asked.Choices.ToList().IndexOf(asked.True)]));
                    yield return Until(() => screen.Asked == null, 5, "the journal closes");
                }
                else if (screen.DayButton.isActiveAndEnabled && screen.DayButton.interactable)
                {
                    yield return Click(Centre(screen.DayButton));
                    yield return Wait(0.5f);
                    // Until the days stand still, or the question is there.
                    yield return Until(() => screen.Asked != null || !screen.DayButton.isActiveAndEnabled || screen.DayButton.interactable, 60, "the days stop");
                }
                Log("   " + World.Village.StripText);
            }
            yield return Until(until, 60, "the days went on as far as they should");
        }

        private static readonly Func<float, Vector2>[] Figure =
        {
            t => new Vector2(0.5f + 0.13f * Mathf.Cos(t * 2 * Mathf.PI), 0.78f + 0.13f * Mathf.Sin(t * 2 * Mathf.PI)),
            t => new Vector2(0.5f, 0.64f - 0.4f * t), t => new Vector2(0.3f + 0.4f * t, 0.5f)
        };

        /// <summary>The file that -savestory uses.</summary>
        private static IEnumerator Files()
        {
            Require(ThothHost.Store == null, "nothing is saved without a page and without -savestory");
            string path = Path.Combine("Logs", "save-file.json");
            File.Delete(path);
            var file = new FileStore(path);
            Require(file.Load() == "", "no file is a new story");
            file.Save("{\"one\":\"ماعت\"}", "");
            file.Save("{\"two\":\"ماعت\"}", "");
            Require(new FileStore(path).Load() == "{\"two\":\"ماعت\"}" && !File.Exists(path + ".new"), "the file holds the last save");
            File.Delete(path);
            yield break;
        }
    }
}
