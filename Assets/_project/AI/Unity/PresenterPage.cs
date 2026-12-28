using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// For the person who shows the game. Ctrl + Shift + P opens a page that starts the best moments at once, and it says what
    /// was prepared for them. Ctrl + Shift + H hides everything on the screen for a clean recording. No player presses three
    /// keys by accident.
    /// </summary>
    [DefaultExecutionOrder(300)]
    internal sealed class PresenterPage : MonoBehaviour
    {
        /// <summary>What has to be prepared after the village has loaded again.</summary>
        private static string pending;

        private AIWorld world;
        private IReadOnlyDictionary<string, StoryText> texts;
        private Canvas canvas, noteCanvas;
        private TwoLanguages note;
        private float noteUntil;
        private readonly List<Canvas> hidden = new();

        internal IReadOnlyList<PresenterMoment> Moments { get; private set; }
        internal readonly Dictionary<string, Button> Buttons = new();
        internal Button CloseButton { get; private set; }
        internal Button LearningButton { get; private set; }
        internal Button ResultsButton { get; private set; }
        internal bool IsOpen => canvas && canvas.gameObject.activeSelf;
        /// <summary>True while the presenter wants a clean picture. Pages that cover the village are shown all the same.</summary>
        internal bool HidesScreen { get; private set; }
        /// <summary>The moment that is ready now, or null.</summary>
        internal string Ready { get; private set; }

        public static PresenterPage Create(AIWorld world)
        {
            var page = new GameObject("Presenter").AddComponent<PresenterPage>();
            page.transform.SetParent(world.transform, false);
            page.world = world;
            page.Moments = AIData.LoadPresenter(out page.texts)
                .Where(item => page.IsFinished(item.Id)).ToList();
            return page;
        }

        /// <summary>Only what this game really has.</summary>
        private bool IsFinished(string id) => id switch
        {
            "quarrel" => world.Tuning.Features.SideQuests && world.Tuning.Features.DailyLife,
            "official" => world.Tuning.Features.Official,
            "museum" => world.Tuning.Features.Homecoming,
            _ => true
        };

        private void Start()
        {
            if (pending == null)
                return;
            string id = pending;
            pending = null;
            if (!Coop.IsGuest)
                StartCoroutine(Prepare(id));
        }

        // ---------------------------------------------------------------- The page

        internal void Toggle()
        {
            if (IsOpen)
                canvas.gameObject.SetActive(false);
            // Its moments load the village anew with a prepared story, and only the host's game holds the story.
            else if (Coop.IsGuest)
                Say(new StoryText("Only the friend who opened the game can use this page.", "صاحبك اللي فتح اللعبة بس هو اللي يقدر يستخدم الصفحة دي."));
            else
                Open();
        }

        private void Open()
        {
            if (canvas)
                Destroy(canvas.gameObject);
            Buttons.Clear();
            canvas = UIKit.Canvas("Presenter page", transform, 95, true);
            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Night", canvas.transform)), new Color(0.07f, 0.045f, 0.03f, 1), true);
            var page = StoryUI.Middle("Page", canvas.transform, 0, 0, 1600, 900);
            Portrait.Pannable(page, 0.75f);
            TwoLanguages.Create(UIKit.Box("Title", page, 60, 806, 760, 80), 34, UIKit.Gold, TextAlignmentOptions.MidlineLeft).Show(texts["title"]);
            TwoLanguages.Create(UIKit.Box("About", page, 60, 746, 1300, 54), 20, UIKit.Paper, TextAlignmentOptions.MidlineLeft).Show(texts["about"]);
            CloseButton = UIKit.Button(UIKit.Box("Close", page, 1480, 812, 64, 58), "X", UIKit.Ink);
            Portrait.KeepOnScreen((RectTransform)CloseButton.transform, page);
            CloseButton.onClick.AddListener(() => { world.PlayClick(); canvas.gameObject.SetActive(false); });
            for (int i = 0; i < Moments.Count; i++)
            {
                var moment = Moments[i];
                float y = 660 - 76 * i;
                Buttons[moment.Id] = StoryUI.Button("Moment " + moment.Id, page, 60, y, 400, 68, moment.Name, UIKit.Teal, () => Begin(moment.Id), 23);
                TwoLanguages.Create(UIKit.Box("Prepared", page, 484, y, 1056, 68), 20, UIKit.Paper, TextAlignmentOptions.MidlineLeft).Show(texts["prepared"].With(("what", moment.Prepared)));
            }
            LearningButton = StoryUI.Button("Learning check", page, 60, 104, 400, 68, texts[world.Learning.IsOn ? "learningOn" : "learningOff"], world.Learning.IsOn ? UIKit.TeachBlue : UIKit.Ink, () =>
            {
                LearningScreen.Asked = !world.Learning.IsOn;
                Open();
            }, 21);
            ResultsButton = StoryUI.Button("Results", page, 484, 104, 400, 68, texts["results"], UIKit.TeachBlue, world.Learning.ShowResults, 21);
            TwoLanguages.Create(UIKit.Box("Hide", page, 60, 24, 1480, 60), 20, UIKit.Amber, TextAlignmentOptions.MidlineLeft).Show(texts["hide"]);
        }

        // ---------------------------------------------------------------- The moments

        internal void Begin(string id)
        {
            if (Coop.IsGuest)
                return;
            pending = id;
            // The days of the strike are always the same on Normal.
            world.SetDifficulty(Difficulty.Normal);
            StoryMode.Open(StoryMode.Opening.Story, ChapterOf(id));
        }

        private static Chapter ChapterOf(string id) => id switch
        {
            "firstWord" => Chapter.FirstWord,
            "spreading" or "quarrel" => Chapter.WordTravels,
            "firstStriker" or "fullStrike" => Chapter.WeAreHungry,
            _ => Chapter.Stone
        };

        private IEnumerator Prepare(string id)
        {
            var story = world.Story;
            bool isLate = id is "official" or "museum";
            while (!(isLate ? story.IsWithOfficial || story.Now == Chapter.Stone : story.HasBegun(ChapterOf(id)) && !world.Maps.IsOpen && world.Bar.Now != BottomBar.Mode.Hidden))
                yield return null;
            switch (id)
            {
                case "spreading":
                    story.VisitAmennakht();
                    break;
                case "quarrel":
                    while (!world.Sides.IsReady)
                        yield return null;
                    world.Sides.Begin("quarrel");
                    break;
                case "firstStriker":
                    story.PrepareDays(false);
                    break;
                case "fullStrike":
                    story.PrepareDays(true);
                    break;
                case "museum":
                    while (story.Stone.Page < story.Stone.HomePage)
                    {
                        // The same steps as Ctrl + Right.
                        story.Skip();
                        yield return null;
                    }
                    break;
            }
            Ready = id;
            Say(texts["prepared"].With(("what", Moments.First(item => item.Id == id).Prepared)));
        }

        private void Say(StoryText text)
        {
            if (!noteCanvas)
            {
                noteCanvas = UIKit.Canvas("Presenter note", transform, 94, false);
                var box = StoryUI.Middle("Note", noteCanvas.transform, 0, -330, 900, 70);
                UIKit.Fill(box, new Color(0.05f, 0.03f, 0.02f, 0.92f));
                note = TwoLanguages.Create(UIKit.Box("Text", box, 14, 4, 872, 62), 20, UIKit.Amber);
            }
            note.Show(text);
            noteUntil = Time.unscaledTime + 6;
            noteCanvas.gameObject.SetActive(true);
        }

        // ---------------------------------------------------------------- Every frame

        private void Update()
        {
            if (noteCanvas && noteCanvas.gameObject.activeSelf && Time.unscaledTime > noteUntil)
                noteCanvas.gameObject.SetActive(false);
            if (Keyboard.current is not { } keys || !keys.ctrlKey.isPressed || !keys.shiftKey.isPressed)
                return;
            if (keys.pKey.wasPressedThisFrame)
                Toggle();
            if (keys.hKey.wasPressedThisFrame)
                HidesScreen = !HidesScreen;
        }

        private void LateUpdate()
        {
            if (!HidesScreen || IsOpen || world.Story.CoversGame || world.Learning.IsOpen)
            {
                ShowAgain();
                return;
            }
            // Panels come and go, so it looks in every frame. The names and words above the villagers belong to the game.
            foreach (var item in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (item.isRootCanvas && item.enabled && item.renderMode != RenderMode.WorldSpace)
                {
                    item.enabled = false;
                    hidden.Add(item);
                }
        }

        /// <summary>The page at the end of a chapter calls this, too, before it makes room for its own picture.</summary>
        internal void ShowAgain()
        {
            foreach (var item in hidden.Where(item => item))
                item.enabled = true;
            hidden.Clear();
        }
    }
}
