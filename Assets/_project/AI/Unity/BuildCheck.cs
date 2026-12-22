using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Lets a finished build check itself: ThothMaat.exe -selfcheck folder. It recognizes our example drawings, plays the
    /// strike, saves pictures and result.txt in the folder, and quits. Without that argument it does nothing.
    /// </summary>
    internal sealed class BuildCheck : MonoBehaviour
    {
        private string folder, errors = "";

        [RuntimeInitializeOnLoadMethod]
        private static void Begin()
        {
            var words = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(words, "-selfcheck");
            if (Application.isEditor || at < 0 || at + 1 >= words.Length)
                return;
            Application.runInBackground = true;
            var check = new GameObject("Build check").AddComponent<BuildCheck>();
            check.folder = Path.GetFullPath(words[at + 1]);
        }

        private void OnEnable() => Application.logMessageReceived += Hear;
        private void OnDisable() => Application.logMessageReceived -= Hear;

        private void Hear(string message, string trace, LogType type)
        {
            if (type != LogType.Log && type != LogType.Warning)
                errors += $"{type}: {message}\n{trace}\n";
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            yield return new WaitForSeconds(4);
            var world = AIWorld.Instance;
            string report = $"{Screen.width} by {Screen.height}, {world.Concepts.Count} words, {world.Minds.Count} villagers who learn\n";
            var examples = AIData.LoadTemplates().SelectMany(sign => sign.Drawings.Select(drawing => (sign.Id, drawing))).ToList();
            int right = examples.Count(example => world.Recognizer.Recognize(example.drawing)[0].GlyphId == example.Id);
            report += $"{right} of {examples.Count} example drawings recognized\n";
            yield return Picture("1-start");
            world.Village.PrepareStrike();
            yield return new WaitForSeconds(3);
            yield return Picture("2-before");
            world.Village.NextDay();
            yield return new WaitForSeconds(3);
            world.Village.NextDay();
            yield return new WaitForSeconds(2);
            world.Dashboard.Toggle();
            yield return new WaitForSeconds(0.5f);
            yield return Picture("3-dashboard");
            world.Dashboard.Toggle();
            for (float left = 40; left > 0 && !world.Village.IsTitleVisible; left -= Time.deltaTime)
                yield return null;
            yield return new WaitForSeconds(1);
            yield return Picture("4-strike");
            report += $"{world.Village.Society.Joined} of 5 on strike, the title is {(world.Village.IsTitleVisible ? "on" : "NOT on")} the screen\n";
            File.WriteAllText(Path.Combine(folder, "result.txt"), report + (errors == "" ? "No errors.\n" : errors));
            Application.Quit();
        }

        private IEnumerator Picture(string name)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
            yield return new WaitForSeconds(0.5f);
        }
    }
}
