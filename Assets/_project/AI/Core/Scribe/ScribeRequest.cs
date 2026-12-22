using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Thoth.AI
{
    /// <summary>One thing that really happened in the game.</summary>
    public sealed class ScribeEvent
    {
        public const string Understood = "understood", TaughtBy = "taught_by", WagesLate = "wages_late", Works = "works",
            SharesFood = "shares_food", BorrowsGrain = "borrows_grain", Complains = "complains", JoinsStrike = "joins_strike";

        public string Id { get; }
        public int Day { get; }
        public string Who { get; }
        public string Action { get; }
        /// <summary>The neighbour or "player" it concerns, or null.</summary>
        public string Target { get; }
        /// <summary>The concept ID of the word, or null.</summary>
        public string Word { get; }
        public string Reason { get; }

        public bool IsLearning => Action == Understood || Action == TaughtBy;

        public ScribeEvent(string id, int day, string who, string action, string target = null, string word = null, string reason = null)
        {
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(who) || string.IsNullOrWhiteSpace(action))
                throw new AIDataException("A scribe event needs an ID, a person and an action.");
            Id = id;
            Day = day;
            Who = who;
            Action = action;
            Target = target;
            Word = word;
            Reason = reason;
        }
    }

    /// <summary>Everything the scribe may write about: the events of one game, in the format of examples/game_XX.json.</summary>
    public sealed class ScribeRequest
    {
        public const string Player = "player";

        private static readonly Regex LateReason = new Regex(@"(\d+) days? late", RegexOptions.CultureInvariant);
        private readonly Dictionary<string, ScribeEvent> byId = new Dictionary<string, ScribeEvent>(StringComparer.Ordinal);

        /// <summary>Villager IDs and their English names.</summary>
        public IReadOnlyDictionary<string, string> Villagers { get; }
        public IReadOnlyList<ScribeEvent> Events { get; }

        public ScribeRequest(IReadOnlyDictionary<string, string> villagers, IEnumerable<ScribeEvent> events)
        {
            Villagers = villagers ?? throw new ArgumentNullException(nameof(villagers));
            Events = events.ToList();
            foreach (var item in Events)
            {
                if (byId.ContainsKey(item.Id))
                    throw new AIDataException($"The scribe got the event \"{item.Id}\" twice.");
                byId.Add(item.Id, item);
            }
        }

        public ScribeEvent Find(string id) => id != null && byId.TryGetValue(id, out var found) ? found : null;

        /// <summary>How many days the grain was late on this day. 0 when it was not, as far as the events tell.</summary>
        public int DaysLate(int day)
        {
            foreach (var item in Events)
                if (item.Day == day && item.Reason != null)
                {
                    if (item.Reason.Contains("a day late"))
                        return 1;
                    var match = LateReason.Match(item.Reason);
                    if (match.Success && int.TryParse(match.Groups[1].Value, out int days))
                        return days;
                }
            var stopped = Events.LastOrDefault(item => item.Action == ScribeEvent.WagesLate && item.Day <= day);
            return stopped == null ? 0 : day - stopped.Day + 1;
        }

        /// <summary>The first time each villager joined the strike, up to and with this day.</summary>
        public IReadOnlyList<ScribeEvent> Strikers(int untilDay) => Events
            .Where(item => item.Action == ScribeEvent.JoinsStrike && item.Day <= untilDay)
            .GroupBy(item => item.Who).Select(group => group.OrderBy(item => item.Day).First()).OrderBy(item => item.Day).ToList();

        public static ScribeRequest Parse(string json)
        {
            var file = JsonValue.Parse(json, "scribe_request");
            return new ScribeRequest(file["villagers"].Members.ToDictionary(item => item.Key, item => item.Value.AsString()),
                file["events"].Items.Select(item => new ScribeEvent(item["id"].AsString(), item["day"].AsInt(), item["who"].AsString(),
                    item["action"].AsString(), Text(item, "target"), Text(item, "word"), Text(item, "reason"))));
        }

        public string ToJson()
        {
            var json = new JsonText().Open('{').Name("villagers").Open('{');
            foreach (var villager in Villagers)
                json.Name(villager.Key).Value(villager.Value);
            json.Close('}').Name("events").Open('[');
            foreach (var item in Events)
                json.Open('{').Name("id").Value(item.Id).Name("day").Value(item.Day).Name("who").Value(item.Who)
                    .Name("action").Value(item.Action).Name("target").Value(item.Target).Name("word").Value(item.Word)
                    .Name("reason").Value(item.Reason).Close('}');
            return json.Close(']').Close('}').ToString();
        }

        private static string Text(JsonValue item, string key) => item.Find(key) is { IsNull: false } value ? value.AsString() : null;
    }
}
