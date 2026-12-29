using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// Everything the story shows: the title, the cards, the goal, the journal and its question. It decides nothing;
    /// <see cref="StoryMode"/> tells it what to show and hears what is clicked.
    /// </summary>
    internal sealed class StoryScreen : MonoBehaviour
    {
        private const int EntriesShown = 2;
        private static readonly Color Dark = new(0.05f, 0.03f, 0.02f, 0.86f);

        private StoryScript script;
        private StoryWriter writer;
        private Canvas titleCanvas, cardCanvas, goalCanvas, workCanvas;
        private TMP_Text cardNumber;
        private TwoLanguages cardText, goalText, hintText, skippedText, questionResult;
        private RectTransform goalBox, hintBox, journal, question;
        private CanvasGroup cardFade;
        private readonly List<TwoLanguages> entries = new();
        private readonly List<Button> choices = new();
        private readonly List<GameObject> teamPanels = new();
        private HieroglyphRenderer feather;
        private JournalQuestion asked;
        private bool cardClicked, isExplained, isExplaining;
        private RectTransform cardLabels, cardClick;
        private float skippedUntil;
        private RectTransform band, titleBox, skippedBox;
        private Button quitButton;
        private bool wantsTeam = true, teamWasUpright, isAside, isLow, goalWasUpright;
        private bool isWideJournalOpen = true, isUprightJournalOpen;

        public Button BeginButton { get; private set; }
        public Button FreeButton { get; private set; }
        internal Button SizeButton { get; private set; }
        /// <summary>The bar at the bottom has these two.</summary>
        public Button DayButton => AIWorld.Instance.Bar["day"].Button;
        public Button CloseQuestion { get; private set; }
        /// <summary>Opens the source cards.</summary>
        public Button SourcesButton => AIWorld.Instance.Bar["sources"].Button;
        /// <summary>Upright the journal is closed until it is asked for, and it is remembered apart.</summary>
        public bool IsJournalOpen => Portrait.IsOn ? isUprightJournalOpen : isWideJournalOpen;
        public bool IsJournalVisible => journal.gameObject.activeInHierarchy;
        public void ToggleJournal()
        {
            if (Portrait.IsOn)
                isUprightJournalOpen = !isUprightJournalOpen;
            else
                isWideJournalOpen = !isWideJournalOpen;
        }
        /// <summary>How high the journal or its question stands over the bar, for what comes above them.</summary>
        internal float DockHeight => question.gameObject.activeInHierarchy ? question.sizeDelta.y + 4
            : journal.gameObject.activeInHierarchy ? journal.sizeDelta.y + 4 : 0;
        /// <summary>The labels on the card, for the check.</summary>
        public IReadOnlyList<TruthLabel> Labels { get; private set; } = Array.Empty<TruthLabel>();
        public IReadOnlyList<Button> Choices => choices;
        public JournalQuestion Asked => question.gameObject.activeSelf ? asked : null;
        public bool IsTitleVisible => titleCanvas.gameObject.activeSelf;
        public bool IsCardVisible => cardCanvas.gameObject.activeSelf;
        public string Card => cardText.English;
        public string Goal => goalText.English;
        public string Hint => hintBox.gameObject.activeSelf ? hintText.English : "";
        public string Result => questionResult.English;
        public bool IsSkippedVisible => skippedText.transform.parent.gameObject.activeInHierarchy;

        public Button ChaptersButton { get; private set; }
        public DifficultyPicker Levels { get; private set; }

        public event Action Begun, FreePlay, ChaptersAsked;
        public event Action<StoryEvent> Chosen;

        public static StoryScreen Create(Transform parent, StoryScript script, StoryWriter writer)
        {
            var screen = new GameObject("Story screen").AddComponent<StoryScreen>();
            screen.transform.SetParent(parent, false);
            screen.script = script;
            screen.writer = writer;
            screen.BuildTitle();
            screen.BuildCard();
            screen.BuildGoal();
            screen.BuildWork();
            Portrait.Layout(screen, screen.Arrange);
            return screen;
        }

        /// <summary>Portrait: the boxes of the story for a narrow and high screen. Otherwise as they were built.</summary>
        private void Arrange()
        {
            bool up = Portrait.IsOn;
            var features = AIWorld.Instance.Tuning.Features;

            // The title.
            band.sizeDelta = new Vector2(up ? Portrait.Room.x : 700, 0);
            titleBox.anchoredPosition = new Vector2(up ? (Portrait.Room.x - 580) / 2 : 60, -350);
            if (Levels)
            {
                Portrait.Place((RectTransform)Levels.transform, 0, 312, 580, 124);
                Levels.Arrange();
            }
            if (ChaptersButton)
                Portrait.Place((RectTransform)ChaptersButton.transform, 0, 112, Coop.IsOn ? 580 : 286, 76);
            Portrait.Place((RectTransform)FreeButton.transform, features.ChapterMap ? 294 : 0, 112, features.ChapterMap ? 286 : 580, 76);
            Portrait.Place((RectTransform)quitButton.transform, 0, 26, features.TextSize ? 286 : 580, 76);
            if (SizeButton)
                Portrait.Place((RectTransform)SizeButton.transform, 294, 26, 286, 76);

            // The card.
            var number = cardNumber.rectTransform;
            number.sizeDelta = new Vector2(up ? Portrait.PageWidth : 900, 40);
            number.anchoredPosition = new Vector2(0, up ? 450 : 150);
            cardText.Widen(up ? 608 : 1200);
            cardText.Raise(up ? 320 : 240);
            ((RectTransform)cardText.transform).anchoredPosition = new Vector2(0, up ? 260 : 0);
            if (cardLabels)
                DrawLabels();

            // The goal and the hint.
            FitGoal();
            if (up || goalWasUpright)
                PlaceGoal();
            goalWasUpright = up;
            skippedBox.anchoredPosition = new Vector2(up ? 110 : 270, -14);

            // The journal and its question. Update keeps them over the bar.
            journal.sizeDelta = new Vector2(up ? Portrait.PageWidth : 450, 144);
            foreach (var entry in entries)
                entry.Widen(up ? 596 : 424);
            // Upright the letters are larger, so the two headings need more of the width.
            Portrait.Place((RectTransform)question.Find("Header"), 14, 290, 300, 36);
            Portrait.Place(question.Find("Arabic header") as RectTransform, 322, 290, 208, 36);
            Portrait.Place((RectTransform)CloseQuestion.transform, 542, 248, 76, 76);
            for (int i = 0; i < choices.Count; i++)
                Portrait.Place((RectTransform)choices[i].transform, 8, 6 + 80 * (choices.Count - 1 - i), 608, 76);
            Portrait.Place((RectTransform)questionResult.transform, 14, 246, 470, 44);
            Portrait.Place(feather.rectTransform, 488, 268, 42, 42);
            Portrait.Place(question, Portrait.Edge, BottomBar.WideHeight + 4, Portrait.PageWidth, 330);
            if (!up)
            {
                journal.anchoredPosition = new Vector2(14, BottomBar.WideHeight + 8);
                question.anchoredPosition = new Vector2(14, BottomBar.WideHeight + 4);
            }
        }

        public void ShowTitle(bool on) => titleCanvas.gameObject.SetActive(on);

        /// <summary>The team's panels: the day, the meters and the dictionary. They rest while a screen covers the village.</summary>
        public void ShowTeamPanels(bool on)
        {
            wantsTeam = on;
            ApplyTeamPanels();
        }

        /// <summary>Portrait also hides them while the pad is open, and the meters when the dock has no room for them.</summary>
        private void ApplyTeamPanels()
        {
            if (teamPanels.Count == 0)
            {
                teamPanels.AddRange(new[] { "DayTimePanel", "ResourcesPanel" }.Select(GameObject.Find).Where(panel => panel));
                if (FindFirstObjectByType<DictionaryController>(FindObjectsInactive.Include) is { } book && book.IconRect)
                    teamPanels.Add(book.IconRect.gameObject);
            }
            var world = AIWorld.Instance;
            foreach (var panel in teamPanels)
            {
                if (!panel)
                    continue;
                bool on = wantsTeam && !(Portrait.IsOn && world.Bar && world.Pad
                    && (world.Pad.IsOpen || panel.name == "ResourcesPanel" && !world.Bar.ShowsMeters));
                if (panel.activeSelf != on)
                    panel.SetActive(on);
            }
        }

        /// <summary>A card over the whole screen until it is clicked, or until its time is over.</summary>
        public IEnumerator ShowCard(int chapter, StoryText text, float seconds, Func<bool> skip)
        {
            cardNumber.text = chapter > 0 ? $"{script.Text("chapter").English} {chapter}" : "";
            cardText.Show(text);
            seconds += ShowLabels(text.Labels);
            cardClicked = false;
            cardCanvas.gameObject.SetActive(true);
            for (float t = 0; t < seconds && !cardClicked && !skip(); t += Time.unscaledDeltaTime)
            {
                cardFade.alpha = Mathf.Clamp01(Mathf.Min(t / 0.3f, (seconds - t) / 0.3f));
                yield return null;
            }
            cardCanvas.gameObject.SetActive(false);
        }

        /// <summary>
        /// Says under the card what is history and what is made for the game. The first time it also explains the three
        /// words. Returns the seconds that this needs.
        /// </summary>
        private float ShowLabels(IReadOnlyList<TruthLabel> labels)
        {
            Labels = AIWorld.Instance.Tuning.Features.TruthLabels ? labels : Array.Empty<TruthLabel>();
            isExplaining = Labels.Count > 0 && !isExplained;
            isExplained |= isExplaining;
            DrawLabels();
            return isExplaining ? 5 : 0;
        }

        /// <summary>Upright, every label has its words under it, one below the other, and the meanings stand at the bottom.</summary>
        private void DrawLabels()
        {
            if (cardLabels)
                Destroy(cardLabels.gameObject);
            bool up = Portrait.IsOn;
            cardLabels = StoryUI.Middle("Labels", cardClick.parent, 0, 0, up ? Portrait.PageWidth : 1600, up ? 1000 : 900);
            cardClick.anchoredPosition = new Vector2(0, up ? 68 - 92 * Labels.Count : Labels.Count < 2 ? -210 : -270);
            for (int i = 0; i < Labels.Count; i++)
                if (up)
                    TruthTag.Above(cardLabels, 8, 502 - 92 * i, 608, 90, Labels[i].Kind, Labels[i].About);
                else if (Labels[i].About == null)
                    TruthTag.Create(cardLabels, 700, 284, Labels[i].Kind);
                else
                    TruthTag.WithText(cardLabels, 560, 256 - 52 * i, 560, Labels[i].Kind, Labels[i].About);
            if (!isExplaining)
                return;
            var kinds = (Truth[])Enum.GetValues(typeof(Truth));
            for (int i = 0; i < kinds.Length; i++)
            {
                var meaning = script.Text("truth" + kinds[i] + "Means");
                if (up)
                {
                    TruthTag.Above(cardLabels, 8, 8 + 92 * (kinds.Length - 1 - i), 608, 90, kinds[i], meaning);
                    continue;
                }
                var box = UIKit.Box("Meaning", cardLabels, 90 + 480 * i, 20, 460, 60);
                TruthTag.WithText(box, 0, 6, 460, kinds[i], meaning);
            }
        }

        /// <param name="aside">True while the drawing pad covers the left of the screen.</param>
        /// <param name="low">True when the village's day strip needs the room under the goal.</param>
        public void ShowGoal(StoryText goal, StoryText hint, bool aside, bool low)
        {
            goalCanvas.gameObject.SetActive(goal != null);
            if (goal == null)
                return;
            if (goalText.English != goal.English)
                goalText.Show(goal);
            (isAside, isLow) = (aside, low);
            PlaceGoal();
            // Upright the pad leaves no room for the hint.
            hintBox.gameObject.SetActive(hint != null && !(aside && Portrait.IsOn));
            if (hint != null && hintText.English != hint.English)
                hintText.Show(hint);
        }

        private void PlaceGoal()
        {
            bool up = Portrait.IsOn;
            goalBox.anchoredPosition = up ? new Vector2(0, -(isAside ? Portrait.PadGoalTop : Portrait.GoalTop)) : new Vector2(isAside ? 200 : 0, -64);
            hintBox.anchoredPosition = up ? new Vector2(0, -Portrait.HintTop)
                : new Vector2(isAside ? 200 : 0, (isLow ? -180 : -134) - TextSize.UnderGoal);
        }

        /// <summary>How far down from the top the goal and its hint reach, in canvas units, or 0 without a goal.</summary>
        internal float GoalBottom => !goalCanvas.gameObject.activeSelf ? 0
            : hintBox.gameObject.activeSelf ? hintBox.sizeDelta.y - hintBox.anchoredPosition.y
            : goalBox.sizeDelta.y - goalBox.anchoredPosition.y;

        public void ShowSkipped() => skippedUntil = Time.unscaledTime + 4;

        /// <summary>What the player did in quests. The journal shows it between the other lines.</summary>
        internal IReadOnlyList<QuestNote> Notes { get; set; } = Array.Empty<QuestNote>();

        public void ShowJournal(StoryLog log, bool on)
        {
            journal.gameObject.SetActive(on && IsJournalOpen && !question.gameObject.activeSelf);
            if (!journal.gameObject.activeSelf)
                return;
            // Every choice of every day would be too much. What the player recorded is always here.
            var told = log.Events.Select((item, i) => (item, at: (double)i)).Where(line => !line.item.IsSkipped && IsTold(line.item))
                .Select(line => (line.at, text: (Func<StoryText>)(() => writer.Short(line.item))))
                // What was noted after three events comes before the fourth.
                .Concat(Notes.Select(note => (at: note.Events - 0.5, text: (Func<StoryText>)(() => note.Text)))).OrderBy(line => line.at).ToList();
            told = told.Skip(told.Count - EntriesShown).ToList();
            for (int i = 0; i < EntriesShown; i++)
                entries[i].Show(i < told.Count ? told[i].text() : i == 0 && told.Count == 0 ? script.Text("journalEmpty") : null);

            bool IsTold(StoryEvent item) => item.Kind switch
            {
                StoryEventKind.Choice => item.IsConfirmed,
                StoryEventKind.Passed => item.Day == 0,
                StoryEventKind.Joined => !log.Events.Any(old => old.IsConfirmed && old.Who == item.Who && old.Day == item.Day),
                _ => true
            };
        }

        public void ShowWork(bool on) => workCanvas.gameObject.SetActive(on);

        public void Ask(JournalQuestion item)
        {
            asked = item;
            question.gameObject.SetActive(true);
            feather.enabled = false;
            questionResult.Show(null);
            for (int i = 0; i < choices.Count; i++)
            {
                choices[i].interactable = true;
                choices[i].targetGraphic.color = UIKit.Teal;
                choices[i].GetComponentInChildren<TwoLanguages>().Show(writer.Line(item.Choices[i]));
            }
        }

        public void CloseAsk() => question.gameObject.SetActive(false);

        private void Choose(int i)
        {
            if (feather.enabled)
                return;
            bool right = asked.Choices[i] == asked.True;
            questionResult.Show(script.Text(right ? "right" : "wrong"), right ? UIKit.Gold : UIKit.Amber);
            choices[i].targetGraphic.color = right ? UIKit.Gold : UIKit.Red;
            feather.enabled = right;
            foreach (var button in choices)
                button.interactable &= !right && button != choices[i];
            Chosen?.Invoke(asked.Choices[i]);
            if (right)
                StartCoroutine(CloseSoon(asked));
        }

        private IEnumerator CloseSoon(JournalQuestion item)
        {
            yield return new WaitForSeconds(2);
            if (asked == item)
                CloseAsk();
        }

        private void Update()
        {
            skippedText.transform.parent.gameObject.SetActive(Time.unscaledTime < skippedUntil);
            var world = AIWorld.Instance;
            // Free play does not ask for the team's panels again, so they are kept up to date here.
            if (Portrait.IsOn || teamWasUpright)
            {
                teamWasUpright = Portrait.IsOn;
                ApplyTeamPanels();
            }
            if (Portrait.IsOn && world.Bar)
                journal.anchoredPosition = question.anchoredPosition = new Vector2((Portrait.Room.x - Portrait.PageWidth) / 2, world.Bar.Top + 8);
        }

        private void BuildTitle()
        {
            titleCanvas = UIKit.Canvas("Story title", transform, 70, true);
            // Catches every click, so the village behind it stays as it is.
            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Click catcher", titleCanvas.transform)), new Color(0.05f, 0.03f, 0.02f, 0.25f), true);
            band = UIKit.Box("Band", titleCanvas.transform, 0, 0, 700, 0);
            band.anchorMax = Vector2.up;
            band.sizeDelta = new Vector2(700, 0);
            UIKit.Fill(band, Dark, true);
            var box = titleBox = UIKit.Box("Title box", band, 60, -350, 580, 700);
            box.anchorMin = box.anchorMax = new Vector2(0, 0.5f);
            TwoLanguages.Create(UIKit.Box("Title", box, 0, 550, 580, 150), 70, UIKit.Gold, TextAlignmentOptions.Left, 0.54f)
                .Show(script.Text("title"));
            TwoLanguages.Create(UIKit.Box("Subtitle", box, 0, 446, 580, 92), 24, UIKit.Paper, TextAlignmentOptions.TopLeft, 0.62f)
                .Show(script.Text("subtitle"));
            BeginButton = StoryUI.Button("Begin the story", box, 0, 206, 580, 90, script.Text(AIWorld.Instance.Tuning.Features.FullGame ? "beginFull" : "begin"), UIKit.Teal, () => Begun?.Invoke(), 30);
            var features = AIWorld.Instance.Tuning.Features;
            if (features.Difficulty)
                Levels = DifficultyPicker.Create(AIWorld.Instance, UIKit.Box("Levels", box, 0, 312, 580, 112), 21);
            if (features.ChapterMap)
                ChaptersButton = StoryUI.Button("Chapters", box, 0, 118, 286, 74, script.Text("chapters"), UIKit.TeachBlue, () => ChaptersAsked?.Invoke(), 24);
            FreeButton = StoryUI.Button("Free play", box, features.ChapterMap ? 294 : 0, 118, features.ChapterMap ? 286 : 580, 74, script.Text(features.FullGame ? "freeDemo" : "free"),
                UIKit.TeachBlue, () => FreePlay?.Invoke(), 24);
            // Free play stops the story, and the friend would wait for ever.
            if (Coop.IsOn)
            {
                FreeButton.gameObject.SetActive(false);
                if (ChaptersButton)
                    ((RectTransform)ChaptersButton.transform).sizeDelta = new Vector2(580, 74);
            }
            quitButton = StoryUI.Button("Quit", box, 0, 34, features.TextSize ? 286 : 580, 70, script.Text("quit"), UIKit.Ink, () =>
            {
                if (ThothHost.CanLeave)
                    ThothHost.Leave();
                else
                    Application.Quit();
            }, 24);
            if (features.TextSize)
                SizeButton = StoryUI.SizeButton(box, 294, 34, 286, 70, script);
            titleCanvas.gameObject.SetActive(false);
        }

        private void BuildCard()
        {
            cardCanvas = UIKit.Canvas("Story card", transform, 65, true);
            cardFade = cardCanvas.gameObject.AddComponent<CanvasGroup>();
            var back = UIKit.Stretch(UIKit.Rect("Card", cardCanvas.transform));
            var click = back.gameObject.AddComponent<Button>();
            click.targetGraphic = UIKit.Fill(back, Dark, true);
            click.transition = Selectable.Transition.None;
            click.navigation = new Navigation { mode = Navigation.Mode.None };
            click.onClick.AddListener(() => cardClicked = true);
            cardNumber = UIKit.Text(StoryUI.Middle("Number", back, 0, 150, 900, 40), 26, UIKit.Gold, TextAlignmentOptions.Center);
            cardText = TwoLanguages.Create(StoryUI.Middle("Text", back, 0, 0, 1200, 240), 46, UIKit.Paper);
            cardClick = StoryUI.Middle("Click", back, 0, -210, 500, 46);
            TwoLanguages.Create(cardClick, 17, UIKit.Grey).Show(script.Text("click"));
            cardCanvas.gameObject.SetActive(false);
        }

        private void BuildGoal()
        {
            goalCanvas = UIKit.Canvas("Story goal", transform, 35, false);
            goalBox = StoryUI.FromTop("Goal", goalCanvas.transform, 64, 780, 66);
            UIKit.Fill(goalBox, UIKit.Night);
            goalMark = UIKit.Box("Mark", goalBox, 0, 0, 6, 66);
            UIKit.Fill(goalMark, UIKit.Gold);
            goalText = TwoLanguages.Create(UIKit.Box("Text", goalBox, 16, 4, 748, 58), 25, UIKit.Gold);
            hintBox = StoryUI.FromTop("Hint", goalCanvas.transform, 134, 780, 54);
            UIKit.Fill(hintBox, UIKit.Night);
            hintText = TwoLanguages.Create(UIKit.Box("Text", hintBox, 16, 3, 748, 48), 19, UIKit.Paper);
            // Above the cards, because the next one comes at once.
            var skipped = skippedBox = StoryUI.FromTop("Skipped", UIKit.Canvas("Skipped steps", transform, 75, false).transform, 14, 130, 44);
            skipped.anchoredPosition = new Vector2(270, -14);
            UIKit.Fill(skipped, UIKit.Night);
            skippedText = TwoLanguages.Create(UIKit.Box("Text", skipped, 4, 2, 122, 40), 16, UIKit.Amber);
            skippedText.Show(script.Text("skipped"));
            skipped.gameObject.SetActive(false);
            goalCanvas.gameObject.SetActive(false);
            FitGoal();
            TextSize.Changed += FitGoal;
        }

        private void OnDestroy() => TextSize.Changed -= FitGoal;

        private RectTransform goalMark;

        /// <summary>Large letters need a higher line for the goal and for the hint under it.</summary>
        private void FitGoal()
        {
            // Upright the boxes have one height: the letters shrink to fit, and nothing below them moves.
            bool up = Portrait.IsOn;
            float wide = up ? Portrait.PageWidth : 780;
            float goal = up ? Portrait.PadGoalHeight : 66 + TextSize.UnderGoal, hint = up ? 70 : TextSize.IsLarge ? 66 : 54;
            goalBox.sizeDelta = new Vector2(wide, goal);
            goalMark.sizeDelta = new Vector2(6, goal);
            goalText.Widen(wide - 32);
            goalText.Raise(goal - 8);
            hintBox.sizeDelta = new Vector2(wide, hint);
            hintText.Widen(wide - 32);
            hintText.Raise(hint - 6);
        }

        private void BuildWork()
        {
            workCanvas = UIKit.Canvas("Story journal", transform, 32, true);
            // It lets clicks through, because the way to Meryt can lie behind it.
            float above = BottomBar.WideHeight + 8;
            journal = UIKit.Box("Journal", workCanvas.transform, 14, above, 450, 144);
            UIKit.Fill(journal, UIKit.Night);
            Header(journal, 106, script.Text("journal"), 178, 210);
            for (int i = 0; i < EntriesShown; i++)
                entries.Add(TwoLanguages.Create(UIKit.Box("Entry", journal, 14, 56 - 50 * i, 424, 48), 18, UIKit.Paper,
                    TextAlignmentOptions.MidlineLeft));

            // Three lines side by side leave the village free above them, and the meters free beside them.
            question = UIKit.Box("Journal question", workCanvas.transform, 14, BottomBar.WideHeight + 4, 1190, 134);
            UIKit.Fill(question, UIKit.Night, true);
            Header(question, 94, script.Text("question"), 300, 190);
            CloseQuestion = UIKit.Button(UIKit.Box("Close journal", question, 1146, 92, 38, 38), "X", UIKit.Ink);
            CloseQuestion.onClick.AddListener(CloseAsk);
            for (int i = 0; i < JournalQuestion.Lines; i++)
            {
                int index = i;
                choices.Add(StoryUI.Button("Line " + (i + 1), question, 10 + 392 * i, 6, 386, 82, null, UIKit.Teal, () => Choose(index), 20));
            }
            questionResult = TwoLanguages.Create(UIKit.Box("Result", question, 510, 88, 560, 46), 18, UIKit.Gold,
                TextAlignmentOptions.MidlineLeft);
            feather = StoryUI.Sign(question, 1084, 90, 42, UIKit.Gold, StoryUI.Feather, 3);
            question.gameObject.SetActive(false);
            workCanvas.gameObject.SetActive(false);
        }

        private static void Header(RectTransform box, float y, StoryText text, float from, float wide)
        {
            var title = UIKit.Text(UIKit.Box("Header", box, 14, y, from - 20, 36), 21, UIKit.Gold, TextAlignmentOptions.MidlineLeft);
            title.text = text.English;
            title.fontStyle = FontStyles.Bold;
            if (!AIWorld.Instance.ArabicFont)
                return;
            var arabic = UIKit.Text(UIKit.Box("Arabic header", box, from, y, wide, 36), 19, UIKit.Gold, TextAlignmentOptions.MidlineLeft);
            arabic.font = AIWorld.Instance.ArabicFont;
            arabic.text = ArabicText.ToVisual(text.Arabic);
        }
    }
}
