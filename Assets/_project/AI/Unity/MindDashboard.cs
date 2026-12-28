using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Thoth.AI.Game
{
    /// <summary>
    /// F9: one page with what the models know right now. Thoth, the language, is on the left, and Ma'at, the village, on
    /// the right. A section without values yet is not shown, so nothing on this page is ever made up.
    /// </summary>
    internal sealed class MindDashboard : MonoBehaviour
    {
        private const float Refresh = 0.25f;
        private const int MaxSigns = 7;
        private const int MaxWords = 13;
        private const int MaxPoints = 24;

        private static readonly Color Panel = new(0.27f, 0.19f, 0.14f, 1);
        private static readonly Color Empty = new(0.38f, 0.29f, 0.21f, 1);

        private AIWorld world;
        private Canvas canvas;
        private RectTransform page;
        private TMP_Text heading;
        private float drawAt;
        private IReadOnlyList<IReadOnlyList<Point>> drawing;
        private Recognition match;
        private bool showsLearning;
        private Texture2D learningCurve;
        private readonly List<(string villager, string concept, double belief)> lessons = new();

        internal bool IsOpen => canvas.gameObject.activeSelf;
        /// <summary>The names of the sections on screen, for the Play mode check.</summary>
        internal List<string> Sections { get; } = new();

        public static MindDashboard Create(AIWorld world)
        {
            var dashboard = new GameObject("AI Mind").AddComponent<MindDashboard>();
            dashboard.transform.SetParent(world.transform, false);
            dashboard.world = world;
            dashboard.canvas = UIKit.Canvas("AI Mind dashboard", dashboard.transform, 80, true);
            var background = UIKit.Stretch(UIKit.Rect("Background", dashboard.canvas.transform));
            UIKit.Fill(background, new Color(0.13f, 0.09f, 0.065f, 1), true);
            background.gameObject.AddComponent<Button>().onClick.AddListener(dashboard.Toggle);
            // Always 1600 by 900, in the middle of the screen, whatever its shape.
            dashboard.page = UIKit.Rect("Page", dashboard.canvas.transform);
            dashboard.page.sizeDelta = new Vector2(1600, 900);
            // At its own size: smaller, its letters would be six pixels of a phone.
            Portrait.Pannable(dashboard.page, 1);
            if (world.Tuning.Features.LearnedVillagers)
            {
                dashboard.learningCurve = AIData.LoadLearningCurve();
                // Outside the page, which is drawn again several times a second.
                var middle = UIKit.Rect("Buttons", dashboard.canvas.transform);
                middle.sizeDelta = new Vector2(1600, 900);
                dashboard.LearningButton = UIKit.Button(UIKit.Box("Learning", middle, 620, 848, 360, 42), "RL villagers", UIKit.Teal);
                dashboard.LearningButton.onClick.AddListener(dashboard.SwitchPage);
            }
            // Upright the line that says how to close the page is outside of the picture, and nobody has the key.
            dashboard.CloseButton = UIKit.Button(UIKit.Box("Close", dashboard.canvas.transform, 0, 0, 160, 76), "Close", UIKit.Teal);
            dashboard.CloseButton.onClick.AddListener(dashboard.Toggle);
            Portrait.Layout(dashboard, dashboard.Arrange);
            dashboard.canvas.gameObject.SetActive(false);
            return dashboard;
        }

        /// <summary>Upright the two buttons stand at the bottom, over the page that is dragged.</summary>
        private void Arrange()
        {
            CloseButton.gameObject.SetActive(Portrait.IsOn);
            var close = (RectTransform)CloseButton.transform;
            close.anchoredPosition = new Vector2(Portrait.Room.x - Portrait.Edge - close.sizeDelta.x, Portrait.Edge);
            if (LearningButton)
                // Its parent is 1600 by 900 in the middle of the canvas.
                Portrait.Place((RectTransform)LearningButton.transform, 800 - Portrait.Room.x / 2 + Portrait.Edge, 450 - Portrait.Room.y / 2 + Portrait.Edge, 420, 76);
        }

        /// <summary>The player showed a drawing.</summary>
        internal void Saw(IReadOnlyList<IReadOnlyList<Point>> strokes, Recognition result)
        {
            drawing = GlyphTemplateFile.FitToBox(strokes);
            match = result;
        }

        /// <summary>The player confirmed a meaning.</summary>
        internal void Learned(VillagerMind villager)
        {
            var now = villager.Brain.Now;
            lessons.Add((villager.Brain.Profile.Name, now.Guess,
                now.Beliefs.First(belief => belief.Concept == now.Guess).Probability));
        }

        /// <summary>The friend confirmed a meaning. The villager here has no decision of its own to read it from.</summary>
        internal void Learned(VillagerMind villager, string concept) =>
            lessons.Add((villager.Brain.Profile.Name, concept, SharedLanguage.Belief(villager.Brain, concept)));

        internal void Clear()
        {
            drawing = null;
            match = null;
            lessons.Clear();
        }

        /// <summary>To the page about reinforcement learning, and back.</summary>
        internal Button LearningButton { get; private set; }
        internal bool ShowsLearning => showsLearning;
        /// <summary>Only on a phone held upright.</summary>
        internal Button CloseButton { get; private set; }

        private void SwitchPage()
        {
            showsLearning = !showsLearning;
            drawAt = 0;
        }

        internal void Toggle()
        {
            canvas.gameObject.SetActive(!IsOpen);
            showsLearning = false;
            drawAt = 0;
        }

        private void Update()
        {
            if (!IsOpen || Time.unscaledTime < drawAt)
                return;
            drawAt = Time.unscaledTime + Refresh;
            Draw();
        }

        private VillagerMind Current => world.Pad.Villager ? world.Pad.Villager
            : world.LastTaught ? world.LastTaught
            : world.Minds.FirstOrDefault(mind => mind.Brain.Profile.Id == world.Tuning.Guide.Villager);

        private void Draw()
        {
            GlyphCell.Clear(page);
            Sections.Clear();
            Label(page, 30, 846, 900, 44, 34, "<b>AI Mind</b>   live values", UIKit.Gold);
            Label(page, 1270, 846, 300, 44, 22, "F9 or a click closes this page", UIKit.Grey, TextAlignmentOptions.MidlineRight);
            if (LearningButton)
                LearningButton.GetComponentInChildren<TMP_Text>().text = showsLearning ? "Back to the live values" : "RL villagers: how they learned";
            if (showsLearning)
            {
                DrawLearning();
                return;
            }
            var villager = Current;
            if (villager)
            {
                Label(page, 30, 806, 900, 34, 24, $"THOTH, the language: {villager.Brain.Profile.Name}", UIKit.Paper);
                DrawHelp();
                if (drawing != null)
                    DrawMatch();
                if (villager.Brain.Lexicon.KnownGlyphs.Count > 0)
                    DrawMeanings(villager);
                if (villager.Brain.Places.KnownPlaces.Count > 0)
                    DrawPlaces(villager);
                DrawTeaching();
                if (lessons.Count > 1)
                    DrawCurve();
            }
            if (world.Village.Society is { Day: > 0 } society)
                DrawVillage(society);
            if (Sections.Count == 0)
                Label(page, 30, 420, 1540, 60, 30, "Nothing to show yet. Teach a villager a sign, or let a day pass (F11).",
                    UIKit.Paper, TextAlignmentOptions.Center);
        }

        // ---------------------------------------------------------------- Thoth

        /// <summary>The difficulty, and why the help is as it is. It is a rule that uses the villagers' models of the player.</summary>
        private void DrawHelp()
        {
            if (!world.Tuning.Features.Difficulty)
                return;
            var help = world.Help;
            string reason = help.Difficulty != Difficulty.Adaptive ? "" : help.LastChange > 0 ? $"  (more after {world.Tuning.Difficulty.MistakesForMore} mistakes in a row)"
                : help.LastChange < 0 ? "  (less after right first answers)" : "  (follows your answers)";
            Label(page, 440, 806, 490, 34, 17, $"Difficulty: <b>{help.Difficulty}</b>, help {help.Level} of {PlayerHelp.Most}{reason}", UIKit.Blue, TextAlignmentOptions.MidlineRight);
        }

        /// <summary>The drawing, and the known signs that look most like it.</summary>
        private void DrawMatch()
        {
            var box = Section("Your drawing ($P recognizer)", 30, 590, 420, 210);
            UIKit.Fill(UIKit.Box("Paper", box, 14, 14, 146, 146), UIKit.Paper);
            Sign(box, 24, 24, 126, drawing, UIKit.Ink);
            var best = match.Ranked.Take(3).ToList();
            for (int i = 0; i < best.Count; i++)
            {
                float y = 118 - 50 * i;
                Sign(box, 172, y, 40, world.DisplayDrawing(best[i].GlyphId), UIKit.Paper);
                Bar(box, 222, y + 10, 118, 20, (float)best[i].Score, i == 0 ? UIKit.Gold : UIKit.Grey);
                Label(box, 346, y, 66, 40, 22, best[i].Score.ToString("0.00"), UIKit.Paper);
            }
            Label(box, 172, 0, 240, 22, 15, match.Level == RecognitionLevel.NewGlyph ? "new sign: nothing is similar enough"
                : "similarity to the known signs", UIKit.Grey);
        }

        /// <summary>
        /// What this villager takes every sign for, without a scene that helps. It is the same number that decides whether
        /// they know a word well enough to pass it on.
        /// </summary>
        private void DrawMeanings(VillagerMind villager)
        {
            var lexicon = villager.Brain.Lexicon;
            // The strongest signs come first when there are more than fit.
            var signs = lexicon.KnownGlyphs.OrderByDescending(sign => lexicon.Concepts.Max(concept => lexicon.Weight(sign, concept)))
                .Take(MaxSigns).ToList();
            const float cell = 62;
            // Thirteen columns fit. With twenty words it shows the likeliest ones.
            var words = world.Concepts.Count <= MaxWords ? world.Concepts : world.Concepts.OrderByDescending(concept => signs
                .Select(sign => lexicon.Probability(sign, concept.Id)).DefaultIfEmpty(0).Max()).Take(MaxWords).OrderBy(concept => IndexOf(concept)).ToList();
            float row = 42;
            var box = Section($"What each sign means to {villager.Brain.Profile.Name}:  P(meaning | sign)", 30, 214, 900, 366);
            float top = 290;
            for (int i = 0; i < words.Count; i++)
                Label(box, 72 + i * cell, top, cell - 2, 26, 16, words[i].English, UIKit.Paper, TextAlignmentOptions.Center);
            for (int s = 0; s < signs.Count; s++)
            {
                float y = top - (s + 1) * row;
                Sign(box, 22, y + 2, 36, world.DisplayDrawing(signs[s]), UIKit.Paper);
                var beliefs = villager.Brain.Interpret(signs[s], SceneContext.Empty);
                for (int i = 0; i < words.Count; i++)
                {
                    float value = (float)beliefs.First(belief => belief.Concept == words[i].Id).Probability;
                    var tile = UIKit.Box("Cell", box, 72 + i * cell, y, cell - 3, row - 3);
                    UIKit.Fill(tile, Color.Lerp(Empty, UIKit.Gold, value));
                    Label(tile, 0, 0, cell - 3, row - 3, 17, $"{Mathf.RoundToInt(100 * value)}%",
                        value > 0.45f ? UIKit.Ink : UIKit.Paper, TextAlignmentOptions.Center);
                }
            }
        }

        private int IndexOf(Concept concept) => world.Concepts.TakeWhile(other => other != concept).Count();

        /// <summary>How much likelier the meanings are that were confirmed in each place.</summary>
        private void DrawPlaces(VillagerMind villager)
        {
            var model = villager.Brain.Places;
            bool pretrained = world.Experience.IsPretrained(villager.Brain);
            var box = Section("Learned places" + (pretrained ? "  (pre-trained)" : ""), 460, 590, 470, 210);
            var best = model.KnownPlaces.SelectMany(place => world.Concepts.Where(concept => model.Count(place, concept.Id) > 0)
                    .Select(concept => (place, concept)))
                .OrderByDescending(pair => model.Boost(pair.place, pair.concept.Id)).Take(4).ToList();
            for (int i = 0; i < best.Count; i++)
            {
                var (place, concept) = best[i];
                float y = 126 - 36 * i;
                Label(box, 14, y, 130, 32, 20, world.Places.First(item => item.Id == place).English, UIKit.Paper);
                Label(box, 146, y, 80, 32, 20, concept.English, UIKit.Gold);
                float chance = (float)model.Probability(place, concept.Id);
                Bar(box, 230, y + 7, 130, 18, chance, UIKit.Teal);
                Label(box, 366, y, 100, 32, 20, $"\u00D7{model.Boost(place, concept.Id):0.0}", UIKit.Paper);
            }
        }

        /// <summary>The teaching bandit. It belongs to the villager who taught the player most.</summary>
        private void DrawTeaching()
        {
            static int Tries(VillagerMind mind) => TeachingStrategyBandit.All.Sum(way => mind.Teacher.Strategies.Tries(way));
            var teacher = world.Minds.OrderByDescending(Tries).First();
            if (Tries(teacher) == 0)
                return;
            var box = Section($"How {teacher.Brain.Profile.Name} helps you (UCB1 bandit)", 30, 14, 440, 190);
            for (int i = 0; i < TeachingStrategyBandit.All.Count; i++)
            {
                var way = TeachingStrategyBandit.All[i];
                var ways = teacher.Teacher.Strategies;
                float y = 108 - 32 * i;
                int tries = ways.Tries(way);
                Label(box, 14, y, 110, 28, 19, way.ToString(), UIKit.Paper);
                if (tries > 0)
                    Bar(box, 126, y + 6, 140, 16, (float)ways.SuccessRate(way), UIKit.Blue);
                Label(box, 274, y, 160, 28, 18, tries == 0 ? "not tried yet"
                    : $"{100 * ways.SuccessRate(way):0}%  in {tries} {(tries == 1 ? "try" : "tries")}", UIKit.Paper);
            }
        }

        /// <summary>How sure the villagers were of the right meaning after every lesson of this session.</summary>
        private void DrawCurve()
        {
            var box = Section("Certainty after each confirmed lesson", 480, 14, 450, 190);
            const float left = 56, low = 20, width = 380, height = 112;
            foreach (float mark in new[] { 0, 0.5f, 1 })
            {
                UIKit.Fill(UIKit.Box("Grid", box, left, low + mark * height, width, 1), UIKit.Grey);
                Label(box, 4, low + mark * height - 12, 48, 24, 15, $"{100 * mark:0}%", UIKit.Grey, TextAlignmentOptions.MidlineRight);
            }
            var shown = lessons.Skip(Math.Max(0, lessons.Count - MaxPoints)).ToList();
            var line = shown.Select((lesson, i) => new Point(100.0 * i / (shown.Count - 1), 100 * lesson.belief)).ToList();
            // The renderer keeps the shape of its 100 by 100 box, so the points are placed in a square and stretched.
            var curve = UIKit.Box("Curve", box, left, low, height, height).gameObject.AddComponent<HieroglyphRenderer>();
            curve.color = UIKit.Gold;
            curve.raycastTarget = false;
            curve.Show(new[] { line.Select(point => new Point(point.X * width / height, point.Y)).ToList() }, 5);
        }

        // ---------------------------------------------------------------- Ma'at

        private void DrawVillage(VillageSociety society)
        {
            Label(page, 960, 806, 230, 34, 24, "MA'AT, the village", UIKit.Paper);
            if (world.Story.Trust is { } trust)
                Label(page, 1200, 803, 370, 42, 15, "Trust in you:  " + string.Join("", society.Agents.Select((agent, i) =>
                    $"{(i == 0 ? "" : i == 2 ? ",\n" : ",  ")}{agent.Name} {100 * trust.Trust(agent.Id):0}%")), UIKit.Amber, TextAlignmentOptions.MidlineRight);
            var box = Section($"Day {society.Day + 1}.  Grain rations (wages): "
                + (society.DaysLate == 0 ? "on time" : $"{society.DaysLate} {(society.DaysLate == 1 ? "day" : "days")} late"), 960, 214, 610, 586);
            float y = 440;
            foreach (var agent in society.Agents)
            {
                var row = UIKit.Box(agent.Name, box, 14, y, 582, 96);
                UIKit.Fill(row, Empty);
                var learned = society.Learned?.Of(agent.Id);
                float up = learned == null ? 0 : 8;
                Label(row, 12, 56 + up, 250, 34 - up / 2, 23, $"<b>{agent.Name}</b>", agent.OnStrike ? UIKit.Gold : UIKit.Paper);
                Label(row, 270, 56 + up, 74, 34 - up / 2, 18, "hunger", UIKit.Grey);
                Bar(row, 346, 64 + up, 150, 18, (float)agent.Hunger, UIKit.Red);
                Label(row, 504, 56 + up, 74, 34 - up / 2, 19, $"{100 * agent.Hunger:0}%", UIKit.Paper);
                if (learned != null)
                {
                    bool decides = society.Learned.Decide && learned.Learned != null;
                    Label(row, 12, 42, 560, 24, 18, $"Our villager: {Name(learned.Ours)}"
                        + (decides ? "" : $", {agent.Chosen.Reason}"), decides ? UIKit.Grey : UIKit.Paper);
                    string would = learned.Learned is { } action ? Name(action) : "not seen in training";
                    Label(row, 12, 20, 560, 24, 18, (decides ? "RL villager decides: " : "RL villager would: ") + would
                        + (learned.Differs ? "   <b>(different)</b>" : ""), learned.Differs ? UIKit.Gold : UIKit.Paper);
                }
                else if (agent.Chosen is { } choice)
                    Label(row, 12, 28, 560, 30, 21, $"{Name(choice.Action)}: {choice.Reason}", UIKit.Paper);
                string words = string.Join(", ", new[] { "hungry", "many" }.Where(word => society.Knows(agent, word)));
                Label(row, 12, 4 - up / 4, 560, 26 - up, 16 - up / 4, words.Length == 0 ? "knows no word to pass it on"
                    : $"can pass on: {words}", words.Length == 0 ? UIKit.Grey : UIKit.Amber);
                y -= 104;
            }
            var total = Section("On strike", 960, 14, 610, 190);
            Label(total, 14, 20, 180, 120, 80, $"<b>{society.Joined}</b>/{society.Agents.Count}",
                society.IsStrike ? UIKit.Gold : UIKit.Paper);
            Label(total, 210, 10, 390, 140, 19, "Everybody joins when they need it enough and when\nthis share of the others has joined:\n"
                + string.Join("\n", society.Agents.OrderBy(agent => agent.Profile.Threshold)
                    .Select((agent, i) => (text: $"{agent.Name} {100 * agent.Profile.Threshold:0}%", i)).GroupBy(item => item.i / 3)
                    .Select(line => string.Join("   ", line.Select(item => item.text)))), UIKit.Paper);
        }

        /// <summary>What Tools/VillageTraining measured. The numbers are those of its results.csv.</summary>
        private void DrawLearning()
        {
            Label(page, 30, 794, 1540, 40, 26, "<b>Reinforcement learning:</b> five villagers played 40,000 simulated games to learn when to work, borrow, complain or strike.", UIKit.Paper);
            var numbers = Section("Average hunger in 200 new simulated games (lower is better)", 30, 400, 560, 380);
            float y = 240;
            foreach (var (name, hunger, colour) in new[] { ("Random choices", 0.403f, UIKit.Grey), ("Our own rules", 0.258f, UIKit.Amber), ("Learned", 0.236f, UIKit.Teal) })
            {
                Label(numbers, 16, y + 34, 300, 34, 23, name, UIKit.Paper);
                Bar(numbers, 16, y, 420, 30, hunger / 0.5f, colour);
                Label(numbers, 446, y - 4, 100, 38, 26, $"<b>{hunger:0.000}</b>", UIKit.Paper);
                y -= 104;
            }
            var why = Section("What we did with it", 30, 60, 560, 320);
            var story = UIKit.Text(UIKit.Box("Story", why, 16, 14, 528, 262), 22, UIKit.Paper, TextAlignmentOptions.TopLeft);
            story.textWrappingMode = TextWrappingModes.Normal;
            story.text = "They learned from their own days, trusted neighbours and the village. They stopped sharing food, so our own villagers play the story.\n\n"
                + "In the story, this page only shows what the learned ones would do. In free play, <b>RL villagers</b> lets them decide.\n\n"
                + "All of this is a simulation. That the wages come after three evenings of strike is our own assumption.";
            if (!learningCurve)
                return;
            var curve = Section("The learning curve", 610, 60, 960, 720);
            var picture = UIKit.Rect("Curve", curve).gameObject.AddComponent<RawImage>();
            picture.texture = learningCurve;
            picture.raycastTarget = false;
            picture.rectTransform.anchorMin = picture.rectTransform.anchorMax = picture.rectTransform.pivot = Vector2.zero;
            picture.rectTransform.anchoredPosition = new Vector2(16, 74);
            picture.rectTransform.sizeDelta = new Vector2(928, 928 * 992 / 1760f);
            Label(curve, 16, 14, 928, 52, 17, "The curve was measured during training with another 200 games than the bars on the left, so its numbers differ a little.", UIKit.Grey);
        }

        private static string Name(AgentAction action) => action switch
        {
            AgentAction.ShareFood => "Shares bread",
            AgentAction.Borrow => "Borrows grain",
            AgentAction.Complain => "Complains",
            AgentAction.Strike => "On strike",
            _ => "Works"
        };

        // ---------------------------------------------------------------- Building blocks

        private RectTransform Section(string title, float x, float y, float width, float height)
        {
            Sections.Add(title);
            var box = UIKit.Box(title, page, x, y, width, height);
            UIKit.Fill(box, Panel);
            Label(box, 14, height - 38, width - 28, 32, 20, $"<b>{title}</b>", UIKit.Gold);
            return box;
        }

        private static void Label(Transform parent, float x, float y, float width, float height, float size, string content,
            Color color, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var text = UIKit.Text(UIKit.Box("Label", parent, x, y, width, height), size, color, alignment);
            text.enableAutoSizing = true;
            text.fontSizeMin = Mathf.Min(11, size);
            text.fontSizeMax = size;
            text.text = content;
        }

        private static void Bar(Transform parent, float x, float y, float width, float height, float share, Color color)
        {
            var track = UIKit.Box("Track", parent, x, y, width, height);
            UIKit.Fill(track, new Color(0, 0, 0, 0.5f));
            UIKit.Fill(UIKit.Box("Bar", track, 0, 0, width * Mathf.Clamp01(share), height), color);
        }

        private static void Sign(Transform parent, float x, float y, float size, IReadOnlyList<IReadOnlyList<Point>> strokes, Color color)
        {
            var ink = UIKit.Box("Sign", parent, x, y, size, size).gameObject.AddComponent<HieroglyphRenderer>();
            ink.color = color;
            ink.raycastTarget = false;
            ink.Show(HieroglyphRenderer.Centred(GlyphTemplateFile.FitToBox(strokes)), Mathf.Max(2, 0.06f * size));
        }
    }
}
