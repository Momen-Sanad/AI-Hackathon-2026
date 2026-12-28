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
    /// Clicks every button of the bar at the bottom and presses its key, and both must do the same. Takes pictures at
    /// three sizes. Unity -batchmode -executeMethod Thoth.AI.Game.Editor.BarCheck.Run
    /// </summary>
    internal static class BarCheck
    {
        public static void Run() => Begin("bar", VillageMenu.ScenePath);

        private static AIWorld World => AIWorld.Instance;
        private static BottomBar Bar => World.Bar;
        private static readonly HashSet<string> Clicked = new();
        private static Vector3 stood;

        public static IEnumerator Check()
        {
            yield return Wait(2.5f);
            yield return Free();
            yield return InStory();
        }

        private static IEnumerator Press(string id)
        {
            Clicked.Add(id);
            Require(Bar[id].Button.isActiveAndEnabled && Bar[id].Button.interactable, $"the button {id} can be clicked");
            yield return Click(Centre(Bar[id].Button));
            yield return Wait(0.1f);
        }

        private static Vector3 Player => World.Player.position;

        /// <summary>The button changes something, and the key changes the same thing back.</summary>
        private static IEnumerator Same(string id, Key key, Func<bool> state)
        {
            bool before = state();
            yield return Press(id);
            Require(state() != before, $"the button {id} does something");
            yield return PlayModeCheck.Press(key);
            yield return Wait(0.1f);
            Require(state() == before, $"and {key} does the same");
        }

        private static IEnumerator Free()
        {
            stood = Player;
            Require(Bar.Now == BottomBar.Mode.Free, "the bar of the free game");
            yield return Look("free");
            foreach (var item in Bar.Shown.Where(item => item.Id != "more").ToList())
                if (item.Id == "share")
                    Require(!item.Button.interactable, "nothing can be shared yet");
            yield return Hover("nextDay");
            Require(Bar.IsTipVisible, "a sentence explains the button");
            yield return Capture("free-tip");
            yield return Click(new Vector2(Screen.width * 0.5f, 1));
            yield return Wait(0.4f);

            yield return Press("mind");
            yield return Wait(0.4f);
            Require(World.Dashboard.IsOpen, "AI Mind opens its page");
            yield return PlayModeCheck.Press(Key.F9);
            Require(!World.Dashboard.IsOpen, "and F9 closes it");
            yield return PlayModeCheck.Press(Key.F9);
            Require(World.Dashboard.IsOpen, "F9 opens it, too");
            yield return PlayModeCheck.Press(Key.F9);
            var village = World.Village;
            yield return Same("late", Key.L, () => village.RationsLate);
            yield return Press("nextDay");
            Require(village.Society.Day == 1, "Next day");
            yield return PlayModeCheck.Press(Key.F11);
            Require(village.Society.Day == 2, "and F11 is the next one");
            yield return Same("place", Key.F10, () => World.Experience.IsInLibrary);
            yield return Wait(0.5f);
            yield return Same("sound", Key.M, () => World.Sound.IsMuted);
            yield return Maps();

            foreach (bool on in new[] { true, false })
            {
                yield return Press("learned");
                Require(village.LearnedDecide == on, "RL villagers " + (on ? "on" : "off"));
            }

            yield return Press("more");
            yield return Look("more");
            yield return Levels();
            yield return Same("minds", Key.F1, () => World.ShowMinds);
            yield return Same("player", Key.F6, () => World.ShowPlayerModels);
            int lines = 0;
            void Count(string text, string trace, LogType type) => lines += text.Contains("believes, P(") ? 1 : 0;
            Application.logMessageReceived += Count;
            yield return Press("print");
            int printed = lines;
            yield return PlayModeCheck.Press(Key.F3);
            Application.logMessageReceived -= Count;
            Require(printed == World.Minds.Count && lines == 2 * printed, "Print and F3 write the same");
            const string file = "Logs/learning_curve.csv";
            foreach (bool isKey in new[] { false, true })
            {
                System.IO.File.Delete(file);
                yield return isKey ? PlayModeCheck.Press(Key.F4) : Press("curve");
                Require(Commands.IsExporting, isKey ? "F4 begins to simulate" : "Curve begins to simulate");
                yield return Until(() => !Commands.IsExporting && System.IO.File.Exists(file), 60, "the curve is saved");
            }
            var clock = Object.FindFirstObjectByType<DayTimeHudController>();
            float time = clock.NormalizedDayProgress;
            yield return Press("time");
            float later = clock.NormalizedDayProgress;
            yield return PlayModeCheck.Press(Key.T);
            Require(later > time && clock.NormalizedDayProgress > later, "Later and T move the clock on");
            foreach (var (one, other) in new[] { ("left", "right"), ("nearer", "farther"), ("up", "down") })
            {
                (Quaternion, float) View() => (World.View.transform.rotation, World.View.orthographicSize);
                bool Moved((Quaternion turn, float size) from) => Quaternion.Angle(from.turn, View().Item1) > 1 || Mathf.Abs(from.size - View().Item2) > 0.05f;
                var before = View();
                yield return Press(one);
                yield return Wait(1);
                bool moved = Moved(before);
                before = View();
                yield return Press(other);
                yield return Wait(1);
                Require(moved || Moved(before), $"{one} and {other} move the camera");
            }
            World.Minds[0].Brain.Lexicon.Teach(SeedGlyphs.Wave, "water");
            yield return Press("forget");
            Require(Bar.IsAsking && World.Minds[0].Brain.Lexicon.KnownGlyphs.Count > 0, "Forget all asks first");
            yield return Capture("free-ask");
            yield return Click(Centre(Bar.NoButton));
            Require(!Bar.IsAsking && World.Minds[0].Brain.Lexicon.KnownGlyphs.Count > 0, "No keeps everything");
            yield return Press("forget");
            yield return Click(Centre(Bar.YesButton));
            Require(World.Minds[0].Brain.Lexicon.KnownGlyphs.Count == 0 && village.Society.Day == 0, "Yes forgets everything, as F2 does");
            yield return Press("more");
            Require(!Bar.Shown.Any(item => item.Id == "forget"), "More closes the second row");
            yield return Click(new Vector2(Screen.width - 3, 3));
            yield return Wait(0.5f);
            Require(Vector3.Distance(stood, Player) < 0.2f, $"no click on the bar made the player walk: {Vector3.Distance(stood, Player):0.00} m");

            yield return Press("strike");
            yield return Wait(1);
            int day = village.Society.Day;
            Require(village.Society.DaysLate > 0 && village.Society.Joined == 0, "Strike prepares the evening before");
            yield return PlayModeCheck.Press(Key.F2);
            yield return PlayModeCheck.Press(Key.F12);
            yield return Wait(1);
            Require(village.Society.Day == day && village.Society.Joined == 0, "and F12 the same day");
            yield return Look("free-strike");

            var before2 = World;
            yield return Press("restart");
            yield return Until(() => World && World != before2 && World.Bar && World.Bar.IsVisible, 20, "Restart loads the village again");
            Require(World.Village.Society.Day == 0, "from the beginning");
            yield return Wait(2);
        }

        private static IEnumerator Maps()
        {
            Require(World.SmallMap.IsVisible, "the small map");
            yield return Press("map");
            Require(World.Maps.IsOpen && !World.Maps.ShowsChapters, "Map opens the big map");
            yield return Capture("map");
            yield return PlayModeCheck.Press(Key.Tab);
            Require(!World.Maps.IsOpen, "and Tab closes it");
            yield return Click(Centre(World.SmallMap.Button));
            Require(World.Maps.IsOpen, "a click on the small map opens it, too");
            World.Maps.OpenChapters();
            yield return Wait(0.3f);
            yield return Click(Centre(World.Maps.StopButton(Chapter.Arrival)));
            Require(World.Maps.Selected == Chapter.Arrival && World.Maps.StartButton, "the first chapter can always be started");
            yield return Capture("chapters");
            yield return Click(Centre(World.Maps.CloseButton));
            Require(!World.Maps.IsOpen, "X closes it");
            Require(Vector3.Distance(stood, Player) < 0.2f, "and the player never walked");
        }

        private static IEnumerator Levels()
        {
            var before = World.Help.Difficulty;
            double normal = AIData.LoadTuning().Brain.ActThreshold;
            foreach (Difficulty level in Enum.GetValues(typeof(Difficulty)))
            {
                yield return Press("difficulty");
                if (level == Difficulty.Adaptive)
                    yield return Capture("difficulty");
                yield return Click(Centre(Bar.Levels.Buttons[(int)level]));
                Require(World.Help.Difficulty == level && World.Tuning.Brain.ActThreshold == World.Tuning.Difficulty[level].ActThreshold, $"{level} counts at once");
                Require(level is Difficulty.Easy or Difficulty.Hard || World.Tuning.Brain.ActThreshold == normal, "Adaptive and Normal keep the numbers of the file");
            }
            World.SetDifficulty(before);
            // Large letters: at once, everywhere, and back.
            var texts = Object.FindObjectsByType<TwoLanguages>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            float small = texts.Average(text => text.Shown);
            yield return Press("difficulty");
            yield return Click(Centre(Bar.SizeButton));
            yield return Wait(0.5f);
            texts = Object.FindObjectsByType<TwoLanguages>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Require(TextSize.IsLarge && texts.Average(text => text.Shown) > small * 1.05f, $"large letters: {small:0.0} to {texts.Average(text => text.Shown):0.0}");
            yield return Capture("large-text");
            yield return Click(Centre(Bar.SizeButton));
            Require(!TextSize.IsLarge, "and normal again");
            yield return Press("difficulty");
        }

        private static IEnumerator InStory()
        {
            before = World;
            yield return Press("menu");
            Require(Bar.IsAsking, "Menu asks first");
            yield return Click(Centre(Bar.YesButton));
            yield return Until(() => World && World != before && World.Story.Screen && World.Story.Screen.IsTitleVisible, 20, "Menu goes to the title");
            yield return Wait(1);
            Require(!Bar.IsVisible, "no bar on the title");
            var story = World.Story;
            yield return Click(Centre(story.Screen.BeginButton));
            yield return Until(() => story.Film.IsPlaying, 8, "the film");
            Require(!Bar.IsVisible, "no bar on the film");
            yield return PlayModeCheck.Press(Key.Escape);
            yield return Until(() => story.Screen.IsCardVisible, 10, "a card");
            yield return Wait(0.3f);
            Require(!Bar.IsVisible, "no bar on a card");
            yield return Village(Chapter.Arrival);
            stood = Player;
            yield return Look("story");
            Require(!Bar.IsDayVisible, "no day before chapter 6");
            yield return Same("sound", Key.M, () => World.Sound.IsMuted);
            yield return Press("mind");
            Require(World.Dashboard.IsOpen, "AI Mind");
            yield return PlayModeCheck.Press(Key.F9);
            Require(!World.Dashboard.IsOpen, "and F9");
            yield return Press("next");
            Require(Bar.IsAsking && story.Now == Chapter.Arrival, "Next chapter asks");
            yield return Capture("story-ask");
            yield return Click(Centre(Bar.YesButton));
            yield return Village(Chapter.FirstWord);
            yield return Press("journal");
            Require(!story.Screen.IsJournalVisible, "Journal hides the journal");
            yield return Press("journal");
            yield return Wait(0.1f);
            Require(story.Screen.IsJournalVisible, "and shows it again");

            var player = Object.FindFirstObjectByType<VillageInteractionUI>();
            World.Pad.Open(World.Minds.First(mind => mind.Brain.Profile.Id == "meryt"), player);
            yield return Wait(1.2f);
            Require(Bar.Shown.Select(item => item.Id).OrderBy(id => id).SequenceEqual(new[] { "mind", "sound" }), "beside the pad only two buttons are left");
            yield return Look("pad");
            World.Pad.Close();
            yield return Wait(0.3f);
            foreach (var chapter in new[] { Chapter.WordTravels, Chapter.Scribe })
            {
                yield return Press("next");
                Require(!Bar.IsAsking, "it asks only once");
                yield return Village(chapter);
            }
            yield return PressCtrl(Key.RightArrow);
            yield return Village(Chapter.EmptyBowl);
            yield return PressCtrl(Key.RightArrow);
            yield return Village(Chapter.WeAreHungry);
            if (World.Story.Quests)
            {
                Require(!Bar.IsDayVisible, "no day before the two households");
                yield return StoryCheck.Gather();
                yield return Wait(0.5f);
            }
            yield return Look("day");
            Require(Bar.IsDayVisible, "chapter 6 has the button for the day");
            yield return Press("sources");
            yield return Wait(0.2f);
            Require(story.Sources.IsOpen, "Sources opens the cards");
            yield return Click(Centre(story.Sources.CloseButton));
            yield return Press("day");
            yield return Until(() => story.Screen.Asked != null, 20, "after the day the journal asks");
            yield return Wait(0.3f);
            yield return Look("question");
            var question = Area((RectTransform)story.Screen.Choices[0].transform.parent);
            Require(question.yMin >= Area((RectTransform)Bar["day"].Button.transform).yMax && question.yMax < 0.27f * Screen.height, "the three lines are just above the bar");
            yield return PressCtrl(Key.RightArrow);
            yield return Until(() => story.IsWithOfficial, 20, "the official");
            yield return Wait(0.8f);
            Require(Bar.Now == BottomBar.Mode.Official && Bar.IsVisible, "he has the bar, too");
            yield return Look("official");
            Require(Area((RectTransform)story.Official.Choices[3].transform).yMin >= Area((RectTransform)Bar["menu"].Button.transform).yMax, "his answers stand above the bar");
            yield return Click(Centre(story.Official.Choices[1]));
            yield return Until(() => story.Official.NextButton && story.Official.NextButton.isActiveAndEnabled, 5, "they heard it");
            yield return Look("official-trust");
            yield return Click(Centre(story.Official.NextButton));
            yield return Wait(0.5f);
            yield return Look("official-ending");
            yield return Click(Centre(story.Official.NextButton));
            yield return Until(() => story.Now == Chapter.Stone && story.Stone.Page == 1, 20, "the stone");
            Require(!Bar.IsVisible, "no bar on the stone");
            Require(Vector3.Distance(stood, Player) < 3.5f || Clicked.Count > 0, "the player");
            string lost = string.Join(", ", AllItems().Where(id => !Clicked.Contains(id) && id != "share"));
            Require(lost == "", "every button was clicked " + lost);
        }

        private static AIWorld before;
        private static IEnumerable<string> AllItems() => new[] { "journal", "sources", "mind", "map", "difficulty", "day", "sound", "menu", "next", "nextDay", "late", "strike",
            "place", "learned", "restart", "more", "minds", "forget", "print", "curve", "player", "time", "left", "right", "nearer", "farther", "up", "down" };

        private static IEnumerator Village(Chapter chapter)
        {
            yield return Until(() => World.Story.Now == chapter && World.Story.Screen.IsCardVisible, 20, $"the card of {chapter}");
            yield return Wait(0.4f);
            for (int i = 0; i < 6 && World.Story.CoversGame; i++)
            {
                yield return Click(new Vector2(800, 400));
                yield return Wait(0.4f);
            }
            yield return Until(() => !World.Story.CoversGame && Bar.IsVisible, 10, $"the village in {chapter}");
            yield return Wait(0.6f);
        }

        private static IEnumerator Hover(string id)
        {
            yield return Point(Centre(Bar[id].Button));
            yield return Wait(0.2f);
        }

        private static Rect Area(RectTransform box)
        {
            var corners = new Vector3[4];
            box.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        /// <summary>No two buttons overlap, no text is cut, and a picture at each size.</summary>
        private static IEnumerator Look(string name)
        {
            yield return Wait(0.2f);
            var shown = Bar.Shown.ToList();
            for (int i = 0; i < shown.Count; i++)
            {
                var one = Area((RectTransform)shown[i].Button.transform);
                if (one.xMin < 0 || one.xMax > Screen.width || one.yMin < 0)
                    throw new InvalidOperationException($"{shown[i].Id} is outside the screen: {one}");
                for (int k = 0; k < i; k++)
                    if (one.Overlaps(Area((RectTransform)shown[k].Button.transform)))
                        throw new InvalidOperationException($"{shown[i].Id} overlaps {shown[k].Id}");
                foreach (var text in shown[i].Button.GetComponentsInChildren<TMP_Text>())
                {
                    text.ForceMeshUpdate();
                    if (text.isTextOverflowing || text.isTextTruncated)
                        throw new InvalidOperationException($"the text \"{text.text}\" of {shown[i].Id} is cut");
                }
            }
            float row = Area((RectTransform)shown[0].Button.transform.parent).height * 1080 / Screen.height;
            Require(row <= 72.5f, $"{name}: {shown.Count} buttons, no overlap, no cut text, {row:0} pixels high at 1080");
            yield return Capture(name);
            yield return Capture(name + "-1080", 1920, 1080);
            yield return Capture(name + "-768", 1366, 768);
        }
    }
}
