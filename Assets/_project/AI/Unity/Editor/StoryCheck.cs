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
        private static readonly Vector3 BesideAmennakht = new(4.5f, 0, 0.6f);

        public static void Run() => Begin("story", VillageMenu.ScenePath);

        private static AIWorld World => AIWorld.Instance;
        private static StoryMode Story => World.Story;
        private static VillagerMind Mind(string id) => World.Minds.First(mind => mind.Brain.Profile.Id == id);
        private static VillageInteractionUI Player => Object.FindFirstObjectByType<VillageInteractionUI>();

        private static float silent, silentNow, openest;

        /// <summary>Listens in every frame: both layers must never be silent together.</summary>
        internal static void Listen()
        {
            if (!World || !World.Sound || Time.timeSinceLevelLoad < 3)
                return;
            silentNow = World.Sound.Power < 0.9f ? silentNow + Time.unscaledDeltaTime : 0;
            silent = Mathf.Max(silent, silentNow);
            if (World.Sound.Loop == "6_we_are_hungry")
                openest = Mathf.Max(openest, World.Sound.Cutoff);
        }

        public static IEnumerator Check()
        {
            float start = Time.time;
            yield return Title();
            yield return Arrival();
            yield return FirstWord(false);
            yield return WordTravels();
            yield return Scribe(false);
            yield return EmptyBowl();
            yield return Hungry(false);
            yield return Stone();
            Log($"ok: from the title to the last line in {Time.time - start:0} seconds of play");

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
            yield return Arrival();
            yield return FirstWord(true);
            yield return WordTravels();
            yield return Scribe(true);
            yield return EmptyBowl();
            yield return Hungry(true);
            yield return Stone();
        }

        private static IEnumerator Title()
        {
            yield return Wait(2);
            Require(Story.Screen.IsTitleVisible && Story.Now == Chapter.Title, "the game opens with its title");
            Require(!World.Guide.GetComponentsInChildren<UnityEngine.UI.Button>().Any(), "the demo buttons are hidden");
            yield return Capture("0-title");
            var at = Player.transform.position;
            yield return Click(new Vector2(1200, 400));
            yield return Wait(0.5f);
            Require(Vector3.Distance(at, Player.transform.position) < 0.1f, "a click beside the buttons does not move the player");
            yield return Click(Centre(Story.Screen.BeginButton));
        }

        /// <summary>Waits for the chapter, clicks its cards away and lets the camera settle.</summary>
        private static IEnumerator Opens(Chapter chapter, string picture = null)
        {
            yield return Until(() => Story.Now == chapter && Story.Screen.IsCardVisible, 40, $"the card of {chapter}");
            Require(World.Sound.Loop == StoryScore.LoopFor(chapter, false), $"the music of {chapter}: {World.Sound.Loop}");
            Require(World.Sound.Drift < 0.15f, $"it goes on at the place of the last one, {World.Sound.Drift:0.000} s apart, at {World.Sound.Position:0.0} s");
            yield return Wait(0.6f);
            Log($"   card: {Story.Screen.Card}");
            if (picture != null)
                yield return Capture(picture);
            for (int i = 0; i < 5 && Story.CoversGame && Story.Now != Chapter.Stone; i++)
            {
                yield return Click(new Vector2(800, 200));
                yield return Wait(0.5f);
            }
            yield return Wait(1);
        }

        private static IEnumerator Arrival()
        {
            yield return Until(() => Story.Now == Chapter.Arrival && Story.Screen.IsCardVisible, 5, "the first chapter begins");
            yield return Wait(0.6f);
            yield return Capture("1-chapter");
            yield return Until(() => Story.Screen.Card.StartsWith("You were"), 6, "the title card goes by itself");
            yield return Wait(0.8f);
            yield return Capture("1-card");
            yield return Opens(Chapter.Arrival);
            Require(Story.Screen.Goal.StartsWith("Walk to"), "the goal: " + Story.Screen.Goal);
            Require(World.Vocabulary != null && World.Guide.ShowsVillager, "Meryt is lit up");
            yield return WalkTo(World, Player, new Vector3(-0.3f, 0, -13));
            yield return WalkTo(World, Player, new Vector3(0, 0, -6.4f));
            var voice = Object.FindObjectsByType<GlyphSpeechVillager>(FindObjectsSortMode.None).First(item => item.DisplayName == "West Lane Resident");
            Require(voice.Bubble.IsVisible && voice.Bubble.Reading.Lines[0].All(sign => !sign.IsKnown),
                "a villager speaks, and the player cannot read one sign");
            yield return Capture("1-hieroglyphs");
            yield return WalkTo(World, Player, BesideMeryt);
        }

        private static IEnumerator FirstWord(bool mistakes)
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
        }

        private static double Belief(string word) => SharedLanguage.Belief(Mind("meryt").Brain, word);

        private static IEnumerator Teach(VillagerMind villager, string word, Func<float, Vector2>[] sign, string picture)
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

        private static IEnumerator WordTravels()
        {
            yield return Opens(Chapter.WordTravels);
            yield return Until(() => World.Spreading.IsRunning, 5, "Meryt sets off by herself");
            Require(Story.Screen.Goal.StartsWith("Watch"), "the goal: " + Story.Screen.Goal);
            yield return Until(() => Mind("meryt").Brain.Now.State == MindState.Teaching, 25, "she teaches Amennakht");
            yield return Wait(0.8f);
            yield return Capture("3-teaching");
            yield return Until(() => Story.Log.Events.Any(item => item.Kind == StoryEventKind.Passed), 15, "he has learned the sign");
            yield return Wait(0.6f);
            yield return Capture("3-learned");
            yield return Until(() => Story.Now != Chapter.WordTravels, 40, "she shows him once more, until he is sure");
            Require(World.Guide.CountSharedWords().Contains("1 of 13"), "water is the first shared word");
        }

        private static IEnumerator Scribe(bool mistakes)
        {
            yield return Opens(Chapter.Scribe);
            yield return WalkTo(World, Player, BesideAmennakht);
            yield return OpenPad(World, Player, "Amennakht");
            var amennakht = Mind("amennakht");
            yield return Until(() => amennakht.Teacher.Now.State == LessonState.Showing, 5, "his lesson begins by itself");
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
            Require(World.Pad.Card.IsPair, "the real hieroglyph stands beside the player's sign");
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
            yield return Until(() => Story.IsReadingPapyrus && Story.Screen.IsCardVisible, 20, "the card of the House of Life");
            yield return Wait(0.6f);
            yield return Capture("4b-card");
            yield return Click(new Vector2(1500, 860));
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

        private static IEnumerator EmptyBowl()
        {
            yield return Opens(Chapter.EmptyBowl);
            Require(World.Village.RationsLate, "the grain, the wages, is late");
            yield return Capture("5-late");
            yield return WalkTo(World, Player, BesideMeryt);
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
                for (int lesson = 0; lesson < 5 && !village.Knows(village.Find("meryt"), word); lesson++)
                    yield return Teach(meryt, word, sign, lesson == 0 ? "5-" + word : null);
                Require(village.Knows(village.Find("meryt"), word), $"Meryt knows {word}");
            }
        }

        private static IEnumerator Hungry(bool mistakes)
        {
            yield return Opens(Chapter.WeAreHungry);
            var screen = Story.Screen;
            var village = World.Village.Society;
            Require(village.Day == 0 && village.Joined == 0, "nobody has stopped working");
            Require(World.Sound.Cutoff < 19000, $"the music is duller: {World.Sound.Cutoff:0} Hz");
            yield return Capture("6-first");
            int clicks = 0, questions = 0;
            while (Story.Now == Chapter.WeAreHungry && clicks < 12)
            {
                yield return Until(() => screen.DayButton.isActiveAndEnabled && screen.DayButton.interactable
                    || Story.Now != Chapter.WeAreHungry || screen.Asked != null, 40, "the day is over");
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
                    if (mistakes && questions == 2)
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
                if (Story.Now != Chapter.WeAreHungry || !screen.DayButton.isActiveAndEnabled || !screen.DayButton.interactable)
                {
                    yield return Wait(0.3f);
                    if (village.Joined == 5)
                        break;
                    continue;
                }
                clicks++;
                yield return Click(Centre(screen.DayButton));
                yield return Wait(0.5f);
                Log($"   click {clicks}: " + World.Village.StripText);
                if (clicks == 1)
                    yield return Press(Key.F11);
                yield return Capture("6-click" + clicks);
            }
            Require(village.IsStrike && village.Joined == 5, $"all five are on strike after {clicks} clicks and {questions} questions, on day {village.Day + 1}");
            Require(clicks <= 6, "at most six clicks");
            Require(World.Sound.Loops.Contains("6_we_are_hungry"), "with the strike the music changed");
            Require(openest > 21000, $"and opened again: {openest:0} Hz");
            yield return Until(() => World.Village.Arrived, 20, "the last one arrives");
            yield return Wait(0.5f);
            yield return Capture("6-strike");
        }

        private static IEnumerator Stone()
        {
            yield return Until(() => Story.Now == Chapter.Stone && Story.Stone.Page == 1, 60, "the stone");
            var stone = Story.Stone;
            yield return Wait(1.5f);
            yield return Capture("7-carving");
            yield return Until(() => stone.IsCarved, 30, "it is carved");
            var writer = new StoryWriter(AIData.LoadStory(), World.Concepts);
            foreach (var line in stone.Record)
            {
                Log("   " + writer.Entry(line).English);
                Require(Story.Log.Events.Contains(line) && !line.IsSkipped, "that happened in this game");
            }
            Require(stone.Record.Count is > 3 and <= 6, $"{stone.Record.Count} lines on the stone");
            Require(stone.Words.SequenceEqual(new[] { "water", "hungry", "many" }) && stone.OwnSigns == 3, "three hieroglyphs and three signs of the player");
            yield return Capture("7-stone");
            for (int page = 2; page <= 4; page++)
            {
                yield return Click(Centre(stone.NextButton));
                yield return Until(() => stone.Page == page && stone.IsCarved, 15, $"page {page}");
                yield return Capture("7-page" + page);
            }
            string all = string.Join(" ", stone.GetComponentsInChildren<TMP_Text>().Select(text => text.text));
            Require(all.Contains("Shared language: 3 of 13 words"), "the last page counts the shared words");
            var heard = World.Sound.Played;
            string[] cues = { "chapter", "understood", "word_travels", "reed_pen", "hieroglyph_revealed", "empty_bowl", "a_day_passes", "joins_strike", "truth_feather", "stone_carving" };
            string lost = string.Join(", ", cues.Where(cue => !heard.Contains(cue)));
            Require(lost == "", $"every effect was played {lost}: " + string.Join(", ", heard.GroupBy(cue => cue).Select(same => $"{same.Key} {same.Count()}")));
            Require(heard.Count(cue => cue == "joins_strike") == 5, "one for each villager who joined");
            Log("   loops: " + string.Join(", ", World.Sound.Loops));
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
                yield return PressCtrl(Key.RightArrow);
                yield return Until(() => Story.Now == chapter, 6, $"Ctrl + Right goes to {chapter}");
                if (chapter == Chapter.WordTravels)
                {
                    Require(Belief("water") >= 0.6 && Story.Screen.IsSkippedVisible, "Meryt knows water, and the screen says \"skipped\"");
                    yield return Capture("8-skipped");
                }
            }
            Require(World.Village.Society.IsStrike && World.Village.Society.Joined == 5, "the villagers chose the strike themselves");
            yield return Until(() => Story.Stone.Page == 1, 10, "the stone");
            yield return Wait(0.5f);
            Require(Story.Stone.Record.Count == 0 && Story.Stone.Words.Count == 0, "what was skipped is not on the stone");
            yield return Capture("8-stone");
            // One press finishes a page and the next one turns it.
            for (int press = 0; press < 8 && !(Story.Stone.Page == 4 && Story.Stone.IsCarved); press++)
            {
                yield return PressCtrl(Key.RightArrow);
                yield return Wait(0.2f);
            }
            Require(Story.Stone.Page == 4 && Story.Stone.IsCarved, "the shortcut goes through the ending, too");
        }
    }

    /// <summary>The story again, with every mistake: Unity -batchmode -executeMethod Thoth.AI.Game.Editor.StoryMistakes.Run</summary>
    internal static class StoryMistakes
    {
        public static void Run() => Begin("storywrong", VillageMenu.ScenePath);
    }
}
