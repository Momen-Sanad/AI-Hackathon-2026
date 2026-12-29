using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EgyptianVillage;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Thoth.AI.Game.Editor.PlayModeCheck;
using Object = UnityEngine.Object;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// The five side quests in the real village, found on foot and on the map: Unity -batchmode -executeMethod
    /// Thoth.AI.Game.Editor.SideQuestCheck.Run
    /// </summary>
    internal static class SideQuestCheck
    {
        public static void Run() => Begin("storyside", VillageMenu.ScenePath);

        private static AIWorld World => AIWorld.Instance;
        private static StoryMode Story => World.Story;
        private static SideQuests Sides => World.Sides;
        private static SideQuestBook Book => Sides.Book;
        private static VillageInteractionUI Player => World.Player.GetComponent<VillageInteractionUI>();

        public static IEnumerator Check()
        {
            yield return Until(() => World && Story.Screen, 20, "the game opens");
            yield return StartFrom(Chapter.WordTravels);
            Require(Sides && Sides.IsReady, "there are side quests");
            Require(Book.All.Count == 8, "eight of them have a place that people can walk to");
            foreach (var quest in Book.All)
                Require(Sides.CanReach(new Spot(Sides.PlaceOf(quest.Id).x, Sides.PlaceOf(quest.Id).z)), $"there is a way to \"{quest.Id}\"");
            yield return Travel(World, Player, Story.Quests.PlaceOf("houses"), () => World.Spreading.IsRunning);
            yield return Until(() => !World.Spreading.IsRunning && Story.Quests.SackPlace != null, 60, "Amennakht has learned the word");
            yield return OnTheMap();
            yield return Baker();
            yield return Quarrel();
            yield return Play("whoTold", 420);
            string goal = Story.Screen.Goal;
            Require(goal.Contains(Story.Quests.Owner.Name.English), "the main quest still waits: " + goal);
            Require(Story.Now == Chapter.WordTravels, "and no chapter went by");

            yield return Skip(Chapter.Scribe);
            yield return Until(() => World.Bar.Now == BottomBar.Mode.Pad || World.Bar.Now == BottomBar.Mode.Story, 20, "the chapter opens");
            yield return ClosePad();
            yield return OpenMap();
            Require(World.Maps.SideRows.ContainsKey("water"), "the water quest is on the map now");
            yield return Click(Centre(World.Maps.SideRows["water"]));
            yield return CloseMap();
            Require(Sides.Tracked?.Id == "water" || Sides.Book.Followed?.Id == "water", "the map leads there");
            yield return Meet("water");
            yield return Play("water", 240);

            yield return Skip(Chapter.EmptyBowl);
            yield return Basket(5);
        }

        /// <summary>Only the empty basket and the strike after it, from the start of chapter 5.</summary>
        public static IEnumerator CheckBasket()
        {
            yield return Until(() => World && Story.Screen, 20, "the game opens");
            yield return StartFrom(Chapter.EmptyBowl);
            yield return Basket(1);
        }

        private static IEnumerator Basket(int finished)
        {
            yield return ClosePad();
            Require(Story.Now == Chapter.EmptyBowl, "chapter 5");
            yield return ToPlace("basket");
            yield return Meet("basket");
            yield return Play("basket", 240, () => Book.RunOf("basket").Step == 1);
            yield return Capture("5-first-look");
            var life = World.Residents.Life;
            yield return Skip(Chapter.WeAreHungry);
            // Since the quests the days pass only after two households, at the temple.
            if (Story.Quests)
                yield return StoryCheck.Gather();
            var village = World.Village.Society;
            while (village.Day < 3)
            {
                yield return Until(() => Story.Screen.DayButton.isActiveAndEnabled && Story.Screen.DayButton.interactable || Story.Screen.Asked != null, 40, "a day can pass");
                if (Story.Screen.Asked != null)
                {
                    yield return Click(Centre(Story.Screen.CloseQuestion));
                    yield return Until(() => Story.Screen.Asked == null, 6, "the journal closes");
                    continue;
                }
                yield return Click(Centre(Story.Screen.DayButton));
                yield return Wait(1.5f);
            }
            yield return Until(() => !Story.IsPassing, 40, "the day is over");
            // The picture of the whole village stays until the player walks on, and the side quest waits behind it.
            yield return Travel(World, World.Player.GetComponent<VillageInteractionUI>(), new Vector3(1, 0, -2.8f), () => !World.Village.IsFraming);
            // The days go by until something new happens, and that can be the first striker already.
            Require(village.Joined < village.Agents.Count, $"the second look comes on day {village.Day + 1}, with {village.Joined} on strike");
            yield return Play("basket", 300);
            var run = Book.RunOf("basket");
            Log("   the basket: " + string.Join(" / ", run.Card.Select(line => line.English)));
            Require(Book.FinishedCount == finished, $"finished: {finished}");
            yield return Capture("6-all");
            yield return OpenMap();
            yield return Click(Centre(World.Maps.BookButton));
            yield return Wait(0.3f);
            Require(World.Maps.ShowsBook && World.Maps.BookText.Length > 40, "the village book: " + World.Maps.BookText);
            yield return Capture("6-book");
            yield return CloseMap();
            // Nothing of all this changed the strike.
            for (int clicks = 0; village.Joined < 5 && clicks < 60; clicks++)
            {
                yield return Until(() => Story.Screen.DayButton.isActiveAndEnabled && Story.Screen.DayButton.interactable || Story.Screen.Asked != null || village.Joined == 5, 40, "a day can pass");
                if (Story.Screen.Asked != null)
                {
                    yield return Click(Centre(Story.Screen.CloseQuestion));
                    yield return Until(() => Story.Screen.Asked == null, 6, "the journal closes");
                }
                else if (village.Joined < 5)
                {
                    yield return Click(Centre(Story.Screen.DayButton));
                    yield return Wait(1);
                }
            }
            string days = string.Join(" ", village.Agents.Where(agent => agent.OnStrike).Select(agent => agent.JoinedOn).OrderBy(day => day));
            int By(int day) => village.Agents.Count(agent => agent.OnStrike && agent.JoinedOn + 1 <= day);
            Require(By(4) == 0 && By(5) == 1 && By(6) == 3 && By(8) == 5, "the strike comes as always, on the days " + days);
        }

        internal static IEnumerator StartFrom(Chapter chapter)
        {
            var before = World;
            World.SetDifficulty(Difficulty.Normal);
            StoryMode.Open(StoryMode.Opening.Story, chapter);
            yield return Until(() => World && World != before && Story.Screen && Story.Now == chapter && Sides && Sides.IsReady && !Story.CoversGame, 40, "the story starts in " + chapter);
        }

        internal static IEnumerator Skip(Chapter chapter)
        {
            var from = Story.Now;
            for (float end = Time.time + 60; Story.Now != chapter && Time.time < end;)
            {
                if (Story.Now == from && !(Story.Endings && Story.Endings.Now != ChapterEndScreen.Phase.None))
                    yield return PressCtrl(Key.RightArrow);
                else
                    yield return Press(Key.Escape);
                yield return Wait(0.8f);
            }
            yield return Until(() => Story.Now == chapter && !Story.CoversGame, 40, "on to " + chapter);
            yield return Wait(1);
        }

        internal static IEnumerator ClosePad()
        {
            if (World.Pad.IsOpen)
                World.Pad.Close();
            yield return Until(() => World.Bar.Now == BottomBar.Mode.Story, 10, "the village can be seen");
        }

        internal static IEnumerator OpenMap()
        {
            yield return Until(() => World.Bar.Now is BottomBar.Mode.Story or BottomBar.Mode.Stay, 10, "the bar of the village");
            yield return Press(Key.Tab);
            yield return Wait(0.4f);
            Require(World.Maps.IsOpen, "the big map");
        }

        internal static IEnumerator CloseMap()
        {
            yield return Click(Centre(World.Maps.CloseButton));
            yield return Wait(0.3f);
            Require(!World.Maps.IsOpen, "the map is closed");
        }

        /// <summary>Before anything is found: marks with a question mark, none on another one, on both maps.</summary>
        private static IEnumerator OnTheMap()
        {
            string goal = Story.Screen.Goal;
            Require(Book.All.Where(quest => Book.IsOnMap(quest.Id)).Select(quest => quest.Id).OrderBy(id => id).SequenceEqual(new[] { "baker", "delivery", "doors", "quarrel", "whoTold" }), "five belong to this chapter");
            yield return Wait(0.5f);
            Require(World.SmallMap.Sheet.CoveredMarks() == "", "no mark covers another one on the small map: " + World.SmallMap.Sheet.CoveredMarks());
            yield return Capture("1-village");
            yield return OpenMap();
            Require(World.Maps.Sheet.SideMarkCount == 5 && World.Maps.SideRows.Count == 5, "five marks and five lines");
            Require(World.Maps.Sheet.CoveredMarks() == "", "no mark covers another one on the big map: " + World.Maps.Sheet.CoveredMarks());
            yield return Capture("1-map");
            // The map opens close around the player, so zoom out to the whole village first. Then a click on the mark itself.
            for (int i = 0; i < 6; i++)
                yield return Scroll(new Vector2(Screen.width * 0.31f, Screen.height * 0.45f), -120);
            yield return Wait(0.3f);
            yield return Click(Centre(World.Maps.Sheet.SideBox("baker")));
            yield return Wait(0.3f);
            Require(Sides.Tracked?.Id == "baker" || Book.Followed?.Id == "baker", "a click on the mark leads to it");
            yield return Capture("1-map-chosen");
            yield return CloseMap();
            Require(Sides.Target.HasValue && World.Waypoint.Target.HasValue && World.Waypoint.Target.Value != Sides.Target.Value, "two pointers: the main goal and the side quest");
            Require(Story.Screen.Goal == goal, "the main goal is the same: " + goal);
            yield return Wait(0.5f);
            yield return Capture("1-two-pointers");
        }

        /// <summary>Walks to where it begins.</summary>
        private static IEnumerator ToPlace(string id)
        {
            if (Sides.Invited?.Id != id && Book.StateOf(id) != SideState.Active)
                yield return Travel(World, Player, Sides.PlaceOf(id), () => Near(Sides.PlaceOf(id), 3));
        }

        private static bool Near(Vector3 place, float within) => Vector3.ProjectOnPlane(World.Player.position - place, Vector3.up).magnitude < within;

        /// <summary>The invitation, and yes.</summary>
        internal static IEnumerator Meet(string id)
        {
            if (Book.StateOf(id) == SideState.Active)
                yield break;
            yield return ToPlace(id);
            // Another one may begin near here, too.
            for (int i = 0; i < 20 && Sides.Invited?.Id != id; i++)
            {
                yield return Wait(1.5f);
                if (Sides.Invited != null && Sides.Invited.Id != id && Sides.NoButton)
                    yield return Click(Centre(Sides.NoButton));
            }
            yield return Until(() => Sides.Invited?.Id == id && Sides.IsPanelVisible && Sides.YesButton, 8, "an invitation to \"" + id + "\"");
            Require(Book.StateOf(id) == SideState.Found, "it is found: " + Sides.Line);
            Apart();
            yield return Capture(id + "-invited");
            yield return Click(Centre(Sides.YesButton));
            yield return Wait(0.4f);
            Require(Book.Followed?.Id == id, "the player follows it");
        }

        private static IEnumerator Baker()
        {
            yield return ToPlace("baker");
            yield return Until(() => Sides.Invited?.Id == "baker" && Sides.NoButton, 8, "an invitation");
            yield return Click(Centre(Sides.NoButton));
            yield return Wait(1.5f);
            Require(Sides.Invited == null && Book.Followed == null && Book.StateOf("baker") == SideState.Found, "no is an answer, and nobody asks again");
            yield return OpenMap();
            yield return Click(Centre(World.Maps.SideRows["baker"]));
            yield return CloseMap();
            Require(Book.Followed?.Id == "baker", "but the map brings it back");
            yield return Play("baker", 420);
            Require(!World.Residents.Life.IsNight, "and it is morning again");
        }

        private static IEnumerator Quarrel()
        {
            // The baker works near the market, so the next one may ask already.
            yield return Meet("quarrel");
            yield return Play("quarrel", 240, () => Book.RunOf("quarrel").Step == 1);
            yield return Click(Centre(Sides.LeaveButton));
            yield return Wait(0.5f);
            Require(Book.Followed == null && Book.StateOf("quarrel") == SideState.Found && Book.RunOf("quarrel").Step == 1, "left, and it keeps its step");
            yield return OpenMap();
            yield return Click(Centre(World.Maps.SideRows["quarrel"]));
            yield return Capture("quarrel-map");
            Require(World.Maps.Sheet.CoveredMarks() == "", "no mark covers another one: " + World.Maps.Sheet.CoveredMarks());
            yield return CloseMap();
            yield return Play("quarrel", 300);
        }

        private static readonly string[] Right = { "reasonLate", "reasonFood", "reasonWord", "reasonDecide", "reasonStrike", "waterDonkeys" };

        /// <summary>A player who does what the panel says, with clicks on the ground and on the buttons.</summary>
        internal static IEnumerator Play(string id, float seconds, Func<bool> until = null)
        {
            if (Book.StateOf(id) != SideState.Active)
                yield return Meet(id);
            float begin = Time.time;
            int pictures = 0, lastSaid = 0;
            var run = Book.RunOf(id);
            bool Over() => Book.StateOf(id) == SideState.Finished || until != null && until();
            while (!Over() && Time.time - begin < seconds)
            {
                if (!Sides.IsPanelVisible)
                {
                    yield return Wait(0.3f);
                    continue;
                }
                if (run.SaidCount != lastSaid)
                {
                    lastSaid = run.SaidCount;
                    yield return Wait(0.3f);
                    Log($"   {run.Said.who?.Id}: {run.Said.text.English}");
                    Apart();
                    yield return Capture($"{id}-{++pictures}");
                }
                if (Over())
                    break;
                if (Sides.Choices.FirstOrDefault(button => button && button.isActiveAndEnabled) is { } first)
                {
                    var texts = run.Goal.Choices.Select(choice => choice.English).ToList();
                    if (texts.Count >= 3 && pictures < 9)
                        yield return Capture($"{id}-question{texts.Count}");
                    int right = texts.FindIndex(text => Right.Any(key => Sides.Script.Text(key).English == text));
                    foreach (string key in Right.Where(key => right >= 0).Reverse())
                        if (texts.IndexOf(Sides.Script.Text(key).English) is >= 0 and var at)
                            right = at;
                    if (Sides.Choices.Count == texts.Count && Sides.Choices.All(button => button))
                    {
                        Log($"   presses \"{texts[Mathf.Max(0, right)]}\"");
                        yield return Click(Centre(Sides.Choices[Mathf.Max(0, right)]));
                    }
                    yield return Wait(0.4f);
                    continue;
                }
                if (Sides.Target is { } target && !Near(target, 2.4f))
                {
                    // People walk, so only a part of the way at once.
                    float end = Time.time + 2.5f;
                    yield return Travel(World, Player, target, () => Over() || Time.time > end || Sides.Target is { } now && Near(now, 2.4f));
                    continue;
                }
                yield return Wait(0.3f);
            }
            Require(Over(), $"\"{id}\" goes on, step {run.Step + 1}: {Sides.Line}");
            Log($"   {id}: {Time.time - begin:0} s");
            if (Book.StateOf(id) != SideState.Finished)
                yield break;
            Require(run.Card.Count >= 3, "its page: " + string.Join(" / ", run.Card.Select(line => line.English)));
            yield return Wait(0.5f);
            yield return Capture(id + "-finished");
        }

        /// <summary>The panel covers no other panel and lies on the screen.</summary>
        private static void Apart()
        {
            Rect Of(RectTransform box)
            {
                var corners = new Vector3[4];
                box.GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }
            var panel = Of(Sides.Panel);
            // Outside of a frame of the game, Screen can be the size of a window of the Editor. The canvas always knows.
            var screen = Sides.Panel.GetComponentInParent<Canvas>().rootCanvas.pixelRect;
            Require(panel.xMin > 0 && panel.yMin > 0 && panel.xMax <= screen.width && panel.height < 290 * screen.height / 900f, $"the panel is on the screen, {panel.height:0} high");
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(canvas => canvas.isRootCanvas && canvas.renderMode != RenderMode.WorldSpace && canvas.transform != Sides.Panel.parent
                         && canvas.name != "Dictionary discovery"))
                foreach (var image in canvas.GetComponentsInChildren<Image>().Where(image => image.color.a > 0.3f && image.enabled))
                {
                    var other = Of(image.rectTransform);
                    // Only what can be seen: the big map and the round small map cut off whatever lies outside their frames.
                    foreach (var frame in image.GetComponentsInParent<RectMask2D>().Select(mask => mask.rectTransform)
                                 .Concat(image.GetComponentsInParent<Mask>().Select(mask => mask.rectTransform)))
                    {
                        var seen = Of(frame);
                        other = Rect.MinMaxRect(Mathf.Max(other.xMin, seen.xMin), Mathf.Max(other.yMin, seen.yMin), Mathf.Min(other.xMax, seen.xMax), Mathf.Min(other.yMax, seen.yMax));
                    }
                    if (other.width <= 0 || other.height <= 0)
                        continue;
                    if (other.width < screen.width * 0.9f && !canvas.GetComponentInParent<VillageInteractionUI>() && panel.Overlaps(other))
                        throw new InvalidOperationException($"The panel of the side quest covers {canvas.name}/{image.name}: {panel} and {other}.");
                }
        }
    }

    /// <summary>The empty basket alone: Unity -batchmode -executeMethod Thoth.AI.Game.Editor.BasketCheck.Run</summary>
    internal static class BasketCheck
    {
        public static void Run() => Begin("storybasket", VillageMenu.ScenePath);
    }
}
