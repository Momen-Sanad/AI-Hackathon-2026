using System;
using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>A moment when a villager says something.</summary>
    public enum SpeechEvent
    {
        Asking,
        Confused,
        Understood,
        TaughtOther,
        LearnedFromOther,
        TeachPlayer,
        PlayerCorrect,
        PlayerWrong,
        ShowAnswer
    }

    /// <summary>One thing a villager can say. A live language model would return exactly these three fields.</summary>
    public sealed class SpokenLine
    {
        public string Arabic { get; }
        public string Transliteration { get; }
        public string English { get; }

        internal SpokenLine(JsonValue json, int maxWords)
        {
            Arabic = json["arabic"].AsString();
            Transliteration = json["transliteration"].AsString();
            English = json["english"].AsString();
            if (string.IsNullOrWhiteSpace(Arabic) || string.IsNullOrWhiteSpace(English))
                throw new AIDataException("lines_cache has an empty line.");
            if (Arabic.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length > maxWords)
                throw new AIDataException($"lines_cache has a line over {maxWords} words: {Arabic}");
        }
    }

    /// <summary>Every line in lines_cache.json. The keys are villager.concept.event, and "any" fits everything.</summary>
    public sealed class LineCache
    {
        public const string Any = "any";

        private static readonly Dictionary<SpeechEvent, string> EventNames = new Dictionary<SpeechEvent, string>
        {
            [SpeechEvent.Asking] = "asking",
            [SpeechEvent.Confused] = "confused",
            [SpeechEvent.Understood] = "understood",
            [SpeechEvent.TaughtOther] = "taught_other",
            [SpeechEvent.LearnedFromOther] = "learned_from_other",
            [SpeechEvent.TeachPlayer] = "teach_player",
            [SpeechEvent.PlayerCorrect] = "player_correct",
            [SpeechEvent.PlayerWrong] = "player_wrong",
            [SpeechEvent.ShowAnswer] = "show_answer"
        };

        private readonly Dictionary<string, IReadOnlyList<SpokenLine>> lines;

        public IReadOnlyDictionary<string, IReadOnlyList<SpokenLine>> Lines => lines;

        private LineCache(Dictionary<string, IReadOnlyList<SpokenLine>> lines) => this.lines = lines;

        public static LineCache Parse(string json)
        {
            var file = JsonValue.Parse(json, "lines_cache");
            int maxWords = file["request"]["maxWords"].AsInt();
            var lines = file["lines"].Members.ToDictionary(entry => entry.Key,
                entry => (IReadOnlyList<SpokenLine>)entry.Value.Items.Select(line => new SpokenLine(line, maxWords)).ToList());

            foreach (var entry in lines)
            {
                string[] parts = entry.Key.Split('.');
                if (parts.Length != 3 || !EventNames.ContainsValue(parts[2]) || entry.Value.Count == 0)
                    throw new AIDataException($"lines_cache has a wrong entry: \"{entry.Key}\".");
            }
            foreach (string name in EventNames.Values)
                if (!lines.ContainsKey($"{Any}.{Any}.{name}"))
                    throw new AIDataException($"lines_cache needs a fallback for \"{name}\".");
            return new LineCache(lines);
        }

        public static string Key(string villager, string concept, SpeechEvent moment) =>
            $"{villager}.{concept}.{EventNames[moment]}";

        /// <summary>The most specific lines there are: this villager and concept first, then either, then neither.</summary>
        public IReadOnlyList<SpokenLine> Find(string villager, string concept, SpeechEvent moment)
        {
            foreach (string key in new[]
                     {
                         Key(villager, concept, moment), Key(villager, Any, moment), Key(Any, concept, moment)
                     })
                if (lines.TryGetValue(key, out var found))
                    return found;
            return lines[Key(Any, Any, moment)];
        }
    }

    /// <summary>Chooses what villagers say.</summary>
    public sealed class VillagerLines
    {
        private readonly LineCache cache;
        private readonly Random random;
        private readonly Dictionary<string, SpokenLine> last = new Dictionary<string, SpokenLine>(StringComparer.Ordinal);

        public VillagerLines(LineCache cache, int seed)
        {
            this.cache = cache;
            random = new Random(seed);
        }

        /// <summary>A fitting line. A villager never says the same one twice in a row if there is another.</summary>
        public SpokenLine Pick(string villager, string concept, SpeechEvent moment)
        {
            var found = cache.Find(villager, concept ?? LineCache.Any, moment);
            last.TryGetValue(villager, out var previous);
            var fresh = found.Where(line => line != previous).ToList();
            var line = fresh.Count == 0 ? found[0] : fresh[random.Next(fresh.Count)];
            last[villager] = line;
            return line;
        }
    }
}
