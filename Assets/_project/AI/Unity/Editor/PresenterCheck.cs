using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using static Thoth.AI.Game.Editor.PlayModeCheck;
using Object = UnityEngine.Object;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// The presenter's page, the clean picture and the learning check: Unity -batchmode -executeMethod
    /// Thoth.AI.Game.Editor.PresenterCheck.Run
    /// </summary>
    internal static class PresenterCheck
    {
        public static void Run() => Begin("storyshow", VillageMenu.ScenePath);

        private static AIWorld World => AIWorld.Instance;
        private static StoryMode Story => World.Story;
        private static PresenterPage Page => World.Presenter;
        private static LearningScreen Learning => World.Learning;

        public static IEnumerator Check()
        {
            yield return Until(() => World && Story.Screen && Story.Screen.IsTitleVisible, 20, "the title");
            LearningScreen.Folder = Path.GetFullPath("Logs/learning-check");
            if (File.Exists(LearningScreen.FilePath))
                File.WriteAllText(LearningScreen.FilePath, "");
            Require(!Learning.IsOn, "the learning check is off by default");
            yield return Press(Key.P);
            yield return PressCtrl(Key.P);
            Require(!Page.IsOpen, "P and Ctrl + P open nothing");
            yield return Keys(Key.P);
            Require(Page.IsOpen, "Ctrl + Shift + P opens the page");
            Require(Page.Moments.Count == 7 && Page.Buttons.Count == 7, "seven moments");
            yield return Capture("1-page");
            yield return Click(Centre(Page.ResultsButton));
            yield return Wait(0.3f);
            Require(Learning.IsOpen && Learning.Line.StartsWith("No results"), "without answers there are no numbers: " + Learning.Line);
            yield return Capture("1-no-results");
            yield return Click(Centre(Learning.CloseButton));
            yield return Click(Centre(Page.LearningButton));
            Require(Learning.IsOn, "the presenter switches the questions on");
            yield return Questions();
            LearningScreen.Asked = null;

            foreach (var moment in Page.Moments.Select(item => item.Id).ToList())
                yield return Moment(moment);
            Require(!World.Learning.IsOpen, "and no questions, because they are off again");
        }

        private static IEnumerator Keys(Key key)
        {
            yield return PressCtrl(key, Key.LeftShift);
            yield return Wait(0.3f);
        }

        // ---------------------------------------------------------------- The questions

        private static IEnumerator Questions()
        {
            // With a no there is nothing in the file, and the story begins all the same.
            yield return Click(Centre(Page.CloseButton));
            yield return Begins();
            yield return Capture("2-question");
            yield return Click(Centre(Learning.DeclineButton));
            yield return Until(() => Story.Now == Chapter.Arrival || Story.Film && Story.Film.IsRunning, 15, "the story begins after a no");
            Require(Saved().Length == 0, "nothing was saved");

            var before = World;
            StoryMode.Open(StoryMode.Opening.Title);
            yield return Until(() => World && World != before && Story.Screen && Story.Screen.IsTitleVisible, 20, "the title");
            yield return Wait(1.5f);
            yield return Begins();
            yield return Answer("coins", "unknown", "truth");
            yield return Until(() => Story.Now == Chapter.Arrival || Story.Film && Story.Film.IsRunning, 15, "the story begins after the questions");
            Require(Saved().Length == 1 && Saved()[0].EndsWith(",before,coins,unknown,truth"), "one line: " + string.Join(" ", Saved()));
            Require(Learning.Results().Players == 0 && Learning.Results().Unfinished == 1, "one time alone is no result");

            // The end of a story that was really played, without playing all of it here.
            var played = new StoryLog();
            played.Taught("meryt", "water");
            Learning.StartCoroutine(Learning.AskAfter(played));
            yield return Until(() => Learning.IsAsking && Learning.Answers.Count == 5, 5, "the same questions again");
            yield return Answer("grain", "late", "truth");
            Require(Saved().Length == 2 && Saved()[1].EndsWith(",after,grain,late,truth"), "the second line: " + Saved()[1]);
            Require(Saved()[0].Split(',')[0] == Saved()[1].Split(',')[0], "both lines belong together");
            Learning.StartCoroutine(Learning.AskAfter(played));
            yield return Wait(0.5f);
            Require(!Learning.IsAsking, "nobody is asked a third time");
            Learning.ShowResults();
            yield return Wait(0.3f);
            Require(Learning.Line.StartsWith("Players who answered both times: 1. Answered only once, so not counted: 0.") && Learning.Line.Contains("before: 0 of 1 right | after: 1 of 1 right"), Learning.Line);
            yield return Capture("2-results");
            yield return Click(Centre(Learning.CloseButton));

            // Whoever skips parts has not seen the story, so the answers would say nothing.
            var skipped = new StoryLog { IsSkipping = true };
            skipped.Taught("meryt", "water");
            yield return Learning.AskAfter(skipped);
            Require(!Learning.IsAsking, "no questions after a skipped story");
        }

        private static string[] Saved() => File.Exists(LearningScreen.FilePath) ? File.ReadAllLines(LearningScreen.FilePath).Where(line => line.Contains(",before,") || line.Contains(",after,")).ToArray() : Array.Empty<string>();

        private static IEnumerator Begins()
        {
            IntroFilm.Forget();
            yield return Click(Centre(Story.Screen.BeginButton));
            yield return Until(() => Learning.IsAsking && Learning.Answers.Count == 5, 5, "the first question");
        }

        private static IEnumerator Answer(params string[] answers)
        {
            foreach (string answer in answers)
            {
                var asked = Learning.Question;
                yield return Wait(0.2f);
                yield return Click(Centre(Learning.Answers[answer]));
                yield return Until(() => Learning.Question != asked, 3, $"\"{answer}\" is taken");
            }
        }

        // ---------------------------------------------------------------- The moments

        private static IEnumerator Moment(string id)
        {
            Log("== " + id);
            if (!Page.IsOpen)
                yield return Keys(Key.P);
            var before = World;
            float begin = Time.realtimeSinceStartup;
            yield return Click(Centre(Page.Buttons[id]));
            yield return Until(() => World && World != before && Page && Page.Ready == id, 60, "the moment is ready");
            Log($"   after {Time.realtimeSinceStartup - begin:0} s");
            Require(World.Help.Difficulty == Difficulty.Normal, "on Normal");
            yield return Wait(1);
            yield return Capture("3-" + id);
            var village = World.Village.Society;
            switch (id)
            {
                case "firstWord":
                    Require(Story.Now == Chapter.FirstWord, "chapter 2");
                    yield return CleanPicture();
                    break;
                case "spreading":
                    Require(Story.Now == Chapter.WordTravels, "chapter 3");
                    yield return Until(() => World.Spreading.IsRunning, 20, "Meryt goes to Amennakht");
                    break;
                case "quarrel":
                    Require(World.Sides.Book.Followed?.Id == "quarrel", "the quarrel is followed");
                    yield return Until(() => World.Sides.IsPanelVisible, 10, "with its panel");
                    yield return Until(() => World.Sides.Book.RunOf("quarrel").Step >= 1, 90, "two villagers quarrel");
                    yield return Capture("3-quarrel-begun");
                    break;
                case "firstStriker":
                    Require(Story.Now == Chapter.WeAreHungry && village.Joined == 0 && village.Day == 3, $"day {village.Day + 1}, and everybody works");
                    yield return Until(() => Story.Screen.DayButton.isActiveAndEnabled && Story.Screen.DayButton.interactable, 10, "a day can pass");
                    yield return Click(Centre(Story.Screen.DayButton));
                    yield return Until(() => village.Joined > 0, 15, "one click later the first one stops");
                    Require(village.Joined == 1 && village.Day == 4, $"one, on day {village.Day + 1}");
                    yield return Wait(1);
                    yield return Capture("3-firstStriker-stops");
                    break;
                case "fullStrike":
                    yield return Until(() => village.Joined == 5 && !Story.IsPassing, 30, "all five sit together");
                    Require(Story.Now == Chapter.WeAreHungry, "and the picture stays");
                    yield return Wait(4);
                    Require(Story.Now == Chapter.WeAreHungry && !Story.IsWithOfficial, "for as long as the presenter talks");
                    yield return Capture("3-fullStrike-together");
                    Require(Story.Log.HasSkipped, "the days count as skipped");
                    break;
                case "official":
                    Require(Story.IsWithOfficial && Story.Official.Chosen == null, "his question waits");
                    break;
                case "museum":
                    Require(Story.Stone.Page == Story.Stone.HomePage, "page " + Story.Stone.Page);
                    yield return Wait(8);
                    yield return Capture("3-museum-later");
                    break;
            }
        }

        /// <summary>Everything on the screen goes and comes back.</summary>
        private static IEnumerator CleanPicture()
        {
            string[] Seen() => Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(item => item.isRootCanvas && item.enabled && item.renderMode != RenderMode.WorldSpace).Select(item => item.name).OrderBy(name => name).ToArray();
            // The yellow line of the presenter goes by itself.
            yield return Until(() => !Seen().Contains("Presenter note"), 10, "the note is gone");
            var all = Seen();
            yield return Keys(Key.H);
            Require(Page.HidesScreen && Seen().Length == 0, $"{all.Length} panels, and none of them is on the picture: {string.Join(", ", Seen())}");
            yield return Capture("4-clean");
            yield return Keys(Key.H);
            Require(!Page.HidesScreen && all.All(Seen().Contains), $"and all are back: {string.Join(", ", all)}");
        }
    }
}
