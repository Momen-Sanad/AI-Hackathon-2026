using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// The learning check: three questions before the story and the same three after it. It is off by default. The answers and
    /// the time go to a file on this computer, and to nowhere else.
    /// </summary>
    internal sealed class LearningScreen : MonoBehaviour
    {
        /// <summary>What the presenter chose. Null: as in tuning.json. It stays when the village loads again.</summary>
        internal static bool? Asked;
        /// <summary>Only for the checks: another folder for the answers.</summary>
        internal static string Folder;
        /// <summary>When the player who plays now answered the first time.</summary>
        private static DateTime? started;

        private AIWorld world;
        private IReadOnlyDictionary<string, StoryText> texts;
        private Canvas canvas;
        private RectTransform page;
        private bool isDeclined;
        private string chosen;

        internal IReadOnlyList<LearningQuestion> Questions { get; private set; }
        internal bool IsOn => Asked ?? world.Tuning.Features.LearningCheck;
        internal bool IsAsking { get; private set; }
        internal bool IsOpen => canvas && canvas.gameObject.activeSelf;
        internal LearningQuestion Question { get; private set; }
        internal readonly Dictionary<string, Button> Answers = new();
        internal Button DeclineButton { get; private set; }
        internal Button CloseButton { get; private set; }
        internal string Line { get; private set; } = "";
        internal static string FilePath => Path.Combine(Folder ?? Application.persistentDataPath, "learning_check.csv");

        public static LearningScreen Create(AIWorld world)
        {
            var screen = new GameObject("Learning check").AddComponent<LearningScreen>();
            screen.transform.SetParent(world.transform, false);
            screen.world = world;
            screen.Questions = AIData.LoadLearning(out screen.texts);
            return screen;
        }

        /// <summary>Asks before the story. Whoever says no is not asked again at the end.</summary>
        internal IEnumerator AskBefore()
        {
            started = null;
            if (!IsOn)
                yield break;
            var now = DateTime.Now;
            yield return Ask(false, now);
            if (!isDeclined)
                started = now;
        }

        /// <param name="log">After a story with skipped parts the answers would say nothing.</param>
        internal IEnumerator AskAfter(StoryLog log)
        {
            if (!IsOn || started is not { } began || log.HasSkipped)
                yield break;
            started = null;
            yield return Ask(true, began);
        }

        private IEnumerator Ask(bool isAfter, DateTime began)
        {
            isDeclined = false;
            IsAsking = true;
            var given = new List<string>();
            foreach (var question in Questions)
            {
                Show(question, isAfter, given.Count);
                while (chosen == null && !isDeclined)
                    yield return null;
                if (isDeclined)
                    break;
                given.Add(chosen);
            }
            Close();
            IsAsking = false;
            Question = null;
            if (!isDeclined)
                Save(LearningResults.Line(began, isAfter, given));
        }

        /// <summary>The button, and Ctrl + Right.</summary>
        internal void Decline() => isDeclined = true;

        private void Save(string line)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                if (!File.Exists(FilePath))
                    File.WriteAllText(FilePath, LearningResults.Head(Questions) + "\n");
                File.AppendAllText(FilePath, line + "\n");
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                // The story must go on without it, for example when the file is open in Excel.
                Debug.LogWarning("The answers could not be saved: " + problem.Message);
            }
        }

        internal LearningResults Results()
        {
            try
            {
                return new LearningResults(Questions, File.Exists(FilePath) ? File.ReadAllLines(FilePath) : Array.Empty<string>());
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning("The answers could not be read: " + problem.Message);
                return new LearningResults(Questions, Array.Empty<string>());
            }
        }

        // ---------------------------------------------------------------- The screen

        private void NewPage()
        {
            Close();
            canvas = UIKit.Canvas("Learning check", transform, 96, true);
            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Night", canvas.transform)), new Color(0.07f, 0.045f, 0.03f, 1), true);
            page = StoryUI.Middle("Page", canvas.transform, 0, 0, 1600, 900);
            Portrait.Pannable(page, 0.75f);
        }

        private void Close()
        {
            Answers.Clear();
            if (!canvas)
                return;
            canvas.gameObject.SetActive(false);
            Destroy(canvas.gameObject);
            canvas = null;
        }

        private void Show(LearningQuestion question, bool isAfter, int number)
        {
            NewPage();
            Question = question;
            chosen = null;
            TwoLanguages.Create(UIKit.Box("Title", page, 200, 796, 1200, 70), 25, UIKit.Amber).Show(texts[isAfter ? "askAfter" : "askBefore"]);
            var count = UIKit.Text(UIKit.Box("Number", page, 700, 752, 200, 36), 22, UIKit.Grey, TextAlignmentOptions.Center);
            count.text = $"{number + 1} / {Questions.Count}";
            TwoLanguages.Create(UIKit.Box("Question", page, 200, 630, 1200, 112), 38, UIKit.Gold).Show(question.Text);
            Line = question.Text.English;
            for (int i = 0; i < question.Answers.Count; i++)
            {
                var (id, text) = question.Answers[i];
                Answers[id] = StoryUI.Button("Answer " + id, page, 440, 536 - 88 * i, 720, 78, text, id == "unknown" ? UIKit.Ink : UIKit.Teal, () => chosen ??= id, 25);
            }
            TwoLanguages.Create(UIKit.Box("About", page, 60, 30, 1100, 66), 18, UIKit.Paper, TextAlignmentOptions.MidlineLeft).Show(texts["about"]);
            DeclineButton = StoryUI.Button("Decline", page, 1220, 30, 320, 66, texts["decline"], UIKit.Ink, Decline, 20);
        }

        /// <summary>Only what is in the file.</summary>
        internal void ShowResults()
        {
            NewPage();
            var results = Results();
            StoryText Number(int n) => new(n.ToString(), n.ToString());
            TwoLanguages.Create(UIKit.Box("Title", page, 60, 800, 1300, 80), 32, UIKit.Gold, TextAlignmentOptions.MidlineLeft).Show(texts["resultsTitle"]);
            CloseButton = UIKit.Button(UIKit.Box("Close", page, 1480, 812, 64, 58), "X", UIKit.Ink);
            Portrait.KeepOnScreen((RectTransform)CloseButton.transform, page);
            CloseButton.onClick.AddListener(() => { world.PlayClick(); Close(); });
            bool isEmpty = results.Players == 0;
            var top = isEmpty ? texts["noResults"] : texts["players"].With(("n", Number(results.Players)), ("m", Number(results.Unfinished)));
            Line = top.English;
            TwoLanguages.Create(UIKit.Box("Players", page, 60, 730, 1480, 60), 23, UIKit.Paper, TextAlignmentOptions.MidlineLeft).Show(top);
            for (int i = 0; i < Questions.Count && !isEmpty; i++)
            {
                var question = Questions[i];
                var (before, after) = results.RightAnswers(question);
                float y = 560 - 176 * i;
                TwoLanguages.Create(UIKit.Box("Question", page, 60, y + 88, 1480, 62), 25, UIKit.Gold, TextAlignmentOptions.MidlineLeft).Show(question.Text);
                foreach (var (key, right, down, colour) in new[] { ("before", before, 44f, UIKit.Grey), ("after", after, 0f, UIKit.Teal) })
                {
                    UIKit.Fill(UIKit.Box("Room", page, 560, y + down + 6, 900, 30), new Color(0.22f, 0.15f, 0.10f, 1));
                    if (right > 0)
                        UIKit.Fill(UIKit.Box("Right", page, 560, y + down + 6, 900f * right / results.Players, 30), colour);
                    var line = texts[key].With(("n", Number(right)), ("all", Number(results.Players)));
                    TwoLanguages.Create(UIKit.Box("Line", page, 60, y + down, 480, 42), 17, UIKit.Paper, TextAlignmentOptions.MidlineLeft).Show(line);
                    Line += " | " + line.English;
                }
            }
            if (!isEmpty)
                TwoLanguages.Create(UIKit.Box("Small", page, 60, 90, 1480, 54), 19, UIKit.Amber, TextAlignmentOptions.MidlineLeft).Show(texts["small"]);
            TwoLanguages.Create(UIKit.Box("File", page, 60, 24, 420, 56), 17, UIKit.Grey, TextAlignmentOptions.MidlineLeft).Show(texts["file"]);
            var path = UIKit.Text(UIKit.Box("Path", page, 490, 24, 1050, 56), 17, UIKit.Grey, TextAlignmentOptions.MidlineLeft);
            path.text = FilePath;
        }
    }
}
