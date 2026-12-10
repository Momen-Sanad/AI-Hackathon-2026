using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Thoth.AI
{
    /// <summary>What one villager says, or what is written on one scroll, as signs instead of English.</summary>
    public sealed class WorldText
    {
        /// <summary>The name of the villager or thing in the scene.</summary>
        public string Name { get; }
        public bool IsScroll { get; }
        /// <summary>A small drawing for the label, see <see cref="WorldTexts.Icon"/>.</summary>
        public string Icon { get; }
        /// <summary>The hieroglyphs on the label once the player has met them.</summary>
        public IReadOnlyList<Concept> Title { get; }
        /// <summary>One line for a villager, several for a scroll.</summary>
        public IReadOnlyList<IReadOnlyList<Concept>> Lines { get; }
        /// <summary>The scene object a villager points at while saying this, or null.</summary>
        public string Place { get; }
        /// <summary>The true meaning. Players never see it, until Thoth reveals it.</summary>
        public string MeaningEnglish { get; }

        internal WorldText(string name, JsonValue json, WorldTexts.Reader reader)
        {
            Name = name;
            string kind = json["kind"].AsString();
            if (kind != "speech" && kind != "scroll")
                throw new AIDataException($"world_texts \"{name}\" has the unknown kind \"{kind}\".");
            IsScroll = kind == "scroll";
            Icon = json["icon"].AsString();
            Title = reader.Signs(name, json["name"]);
            Lines = json["tokens"].Items.Select(line => reader.Signs(name, line)).ToList();
            Place = json.Find("place")?.AsString();
            MeaningEnglish = json["meaning_en"].AsString();
            if (Lines.Count == 0 || !IsScroll && Lines.Count > 1)
                throw new AIDataException($"world_texts \"{name}\" needs one line, or more if it is a scroll.");
            if (Place != null && !Lines.SelectMany(line => line).Any(sign => sign.IsDirection))
                throw new AIDataException($"world_texts \"{name}\" has a place but no sign for a direction.");
        }
    }

    /// <summary>A plaque or a signpost.</summary>
    public sealed class WorldSign
    {
        /// <summary>The scene object that carries the lettering.</summary>
        public string Name { get; }
        public IReadOnlyList<Concept> Signs { get; }
        public string MeaningEnglish { get; }

        internal WorldSign(string name, JsonValue json, WorldTexts.Reader reader)
        {
            Name = name;
            Signs = reader.Signs(name, json["tokens"]);
            MeaningEnglish = json["meaning_en"].AsString();
        }
    }

    /// <summary>world_texts.json: everything the village says and writes.</summary>
    public sealed class WorldTexts
    {
        private readonly Dictionary<string, WorldText> texts;
        private readonly Dictionary<string, IReadOnlyList<IReadOnlyList<Point>>> icons;

        public IReadOnlyCollection<WorldText> Texts => texts.Values;
        public IReadOnlyList<WorldSign> Signs { get; }

        private WorldTexts(JsonValue json, IReadOnlyList<Concept> vocabulary)
        {
            var reader = new Reader(vocabulary);
            icons = json["icons"].Members.ToDictionary(icon => icon.Key, icon => GlyphTemplateFile.ReadDrawing(icon.Value));
            texts = json["texts"].Members.ToDictionary(text => text.Key, text => new WorldText(text.Key, text.Value, reader));
            Signs = json["signs"].Members.Select(sign => new WorldSign(sign.Key, sign.Value, reader)).ToList();
            foreach (var text in texts.Values)
                Icon(text.Icon);
        }

        /// <param name="vocabulary">Every sign of concepts.json, also the ones the player cannot learn yet.</param>
        public static WorldTexts Parse(string json, IReadOnlyList<Concept> vocabulary) =>
            new WorldTexts(JsonValue.Parse(json, "world_texts"), vocabulary);

        /// <summary>Returns null when nobody has written tokens for this name.</summary>
        public WorldText Find(string name) => texts.TryGetValue(name, out var text) ? text : null;

        public IReadOnlyList<IReadOnlyList<Point>> Icon(string name) => icons.TryGetValue(name, out var icon)
            ? icon : throw new AIDataException($"world_texts has no icon \"{name}\".");

        /// <summary>
        /// The same file with another true meaning for one text. Everything else in the file stays as it was
        /// written, so the change is easy to review.
        /// </summary>
        public static string WithMeaning(string json, string name, string meaning)
        {
            var texts = JsonValue.Parse(json, "world_texts")["texts"];
            string old = Quote(texts[name]["meaning_en"].AsString());
            int entry = json.IndexOf(Quote(name) + ": {", System.StringComparison.Ordinal);
            int at = entry < 0 ? -1 : json.IndexOf("\"meaning_en\": " + old, entry, System.StringComparison.Ordinal);
            if (at < 0)
                throw new AIDataException($"world_texts \"{name}\" could not be changed. Write its meaning_en by hand.");
            int start = at + "\"meaning_en\": ".Length;
            return json.Substring(0, start) + Quote(meaning) + json.Substring(start + old.Length);
        }

        private static string Quote(string text)
        {
            var quoted = new StringBuilder("\"");
            foreach (char letter in text)
                quoted.Append(letter switch
                {
                    '"' => "\\\"",
                    '\\' => "\\\\",
                    '\n' => "\\n",
                    '\r' => "\\r",
                    '\t' => "\\t",
                    _ => letter.ToString()
                });
            return quoted.Append('"').ToString();
        }

        internal sealed class Reader
        {
            private readonly Dictionary<string, Concept> vocabulary;

            public Reader(IEnumerable<Concept> vocabulary) =>
                this.vocabulary = vocabulary.ToDictionary(concept => concept.Id);

            public IReadOnlyList<Concept> Signs(string name, JsonValue json)
            {
                var signs = json.Items.Select(item => vocabulary.TryGetValue(item.AsString(), out var concept) ? concept
                    : throw new AIDataException($"world_texts \"{name}\" uses \"{item.AsString()}\", which is not in concepts."))
                    .ToList();
                return signs.Count > 0 ? signs : throw new AIDataException($"world_texts \"{name}\" has a line without tokens.");
            }
        }
    }
}
