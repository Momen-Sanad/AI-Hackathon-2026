using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>Turns what the story wrote down into the notes for the scribe. It adds nothing and never makes up a day.</summary>
    public static class StoryScribe
    {
        /// <summary>
        /// Everything that happened on the days of the village, in order, or null when the scribe should not be asked: nothing
        /// happened, or the presenter skipped a part of those days, so the notes would have a hole.
        /// </summary>
        /// <param name="villagers">The IDs and English names of everybody in the village.</param>
        public static ScribeRequest Ask(StoryLog log, IReadOnlyDictionary<string, string> villagers)
        {
            // The lessons before the village's days have no day, so they can't be told.
            var days = log.Events.Where(item => item.Day >= 1).ToList();
            if (days.Count == 0 || days.Any(item => item.IsSkipped))
                return null;
            var request = Write(days, villagers, true);
            return days.All(item => request.DaysLate(item.Day) == item.DaysLate || item.Kind == StoryEventKind.Passed)
                ? request : Write(days, villagers, false);
        }

        /// <param name="saysWhen">
        /// True to tell the day when the wages stopped, and the scribe counts from there. False when that count would be
        /// wrong, for example because the wages came again: then the reasons of the strikers carry the number.
        /// </param>
        private static ScribeRequest Write(List<StoryEvent> days, IReadOnlyDictionary<string, string> villagers, bool saysWhen)
        {
            var events = new List<ScribeEvent>();
            void Add(int day, string who, string action, string target = null, string word = null, string reason = null) =>
                events.Add(new ScribeEvent("e" + (events.Count + 1), day, who, action, target, word, reason));

            int stopped = days.Where(item => item.DaysLate > 0).Select(item => item.Day).DefaultIfEmpty(0).Min();
            foreach (var day in days.GroupBy(item => item.Day).OrderBy(group => group.Key))
            {
                if (saysWhen && day.Key == stopped)
                    Add(day.Key, "village", ScribeEvent.WagesLate, reason: "the grain did not come");
                foreach (var item in day)
                    switch (item.Kind)
                    {
                        case StoryEventKind.Passed:
                            Add(day.Key, item.Target, ScribeEvent.TaughtBy, item.Who, item.Concept);
                            break;
                        case StoryEventKind.Choice when Action(item.Action) != null:
                            Add(day.Key, item.Who, Action(item.Action), item.Target, reason: item.Reason);
                            break;
                        case StoryEventKind.Joined:
                            string reason = day.FirstOrDefault(choice => choice.Kind == StoryEventKind.Choice && choice.Who == item.Who)?.Reason;
                            string late = item.DaysLate == 1 ? "rations are a day late" : $"rations are {item.DaysLate} days late";
                            if (!saysWhen && item.DaysLate > 0 && reason?.Contains(late) != true)
                                reason = reason == null ? late : $"{reason}; {late}";
                            Add(day.Key, item.Who, ScribeEvent.JoinsStrike, reason: reason);
                            break;
                    }
            }
            return new ScribeRequest(villagers, events);
        }

        /// <summary>Null for a strike: only the day somebody joins it is told.</summary>
        private static string Action(AgentAction action) => action switch
        {
            AgentAction.Work => ScribeEvent.Works,
            AgentAction.ShareFood => ScribeEvent.SharesFood,
            AgentAction.Borrow => ScribeEvent.BorrowsGrain,
            AgentAction.Complain => ScribeEvent.Complains,
            _ => null
        };
    }
}
