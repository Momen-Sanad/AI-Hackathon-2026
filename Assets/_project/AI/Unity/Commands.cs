using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>What the keys and the buttons of the bar do. Both call these, so they cannot differ.</summary>
    internal static class Commands
    {
        public static bool IsExporting { get; private set; }

        public static void Mind(AIWorld world)
        {
            if (!world.Story.CoversGame)
                world.Dashboard.Toggle();
        }

        public static void Sound(AIWorld world) => world.Sound.Mute(!world.Sound.IsMuted);
        public static void Minds(AIWorld world)
        {
            if (!world.Story.AskForMinds())
                world.ShowMinds = !world.ShowMinds;
        }

        public static void PlayerModel(AIWorld world) => world.ShowPlayerModels = !world.ShowPlayerModels;
        public static void NextDay(AIWorld world) => world.Village.NextDay();
        public static void LateWages(AIWorld world) => world.Village.RationsLate = !world.Village.RationsLate;
        public static void Strike(AIWorld world) => world.Village.PrepareStrike();
        public static void PlaceDemo(AIWorld world) => world.Experience.Switch();

        public static void Share(AIWorld world)
        {
            if (world.Guide.Share() is { } problem)
                Debug.Log("[Thoth AI] " + problem);
        }

        public static void Print(AIWorld world)
        {
            foreach (var mind in world.Minds)
            {
                string name = mind.Brain.Profile.Name;
                var ways = mind.Teacher.Strategies;
                Debug.Log($"[Thoth AI] What {name} believes, P(meaning | sign):\n"
                    + (mind.Brain.Lexicon.KnownGlyphs.Count == 0 ? "nothing learned yet\n" : mind.Brain.Lexicon.ToTable()));
                Debug.Log($"[Thoth AI] What {name} thinks you know: {string.Join(", ", mind.Teacher.PlayerKnowledge())}\n"
                    + "How often their help worked: " + string.Join(", ", TeachingStrategyBandit.All.Select(way =>
                        $"{way} {ways.SuccessRate(way) * ways.Tries(way):0} of {ways.Tries(way)}")));
            }
        }

        /// <summary>Plays the simulated lessons from the tests again, away from the main thread.</summary>
        public static async void Curve()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            await Task.CompletedTask;
            Debug.Log("[Thoth AI] The learning curve cannot be exported from a web build.");
#else
            if (IsExporting)
                return;
            IsExporting = true;
            try
            {
                string folder = Application.isEditor ? "Logs" : Application.persistentDataPath;
                string path = Path.GetFullPath(Path.Combine(folder, "learning_curve.csv"));
                var tuning = AIData.LoadTuning();
                var concepts = AIData.LoadConcepts();
                var templates = AIData.LoadTemplates();
                var villager = AIData.LoadVillagers()[0];
                Debug.Log($"[Thoth AI] Simulating {tuning.Simulation.Games} games with {villager.Name}...");
                await Task.Run(() =>
                {
                    var curve = LearningCurve.Simulate(tuning, villager, concepts, templates, 1);
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.WriteAllText(path, LearningCurve.ToCsv(curve));
                });
                Debug.Log("[Thoth AI] Saved " + path);
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                IsExporting = false;
            }
#endif
        }
    }
}
