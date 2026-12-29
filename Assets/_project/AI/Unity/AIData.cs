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
        public static LifeScript LoadLife() => LifeScript.Parse(Read("life"));
        /// <summary>What the ground of the village is made of. A new one each time, because every game adds its own things to it.</summary>
        public static GroundMap LoadGround() => GroundMap.Parse(Read("ground"));
        /// <summary>What everybody minds on the way, trained by Tools/WalkTraining.</summary>
        internal static WalkHabits WalkHabits => walkHabits ??= Thoth.AI.WalkHabits.Parse(Read("learned_walk"));
        private static WalkHabits walkHabits;
        /// <summary>How the people of life.json decide, trained by Tools/LifeTraining.</summary>
        internal static LearnedLife LoadLearnedLife() => LearnedLife.Parse(Read("learned_life"));
        internal static SideQuestScript LoadSideQuests() => SideQuestScript.Parse(Read("side_quests"));
        internal static List<QuestSpot> LoadQuestSpots() => QuestSpot.ParseFile(Read("places"));
        internal static IReadOnlyList<PresenterMoment> LoadPresenter(out IReadOnlyDictionary<string, StoryText> texts)
        {
            string file = Read("presenter");
            texts = StoryText.ParseTexts(file);
            return PresenterMoment.ParseFile(file);
        }
        internal static IReadOnlyList<LearningQuestion> LoadLearning(out IReadOnlyDictionary<string, StoryText> texts)
        {
            string file = Read("learning");
            texts = StoryText.ParseTexts(file);
            return LearningQuestion.Parse(file);
        }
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
        /// <summary>Our own small language model, trained by Tools/ScribeTraining.</summary>
        internal static LittleScribe LoadScribe()
        {
            var asset = Resources.Load<TextAsset>(Folder + "little_scribe");
            return LittleScribe.Parse(asset ? asset.bytes : throw new AIDataException($"Resources/{Folder}little_scribe.bytes was not found."));
        }

        internal static Texture2D LoadLearningCurve() => Resources.Load<Texture2D>(Folder + "learning_curve");
        /// <summary>A picture by its name, or null.</summary>
        internal static Texture2D LoadPicture(string name) => Resources.Load<Texture2D>(Folder + name);
        internal static FilmReel LoadFilm() => Resources.Load<FilmReel>(Folder + "intro_film");

        public static List<GlyphTemplates> LoadTemplates() => GlyphTemplateFile.Parse(Read(TemplatesFile));
        /// <summary>The words, drawings and things that come after the story.</summary>
        internal static List<Concept> LoadLaterConcepts() => Concept.ParseLater(Read("concepts"));
        internal static List<GlyphTemplates> LoadMoreTemplates() => GlyphTemplateFile.Parse(Read("more_glyphs"));
        internal static List<ThingSpot> LoadThingSpots() => ThingSpot.ParseFile(Read("places"));
        internal static GameObject LoadMoreThings()
        {
            var things = Resources.Load<GameObject>(Folder + "MoreThings");
            return things ? things : throw new AIDataException($"Resources/{Folder}MoreThings.prefab was not found.");
        }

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
