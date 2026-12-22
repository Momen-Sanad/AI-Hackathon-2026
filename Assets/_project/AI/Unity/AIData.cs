using System.Collections.Generic;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>Loads the JSON data files. They live in Resources so they also load in a WebGL build.</summary>
    public static class AIData
    {
        private const string Folder = "ThothAI/";
        public const string TemplatesFile = "glyph_templates";
        public const string WorldTextsFile = "world_texts";

        public static Tuning LoadTuning() => Tuning.Parse(Read("tuning"));
        public static List<Concept> LoadConcepts() => Concept.ParseFile(Read("concepts"));
        /// <summary>Also the signs that the player cannot learn yet.</summary>
        public static List<Concept> LoadVocabulary() => Concept.ParseVocabulary(Read("concepts"));
        public static WorldTexts LoadWorldTexts() => WorldTexts.Parse(Read(WorldTextsFile), LoadVocabulary());
        public static List<VillagerProfile> LoadVillagers() => VillagerProfile.ParseFile(Read("villagers"));
        public static LineCache LoadLines() => LineCache.Parse(Read("lines_cache"));
        public static StoryScript LoadStory() => StoryScript.Parse(Read("story"));
        /// <summary>The zones for the learned places, and the lessons that the debug key loads.</summary>
        public static List<Place> LoadPlaces() => Place.ParseFile(Read("places"));
        public static List<PlaceLessons> LoadPlaceLessons() => PlaceLessons.Parse(Read("places"));
        /// <summary>A house, a door, a jar, a path, plants and a scroll for the market. Made by LearningThingsMenu.</summary>
        internal static GameObject LoadThings()
        {
            var things = Resources.Load<GameObject>(Folder + "MarketThings");
            return things ? things : throw new AIDataException($"Resources/{Folder}MarketThings.prefab was not found.");
        }

        /// <summary>The intro film. Null when it is missing.</summary>
        /// <summary>The villagers trained by Tools/VillageTraining.</summary>
        internal static LearnedPolicy LoadLearned() => LearnedPolicy.Parse(Read("learned_villagers"));
        internal static Texture2D LoadLearningCurve() => Resources.Load<Texture2D>(Folder + "learning_curve");
        internal static FilmReel LoadFilm() => Resources.Load<FilmReel>(Folder + "intro_film");

        public static List<GlyphTemplates> LoadTemplates() => GlyphTemplateFile.Parse(Read(TemplatesFile));

        private static string Read(string file)
        {
            var asset = Resources.Load<TextAsset>(Folder + file);
            return asset ? asset.text : throw new AIDataException($"Resources/{Folder}{file}.json was not found.");
        }

#if UNITY_EDITOR
        /// <summary>Writes the template file back into the project. Only possible in the Editor.</summary>
        public static void SaveTemplates(IReadOnlyList<GlyphTemplates> templates) =>
            Save(TemplatesFile, GlyphTemplateFile.Write(templates));

        /// <summary>Keeps the English of the scene as the true meaning of a text.</summary>
        internal static void SaveMeaning(string name, string meaning) =>
            Save(WorldTextsFile, WorldTexts.WithMeaning(Read(WorldTextsFile), name, meaning));

        private static void Save(string file, string text)
        {
            string path = UnityEditor.AssetDatabase.GetAssetPath(Resources.Load<TextAsset>(Folder + file));
            System.IO.File.WriteAllText(path, text);
            UnityEditor.AssetDatabase.ImportAsset(path);
        }
#endif
    }
}
