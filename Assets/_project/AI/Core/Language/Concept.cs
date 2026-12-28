using System.Collections.Generic;
using System.Linq;

namespace Thoth.AI
{
    /// <summary>Something a sign can mean, with the real Egyptian writing shown once it is understood.</summary>
    public sealed class Concept
    {
        public string Id { get; }
        public string English { get; }
        public string Arabic { get; }
        public string ArabicTransliteration { get; }
        public string Egyptian { get; }
        public string Gardiner { get; }
        /// <summary>The real hieroglyph as a sign. The player's own signs have IDs that start with "g_".</summary>
        public string HieroglyphId => Gardiner;
        /// <summary>Line drawing of the real hieroglyph in a 100 by 100 box.</summary>
        public IReadOnlyList<IReadOnlyList<Point>> Hieroglyph { get; }
        /// <summary>Scene objects that bring this concept to mind.</summary>
        public IReadOnlyList<string> Objects { get; }
        /// <summary>False for signs that villagers and scrolls use, but that nobody can teach the player yet.</summary>
        public bool IsLearnable { get; }
        /// <summary>It can be learned in the village after the story and in the AI demo, but not in the story.</summary>
        public bool IsLater { get; }
        /// <summary>The sign says where something is. A villager who uses it points there.</summary>
        public bool IsDirection { get; }

        /// <summary>An action, not a thing: the villager acts it out, and the player clicks the villager.</summary>
        public bool IsGesture { get; }

        private Concept(JsonValue json)
        {
            Id = json["id"].AsString();
            English = json["english"].AsString();
            Arabic = json["arabic"].AsString();
            ArabicTransliteration = json["arabicTransliteration"].AsString();
            Egyptian = json["egyptian"].AsString();
            Gardiner = json["gardiner"].AsString();
            Hieroglyph = GlyphTemplateFile.ReadDrawing(json["hieroglyph"]);
            Objects = json["objects"].Items.Select(item => item.AsString()).ToList();
            IsLearnable = json.Find("learnable")?.AsBool() ?? true;
            IsLater = json.Find("later")?.AsBool() ?? false;
            IsDirection = json.Find("direction")?.AsBool() ?? false;
            IsGesture = json.Find("gesture")?.AsBool() ?? false;
        }

        /// <summary>The words the player and the villagers can learn from each other.</summary>
        public static List<Concept> ParseFile(string json) =>
            ParseVocabulary(json).Where(concept => concept.IsLearnable).ToList();

        /// <summary>The words that come later than the story.</summary>
        public static List<Concept> ParseLater(string json) =>
            ParseVocabulary(json).Where(concept => concept.IsLater).ToList();

        /// <summary>Every sign in the village, also the ones the player cannot learn yet.</summary>
        public static List<Concept> ParseVocabulary(string json)
        {
            var concepts = JsonValue.Parse(json, "concepts")["concepts"].Items.Select(item => new Concept(item)).ToList();
            if (concepts.Count(concept => concept.IsLearnable) < 2 || concepts.Select(concept => concept.Id).Distinct().Count() != concepts.Count
                || concepts.Select(concept => concept.HieroglyphId).Distinct().Count() != concepts.Count)
                throw new AIDataException("concepts needs at least two concepts to learn, and all with different IDs and hieroglyphs.");
            return concepts;
        }
    }
}
