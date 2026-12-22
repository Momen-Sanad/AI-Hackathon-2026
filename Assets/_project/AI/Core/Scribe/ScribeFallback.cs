using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>
    /// Writes a true record from templates, without a model. It also chooses which events matter, so the model is only
    /// ever asked to retell these lines, and every line it gets wrong has a true one to take its place.
    /// </summary>
    public static class ScribeFallback
    {
        public static readonly IReadOnlyDictionary<string, string> ArabicWords = new Dictionary<string, string>
        {
            ["water"] = "مية", ["bread"] = "عيش", ["sun"] = "شمس", ["hungry"] = "جعان", ["many"] = "كتير", ["jar"] = "جرة",
            ["house"] = "بيت", ["book"] = "كتاب", ["walk"] = "امشي", ["road"] = "طريق", ["door"] = "باب", ["field"] = "غيط",
            ["see"] = "شوف"
        };

        internal static readonly IReadOnlyDictionary<string, string> ArabicNames = new Dictionary<string, string>
        {
            ["meryt"] = "ميريت", ["amennakht"] = "أمون نخت", ["tomb_worker"] = "عامل المقابر", ["water_carrier"] = "السقا",
            ["gardener"] = "الجنايني", [ScribeRequest.Player] = "الغريب"
        };

        private static readonly string[] Numbers =
            { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };

        public static ScribeRecord Write(ScribeRequest request) =>
            new ScribeRecord(Choose(request).Select(events => Tell(request, events)));

        /// <summary>
        /// The events of each line, oldest first: the first word, the first word passed on, the wages stopping, one act of
        /// kindness or need, the first striker, and the moment when most have joined.
        /// </summary>
        public static IReadOnlyList<IReadOnlyList<ScribeEvent>> Choose(ScribeRequest request)
        {
            var known = request.Events.Where(item => Who(request, item) != null).OrderBy(item => item.Day).ToList();
            var chosen = new List<IReadOnlyList<ScribeEvent>>();
            bool Add(params ScribeEvent[] events)
            {
                if (events.Length == 0 || events[0] == null)
                    return false;
                chosen.Add(events);
                return true;
            }

            Add(known.FirstOrDefault(item => item.Action == ScribeEvent.Understood && CanTell(request, item)));
            Add(known.FirstOrDefault(item => item.Action == ScribeEvent.TaughtBy && CanTell(request, item)));
            var late = known.FirstOrDefault(item => item.Action == ScribeEvent.WagesLate);
            Add(late);
            foreach (string action in new[] { ScribeEvent.SharesFood, ScribeEvent.BorrowsGrain, ScribeEvent.Complains, ScribeEvent.Works })
                if (Add(known.FirstOrDefault(item => item.Action == action && CanTell(request, item) && (late == null || item.Day >= late.Day))))
                    break;

            var strikers = request.Strikers(int.MaxValue).Where(item => Who(request, item) != null).ToList();
            if (strikers.Count > 0)
            {
                int half = request.Villagers.Count / 2;
                int mostOn = strikers.Count > half ? strikers[half].Day : int.MaxValue;
                if (strikers[0].Day < mostOn)
                    Add(strikers.Where(item => item.Day == strikers[0].Day).ToArray());
                if (mostOn < int.MaxValue)
                    Add(strikers.Where(item => item.Day <= mostOn).ToArray());
            }
            return chosen.OrderBy(events => events[events.Count - 1].Day).Take(ScribeRecord.MaxLines).ToList();
        }

        /// <summary>Tells these events and nothing else, in both languages.</summary>
        public static ScribeLine Tell(ScribeRequest request, IReadOnlyList<ScribeEvent> events)
        {
            var english = new List<string>();
            var arabic = new List<string>();
            var told = events;
            var strikers = events.Where(item => item.Action == ScribeEvent.JoinsStrike).ToList();
            int lastDay = events.Max(item => item.Day);
            // When the line knows everybody who has joined so far, it counts them instead of telling each day again.
            bool counts = strikers.Count > request.Villagers.Count / 2 && strikers.Count == request.Strikers(lastDay).Count;
            if (counts)
                told = events.Where(item => item.Action != ScribeEvent.JoinsStrike || item.Day == lastDay).ToList();

            foreach (var day in told.GroupBy(item => item.Day).OrderBy(group => group.Key))
            {
                english.Add($"Day {day.Key}.");
                arabic.Add($"يوم {day.Key}:");
                foreach (var (who, target, words, action) in Groups(day))
                {
                    english.Add(English(request, day.Key, who, target, words, action));
                    arabic.Add(Arabic(request, day.Key, who, target, words, action));
                }
                int late = request.DaysLate(day.Key);
                if (late > 0 && !counts && day.Any(item => item.Action == ScribeEvent.Complains || item.Action == ScribeEvent.JoinsStrike))
                {
                    english.Add($"The grain was {Number(late)} {(late == 1 ? "day" : "days")} late.");
                    arabic.Add($"القمح متأخر {ArabicDays(late)}.");
                }
            }
            if (counts)
            {
                bool all = strikers.Count == request.Villagers.Count;
                english.Add(all ? $"All {Number(strikers.Count)} had stopped work."
                    : $"{Capital(Number(strikers.Count))} of the {Number(request.Villagers.Count)} had stopped work.");
                arabic.Add($"بقوا {strikers.Count} من {request.Villagers.Count} سايبين الشغل.");
            }
            return new ScribeLine(string.Join(" ", english), string.Join(" ", arabic), events.Select(item => item.Id));
        }

        /// <summary>For the middle of a sentence: a name, or "the gardener" for somebody known by their job.</summary>
        internal static string Called(ScribeRequest request, string id)
        {
            if (id == ScribeRequest.Player)
                return "the stranger";
            string name = request.Villagers[id];
            return id == "meryt" || id == "amennakht" ? name : "the " + name.ToLowerInvariant();
        }

        internal static string CalledInArabic(ScribeRequest request, string id) =>
            ArabicNames.TryGetValue(id, out string name) ? name : request.Villagers[id];

        /// <summary>The same people doing the same thing on one day share a sentence, and so do words learned together.</summary>
        private static IEnumerable<(List<string> who, string target, List<string> words, string action)> Groups(IEnumerable<ScribeEvent> day)
        {
            var people = day.GroupBy(item => (item.Who, item.Target, item.Action))
                .Select(group => (group.Key.Who, group.Key.Target, group.Key.Action,
                    words: group.Select(item => item.Word).Where(word => word != null).Distinct().ToList()));
            foreach (var group in people.GroupBy(item => (item.Target, item.Action, words: string.Join(",", item.words))))
                yield return (group.Select(item => item.Who).ToList(), group.Key.Target, group.First().words, group.Key.Action);
        }

        private static string English(ScribeRequest request, int day, List<string> who, string target, List<string> words, string action)
        {
            if (action == ScribeEvent.WagesLate)
                return "The grain did not come.";
            string people = List(who.Select(id => Called(request, id)).ToList(), " and ");
            string other = target == null ? null : Called(request, target);
            string their = who.Count > 1 ? "their" : who[0] == "meryt" ? "her" : "his";
            string quoted = (words.Count == 1 ? "the word " : "the words ") + List(words.Select(word => $"\"{word}\"").ToList(), " and ");
            switch (action)
            {
                case ScribeEvent.Understood:
                    return $"{Capital(people)} learned {quoted} from {other}.";
                case ScribeEvent.TaughtBy:
                    return $"{Capital(other)} taught {people} {quoted}.";
                case ScribeEvent.SharesFood:
                    return $"{Capital(people)} shared {their} food with {other}.";
                case ScribeEvent.BorrowsGrain:
                    return $"{Capital(people)} borrowed grain from {other}.";
                case ScribeEvent.Complains:
                    return $"{Capital(people)} complained.";
                case ScribeEvent.Works:
                    return $"{Capital(people)} worked.";
                default:
                    // Only the tomb worker is known to have had tools to put down.
                    string stopped = who.Count == 1 && who[0] == "tomb_worker" ? "put down his tools" : null;
                    return IsFirst(request, day, who)
                        ? $"{Capital(people)} was the first to {stopped ?? "stop work"}."
                        : $"{Capital(people)} {stopped ?? "stopped work"}.";
            }
        }

        private static string Arabic(ScribeRequest request, int day, List<string> who, string target, List<string> words, string action)
        {
            if (action == ScribeEvent.WagesLate)
                return "القمح ماجاش.";
            string people = List(who.Select(id => CalledInArabic(request, id)).ToList(), " و");
            string other = target == null ? null : CalledInArabic(request, target);
            string quoted = List(words.Select(word => $"كلمة «{ArabicWords[word]}»").ToList(), " و");
            // The verb follows one man, one woman, or several people.
            string Verb(IReadOnlyList<string> subject, string man, string woman, string several) =>
                subject.Count > 1 ? several : subject[0] == "meryt" ? woman : man;
            switch (action)
            {
                case ScribeEvent.Understood:
                    return $"{people} {Verb(who, "اتعلم", "اتعلمت", "اتعلموا")} {quoted} من {other}.";
                case ScribeEvent.TaughtBy:
                    return $"{other} {Verb(new[] { target }, "علّم", "علّمت", "")} {people} {quoted}.";
                case ScribeEvent.SharesFood:
                    return $"{people} {Verb(who, "قسم أكله", "قسمت أكلها", "قسموا أكلهم")} مع {other}.";
                case ScribeEvent.BorrowsGrain:
                    return $"{people} {Verb(who, "استلف", "استلفت", "استلفوا")} قمح من {other}.";
                case ScribeEvent.Complains:
                    return $"{people} {Verb(who, "اشتكى", "اشتكت", "اشتكوا")}.";
                case ScribeEvent.Works:
                    return $"{people} {Verb(who, "اشتغل", "اشتغلت", "اشتغلوا")}.";
                default:
                    string first = IsFirst(request, day, who) ? Verb(who, "أول واحد ", "أول واحدة ", "") : "";
                    return $"{people} {first}{Verb(who, "ساب شغله", "سابت شغلها", "سابوا شغلهم")}.";
            }
        }

        private static bool IsFirst(ScribeRequest request, int day, List<string> who) =>
            who.Count == 1 && request.Strikers(day).All(item => item.Who == who[0]);

        private static string Who(ScribeRequest request, ScribeEvent item) =>
            item.Action == ScribeEvent.WagesLate || request.Villagers.ContainsKey(item.Who) ? item.Who : null;

        /// <summary>False when a detail is missing, so there is no true sentence for it.</summary>
        private static bool CanTell(ScribeRequest request, ScribeEvent item)
        {
            bool needsTarget = item.IsLearning || item.Action == ScribeEvent.SharesFood || item.Action == ScribeEvent.BorrowsGrain;
            return (!needsTarget || item.Target == ScribeRequest.Player
                       || item.Target != null && request.Villagers.ContainsKey(item.Target))
                   && (!item.IsLearning || item.Word != null && ArabicWords.ContainsKey(item.Word));
        }

        internal static string Number(int number) => number >= 0 && number < Numbers.Length ? Numbers[number] : number.ToString();

        private static string ArabicDays(int days) =>
            days == 1 ? "يوم" : days == 2 ? "يومين" : days <= 10 ? $"{days} أيام" : $"{days} يوم";

        private static string List(IReadOnlyList<string> items, string and) => items.Count < 2 ? string.Concat(items)
            : and == " و" ? string.Join(and, items) : string.Join(", ", items.Take(items.Count - 1)) + and + items[items.Count - 1];

        private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}
