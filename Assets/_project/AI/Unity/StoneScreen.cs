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
    /// The ending: the player's own stone, the way back to the museum, the real record, the real stone, and the last line.
    /// </summary>
    internal sealed class StoneScreen : MonoBehaviour
    {
        private const float StoneWidth = 1000, StoneHeight = 840;
        internal const int MaxWords = 8;
        private static readonly Color Carved = new(0.24f, 0.15f, 0.09f);
        private static readonly Color OwnInk = new(0.10f, 0.24f, 0.42f);

        private AIWorld world;
        private StoryScript script;
        private StoryWriter writer;
        private Canvas canvas;
        private Transform page;
        private Texture2D stone;
        private readonly List<CanvasGroup> parts = new();
        // The lines of the record with the height that each has upright.
        private readonly List<(RectTransform, float, float)> carved = new();
        private Coroutine carving;
        private bool next;
        private ScribeDesk scribe;

        /// <summary>1 for the player's stone, <see cref="LastPage"/> for the last page, 0 while it is closed.</summary>
        public int Page { get; private set; }
        /// <summary>One less without the History Mirror.</summary>
        public int LastPage { get; private set; } = 5;
        public bool IsCarved { get; private set; }
        /// <summary>What the History Mirror showed.</summary>
        public IReadOnlyList<MirrorRow> Mirror { get; private set; } = Array.Empty<MirrorRow>();
        /// <summary>The first of the two pages in the museum, or 0. They come right after the player's stone.</summary>
        public int HomePage => world.Tuning.Features.Homecoming ? 2 : 0;
        private bool IsAtHome => HomePage > 0 && (Page == HomePage || Page == HomePage + 1);
        /// <summary>The end of the intro film, played in the hall that the film shows. Null outside the museum.</summary>
        internal MuseumFilm Film { get; private set; }
        private int AfterHome => HomePage > 0 ? HomePage + 2 : 2;
        /// <summary>The page with the mirror, or 0.</summary>
        public int MirrorPage => !world.Tuning.Features.HistoryMirror ? 0 : ScribePage > 0 ? AfterHome + 1 : AfterHome;
        /// <summary>The page where Ma'at checks the scribe, or 0. There is none when a part of the strike was skipped.</summary>
        public int ScribePage => scribe is { HasRecord: true } ? AfterHome : 0;
        /// <summary>What the scribe's page showed.</summary>
        public ScribeRecord Written { get; private set; }
        /// <summary>The page about the whole journey, or 0.</summary>
        public int JourneyPage => world.Tuning.Features.ChapterEndings ? LastPage - 1 : 0;
        public Button SourcesButton { get; private set; }
        /// <summary>The lines on the player's stone.</summary>
        public IReadOnlyList<StoryEvent> Record { get; private set; } = Array.Empty<StoryEvent>();
        public IReadOnlyList<string> Words { get; private set; } = Array.Empty<string>();
        /// <summary>How many of the player's own signs are carved.</summary>
        public int OwnSigns { get; private set; }
        /// <summary>The words whose real hieroglyph is carved.</summary>
        public IReadOnlyList<string> RealSigns { get; private set; } = Array.Empty<string>();
        public Button NextButton { get; private set; }
        public Button AgainButton { get; private set; }
        /// <summary>Null without the feature.</summary>
        public Button StayButton { get; private set; }

        public event Action Again, SourcesAsked;

        public static StoneScreen Create(AIWorld world, Transform parent, StoryScript script, StoryWriter writer)
        {
            var screen = new GameObject("Stone screen").AddComponent<StoneScreen>();
            screen.transform.SetParent(parent, false);
            screen.world = world;
            screen.script = script;
            screen.writer = writer;
            screen.canvas = UIKit.Canvas("Stone", screen.transform, 72, true);
            UIKit.Fill(UIKit.Stretch(UIKit.Rect("Night", screen.canvas.transform)), new Color(0.07f, 0.045f, 0.03f), true);
            screen.canvas.gameObject.SetActive(false);
            return screen;
        }

        /// <param name="ending">The player's answer to the official, or null.</param>
        /// <param name="desk">The scribe, or null.</param>
        public IEnumerator Play(StoryLog log, Answer? ending, ScribeDesk desk = null)
        {
            scribe = desk;
            canvas.gameObject.SetActive(true);
            var pages = new List<Action> { () => Carve(log, ending), RealRecord, RealStone, LastLine };
            if (MirrorPage > 0)
                pages.Insert(1, () => Reflect(log));
            if (ScribePage > 0)
                pages.Insert(1, ShowScribe);
            if (world.Tuning.Features.ChapterEndings)
                pages.Insert(pages.Count - 1, () => Journey(log, ending));
            if (HomePage > 0)
                pages.InsertRange(1, new Action[] { () => ReturnHome(ending), () => FindStone(ending) });
            LastPage = pages.Count;
            foreach (var show in pages)
            {
                if (Page == LastPage - 1)
                    yield return world.Learning.AskAfter(log);
                Turn();
                // The real record is the same after every ending, and so is its music.
                if (Page > 1)
                    world.Sound.Instead = null;
                show();
                IsCarved = false;
                next = false;
                carving = StartCoroutine(IsAtHome && Film ? ShowFilm() : Reveal());
                while (!next)
                {
                    if (IsAtHome && Film)
                        ShowCaptions();
                    yield return null;
                }
                if (Film && Page == HomePage + 1)
                    Destroy(Film.gameObject);
            }
            canvas.gameObject.SetActive(false);
        }

        /// <summary>The first click finishes the carving, the second one turns the page.</summary>
        public void Continue()
        {
            if (!IsCarved)
            {
                StopCoroutine(carving);
                if (IsAtHome && Film)
                    Film.Finish();
                foreach (var part in parts)
                    part.alpha = 1;
                IsCarved = true;
            }
            else if (Page < LastPage)
                next = true;
        }

        private void Turn()
        {
            if (page)
                Destroy(page.gameObject);
            parts.Clear();
            Page++;
            var box = StoryUI.Middle("Page", canvas.transform, 0, 0, 1600, 900);
            page = box;
            PortraitBoxes.Page(box);
            NextButton = Page == LastPage ? null : StoryUI.Button("Continue", box, 1340, 40, 220, 70, script.Text("next"), UIKit.Teal, Continue, 23).At(392, 8, 224, 76);
        }

        private IEnumerator Reveal()
        {
            foreach (var part in parts)
                part.alpha = 0;
            bool isHome = IsAtHome;
            bool isHeard = world.Sound.Cue(isHome ? "hieroglyph_revealed" : "stone_carving") || isHome;
            foreach (var part in parts)
            {
                if (!isHeard)
                    world.PlayInscriptionSound();
                for (float t = 0; t < 1; t += Time.unscaledDeltaTime / (isHome ? 1.1f : world.Story.Rising ? 0.7f : 0.45f))
                {
                    part.alpha = t;
                    yield return null;
                }
                part.alpha = 1;
            }
            IsCarved = true;
        }

        private RectTransform Part(string name, float x, float y, float width, float height)
        {
            var box = UIKit.Box(name, page, x, y, width, height);
            parts.Add(box.gameObject.AddComponent<CanvasGroup>());
            return box;
        }

        /// <summary>This game on the left and the real strike on the right.</summary>
        private void Reflect(StoryLog log)
        {
            TwoLanguages.Create(UIKit.Box("Title", page, 500, 800, 600, 86), 38, UIKit.Gold).At(8, 876, 608, 80).Show(script.Text("mirrorTitle"));
            // Without the labels the two halves have the whole page.
            bool labels = world.Tuning.Features.TruthLabels;
            float real = labels ? 800 : 860;
            float wide = labels ? 540 : 680;
            TwoLanguages.Create(UIKit.Box("Yours", page, 60, 716, labels ? 640 : 680, 76), 28, UIKit.Amber).At(8, 798, 300, 72).Show(script.Text("mirrorYours"));
            TwoLanguages.Create(UIKit.Box("Real", page, real, 716, wide, 76), 28, UIKit.Amber).At(316, 798, 300, 72).Show(script.Text("mirrorReal"));
            var glass = UIKit.Box("Glass", page, labels ? 749 : 799, 140, 3, 640);
            UIKit.Fill(glass, UIKit.Gold);
            glass.At(311, 104, 3, 686);
            Mirror = MirrorRow.All(script, log);
            for (int i = 0; i < Mirror.Count; i++)
            {
                var row = Mirror[i];
                // This row is only there to say that its words are imagined.
                if (!labels && row.Real == null)
                    continue;
                // Upright, the two halves are narrow columns, and the label stands under them.
                var box = Part("Row", 60, 596 - 118 * i, 1500, 104).At(8, 656 - 138 * i, 608, 134);
                TwoLanguages.Create(UIKit.Box("Yours", box, 0, 6, labels ? 640 : 680, 92), 26, row.IsSkipped ? UIKit.Grey : UIKit.Paper).At(0, 36, 300, 98).Show(row.Yours);
                if (row.Real != null)
                    TwoLanguages.Create(UIKit.Box("Real", box, real - 60, 6, wide, 92), 26, UIKit.Paper).At(308, 36, 300, 98).Show(row.Real);
                if (TruthTag.Create(box, row.Real == null ? 910 : 1290, 36, row.Truth) is { } tag)
                    tag.Move(204, 2);
            }
        }

        private void Carve(StoryLog log, Answer? ending)
        {
            if (!stone)
                stone = StoryUI.Stone(1000, 840);
            const float left = 300;
            var slab = UIKit.Box("Stone", page, left, 30, StoneWidth, StoneHeight).gameObject.AddComponent<RawImage>();
            slab.texture = stone;
            slab.raycastTarget = false;
            // Upright the slab is taller, and what is said beside it stands under it.
            slab.rectTransform.At(0, 358, 624, 598);
            Label(260, "record", Truth.Imagined, 0, 268);
            TwoLanguages.Create(UIKit.Box("Carving", page, 1320, 560, 250, 170), 22, UIKit.Paper).At(8, 180, 300, 84).Show(script.Text("carving"));
            var feather = StoryUI.Sign(page, 1385, 740, 120, UIKit.Gold, StoryUI.Feather, 5);
            Portrait.Layout(feather, () => feather.gameObject.SetActive(!Portrait.IsOn));

            if (world.Story.Quests)
            {
                string number = world.Story.Quests.Book.Pieces.ToString();
                TwoLanguages.Create(UIKit.Box("Memory pieces", page, 20, 380, 260, 80), 21, UIKit.Amber).At(8, 92, 300, 84).Show(script.Text("questPieces").With(("n", new StoryText(number, number))));
            }
            Words = StoryWriter.StoneWords(log, ending).Take(MaxWords).ToList();
            OwnSigns = 0;
            int first = page.childCount;
            if (world.Tuning.Features.RealSigns)
                CarveLearned(StoryWriter.ReadWords(log), left);
            else
                CarveBoth(left);
            // The signs are carved on the upper part of the slab, smaller. What is beside the slab has its own place.
            const float shrink = 0.624f;
            foreach (var item in page.Cast<Transform>().Skip(first).Cast<RectTransform>().ToList())
                // By name, because what is beside the slab may stand at its upright place already.
                if (item.name != "Label" && item.name != "Not learned yet" && !item.name.StartsWith("Truth "))
                    item.Move((item.anchoredPosition.x - left) * shrink, 940 - (870 - item.anchoredPosition.y) * shrink, shrink);

            // Silence is one line, and nothing else.
            Record = ending == Answer.Silence ? Array.Empty<StoryEvent>() : writer.Record(log, ending);
            // The answer to the official is the last line, so the others move together a little.
            float room = ending == null ? 72 : 63;
            carved.Clear();
            for (int i = 0; i < Record.Count; i++)
                Line(i, room, ending == Answer.Truth ? writer.Nameless(Record[i]) : writer.Entry(Record[i]));
            if (Record.Count == 0 && ending != Answer.Silence)
                Line(0, room, script.Text("emptyRecord"));
            if (ending != null)
                Line(ending == Answer.Silence ? 0 : Mathf.Max(1, Record.Count), room, script.Text("stoneEnding" + ending));
            // Upright, a long sentence takes two lines. When the slab is full, its lines scroll.
            PortraitBoxes.Stack(page, new Rect(0, 362, 624, 344), carved.ToList(), 2);
            if (log.HasSkipped)
                TwoLanguages.Create(UIKit.Box("Skipped steps", page, 20, 60, 260, 100), 17, UIKit.Amber).At(8, 4, 376, 84).Show(script.Text("skippedNote"));
        }

        /// <summary>One sign for each word: the real hieroglyph once the player has read it, and until then their own sign.</summary>
        private void CarveLearned(IReadOnlyCollection<string> read, float left)
        {
            RealSigns = Words.Where(read.Contains).ToList();
            // The gods from the top of the stone in the museum. It is the same stone.
            StoryUI.Relief(page, left + StoneWidth / 2 - 220, 696, 440, 159, new Rect(0.022f, 0.026f, 0.956f, 0.5f), Carved);
            float step = Mathf.Min(230, 860f / Mathf.Max(1, Words.Count));
            float first = left + StoneWidth / 2 - step * (Words.Count - 1) / 2;
            float size = Mathf.Min(112, step - 16);
            for (int i = 0; i < Words.Count; i++)
            {
                var concept = world.Concept(Words[i]);
                var column = Part("Sign " + concept.Id, first + i * step - 100, 510, 200, 250);
                if (RealSigns.Contains(concept.Id))
                    StoryUI.Sign(column, 100 - size / 2, 118 - size / 2, size, Carved, concept.Hieroglyph, 7);
                else if (world.OwnSignFor(concept.Id) is { } own)
                {
                    StoryUI.Sign(column, 100 - size / 2, 118 - size / 2, size, OwnInk, GlyphTemplateFile.FitToBox(own), 7);
                    OwnSigns++;
                }
                TwoLanguages.Create(UIKit.Box("Word", column, 30, 4, 140, 52), 22, Carved).Show(new StoryText(concept.English, concept.Arabic));
            }
            UIKit.Fill(UIKit.Box("Line", page, left + 60, 498, StoneWidth - 120, 3), new Color(0.40f, 0.29f, 0.19f, 0.7f));
            if (RealSigns.Count > 0)
                Label(690, "hieroglyphsRead", Truth.Attested, 308, 268);
            if (OwnSigns == 0)
                return;
            Label(545, "ownSigns", Truth.Imagined, 308, 180);
            TwoLanguages.Create(UIKit.Box("Not learned yet", page, 1320, 410, 250, 130), 19, UIKit.Amber).At(316, 92, 300, 84).Show(script.Text("notLearnedYet"));
        }

        /// <summary>The real hieroglyph of every word, and the player's own sign under it.</summary>
        private void CarveBoth(float left)
        {
            Label(690, "hieroglyphs", Truth.Attested, 308, 268);
            Label(545, "ownSigns", Truth.Imagined, 308, 180);
            RealSigns = Words;
            float step = Mathf.Min(170, 860f / Mathf.Max(1, Words.Count));
            float first = left + StoneWidth / 2 - step * (Words.Count - 1) / 2;
            for (int i = 0; i < Words.Count; i++)
            {
                var concept = world.Concept(Words[i]);
                var real = Part("Hieroglyph " + concept.Id, first + i * step - 50, 672, 100, 100);
                StoryUI.Sign(real, 4, 4, 92, Carved, concept.Hieroglyph, 5);
            }
            for (int i = 0; i < Words.Count; i++)
            {
                var concept = world.Concept(Words[i]);
                var column = Part("Own sign " + concept.Id, first + i * step - 70, 510, 140, 134);
                // Only a sign the player really drew in this game. A word they only read has none.
                if (world.OwnSignFor(concept.Id) is { } own)
                {
                    StoryUI.Sign(column, 28, 50, 84, OwnInk, GlyphTemplateFile.FitToBox(own), 5);
                    OwnSigns++;
                }
                TwoLanguages.Create(UIKit.Box("Word", column, 0, 0, 140, 46), 19, Carved)
                    .Show(new StoryText(concept.English, concept.Arabic));
            }
            foreach (float y in new[] { 658f, 498f })
                UIKit.Fill(UIKit.Box("Line", page, left + 60, y, StoneWidth - 120, 3), new Color(0.40f, 0.29f, 0.19f, 0.7f));
        }

        /// <summary>English on the left half of the stone and Arabic on the right. Upright, Arabic is under English.</summary>
        private void Line(int at, float room, StoryText text)
        {
            var box = Part("Record", 350, 422 - at * room, 900, room);
            // The upright letters are 22, so 50 of them fill a line. What does not fit on the slab scrolls.
            float tall = text.English.Length > 50 ? 94 : 56;
            carved.Add((box, 560, tall));
            var english = UIKit.Text(UIKit.Box("English", box, 0, 2, 440, room - 6), 21, Carved, TextAlignmentOptions.MidlineLeft);
            english.textWrappingMode = TextWrappingModes.Normal;
            english.text = text.English;
            var wide = new List<GameObject> { english.gameObject };
            if (!world.ArabicFont)
            {
                PortraitBoxes.Wrapped(box, 560, tall, 22, Carved, text, wide);
                return;
            }
            var arabic = UIKit.Text(UIKit.Box("Arabic", box, 450, 2, 450, room - 6), 19, Carved, TextAlignmentOptions.MidlineRight);
            arabic.font = world.ArabicFont;
            arabic.text = string.Join("\n", ArabicText.ToVisualLines(text.Arabic, 450, line => arabic.GetPreferredValues(line).x));
            wide.Add(arabic.gameObject);
            PortraitBoxes.Wrapped(box, 560, tall, 22, Carved, text, wide);
        }

        /// <param name="column">Upright: the left edge of its cell under the stone.</param>
        /// <param name="row">Upright: the lower edge of its cell.</param>
        private void Label(float y, string key, Truth truth, float column, float row)
        {
            TwoLanguages.Create(UIKit.Box("Label", page, 20, y, 260, 80), 21, UIKit.Gold).At(column + 8, row + 30, 300, 54).Show(script.Text(key));
            if (TruthTag.Create(page, 50, y - 36, truth) is { } tag)
                tag.Move(column + 58, row);
        }

        /// <param name="upright">Its height on a phone.</param>
        private void Tag(string key, float y, float upright)
        {
            foreach (var label in script.Text(key).Labels)
            {
                var box = Part("Tag", 700, y, 200, 32);
                box.Move(212, upright);
                TruthTag.Create(box, 0, 0, label.Kind);
            }
        }

        /// <summary>The hand on the stone, the dark, and the hall of the museum. The pictures come from the film of the beginning.</summary>
        private void ReturnHome(Answer? ending)
        {
            captions.Clear();
            Film = MuseumFilm.Create(world, transform, MuseumSigns().Select(sign => sign.strokes).ToList(), ending, () => world.Sound.Cue("hieroglyph_revealed"));
            if (Film)
            {
                Screen();
                Film.Play(MuseumFilm.Part.Return);
                Caption("filmTouch", 0.5f, 2.6f);
                Caption("filmShine", 2.8f, 4.8f);
                Caption("filmDark", 5.0f, 7.4f);
                Caption("filmHall", 8.2f, 11.6f);
                Caption("filmWatch", 11.9f);
                return;
            }
            Still("Touch", "museum_touch");
            var night = Part("Dark", 0, 0, 1600, 900);
            UIKit.Fill(night, new Color(0.02f, 0.014f, 0.01f));
            night.At(0, 450, 624, 259);
            TwoLanguages.Create(Part("Leaving", 200, 390, 1200, 130), 36, UIKit.Paper).At(8, 510, 608, 130).Show(script.Text("homeDark"));
            Still("Hall", "museum_hall");
            TwoLanguages.Create(Part("Arriving", 200, 66, 1200, 154), 32, UIKit.Paper).At(8, 250, 608, 180).Show(script.Text("homeHall"));
        }

        /// <summary>The same stone as in the beginning, and now it tells the player's story, with whatever they told the official.</summary>
        private void FindStone(Answer? ending)
        {
            if (Film)
            {
                Found = MuseumSigns().Count;
                Screen();
                Film.Play(MuseumFilm.Part.Find);
                Caption(Found == 0 ? "filmStoneEmpty" : "filmStone", 0.4f, 2.6f);
                Caption("film" + Label().Substring("home".Length) + "People", 2.8f, 5.1f);
                if (ending == null)
                    Caption("filmAlone", 5.6f);
                else
                {
                    Caption($"film{ending}1", 5.6f, 8.3f);
                    Caption($"film{ending}2", 8.5f, 11.4f);
                    Caption($"film{ending}3", 11.6f);
                }
                if (TruthTag.Create(page, 40, 44, Truth.Imagined) is { } label)
                    label.Move(8, 100);
                return;
            }
            var picture = Still("Stone in the museum", "museum_stone");
            var signs = MuseumSigns();
            for (int i = 0; i < signs.Count && i < 4; i++)
            {
                var sign = UIKit.Box("Sign " + signs[i].word, picture, 250 + 210 * i, 14, 150, 150);
                // A light edge below, as if it were cut into the stone.
                StoryUI.Sign(sign, 3, -3, 146, new Color(0.93f, 0.80f, 0.60f, 0.7f), signs[i].strokes, 7);
                StoryUI.Sign(sign, 0, 0, 146, new Color(0.13f, 0.08f, 0.05f), signs[i].strokes, 7);
            }
            Found = signs.Count;
            TwoLanguages.Create(Part("Label", 60, 104, 1240, 118), 25, UIKit.Gold).At(8, 270, 608, 150).Show(script.Text(Label()));
            if (ending != null)
                TwoLanguages.Create(Part("Under it", 60, 10, 1240, 90), 27, UIKit.Paper).At(8, 140, 608, 120).Show(script.Text("home" + ending));
            if (TruthTag.Create(page, 1370, 150, Truth.Imagined) is { } tag)
                tag.Move(212, 100);
        }

        private readonly List<(CanvasGroup group, float from, float to)> captions = new();
        private Image gold, dark;

        /// <summary>
        /// The same signs as on the player's stone: the real one where they learned it, and otherwise their own. After silence
        /// there is only what was on it in the beginning, so the child has a reason to ask.
        /// </summary>
        private List<(string word, IReadOnlyList<IReadOnlyList<Point>> strokes)> MuseumSigns() => Words.Where(word => RealSigns.Contains(word) || world.OwnSignFor(word) != null)
            .Select(word => (word, RealSigns.Contains(word) ? world.Concept(word).Hieroglyph : GlyphTemplateFile.FitToBox(world.OwnSignFor(word)))).ToList();

        private string Label()
        {
            var signs = MuseumSigns();
            return signs.Count == 0 ? "homeStoneEmpty" : signs.All(sign => RealSigns.Contains(sign.word)) ? "homeStoneRead" : "homeStone";
        }

        /// <summary>The picture of the film, with room for the gold and the dark over it.</summary>
        private void Screen()
        {
            captions.Clear();
            UIKit.Fill(UIKit.Box("Black", page, -1200, -600, 4000, 2100), Color.black).transform.SetAsFirstSibling();
            var box = UIKit.Box("Film", page, 0, 118, 1600, 663);
            box.Move(0, 500, 0.39f);
            var image = box.gameObject.AddComponent<RawImage>();
            image.texture = Film.Picture;
            image.raycastTarget = false;
            gold = UIKit.Fill(UIKit.Box("Gold", box, 0, 0, 1600, 663), Color.clear);
            dark = UIKit.Fill(UIKit.Box("Dark", box, 0, 0, 1600, 663), Color.black);
        }

        /// <summary>The story goes on in the picture as in the film: Arabic, and English below it, with a dark edge.</summary>
        /// <param name="to">When the next line comes. The last line stays.</param>
        private void Caption(string key, float from, float to = float.MaxValue)
        {
            const float wide = 1200;
            var text = script.Text(key);
            var box = UIKit.Box("Caption " + key, page, (1600 - wide) / 2, 136, wide, 100);
            void Write(string name, float y, float size, TMP_FontAsset font, string line)
            {
                for (int i = 0; i <= 8; i++)
                {
                    float angle = Mathf.PI * i / 4;
                    var shift = i == 8 ? Vector2.zero : 2.2f * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    var words = UIKit.Text(UIKit.Box(i == 8 ? name : name + " edge", box, shift.x, y + shift.y, wide, 48), size, i == 8 ? Color.white : new Color(0, 0, 0, 0.75f), TextAlignmentOptions.Center);
                    if (font)
                        words.font = font;
                    words.text = line;
                }
            }
            Write("English", 0, 27, null, text.English);
            if (world.ArabicFont)
                Write("Arabic", 46, 40, world.ArabicFont, ArabicText.ToVisual(text.Arabic));
            captions.Add((box.gameObject.AddComponent<CanvasGroup>(), from, to));
            // One line of 1200 does not fit upright. There the line wraps, under the picture.
            var outlined = box.Cast<Transform>().Select(line => line.gameObject).ToList();
            box.At(8, 280, 608, 200);
            PortraitBoxes.Wrapped(box, 608, 200, 27, Color.white, text, outlined);
        }

        private IEnumerator ShowFilm()
        {
            while (!Film.IsOver)
                yield return null;
            IsCarved = true;
        }

        private void ShowCaptions()
        {
            gold.color = new Color(1, 0.84f, 0.42f, Film.Gold);
            dark.color = new Color(0, 0, 0, Film.Dark);
            foreach (var (group, from, to) in captions)
                group.alpha = Mathf.Clamp01((Film.Seconds - from) / 0.35f) * Mathf.Clamp01((to - Film.Seconds) / 0.35f);
        }

        /// <summary>How many signs are on the stone in the museum.</summary>
        public int Found { get; private set; }

        /// <summary>A picture from the film, as wide as the page.</summary>
        private RectTransform Still(string name, string file)
        {
            var box = Part(name, 0, 227, 1600, 663);
            box.Move(0, 450, 0.39f);
            var image = box.gameObject.AddComponent<RawImage>();
            image.texture = AIData.LoadPicture(file);
            image.raycastTarget = false;
            if (!image.texture)
                image.color = new Color(0.10f, 0.08f, 0.07f);
            return box;
        }

        private void RealRecord()
        {
            Heading("realRecordTitle");
            TwoLanguages.Create(Part("Text", 150, 330, 1300, 260), 34, UIKit.Paper).At(8, 420, 608, 300).Show(script.Text("realRecord"));
            Tag("realRecord", 604, 736);
            TwoLanguages.Create(Part("Imagined", 150, 150, 1300, 110), 27, UIKit.Amber).At(8, 180, 608, 160).Show(script.Text("imagined"));
            Tag("imagined", 116, 352);
        }

        /// <summary>What the scribe wrote, who wrote it, and what Ma'at refused. Nothing here is prepared.</summary>
        private void ShowScribe()
        {
            Written = scribe.Record();
            bool labels = world.Tuning.Features.TruthLabels;
            TwoLanguages.Create(UIKit.Box("Title", page, 90, labels ? 800 : 772, 700, 88), 38, UIKit.Gold, TextAlignmentOptions.MidlineLeft).At(8, 884, 608, 72).Show(script.Text("scribeTitle"));
            if (TruthTag.Create(page, 90, 758, Truth.Imagined) is { } imagined)
                imagined.Move(8, 846);
            if (labels)
                TwoLanguages.Create(UIKit.Box("Record", page, 306, 750, 480, 48), 19, UIKit.Amber, TextAlignmentOptions.MidlineLeft).At(216, 838, 400, 46).Show(script.Text("scribeRecord"));
            TwoLanguages.Create(UIKit.Box("How", page, 810, 756, 700, 130), 21, UIKit.Paper, TextAlignmentOptions.TopLeft).At(8, 742, 608, 92).Show(script.Text("scribeHow"));
            var rows = new List<(RectTransform, float, float)>();
            const float height = 100;
            for (int i = 0; i < Written.Lines.Count; i++)
            {
                var line = Written.Lines[i];
                var box = Part("Line " + (i + 1), 90, 742 - height * (i + 1), 1420, height - 8);
                bool isModel = line.EnglishBy == ScribeAuthor.Model;
                UIKit.Fill(box, new Color(1, 1, 1, 0.05f));
                // Upright, a line is a card: the sentence, what was refused over it, and who wrote it at the top.
                float tall = line.Rejected != null ? 230 : 136;
                rows.Add((box, 608, tall));
                var by = UIKit.Box("By", box, 1190, 24, 222, 44);
                UIKit.Fill(by, isModel ? UIKit.Teal : UIKit.Ink);
                by.At(378, tall - 42, 222, 38);
                TwoLanguages.Create(UIKit.Box("Text", by, 6, 0, 210, 44), 17, UIKit.Paper).At(6, 0, 210, 38).Show(script.Text(isModel ? "byModel" : "byTemplate"));
                float top = 90;
                if (line.Rejected != null)
                {
                    bool isMissing = line.RejectedEnglish == null;
                    var refused = UIKit.Text(UIKit.Box("Refused", box, 14, 46, 660, 42), 17, UIKit.Red, TextAlignmentOptions.MidlineLeft);
                    refused.richText = true;
                    refused.enableAutoSizing = true;
                    refused.fontSizeMin = 11;
                    refused.fontSizeMax = 17;
                    refused.text = isMissing ? "" : $"<s><noparse>{line.RejectedEnglish.Replace("<", "")}</noparse></s>";
                    refused.rectTransform.At(8, 136, 592, 48);
                    refused.Letters(18, 14);
                    TwoLanguages.Create(UIKit.Box("Verdict", box, 690, 46, 210, 42), 15, UIKit.Red, TextAlignmentOptions.MidlineLeft)
                        .At(8, 188, 340, 40).Show(script.Text(isMissing ? "scribeMissing" : "scribeRefused"));
                    var reason = UIKit.Text(UIKit.Box("Reason", box, 905, 46, 280, 42), 15, UIKit.Amber, TextAlignmentOptions.MidlineLeft);
                    reason.enableAutoSizing = true;
                    reason.fontSizeMin = 11;
                    reason.fontSizeMax = 15;
                    reason.text = isMissing ? "" : $"<noparse>{line.Rejected.Replace("<", "")}</noparse>";
                    reason.rectTransform.At(8, 94, 592, 40);
                    reason.Letters(18, 14);
                    top = 46;
                }
                TwoLanguages.Create(UIKit.Box("Line", box, 14, 2, 1160, top - 4), top > 60 ? 23 : 17, UIKit.Paper, TextAlignmentOptions.MidlineLeft)
                    .At(8, 2, 592, 90).Show(new StoryText(line.English, line.Arabic));
            }
            PortraitBoxes.Stack(page, new Rect(0, 190, 624, 544), rows);
            bool answered = Written.Accepted + Written.Lines.Count(line => line.RejectedEnglish != null) > 0;
            TwoLanguages.Create(UIKit.Box("Count", page, 90, 16, 1200, 112), 22, UIKit.Gold, TextAlignmentOptions.TopLeft).At(8, 90, 608, 94).Show(answered
                ? script.Text("scribeCount").With(("model", Plain(Written.Accepted)), ("all", Plain(Written.Lines.Count)),
                    ("refused", Plain(Written.Lines.Count(line => line.RejectedEnglish != null))))
                : script.Text(scribe.WasLate ? "scribeLate" : "scribeTemplates"));
        }

        private static StoryText Plain(int number) => new(number.ToString(), number.ToString());

        private void RealStone()
        {
            Heading("realStoneTitle");
            TwoLanguages.Create(Part("Text", 120, 190, 1360, 420), 33, UIKit.Paper).At(8, 260, 608, 500).Show(script.Text("realStone"));
            Tag("realStone", 622, 772);
        }

        private void Heading(string key) =>
            TwoLanguages.Create(Part("Heading", 200, 650, 1200, 150), 54, UIKit.Gold).At(8, 810, 608, 146).Show(script.Text(key));

        /// <summary>The whole game on one page: the signs, the friends and the choices. Only what really happened.</summary>
        private void Journey(StoryLog log, Answer? ending)
        {
            TwoLanguages.Create(UIKit.Box("Title", page, 400, 790, 800, 90), 44, UIKit.Gold).At(8, 876, 608, 80).Show(script.Text("journeyTitle"));
            // Upright, the three blocks stand under each other and scroll.
            var rows = new List<(RectTransform, float, float)>();
            var signs = Part("Signs", 90, 400, 660, 370);
            rows.Add((signs, 608, 370));
            TwoLanguages.Create(UIKit.Box("Head", signs, 0, 306, 660, 60), 24, UIKit.Amber, TextAlignmentOptions.MidlineLeft).At(0, 306, 608, 60).Show(script.Text("endSigns"));
            var taught = log.Events.Where(item => !item.IsSkipped && item.Kind == StoryEventKind.Taught).Select(item => item.Concept).Distinct()
                .Where(word => world.OwnSignFor(word) != null).Take(3).ToList();
            for (int i = 0; i < taught.Count; i++)
            {
                var card = UIKit.Box("Card", signs, 216 * i, 96, 200, 200);
                UIKit.Fill(card, UIKit.Paper);
                StoryUI.Sign(card, 26, 26, 148, OwnInk, GlyphTemplateFile.FitToBox(world.OwnSignFor(taught[i])), 6);
                card.Move(204 * i, 108, 0.94f);
                TwoLanguages.Create(UIKit.Box("Word", signs, 216 * i, 28, 200, 62), 24, UIKit.Paper).At(204 * i, 36, 188, 66).Show(writer.Word(taught[i]));
            }
            if (taught.Count == 0)
                TwoLanguages.Create(UIKit.Box("None", signs, 0, 180, 660, 80), 24, UIKit.Grey, TextAlignmentOptions.MidlineLeft).At(0, 180, 608, 80).Show(script.Text("journeyNoSigns"));
            if (world.Story.Trust is { } trust)
            {
                var friends = Part("Friends", 850, 400, 660, 370);
                rows.Add((friends, 608, 370));
                TwoLanguages.Create(UIKit.Box("Head", friends, 0, 306, 660, 60), 24, UIKit.Amber, TextAlignmentOptions.MidlineLeft).At(0, 306, 608, 60).Show(script.Text("journeyFriends"));
                for (int i = 0; i < trust.Villagers.Count; i++)
                {
                    float share = (float)trust.Trust(trust.Villagers[i]), y = 246 - 54 * i;
                    var name = UIKit.Text(UIKit.Box("Name", friends, 0, y, 200, 44), 24, UIKit.Paper, TextAlignmentOptions.MidlineLeft);
                    name.text = world.Village.Society.Find(trust.Villagers[i]).Name;
                    var field = UIKit.Box("Field", friends, 210, y + 12, 320, 20);
                    UIKit.Fill(field, new Color(1, 1, 1, 0.14f));
                    field.At(210, y + 12, 290, 20);
                    var filled = UIKit.Box("Trust", friends, 210, y + 12, 320 * share, 20);
                    UIKit.Fill(filled, UIKit.Gold);
                    filled.At(210, y + 12, 290 * share, 20);
                    var percent = UIKit.Text(UIKit.Box("Percent", friends, 546, y, 110, 44), 24, UIKit.Paper, TextAlignmentOptions.MidlineLeft);
                    percent.text = $"{100 * share:0}%";
                    percent.rectTransform.At(510, y, 96, 44);
                }
            }
            var choices = Part("Choices", 90, 130, 1160, 250);
            rows.Add((choices, 608, 330));
            TwoLanguages.Create(UIKit.Box("Head", choices, 0, 186, 1160, 60), 24, UIKit.Amber, TextAlignmentOptions.MidlineLeft).At(0, 270, 608, 60).Show(script.Text("journeyChoices"));
            var lines = new List<StoryText>();
            if (ending != null)
                lines.Add(script.Text("endAnswer").With(("answer", script.Text("official" + ending))));
            if (world.Story.Quests is { } quests && quests)
            {
                if (quests.Book.StateOf("carryGrain") == QuestState.Done)
                    lines.Add(script.Text("journeyHelped").With(("who", quests.Owner.Name)));
                StoryText Count(int number) => new(number.ToString(), number.ToString());
                var all = quests.Book.All.Where(quest => quests.Book.StateOf(quest.Id) != QuestState.LeftOut).ToList();
                lines.Add(script.Text("journeyQuests").With(("n", Count(all.Count(quest => quests.Book.StateOf(quest.Id) == QuestState.Done))), ("all", Count(all.Count))));
            }
            if (world.Sides && world.Sides.IsReady && world.Sides.Book.FinishedCount > 0)
                lines.Add(world.Sides.Script.Text("journeySides").With(("n", new StoryText(world.Sides.Book.FinishedCount.ToString(), world.Sides.Book.FinishedCount.ToString())),
                    ("all", new StoryText(world.Sides.Book.All.Count.ToString(), world.Sides.Book.All.Count.ToString()))));
            for (int i = 0; i < lines.Count; i++)
                TwoLanguages.Create(UIKit.Box("Line", choices, 0, 124 - 62 * i, 1160, 60), 23, UIKit.Paper, TextAlignmentOptions.MidlineLeft).At(0, 204 - 66 * i, 608, 64).Show(lines[i]);
            PortraitBoxes.Stack(page, new Rect(0, 92, 624, 776), rows);
        }

        private void LastLine()
        {
            StoryUI.Sign(page, 740, 700, 120, UIKit.Gold, StoryUI.Feather, 5).Move(252, 832);
            TwoLanguages.Create(Part("Last line", 100, 500, 1400, 170), 52, UIKit.Gold).At(8, 630, 608, 190).Show(script.Text("lastLine"));
            var shared = UIKit.Text(Part("Shared language", 300, 400, 1000, 60), 34, UIKit.Paper, TextAlignmentOptions.Center);
            shared.text = world.Guide.CountSharedWords();
            // The part is what fades, so the text itself is placed.
            shared.rectTransform.At(8, 556, 608, 64);
            shared.Letters(34, 18);
            TwoLanguages.Create(Part("Team", 300, 290, 1000, 80), 24, UIKit.Paper).At(8, 448, 608, 96).Show(Team());
            if (world.Tuning.Features.Difficulty)
            {
                var played = script.Text("playedOn");
                var level = script.Text(world.Help.Difficulty.ToString().ToLowerInvariant());
                TwoLanguages.Create(Part("Difficulty", 300, 226, 1000, 54), 19, UIKit.Grey).At(8, 376, 608, 62).Show(new StoryText(
                    played.English.Replace("{level}", level.English), played.Arabic.Replace("{level}", level.Arabic)));
            }
            // Upright, the buttons stand two by two.
            var buttons = Part("Buttons", 0, 120, 1600, 90).At(0, 96, 624, 264);
            bool canStay = world.Tuning.Features.FullGame;
            float x = canStay ? 180 : 330;
            if (canStay)
            {
                StayButton = StoryUI.Button("Stay", buttons, x, 0, 340, 84, script.Text("stay"), UIKit.Teal, () => next = true, 27).At(8, 180, 300, 84);
                x += 360;
            }
            AgainButton = StoryUI.Button("Play again", buttons, x, 0, canStay ? 270 : 300, 84, script.Text("again"), canStay ? UIKit.TeachBlue : UIKit.Teal, () => Again?.Invoke(), 27)
                .At(canStay ? 316 : 162, 180, 300, 84);
            x += canStay ? 290 : 320;
            SourcesButton = StoryUI.Button("Sources", buttons, x, 0, canStay ? 270 : 300, 84, script.Text("sources"), UIKit.TeachBlue, () => SourcesAsked?.Invoke(), 27)
                .At(8, 88, 300, 84);
            x += canStay ? 290 : 320;
            StoryUI.Button("Quit", buttons, x, 0, canStay ? 270 : 300, 84, script.Text("quit"), UIKit.Ink, () =>
            {
                if (ThothHost.CanLeave)
                    ThothHost.Leave();
                else
                    Application.Quit();
            }, 27).At(316, 88, 300, 84);
        }

        /// <summary>The team's name, from team.txt beside the game if there is one: English, then Arabic on the second line.</summary>
        private StoryText Team()
        {
            string file = Path.Combine(Application.dataPath, "..", "team.txt");
            var lines = File.Exists(file) ? File.ReadAllLines(file).Select(line => line.Trim()).Where(line => line != "").ToList() : new List<string>();
            return lines.Count == 0 ? script.Text("team") : new StoryText(lines[0], lines.Count > 1 ? lines[1] : "");
        }

        private void OnDestroy()
        {
            if (stone)
                Destroy(stone);
        }
    }
}
