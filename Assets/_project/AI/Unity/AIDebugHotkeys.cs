using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The demo and debug keys. AITest has one of these. F1: show or hide minds. F2: forget everything. F3: print the
    /// lexicons. F4: export the learning curve. F5: spread the last word. F6: show or hide what villagers think
    /// the player knows. F7 belongs to <see cref="RecognizerBench"/>.
    /// F9: the AI Mind dashboard. F10: a pre-trained Meryt in the House of Life, and back at the well.
    /// F11: the next day. L: grain rations on time or late. F12: the village just before the strike.
    /// In the story only the keys that show something work. The others would change what the player did.
    /// </summary>
    public sealed class AIDebugHotkeys : MonoBehaviour
    {
        private bool exporting;

        private void Update()
        {
            if (Keyboard.current is not { } keys || AIWorld.Instance is not { } world)
                return;
            if (keys.f1Key.wasPressedThisFrame)
                world.ShowMinds = !world.ShowMinds;
            if (keys.f3Key.wasPressedThisFrame)
                PrintLexicons(world);
            if (keys.f4Key.wasPressedThisFrame && !exporting)
                ExportLearningCurve();
            if (keys.f9Key.wasPressedThisFrame && !world.Story.CoversGame)
                world.Dashboard.Toggle();
            if (keys.f6Key.wasPressedThisFrame)
                world.ShowPlayerModels = !world.ShowPlayerModels;
            if (world.Story.IsRunning || world.Story.CoversGame)
                return;
            if (keys.f2Key.wasPressedThisFrame)
                world.ForgetEverything();
            if (keys.f5Key.wasPressedThisFrame && world.SpreadLastWord() is { } problem)
                Debug.Log("[Thoth AI] " + problem);
            if (keys.f11Key.wasPressedThisFrame)
                world.Village.NextDay();
            if (keys.f12Key.wasPressedThisFrame)
                world.Village.PrepareStrike();
            if (keys.lKey.wasPressedThisFrame && !DictionaryController.IsAnyOpen)
                world.Village.RationsLate = !world.Village.RationsLate;
            if (keys.f10Key.wasPressedThisFrame)
                world.Experience.Switch();
        }

        private static void PrintLexicons(AIWorld world)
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
        private async void ExportLearningCurve()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            await Task.CompletedTask;
            Debug.Log("[Thoth AI] The learning curve cannot be exported from a web build.");
#else
            exporting = true;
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
                exporting = false;
            }
#endif
        }
    }
}
