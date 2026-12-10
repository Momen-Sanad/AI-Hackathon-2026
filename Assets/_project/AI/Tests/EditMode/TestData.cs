using System.IO;
using System.Runtime.CompilerServices;

namespace Thoth.AI.Tests
{
    /// <summary>Reads the shipped JSON files, so the tests check the numbers the game really uses.</summary>
    internal static class TestData
    {
        public static Tuning Tuning => Tuning.Parse(Read("tuning.json"));

        public static string Read(string file, [CallerFilePath] string here = "") =>
            File.ReadAllText(Path.Combine(Path.GetDirectoryName(here), "..", "..", "Data", "Resources", "ThothAI",
                file));
    }
}
