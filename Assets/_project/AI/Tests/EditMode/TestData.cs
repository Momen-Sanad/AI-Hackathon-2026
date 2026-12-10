using System.IO;
using System.Runtime.CompilerServices;

namespace Thoth.AI.Tests
{
    /// <summary>Reads the shipped JSON files, so the tests check the numbers the game really uses.</summary>
    internal static class TestData
    {
        public static Tuning Tuning => Tuning.Parse(Read("tuning.json"));

        public static string ProjectFolder => Path.GetFullPath(Path.Combine(Here(), "..", "..", "..", "..", ".."));

        public static string Read(string file) =>
            File.ReadAllText(Path.Combine(Here(), "..", "..", "Data", "Resources", "ThothAI", file));

        private static string Here([CallerFilePath] string file = "") => Path.GetDirectoryName(file);
    }
}
