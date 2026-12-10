using System.Collections.Generic;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>Loads the JSON data files. They live in Resources so they also load in a WebGL build.</summary>
    public static class AIData
    {
        private const string Folder = "ThothAI/";
        public const string TemplatesFile = "glyph_templates";

        public static Tuning LoadTuning() => Tuning.Parse(Read("tuning"));
        public static List<Concept> LoadConcepts() => Concept.ParseFile(Read("concepts"));
        public static List<VillagerProfile> LoadVillagers() => VillagerProfile.ParseFile(Read("villagers"));
        public static LineCache LoadLines() => LineCache.Parse(Read("lines_cache"));
        public static List<GlyphTemplates> LoadTemplates() => GlyphTemplateFile.Parse(Read(TemplatesFile));

        private static string Read(string file)
        {
            var asset = Resources.Load<TextAsset>(Folder + file);
            return asset ? asset.text : throw new AIDataException($"Resources/{Folder}{file}.json was not found.");
        }

#if UNITY_EDITOR
        /// <summary>Writes the template file back into the project. Only possible in the Editor.</summary>
        public static void SaveTemplates(IReadOnlyList<GlyphTemplates> templates)
        {
            string path = UnityEditor.AssetDatabase.GetAssetPath(Resources.Load<TextAsset>(Folder + TemplatesFile));
            System.IO.File.WriteAllText(path, GlyphTemplateFile.Write(templates));
            UnityEditor.AssetDatabase.ImportAsset(path);
        }
#endif
    }
}
