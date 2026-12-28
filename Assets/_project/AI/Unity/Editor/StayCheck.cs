using System.Collections;
using System.Linq;
using EgyptianVillage;
using UnityEngine;
using UnityEngine.InputSystem;
using static Thoth.AI.Game.Editor.PlayModeCheck;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// After the last page the player stays in the village with everything of this game: Unity -batchmode -executeMethod
    /// Thoth.AI.Game.Editor.StayCheck.Run
    /// </summary>
    internal static class StayCheck
    {
        public static void Run() => Begin("storystay", VillageMenu.ScenePath);

        private static AIWorld World => AIWorld.Instance;
        private static StoryMode Story => World.Story;

        public static IEnumerator Check()
        {
            yield return Until(() => World && Story.Screen && Story.Screen.IsTitleVisible, 20, "the title");
            yield return Wait(1);
            yield return Capture("0-title");
            yield return SideQuestCheck.StartFrom(Chapter.Scribe);
            yield return SideQuestCheck.ClosePad();
            yield return SideQuestCheck.Play("water", 240);
            // The rest of the story quickly.
            for (float end = Time.time + 120; !(Story.Stone.Page == Story.Stone.LastPage && Story.Stone.IsCarved) && Time.time < end;)
            {
                yield return PressCtrl(Key.RightArrow);
                yield return Wait(0.4f);
            }
            Require(Story.Stone.Page == Story.Stone.LastPage && Story.Stone.StayButton, "the last page, with one more button");
            yield return Wait(1);
            yield return Capture("1-last-page");
            var village = World.Village.Society;
            Require(village.Joined == 5, "all five are still on strike");
            var words = World.SharedWords().OrderBy(word => word).ToList();
            Require(words.Count > 0, "shared words: " + string.Join(", ", words));
            string signs = Signs();
            var trust = village.Agents.ToDictionary(agent => agent.Id, agent => Story.Trust.Trust(agent.Id));

            yield return Click(Centre(Story.Stone.StayButton));
            yield return Wait(1);
            yield return Capture("2-card");
            yield return Until(() => Story.IsStaying && !Story.CoversGame && World.Bar.Now == BottomBar.Mode.Stay, 40, "back in the village");
            yield return Wait(1.5f);
            yield return Capture("2-village");
            Require(World.SharedWords().OrderBy(word => word).SequenceEqual(words) && Signs() == signs, "with the same signs: " + signs);
            Require(trust.All(item => Mathf.Approximately((float)item.Value, (float)Story.Trust.Trust(item.Key))), "the same trust");
            Require(World.Sides.Book.FinishedCount == 1 && World.Sides.Book.StateOf("water") == SideState.Finished, "and the finished side quest");
            Require(village.Joined == 0 && village.DaysLate == 0, "the grain has come, and everybody works");
            Require(!World.Bar.Shown.Any(item => item.Id is "next" or "strike" or "forget"), "the bar: " + string.Join(", ", World.Bar.Shown.Select(item => item.Id)));

            // The keys of the demo would take something away.
            foreach (var key in new[] { Key.F2, Key.F12, Key.F11 })
                yield return Press(key);
            yield return PressCtrl(Key.RightArrow);
            Require(World.SharedWords().Count == words.Count && village.DaysLate == 0 && Story.IsStaying, "the keys of the demo change nothing");

            // Everybody goes home from the temple.
            yield return Until(() => World.Village.Arrived && village.Agents.All(agent => World.Village.BodyOf(agent) is not { } body || Vector3.Distance(body.position, World.Village.GatheringPoint) > 3), 60, "nobody sits at the temple any more");

            // Another side quest can be found and played.
            yield return SideQuestCheck.OpenMap();
            Require(World.Maps.SideRows.Count == 7 && !World.Maps.SideRows.ContainsKey("basket"), "seven side quests are open: " + string.Join(", ", World.Maps.SideRows.Keys));
            yield return Capture("3-map");
            yield return SideQuestCheck.CloseMap();
            yield return SideQuestCheck.Play("quarrel", 300);
            Require(World.Sides.Book.FinishedCount == 2, "two are finished now");

            // A lesson, as always.
            var meryt = Story.Meryt;
            var player = World.Player.GetComponent<VillageInteractionUI>();
            yield return Travel(World, player, meryt.transform.position, () => Vector3.Distance(World.Player.position, meryt.transform.position) < 1.8f);
            yield return OpenPad(World, player, "Meryt");
            Require(World.Pad.IsOpen && World.Bar.Now == BottomBar.Mode.Pad, "Meryt can learn more");
            yield return Capture("4-lesson");
            World.Pad.Close();
            yield return Wait(0.5f);

            int day = village.Day;
            World.Residents.Life.MoveClock(0.99);
            yield return Until(() => village.Day == day + 1, 40, "after the night comes the next day");
            Require(village.Joined == 0 && village.DaysLate == 0, "with wages");
            Require(Object.FindFirstObjectByType<DayTimeHudController>().CurrentDay == village.Day + 1, $"the label says day {village.Day + 1}");
            yield return Capture("5-next-day");
        }

        private static string Signs() => string.Join(", ", World.Concepts.Where(concept => World.OwnSignFor(concept.Id) != null).Select(concept => concept.Id));
    }
}
