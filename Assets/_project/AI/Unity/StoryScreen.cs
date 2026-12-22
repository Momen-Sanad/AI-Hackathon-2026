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
        private bool cardClicked, isExplained;
        private RectTransform cardLabels, cardClick;
        private float skippedUntil;

        public Button BeginButton { get; private set; }
        public Button FreeButton { get; private set; }
        public Button DayButton { get; private set; }
        public Button CloseQuestion { get; private set; }
        /// <summary>Opens the source cards. Null when the labels are switched off.</summary>
        public Button SourcesButton { get; private set; }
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

        public event Action Begun, FreePlay, DayAsked, SourcesAsked;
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
            return screen;
        }

        public void ShowTitle(bool on) => titleCanvas.gameObject.SetActive(on);

        /// <summary>The team's panels: the day, the meters and the dictionary. They rest while a screen covers the village.</summary>
        public void ShowTeamPanels(bool on)
        {
            if (teamPanels.Count == 0)
            {
                teamPanels.AddRange(new[] { "DayTimePanel", "ResourcesPanel" }.Select(GameObject.Find).Where(panel => panel));
                if (FindFirstObjectByType<DictionaryController>(FindObjectsInactive.Include) is { } book && book.IconRect)
                    teamPanels.Add(book.IconRect.gameObject);
            }
            foreach (var panel in teamPanels)
                if (panel && panel.activeSelf != on)
                    panel.SetActive(on);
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
            if (cardLabels)
                Destroy(cardLabels.gameObject);
            Labels = AIWorld.Instance.Tuning.Features.TruthLabels ? labels : Array.Empty<TruthLabel>();
            cardLabels = StoryUI.Middle("Labels", cardClick.parent, 0, 0, 1600, 900);
            cardClick.anchoredPosition = new Vector2(0, Labels.Count < 2 ? -210 : -270);
            for (int i = 0; i < Labels.Count; i++)
                if (Labels[i].About == null)
                    TruthTag.Create(cardLabels, 700, 284, Labels[i].Kind);
                else
                    TruthTag.WithText(cardLabels, 560, 256 - 52 * i, 560, Labels[i].Kind, Labels[i].About);
            if (Labels.Count == 0 || isExplained)
                return 0;
            isExplained = true;
            var kinds = (Truth[])Enum.GetValues(typeof(Truth));
            for (int i = 0; i < kinds.Length; i++)
            {
                var box = UIKit.Box("Meaning", cardLabels, 90 + 480 * i, 20, 460, 60);
                TruthTag.WithText(box, 0, 6, 460, kinds[i], script.Text("truth" + kinds[i] + "Means"));
            }
            return 5;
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
            goalBox.anchoredPosition = new Vector2(aside ? 200 : 0, -64);
            hintBox.anchoredPosition = new Vector2(aside ? 200 : 0, low ? -180 : -134);
            hintBox.gameObject.SetActive(hint != null);
            if (hint != null && hintText.English != hint.English)
                hintText.Show(hint);
        }

        public void ShowSkipped() => skippedUntil = Time.unscaledTime + 4;

        public void ShowJournal(StoryLog log, bool on)
        {
            journal.gameObject.SetActive(on && !question.gameObject.activeSelf);
            if (!journal.gameObject.activeSelf)
                return;
            // Every choice of every day would be too much. What the player recorded is always here.
            var told = log.Events.Where(item => !item.IsSkipped && item.Kind switch
            {
                StoryEventKind.Choice => item.IsConfirmed,
                StoryEventKind.Passed => item.Day == 0,
                StoryEventKind.Joined => !log.Events.Any(old => old.IsConfirmed && old.Who == item.Who && old.Day == item.Day),
                _ => true
            }).Reverse().Take(EntriesShown).Reverse().ToList();
            for (int i = 0; i < EntriesShown; i++)
                entries[i].Show(i < told.Count ? writer.Short(told[i]) : i == 0 && told.Count == 0 ? script.Text("journalEmpty") : null);
        }

        private TwoLanguages sourcesText;
        private int openedSources;

        /// <summary>The button turns gold when a new card has opened.</summary>
        public void ShowSources(int opened, int all, bool isSeen)
        {
            if (!SourcesButton)
                return;
            if (opened != openedSources)
                sourcesText.Show(new StoryText($"{script.Text("sources").English} {opened}/{all}", script.Text("sources").Arabic));
            openedSources = opened;
            SourcesButton.targetGraphic.color = isSeen ? UIKit.Teal : UIKit.Gold;
        }

        public void ShowWork(bool on) => workCanvas.gameObject.SetActive(on);
        public void ShowDayButton(bool on, bool ready)
        {
            DayButton.gameObject.SetActive(on);
            DayButton.interactable = ready;
        }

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

        private void Update() => skippedText.transform.parent.gameObject.SetActive(Time.unscaledTime < skippedUntil);

        private void BuildTitle()
        {
            titleCanvas = UIKit.Canvas("Story title", transform, 70, true);
            // Catches every click, so the village behind it stays as it is.
            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Click catcher", titleCanvas.transform)), new Color(0.05f, 0.03f, 0.02f, 0.25f), true);
            var band = UIKit.Box("Band", titleCanvas.transform, 0, 0, 700, 0);
            band.anchorMax = Vector2.up;
            band.sizeDelta = new Vector2(700, 0);
            UIKit.Fill(band, Dark, true);
            var box = UIKit.Box("Title box", band, 60, -330, 580, 660);
            box.anchorMin = box.anchorMax = new Vector2(0, 0.5f);
            TwoLanguages.Create(UIKit.Box("Title", box, 0, 500, 580, 160), 70, UIKit.Gold, TextAlignmentOptions.Left, 0.54f)
                .Show(script.Text("title"));
            TwoLanguages.Create(UIKit.Box("Subtitle", box, 0, 380, 580, 96), 24, UIKit.Paper, TextAlignmentOptions.TopLeft, 0.62f)
                .Show(script.Text("subtitle"));
            BeginButton = StoryUI.Button("Begin the story", box, 0, 250, 420, 84, script.Text("begin"), UIKit.Teal, () => Begun?.Invoke(), 30);
            FreeButton = StoryUI.Button("Free play", box, 0, 150, 420, 72, script.Text("free"), UIKit.TeachBlue, () => FreePlay?.Invoke(), 24);
            StoryUI.Button("Quit", box, 0, 62, 420, 72, script.Text("quit"), UIKit.Ink, Application.Quit, 24);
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
            UIKit.Fill(UIKit.Box("Mark", goalBox, 0, 0, 6, 66), UIKit.Gold);
            goalText = TwoLanguages.Create(UIKit.Box("Text", goalBox, 16, 4, 748, 58), 25, UIKit.Gold);
            hintBox = StoryUI.FromTop("Hint", goalCanvas.transform, 134, 780, 54);
            UIKit.Fill(hintBox, UIKit.Night);
            hintText = TwoLanguages.Create(UIKit.Box("Text", hintBox, 16, 3, 748, 48), 19, UIKit.Paper);
            // Above the cards, because the next one comes at once.
            var skipped = StoryUI.FromTop("Skipped", UIKit.Canvas("Skipped steps", transform, 75, false).transform, 14, 130, 44);
            skipped.anchoredPosition = new Vector2(270, -14);
            UIKit.Fill(skipped, UIKit.Night);
            skippedText = TwoLanguages.Create(UIKit.Box("Text", skipped, 4, 2, 122, 40), 16, UIKit.Amber);
            skippedText.Show(script.Text("skipped"));
            skipped.gameObject.SetActive(false);
            goalCanvas.gameObject.SetActive(false);
        }

        private void BuildWork()
        {
            workCanvas = UIKit.Canvas("Story journal", transform, 32, true);
            // It lets clicks through, because the way to Meryt can lie behind it.
            journal = UIKit.Box("Journal", workCanvas.transform, 14, 14, 450, 144);
            UIKit.Fill(journal, UIKit.Night);
            bool hasSources = AIWorld.Instance.Tuning.Features.TruthLabels;
            Header(journal, 106, script.Text("journal"), hasSources ? 132 : 0);
            if (hasSources)
            {
                SourcesButton = StoryUI.Button("Sources", journal, 312, 100, 130, 40, script.Text("sources"), UIKit.Teal, () => SourcesAsked?.Invoke(), 18);
                sourcesText = SourcesButton.GetComponentInChildren<TwoLanguages>();
            }
            for (int i = 0; i < EntriesShown; i++)
                entries.Add(TwoLanguages.Create(UIKit.Box("Entry", journal, 14, 56 - 50 * i, 424, 48), 18, UIKit.Paper,
                    TextAlignmentOptions.MidlineLeft));

            DayButton = StoryUI.Button("Let a day pass", workCanvas.transform, 0, 22, 340, 74, script.Text("day"), UIKit.Teal,
                () => DayAsked?.Invoke(), 25);
            var place = (RectTransform)DayButton.transform;
            place.anchorMin = place.anchorMax = new Vector2(0.5f, 0);
            place.pivot = new Vector2(0.5f, 0);
            place.anchoredPosition = new Vector2(20, 22);
            DayButton.gameObject.SetActive(false);

            question = UIKit.Box("Journal question", workCanvas.transform, 14, 14, 540, 398);
            UIKit.Fill(question, UIKit.Night, true);
            Header(question, 352, script.Text("question"));
            CloseQuestion = UIKit.Button(UIKit.Box("Close journal", question, 498, 354, 36, 36), "X", UIKit.Ink);
            CloseQuestion.onClick.AddListener(CloseAsk);
            for (int i = 0; i < JournalQuestion.Lines; i++)
            {
                int index = i;
                choices.Add(StoryUI.Button("Line " + (i + 1), question, 14, 268 - 82 * i, 512, 74, null, UIKit.Teal, () => Choose(index), 20));
            }
            questionResult = TwoLanguages.Create(UIKit.Box("Result", question, 14, 10, 440, 84), 18, UIKit.Gold,
                TextAlignmentOptions.MidlineLeft);
            feather = StoryUI.Sign(question, 460, 14, 72, UIKit.Gold, StoryUI.Feather, 4);
            question.gameObject.SetActive(false);
            workCanvas.gameObject.SetActive(false);
        }

        private static void Header(RectTransform box, float y, StoryText text, float room = 50)
        {
            var title = UIKit.Text(UIKit.Box("Header", box, 14, y, 260, 36), 21, UIKit.Gold, TextAlignmentOptions.MidlineLeft);
            title.text = text.English;
            title.fontStyle = FontStyles.Bold;
            if (!AIWorld.Instance.ArabicFont)
                return;
            var arabic = UIKit.Text(UIKit.Box("Arabic header", box, room > 50 ? 190 : 274, y, box.sizeDelta.x - (room > 50 ? 190 : 274) - Mathf.Max(50, room) - (room > 50 ? 16 : 0), 36), 19, UIKit.Gold, TextAlignmentOptions.MidlineRight);
            arabic.font = AIWorld.Instance.ArabicFont;
            arabic.text = ArabicText.ToVisual(text.Arabic);
        }
    }
}
